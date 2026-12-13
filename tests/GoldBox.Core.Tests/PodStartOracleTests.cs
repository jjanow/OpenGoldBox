using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's start values, view redraw and overland marker against the program under unicorn
/// (tools/scripts/pod_startup_oracle.py → tests/fixtures-private/pod/program-v1.10/startup.json, 1,201 cases): the
/// start-up tpov_0079:01d1 and the reset tpov_0079:08a7 (<see cref="PodStart"/>), the view redraw tpov_010e:0000
/// (<see cref="PodViewRedraw"/>), the marker tpov_00ff:0000 / :00cc (<see cref="PodOverlandMarker"/>) and the
/// animation-frame step root:11ce (<see cref="PodFrameCompose"/>), ECL PICTURE tpov_0040:07db, CALL 1 tpov_0055:16b9,
/// IF tpov_0040:0be5 with its skip tpov_0055:1464 the text unpacker tpov_0055:0b27 / tpov_0055:058b and the member keys
/// tpov_00aa:2f7b (PoD).
/// </summary>
public class PodStartOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "startup.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/startup.json";
        }
    }

    private static List<JsonElement> Cases(string routine)
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        return [.. doc.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("routine").GetString() == routine)];
    }

    /// <summary>The oracle's value: hex, or 'fill:XX:N' for a long variable of one byte value (a SHA-1 never matches).</summary>
    private static byte[] Bytes(string v)
    {
        if (v.StartsWith("fill:", StringComparison.Ordinal))
        {
            var p = v.Split(':');
            return Enumerable.Repeat(Convert.ToByte(p[1], 16), int.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }
        return v.StartsWith("sha1:", StringComparison.Ordinal) ? [] : Convert.FromHexString(v);
    }

    private static int Ds(JsonElement c, string name, int fallback = 0) =>
        c.TryGetProperty("ds", out var d) && d.TryGetProperty(name, out var v) ? v.GetInt32() : fallback;

    private static int G(JsonElement c, string name) =>
        c.TryGetProperty("g", out var d) && d.TryGetProperty(name, out var v) ? v.GetInt32() : 0;

    /// <summary>PoD tpov_0079:01d1 / tpov_0079:08a7: every DS variable written as <see cref="PodStart.Writes"/> says,
    /// the others left as they were (they vary across the random cases), the global area and the script area.</summary>
    [OracleTheory]
    [InlineData("start", PodStartKind.StartUp)]
    [InlineData("reset", PodStartKind.Reset)]
    public void Start_values_match_the_program(string routine, PodStartKind kind)
    {
        var cases = Cases(routine);
        Assert.True(cases.Count >= 40);
        var expectedGlobals = new byte[EclMemory.PodGlobalSize];
        foreach (var (i, v) in PodStart.Globals)
            expectedGlobals[i] = v;
        var failures = new List<string>();
        foreach (var c in cases)
        {
            var r = c.GetProperty("result");
            var ds = r.GetProperty("ds");
            var writes = PodStart.Writes(kind, mouse: Ds(c, "c5c4", 1) != 0).ToDictionary(w => w.Address, w => w.Value);
            foreach (var v in ds.EnumerateObject())
            {
                var a = Convert.ToUInt16(v.Name, 16);
                if (writes.TryGetValue(a, out var want) && !Bytes(v.Value.GetString()!).AsSpan().SequenceEqual(want))
                    failures.Add($"{routine} {v.Name}: {v.Value.GetString()} vs {Convert.ToHexString(want)}");
            }
            if (!Convert.FromHexString(r.GetProperty("globals").GetString()!).AsSpan().SequenceEqual(expectedGlobals))
                failures.Add($"{routine} globals");
            if (!r.GetProperty("script_zero").GetBoolean())
                failures.Add($"{routine} script area not cleared");
        }
        // the variables Writes leaves out are not written: their random values differ between cases
        var all = cases[0].GetProperty("result").GetProperty("ds").EnumerateObject().Select(p => p.Name).ToList();
        var written = PodStart.Writes(kind).Select(w => w.Address).ToHashSet();
        foreach (var name in all.Where(n => !written.Contains(Convert.ToUInt16(n, 16))))
        {
            if (kind == PodStartKind.StartUp && name == "c5c3")
                continue; // set only with a mouse (DS:C5C4), checked above
            var values = cases.Select(c => c.GetProperty("result").GetProperty("ds").GetProperty(name).GetString()).Distinct().Count();
            if (values < 2)
                failures.Add($"{routine} {name}: the same in every case, but not in Writes");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(20)));
    }

    /// <summary>PoD tpov_010e:0000: the drawing chosen, its arguments, the frame copy and the flags after.</summary>
    [OracleFact]
    public void Redraw_matches_the_program()
    {
        var cases = Cases("redraw");
        Assert.True(cases.Count >= 200);
        var failures = new List<string>();
        int view = 0, outdoors = 0, none = 0;
        foreach (var c in cases)
        {
            var m = new EclMemory(profile: EclProfiles.Pod110);
            m.GameMode = (byte)Ds(c, "880c");
            m.Position.X = (byte)Ds(c, "a9f3");
            m.Position.Y = (byte)Ds(c, "a9f4");
            m.Position.Facing = (byte)Ds(c, "a9f5");
            m.PodGlobals[0x21] = (byte)G(c, "21");
            m.PodGlobals[0x23] = (byte)G(c, "23");
            m.PodGlobals[0x39] = (byte)G(c, "39");
            var flags = new PodViewFlags { Full = Ds(c, "ae7e") != 0, FrameCopy = Ds(c, "d91e") != 0 };
            var pass = PodViewRedraw.Run(m, Ds(c, "8814") != 0, flags);
            var r = c.GetProperty("result");
            var calls = r.GetProperty("calls").EnumerateArray().Select(e => e.EnumerateArray().ToList()).ToList();
            var names = calls.Select(k => k[0].GetString()).ToList();
            PodRedraw want = names.Contains("tpov_012a:0737") ? PodRedraw.View3D : names.Contains("tpov_0111:0b1c") ? PodRedraw.Outdoors : PodRedraw.None;
            if (pass.Kind != want)
                failures.Add($"kind {pass.Kind} vs {want}");
            switch (want)
            {
                case PodRedraw.View3D:
                    view++;
                    var a = calls[names.IndexOf("tpov_012a:0737")];
                    if ((a[1].GetInt32(), a[2].GetInt32(), a[3].GetInt32()) != (m.Position.X, m.Position.Y, m.Position.Facing))
                        failures.Add("0737 arguments");
                    break;
                case PodRedraw.Outdoors:
                    outdoors++;
                    int k = G(c, "39");
                    if (k < PodViewRedraw.OutdoorPictures.Length && calls[names.IndexOf("tpov_0111:0b1c")][1].GetInt32() != pass.Picture)
                        failures.Add($"picture {pass.Picture} for $003A = {k}");
                    if (!names.Contains("tpov_0111:0baf"))
                        failures.Add("0baf missing");
                    break;
                default:
                    none++;
                    break;
            }
            if (pass.FrameCopied != names.Contains("root:3b54"))
                failures.Add("frame copy");
            var ds = r.GetProperty("ds");
            if (flags.Full != (ds.GetProperty("ae7e").GetInt32() != 0) || flags.FrameCopy != (ds.GetProperty("d91e").GetInt32() != 0))
                failures.Add($"flags after: {flags.Full}/{flags.FrameCopy} vs {ds}");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(20)));
        Assert.True(view >= 15 && outdoors >= 15 && none >= 15, $"{view} {outdoors} {none}");
    }

    /// <summary>PoD tpov_00ff:0000 / :00cc: the cell (x + 1, y + 1), the buffers and the order of the calls.</summary>
    [OracleTheory]
    [InlineData("marker")]
    [InlineData("unmark")]
    public void Marker_calls_match_the_program(string routine)
    {
        const int under = 0x1111, composed = 0x3333, cursor = 0x5555; // the oracle's made-up pointer segments
        foreach (var c in Cases(routine))
        {
            var m = new EclMemory(profile: EclProfiles.Pod110);
            m.PodGlobals[PodExplore.OverlandXByte] = (byte)G(c, "24");
            m.PodGlobals[PodExplore.OverlandYByte] = (byte)G(c, "25");
            var (col, row) = PodOverlandMarker.CellOf(m);
            var calls = c.GetProperty("result").GetProperty("calls").EnumerateArray()
                .Select(e => string.Join(' ', e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString()))).ToList();
            string[] want = routine == "marker"
                ? [$"root:28f4 {col} {row} {under} 34", $"root:23f4 0 0 0 0 {under} 34 {composed} 68",
                   $"root:23f4 0 0 0 1 {cursor} 102 {composed} 68", $"root:2b1b {col} {row} {composed} 68"]
                : [$"root:2b1b {col} {row} {under} 34"];
            Assert.Equal(want, calls);
            if (routine == "marker")
                Assert.Equal(["00000000", "00000000", "ffffffff", "00000000"],
                    c.GetProperty("result").GetProperty("tables").EnumerateArray().Select(t => t.GetString()));
        }
    }

    /// <summary>PoD root:11ce (root:1160, root:125f, root:1237): the picture's pixels after a frame step.</summary>
    [OracleFact]
    public void Frame_step_matches_the_program()
    {
        var cases = Cases("frame");
        Assert.True(cases.Count >= 20);
        foreach (var c in cases)
        {
            var frames = c.GetProperty("frames").EnumerateArray().Select(f => Convert.FromHexString(f.GetString()!)).ToList();
            int b = c.GetProperty("base").GetInt32(), i = c.GetProperty("frame").GetInt32();
            var pic = new byte[PodFrameCompose.BufferSize];
            PodFrameCompose.Compose(pic, frames[b], frames[i], frames[i].Length, i == b);
            Assert.Equal(c.GetProperty("result").GetProperty("pixels").GetString(), Convert.ToHexString(pic).ToLowerInvariant());
        }
    }

    private static (EclMemory M, PodViewFlags F) ViewCase(JsonElement c)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        m.GameMode = (byte)Ds(c, "880c");
        m.PreviousGameMode = (byte)Ds(c, "880d");
        m.Position.X = (byte)Ds(c, "a9f3");
        m.Position.Y = (byte)Ds(c, "a9f4");
        m.Position.Facing = (byte)Ds(c, "a9f5");
        foreach (var k in new[] { "21", "23", "39" })
            m.PodGlobals[Convert.ToInt32(k, 16)] = (byte)G(c, k);
        m.PodMoved = (byte)Ds(c, "c589");
        var f = m.PodView;
        f.Full = Ds(c, "ae7e") != 0;
        f.FrameCopy = Ds(c, "d91e") != 0;
        f.PictureShown = Ds(c, "c584") != 0;
        f.C586 = Ds(c, "c586") != 0;
        f.ScriptInit = Ds(c, "c588") != 0;
        f.C58B = Ds(c, "c58b") != 0;
        f.C56E = Ds(c, "c56e") != 0;
        f.PictureOn = Ds(c, "c56f") != 0;
        f.Aa08 = (byte)Ds(c, "aa08");
        f.OutdoorPictureUp = Ds(c, "880f") != 0;
        return (m, f);
    }

    private static string FlagsAfter(EclMemory m, PodViewFlags f) =>
        $"{f.Full} {f.FrameCopy} {f.PictureShown} {f.C586} {f.ScriptInit} {m.PodMoved != 0} {f.C58B} {f.C56E} {f.PictureOn} {f.Aa08} {f.OutdoorPictureUp}";

    private static string FlagsAfter(JsonElement ds)
    {
        bool B(string k) => ds.GetProperty(k).GetInt32() != 0;
        return $"{B("ae7e")} {B("d91e")} {B("c584")} {B("c586")} {B("c588")} {B("c589")} {B("c58b")} {B("c56e")} {B("c56f")} {ds.GetProperty("aa08").GetInt32()} {B("880f")}";
    }

    private static List<string> CallNames(JsonElement r) =>
        [.. r.GetProperty("calls").EnumerateArray().Select(e => e[0].GetString()!)];

    /// <summary>PoD tpov_0040:07db (ECL PICTURE): the kind, the calls (with the picture byte), the flags after.</summary>
    [OracleFact]
    public void Picture_matches_the_program()
    {
        var cases = Cases("picture");
        Assert.True(cases.Count >= 200);
        var failures = new List<string>();
        foreach (var c in cases)
        {
            var (m, f) = ViewCase(c);
            byte v = (byte)c.GetProperty("v").GetInt32();
            var res = PodViewRedraw.Picture(m, Ds(c, "8814") != 0, f, v);
            var r = c.GetProperty("result");
            var names = CallNames(r);
            var want = new List<string>();
            if (res.Kind == PodPictureKind.Head)
                want.AddRange(["root:8cbf", "tpov_0111:01f1", "tpov_0111:00a8"]);
            if (res.Redraw is { } rd)
                want.AddRange(rd.Kind switch
                {
                    PodRedraw.View3D => rd.FrameCopied ? ["tpov_012a:0737", "root:3b54"] : ["tpov_012a:0737"],
                    PodRedraw.Outdoors => ["tpov_0111:0b1c", "tpov_0111:0baf"],
                    _ => [],
                });
            if (res.Kind == PodPictureKind.Outdoor)
            {
                if (res.OverlandArtFreed)
                    want.AddRange(["root:36b3", "root:36b3"]);
                want.AddRange(["tpov_0111:0b1c", "tpov_0111:0baf"]);
                if (res.MarkerDrawn)
                    want.AddRange(["root:28f4", "root:23f4", "root:23f4", "root:2b1b"]);
            }
            if (!want.SequenceEqual(names))
                failures.Add($"v {v:X2}: calls {string.Join(",", names)} vs {string.Join(",", want)}");
            else if (res.Kind == PodPictureKind.Head && r.GetProperty("calls")[1][3].GetInt32() != v)
                failures.Add("head block");
            else if (res.Kind == PodPictureKind.Outdoor && r.GetProperty("calls")[res.OverlandArtFreed ? 2 : 0][1].GetInt32() != v)
                failures.Add("outdoor picture");
            if (FlagsAfter(m, f) != FlagsAfter(r.GetProperty("ds")))
                failures.Add($"v {v:X2}: flags {FlagsAfter(m, f)} vs {FlagsAfter(r.GetProperty("ds"))}");
            bool c615Cleared = r.GetProperty("ds").GetProperty("c615").GetInt32() == 0;
            if (c615Cleared != res.OverlandArtFreed)
                failures.Add("C615");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(20)));
    }

    /// <summary>PoD tpov_0055:16b9 (CALL 1): the redraw when a flag is set, the reads, the flags after.</summary>
    [OracleFact]
    public void Refresh_matches_the_program()
    {
        var cases = Cases("refresh");
        Assert.True(cases.Count >= 100);
        var failures = new List<string>();
        int redrawn = 0;
        foreach (var c in cases)
        {
            var (m, f) = ViewCase(c);
            var res = PodViewRedraw.Refresh(m, Ds(c, "8814") != 0, f);
            var r = c.GetProperty("result");
            var names = CallNames(r);
            var want = new List<string> { "tpov_012a:06bc" };
            if (res is { } rd)
            {
                redrawn++;
                want.AddRange(rd.Kind switch
                {
                    PodRedraw.View3D => rd.FrameCopied ? ["tpov_012a:0737", "root:3b54"] : ["tpov_012a:0737"],
                    PodRedraw.Outdoors => ["tpov_0111:0b1c", "tpov_0111:0baf"],
                    _ => [],
                });
                want.AddRange(["tpov_00ec:301c", "tpov_012a:05b9"]);
            }
            if (!want.SequenceEqual(names))
                failures.Add($"calls {string.Join(",", names)} vs {string.Join(",", want)}");
            if (FlagsAfter(m, f) != FlagsAfter(r.GetProperty("ds")))
                failures.Add($"flags {FlagsAfter(m, f)} vs {FlagsAfter(r.GetProperty("ds"))}");
            if (r.GetProperty("ds").GetProperty("a9f7").GetInt32() != 0x5E || (r.GetProperty("ds").GetProperty("a9f6").GetInt32() == 0x3C) != res.HasValue)
                failures.Add("map reads");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(20)));
        Assert.True(redrawn > 20 && redrawn < cases.Count - 10, $"{redrawn}");
    }

    /// <summary>PoD tpov_0040:0be5 (IF, opcodes 16h–1Bh) and its skip tpov_0055:1464: for every opcode the operand
    /// count the skip loads (tpov_0055:0000(n)), or PC + 1, is the profile's skip count; the skipped opcode becomes the
    /// previous opcode DS:B025.</summary>
    [OracleFact]
    public void If_skip_counts_match_the_program()
    {
        var skips = Cases("skip")[0].GetProperty("result").GetProperty("skips").EnumerateArray().Select(e => e.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
        Assert.Equal(256, skips.Count);
        var ops = EclProfiles.Pod110.Opcodes;
        for (int op = 0; op < 256; op++)
        {
            var (n, pc, last) = (skips[op][0] & 0xFF, skips[op][1], skips[op][2]);
            Assert.True(n == 0 ? pc == 1 : pc == 0, $"op {op:X2}");
            Assert.True(ops.SkipCount((byte)op) == n, $"op {op:X2}: program {n}, profile {ops.SkipCount((byte)op)}");
            Assert.Equal(op, last);
        }
    }

    /// <summary>PoD tpov_0055:0b27 (the text operand's unpacker, with the character map tpov_0055:058b): the slot's text
    /// is <see cref="EclText.Unpack"/> kept to 255 characters, and the PC moves past the n packed bytes.</summary>
    [OracleFact]
    public void Text_unpacker_matches_the_program()
    {
        var cases = Cases("text");
        Assert.True(cases.Count >= 200);
        foreach (var c in cases)
        {
            var packed = Convert.FromHexString(c.GetProperty("packed").GetString()!);
            var r = c.GetProperty("result");
            var want = EclText.Slot(EclText.Unpack(packed));
            Assert.Equal(want, System.Text.Encoding.Latin1.GetString(Convert.FromHexString(r.GetProperty("text").GetString()!)));
            Assert.Equal(packed.Length, r.GetProperty("pc").GetInt32());
        }
    }

    /// <summary>PoD tpov_00aa:2f7b: the member keys (Up / Down with wrap, the mouse's pick).</summary>
    [OracleFact]
    public void Member_keys_match_the_program()
    {
        var cases = Cases("members");
        Assert.True(cases.Count >= 200);
        foreach (var c in cases)
        {
            var party = new EclParty();
            int n = c.GetProperty("n").GetInt32();
            for (int i = 0; i < n; i++)
                party.Members.Add(new EclCharacter(new byte[0x1FE], 0x1FE));
            party.CurrentIndex = c.GetProperty("cur").GetInt32();
            bool mouse = c.GetProperty("mouse").GetInt32() != 0 && c.GetProperty("pick").GetInt32() != 0;
            int? click = c.GetProperty("click").ValueKind == JsonValueKind.Null ? null : c.GetProperty("click").GetInt32();
            PodMemberKeys.Apply(party, (byte)c.GetProperty("scan").GetInt32(), mouse ? click : null);
            var r = c.GetProperty("result");
            Assert.Equal(r.GetProperty("cur").GetInt32(), party.CurrentIndex);
            Assert.Equal(click is not null && !mouse, r.GetProperty("click_left").GetBoolean());
        }
    }

    public sealed class OracleTheoryAttribute : TheoryAttribute
    {
        public OracleTheoryAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/startup.json";
        }
    }

    /// <summary>PoD tpov_0079:08a7 on the game model: areas, square, modes, party and VM flags.</summary>
    [Fact]
    public void Reset_applies_to_the_game_model()
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        var vm = new EclVm(m, new ScriptedEclHost()) { NewGameAlternate = true, LoadingSave = true, PodPartyGone = true, PodMonstersPresent = true };
        m.PodGlobals.Fill(0x5A);
        m.GameMode = 3;
        m.PodWallSet = 7;
        m.Party = new EclParty();
        m.Party.Members.Add(new EclCharacter(new byte[0x1FE], 0x1FE));
        PodStart.Apply(vm, PodStartKind.Reset);
        Assert.Equal((7, 13, 2), ((int)m.Position.X, (int)m.Position.Y, (int)m.Position.Facing));
        Assert.Equal(4, m.GameMode);
        Assert.Equal(0, m.PodWallSet);
        Assert.Empty(m.Party!.Members);
        Assert.Equal(3, m.PodGlobals[0x26]);
        Assert.Equal(10, m.PodGlobals[0x38]);
        Assert.Equal(0, m.PodGlobals[0x00]);
        Assert.True(vm.NewGameAlternate); // the reset keeps the demo flag DS:880E
        Assert.False(vm.LoadingSave || vm.PodPartyGone || vm.PodMonstersPresent);
        PodStart.Apply(vm, PodStartKind.StartUp);
        Assert.Equal(0, m.Position.Facing);
        Assert.False(vm.NewGameAlternate);
    }

    /// <summary>PoD tpov_00ff:0000 / :00cc on a frame: the marker over the map with its transparent colour, then the
    /// cell put back as it was.</summary>
    [Fact]
    public void Marker_draws_and_erases_its_cell()
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        m.PodGlobals[PodExplore.OverlandXByte] = 3;
        m.PodGlobals[PodExplore.OverlandYByte] = 2;
        var screen = new IndexedFrame(320, 200);
        for (int i = 0; i < screen.Pixels.Length; i++)
            screen.Pixels[i] = (byte)(i * 7);
        var before = screen.Pixels.ToArray();
        var marker = new byte[64];
        marker[0] = 9;  // drawn
        marker[1] = 0;  // transparent
        var mk = new PodOverlandMarker();
        mk.Draw(screen, m, marker, transparent: 0);
        Assert.Equal(9, screen[32, 24]);
        Assert.Equal(before[24 * 320 + 33], screen[33, 24]);
        mk.Erase(screen, m);
        Assert.Equal(before, screen.Pixels);
    }
}

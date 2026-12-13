using System.Globalization;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's control handlers run by the program's own run loop tpov_0040:290d under unicorn
/// (tools/scripts/pod_vm_control_oracle.py → tests/fixtures-private/pod/program-v1.10/vm-control.json): GOTO
/// tpov_0040:008a, GOSUB tpov_0040:00a7 (tpov_0055:11f8), RETURN tpov_0040:0aa2, PRINTRET tpov_0040:1b58, DELAY
/// tpov_0040:176a, CLEARBOX tpov_0040:1b81, JOURNAL tpov_0040:23fd, PARTYSTR tpov_0040:1641, PICTURE tpov_0040:07db
/// and CALL 1 / 2 / 3 (tpov_0055:16b9, tpov_0055:1285, tpov_0040:1e4a) (PoD). The steps (PC, opcode), the host's
/// calls and CALL 2's square are the program's.
/// </summary>
public class PodVmControlOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "vm-control.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/vm-control.json";
        }
    }

    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    private sealed class Steps : IEclTraceSink
    {
        public List<string> List { get; } = [];
        public void Step(EclTraceStep step) => List.Add($"{step.Pc:x4} {step.Op}");
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { }
    }

    [OracleFact]
    public void Control_scripts_match_the_run_loop_tpov_0040_290d()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("name").GetString() is "encounter" or "loadmon" or "command")
                continue;
            n++;
            var code = Convert.FromHexString(c.GetProperty("script").GetString()!);
            var block = new List<byte> { 0x88, 0x13 };
            for (int k = 0; k < 5; k++)
                block.AddRange([0x00, 0x01, 0x14, 0x80]);
            block.AddRange(code);
            block.Add(0x00);
            var memory = new EclMemory(profile: EclProfiles.Pod110);
            var host = new ScriptedEclHost();
            var vm = new EclVm(memory, host) { Scripts = new OneBlock([.. block]) };
            vm.LoadScript(1, 1);
            var r = c.GetProperty("result");
            var cells = r.GetProperty("cells");
            byte Cell(string a) => (byte)cells.GetProperty(a).GetInt32();
            if (c.TryGetProperty("ds", out var ds))
            {
                if (ds.TryGetProperty("880c", out var mode))
                    memory.GameMode = (byte)mode.GetInt32();
                if (ds.TryGetProperty("a9f3", out var x))
                {
                    memory.Position.X = (byte)x.GetInt32();
                    memory.Position.Y = (byte)ds.GetProperty("a9f4").GetInt32();
                    memory.Position.Facing = (byte)ds.GetProperty("a9f5").GetInt32();
                }
            }
            if (c.TryGetProperty("g", out var g))
                foreach (var kv in g.EnumerateObject())
                    memory.PodGlobals[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
            var steps = new Steps();
            vm.Trace = steps;
            vm.RunFrom(0x8014);

            var wantSteps = new List<string>();
            var wantCalls = new List<string>();
            foreach (var e in r.GetProperty("log").EnumerateArray())
            {
                string name = e[0].GetString()!;
                int Arg(int k) => e[k].GetInt32();
                switch (name)
                {
                    case "step":
                    {
                        int pc = Convert.ToInt32(e[1].GetString(), 16), op = Arg(2);
                        wantSteps.Add($"{pc:x4} {op}");
                        if (op == 0x2D && code[pc - 0x8014 + 2] is >= 1 and <= 3)
                            wantCalls.Add($"Call {code[pc - 0x8014 + 2]:X4}");
                        break;
                    }
                    case "root:76ac Delay" when Arg(1) == 600: wantCalls.Add("Delay"); break;
                    case "root:153b frame": wantCalls.Add("ClearBox"); break;
                    case "tpov_00ec:142f": wantCalls.Add("Journal " + Arg(1).ToString(CultureInfo.InvariantCulture)); break;
                    case "tpov_0108:1009": wantCalls.Add("WaitKey"); break;
                    case "tpov_0111:01f1": wantCalls.Add("Picture " + Arg(3).ToString(CultureInfo.InvariantCulture)); break;
                }
            }
            var calls = host.Calls.Where(s => s is "Delay" or "ClearBox" or "WaitKey"
                || s.StartsWith("Journal ", StringComparison.Ordinal) || s.StartsWith("Picture ", StringComparison.Ordinal)
                || s.StartsWith("Call ", StringComparison.Ordinal)).ToList();
            bool ok = steps.List.SequenceEqual(wantSteps) && calls.SequenceEqual(wantCalls);
            if (c.GetProperty("name").GetString()!.StartsWith("call2", StringComparison.Ordinal))
                ok &= memory.Position.X == Cell("a9f3") && memory.Position.Y == Cell("a9f4") && memory.PodMoved == Cell("c589");
            if (!ok)
                fails.Add($"{c.GetProperty("name").GetString()}: steps {string.Join(",", steps.List)} / {string.Join(",", wantSteps)}; " +
                          $"calls {string.Join(",", calls)} / {string.Join(",", wantCalls)}; pos {memory.Position.X},{memory.Position.Y}");
        }
        Assert.True(n >= 50, $"only {n}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>
    /// PoD tpov_0055:046d, the encounter draw (<see cref="GoldBox.Core.Explore.PodEncounterDraw"/>): the view redraw,
    /// the sprite's load and draw, the close-up's load and frame, and the flags C584, C586, C56E, C56F, A9F2, AE7E,
    /// D91E are the program's (the redraw tpov_010e:0000 itself stubbed on both sides).
    /// </summary>
    [OracleFact]
    public void Encounter_draw_matches_tpov_0055_046d()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("name").GetString() != "encounter")
                continue;
            n++;
            var ds = c.GetProperty("ds");
            bool D(string a) => ds.GetProperty(a).GetInt32() != 0;
            var memory = new EclMemory(profile: EclProfiles.Pod110) { GameMode = (byte)ds.GetProperty("880c").GetInt32() };
            memory.PodGlobals[0x21] = (byte)c.GetProperty("g").GetProperty("21").GetInt32();
            memory.PodA9F2 = (byte)ds.GetProperty("a9f2").GetInt32();
            var f = memory.PodView;
            f.C56E = D("c56e");
            f.PictureOn = D("c56f");
            f.PictureShown = D("c584");
            f.C586 = D("c586");
            f.Full = D("ae7e");
            f.FrameCopy = D("d91e");
            var log = new List<string>();
            var res = GoldBox.Core.Explore.PodEncounterDraw.Run(memory, f, (byte)c.GetProperty("sprite").GetInt32(),
                (byte)c.GetProperty("picture").GetInt32(), (byte)c.GetProperty("distance").GetInt32(), () => log.Add("redraw"));
            if (res.SpriteLoaded)
                log.Add("sprite");
            if (res.SpriteDistance is { } d)
                log.Add($"at {d}");
            if (res.CloseUp)
                log.Add("closeup");
            var r = c.GetProperty("result");
            var want = new List<string>();
            foreach (var e in r.GetProperty("log").EnumerateArray())
                switch (e[0].GetString())
                {
                    case "tpov_010e:0000": want.Add("redraw"); break;
                    case "tpov_0111:01f1": want.Add((e[4].GetInt32() & 0xFF) == 1 ? "sprite" : "closeup"); break; // a byte: AH is left over
                    case "tpov_0111:0a91": want.Add($"at {e[1].GetInt32() & 0xFF}"); break;
                }
            var cells = r.GetProperty("cells");
            bool C(string a) => cells.GetProperty(a).GetInt32() != 0;
            bool ok = log.SequenceEqual(want) && f.PictureShown == C("c584") && f.C586 == C("c586") && f.C56E == C("c56e")
                && f.PictureOn == C("c56f") && (memory.PodA9F2 != 0) == C("a9f2") && f.Full == C("ae7e") && f.FrameCopy == C("d91e");
            if (!ok)
                fails.Add($"case {n}: {string.Join(",", log)} / {string.Join(",", want)}");
        }
        Assert.True(n >= 300, $"only {n}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>
    /// PoD LOADMON tpov_0040:037c run by the program's run loop with the loader tpov_0055:0367 answering a made-up
    /// record: nothing at 48 or more, else the record and count − 1 copies while fewer than 63, each copy's item and
    /// effect lists in the reverse order (tpov_0040:05dd–06a4); DS:C595 after.
    /// </summary>
    [OracleFact]
    public void Loadmon_copies_match_tpov_0040_037c()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var fails = new List<string>();
        int n = 0, copies = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("name").GetString() != "loadmon")
                continue;
            n++;
            var code = Convert.FromHexString(c.GetProperty("script").GetString()!);
            var block = new List<byte> { 0x88, 0x13 };
            for (int k = 0; k < 5; k++)
                block.AddRange([0x00, 0x01, 0x14, 0x80]);
            block.AddRange(code);
            block.Add(0x00);
            var memory = new EclMemory(profile: EclProfiles.Pod110);
            var host = new ScriptedEclHost
            {
                PodMonsterFactory = _ =>
                {
                    var rec = new EclCharacter(Convert.FromHexString(c.GetProperty("monster").GetString()!), 0x1FE);
                    foreach (var it in c.GetProperty("items").EnumerateArray())
                        rec.Items.Add(Convert.FromHexString(it.GetString()!));
                    foreach (var ef in c.GetProperty("effects").EnumerateArray())
                        rec.Effects.Add(Convert.FromHexString(ef.GetString()!));
                    return rec;
                },
            };
            var vm = new EclVm(memory, host) { Scripts = new OneBlock([.. block]) };
            vm.LoadScript(1, 1);
            vm.PodMonstersLoaded = c.GetProperty("ds").GetProperty("c595").GetInt32();
            vm.RunFrom(0x8014);
            var r = c.GetProperty("result");
            var want = r.GetProperty("added").EnumerateArray().ToList();
            var got = memory.Party?.Members ?? [];
            bool ok = got.Count == want.Count && vm.PodMonstersLoaded == r.GetProperty("c595").GetInt32();
            for (int k = 0; ok && k < got.Count; k++)
            {
                var items = got[k].Items.Select(i => Convert.ToHexString(i[..0x2A]).ToLowerInvariant() + Convert.ToHexString(i[0x2E..]).ToLowerInvariant());
                var effects = got[k].Effects.Select(e => Convert.ToHexString(e[..5]).ToLowerInvariant());
                ok = items.SequenceEqual(want[k].GetProperty("items").EnumerateArray().Select(x => x.GetString()!))
                    && effects.SequenceEqual(want[k].GetProperty("effects").EnumerateArray().Select(x => x.GetString()!));
            }
            copies += Math.Max(0, want.Count - 1);
            if (!ok)
                fails.Add($"case {n} {c.GetProperty("script").GetString()}: {got.Count}/{want.Count} C595 {vm.PodMonstersLoaded}");
        }
        Assert.True(n >= 40 && copies >= 20, $"only {n} / {copies}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>
    /// PoD's command loop tpov_0068:0214 in mode 4 run by the program with scripted menu answers (tpov_0108:1009): Area
    /// (word 1) toggles DS:A9F2 unless $001A forbids it (the notice root:54b0), Search (5) toggles bit 0 of the global
    /// byte 0x18, Look (6) sets bit 1 and asks ten minutes (tpov_00b2:02e7(2, 1)), Encamp (4) and Look return; in the
    /// move mode Left / Right / Down turn by 6 / 2 / 4; extended keys in the menu go to the member keys. The same
    /// answers on <see cref="GoldBox.Core.Explore.PodAreaLoop.Execute"/> leave the same A9F2, byte 0x18 and facing.
    /// </summary>
    [OracleFact]
    public void Command_loop_matches_tpov_0068_0214()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (c.GetProperty("name").GetString() != "command")
                continue;
            n++;
            var ds = c.GetProperty("ds");
            var g = c.GetProperty("g");
            var memory = new EclMemory(profile: EclProfiles.Pod110) { GameMode = 4 };
            memory.PodGlobals[0x19] = (byte)g.GetProperty("19").GetInt32();
            memory.PodGlobals[0x18] = (byte)g.GetProperty("18").GetInt32();
            memory.PodGlobals[0x11] = (byte)g.GetProperty("11").GetInt32();
            memory.PodA9F2 = (byte)ds.GetProperty("a9f2").GetInt32();
            memory.Position.Facing = (byte)ds.GetProperty("a9f5").GetInt32();
            var vm = new EclVm(memory, new ScriptedEclHost());
            var loop = new GoldBox.Core.Explore.PodAreaLoop(vm);
            int notices = 0;
            loop.Notice += (_, _) => notices++;
            bool move = false, look = false;
            foreach (var k in c.GetProperty("keys").EnumerateArray())
            {
                int a = k[0].GetInt32();
                bool ext = k[1].GetInt32() != 0;
                if (!move)
                {
                    if (ext)
                        continue; // the member keys
                    switch (a)
                    {
                        case 0: move = true; break;
                        case 1: loop.Execute(GoldBox.Core.Explore.PodCommand.Area); break;
                        case 5: loop.Execute(GoldBox.Core.Explore.PodCommand.Search); break;
                        case 6: memory.PodGlobals[0x18] |= 2; look = true; break; // the vector run is the area loop's
                    }
                    continue;
                }
                if (!ext || a == 0x1B)
                {
                    move = false;
                    continue;
                }
                switch (a)
                {
                    case 0x4B: loop.Execute(GoldBox.Core.Explore.PodCommand.TurnLeft); break;
                    case 0x4D: loop.Execute(GoldBox.Core.Explore.PodCommand.TurnRight); break;
                    case 0x50: loop.Execute(GoldBox.Core.Explore.PodCommand.TurnAround); break;
                }
            }
            var r = c.GetProperty("result");
            var cells = r.GetProperty("cells");
            var log = r.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()).ToList();
            bool ok = memory.PodA9F2 == cells.GetProperty("a9f2").GetInt32()
                && memory.PodGlobals[0x18] == r.GetProperty("g18").GetInt32()
                && memory.Position.Facing == cells.GetProperty("a9f5").GetInt32()
                && notices == log.Count(x => x == "root:54b0 notice")
                && look == log.Contains("tpov_00b2:02e7");
            if (!ok)
                fails.Add($"case {n} {c.GetProperty("keys").GetRawText()}: A9F2 {memory.PodA9F2} g18 {memory.PodGlobals[0x18]} facing {memory.Position.Facing} notices {notices}");
        }
        Assert.True(n >= 30, $"only {n}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}

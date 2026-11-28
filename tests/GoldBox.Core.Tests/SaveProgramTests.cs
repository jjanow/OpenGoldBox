using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The roster and game save / load routines against the program: the fixture <c>program-v1.3/save.json.gz</c> (private,
/// from <c>tools/scripts/por_save_oracle.py</c>: the routines run under emulation over an in-memory DOS file store)
/// holds the files before and after each run. SaveChar 0x1E684 (with LoadCharlist 0x1DFF6 / SaveCharlist 0x1E19E
/// inside), LoadChar 0x1EAD2, the game save 0x1FD3E and the game load 0x1F5E8 are compared with GoldBox.Data's
/// <see cref="PorRoster"/>, <see cref="PorSaveGame"/> and <see cref="PorParty"/>: the list file, the bytes written
/// (far pointers in the records left out: live memory in the program), the records loaded, and the roster deletes
/// (the s61 option on: <see cref="PorRoster.RemoveSaved"/> / <see cref="PorRoster.RemoveLoaded"/>).
/// </summary>
public class SaveProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "save.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/save.json.gz";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var z = new System.IO.Compression.GZipStream(File.OpenRead(File_!), System.IO.Compression.CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    });

    private static IEnumerable<JsonElement> Cases(string kind) =>
        Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind);

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    /// <summary>Record bytes that hold far pointers (effects +0x7F, items +0xC8, the list link +0x104, the combat
    /// record +0x108): live memory in the program.</summary>
    private static bool PointerByte(int b) => b is >= 0x7F and < 0x83 or >= 0xC8 and < 0xCC or >= 0x104 and < 0x10C;

    private static string Masked(byte[] r, int size, Func<int, bool> pointer)
    {
        var sb = new StringBuilder();
        for (int o = 0; o < r.Length; o++)
            sb.Append(pointer(o % size) ? "--" : r[o].ToString("x2"));
        return sb.ToString();
    }

    private static string Rec(byte[] r) => Masked(r, r.Length, PointerByte);
    private static string Items(byte[] r) => Masked(r, EclCharacter.ItemRecordSize, o => o is >= 0x2A and < 0x2E);
    private static string Effects(byte[] r) => Masked(r, EclCharacter.EffectRecordSize, o => o >= 5);

    /// <summary>Where two masked strings first differ (hex pairs; " / " between record, items, effects).</summary>
    private static string At(string a, string b)
    {
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i])
            i++;
        return $"at char {i}: program '{a.Substring(i, Math.Min(12, a.Length - i))}', engine '{b.Substring(i, Math.Min(12, b.Length - i))}' (lengths {a.Length}, {b.Length})";
    }

    private static EclCharacter Character(JsonElement m)
    {
        var c = new EclCharacter(Hex(m.GetProperty("record")));
        foreach (var it in m.GetProperty("items").EnumerateArray())
            c.Items.Add(Hex(it));
        foreach (var ef in m.GetProperty("effects").EnumerateArray())
            c.Effects.Add(Hex(ef));
        return c;
    }

    private static Dictionary<string, byte[]> Files(JsonElement e) =>
        e.EnumerateObject().ToDictionary(p => p.Name, p => Convert.FromHexString(p.Value.GetString()!));

    private static void Seed(string folder, Dictionary<string, byte[]> files, Func<string, bool> which)
    {
        foreach (var (name, data) in files)
            if (which(name))
                File.WriteAllBytes(Path.Combine(folder, name), data);
    }

    private static HashSet<string> Present(string folder) =>
        [.. Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f).ToUpperInvariant())];

    [OracleFact]
    public void SaveChar_0x1E684_writes_the_list_and_the_character_as_the_engine_s_roster()
    {
        int n = 0, stale = 0;
        var fails = new List<string>();
        foreach (var k in Cases("saveChar"))
        {
            n++;
            var party = new EclParty();
            party.Members.AddRange(k.GetProperty("party").EnumerateArray().Select(Character));
            var c = party.Members[k.GetProperty("current").GetInt32()];
            var before = Files(k.GetProperty("before"));
            var after = Files(k.GetProperty("after"));
            var dir = Directory.CreateTempSubdirectory("goldbox-save-");
            try
            {
                if (before.TryGetValue("CHARLIST.TXT", out var list))
                    File.WriteAllBytes(Path.Combine(dir.FullName, PorRoster.ListFile), list);
                var roster = new PorRoster(dir.FullName);
                roster.Save(c, party);
                // the list as the engine writes it, line by line, against the program's
                string want = Encoding.Latin1.GetString(after["CHARLIST.TXT"]).Replace("\r\n", "\n");
                string got = string.Join("\n", File.ReadAllLines(Path.Combine(dir.FullName, PorRoster.ListFile), Encoding.Latin1)) + "\n";
                if (want != got)
                    fails.Add($"case {n} list: program {want.Replace("\n", "|")}, engine {got.Replace("\n", "|")}");
                // the character the program wrote is the one the engine keeps (record, items, effects)
                string stem = PorRoster.DosStem(c.Name);
                string Get(string ext) => after.TryGetValue(stem + ext, out var b) ? Convert.ToHexString(b) : "";
                var back = roster.Load(c.Name)!;
                string w = Rec(after[stem + ".CHA"]) + " / " + (after.TryGetValue(stem + ".ITM", out var i) ? Items(i) : "") + " / "
                           + (after.TryGetValue(stem + ".SPC", out var s) ? Effects(s) : "");
                string g = Rec(back.Record) + " / " + Items([.. back.Items.SelectMany(x => x)]) + " / " + Effects([.. back.Effects.SelectMany(x => x)]);
                if (w != g)
                    fails.Add($"case {n} {c.Name}: program {w[..Math.Min(w.Length, 80)]}…, engine {g[..Math.Min(g.Length, 80)]}…");
                // a stale .ITM / .SPC is erased when the character has none
                if (before.ContainsKey(stem + ".ITM") && c.Items.Count == 0)
                {
                    stale++;
                    if (Get(".ITM").Length != 0)
                        fails.Add($"case {n}: the program kept a stale .ITM");
                }
            }
            finally
            {
                dir.Delete(true);
            }
        }
        Assert.True(n >= 200 && stale > 10, $"{n} cases, {stale} stale item files");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    [OracleFact]
    public void LoadChar_0x1EAD2_loads_what_the_engine_s_roster_loads()
    {
        int n = 0, empty = 0;
        var fails = new List<string>();
        foreach (var k in Cases("loadChar"))
        {
            n++;
            var before = Files(k.GetProperty("before"));
            var dir = Directory.CreateTempSubdirectory("goldbox-save-");
            try
            {
                Seed(dir.FullName, before, _ => true);
                string name = before.Keys.First(f => f.EndsWith(".CHA", StringComparison.Ordinal))[..^4];
                // an empty .ITM / .SPC: the program allocates the first record before its EOF test and keeps one stale
                // record; it never writes an empty file (SaveChar and the game save write them only with records), so
                // the engine's reading (none) is not compared there
                if (before.Any(f => f.Value.Length == 0))
                {
                    empty++;
                    continue;
                }
                var c = new PorRoster(dir.FullName).Load(name)!;
                var loaded = k.GetProperty("loaded");
                string w = Rec(Hex(loaded.GetProperty("record"))) + " / "
                           + Items([.. loaded.GetProperty("items").EnumerateArray().SelectMany(Hex)]) + " / "
                           + Effects([.. loaded.GetProperty("effects").EnumerateArray().SelectMany(Hex)]);
                string g = Rec(c.Record) + " / " + Items([.. c.Items.SelectMany(x => x)]) + " / " + Effects([.. c.Effects.SelectMany(x => x)]);
                if (w != g)
                    fails.Add($"case {n} {name}: {At(w, g)}");
            }
            finally
            {
                dir.Delete(true);
            }
        }
        Assert.True(n >= 200 && n - empty > 150, $"{n} cases, {empty} with an empty file");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    /// <summary>The memory the save copies: the four zones and the DS bytes as the case set them, then the cells the
    /// program writes first (0x1FE70–0x1FECE): $4AFA + k / $4AFD + k from the wall-set table DS:6AAE + 4·slot, $49FC the
    /// speed, $49FF the picture flags, $6E12 the disk.</summary>
    private static EclMemory Memory(JsonElement k)
    {
        var z = k.GetProperty("zones");
        var ds = k.GetProperty("ds");
        var m = new EclMemory();
        static void Words(Span<ushort> dst, byte[] b)
        {
            for (int i = 0; i < dst.Length; i++)
                dst[i] = (ushort)(b[2 * i] | b[2 * i + 1] << 8);
        }
        Words(m.Cells4900, Hex(z.GetProperty("49D2")));
        Words(m.Cells6B00, Hex(z.GetProperty("49D6")));
        Words(m.Cells9700, Hex(z.GetProperty("49DA")));
        Hex(z.GetProperty("49DE")).CopyTo(m.ScriptArea);
        var pos = Hex(ds.GetProperty("6AAD"));
        m.Position.X = pos[0];
        m.Position.Y = pos[1];
        m.Position.Facing = pos[2];
        m.Position.WallAhead = pos[3];
        m.Position.EventByte = pos[4];
        for (int s = 1; s <= 3; s++)
        {
            m.Write((ushort)(0x4AF9 + s), (ushort)(pos[1 + 4 * s] | pos[2 + 4 * s] << 8));
            m.Write((ushort)(0x4AFC + s), (ushort)(pos[3 + 4 * s] | pos[4 + 4 * s] << 8));
        }
        var pics = Hex(ds.GetProperty("49F5"));
        m.Write(0x49FF, (ushort)(pics[1] * 2 + pics[0]));
        m.Disk = Hex(ds.GetProperty("5376"))[0];
        m.GameSpeed = Hex(ds.GetProperty("49E2"))[0];
        m.ViewMode = Hex(ds.GetProperty("49FA"))[0];
        return m;
    }

    [OracleFact]
    public void The_game_save_0x1FD3E_writes_the_engine_s_bytes()
    {
        int n = 0, deletes = 0;
        var fails = new List<string>();
        foreach (var k in Cases("gameSave"))
        {
            n++;
            char slot = k.GetProperty("slot").GetString()![0];
            var party = new EclParty();
            party.Members.AddRange(k.GetProperty("party").EnumerateArray().Select(Character));
            var m = Memory(k);
            byte iface = Hex(k.GetProperty("ds").GetProperty("49F3"))[0];
            var bytes = PorSaveGame.Build(m, party.Members.Count, slot, iface);
            var after = Files(k.GetProperty("after"));
            var prog = after[PorSaveGame.FileName(slot)];
            // the stems' tails and the unused name slots are leftover memory in the program (PorSaveGame.Build)
            int diff = -1;
            for (int i = 0; i < prog.Length && diff < 0; i++)
            {
                bool tail = i >= PorSaveGame.OffNames && ((i - PorSaveGame.OffNames) % 41 > bytes[PorSaveGame.OffNames + 41 * ((i - PorSaveGame.OffNames) / 41)]
                                                         || (i - PorSaveGame.OffNames) / 41 >= party.Members.Count);
                if (!tail && prog[i] != bytes[i])
                    diff = i;
            }
            if (prog.Length != bytes.Length || diff >= 0)
                fails.Add($"case {n}: SAVGAM differs at {diff} (program {(diff >= 0 ? prog[diff] : -1)}, engine {(diff >= 0 ? bytes[diff] : -1)})");
            var dir = Directory.CreateTempSubdirectory("goldbox-save-");
            try
            {
                // stale party files the case left (CHRDAT<l><n>.ITM), then the engine's per-member save
                var before = Files(k.GetProperty("before"));
                Seed(dir.FullName, before, f => f.StartsWith("CHRDAT", StringComparison.Ordinal));
                PorParty.Save(party, dir.FullName, slot);
                for (int i = 1; i <= party.Members.Count; i++)
                {
                    string stem = PorSaveGame.Stem(slot, i);
                    string w = Rec(after[stem + ".SAV"]) + " / " + (after.TryGetValue(stem + ".ITM", out var it) ? Items(it) : "") + " / "
                               + (after.TryGetValue(stem + ".SPC", out var sp) ? Effects(sp) : "");
                    var eSav = File.ReadAllBytes(Path.Combine(dir.FullName, stem + ".SAV"));
                    var eItm = File.Exists(Path.Combine(dir.FullName, stem + ".ITM")) ? File.ReadAllBytes(Path.Combine(dir.FullName, stem + ".ITM")) : [];
                    var eSpc = File.Exists(Path.Combine(dir.FullName, stem + ".SPC")) ? File.ReadAllBytes(Path.Combine(dir.FullName, stem + ".SPC")) : [];
                    string g = Rec(eSav) + " / " + Items(eItm) + " / " + Effects(eSpc);
                    if (w != g)
                        fails.Add($"case {n} {stem}: program {w[..Math.Min(80, w.Length)]}…, engine {g[..Math.Min(80, g.Length)]}…");
                }
            }
            finally
            {
                dir.Delete(true);
            }
            // the roster deletes (the s61 option on): the program erases each member's .CHA / .ITM / .SPC present
            var rosterDir = Directory.CreateTempSubdirectory("goldbox-roster-");
            try
            {
                var before = Files(k.GetProperty("before"));
                Seed(rosterDir.FullName, before, f => !f.StartsWith("CHRDAT", StringComparison.Ordinal));
                deletes += new PorRoster(rosterDir.FullName).RemoveSaved(party.Members);
                var left = Present(rosterDir.FullName);
                var progLeft = after.Keys.Where(f => !f.StartsWith("CHRDAT", StringComparison.Ordinal) && !f.StartsWith("SAVGAM", StringComparison.Ordinal)).ToHashSet();
                if (!left.SetEquals(progLeft))
                    fails.Add($"case {n} roster: program left {string.Join(",", progLeft.Order())}, engine {string.Join(",", left.Order())}");
            }
            finally
            {
                rosterDir.Delete(true);
            }
        }
        Assert.True(n >= 100 && deletes > 100, $"{n} cases, {deletes} roster files removed");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    [OracleFact]
    public void The_game_load_0x1F5E8_loads_what_the_engine_loads()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var k in Cases("gameLoad"))
        {
            n++;
            char slot = k.GetProperty("slot").GetString()![0];
            var store = Files(k.GetProperty("store"));
            var save = new PorSaveGame(store[PorSaveGame.FileName(slot)]);
            var m = new EclMemory();
            save.ApplyTo(m);
            var z = k.GetProperty("zones");
            static string W(Span<ushort> s) => Convert.ToHexString(System.Runtime.InteropServices.MemoryMarshal.AsBytes(s));
            if (W(m.Cells4900) != z.GetProperty("49D2").GetString()!.ToUpperInvariant())
                fails.Add($"case {n}: $4900 cells differ");
            if (W(m.Cells6B00) != z.GetProperty("49D6").GetString()!.ToUpperInvariant())
                fails.Add($"case {n}: $6B00 cells differ {At(W(m.Cells6B00), z.GetProperty("49D6").GetString()!.ToUpperInvariant())}");
            if (W(m.Cells9700) != z.GetProperty("49DA").GetString()!.ToUpperInvariant())
                fails.Add($"case {n}: $9700 cells differ");
            if (Convert.ToHexString(m.ScriptArea) != z.GetProperty("49DE").GetString()!.ToUpperInvariant())
                fails.Add($"case {n}: the script area differs");
            var ds = k.GetProperty("ds");
            var pos = Hex(ds.GetProperty("6AAD"));
            string wp = $"{pos[0]},{pos[1]},{pos[2]},{pos[3]},{pos[4]} disk {Hex(ds.GetProperty("5376"))[0]} view {Hex(ds.GetProperty("49FA"))[0]} iface {Hex(ds.GetProperty("49F3"))[0]}";
            string gp = $"{save.X},{save.Y},{save.Facing},{save.WallAhead},{save.EventByte} disk {save.Disk} view {save.LocationType} iface {save.InterfaceState}";
            if (wp != gp)
                fails.Add($"case {n}: program {wp}, engine {gp}");
            var dir = Directory.CreateTempSubdirectory("goldbox-save-");
            try
            {
                Seed(dir.FullName, store, f => f.StartsWith("CHRDAT", StringComparison.Ordinal));
                var party = PorParty.Load(save, dir.FullName);
                PorParty.RefreshOnLoad(party, null); // the joins in party order (0x1F42C: icon slots); level stats trapped
                var prog = k.GetProperty("party").EnumerateArray().ToList();
                if (prog.Count != party.Members.Count)
                    fails.Add($"case {n}: {prog.Count} members loaded by the program, {party.Members.Count} by the engine");
                for (int i = 0; i < Math.Min(prog.Count, party.Members.Count); i++)
                {
                    var c = party.Members[i];
                    string w = Rec(Hex(prog[i].GetProperty("record"))) + " / " + Items([.. prog[i].GetProperty("items").EnumerateArray().SelectMany(Hex)])
                               + " / " + Effects([.. prog[i].GetProperty("effects").EnumerateArray().SelectMany(Hex)]);
                    string g = Rec(c.Record) + " / " + Items([.. c.Items.SelectMany(x => x)]) + " / " + Effects([.. c.Effects.SelectMany(x => x)]);
                    if (w != g)
                        fails.Add($"case {n} member {i}: {At(w, g)}");
                }
                if ((k.GetProperty("current").ValueKind == JsonValueKind.Null ? -1 : k.GetProperty("current").GetInt32()) != party.CurrentIndex)
                    fails.Add($"case {n}: current {k.GetProperty("current")}, engine {party.CurrentIndex}");
                // the load's roster deletes (option on): only for a member whose .CHA exists
                var rdir = Directory.CreateTempSubdirectory("goldbox-roster-");
                try
                {
                    Seed(rdir.FullName, store, f => !f.StartsWith("CHRDAT", StringComparison.Ordinal) && !f.StartsWith("SAVGAM", StringComparison.Ordinal));
                    new PorRoster(rdir.FullName).RemoveLoaded(party.Members);
                    var progLeft = Files(k.GetProperty("after")).Keys.Where(f => !f.StartsWith("CHRDAT", StringComparison.Ordinal) && !f.StartsWith("SAVGAM", StringComparison.Ordinal)).ToHashSet();
                    if (!Present(rdir.FullName).SetEquals(progLeft))
                        fails.Add($"case {n} roster: program left {string.Join(",", progLeft.Order())}, engine {string.Join(",", Present(rdir.FullName).Order())}");
                }
                finally
                {
                    rdir.Delete(true);
                }
            }
            finally
            {
                dir.Delete(true);
            }
        }
        Assert.True(n >= 100, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)));
    }
}

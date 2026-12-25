using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's four recalculations against the program itself: the private fixture <c>pod/program-v1.10/recalc.json.gz</c>
/// (<c>tools/scripts/pod_recalc_oracle.py</c>, docs/re/pod-characters.md section 7) holds made-up records, items, effects
/// and item-table entries, run by PoD <c>tpov_00e2:186e</c> (modes 0..5), <c>tpov_00ec:0ebf</c>, <c>tpov_0102:02f5</c>,
/// both in a row, the heal <c>tpov_00e2:212c</c> and Restoration <c>tpov_00bb:4eb8</c>. <see cref="PodRecalc"/> must leave the same record, lists,
/// equipment slots, undo calls and globals.
/// </summary>
public class PodRecalcTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "recalc.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/recalc.json.gz";
        }
    }

    private static readonly (int At, int Size)[] Pointers = [(0x143, 4), (0x1A7, 4), (0x1AB, 52), (0x1E3, 4), (0x1E7, 4)];

    private static List<byte[]> Hexes(JsonElement e) =>
        e.EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();

    /// <summary>PoD tpov_00e2:186e, tpov_00ec:0ebf, tpov_0102:02f5, tpov_00e2:212c and tpov_00bb:4eb8 on 2,100 cases.</summary>
    [OracleFact]
    public void Pod_recalculations_tpov_00e2_186e_tpov_00ec_0ebf_tpov_0102_02f5_and_heal_tpov_00e2_212c_match_the_program()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var fails = new List<string>();
        var counts = new Dictionary<string, int>();
        int faults = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string mode = k.GetProperty("mode").GetString()!;
            var seg = (byte[])ds.Clone();
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(seg, PodRecalc.ItemTable + 16 * int.Parse(t.Name));
            var log = new List<string>();
            var recalc = new PodRecalc(seg)
            {
                FaithfulConEffect = true, FaithfulAttackRate = true, ThiefDexAsProgram = true,
                Undo = (_, node) => log.Add($"undo {node[0]} 1"),
            };
            var r = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var items = Hexes(k.GetProperty("items"));
            var effects = Hexes(k.GetProperty("effects"));
            sbyte party = (sbyte)k.GetProperty("party_move").GetInt32();
            byte? al = null;
            switch (mode)
            {
                case "abilities":
                    recalc.Abilities(r, items, effects, (byte)k.GetProperty("ability").GetInt32());
                    break;
                case "stat":
                    recalc.Stat(r, items, effects, party);
                    break;
                case "class":
                    recalc.Class(r, items);
                    break;
                case "load":
                    recalc.Stat(r, items, effects, party);
                    recalc.Class(r, items);
                    break;
                case "restore":
                    PodRestoration.Restore(r, items, new PodTraining(seg), recalc);
                    break;
                case "heal":
                    al = PodRecalc.Heal(r, (byte)k.GetProperty("amount").GetInt32(), k.GetProperty("flag").GetInt32() != 0,
                        k.GetProperty("dsb880c").GetInt32() == 5) ? (byte)1 : (byte)0;
                    break;
            }
            if (k.TryGetProperty("fault", out _))
            {
                faults++; // the program's divide by zero (mode 4, no class level): the port leaves the record
                continue;
            }
            counts[mode] = counts.GetValueOrDefault(mode) + 1;
            string where = $"{mode} #{counts[mode]}";
            var want = Convert.FromHexString(k.GetProperty("after").GetString()!);
            foreach (var (at, size) in Pointers)
                Array.Clear(r, at, size);
            var diff = Enumerable.Range(0, want.Length).Where(i => want[i] != r[i]).ToList();
            if (diff.Count > 0)
                fails.Add($"{where}: record " + string.Join(",", diff.Take(8).Select(i => $"{i:X}:{want[i]:X2}/{r[i]:X2}")));
            string? Lists(string name, List<byte[]> mine, int next)
            {
                var w = Hexes(k.GetProperty(name));
                if (w.Count != mine.Count)
                    return $"{name} {w.Count}/{mine.Count}";
                for (int i = 0; i < w.Count; i++)
                    for (int b = 0; b < w[i].Length; b++)
                        if ((b < next || b >= next + 4) && w[i][b] != mine[i][b])
                            return $"{name}[{i}] +{b:X}: {w[i][b]:X2}/{mine[i][b]:X2}";
                return null;
            }
            if ((Lists("items_after", items, 0x2A) ?? Lists("effects_after", effects, 5)) is { } l)
                fails.Add($"{where}: {l}");
            var wantLog = k.GetProperty("log").EnumerateArray().Select(x => $"undo {x[1].GetInt32()} {x[2].GetInt32()}").ToList();
            if (!wantLog.SequenceEqual(log))
                fails.Add($"{where}: log [{string.Join(";", wantLog)}] / [{string.Join(";", log)}]");
            if (mode is "stat" or "load")
            {
                var eq = recalc.Equipment(r);
                var mine = Enumerable.Range(0, 13).Where(s => eq[s] is not null)
                    .ToDictionary(s => s, s => items.IndexOf(eq[s]!));
                var wantEq = k.GetProperty("equipment").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
                if (!mine.OrderBy(p => p.Key).SequenceEqual(wantEq.OrderBy(p => p.Key)))
                    fails.Add($"{where}: equipment");
                if (k.GetProperty("ds8514").GetInt32() != recalc.ReadiedWeight)
                    fails.Add($"{where}: DS:8514 {k.GetProperty("ds8514").GetInt32()}/{recalc.ReadiedWeight}");
                if (k.GetProperty("dsa7d4").GetInt32() != recalc.MovementCell)
                    fails.Add($"{where}: DS:A7D4 {k.GetProperty("dsa7d4").GetInt32()}/{recalc.MovementCell}");
            }
            if (mode == "heal" && k.GetProperty("al").GetInt32() != al)
                fails.Add($"{where}: AL {k.GetProperty("al").GetInt32()}/{al}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {counts.Values.Sum()} differ:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(counts.Values.Sum() >= 2000 && counts.GetValueOrDefault("restore") == 300, $"{counts.Values.Sum()} cases run, {faults} faults");
    }
    /// <summary>The program's data segment from the fixture, or null without it (other PoD tests wire lane R's ports
    /// with it: PoD Restoration tpov_00bb:4eb8 in the spell routine tests).</summary>
    internal static readonly Lazy<byte[]?> ProgramDs = new(() => File_ is null ? null : Ds());

    private static byte[] Ds()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        return Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
    }

    /// <summary>
    /// PoD's import <c>tpov_006e:10ba</c> (<see cref="PodSotsbImport"/>) with the three recalculations computed by
    /// <see cref="PodRecalc.ImportRecalcs"/> rather than replayed, against the import oracle's 600 cases
    /// (<c>sotsb_import.json.gz</c>) and the save-game branch's 300 (<c>member_load.json.gz</c>): the final record and
    /// lists equal the program's. The oracle's scripted HP drop (every fourth case, the first mode-4 call replaced) is
    /// applied the same way. Where the program's stale-tail bug lost the file's effects (fixed in the port) and one of
    /// them is one the recalculations read (0x0C, 0x26, 0x71, 0x27, 0x2A, 0x4A), the record may differ: those are
    /// counted, not compared; the others are compared without the effect list.
    /// </summary>
    [OracleFact]
    public void Pod_import_tpov_006e_10ba_with_the_recalculations_computed_matches_the_program()
    {
        var recalc = new PodRecalc(Ds()) { FaithfulConEffect = true, FaithfulAttackRate = true, ThiefDexAsProgram = true };
        var dir = Path.GetDirectoryName(File_!)!;
        int run = 0, skipped = 0;
        var fails = new List<string>();
        foreach (var (name, saved) in (ReadOnlySpan<(string, bool)>)[("sotsb_import.json.gz", false), ("member_load.json.gz", true)])
        {
            var path = Path.Combine(dir, name);
            if (!File.Exists(path))
                continue;
            using var gz = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gz);
            int n = 0;
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                n++;
                if (k.TryGetProperty("fault", out _))
                    continue;
                byte[]? Hex(string p) => k.GetProperty(p).ValueKind == JsonValueKind.Null ? null : Convert.FromHexString(k.GetProperty(p).GetString()!);
                var sfx = Hex("sfx") ?? [];
                var calls = k.GetProperty("calls").EnumerateArray().ToList();
                var lastRecount = calls.LastOrDefault(x => x.TryGetProperty("mode", out var m) && m.GetInt32() == 4);
                bool staleTail = !saved && sfx.Length >= 9 && lastRecount.ValueKind != JsonValueKind.Undefined
                    && lastRecount.GetProperty("after").GetProperty("effects").GetArrayLength() > 0;
                if (staleTail && Enumerable.Range(0, sfx.Length / 9).Any(i => sfx[i * 9] is 0x0C or 0x26 or 0x71 or 0x27 or 0x2A or 0x4A))
                {
                    skipped++;
                    continue;
                }
                int? drop = k.GetProperty("drop").ValueKind == JsonValueKind.Null ? null : k.GetProperty("drop").GetInt32();
                var inner = recalc.ImportRecalcs(faithful: true);
                var recalcs = new PodSotsbRecalcs
                {
                    Abilities = (c, mode) =>
                    {
                        if (drop is { } d && mode == 4)
                        {
                            c.Record[0xB2] = (byte)d; // the oracle's scripted first recount
                            drop = null;
                            return;
                        }
                        inner.Abilities!(c, mode);
                    },
                    Stats = inner.Stats,
                    ClassStats = inner.ClassStats,
                };
                var got = saved
                    ? PodSotsbImport.LoadSaved(Hex("who"), Hex("stf"), Hex("sfx"), recalcs)
                    : PodSotsbImport.Import(Hex("who"), Hex("stf"), Hex("sfx"), recalcs, dropBundles: true);
                run++;
                var res = k.GetProperty("result");
                var want = Convert.FromHexString(res.GetProperty("record").GetString()!);
                var r = (byte[])got.Record.Clone();
                foreach (var (at, size) in Pointers)
                {
                    Array.Clear(r, at, size);
                    Array.Clear(want, at, size);
                }
                var diff = Enumerable.Range(0, want.Length).Where(i => want[i] != r[i]).ToList();
                string? fail = diff.Count > 0 ? "record " + string.Join(",", diff.Take(8).Select(i => $"{i:X}:{want[i]:X2}/{r[i]:X2}")) : null;
                string? Lists(string field, List<byte[]> mine, int next)
                {
                    var w = Hexes(res.GetProperty(field));
                    if (w.Count != mine.Count)
                        return $"{field} {w.Count}/{mine.Count}";
                    for (int i = 0; i < w.Count; i++)
                        for (int b = 0; b < w[i].Length; b++)
                            if ((b < next || b >= next + 4) && w[i][b] != mine[i][b])
                                return $"{field}[{i}] +{b:X}: {w[i][b]:X2}/{mine[i][b]:X2}";
                    return null;
                }
                fail ??= Lists("items", got.Items, 0x2A) ?? (staleTail ? null : Lists("effects", got.Effects, 5));
                if (fail is not null)
                    fails.Add($"{name} case {n}: {fail}");
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {run} differ ({skipped} skipped):\n" + string.Join("\n", fails.Take(12)));
        Assert.True(run >= 800, $"{run} run, {skipped} skipped");
    }
    /// <summary>The game folder's recalculations (<see cref="GoldBox.Data.Pod.PodProgram.RecalcFor"/>: GAME.EXE's data
    /// segment and ITEMS at DS:94D6) read the oracle's bytes over the tables PoD tpov_0102:02f5 and tpov_00ec:0ebf read.</summary>
    [Support.PodFact]
    public void Pod_game_folder_recalc_reads_the_programs_tables()
    {
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(Support.PodData.Dir!);
        Assert.NotNull(recalc);
        if (File_ is null)
            return;
        var ds = Ds();
        var bad = Enumerable.Range(0x6500, 0x9CD6 - 0x6500).Where(i => recalc.D(i) != ds[i]).Take(5).ToList();
        Assert.True(bad.Count == 0, string.Join(",", bad.Select(i => $"DS:{i:X4}")));
    }
    /// <summary>PoD tpov_00e2:186e mode 4 at Constitution 20: the program appends effect 0x3E at each recount (original
    /// bug); the port adds it once (FaithfulConEffect false), the faithful port twice.</summary>
    [Fact]
    public void Pod_con_effect_0x3E_is_added_once()
    {
        foreach (var faithful in (bool[])[false, true])
        {
            var recalc = new PodRecalc(new byte[0x10000]) { FaithfulConEffect = faithful };
            var r = new byte[0x1FE];
            r[0x18] = 20;
            r[0x153] = 3;
            var effects = new List<byte[]>();
            recalc.Abilities(r, [], effects, 4);
            recalc.Abilities(r, [], effects, 4);
            Assert.Equal(faithful ? 2 : 1, effects.Count(e => e[0] == PodRecalc.ConEffect));
            r[0x18] = 19;
            recalc.Abilities(r, [], effects, 4);
            Assert.Equal(faithful ? 1 : 0, effects.Count(e => e[0] == PodRecalc.ConEffect));
        }
    }
    /// <summary>The character manager's SotSB → PoD move with the PoD folder's recalculations
    /// (<see cref="GoldBox.Data.Pod.PodProgram.RecalcFor"/>, what <c>transfer --to pod-dos --game DIR</c> passes): SotSB's
    /// shipped CHRDATA1..6 come over as PoD tpov_006e:10ba with tpov_00e2:186e, tpov_00ec:0ebf and tpov_0102:02f5 run
    /// (THAC0 base, AC, movement and saves filled in).</summary>
    [Fact]
    public void Pod_manager_move_runs_the_recalculations_of_the_pod_folder()
    {
        string? Dir(string v) => Environment.GetEnvironmentVariable(v) is { Length: > 0 } d && Directory.Exists(d) ? d : null;
        if (Dir("GOLDBOX_POD_DIR") is not { } pod || Dir("GOLDBOX_SOTSB_DIR") is not { } sotsb)
            return; // needs both game folders
        var recalcs = GoldBox.Data.Pod.PodProgram.RecalcFor(pod)!.ImportRecalcs();
        for (int n = 1; n <= 6; n++)
        {
            var (who, stf, sfx) = GoldBox.Characters.PodCharacterFiles.ReadSotsbFiles(
                GoldBox.Characters.PorCharacterFiles.Find(sotsb, $"CHRDATA{n}.SAV")!);
            var done = PodSotsbImport.Import(who, stf, sfx, recalcs);
            var moved = GoldBox.Characters.PodSotsbTransfer.Convert(who, stf, sfx, recalcs);
            var blank = (byte[])who.Clone();
            blank[0x6A] = 0;                                             // SotSB's THAC0 base (PoD 0xAC) and AC (0x1F2)
            blank[0x1AB] = 0;
            Assert.Equal(0, PodSotsbImport.Import(blank, stf, sfx).Record[0xAC]);
            var redone = PodSotsbImport.Import(blank, stf, sfx, recalcs);
            Assert.NotEqual(0, done.Record[0xAC]);                       // THAC0 base (tpov_0102:02f5)
            Assert.Equal(done.Record[0xAC], redone.Record[0xAC]);
            Assert.Equal(done.Record[0x1F2], redone.Record[0x1F2]);      // AC (tpov_00ec:0ebf)
            Assert.Equal(done.Items.Count, done.Record[0x1A6]);          // item count (tpov_00ec:0ebf)
            Assert.Equal(done.Record, moved.Record);
        }
    }
    /// <summary>The import's tail (PoD tpov_006e:1a51–:1a6a): a readied item the class may not use is unreadied by
    /// tpov_0102:02f5 after tpov_00ec:0ebf counted its hands; the fixed delegates run the stat pass again.</summary>
    [Fact]
    public void Pod_import_recalcs_rerun_after_an_unready()
    {
        var ds = new byte[0x10000];
        ds[PodRecalc.ItemTable + 0x10 * 16 + 1] = 2;      // type 0x10: two hands, table slot 0, usable by no class (+13 = 0)
        foreach (var faithful in (bool[])[true, false])
        {
            var c = new PodImportedCharacter { Record = new byte[0x1FE] };
            c.Record[0x153] = 1;
            var it = new byte[0x3F];
            it[0x2E] = 0x10;
            it[0x34] = 1;
            c.Items.Add(it);
            var recalcs = new PodRecalc(ds) { FaithfulAttackRate = true, ThiefDexAsProgram = true }.ImportRecalcs(faithful: faithful);
            recalcs.Stats!(c);
            Assert.Equal(2, c.Record[0x1DF]);
            recalcs.ClassStats!(c);
            Assert.Equal(0, it[0x34]);
            Assert.Equal(faithful ? 2 : 0, c.Record[0x1DF]);
        }
    }
}

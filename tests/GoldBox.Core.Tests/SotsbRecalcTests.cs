using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's LoadChar recalculations (<see cref="SotsbRecalc"/>: <c>tpov_0151:2141</c> and <c>tpov_0164:0366</c>,
/// docs/re/sotsb-save.md "The recalculations") against the program run under emulation
/// (<c>tools/scripts/sotsb_recalc_oracle.py</c>, private fixture <c>sotsb/program-v1.30/recalc.json</c>): random
/// records with items, item-table entries and effects, each routine alone and both in LoadChar's order.
/// </summary>
public class SotsbRecalcTests
{
    private const int Rec = 0x1B7;
    internal static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "recalc.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/recalc.json";
        }
    }

    [OracleFact]
    public void Recalculations_match_the_program() => MatchOracle(null);

    /// <summary>The same cases on the segment an imported module gives (<see cref="SotsbRecalcRules"/>: the rules files
    /// the import writes and the item types' class bits, decoded from the game folder's program as the import does).</summary>
    [OracleFact]
    public void Recalculations_from_the_rules_files_match_the_program()
    {
        if (SotsbData.Dir is null)
            return;
        Assert.True(MatchOracle(RulesSegment()) >= 900);
    }

    private static byte[] RulesSegment()
    {
        var program = SotsbProgram.Open(new SotsbContent(SotsbData.Dir!))!;
        var rules = SotsbProgramImport.Decode(program);
        var bits = SotsbRecalcRules.ClassBits(SotsbItemClassBits.Read(ReadDir("START.EXE")!))!;
        return SotsbRecalcRules.Segment(rules, bits, SotsbProgramImport.RecalcCells(rules, program.Program.Ds))!;
    }

    /// <summary>The rules segment holds the program's bytes over every table the recalculations index in range (THAC0
    /// levels 0..18, saves, thief rows, the slot gains of levels 2..18, the spell table, the class bits).</summary>
    [SotsbFact]
    public void The_rules_segment_holds_the_program_tables()
    {
        var ds = SotsbProgram.Open(new SotsbContent(SotsbData.Dir!))!.Program.Ds;
        var rs = RulesSegment();
        (int At, int Length)[] spans =
        [
            (SotsbRecalc.Thac0, 7 * 19), (SotsbRecalc.ClassItemBits, 7), (SotsbRecalc.ThiefBase + 9, 18 * 8),
            (SotsbRecalc.ThiefRace + 1, 7 * 8 - 1), (SotsbRecalc.ThiefDex + 9 * 5 + 1, 10 * 5 - 1),
            (SotsbRecalc.Saves + 5, 7 * 0x5A - 5), (SotsbRecalc.ClericGain + 2 * 7 + 1, 17 * 7),
            (SotsbRecalc.PaladinGain + 9 * 7 + 1, 10 * 7), (SotsbRecalc.RangerGain + 8 * 7 + 1, 11 * 7),
            (SotsbRecalc.MageGain + 2 * 7 + 1, 17 * 7), (SotsbRecalc.Spells + 16, SotsbRecalc.SpellCount * 16),
        ];
        foreach (var (at, n) in spans)
            for (int i = at; i < at + n; i++)
                Assert.True(ds[i] == rs[i], $"DS:{i:X4}: rules {rs[i]:X2}, program {ds[i]:X2}");
    }

    /// <summary>Runs the oracle's cases on <paramref name="segment"/> (null: the dump of the program's DS); returns the
    /// number of cases.</summary>
    internal static int MatchOracle(byte[]? segment)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var root = doc.RootElement;
        var dump = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        int dsBase = root.GetProperty("ds_base").GetInt32();
        var failures = new List<string>();
        var counts = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var ds = new byte[0x10000];
            if (segment is null)
                dump.CopyTo(ds, dsBase);
            else
                segment.CopyTo(ds, 0);
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(ds, SotsbRecalc.ItemTable + 16 * int.Parse(t.Name));
            var recalc = new SotsbRecalc(ds) { FaithfulHumanThiefRow = true, FaithfulAttackRate = true, ThiefDexAsProgram = true }; // the program's row 6
            var before = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var c = new EclCharacter(before, Rec);
            foreach (var it in k.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            string mode = k.GetProperty("mode").GetString()!;
            counts[mode] = counts.GetValueOrDefault(mode) + 1;
            if (mode is "stat" or "load")
                recalc.Stat(c, (ushort)k.GetProperty("party_move").GetInt32());
            if (mode is "class" or "load")
                recalc.Class(c);

            var want = before.ToArray();
            foreach (var p in k.GetProperty("record_changed").EnumerateObject())
                want[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
            var diffs = Enumerable.Range(0, Rec)
                .Where(i => i is not (>= 0x161 and < 0x199) and not (>= 0xFB and < 0xFF) && c.Record[i] != want[i])
                .Select(i => $"{i:X}: {c.Record[i]:X2} want {want[i]:X2}").ToList();
            var eq = recalc.Equipment(c);
            var wantEq = new int?[13];
            foreach (var p in k.GetProperty("equipment").EnumerateObject())
                wantEq[int.Parse(p.Name)] = p.Value.GetInt32();
            for (int s = 0; s < 13; s++)
            {
                int? got = eq[s] is { } item ? c.Items.IndexOf(item) : null;
                if (mode != "class" && got != wantEq[s])
                    diffs.Add($"slot {s}: {got} want {wantEq[s]}");
            }
            int idx = 0;
            foreach (var ra in k.GetProperty("readied_after").EnumerateArray())
            {
                if (c.Items[idx][0x34] != ra.GetInt32())
                    diffs.Add($"item {idx} readied {c.Items[idx][0x34]} want {ra.GetInt32()}");
                idx++;
            }
            if (mode != "class" && recalc.ReadiedWeight != k.GetProperty("ds64da").GetInt32())
                diffs.Add($"DS:64DA {recalc.ReadiedWeight} want {k.GetProperty("ds64da").GetInt32()}");
            if (diffs.Count > 0)
                failures.Add($"case {n} ({mode}): {string.Join("; ", diffs.Take(8))}");
        }
        Assert.True(counts.GetValueOrDefault("stat") >= 100 && counts.GetValueOrDefault("class") >= 100
                    && counts.GetValueOrDefault("load") >= 100, "too few cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} cases differ:\n" + string.Join("\n", failures.Take(15)));
        return n;
    }

    private static byte[]? ReadDir(string name) =>
        Directory.EnumerateFiles(SotsbData.Dir!).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name,
            StringComparison.OrdinalIgnoreCase)) is { } p ? File.ReadAllBytes(p) : null;

    /// <summary>Original bug (user s160): the race table's row 6 (Human) holds Curse's Half-Orc row; the port gives a
    /// human no race adjustment unless FaithfulHumanThiefRow, which reads the row as the program does.</summary>
    [Fact]
    public void A_human_thief_gets_no_race_adjustment_unless_faithful()
    {
        var ds = new byte[0x10000];
        for (int s = 1; s <= 8; s++)
        {
            ds[SotsbRecalc.ThiefBase + 8 * 1 + s] = 30;                                    // level 1
            ds[SotsbRecalc.ThiefRace + 8 * SotsbRecalc.HumanRace + s] = (byte)(s % 2 == 0 ? 5 : 0xFB); // +5 / -5
            ds[SotsbRecalc.ThiefRace + 8 * 3 + s] = 2;                                    // another race keeps its row
        }
        byte[] Record(byte race)
        {
            var r = new byte[Rec];
            r[0x6B] = race;
            r[0x117] = 1;
            return r;
        }
        var human = Record(SotsbRecalc.HumanRace);
        new SotsbRecalc(ds).ThiefSkills(human);
        Assert.All(Enumerable.Range(1, 8), s => Assert.Equal(30, human[0xF2 + s]));
        var faithful = Record(SotsbRecalc.HumanRace);
        new SotsbRecalc(ds) { FaithfulHumanThiefRow = true }.ThiefSkills(faithful);
        Assert.Equal(25, faithful[0xF3]);
        Assert.Equal(35, faithful[0xF4]);
        var other = Record(3);
        new SotsbRecalc(ds).ThiefSkills(other);
        Assert.Equal(32, other[0xF3]);
    }

    [SotsbFact]
    public void The_program_folder_gives_the_recalculations()
    {
        var recalc = SotsbProgram.RecalcFor(new SotsbContent(SotsbData.Dir!));
        Assert.NotNull(recalc);
        Assert.Null(SotsbProgram.RecalcFor(SotsbData.Open())); // a PoR-profiled folder is not SotSB's
    }

    /// <summary>The shipped save's members as the game wrote them are what its own recalculations give: LoadChar's
    /// two routines change no record byte (the list and equipment pointers aside, and 0x6D, the loader's own flag).</summary>
    [SotsbFact]
    public void The_loader_recalculations_keep_the_shipped_records() =>
        KeepsTheShippedRecords(SotsbProgram.RecalcFor(new SotsbContent(SotsbData.Dir!))!);

    /// <summary>LoadChar's pair on the shipped save's members (SAVGAMA) leaves each record as its file holds it.</summary>
    internal static void KeepsTheShippedRecords(SotsbRecalc recalc)
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Sotsb13), new ScriptedEclHost { StopWhenInputMissing = true });
        recalc.Attach(vm);
        var sg = SotsbSaveGame.Open(Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT"));
        sg.ApplyTo(vm, ReadDir);
        Assert.DoesNotContain(vm.Diagnostics, d => d.Contains("2141") || d.Contains("0366"));
        var party = vm.Memory.Party!;
        Assert.Equal(6, party.Members.Count);
        var diffs = new List<string>();
        foreach (var (c, stem) in party.Members.Zip(sg.PartyFileStems))
        {
            var file = ReadDir(stem + SotsbSaveGame.RecordExtension)!;
            for (int i = 0; i < Rec; i++)
                if (i is not (0x6D or (>= 0xFB and < 0xFF) or (>= 0x161 and < 0x199) or (>= 0x19D and < 0x1A5))
                    && c.Record[i] != file[i])
                    diffs.Add($"{stem} {i:X}: {c.Record[i]:X2} file {file[i]:X2}");
        }
        Assert.True(diffs.Count == 0, string.Join("\n", diffs.Take(30)));
    }

    /// <summary>
    /// The original bug "Stats of an unreadied item" (docs/re/original-bugs.md), as in Curse: LoadChar's class pass
    /// unreadies a weapon the fighter cannot use after the stat pass counted it. Faithful: the record keeps the weapon's
    /// hands and damage; fixed: both run again and a second load changes nothing.
    /// </summary>
    [Fact]
    public void A_load_that_unreadies_an_item_recounts_the_stats_when_fixed()
    {
        var ds = new byte[0x10000];
        ds[SotsbRecalc.ClassItemBits + 2] = 8;                  // fighter's usability bit
        int t = 5, e = SotsbRecalc.ItemTable + 16 * t;
        ds[e + 0] = 0;                                         // slot 0: weapon
        ds[e + 1] = 1;                                         // one hand
        ds[e + 11] = 6;                                        // damage bonus
        ds[e + 13] = 1;                                        // magic-user only
        EclCharacter Make()
        {
            var c = new EclCharacter(new byte[Rec], Rec);
            c[0x113] = 5;                                      // fighter level 5
            c[0x6B] = 1;
            var it = new byte[0x43];
            it[0x2E] = (byte)t;
            it[0x34] = 1;
            c.Items.Add(it);
            return c;
        }
        var recalc = new SotsbRecalc(ds);
        var faithful = Make();
        recalc.Load(faithful, 0, fixStatsAfterUnready: false);
        Assert.Equal(0, faithful.Items[0][0x34]);
        Assert.Equal(1, faithful[0x199]);                      // the unreadied weapon's hand still counted
        Assert.Equal(6, faithful[0x1B3]);

        var fixedC = Make();
        recalc.Load(fixedC, 0, fixStatsAfterUnready: true);
        Assert.Equal(0, fixedC.Items[0][0x34]);
        Assert.Equal(0, fixedC[0x199]);
        var again = fixedC.Record.ToArray();
        recalc.Load(fixedC, 0, fixStatsAfterUnready: true);
        Assert.Equal(again, fixedC.Record);
    }
}

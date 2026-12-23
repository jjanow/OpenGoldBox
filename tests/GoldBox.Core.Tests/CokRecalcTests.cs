using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's record recalculations (<see cref="CokRecalc"/>: <c>tpov_00e6:0d20</c> and <c>tpov_00f7:0433</c>,
/// docs/re/cok-rules.md "The recalculations") against the program run under emulation
/// (<c>tools/scripts/cok_recalc_oracle.py</c>, private fixture <c>cok/program-v1.2/recalc.json</c>): random records
/// with items and item-table entries, each routine alone and both in LoadChar's order.
/// </summary>
public class CokRecalcTests
{
    private const int Rec = 0x199;
    internal static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "recalc.json");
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
                Skip = "needs the private fixture cok/program-v1.2/recalc.json";
        }
    }

    [OracleFact]
    public void Recalculations_match_the_program()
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
            dump.CopyTo(ds, dsBase);
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(ds, CokRecalc.ItemTable + 16 * int.Parse(t.Name));
            // ThiefResidue 7: the stack word the program leaves there
            var recalc = new CokRecalc(ds) { ThiefResidue = 7, FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, ThiefDexAsProgram = true };
            var before = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var c = new EclCharacter(before.ToArray(), Rec, CreatureLayout.Cok);
            foreach (var it in k.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            string mode = k.GetProperty("mode").GetString()!;
            counts[mode] = counts.GetValueOrDefault(mode) + 1;
            if (mode is "stat" or "load")
                recalc.Stat(c);
            if (mode is "class" or "load")
                recalc.Class(c);

            var want = before.ToArray();
            foreach (var p in k.GetProperty("record_changed").EnumerateObject())
                want[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
            var diffs = Enumerable.Range(0, Rec)
                .Where(i => i is not (>= 0x143 and < 0x17B) && c.Record[i] != want[i])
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
            if (mode != "class" && recalc.ReadiedWeight != k.GetProperty("ds483c").GetInt32())
                diffs.Add($"DS:483C {recalc.ReadiedWeight} want {k.GetProperty("ds483c").GetInt32()}");
            if (diffs.Count > 0)
                failures.Add($"case {n} ({mode}): {string.Join("; ", diffs.Take(8))}");
        }
        Assert.True(counts.GetValueOrDefault("stat") >= 100 && counts.GetValueOrDefault("class") >= 100
                    && counts.GetValueOrDefault("load") >= 100, "too few cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} cases differ:\n" + string.Join("\n", failures.Take(25)));
    }

    /// <summary>The kit from the game folder recalculates through <see cref="CokRecalc"/> (the fight's
    /// <see cref="FightKit.Recalculate"/>): the shipped party, saved after LoadChar's pair, comes out of it as it went in
    /// (the list pointers and known-spell flags the slot pass adds aside) but for the thief skills, 7 lower: the program's stray bonus (the shipped thief
    /// CHRDATA4 carries it) is fixed to 0 (docs/re/original-bugs.md "CoK thief skills"); Stat rebuilt the equipment
    /// pointers.</summary>
    [CokFact]
    public void The_kit_recalculates_the_shipped_party_as_the_game_saved_it()
    {
        var fx = new CokFightFixture();
        Assert.NotNull(fx.Kit.CokRecalc);
        foreach (var c in fx.Party)
        {
            var before = c.Record.ToArray();
            fx.Kit.Recalculate!(c);
            var diffs = Enumerable.Range(0, Rec).Where(i => i is not (>= 0x143 and < 0x17B) && c.Record[i] != before[i]
                    && !(i is >= 0xDB and <= 0xE2 && (c.Record[i] == (byte)(before[i] - 7 + RowFix(c, i - 0xDA))
                                                      || c.Record[i] == 0))
                    // a known-spell flag the slot pass sets (the shipped cleric CHRDATA5 lacks spell 8, which the
                    // game's own LoadChar gives it too)
                    && !(i is >= 0x63 and < 0xCE && before[i] == 0 && c.Record[i] == 1))
                .Select(i => $"{i:X}: {c.Record[i]:X2} was {before[i]:X2}").ToList();
            Assert.True(diffs.Count == 0, $"{c.Name}: {string.Join("; ", diffs)}");
            Assert.Equal(c.Items.Any(it => it[0x34] != 0), fx.Kit.CokRecalc!.Equipment(c).Any(e => e is not null));
        }
    }

    /// <summary>What the race-row fix changes in thief skill <paramref name="k"/> (1..8) of a shipped member: the kender
    /// MOLLY reads the halfling row instead of the half-orc row (DS:3970 rows 4 and 5, Curse's values); the others are
    /// no thieves or read rows the shipped data never shows.</summary>
    private static int RowFix(EclCharacter c, int k)
    {
        sbyte[] halfOrc = [-5, 5, 5, 0, 0, 5, 5, -10], halfling = [5, 5, 5, 10, 15, 5, -15, -5];
        return c.Record[0x5A] == 5 ? halfling[k - 1] - halfOrc[k - 1] : 0;
    }

    /// <summary>The CoK thief race rows (original bug, docs/re/original-bugs.md "CoK thief race rows"): DS:3970 holds
    /// Curse's rows (dwarf, elf, gnome, half-elf, halfling, half-orc, human); each CoK race reads its Curse row unless
    /// <see cref="CokRecalc.FaithfulThiefRaceRows"/>, which reads row = race as the program does.</summary>
    [Theory]
    [InlineData(0, false, 1)] // Silvanesti: elf
    [InlineData(1, false, 1)] // Qualinesti: elf
    [InlineData(2, false, 3)] // half-elf
    [InlineData(3, false, 0)] // mountain dwarf: dwarf
    [InlineData(4, false, 0)] // hill dwarf: dwarf
    [InlineData(5, false, 4)] // kender: halfling
    [InlineData(6, false, 6)] // human
    [InlineData(7, false, 7)] // monster: read past the rows, as the program does
    [InlineData(0, true, 0)]
    [InlineData(5, true, 5)]
    [InlineData(6, true, 6)]
    public void Thief_race_rows_read_the_matching_curse_row_unless_faithful(int race, bool faithful, int row)
    {
        var ds = new byte[0x10000];
        for (int off = 1; off <= 8 * 8; off++)
            ds[CokRecalc.ThiefRace + off] = (byte)off; // row r, skill k: 8r + k
        for (int k = 1; k <= 8; k++)
            ds[CokRecalc.ThiefBase + 8 * 3 + k] = 100; // level 3's base (below the race table)
        var r = new byte[Rec];
        r[0x5A] = (byte)race;
        r[0xFF] = 3;
        r[0x17] = 100; // a Dexterity row past the tables: all zero here
        var c = new EclCharacter(r, Rec, CreatureLayout.Cok);
        new CokRecalc(ds) { FaithfulThiefRaceRows = faithful }.Class(c);
        for (int k = 1; k <= 8; k++)
        {
            Assert.Equal(100 + 8 * row + k, c.Record[0xDA + k]);
        }
        Assert.Equal(row, faithful ? race : CokRecalc.ThiefRaceRow((sbyte)race));
    }

    /// <summary>Original bugs (Curse's, in CoK too): the stray bonus (7 in the program, 0 here) and an item of kind 0x0B's
    /// +5 carried past the first two skills (here only on them unless FaithfulSpecialBonus).</summary>
    [Theory]
    [InlineData(false, 0, 5, 0)]
    [InlineData(true, 7, 5, 5)]
    public void Thief_skill_bonuses_are_fixed_unless_faithful(bool faithful, int residue, int first, int third)
    {
        var r = new byte[Rec];
        r[0xFF] = 10; // thief level
        var c = new EclCharacter(r, Rec, CreatureLayout.Cok);
        var item = new byte[0x3F];
        item[0x34] = 1;
        item[0x3E] = 0x8B;
        c.Items.Add(item);
        var recalc = new CokRecalc(new byte[0x10000]) { ThiefResidue = (byte)residue, FaithfulSpecialBonus = faithful };
        recalc.Class(c);
        Assert.Equal(first, c.Record[0xDB]);
        Assert.Equal(first, c.Record[0xDC]);
        Assert.Equal(third, c.Record[0xDD]);
    }
}

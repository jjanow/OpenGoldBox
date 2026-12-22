using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// DQK v1.1's program tables (docs/re/dqk-program-tables.md): each named by the instruction that reads it, decoded under
/// <c>dqk-1.1</c>, encoded back to the program's bytes, and compared with DKoK's where the rules did not change.
/// <c>GOLDBOX_DQK_DIR</c>; skipped without.
/// </summary>
public sealed class DqkProgramTests
{
    private static readonly Lazy<DqkProgram> Queen = new(() => DqkProgram.Open(DqkData.Open())!);
    private static readonly Lazy<PorRulesSet> Rules = new(() => DqkProgramImport.Decode(Queen.Value));

    [DqkFact]
    public void Every_table_is_named_by_its_reader()
    {
        Assert.Equal(new DqkProgramOffsets(0x27E9, 0x25C7, 0x3F55, 0x0852, 0x028C, 0x0847, 0x0B96, 0x6359, 0x13CC, 0x16CE, 0x63F3,
            0x640A, 0x6425, 0x64B5, 0x64ED, 0x0328, 0x17DC, 0x5A6A, 0x5DB4), Queen.Value.Offsets);
        Assert.Equal(PorRulesProfiles.Dqk11, PorRulesProfiles.ForRules(GoldBox.Data.Games.GameProfiles.Dqk.Rules));
    }

    [Fact]
    public void Another_program_gives_nothing()
    {
        Assert.Null(new DqkProgram(new byte[DqkProgram.V11Size]).Offsets);
        var p = new DqkProgram([1, 2, 3]);
        Assert.Null(p.SpellNames());
        Assert.Empty(p.ItemWords());
        Assert.True(DqkProgramImport.Decode(p).IsEmpty);
    }

    [DqkFact]
    public void Every_document_rebuilds_the_program_bytes()
    {
        var ds = Queen.Value.Ds.ToArray();
        var present = Rules.Value.Present().ToList();
        Assert.Equal(PorRulesProfiles.Dqk11.RequiredFiles.Order(), present.Select(p => p.Path).Order());
        var owned = new HashSet<int>();
        foreach (var (path, doc) in present)
        {
            var bytes = PorRulesTables.Encode(doc);
            Assert.NotEmpty(bytes);
            Assert.All(bytes, kv => Assert.True(ds[kv.Key] == kv.Value, $"{path} DS:{kv.Key:X4}"));
            Assert.All(bytes, kv => Assert.True(owned.Add(kv.Key), $"{path} DS:{kv.Key:X4} is another file's"));
        }
        // Together with recalc.json the windows are whole.
        foreach (var run in DqkProgramImport.Cells(Rules.Value, ds).Runs)
        {
            var bytes = Convert.FromHexString(run.Bytes);
            Assert.Equal(ds.AsSpan(run.DsOffset, bytes.Length).ToArray(), bytes);
            owned.UnionWith(Enumerable.Range(run.DsOffset, bytes.Length));
        }
        Assert.All(DqkProgramImport.Windows, w => Assert.All(Enumerable.Range(w.Start, w.End - w.Start), a => Assert.Contains(a, owned)));
    }

    [DqkFact]
    public void Levels_run_past_18()
    {
        var xp = Rules.Value.Experience!;
        Assert.Equal(11, xp.Classes.Count);
        Assert.Equal([2001, 4001, 8001], xp.Classes[2].Levels.Take(3));
        // The increment is the step the tabled levels end with; the Crown and Sword knights have the Rose's.
        Assert.Equal([500000, 500000, 500000], xp.Increments!.PerLevel[3..6]);
        Assert.All(xp.Classes.Where(c => c.Class is not (3 or 4)), c => Assert.Equal(c.Levels[^1] - c.Levels[^2], xp.Increments!.PerLevel[c.Class]));
        var slots = Rules.Value.LevelStats!.SlotGains!;
        Assert.Equal([0, 1, 4, 5, 6, 7, 8, 10], slots.Select(s => s.Class));
        Assert.All(slots, s => Assert.Equal(29, s.Levels.Count));
        int First(int row) => slots.Single(s => s.Class == row).Levels.First(l => l.Gains.Any(v => v > 0)).Level;
        Assert.Equal((6, 8, 9), (First(4), First(6), First(10))); // Sword knight, ranger, paladin, as DKoK
        Assert.All(slots, s => Assert.All(s.Levels.Zip(s.Levels.Skip(1)), p =>
            Assert.True(p.Second.Gains.Sum() >= p.First.Gains.Sum(), $"row {s.Class} level {p.Second.Level}")));
        // The program's own gap: no saving throws for levels 19..21 (docs/re/original-bugs.md).
        Assert.All(Rules.Value.LevelStats.Saves.Classes, c =>
        {
            Assert.All(c.Levels.Take(18), l => Assert.True(l.Spell > 0));
            Assert.All(c.Levels.Skip(18), l => Assert.Equal(0, l.Spell + l.Breath + l.Paralyzation + l.Petrification + l.RodStaffWand));
        });
    }

    [DqkFact]
    public void The_rules_that_did_not_change_are_dkoks()
    {
        if (DkkData.Dir is null)
            return;
        var dkk = DkkProgramImport.Decode(DkkProgram.Open(DkkData.Open())!);
        Assert.Equal(dkk.TurnUndead!.Rows.Select(r => r.Columns), Rules.Value.TurnUndead!.Rows.Select(r => r.Columns));
        Assert.Equal(dkk.LevelStats!.ThiefRace.Races, Rules.Value.LevelStats!.ThiefRace.Races);
        Assert.Equal(dkk.LevelStats.ThiefDex.Dexterity, Rules.Value.LevelStats.ThiefDex.Dexterity);
        for (int r = 0; r < 11; r++)
            Assert.All(dkk.Experience!.Classes[r].Levels.Zip(Rules.Value.Experience!.Classes[r].Levels).Where(p => p.First != -1),
                p => Assert.Equal(p.First, p.Second));
        // The same spell under the same id keeps its area and save (cleric's first).
        var (a, b) = (dkk.Spells!.Spells[0], Rules.Value.Spells!.Spells[0]);
        Assert.Equal(a, b);
    }

    [DqkFact]
    public void Races_kits_and_names_read()
    {
        var races = Rules.Value.Creation!.ClassesByRace.Races;
        Assert.Equal([0, 3, 6], races.Where(r => r.Classes.Contains(3)).Select(r => r.Race)); // the paladin
        Assert.Equal([0, 2, 5, 6, 4, 1, 3], races[6].Classes);                                // a human: every single class
        var names = Queen.Value.SpellNames()!;
        Assert.Equal(DqkProgram.SpellCount, names.Count);
        Assert.Equal("Bless", names[0]);
        var words = Queen.Value.ItemWords();
        Assert.Contains("Dragonlance", words.Values);
        // Every name word of the item templates is one of the list.
        var files = DqkData.Open();
        var templates = files.Read("ITEM.DAT")!;
        for (int at = 0; at + 17 <= templates.Length; at += 17)
        {
            var t = new byte[17];
            GoldBox.Core.Ecl.DqkRecord.TemplateFromFile(templates.AsSpan(at, 17)).CopyTo(t, 0);
            if (t[0] == 0xFF)
                continue;
            Assert.All(t[1..4], word => Assert.InRange(word, 0, DqkProgram.ItemWordCount));
        }
    }
}

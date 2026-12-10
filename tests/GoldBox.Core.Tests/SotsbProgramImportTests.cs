using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's program tables and texts (docs/re/sotsb-program-tables.md): every table located through its readers, the
/// text catalogue, and the decoded rules files, checked against the program's bytes and, where the two games share a
/// table's cells, against Curse's.
/// </summary>
public sealed class SotsbProgramImportTests
{
    private static readonly Lazy<SotsbProgram> Blades = new(() => SotsbProgram.Open(SotsbData.Open())!);
    private static readonly Lazy<CotabProgram?> Curse = new(() =>
        CotabData.Dir is { } d ? CotabProgram.Open(new CotabGameDirectory(d)) : null);

    [SotsbFact]
    public void Every_table_is_located()
    {
        var o = Blades.Value.Offsets;
        Assert.Equal(0x449D, o.Spells);
        Assert.Equal(0x348B, o.SpellNames);
        Assert.Equal(117, o.SpellCount);
        Assert.Equal(0x0F0D, o.ItemWords);
        Assert.Equal(125, o.ItemWordCount);
        Assert.Equal(0x0A28, o.RandomItems);
        Assert.Equal(0x5064, o.Experience);
        Assert.Equal(0xBB, o.ExperienceStride);
        Assert.Equal(0x4DFF, o.ClassesByRace);
        var l = Assert.IsType<SotsbLevelTables>(o.LevelTables);
        Assert.Equal((0x4C0C, 0x5592, 0x4CAD, 0x4D3D, 0x4D48), (l.Thac0, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex));
        Assert.Equal([0x50A1, 0x52D2, 0x538D, 0x5448], l.SlotTables);
        // The slot tables are the tails of the experience rows of classes 0, 3, 4, 5 (row + 76 = table + 15), as Curse's.
        int[] classes = [0, 3, 4, 5];
        for (int i = 0; i < 4; i++)
            Assert.Equal(0x5064 + 0xBB * classes[i] + 19 * 4, l.SlotTables[i] + 15);
        // The tables lie in their order without overlapping: THAC0 (7 × 19) ends before the thief base.
        Assert.True(l.Thac0 + 7 * 19 <= l.ThiefBase);
        Assert.True(o.Experience + 7 * 0xBB <= l.Saves);
    }

    [SotsbFact]
    public void The_catalogue_reads_every_key()
    {
        var p = Blades.Value;
        var texts = p.Texts();
        var words = p.ItemWords();
        Assert.Equal(SotsbTextCatalog.Overlay.Count + SotsbTextCatalog.Image.Count + words.Count, texts.Count);
        Assert.Equal(378, SotsbTextCatalog.Overlay.Count);
        Assert.Equal(95, SotsbTextCatalog.Image.Count);
        Assert.Equal(11, SotsbTextCatalog.OwnKeys.Count);
        Assert.Equal(SotsbTextCatalog.Overlay.Count + SotsbTextCatalog.Image.Count - 11, SotsbTextCatalog.PairedWithCotab);
        Assert.All(texts.Values, s => Assert.False(string.IsNullOrEmpty(s)));
        Assert.InRange(words.Count, 115, 125);
        Assert.All(words.Values, w => Assert.InRange(w.Length, 1, 20));
        // Every key is Curse's or SotSB's own; no PoR-only key.
        Assert.All(SotsbTextCatalog.Overlay.Keys.Concat(SotsbTextCatalog.Image.Keys), k =>
            Assert.True(SotsbTextCatalog.OwnKeys.Contains(k) || CotabTextCatalog.Overlay.ContainsKey(k) || CotabTextCatalog.Image.ContainsKey(k), k));
        // The start menu: thirteen entries (DS:06C0 + 42·i), Curse's twelve keys plus the one SotSB adds.
        var menu = Enumerable.Range(0, 12).Select(i => SotsbTextCatalog.Image["PartyMsg.MenuEntry" + i]).Append(SotsbTextCatalog.Image[SotsbTextCatalog.MenuInputKey]);
        Assert.Equal(Enumerable.Range(0, 13).Select(i => SotsbTextCatalog.DataSegmentImage + 0x6C0 + 42 * i), menu.Order());
        // The names a record byte indexes: races string[8] (9 bytes), classes 27, as their readers.
        Assert.Equal(SotsbTextCatalog.DataSegmentImage + 0xD71 + 9 * 7, SotsbTextCatalog.Image["PartyMsg.Race7"]);
        Assert.Equal(SotsbTextCatalog.DataSegmentImage + 0xB8B + 27 * 17, SotsbTextCatalog.Image["PartyMsg.Class17"]);
        Assert.Equal("Elf", texts["PartyMsg.Race1"]); // SotSB's race order differs from Curse's (Curse 1 = Dwarf)
        Assert.EndsWith("Level", texts[SotsbTextCatalog.SpellLevelWordKey], StringComparison.Ordinal);
        Assert.Equal("1st", texts[SotsbTextCatalog.SpellOrdinalKey + 1]);
        var spells = p.SpellNames()!;
        Assert.Equal(117, spells.Count);
        Assert.All(spells, s => Assert.InRange(s.Length, 1, 34));
    }

    [SotsbAndCotabFact]
    public void The_text_keys_SotSB_shares_with_Curse_read_Curses_text()
    {
        var c = Curse.Value!;
        var mine = Blades.Value.Texts();
        var theirs = c.Texts();
        foreach (var k in SotsbTextCatalog.Overlay.Keys)
            Assert.Equal(theirs[k], mine[k]);
    }

    [SotsbFact]
    public void The_rules_files_decode_and_rebuild_the_program_bytes()
    {
        var p = Blades.Value;
        var set = SotsbProgramImport.Decode(p);
        var ds = p.Program.Ds.ToArray();
        Assert.Equal(PorRulesProfiles.Sotsb13.RequiredFiles.Order(), set.Present().Select(x => x.Path).Order());
        foreach (var (path, doc) in set.Present())
        {
            Assert.Equal("sotsb-1.3", ((dynamic)doc).Profile);
            Assert.All(PorRulesTables.Encode(doc), kv => Assert.Equal(ds[kv.Key], kv.Value));
        }
        // No two files own the same byte.
        var owned = new HashSet<int>();
        foreach (var (_, doc) in set.Present())
            Assert.All(PorRulesTables.Encode(doc).Keys, k => Assert.True(owned.Add(k), $"DS:{k:X4} owned twice"));
        Assert.Equal(117, set.Spells!.Spells.Count);
        Assert.Equal(7, set.Experience!.Classes.Count);
        Assert.Equal(17, set.Experience.Classes[0].Levels.Length); // levels 2..18
        Assert.Equal(7, set.LevelStats!.Thac0.Classes.Count);
        Assert.Equal(19, set.LevelStats.Thac0.Classes[0].Levels.Length);
        Assert.Equal(18, set.LevelStats.Saves.Classes[0].Levels.Count);
        Assert.Equal(18, set.LevelStats.ThiefBase.Levels.Count);
        Assert.Equal(6, set.LevelStats.ThiefRace.Races.Count);
        Assert.Null(set.LevelStats.SlotGains);
        Assert.Equal("sotsb-1.3", GameProfiles.Sotsb.Rules);
    }

    [SotsbAndCotabFact]
    public void The_cells_SotSB_shares_with_Curse_hold_Curses_values()
    {
        var c = Curse.Value!;
        var mine = SotsbProgramImport.Decode(Blades.Value);
        var theirs = CotabProgramImport.Decode(c);
        // Experience: Curse's rows stop at level 12 (−1 past a class's last level); below that the values agree.
        for (int cl = 0; cl < 7; cl++)
            for (int i = 0; i < theirs.Experience!.Classes[cl].Levels.Length; i++)
                if (theirs.Experience.Classes[cl].Levels[i] != -1)
                    Assert.Equal(theirs.Experience.Classes[cl].Levels[i], mine.Experience!.Classes[cl].Levels[i]);
        // Spells: ids 1..100 are Curse's ids (84 names the same; the cast-class byte and the AI priority differ in many:
        // sotsb-program-tables.md §2).
        var (sn, cn) = (Blades.Value.SpellNames()!, c.SpellNames()!);
        Assert.Equal(84, Enumerable.Range(0, 100).Count(i => sn[i] == cn[i]));
        // THAC0 (levels 0..12), saves (1..12) and the Dexterity table: every cell Curse has agrees; two thief levels differ.
        var (l, cl2) = (mine.LevelStats!, theirs.LevelStats!);
        for (int k = 0; k < 7; k++)
        {
            Assert.Equal(cl2.Thac0.Classes[k].Levels, l.Thac0.Classes[k].Levels.Take(13));
            Assert.Equal(cl2.Saves.Classes[k].Levels, l.Saves.Classes[k].Levels.Take(12));
        }
        Assert.Equal(cl2.ThiefDex.Dexterity, l.ThiefDex.Dexterity);
        Assert.Equal(10, Enumerable.Range(0, 12).Count(v => l.ThiefBase.Levels[v].Skills.Equals(cl2.ThiefBase.Levels[v].Skills)));
        // The thief race rows 1..5 in SotSB's race codes hold Curse's rows of the same race (by the two name tables:
        // SotSB 1..5 = Curse 2, 4, 1, 3, 5); SotSB's row 6 (Human by its name table) holds Curse's row 6 (Half-Orc), not
        // Curse's Human row 7 (sotsb-program-tables.md §4 [?]).
        int[] curseRace = [0, 2, 4, 1, 3, 5, 6];
        for (int r = 1; r <= 6; r++)
            Assert.Equal(cl2.ThiefRace.Races.Single(x => x.Race == curseRace[r]).Skills, l.ThiefRace.Races.Single(x => x.Race == r).Skills);
    }
}

/// <summary>A fact that needs both the SotSB and the Curse files; skipped without either.</summary>
public sealed class SotsbAndCotabFactAttribute : FactAttribute
{
    public SotsbAndCotabFactAttribute()
    {
        if (!SotsbData.Present)
            Skip = SotsbData.SkipReason;
        else if (CotabData.Dir is null)
            Skip = CotabData.SkipReason;
    }
}

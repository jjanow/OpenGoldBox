using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's program tables (step 4 G5; docs/re/cok-program-tables.md): every table located through its readers in
/// GAME.OVR, decoded under <c>cok-1.2</c> and checked against the Adventurer's Journal's advancement tables, encoded
/// back to the program's bytes, and written by the module import (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokProgramTests
{
    private static readonly Lazy<CokProgram> Krynn = new(() => CokProgram.Open(CokData.Open())!);
    private static readonly Lazy<PorRulesSet> Rules = new(() => CokProgramImport.Decode(Krynn.Value));

    [CokFact]
    public void Every_table_is_located()
    {
        var o = Krynn.Value.Offsets;
        Assert.Equal((0x31B3, 0x2077, 107), (o.Spells, o.SpellNames, o.SpellCount));
        Assert.Equal((0x1390, 125), (o.ItemWords, o.ItemWordCount));
        Assert.Equal(0x0B88, o.RandomItems);
        Assert.Equal(0x423A, o.ScrollSpells);
        Assert.Equal(o.ClericSpellLists + 10, o.ScrollSpells); // the cleric's level-1 list comes first
        var ri = Rules.Value.RandomItems!;
        Assert.Equal(0x423A, ri.ScrollSpellsDsOffset);
        Assert.Equal(Krynn.Value.Program.Ds.Slice(0x423A, CokTreasureMaker.ScrollBytes).ToArray().Select(b => (int)b), ri.ScrollSpells!);
        Assert.Equal((0x3C65, 0x63), (o.Experience, o.ExperienceStride));
        Assert.Equal(0x3A50, o.ClassesByRace);
        Assert.Equal(0x0396, o.AiSteps);
        Assert.Equal(0x4230, o.ClericSpellLists);
        Assert.Equal(new SotsbCombatMapTables(0x1ED6, 0x1EE4, 0x1FE4, 0x042A), o.CombatMapTables);
        Assert.Equal(new CokLevelTables(0x3882, 0x4056, 0x3908, 0x3970, 0x397B, 0x3C8E), o.LevelTables);
        // The slot gains are the tails of the experience rows (row + 0x29), as Curse's; THAC0 (8 × 13) ends before the thief base.
        Assert.Equal(o.Experience + 0x29, o.LevelTables!.SlotGains);
        Assert.True(o.LevelTables.Thac0 + 8 * 13 <= o.LevelTables.ThiefBase);
        Assert.Equal([0, 1, 3, 4, 5, 6, 7, 8], CokProgramImport.SlotGainTables(o, Krynn.Value.Program.Ds.Length)!.Select(t => t.Class));
    }

    [CokFact]
    public void Texts_are_the_item_words_and_spell_names()
    {
        var words = Krynn.Value.ItemWords();
        Assert.Equal(125, words.Count);
        Assert.Equal("Battle Axe", words[CotabTextCatalog.ItemWordKey + 1]);
        Assert.Equal("Military Pick", words[CotabTextCatalog.ItemWordKey + 10]);
        var names = Krynn.Value.SpellNames()!;
        Assert.Equal(107, names.Count);  // ids 1..107
        Assert.Equal(["Bless", "Curse", "Cure Light Wounds"], names.Take(3));
        // The catalogued messages (CokTextCatalog: the Ready refusals tpov_00a8:1e41..1e91) all read, on a folder too.
        var texts = Krynn.Value.Texts();
        Assert.All(CokTextCatalog.Overlay.Keys, k => Assert.False(string.IsNullOrEmpty(texts.GetValueOrDefault(k)), k));
        Assert.Equal("Helm", texts[CotabTextCatalog.DebugWordKey]); // DS:16ED, PoD's word too
        Assert.Equal("The Gods intervene!", texts["CombatMsg.GodsIntervene"]); // tpov_0088:41ce
        Assert.Equal("Wrong Class", texts["CombatMsg.WrongClass"]);
        Assert.Equal("wants to kill ", texts["CombatMsg.CokWantsToKill"]); // the yell tpov_00db:0014
        Assert.Equal("explodes.", texts["CombatMsg.CokExplodes"]); // the death throes tpov_00db:236b
        Assert.Equal("is Cured", texts["CombatMsg.SpellEffectRemoved"]); // tpov_00db:14b7
        Assert.Equal("is un-cursed", texts["CombatMsg.SpellCurseLifted"]); // tpov_00ba:35d2
        Assert.Equal("has an item un-cursed", texts["CombatMsg.SpellItemUncursed"]); // tpov_00ba:35df
        Assert.Equal(" bids you farewell.", texts["PartyMsg.BidsFarewell"]); // Drop tpov_00a4:2668
        Assert.Equal("? ", texts["PartyMsg.OverwriteEnd"]); // the roster writer tpov_009e:0bed
        // Take's coin labels by kind (tpov_00b3:0b95): CoK's kinds 0..6 in the Client's coin slots.
        Assert.Equal(["silver ", "Copper ", "bronze ", "platinum ", "steel ", "Gems ", "Jewelry "],
            new[] { "Copper", "Silver", "Electrum", "Gold", "Platinum", "Gems", "Jewelry" }.Select(k => texts["Msg.Coin" + k]));
        // START.EXE's tables (CokTextCatalog.Image), under Curse's keys.
        Assert.All(CokTextCatalog.Image.Keys, k => Assert.False(string.IsNullOrEmpty(texts.GetValueOrDefault(k)), k));
        Assert.Equal(["Silver", "Copper", "Bronze", "Platinum", "Steel", "Gems", "Jewelry"],
            Enumerable.Range(0, 7).Select(k => texts["PartyMsg.Coin" + k]));
        Assert.Equal(("Cure Blindness", "Stone to Flesh"), (texts["Msg.TempleName0"], texts["Msg.TempleName9"]));
        Assert.Equal(("1st Level", "Half-elf", "Okay", "Gone"),
            (texts["Msg.SpellLevel1"], texts["PartyMsg.Race2"], texts["PartyMsg.Status0"], texts["PartyMsg.Status8"]));
        Assert.Equal(texts.Count, new CokGameDirectory(CokData.Dir!).ModuleTexts()!.Count);
    }

    [CokFact]
    public void Experience_rows_match_the_journal()
    {
        // Adventurer's Journal "Level Advancement Tables": the first experience of levels 2..8 (the cells past a row's
        // last level are -1). Rows: 0 clerics of good, 1 of neutrality, 2 fighter, 3/4/5 knights of the Crown, Sword,
        // Rose, 6 ranger, 7 white robe, 8 red and black robes, 9 thief.
        var xp = Rules.Value.Experience!;
        Assert.Equal("cok-1.2", xp.Profile);
        Assert.Equal(10, xp.Classes.Count);
        int[] L(int row) => [.. xp.Classes[row].Levels.Take(7)];
        Assert.Equal([4000, 7500, 15250, 25000, 40000, 90000, 160000], L(0));
        Assert.Equal([3000, 6000, 13000, 27500, 55000, 110000, 225000], L(1));
        Assert.Equal([2001, 4001, 8001, 18001, 35001, 70001, 125001], L(2));
        Assert.Equal([5000, 10000, 18500, 37000, 85000, 140000, 220000], L(3));
        Assert.Equal(12000, xp.Classes[4].Levels[1]);   // Sword level 3: 12,000
        Assert.Equal(27000, xp.Classes[5].Levels[2]);   // Rose level 4: 27,000
        Assert.Equal([2251, 4501, 10001, 20001, 40001, 90001, -1], L(6));
        Assert.Equal(38000, xp.Classes[7].Levels[3]);   // white robe level 5: 38,000
        Assert.Equal(18000, xp.Classes[8].Levels[2]);   // red robe level 4: 18,000
        Assert.Equal([1251, 2501, 5001, 10001, 20001, 42501, 70001, 110001], xp.Classes[9].Levels.Take(8));
    }

    [CokFact]
    public void Slot_gains_add_up_to_the_journals_spells_per_level()
    {
        var gains = Rules.Value.LevelStats!.SlotGains!;
        int[] Total(int row, int level) => [.. Enumerable.Range(0, 4).Select(s =>
            (s == 0 ? 1 : 0) + gains.Single(g => g.Class == row).Levels.Where(l => l.Level <= level).Sum(l => l.Gains[s]))];
        // Clerics of good: level 5 = 3 3 1, level 8 = 3 3 3 2; white robe level 7 = 4 3 2 1, level 8 = 4 3 3 2.
        Assert.Equal([3, 3, 1, 0], Total(0, 5));
        Assert.Equal([3, 3, 3, 2], Total(0, 8));
        Assert.Equal([4, 3, 2, 1], Total(7, 7));
        Assert.Equal([4, 3, 3, 2], Total(7, 8));
        // Knights of the Sword cast from level 6 (1, then 2 at level 7).
        Assert.Equal([0, 0, 0, 0, 1, 1, 0], gains.Single(g => g.Class == 4).Levels.Take(7).Select(l => l.Gains[0]));
    }

    [CokFact]
    public void Saves_thac0_thief_and_creation_rows()
    {
        var ls = Rules.Value.LevelStats!;
        var s = ls.Saves.Classes;
        // Level 1 saves (paralyzation, petrification, rod, breath, spell): the DMG's cleric, fighter, magic-user, thief.
        Assert.Equal((10, 13, 14, 16, 15), Save(s[0].Levels[0]));
        Assert.Equal((14, 15, 16, 17, 17), Save(s[2].Levels[0]));
        Assert.Equal((14, 13, 11, 15, 12), Save(s[5].Levels[0]));
        Assert.Equal((13, 12, 14, 16, 15), Save(s[6].Levels[0]));
        Assert.Equal(12, s[0].Levels.Count);
        Assert.Equal(13, ls.Thac0.Classes[2].Levels.Length);
        Assert.Equal([39, 40, 40, 42, 43], ls.Thac0.Classes[2].Levels.Take(5));
        var t = ls.ThiefBase.Levels[0].Skills;
        Assert.Equal((30, 25, 20, 15, 10, 10, 85), (t.PickPockets, t.OpenLocks, t.FindTraps, t.MoveSilently, t.HideInShadows, t.HearNoise, t.ClimbWalls));
        var races = Rules.Value.Creation!.ClassesByRace.Races;
        Assert.Equal(Enumerable.Range(0, 7), races.Select(r => r.Race));
        Assert.Equal([0, 2, 5, 4, 8, 9, 10, 11, 13], races[0].Classes);
        // The AI step patterns: the other games' bytes (row 1: 8, 7, 6, 1, 2).
        Assert.Equal([8, 7, 6, 1, 2], Rules.Value.AiSteps!.Rows[0].Attempts);

        static (int, int, int, int, int) Save(SaveLevel l) => (l.Paralyzation, l.Petrification, l.RodStaffWand, l.Breath, l.Spell);
    }

    /// <summary>The after-combat summary's texts (tpov_0047:0b23, GAME.OVR 0x6CFE–0x6DFE): all eleven read, the
    /// bank's two lines among them, each the Pascal string the next one follows.</summary>
    [CokFact]
    public void Summary_texts_are_catalogued()
    {
        var summary = CokTextCatalog.Overlay.Where(kv => kv.Value is >= 0x6CFE and <= 0x6DFE).ToList();
        Assert.Equal(11, summary.Count);
        var texts = Krynn.Value.Texts();
        Assert.Contains("Msg.CokBankWithdrawal", texts.Keys);
        Assert.Contains("Msg.CokBankFee", texts.Keys);
        var ordered = summary.OrderBy(kv => kv.Value).ToList();
        for (int i = 0; i + 1 < ordered.Count; i++)
            Assert.Equal(ordered[i + 1].Value, ordered[i].Value + 1 + texts[ordered[i].Key].Length);
    }

    /// <summary>The Constitution hit-point class table DS:3903 (tpov_00db:1628's reader): Curse's DS:3EBB bytes for
    /// classes 0..6 and 10 for the knight.</summary>
    [CokFact]
    public void Constitution_class_table_is_located()
    {
        var p = CokProgram.Open(CokData.Open())!;
        Assert.Equal(0x3903, p.Offsets.ClassLevels);
        Assert.Equal([10, 15, 10, 10, 11, 12, 11, 10], p.Program.Ds.Slice(0x3903, 8).ToArray());
    }

    /// <summary>CoK's race order, the index rec 0x5A: the race names string[15] at DS:1140 (16 bytes each, a length byte
    /// first), the list the character sheet and creation read. With CokItems.Kender = 5 (the ready check) and human = 6
    /// (tpov_00f7:0eab) it fixes the thief race-row mapping (CokRecalc.ThiefRaceRow).</summary>
    [CokFact]
    public void Race_names_run_silvanesti_to_human()
    {
        var ds = CokProgram.Open(CokData.Open())!.Program.Ds.ToArray();
        var names = Enumerable.Range(0, 8)
            .Select(i => System.Text.Encoding.ASCII.GetString(ds, 0x1140 + 16 * i + 1, ds[0x1140 + 16 * i])).ToArray();
        Assert.Equal(["Silvanesti Elf", "Qualinesti Elf", "Half-elf", "Mountain Dwarf", "Hill Dwarf", "Kender", "Human",
            "Monster"], names);
    }

    [CokFact]
    public void Thief_race_rows_are_curses_dwarf_to_human_rows()
    {
        // DS:3970 rows 0..6 (CoK's races, Silvanesti elf first) hold Curse's races 1..7 (dwarf .. human) cell for cell:
        // the documented mismatch (cok-program-tables.md section 4). Dexterity 9..18 follow at DS:397B.
        var ls = Rules.Value.LevelStats!;
        Assert.Equal(Enumerable.Range(0, 7), ls.ThiefRace.Races.Select(r => r.Race));
        Assert.Equal((0x397B, 9, 18), (ls.ThiefDex.DsOffset, ls.ThiefDex.Dexterity[0].Dexterity, ls.ThiefDex.Dexterity[^1].Dexterity));
        if (CotabData.Dir is not { } d)
            return;
        var curse = CotabProgramImport.Decode(CotabProgram.Open(new CotabGameDirectory(d))!).LevelStats!;
        for (int r = 0; r < 7; r++)
            Assert.Equal(curse.ThiefRace.Races.Single(c => c.Race == r + 1).Skills, ls.ThiefRace.Races[r].Skills);
        Assert.Equal(curse.ThiefDex.Dexterity, ls.ThiefDex.Dexterity);
    }

    [CokFact]
    public void Every_document_rebuilds_the_program_bytes()
    {
        var ds = Krynn.Value.Program.Ds.ToArray();
        var present = Rules.Value.Present().ToList();
        Assert.Equal(PorRulesProfiles.Cok12.RequiredFiles.Order(), present.Select(p => p.Path).Order());
        foreach (var (path, doc) in present)
        {
            var bytes = PorRulesTables.Encode(doc);
            Assert.NotEmpty(bytes);
            Assert.All(bytes, kv => Assert.True(ds[kv.Key] == kv.Value, $"{path} DS:{kv.Key:X4}"));
        }
    }

    [CokFact]
    public void The_import_writes_the_rules_and_texts()
    {
        var (dir, report) = TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o));
        Assert.Equal(8, report.RulesTables); // s219: turnUndead and combatMap added
        Assert.Equal(125 + CokTextCatalog.Overlay.Count + CokTextCatalog.Image.Count, report.Texts); // the item words, the messages, the debug word
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild") || n.Contains("not found in the program"));
        Assert.Equal("cok-1.2", ModuleManifest.Load(dir).Rules);
        var set = PorRulesTables.Read(ModuleResolver.Open(dir));
        Assert.Equal(Rules.Value.Present().Select(p => p.Path).Order(), set.Present().Select(p => p.Path).Order());
        Assert.All(set.Present(), p => Assert.Equal("cok-1.2", p.Doc.Profile));
        Assert.True(File.Exists(Path.Combine(dir, TextDocument.RelativePath)));
    }
    /// <summary>The live maker's data (EncounterHost.MakeCokItem: <see cref="GoldBox.Data.Por.PorEncounterData"/>): a CoK
    /// folder and an imported module both answer the random item table and the scroll spell lists, so the table copies
    /// (types 0x07, 0x30, 0x34, 0x35) and scroll spells are filled, with no diagnostic.</summary>
    [CokFact]
    public void The_live_maker_reads_the_tables_on_a_folder_and_a_module()
    {
        var (dir, _) = TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o));
        foreach (IGameContent content in new IGameContent[] { new CokGameDirectory(CokData.Dir!), GameModule.OpenContent(dir) })
        {
            Assert.NotNull(content.RulesTables()?.RandomItems);
            var data = new GoldBox.Data.Por.PorEncounterData(content);
            Assert.NotNull(data.RandomItemTable);
            Assert.Equal(Krynn.Value.Program.Ds.Slice(0x423A, CokTreasureMaker.ScrollBytes).ToArray(), data.CokScrollSpells!);
            var maker = new CokTreasureMaker(data.RandomItemTable, data.CokScrollSpells);
            foreach (byte type in new byte[] { 0x07, 0x30, 0x34, 0x35 })
                maker.Make(type, _ => 0);
            Assert.Empty(maker.Diagnostics);
        }
    }
}

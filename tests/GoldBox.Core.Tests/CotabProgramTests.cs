using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's program tables and texts (docs/re/cotab-program-tables.md): the text catalogue, the spell names, and the
/// rules tables located through their readers, checked against the program's bytes and against PoR's tables.
/// </summary>
public sealed class CotabProgramTests
{
    private static readonly Lazy<CotabProgram> Curse = new(() => CotabProgram.Open(new CotabGameDirectory(CotabData.Dir!))!);
    private static readonly Lazy<PorProgram> Pool = new(() => PorProgram.Open(PorData.Open())!);

    [CotabFact]
    public void Every_catalogue_key_reads_a_printable_string()
    {
        var texts = Curse.Value.Texts();
        var words = Curse.Value.ItemWords();
        Assert.Equal(CotabTextCatalog.Overlay.Count + CotabTextCatalog.Image.Count + words.Count, texts.Count);
        // The item name words DS:1042 + 21·w (PoR's locator): 1..255 with a few empty ones, each within its 20 bytes.
        Assert.Equal(0x1042, Curse.Value.Offsets.ItemWords);
        Assert.InRange(words.Count, 250, 255);
        Assert.All(words, kv => Assert.InRange(kv.Value.Length, 1, 20));
        Assert.Contains(CotabTextCatalog.ItemWordKey + 255, words.Keys);
        // The start menu's twelve entries (DS:0553 + 42·i): each begins with its hotkey on the line DS:052A.
        var hot = texts["PartyMsg.MenuHotkeys"].Replace(" ", "", StringComparison.Ordinal);
        Assert.Equal(GoldBox.Core.Game.CotabStartMenu.Hotkeys, hot);
        for (int i = 0; i < 12; i++)
            Assert.Equal(hot[i], texts["PartyMsg.MenuEntry" + i][0]);
        Assert.All(texts.Values, s => Assert.False(string.IsNullOrEmpty(s)));
        // No PoR-only key (end sequence, intro credits, passwords) is in Curse's catalogue.
        Assert.DoesNotContain(CotabTextCatalog.Overlay.Keys, k => k.StartsWith("End.", StringComparison.Ordinal)
                                                                 || k.StartsWith("Intro.", StringComparison.Ordinal)
                                                                 || k is "Hall.Password" or "Fight.Password");
        // PoR's START.EXE strings sit in Curse's overlay unit tpov_00ed (GAME.OVR 0x376A5–0x3AC5F).
        foreach (var k in PorTextCatalog.Image.Keys)
            Assert.InRange(CotabTextCatalog.Overlay[k], 0x376A5, 0x3AC5F);
    }

    [Fact]
    public void The_catalogue_picks_the_program_by_overlay_size()
    {
        Assert.Same(PorTextCatalog.Por13, ProgramTextCatalog.ForOverlay(PorTextCatalog.V13OverlaySize));
        Assert.Same(CotabTextCatalog.Cotab13, ProgramTextCatalog.ForOverlay(CotabTextCatalog.V13OverlaySize));
        Assert.Null(ProgramTextCatalog.ForOverlay(1234));
        Assert.True(CotabTextCatalog.Overlay.Keys.Where(k => !CotabTextCatalog.OwnKeys.Contains(k))
            .All(k => PorTextCatalog.Overlay.ContainsKey(k) || PorTextCatalog.Image.ContainsKey(k)));
        Assert.DoesNotContain(CotabTextCatalog.OwnKeys, k => PorTextCatalog.Overlay.ContainsKey(k) || PorTextCatalog.Image.ContainsKey(k));
    }

    [CotabFact]
    public void The_text_keys_Curse_shares_with_PoR_read_PoRs_text()
    {
        if (!PorData.Present)
            return;
        var por = PorProgramData.FromProgram(Pool.Value, null).Texts;
        var curse = Curse.Value.Texts();
        // Every key but the hand-checked ones with other wording (cotab_text_catalog.py ACCEPTED and HAND) holds PoR's text.
        string[] other = ["Msg.HmenuButton", "Msg.Interrupted", "PartyMsg.ModifyPrompt", "CombatMsg.SelectCoin", "Msg.LostDuel",
            "Msg.InSpellBook", "Msg.ToBeMemorised", "Msg.ToBeScribed", "Hall.ToChooseFrom", "Msg.RestMenu",
            // s117, paired by their neighbours in the routine: a space more, and the temple's other wording
            "Msg.TradeSelectCoin", "Msg.SelectCoin", "CombatMsg.SpellItemUncursed",
            // s121, seen in DOSBox-X: the camp prompt with no trailing space
            "Msg.CampPrompt",
            // s151, Curse's own strings (cotab-program-tables.md §1): the camp's combat-only cast message
            "Msg.CombatOnly", "CombatMsg.Blocked"];
        foreach (var (k, s) in curse)
            if (!other.Contains(k) && !CotabTextCatalog.OwnKeys.Contains(k) && !k.StartsWith(CotabTextCatalog.ItemWordKey, StringComparison.Ordinal)
                // s151: Curse's camp Display has its own effect list (tpov_009d:103a), so its labels are its own
                && !k.StartsWith("EffectLabel.", StringComparison.Ordinal))
                Assert.Equal(por[k], s);
        Assert.All(other, k => Assert.NotEqual(por[k], curse[k]));
    }

    [CotabFact]
    public void Alter_pics_words_are_Curses_own()
    {
        // tpov_009d:1d38's line (CS:1CFF–1D32): pictures DS:4FD7, animation DS:4FD8 (s139).
        // The Pascal strings at the catalogue's offsets: lengths 9, 10, 14 and 15 (each word with two trailing
        // spaces, the menu's separators), the off words one letter longer than the on words; Exit's 4.
        var t = Curse.Value.Texts();
        Assert.Equal([9, 10, 14, 15, 4], new[] { "CotabPicsOn", "CotabPicsOff", "CotabAnimationOn", "CotabAnimationOff", "PicsExit" }
            .Select(k => t["Msg." + k].Length));
        Assert.All(new[] { "CotabPicsOn", "CotabPicsOff", "CotabAnimationOn", "CotabAnimationOff" },
            k => Assert.EndsWith("  ", t["Msg." + k]));
        Assert.Equal(t["Msg.CotabPicsOn"][..4], t["Msg.CotabPicsOff"][..4]);
    }

    [CotabFact]
    public void Spell_names_run_to_id_100_with_the_unused_ids_empty()
    {
        var o = Curse.Value.Offsets;
        Assert.Equal((0x37DC, 0x27BF, 100), (o.Spells, o.SpellNames, o.SpellCount));
        var names = Curse.Value.SpellNames()!;
        Assert.Equal(100, names.Count);
        int[] empty = [57, 59, 60, 61, 62, 63, 64, 65, 95, 96, 97, 98, 99];
        for (int id = 1; id <= 100; id++)
            Assert.Equal(empty.Contains(id), names[id - 1].Length == 0);
        if (PorData.Present)
            Assert.Equal(PorSpellNames.Scan(Pool.Value.Image), names.Take(56)); // ids 1–56 as PoR's
        Assert.False(string.IsNullOrEmpty(Curse.Value.PagePrompt()));
        if (PorData.Present)
            Assert.Equal(Pool.Value.PagePrompt(), Curse.Value.PagePrompt());
    }

    [CotabFact]
    public void The_located_tables_sit_where_their_readers_say()
    {
        var o = Curse.Value.Offsets;
        Assert.Equal((0x369, 0x2B8, 0x82E, 0x1042, 0x42A), (o.TurnUndead, o.AiSteps, o.RandomItems, o.ItemWords, o.CampMenu));
        if (!PorData.Present)
            return;
        var p = Pool.Value;
        var c = Curse.Value.Program;
        // Turn undead rows 1–10 and the AI step rows 1–6 equal PoR's; the spell table's fields other than the casting
        // class (Curse numbers its classes 0–3) and the AI priority match for most of PoR's 56 spells.
        Assert.Equal(p.Ds.Slice(0x447 + 11, 100).ToArray(), c.Ds.Slice(0x369 + 11, 100).ToArray());
        Assert.Equal(p.Ds.Slice(0x2AE + 6, 30).ToArray(), c.Ds.Slice(0x2B8 + 6, 30).ToArray());
        int same = 0;
        for (int id = 1; id <= 56; id++)
            for (int f = 1; f < 16; f++)
                if (f != 13 && p.Ds[0x31FA + 16 * id + f] == c.Ds[0x37DC + 16 * id + f])
                    same++;
        Assert.True(same >= 56 * 14 - 10, $"{same}");
    }

    [CotabFact]
    public void The_level_tables_sit_where_the_level_stats_routine_reads_them()
    {
        var o = Curse.Value.Offsets;
        Assert.Equal((0x4293, 0x63), (o.Experience, o.ExperienceStride));
        var l = o.LevelTables!;
        Assert.Equal((0x3E3A, 0x45BE, 0x3EC0, 0x3F20, 0x3F33), (l.Thac0, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex));
        Assert.Equal([0x42BC, 0x43E5, 0x4448, 0x44AB], l.SlotTables);
        // THAC0 (8 classes × 13) ends at the class-bit table DS:3EA2 (survey-cotab.md §5); the race table follows
        // thief levels 0..11 (× 8), as PoR's follows its levels 0..8.
        Assert.Equal(0x3EA2, l.Thac0 + 8 * 13);
        Assert.Equal(l.ThiefRace, l.ThiefBase + 8 * 12);
        if (!PorData.Present)
            return;
        var p = Pool.Value.Ds;
        var c = Curse.Value.Program.Ds;
        var pl = PorSpellData.LevelTableOffsets(Pool.Value)!;
        // PoR's levels are Curse's first ones: cleric THAC0 0..10, cleric saves 1..9, thief levels 1..9, races 2..7,
        // Dexterity 9..18; experience where PoR's class reaches the level.
        Assert.Equal(p.Slice(pl.Thac0, 11).ToArray(), c.Slice(l.Thac0, 11).ToArray());
        Assert.Equal(p.Slice(pl.Saves + 5, 45).ToArray(), c.Slice(l.Saves + 5, 45).ToArray());
        Assert.Equal(p.Slice(pl.ThiefBase + 8, 72).ToArray(), c.Slice(l.ThiefBase + 8, 72).ToArray());
        Assert.Equal(p.Slice(pl.ThiefRace + 16, 48).ToArray(), c.Slice(l.ThiefRace + 16, 48).ToArray());
        Assert.Equal(p.Slice(pl.ThiefDex + 45, 50).ToArray(), c.Slice(l.ThiefDex + 45, 50).ToArray());
        int pxp = PorSpellData.ExperienceBase(Pool.Value)!.Value;
        foreach (int cls in new[] { 0, 2, 3, 4, 5, 6 })
            for (int lv = 2; lv <= 9; lv++)
            {
                int px = BitConverter.ToInt32(p.Slice(pxp + 0x38 * cls + 4 * lv, 4));
                if (px != -1)
                    Assert.Equal(px, BitConverter.ToInt32(c.Slice(0x4293 + 0x63 * cls + 4 * lv, 4)));
            }
    }

    [CotabFact]
    public void The_rules_files_rebuild_the_programs_bytes()
    {
        var set = CotabProgramImport.Decode(Curse.Value);
        var ds = Curse.Value.Program.Ds.ToArray();
        Assert.Equal(PorRulesProfiles.Cotab13.RequiredFiles.Order(), set.Present().Select(p => p.Path).Order());
        foreach (var (path, doc) in set.Present())
        {
            Assert.Equal("cotab-1.3", doc.Profile);
            foreach (var (off, b) in PorRulesTables.Encode(doc))
                Assert.True(ds[off] == b, $"{path} DS:{off:X4}");
        }
        Assert.Equal(100, set.Spells!.Spells.Count);
        Assert.Equal(2, set.Spells.Spells[8].CastClass); // spell 9: PoR 1 (magic-user), Curse 2
        Assert.Equal(11, set.Experience!.Classes[0].Levels.Length); // levels 2..12
        Assert.Equal(13, set.LevelStats!.Thac0.Classes[0].Levels.Length);
        Assert.Null(set.LevelStats.ClericSlots);
        // The slot gains: the four tables of the level-stats routine, levels 2..12 × spell levels 1..5, where the
        // ported routine (CotabPorImport.RecalcSpellSlots: DS:42BC + class × 99 + level × 5 + spell level) reads them.
        var gains = set.LevelStats.SlotGains!;
        Assert.Equal([0, 3, 4, 5], gains.Select(g => g.Class));
        foreach (var g in gains)
        {
            Assert.Equal(GoldBox.Characters.CotabProgram.SlotGain + 99 * g.Class, g.DsOffset);
            Assert.Equal(Enumerable.Range(2, 11), g.Levels.Select(l => l.Level));
            foreach (var l in g.Levels)
                for (int k = 1; k <= 5; k++)
                    Assert.Equal(ds[GoldBox.Characters.CotabProgram.SlotGain + 99 * g.Class + 5 * l.Level + k], l.Gains[k - 1]);
            Assert.Contains(g.Levels, l => l.Gains.Any(v => v != 0));
        }
        // The cleric and the magic-user gain a first-level slot at level 2; the paladin's first gain is at level 9, the
        // ranger's at level 8 (the routine's loops start there).
        Assert.Equal(1, gains[0].Levels[0].Gains[0]);
        Assert.Equal(1, gains[3].Levels[0].Gains[0]);
        Assert.Equal(9, gains[1].Levels.First(l => l.Gains.Any(v => v != 0)).Level);
        Assert.Equal(8, gains[2].Levels.First(l => l.Gains.Any(v => v != 0)).Level);
        // No other class's row tail holds a gain (the bytes are 0): nothing is left out.
        foreach (int c in new[] { 1, 2, 6, 7 })
            Assert.All(Enumerable.Range(11, 47), i => Assert.Equal(0, ds[GoldBox.Characters.CotabProgram.SlotGain + 99 * c + i]));
        // The race / class list DS:3FFA (race × 14: count, ids), found through its readers; races 1..7.
        Assert.Equal(GoldBox.Characters.CotabProgram.ClassesByRace, Curse.Value.Offsets.ClassesByRace);
        var races = set.Creation!.ClassesByRace.Races;
        Assert.Equal(Enumerable.Range(1, 7), races.Select(r => r.Race));
        var exe = new GoldBox.Characters.CotabProgram(File.ReadAllBytes(new CotabGameDirectory(CotabData.Dir!).Find("START.EXE")!));
        foreach (var r in races)
            Assert.Equal(GoldBox.Characters.CotabCharacterCreation.ClassesFor(exe, r.Race), r.Classes);
    }

    /// <summary>
    /// A module gives the record recalculations (ADDNPC, the loader: <c>CotabVmHooks</c>) the tables the program gives
    /// them: every cell the recalculations read is the same byte in the segment built from the module's files
    /// (<c>CotabProgram.FromContent</c>) and in the player's START.EXE, and the item types too.
    /// </summary>
    [CotabFact]
    public void A_module_gives_the_recalculations_the_programs_tables()
    {
        var (dir, _) = TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o));
        var folder = new CotabGameDirectory(CotabData.Dir!);
        var exe = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        Assert.True(exe.HasCreationTables);
        foreach (IGameContent content in new IGameContent[] { GameModule.Open(dir), folder })
        {
            var m = GoldBox.Characters.CotabProgram.FromContent(content);
            Assert.NotNull(m);
            Assert.False(m.HasCreationTables);
            void Same(int at, int n)
            {
                for (int i = 0; i < n; i++)
                    Assert.True(exe.At(at + i) == m.At(at + i), $"DS:{at + i:X4}");
            }
            Same(GoldBox.Characters.CotabProgram.Thac0, 8 * 13);
            Same(GoldBox.Characters.CotabProgram.ClassItemMask, 8);
            Same(GoldBox.Characters.CotabProgram.Spells + 16, 100 * 16);
            for (int c = 0; c < 8; c++)
                Same(GoldBox.Characters.CotabProgram.Saves + 60 * c + 5, 12 * 5);
            Same(GoldBox.Characters.CotabProgram.ThiefBase + 8 + 1, 12 * 8 - 1);
            Same(GoldBox.Characters.CotabProgram.ThiefRace + 8 + 1, 7 * 8 - 1);
            Same(GoldBox.Characters.CotabProgram.ThiefDex + 5 * 9 + 1, 10 * 5);
            for (int c = 0; c < 8; c++)
                Same(GoldBox.Characters.CotabProgram.SlotGain + 99 * c + 11, 55);
            Same(GoldBox.Characters.CotabProgram.ClassesByRace + 14, 7 * 14);
            Assert.Equal(exe.BaseItems!.AsSpan(0, 0x800).ToArray(), m.BaseItems!.AsSpan(0, 0x800).ToArray());
            for (int r = 1; r <= 7; r++)
                Assert.Equal(GoldBox.Characters.CotabCharacterCreation.ClassesFor(exe, r), GoldBox.Characters.CotabCharacterCreation.ClassesFor(m, r));
        }
    }

    /// <summary>
    /// The name tables the character page <c>tpov_00af:0081</c> indexes with the record byte (race, class, gender,
    /// alignment, status: docs/re/cotab-program-tables.md §4a) are in the catalogue whole: every entry a string that fits
    /// its stride, and each table ends where the next one starts.
    /// </summary>
    [CotabFact]
    public void The_name_tables_are_read_whole()
    {
        var texts = Curse.Value.Texts();
        foreach (var (key, count, stride) in new[]
                 {
                     (CotabTextCatalog.RaceKey, 8, 10), (CotabTextCatalog.ClassKey, 18, 27), (CotabTextCatalog.GenderKey, 2, 7),
                     (CotabTextCatalog.AlignmentKey, 9, 17), (CotabTextCatalog.StatusKey, 10, 13),
                     (CotabTextCatalog.CoinKey, 7, 11),
                 })
            for (int k = 0; k < count; k++)
                Assert.InRange(texts[key + k].Length, 1, stride - 1);
        // Contiguity: class 0..17 end at the race table, race 0..7 at the alignments, alignments 0..8 at the genders.
        Assert.Equal(0xE9E, 0xCB8 + 27 * 18);
        Assert.Equal(0xEEE, 0xE9E + 10 * 8);
        Assert.Equal(0xF87, 0xEEE + 17 * 9);
        // The genders end at the coin names DS:0F95, whose seventh ends at the status names DS:0FE2.
        Assert.Equal(0xF95, 0xF87 + 7 * 2);
        Assert.Equal(0xFE2, 0xF95 + 11 * 7);
        Assert.Equal("Platinum", texts[CotabTextCatalog.CoinKey + 4]);
    }

    [CotabFact]
    public void The_module_carries_the_texts_and_the_located_tables()
    {
        var (dir, report) = TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o));
        var text = ModuleJson.Read<TextDocument>(Path.Combine(dir, TextDocument.RelativePath));
        int words = text.Strings.Keys.Count(k => k.StartsWith(CotabTextCatalog.ItemWordKey, StringComparison.Ordinal));
        Assert.Equal(CotabTextCatalog.Overlay.Count + CotabTextCatalog.Image.Count + words, text.Strings.Count);
        Assert.Equal(Curse.Value.ItemWords(), text.Strings.Where(kv => kv.Key.StartsWith(CotabTextCatalog.ItemWordKey, StringComparison.Ordinal)).ToDictionary());
        Assert.Equal(100, text.SpellNames!.Count);
        Assert.Equal(8, report.RulesTables);
        Assert.True(File.Exists(Path.Combine(dir, CreationDocument.RelativePath)));
        Assert.NotNull(ModuleJson.Read<LevelStatsDocument>(Path.Combine(dir, LevelStatsDocument.RelativePath)).SlotGains);
        Assert.DoesNotContain(report.Notes, n => n.Contains("not found"));
        Assert.Contains(report.Notes, n => n.Contains($"{CotabTextCatalog.PairedWithPor} of PoR's"));
        // A module's content names items (the words by text key), has the page prompt and the class usability bits.
        var content = GameModule.Open(dir);
        Assert.Equal(Curse.Value.PagePrompt(), content.ModulePagePrompt());
        Assert.Equal(Curse.Value.Program.Ds.Slice(0x3EA2, 8).ToArray().Select(b => (int)b), content.ItemClassBits());
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild"));
        Assert.Equal("cotab-1.3", ModuleManifest.Load(dir).Rules);
        Assert.False(File.Exists(Path.Combine(dir, ProgramRulesDocument.RelativePath)));
        AreaDocument A(int id) => ModuleJson.Read<AreaDocument>(Path.Combine(dir, ResourceKey.Area(id).RelativePath(".json")));
        Assert.Equal("TILVERTON", A(1).Name);
        Assert.Equal("ZHENTIL KEEP", A(32).Name);
        Assert.Equal("SHRINE OF BANE", A(33).Name); // s117: the Clue Book's section titles
        Assert.Null(A(21).Name); // no name in any source
        Assert.Equal(22, CotabAreaNames.Scripts.Count);
        Assert.All(CotabAreaNames.Scripts.Values, n => Assert.InRange(n.Length, 1, 19));
    }
}

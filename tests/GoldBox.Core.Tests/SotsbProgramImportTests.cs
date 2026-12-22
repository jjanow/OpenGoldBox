using GoldBox.Core.Game;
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
        Assert.Equal(0x032C, o.AiSteps);
        Assert.Equal(new SotsbCombatMapTables(0x1A90, 0x1A9E, 0x1B12, 0x03C0), o.CombatMapTables);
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
    public void Items_byte_7_bit_7_marks_the_blunt_weapons()
    {
        // Effect 0x5A (tpov_00a4:2be7, the giant slug's, MON1SPC block 42) zeroes the damage of a weapon whose ITEMS byte 7
        // has bit 7: among the hand weapons (types 1–30, each named by its own item word) exactly the blunt ones (s170).
        var items = File.ReadAllBytes(Directory.EnumerateFiles(SotsbData.Dir!)
            .First(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase)));
        var words = Blades.Value.ItemWords();
        var marked = Enumerable.Range(1, 30).Where(t => (items[2 + 16 * t + 7] & 0x80) != 0)
            .Select(t => words[SotsbTextCatalog.ItemWordKey + t]).ToArray();
        Assert.Equal(["Club", "Hammer", "Mace", "Morning Star", "Quarter Staff", "Sling", "Staff"], marked);
        Assert.Equal(0, items[2 + 16 * 4 + 7]);    // Dagger: 0 (slashing)
        Assert.Equal(1, items[2 + 16 * 7 + 7]);    // Javelin: 1 (piercing)
    }

    [SotsbFact]
    public void Items_types_with_bit_7_that_no_record_uses()
    {
        // ITEMS types 60, 67, 87, 88, 94 and 101 carry byte 7 bit 7 (s170) but no item record of the data has them (s171):
        // every block of ITEM1–3 (placed treasure) and MON1ITM (monster items), 63-byte records, type +0x2E.
        int[] unused = [60, 67, 87, 88, 94, 101];
        var dir = SotsbData.Dir!;
        var items = File.ReadAllBytes(Directory.EnumerateFiles(dir)
            .First(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase)));
        Assert.All(unused, t => Assert.NotEqual(0, items[2 + 16 * t + 7] & 0x80));
        var used = new HashSet<int>();
        foreach (var f in Directory.EnumerateFiles(dir, "*.DAX").Where(f =>
                     Path.GetFileName(f).ToUpperInvariant() is var n && (n.StartsWith("ITEM") || n.StartsWith("MON1ITM"))))
        {
            var d = GoldBox.Data.Dax.DaxFile.Open(f);
            foreach (var e in d.Entries)
            {
                var b = d.Decode(e);
                for (int i = 0; i + 0x3F <= b.Length; i += 0x3F)
                    used.Add(b[i + 0x2E]);
            }
        }
        Assert.Contains(8, used); // a mace: the scan reads records
        Assert.Empty(unused.Where(used.Contains));
    }

    [SotsbFact]
    public void The_combat_map_tables_sit_where_their_readers_say()
    {
        Assert.Equal(CombatMapOffsets.Sotsb13, Blades.Value.Offsets.CombatMap);
        Assert.Equal(CombatMapOffsets.Sotsb13, PorRulesProfiles.Sotsb13.CombatMap);
        var s = Blades.Value.Program.Ds;
        var t = PorCombatTables.Load(s, null, CombatMapOffsets.Sotsb13); // the direction table checks
        Assert.Null(t.WildMap);
        Assert.Null(t.WildClass);
        // The terrain table holds 29 entries: the icon cells follow it.
        Assert.Equal(CombatMapOffsets.Sotsb13.IconDelta, CombatMapOffsets.Sotsb13.Terrain + 29 * CombatTables.TerrainEntrySize);
        // Cloudkill (0x1B) is an entry of the table; Stinking Cloud (0x1D) is past it: its move cost is the icon cells'
        // first byte (size 0, cell 0), as the program reads it.
        Assert.True(CombatMap.SotsbCloudkill < 29);
        Assert.Equal(CombatMapOffsets.Sotsb13.IconDelta, CombatMapOffsets.Sotsb13.Terrain + CombatMap.SotsbStinkingCloud * CombatTables.TerrainEntrySize);
    }

    [SotsbFact]
    public void The_fight_kit_builds_from_the_folders_rules()
    {
        var dir = new SotsbGameDirectory(SotsbData.Dir!);
        Assert.True(PorFight.Kit(dir) is { Sotsb: true }); // the host gets it, with SotSB's stat recalculation (s156)
        var kit = SotsbFight.Kit(dir.RulesTables()!, dir.ItemTypes()!);
        Assert.NotNull(kit);
        Assert.True(kit.Sotsb);
        Assert.Equal(FightProgram.Cotab, kit.Program);
        Assert.Null(kit.TurnUndead); // SotSB has no turning
        Assert.Equal(117, kit.Spells.Size);
        // The tables rebuilt from the rules files read as the program's (the direction table is Core's).
        var fromProgram = SotsbFight.Tables(Blades.Value.Program.Ds, fromProgram: true);
        for (int t = 0; t < 31; t++)
            Assert.Equal(fromProgram.Cost(t), kit.Tables.Cost(t));
        Assert.Equal(fromProgram.Cost(CombatMap.SotsbStinkingCloud), kit.Tables.Cost(CombatMap.SotsbStinkingCloud));
        Assert.Equal(Blades.Value.Offsets.CombatMapTables!.FeatureSteps, CombatMapOffsets.Sotsb13.FeatureSteps);
    }

    [SotsbAndCotabFact]
    public void The_placement_tables_are_Curses_moved_by_0x74()
    {
        var s = Blades.Value.Program.Ds;
        var c = Curse.Value!.Program.Ds;
        var (so, co) = (CombatMapOffsets.Sotsb13, CombatMapOffsets.Cotab13);
        foreach (var (a, b) in new[] { (so.RingDir, co.RingDir), (so.RingStart, co.RingStart), (so.QuadDir, co.QuadDir),
                     (so.StartQuadX, co.StartQuadX), (so.StartQuadY, co.StartQuadY), (so.RowBand, co.RowBand),
                     (so.FeatureSteps!.Value, co.FeatureSteps!.Value) })
            Assert.Equal(0x74, a - b);
        // Ring direction to the feature steps: 0x78 bytes, the same; Curse's wilderness classes (DS:0354) have no copy.
        Assert.Equal(c.Slice(co.RingDir, 0x78).ToArray(), s.Slice(so.RingDir, 0x78).ToArray());
        Assert.NotEqual(c.Slice(co.WildClass!.Value, 4).ToArray(), s.Slice(so.RingDir + 0x78, 4).ToArray());
        // The direction table is the same; the terrain entries 0–0x18 too, 0x19–0x1C SotSB's own; the icon cells differ.
        Assert.Equal(c.Slice(co.DirDx, 18).ToArray(), s.Slice(so.DirDx, 18).ToArray());
        Assert.Equal(c.Slice(co.Terrain, 0x19 * 4).ToArray(), s.Slice(so.Terrain, 0x19 * 4).ToArray());
    }

    [SotsbFact]
    public void Effect_and_ageing_texts_read_the_program_strings()
    {
        var texts = Blades.Value.Texts();
        foreach (var k in GoldBox.Core.Game.SotsbEffectTexts.All)
            Assert.True(texts.ContainsKey(k), k);
        Assert.Equal("is ", texts["EffectMsg.SotsbIs"]);
        Assert.Equal("gains ", texts["EffectMsg.SotsbGains"]);
        Assert.Equal("an item", texts["EffectMsg.SotsbAnItem"]);
        Assert.Equal("is coughing", texts["CombatMsg.HandlerCoughing"]);
        Assert.Equal("paralyzed by poison", texts["EffectMsg.SotsbParalyzedByPoison"]);
        Assert.Equal("Giant Strength", texts["EffectMsg.SotsbGiantStrength"]);
        // the spell routines' words (s158, SotsbEffectTexts.BySpell; DOSBox-X: Protection From Good "is Protected")
        Assert.Equal("Protected", texts["EffectMsg.SotsbProtected"]);
        Assert.Equal("Affected", texts["EffectMsg.SotsbAffected"]);
        Assert.Equal("Resistant to Cold", texts["EffectMsg.SotsbResistCold"]);
        Assert.Equal("STUNNED", texts["EffectMsg.SotsbStunned"]);
        // the camp's Memorize / Scribe question (tpov_00e1:10a7)
        Assert.Equal("Scribe", texts["Msg.SotsbScribeWord"]);
        Assert.Equal("memorize", texts["Msg.SotsbMemorizeWord"]);
        Assert.Equal(" these spells?", texts["Msg.SotsbTheseSpells"]);
        Assert.Equal("is looking very old", texts[GoldBox.Core.Game.SotsbAging.Warning]);
        Assert.Equal("dies from age", texts[GoldBox.Core.Game.SotsbAging.Dies]);
        Assert.Equal("'s body for valuables.", texts[GoldBox.Core.Game.SotsbAging.Body]);
        // the spell routines' own lines (s173, sotsb13): resolution texts and tpov_0151:173f / :270f messages
        Assert.Equal("falls Asleep", texts["EffectMsg.SotsbFalls"] + texts["EffectMsg.SotsbAsleep"]);
        Assert.Equal("invisible", texts["EffectMsg.SotsbInvisibleWord"]);
        Assert.Equal("Knock-Knock", texts["EffectMsg.SotsbKnockKnock"]);
        Assert.Equal("has been cursed!", texts["EffectMsg.SotsbHasBeenCursed"]);
        Assert.Equal("paralyzed", texts["EffectMsg.SotsbParalyzedWord"]);
        Assert.Equal("protected", texts["EffectMsg.SotsbProtectedWord"]);
        // the camp Display tpov_00e1:158d (s173): its effect names DS:2227 + 38·id and its none line
        Assert.Equal(" <No Magical Effects>", texts["Msg.SotsbNoMagicalEffects"]);
        Assert.Equal("Blessed", texts["EffectLabel.Sotsb1"]);
        Assert.Equal("POISONED", texts["EffectLabel.Sotsb55"]);
        Assert.Equal("Giant Strength", texts["EffectLabel.Sotsb113"]);
        Assert.False(texts.ContainsKey("EffectLabel.Sotsb122")); // 0x7A on is not a string[37]
        Assert.Equal("is now 18 years old", texts["EffectMsg.SotsbNow18"]);
        Assert.Equal("becomes younger", texts["EffectMsg.SotsbYounger"]);
        Assert.Equal("has an item un-cursed", texts["EffectMsg.SotsbItemUncursed"]);
        Assert.Equal("no longer a statue", texts["EffectMsg.SotsbNoLongerStatue"]);
        Assert.Equal("unaffected", texts["EffectMsg.SotsbUnaffectedWord"]); // s173 lane J: 67, 70, ADD EP
        Assert.Equal("smashes them flat", texts["EffectMsg.SotsbSmashesFlat"]);
        Assert.Equal("Already been targeted", texts["CombatMsg.AlreadyTargeted"]);
        Assert.Equal("Cannot target yourself", texts["CombatMsg.SotsbCannotTargetSelf"]);
        Assert.Equal("Congratulations the party gains experience!", texts["EffectMsg.SotsbXpParty"]);
        Assert.Equal("Congratulations ", texts["EffectMsg.SotsbXpMember"]);
        Assert.Equal(" gains experience!", texts["EffectMsg.SotsbXpMemberEnd"]);
        foreach (var key in GoldBox.Core.Game.SotsbEffectTexts.All.Where(k => k.StartsWith("EffectMsg.Sotsb", StringComparison.Ordinal)))
            Assert.True(texts.ContainsKey(key), key);
    }

    [SotsbFact]
    public void The_catalogue_reads_every_key()
    {
        var p = Blades.Value;
        var texts = p.Texts();
        var words = p.ItemWords();
        Assert.Equal(SotsbTextCatalog.Overlay.Count + SotsbTextCatalog.Image.Count + words.Count + p.EffectNames().Count, texts.Count);
        Assert.Equal(514, SotsbTextCatalog.Overlay.Count); // + the pick's caster line; + 67's and 70's words and ADD EP's 3 (s173 lane J); + the spell routines' 6 resolution texts and 12 message lines, the camp Display's none line (s173); 378 + the start menu's 6, the title's 22 credits, the temple's and Buy's 20, the swallow's 3, the effect handlers' 9, the ageing's 11, the fight's own 5, Modify's words, Delayed Blast Fireball's 3, the breath's 3 (s156) the item use's oops, the bundle's list title, the pool Take's question and the camp Fix's 7 (s157)
        Assert.Equal(138, SotsbTextCatalog.Image.Count); // + the debug word DS:190F (s233) + spell 21's DS:2A05 (s173) + the effect handlers' 6 DS strings (s156), the ageing prompt DS:0B54 (s157), the spell routines' 22 words and the camp question's 3 (s158)
        Assert.Equal(187, SotsbTextCatalog.OwnKeys.Count); // + the pick's caster line; + the 5 of lane J (s173); + the spell routines' 19 and Display's none line (s173) + the spell routines' 22 words and the camp question's 3 (s158); + CombatMsg.SotsbLeftInVault (s156 lane F3), CombatMsg.SotsbScrollOops, Msg.SotsbInBundle, Msg.SotsbAgeContinue, Msg.WillYouTake (a leading space Curse's lacks), the camp Fix's 7 Msg.SotsbFix* (s157)
        Assert.Equal(SotsbTextCatalog.Overlay.Count + SotsbTextCatalog.Image.Count - 186, SotsbTextCatalog.PairedWithCotab);
        // The title screen (root:008b): start word, two lines, the menu's prompt and words, the demo loop's prompt, in
        // the code segment's order.
        Assert.Equal("Gem", texts["PartyMsg.DebugWord"]); // DS:190F, copied to DS:A5E6: J and Alt-X (ParamStr(2))
        Assert.Equal([0x0, 0x5, 0x2D, 0x55, 0x64, 0x6E], new[] { "PartyMsg.StartWord", SotsbTextCatalog.TitleLineKey + 1,
            SotsbTextCatalog.TitleLineKey + 2, "PartyMsg.TitlePrompt", "PartyMsg.TitleWords", SotsbTextCatalog.DemoPromptKey }
            .Select(k => SotsbTextCatalog.Image[k]));
        Assert.Equal(" will you take? ", texts["Msg.WillYouTake"]); // the pool Take's question, DOSBox-X s157
        Assert.Equal(2, texts["PartyMsg.TitleWords"].Split(' ').Length);
        Assert.Contains("Silver Blades", texts[SotsbTextCatalog.TitleLineKey + 1], StringComparison.Ordinal);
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
        foreach (var k in SotsbTextCatalog.Overlay.Keys.Where(k => !SotsbTextCatalog.OwnKeys.Contains(k)))
            Assert.Equal(theirs[k], mine[k]);
    }

    /// <summary>The after-combat results tpov_0072:0518 end the effects DS:1B42 + i (i = 0..10), and the temple's
    /// disease entry reads DS:1B3E..1B41 (docs/re/sotsb-town.md sections 3, 5).</summary>
    [SotsbFact]
    public void The_after_combat_and_temple_tables_are_the_programs()
    {
        var ds = Blades.Value.Program.Ds.ToArray();
        Assert.Equal(GoldBox.Core.Game.AfterCombat.SotsbEndedEffects, ds[0x1B42..0x1B4D]);
        Assert.Equal(GoldBox.Core.Game.SotsbTemple.Diseases, ds[0x1B3E..0x1B42]);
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
        // Slot gains: classes 0, 3, 4, 5, levels 2..18 × 7 spell levels: 17 × 7 = 119 bytes, the 187-byte row's bytes
        // that are not the levels 2..18 longints (68), so the experience file and this one share no byte.
        var gains = set.LevelStats.SlotGains!;
        Assert.Equal([0, 3, 4, 5], gains.Select(g => g.Class));
        Assert.All(gains, g => Assert.Equal(Enumerable.Range(2, 17), g.Levels.Select(v => v.Level)));
        Assert.All(gains, g => Assert.All(g.Levels, v => Assert.Equal(7, v.Gains.Length)));
        Assert.Equal(17 * 7 + 17 * 4, 0xBB);
        Assert.Equal(6, set.Creation!.ClassesByRace.Races.Count);
        Assert.Equal(6, set.AiSteps!.Rows.Count);
        Assert.Null(set.TurnUndead);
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
        // sotsb-program-tables.md section 2).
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
        // Curse's Human row 7 (sotsb-program-tables.md section 4 [?]).
        int[] curseRace = [0, 2, 4, 1, 3, 5, 6];
        for (int r = 1; r <= 6; r++)
            Assert.Equal(cl2.ThiefRace.Races.Single(x => x.Race == curseRace[r]).Skills, l.ThiefRace.Races.Single(x => x.Race == r).Skills);
        // The race / class list: SotSB's rows 1..6 are Curse's rows of the same race (Elf, Half-Elf, Dwarf, Gnome,
        // Halfling, Human = Curse 2, 4, 1, 3, 5, 7: no Half-Orc), class ids and padding alike.
        int[] curseByName = [0, 2, 4, 1, 3, 5, 7];
        for (int r = 1; r <= 6; r++)
        {
            var (a, b) = (mine.Creation!.ClassesByRace.Races.Single(x => x.Race == r), theirs.Creation!.ClassesByRace.Races.Single(x => x.Race == curseByName[r]));
            Assert.Equal(b.Classes, a.Classes);
            Assert.Equal(b.Padding, a.Padding);
        }
        // The combat map's tables against Curse's (DS:2696, 26A4, 27A4, 034C): directions and feature steps the same;
        // terrain entries 0..25 the same, then SotSB's own; the icon cells' base is terrain entry 29 (size 0's row holds
        // terrain-shaped entries 29 and 30, as Curse's 64 and 65), sizes 1..4 Curse's.
        var (cm, cds, sds) = (Blades.Value.Offsets.CombatMapTables!, c.Program.Ds.ToArray(), Blades.Value.Program.Ds.ToArray());
        var cco = c.Offsets.CombatMap!;
        Assert.Equal(cds.AsSpan(cco.DirDx, 18).ToArray(), sds.AsSpan(cm.Directions, 18).ToArray());
        Assert.Equal(cds.AsSpan(cco.FeatureSteps!.Value, 8).ToArray(), sds.AsSpan(cm.FeatureSteps, 8).ToArray());
        Assert.Equal(cds.AsSpan(cco.Terrain, 4 * 26).ToArray(), sds.AsSpan(cm.Terrain, 4 * 26).ToArray());
        Assert.Equal(cm.Terrain + 4 * 29, cm.IconCells);
        Assert.Equal(cds.AsSpan(cco.IconDelta + 8, 32).ToArray(), sds.AsSpan(cm.IconCells + 8, 32).ToArray());
        // The AI's step table: Curse's (and PoR's) cell for cell.
        Assert.Equal(theirs.AiSteps!.Rows, mine.AiSteps!.Rows, (x, y) => x.Row == y.Row && x.Attempts.SequenceEqual(y.Attempts));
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

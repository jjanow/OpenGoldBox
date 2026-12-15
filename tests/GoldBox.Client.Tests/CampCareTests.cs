using GoldBox.Core.Shell;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>The camp-care options (docs/qol-plan.md "Lane A"): FIX in the camp menu, spell sets, rest re-memorising.</summary>
public class CampCareTests
{
    private sealed class Script(params object?[] answers)
    {
        private readonly Queue<object?> _answers = new(answers);
        public List<PlayerRequest> Asked { get; } = [];

        public object? Ask(PlayerRequest r)
        {
            Asked.Add(r);
            if (_answers.Count == 0)
                throw new InvalidOperationException($"no answer left for {r}");
            return _answers.Dequeue();
        }

        public int Left => _answers.Count;
    }

    private static EclCharacter Member(string name, byte hp = 10, byte max = 10)
    {
        var c = new EclCharacter { Name = name };
        c[EffectHandlers.InPlay] = 1;
        c[EffectHandlers.HpMax] = max;
        c[EffectHandlers.Hp] = hp;
        return c;
    }

    private static CampContext Camp(Script s, CampCareOptions care, params EclCharacter[] members) =>
        Camp(s, care, false, members);

    private static CampContext Camp(Script s, CampCareOptions care, bool cotab, params EclCharacter[] members)
    {
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        var t = new TradeContext
        {
            Dialog = new Dialog(s.Ask, new TextWindow()),
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = n => 0,
        };
        var c = CampScreenTests.Camp(t);
        var fx = new EffectHandlers(_ => 0) { List = () => p.Members, CurrentCharacter = () => p.Current };
        return new CampContext
        {
            Trade = c.Trade,
            State = c.State,
            Spells = c.Spells,
            Rest = c.Rest,
            Memory = c.Memory,
            Cast = c.Cast,
            Care = care,
            CotabCast = cotab,
            CotabPics = cotab,
            Fix = new CampFix(c.Rest, n => (ushort)(n - 1), (m, n) => fx.RestoreHitPoints(m, n, false)), // d8s roll 8
        };
    }

    private static CampCareOptions On(bool sets = false) => new() { SpellSets = () => sets };

    [Fact]
    public void The_camp_line_is_the_shells_with_fix_standard_and_sets_before_exit()
    {
        // The 1992 shell's Encamp line on PoR and Curse alike (backlog step 18b merge steps 5 and 6): FIX standard, no CAMP
        // FIX option; no LOAD without a save book; SPELL SETS adds no word (the line is full: its STORE / RESTORE are under
        // the shell's MEMORIZE)
        foreach (bool cotab in new[] { false, true })
        {
            var c = Camp(new Script(), new CampCareOptions(), cotab, Member("A"));
            Assert.True(CampCare.FixOffered(c));
            Assert.Equal(["SAVE", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "EXIT"], ShellCamp.WordsOf(CampScreens.CampRulesOf(c)));
        }
        Assert.Equal(["SAVE", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "EXIT"],
            ShellCamp.WordsOf(CampScreens.CampRulesOf(Camp(new Script(), On(sets: true), Member("A")))));
        Assert.DoesNotContain(OptionGroups.Build(new ClientSettings(), new OptionHooks()).SelectMany(g => g.Toggles),
            t => t.Row.StartsWith("CAMP FIX", StringComparison.Ordinal));
    }

    [Fact]
    public void Fix_from_the_camp_menu_heals_over_a_quiet_rest()
    {
        var cleric = Member("CLERIC");
        cleric[CampFix.ClericLevel1Slots] = 2;
        var hurt = Member("HURT", 1, 30);
        // F (index 5 of SAVE VIEW MAGIC REST ALTER FIX EXIT), then EXIT; no rest-time menu, no key polls between
        var s = new Script(5, 6);
        var c = Camp(s, On(), cleric, hurt);
        Assert.False(VenueScreens.Camp(c));
        Assert.Equal(17, hurt[EffectHandlers.Hp]);                    // 2 slots × 1d8 (8) = 16
        Assert.Equal("04:30", GameClock.Format(c.Memory));           // 240 + 2 × 15 minutes
        Assert.Empty(s.Asked.OfType<DelayRequest>());
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Spell_sets_store_and_restore_as_pending_memorising()
    {
        var sean = Member("SEAN");
        sean[0xB2] = 3;                                               // cleric level 1: 3 slots
        sean[CampSpells.Known + 3] = 1;
        sean[CampSpells.Known + 5] = 1;
        sean[CampSpells.Memorised + 0] = 3;
        sean[CampSpells.Memorised + 1] = 3;
        sean[CampSpells.Memorised + 2] = 5;
        var care = On(sets: true);
        var c = Camp(new Script(), care, sean);
        Assert.Equal(1, CampCare.Store(care.Sets, c.Party.Members, c.Spells));
        Assert.Equal([3, 3, 5], care.Sets.For("SEAN"));
        FightSpells.RemoveSpell(sean, 3, keep: false);                // two spells cast
        FightSpells.RemoveSpell(sean, 5, keep: false);
        Assert.Equal(2, CampCare.Restore(care.Sets, c.Party.Members, c.Spells));
        var slots = Enumerable.Range(0, CampSpells.Slots).Select(i => sean[CampSpells.Memorised + i]).Where(b => b != 0).ToList();
        Assert.Equal([3, 3 + 0x80, 5 + 0x80], slots.Order().ToList());
        // the save section round trip
        var node = care.Sets.Write();
        var back = new SpellSetStore();
        back.Read(node);
        Assert.Equal([3, 3, 5], back.For("SEAN"));
        back.Read(null);
        Assert.Empty(back.Sets);
    }

    [Fact]
    public void Spell_sets_from_magic_memorize_store_then_restore()
    {
        var sean = Member("SEAN");
        sean[0xB2] = 1;
        sean[CampSpells.Known + 3] = 1;
        sean[CampSpells.Memorised] = 3;
        // MAGIC (index 2), MEMORIZE (1), then the sets' line MEMORIZE STORE RESTORE EXIT: STORE 1, key, RESTORE 2, key,
        // EXIT 3; Magic's EXIT 5, the camp's EXIT 6
        var s = new Script(2, 1, 1, null, 2, null, 3, 5, 6);
        var care = On(sets: true);
        var c = Camp(s, care, sean);
        Assert.False(VenueScreens.Camp(c));
        Assert.Equal([3], care.Sets.For("SEAN"));
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void A_cast_spell_stays_pending_and_the_camp_keeps_it_on_every_game()
    {
        // The shell's standard (s193, step 18b merge step 2): the Client keeps a cast spell pending, the camp's entry
        // keeps the pending spells (PoD's tpov_006b:0221), with no option.
        _ = new ClientSettings();                                     // the Client's assembly loaded: its standards on
        Assert.True(FightSpells.KeepCastSpells());
        var sean = Member("SEAN");
        sean[CampSpells.Memorised] = 3;
        FightSpells.RemoveSpell(sean, 3, keep: true);                 // PoD tpov_00ec:186d
        Assert.Equal(3 + 0x80, sean[CampSpells.Memorised]);
        var c = Camp(new Script(), new CampCareOptions(), sean);
        CampCare.ResetParty(c);
        Assert.Equal(3 + 0x80, sean[CampSpells.Memorised]);          // the camp's entry keeps it
        sean[CampSpells.Memorised] = 3;
        FightSpells.RemoveSpell(sean, 3, keep: false);
        Assert.Equal(0, sean[CampSpells.Memorised]);
    }

    private static CampCareOptions Levelled(DifficultyLevel? level, List<DifficultyLevel> set) =>
        new() { Level = () => level, SetLevel = set.Add };

    [Fact]
    public void Alter_anim_flips_the_animation_byte_on_every_game()
    {
        // The shell's ANIM (backlog step 18b merge step 3; Curse's Pics tpov_009d:1d38 and PoR's Pics gone): ANIM (5)
        // twice, then Exit (6); the line comes back with ANIM lit.
        foreach (bool cotab in new[] { false, true })
        {
            var s = new Script(5, 5, 6);
            var c = Camp(s, new CampCareOptions(), cotab, Member("A"));
            Assert.Equal(1, c.Memory.CotabAnimationOn); // start-up tpov_0060:0054
            CampScreens.Alter(c);
            Assert.Equal(3, s.Asked.Count);
            Assert.Equal(1, c.Memory.CotabAnimationOn); // flipped twice
            Assert.Equal(5, ((ChoiceRequest)s.Asked[1]).Selected);
            var once = new Script(5, 6);
            var c1 = Camp(once, new CampCareOptions(), cotab, Member("A"));
            CampScreens.Alter(c1);
            Assert.Equal(0, c1.Memory.CotabAnimationOn);
            Assert.True(CotabPictures.FirstFrameOnly(c1.Memory, CotabPictures.PicFile));
        }
    }

    [Fact]
    public void Curse_animation_off_keeps_the_first_frame_of_the_next_PIC_or_FINAL_load()
    {
        var m = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13);
        CotabPictures.PicLoaded(m, 0x1D);
        Assert.False(m.LoadedPictureFirstFrameOnly);
        m.CotabAnimationOn = 0;
        CotabPictures.PicLoaded(m, 0x1D);            // the same set: the loader reads nothing, the frames stay
        Assert.False(m.LoadedPictureFirstFrameOnly);
        CotabPictures.PicLoaded(m, 1);               // the next load: count byte 1 (tpov_0110:0271)
        Assert.True(m.LoadedPictureFirstFrameOnly);
        CotabPictures.PicLoaded(m, 3, CotabPictures.SpriteFile); // SPRIT is not PIC / FINAL: every frame
        Assert.False(m.LoadedPictureFirstFrameOnly);
        Assert.True(CotabPictures.FirstFrameOnly(m, CotabPictures.FinalFile));
        Assert.Equal([4u], CotabPictures.LoadedFrames([4u, 3u, 1u], true));
        Assert.Equal([4u, 3u], CotabPictures.LoadedFrames([4u, 3u], false));
        CotabPictures.Freed(m);
        Assert.False(m.LoadedPictureFirstFrameOnly);
    }

    [Fact]
    public void Alter_is_the_1992_line_on_every_game_with_level_standard()
    {
        // The shell's Alter (backlog step 18b merge step 3): ORDER DROP SPEED ICON LEVEL ANIM EXIT on PoR and Curse, LEVEL
        // with DIFFICULTY at ORIGINAL too (read as VETERAN), no prompt, the member keys on the line.
        foreach (bool cotab in new[] { false, true })
        {
            var set = new List<DifficultyLevel>();
            var s = new Script(6); // Exit
            var c = Camp(s, Levelled(null, set), cotab, Member("A"));
            CampScreens.Alter(c);
            var menu = Assert.IsType<ChoiceRequest>(Assert.Single(s.Asked));
            Assert.Equal(["ORDER", "DROP", "SPEED", "ICON", "LEVEL", "ANIM", "EXIT"], menu.Items);
            Assert.Null(menu.MenuPrompt);
            Assert.Equal(0, menu.Selected);
            Assert.True(menu.PartySelect);
            Assert.True(menu.ExtendedKeysPickFirst);
            Assert.Empty(set);
        }
    }

    [Fact]
    public void Alter_level_lights_the_current_level_and_sets_the_pick()
    {
        var set = new List<DifficultyLevel>();
        // Level, then CHAMPION; Level again, then Cancel (the menu's cancel answer); then Exit.
        var s = new Script(4, 4, 4, null, 6);
        var c = Camp(s, Levelled(DifficultyLevel.Squire, set), Member("A"));
        CampScreens.Alter(c);
        Assert.Equal(5, s.Asked.Count);
        var level = Assert.IsType<ChoiceRequest>(s.Asked[1]);
        Assert.Equal(["NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION"], level.Items);
        Assert.Null(level.MenuPrompt);
        Assert.Equal(1, level.Selected);        // the current level lit (SQUIRE)
        Assert.True(level.SelectedAlways);
        Assert.True(level.PartySelect);         // Home / End: the party selection, the level kept
        Assert.Equal(4, ((ChoiceRequest)s.Asked[2]).Selected); // back to Alter with LEVEL lit
        Assert.Equal(4, ((ChoiceRequest)s.Asked[4]).Selected); // after a cancelled pick as well
        Assert.Equal([DifficultyLevel.Champion], set); // the cancelled second pick changed nothing

        // ORIGINAL reads as VETERAN.
        var s0 = new Script(4, null, 6);
        CampScreens.Alter(Camp(s0, Levelled(null, set), Member("A")));
        Assert.Equal(2, ((ChoiceRequest)s0.Asked[1]).Selected);

        // End in the level menu: the next member, the level kept, back to Alter.
        var s2 = new Script(4, ChoiceRequest.NextMember, 6);
        var c2 = Camp(s2, Levelled(DifficultyLevel.Squire, set), Member("A"), Member("B"));
        CampScreens.Alter(c2);
        Assert.Equal(1, c2.Party.CurrentIndex);
        Assert.Single(set);
    }

    [Fact]
    public void Alter_level_reads_the_difficulty_setting()
    {
        var settings = new ClientSettings { DifficultyChoice = DifficultyLevel.Adept };
        var o = CampCare.Options(settings, new GoldBox.Data.Module.QolSaveSections());
        Assert.Equal(DifficultyLevel.Adept, o.Level());
        settings.DifficultyChoice = null;
        Assert.Null(o.Level());
    }
}

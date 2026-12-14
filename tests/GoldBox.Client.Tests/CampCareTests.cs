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

    private static CampCareOptions On(bool fix = false, bool sets = false) =>
        new() { Fix = () => fix, SpellSets = () => sets };

    [Fact]
    public void Pools_fix_on_the_party_of_the_dosbox_run()
    {
        // The PoR counterpart of the s80 DOSBox-X run of PoD's FIX (docs/re/cotab-fix.md "Checked in DOSBox-X"): one
        // cleric with Wisdom 18 and 3 level 1 slots; two Wisdom-3 members who know the cures (capacity only); a fighter
        // 29 HP down; one member blind, one cursed; the fighter is the current character.
        static EclCharacter Caster(string name, byte wis, byte l1, byte l3)
        {
            var c = Member(name, 90, 90);
            c[0x12] = wis;
            c[CampFix.ClericLevel1Slots] = l1;
            c[CampSpells.SlotBase + 3] = l3;
            c[CampSpells.Known + CampFix.CureLight] = 1;
            c[CampSpells.Known + CampFix.CureBlindness] = 1;
            c[CampSpells.Known + CampFix.RemoveCurse] = 1;
            return c;
        }
        var binky = Member("BINKY", 60, 89);
        var clarissa = Member("CLARISSA", 120, 120);
        clarissa.Effects.Add([CampFix.Blind, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var paine = Member("PAINE", 96, 96);
        paine.Effects.Add([CampFix.Cursed, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var s = new Script(5, null, null, null, 6);
        var c = Camp(s, On(fix: true), binky, Caster("GUY", 3, 2, 0), clarissa, Caster("DOMINIC", 18, 3, 0),
            Caster("ABAGAIL", 3, 5, 4), paine);
        c.Fix!.Pools = () => true;
        Assert.False(VenueScreens.Camp(c, null));
        // capacity 9 × (2 + 3 + 5) = 90 > 29 missing: 45 minutes ÷ (90 div 29 = 3) = 15; no second round needed.
        Assert.Equal("00:15", GameClock.Format(c.Memory));
        Assert.Equal(84, binky[EffectHandlers.Hp]);                   // 3 × 1d8 (8): PoD (capacity in the pool) filled him
        Assert.False(clarissa.HasEffect(CampFix.Blind));               // PoD cured the current character instead
        Assert.False(paine.HasEffect(CampFix.Cursed));                 // PoD's routine took 0x2B: the curse stayed
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Camp_fix_row_steps_off_curse_pools()
    {
        var s = new ClientSettings();
        int saves = 0;
        var t = SettingToggle.Fix(s, () => saves++);
        Assert.Equal("CAMP FIX: OFF", t.Row);
        Assert.All(t.Help, h => Assert.True(h.Length <= 37, h));
        t.Flip();
        Assert.True(s.CampFix);
        Assert.False(s.CampFixPools);
        Assert.Equal("CAMP FIX: CURSE", t.Row);
        t.Flip();
        Assert.True(s.CampFix && s.CampFixPools);
        Assert.Equal("CAMP FIX: POOLS", t.Row);
        var o = CampCare.Options(s, new GoldBox.Data.Module.QolSaveSections());
        Assert.True(o.Fix() && o.FixPools());
        t.Flip();
        Assert.False(s.CampFix || s.CampFixPools);
        Assert.Equal(3, saves);
    }

    [Fact]
    public void Options_off_leave_the_camp_line_and_prompt_as_they_are()
    {
        var c = Camp(new Script(), new CampCareOptions(), Member("A"));
        var (line, prompt, cols) = CampCare.MenuLine(c, "Save View Magic Rest Alter Exit", "Camp: ");
        Assert.Equal("Save View Magic Rest Alter Exit", line);
        Assert.Equal("Camp: ", prompt);
        Assert.Null(cols);
    }

    [Fact]
    public void Curse_has_fix_on_its_camp_line_with_every_option_off()
    {
        // DOSBox-X s121 (the shipped save, Encamp): "CAMP:SAVE VIEW MAGIC REST ALTER FIX EXIT", 40 columns, the prompt
        // (GAME.OVR 0x1B382, no trailing space) at column 0 and SAVE at column 5
        var c = Camp(new Script(), new CampCareOptions(), true, Member("A"));
        Assert.True(CampCare.FixOffered(c));
        var (line, prompt, cols) = CampCare.MenuLine(c, "Save View Magic Rest Alter Exit", "Camp:");
        Assert.Equal("Save View Magic Rest Alter Fix Exit", line);
        Assert.Equal("Camp:", prompt);
        Assert.Equal([-1, 4, 9, 15, 20, 26, 30], cols);
        Assert.False(CampCare.FixOffered(Camp(new Script(), new CampCareOptions(), Member("A")))); // PoR: the option
    }

    [Fact]
    public void Fix_goes_before_exit_and_the_line_starts_right_after_the_prompt_as_in_curse()
    {
        var c = Camp(new Script(), On(fix: true), Member("A"));
        var (line, prompt, cols) = CampCare.MenuLine(c, "Save View Magic Rest Alter Exit", "Camp: ");
        Assert.Equal("Save View Magic Rest Alter Fix Exit", line);
        Assert.Equal("Camp:", prompt);
        // relative to the menu start (prompt + 1): SAVE at column 5, EXIT ending at column 39 (DOSBox-X, Curse)
        Assert.Equal([-1, 4, 9, 15, 20, 26, 30], cols);
        Assert.Equal(39, prompt!.Length + 1 + cols![^1] + "EXIT".Length - 1);
        var (both, p2, _) = CampCare.MenuLine(Camp(new Script(), On(fix: true, sets: true), Member("A")),
            "Save View Magic Rest Alter Exit", "Camp: ");
        Assert.Equal("Save View Magic Rest Alter Fix seTs Exit", both);
        Assert.Null(p2);                                               // 40 columns: no room for the prompt
        Assert.Equal("SVMRAFTE", CampScreens.ParseMenu(both).Hotkeys);
    }

    [Fact]
    public void Fix_from_the_camp_menu_heals_over_a_quiet_rest()
    {
        var cleric = Member("CLERIC");
        cleric[CampFix.ClericLevel1Slots] = 2;
        var hurt = Member("HURT", 1, 30);
        // F (index 5 of SAVE VIEW MAGIC REST ALTER FIX EXIT), then EXIT; no rest-time menu, no key polls between
        var s = new Script(5, 6);
        var c = Camp(s, On(fix: true), cleric, hurt);
        Assert.False(VenueScreens.Camp(c, null));
        Assert.Equal(17, hurt[EffectHandlers.Hp]);                    // 2 slots × 1d8 (8) = 16
        Assert.Equal("04:30", GameClock.Format(c.Memory));           // 240 + 2 × 15 minutes
        Assert.Empty(s.Asked.OfType<DelayRequest>());
        Assert.Equal(0, s.Left);
    }

    [Fact]
    public void Pools_fix_from_the_camp_menu_heals_and_cures_the_blind()
    {
        var cleric = Member("CLERIC");
        cleric[CampFix.ClericLevel1Slots] = 2;
        cleric[CampSpells.SlotBase + 3] = 1;
        cleric[0x12] = 12;
        cleric[CampSpells.Known + CampFix.CureLight] = 1;
        cleric[CampSpells.Known + CampFix.CureBlindness] = 1;
        var blind = Member("BLIND");
        blind.Effects.Add([CampFix.Blind, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var hurt = Member("HURT", 1, 30);
        var s = new Script(5, null, 6);                               // F, the cure message's pause, then EXIT
        var c = Camp(s, On(fix: true), cleric, blind, hurt);
        c.Fix!.Pools = () => true;
        Assert.False(VenueScreens.Camp(c, null));
        Assert.Equal(17, hurt[EffectHandlers.Hp]);                    // 2 × 1d8 (8): the capacity is not added (fixed)
        Assert.False(blind.HasEffect(CampFix.Blind));
        Assert.Equal("00:30", GameClock.Format(c.Memory));           // 2 × 15 minutes, no base hours
        Assert.Null(c.Fix.Said);                                      // the message hook is taken off again
        Assert.Single(s.Asked.OfType<DelayRequest>());                // "regains sight" (PoR's text) with its pause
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
    public void Spell_sets_from_the_camp_menu_store_then_restore()
    {
        var sean = Member("SEAN");
        sean[0xB2] = 1;
        sean[CampSpells.Known + 3] = 1;
        sean[CampSpells.Memorised] = 3;
        // T (SETS: index 5 of SAVE VIEW MAGIC REST ALTER SETS EXIT), S(tore) 0, key, R(estore) 1, key, E(xit) 2, EXIT 6
        var s = new Script(5, 0, null, 1, null, 2, 6);
        var care = On(sets: true);
        var c = Camp(s, care, sean);
        Assert.False(VenueScreens.Camp(c, null));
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
    public void Curse_alter_pics_flips_pictures_and_animation_as_tpov_009d_1d38()
    {
        // Alter: Pics (4); Curse's menu: Animation (1), Pics (0), then with pictures off only "Pics off  Exit": Pics (0),
        // Escape (null: the routine's 0 ends the loop, set CS:1CD7); Alter: Exit (5).
        var s = new Script(4, 1, 0, 0, null, 5);
        var c = Camp(s, new CampCareOptions(), true, Member("A"));
        Assert.Equal((1, 1), (c.Memory.CotabPicturesOn, c.Memory.CotabAnimationOn)); // start-up tpov_0060:0054
        CampScreens.Alter(c);
        Assert.Equal(6, s.Asked.Count);
        var first = Assert.IsType<ChoiceRequest>(s.Asked[1]);
        Assert.Equal("PAE", first.Hotkeys);           // "Pics on  Animation on  Exit"
        Assert.Null(first.MenuPrompt);                // the empty prompt CS:1CD8
        Assert.False(first.PartySelect);
        Assert.Equal("PAE", ((ChoiceRequest)s.Asked[2]).Hotkeys); // animation off, still offered with pictures on
        var off = Assert.IsType<ChoiceRequest>(s.Asked[3]);
        Assert.Equal("PE", off.Hotkeys);              // pictures off: no animation entry
        Assert.Equal("PAE", ((ChoiceRequest)s.Asked[4]).Hotkeys);
        Assert.Equal((1, 0), (c.Memory.CotabPicturesOn, c.Memory.CotabAnimationOn));
        Assert.Equal(['P', 'A', 'E'], first.Items.Select(i => i[0]).ToArray());

        // PoR's Pics stays the monsters / portraits menu.
        var por = new Script(4, 2, 5);
        CampScreens.Alter(Camp(por, new CampCareOptions(), Member("A")));
        Assert.Equal("MPE", ((ChoiceRequest)por.Asked[1]).Hotkeys);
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
    public void Difficulty_original_leaves_alter_as_por_has_it()
    {
        var set = new List<DifficultyLevel>();
        var s = new Script(5); // Exit
        var c = Camp(s, Levelled(null, set), Member("A"));
        CampScreens.Alter(c);
        var menu = Assert.IsType<ChoiceRequest>(Assert.Single(s.Asked));
        Assert.Equal(["ORDER", "DROP", "SPEED", "ICON", "PICS", "EXIT"], menu.Items);
        Assert.Equal("ALTER:", menu.MenuPrompt);
        Assert.Equal("ODSIPE", menu.Hotkeys);
        Assert.Equal(0, menu.Selected);
        Assert.Empty(set);
    }

    [Fact]
    public void Difficulty_on_adds_level_before_exit_and_its_menu_sets_the_level()
    {
        var set = new List<DifficultyLevel>();
        // Level, then CHAMPION; Level again, then Cancel (the sub-menu's cancel answer); then Exit.
        var s = new Script(5, 4, 5, 5, 6);
        var c = Camp(s, Levelled(DifficultyLevel.Squire, set), Member("A"));
        CampScreens.Alter(c);
        Assert.Equal(5, s.Asked.Count);
        var alter = Assert.IsType<ChoiceRequest>(s.Asked[0]);
        Assert.Equal(["ORDER", "DROP", "SPEED", "ICON", "PICS", "LEVEL", "EXIT"], alter.Items);
        Assert.Equal("ODSIPLE", alter.Hotkeys);
        Assert.Null(alter.MenuPrompt); // 37 columns: no room for "Alter:" (SotSB's Alter has no prompt)
        Assert.True(alter.PartySelect);
        var level = Assert.IsType<ChoiceRequest>(s.Asked[1]);
        Assert.Equal(["NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION"], level.Items);
        Assert.Equal("NSVAC", level.Hotkeys);
        Assert.Null(level.MenuPrompt);
        Assert.Equal(1, level.Selected);        // the current level lit (SQUIRE)
        Assert.True(level.SelectedAlways);
        Assert.Equal(5, level.CancelIndex);     // Cancel answers past the words: the level is kept
        Assert.True(level.PartySelect);         // Home / End: the party selection, the level kept
        Assert.Equal(5, ((ChoiceRequest)s.Asked[2]).Selected); // back to Alter with LEVEL lit
        Assert.Equal(5, ((ChoiceRequest)s.Asked[4]).Selected); // after a cancelled pick as well
        Assert.Equal([DifficultyLevel.Champion], set); // the cancelled second pick changed nothing

        // End in the level menu: the next member, the level kept, back to Alter.
        var s2 = new Script(5, ChoiceRequest.NextMember, 6);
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

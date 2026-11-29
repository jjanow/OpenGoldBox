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

    private static CampContext Camp(Script s, CampCareOptions care, params EclCharacter[] members)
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
            Fix = new CampFix(c.Rest, n => (ushort)(n - 1), (m, n) => fx.RestoreHitPoints(m, n, false)), // d8s roll 8
        };
    }

    private static CampCareOptions On(bool fix = false, bool sets = false, bool rest = false) =>
        new() { Fix = () => fix, SpellSets = () => sets, RestRememorise = () => rest };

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
    public void A_cast_spell_stays_pending_with_rest_rememorising_and_the_camp_keeps_it()
    {
        var sean = Member("SEAN");
        sean[CampSpells.Memorised] = 3;
        FightSpells.RemoveSpell(sean, 3, keep: true);                 // PoD tpov_00ec:186d
        Assert.Equal(3 + 0x80, sean[CampSpells.Memorised]);
        var c = Camp(new Script(), On(rest: true), sean);
        CampCare.ResetParty(c);
        Assert.Equal(3 + 0x80, sean[CampSpells.Memorised]);          // PoD's camp entry keeps it
        var off = Camp(new Script(), new CampCareOptions(), sean);
        CampCare.ResetParty(off);
        Assert.Equal(0, sean[CampSpells.Memorised]);                 // PoR's drops it
        sean[CampSpells.Memorised] = 3;
        FightSpells.RemoveSpell(sean, 3, keep: false);
        Assert.Equal(0, sean[CampSpells.Memorised]);
    }

    private static CampCareOptions Levelled(DifficultyLevel? level, List<DifficultyLevel> set) =>
        new() { Level = () => level, SetLevel = set.Add };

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

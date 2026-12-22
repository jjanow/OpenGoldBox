using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>The camp's FIX ported from Curse (docs/re/cotab-fix.md, <see cref="CampFix"/>) on hand-made PoR records.</summary>
public class CampFixTests
{
    private static EclCharacter Member(string name, byte hp, byte max, byte clericSlots = 0)
    {
        var c = new EclCharacter { Name = name };
        c[EffectHandlers.InPlay] = 1;
        c[EffectHandlers.HpMax] = max;
        c[EffectHandlers.Hp] = hp;
        c[CampFix.ClericLevel1Slots] = clericSlots;
        return c;
    }

    private static (CampFix Fix, CampState State, EclMemory Memory, List<(EclCharacter, int)> Heals) Make(
        Func<ushort, ushort> random, params EclCharacter[] members) => Make(null, random, members);

    private static (CampFix Fix, CampState State, EclMemory Memory, List<(EclCharacter, int)> Heals) Make(
        GoldBox.Core.Ecl.Profiles.EclProfile? profile, Func<ushort, ushort> random, params EclCharacter[] members)
    {
        var m = profile is null ? new EclMemory() : new EclMemory(profile: profile);
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        m.Party = p;
        m.Write(EclPartyRules.PartySizeCell, (ushort)members.Length);
        var state = new CampState { Camping = true };
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
        var rest = new CampRest(m, state, spells, random, (x, e) => x.Effects.Remove(e), _ => false);
        var heals = new List<(EclCharacter, int)>();
        var fix = new CampFix(rest, random, (c, n) =>
        {
            if (c[EffectHandlers.Status] is not (0 or 1 or 4 or 5))
                return false;
            heals.Add((c, n));
            c.Hp = Math.Min(c.Hp + n, c.HpMax);
            return true;
        });
        return (fix, state, m, heals);
    }

    private sealed class Ui : ICampRestUi
    {
        public int Menus, Polls, Shown, Interrupts;
        public List<bool> Healed { get; } = [];
        public bool ChooseRestTime(RestTimeMenu menu) { Menus++; return true; }
        public bool StopAsked() { Polls++; return false; }
        public void ShowRestTime() => Shown++;
        public void PartyHealed(bool anyone) => Healed.Add(true);
        public void PartyHealed(bool anyone, bool showRestTime) => Healed.Add(showRestTime);
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() => Interrupts++;
    }

    /// <summary>docs/re/wide-hp.md section 7: both bytes of 290 of 300 HP read 255, which looked like nothing to heal.</summary>
    [Fact]
    public void Fix_heals_a_member_above_255_hit_points()
    {
        var big = Member("BIG", 1, 1);
        (big.HpMax, big.Hp) = (300, 290);
        var (fix, _, _, heals) = Make(n => (ushort)(n - 1), Member("CLERIC", 10, 10, 3), big);
        fix.Run(new Ui());
        Assert.Equal([(big, 10)], heals);
        Assert.Equal(300, big.Hp);
    }

    [Fact]
    public void Nothing_happens_when_no_hp_are_missing()
    {
        var (fix, _, m, heals) = Make(_ => 0, Member("CLERIC", 10, 10, 3));
        var ui = new Ui();
        Assert.False(fix.Run(ui));
        Assert.Empty(heals);
        Assert.Equal("00:00", GameClock.Format(m));
    }

    [Fact]
    public void Rest_time_is_the_longest_members_base_plus_slot_minutes()
    {
        // One cleric with 3 level 1 slots: 240 + 3 × 15 = 285 minutes; 50 HP missing (more than the capacity 27).
        var (fix, _, _, _) = Make(_ => 0, Member("CLERIC", 10, 10, 3), Member("FIGHTER", 1, 51));
        Assert.Equal(285, fix.RestMinutes());
        // Little missing: the time is divided by (capacity div missing) as a byte: 27 div 10 = 2.
        var (fix2, _, _, _) = Make(_ => 0, Member("CLERIC", 10, 10, 3), Member("FIGHTER", 41, 51));
        Assert.Equal(142, fix2.RestMinutes());
    }

    [Fact]
    public void A_member_not_okay_adds_no_slot_time_or_capacity()
    {
        // The program re-used the cleric's slot times for a dead member after it (the capacity counted twice): fixed.
        var dead = Member("DEAD", 0, 10, 0);
        dead[EffectHandlers.Status] = 6;
        var (fix, _, _, _) = Make(_ => 0, Member("CLERIC", 10, 10, 2), dead, Member("FIGHTER", 40, 50));
        // missing 10 + 10 = 20; capacity 27 (not 54): 27 div 20 = 1, the time stays 240 + 30
        Assert.Equal(270, fix.RestMinutes());
    }

    [Fact]
    public void Fix_rolls_memorised_cures_rests_quietly_then_rolls_a_cure_per_slot_and_heals_in_order()
    {
        var cleric = Member("CLERIC", 10, 12, 2);
        cleric[CampSpells.Memorised] = CampFix.CureLight;
        cleric[CampSpells.Memorised + 1] = CampFix.CureLight + 0x80; // pending: not rolled
        var a = Member("A", 5, 10);
        var b = Member("B", 1, 20);
        var (fix, state, m, heals) = Make(n => (ushort)(n - 1), cleric, a, b); // every d8 rolls 8
        var ui = new Ui();
        Assert.False(fix.Run(ui));
        // pool: 8 (the memorised Cure Light Wounds) + 2 × 8 (the slots) = 24; handed out 2, 5, 17
        Assert.Equal([(cleric, (byte)2), (a, (byte)5), (b, (byte)17)], heals);
        Assert.Equal(18, b[EffectHandlers.Hp]);
        Assert.Equal(CampFix.CureLight, cleric[CampSpells.Memorised]);   // spells stay memorised
        Assert.Equal(0, ui.Menus);                                       // no rest-time menu, no key poll, no time shown
        Assert.Equal(0, ui.Polls);
        Assert.Equal(0, ui.Shown);
        // 240 + 2 × 15 = 270 minutes of game time; the rest time is put back (0)
        Assert.Equal("04:30", GameClock.Format(m));
        Assert.False(state.RestTimeLeft);
    }

    [Fact]
    public void An_interrupted_fix_heals_nobody()
    {
        var cleric = Member("CLERIC", 10, 12, 1);
        var (fix, _, m, heals) = Make(_ => 0, cleric, Member("A", 1, 30));
        m.Write(CampRest.SafeTicksCell, 1);
        m.Write(CampRest.InterruptPercentCell, 100);                     // the first tick's roll interrupts
        var ui = new Ui();
        Assert.True(fix.Run(ui));
        Assert.Equal(1, ui.Interrupts);
        Assert.Empty(heals);
        Assert.Equal("00:05", GameClock.Format(m));
    }

    [Fact]
    public void A_rest_on_Curse_is_interrupted_by_Curses_cells()
    {
        // DOSBox-X s121 (a save in ECL2 block 2 whose camp vector writes $7ED2 = 1, $7ED3 = 100): the first tick
        // interrupts, the rest time 00:00:55 of an hour. PoR's $6DD2 / $6DD3 mean nothing on Curse's memory.
        var curse = GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13;
        Assert.Equal((CampRest.CotabSafeTicksCell, CampRest.CotabInterruptPercentCell), CampRest.InterruptCells(new EclMemory(profile: curse)));
        Assert.Equal((CampRest.SafeTicksCell, CampRest.InterruptPercentCell), CampRest.InterruptCells(new EclMemory()));
        var (fix, state, m, _) = Make(curse, _ => 0, Member("A", 1, 30));
        m.Write(CampRest.CotabSafeTicksCell, 1);
        m.Write(CampRest.CotabInterruptPercentCell, 100);
        state.RestTime[CampTime.Hours] = 1;
        var ui = new Ui();
        Assert.True(fix.Rest.Run(ui, quiet: false));
        Assert.Equal(1, ui.Interrupts);
        Assert.Equal("00:05", GameClock.Format(m));
        var (fix2, state2, m2, _) = Make(curse, _ => 0, Member("A", 1, 30));
        m2.Write(CampRest.SafeTicksCell, 1);
        m2.Write(CampRest.InterruptPercentCell, 100);                    // PoR's cells: not read on Curse
        state2.RestTime[CampTime.Hours] = 1;
        var ui2 = new Ui();
        Assert.False(fix2.Rest.Run(ui2, quiet: false));
        Assert.Equal(0, ui2.Interrupts);
        Assert.Equal("01:00", GameClock.Format(m2));
    }

    [Fact]
    public void The_days_heal_message_in_a_fix_does_not_show_the_rest_time()
    {
        // A day's rest needs more than PoR's slots give; check the quiet loop itself through Run(ui, quiet).
        var (fix, state, _, _) = Make(_ => 0, Member("A", 1, 30));
        state.RestTime[CampTime.Days] = 1;
        var ui = new Ui();
        Assert.False(fix.Rest.Run(ui, quiet: true));
        Assert.Equal([false], ui.Healed);
        Assert.Equal(0, ui.Shown);
    }
}

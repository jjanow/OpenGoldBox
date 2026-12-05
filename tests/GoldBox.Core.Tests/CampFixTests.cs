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

    private static (CampFix Fix, CampState State, EclMemory Memory, List<(EclCharacter, byte)> Heals) Make(
        Func<ushort, ushort> random, params EclCharacter[] members) => Make(null, random, members);

    private static (CampFix Fix, CampState State, EclMemory Memory, List<(EclCharacter, byte)> Heals) Make(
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
        var heals = new List<(EclCharacter, byte)>();
        var fix = new CampFix(rest, random, (c, n) =>
        {
            if (c[EffectHandlers.Status] is not (0 or 1 or 4 or 5))
                return false;
            heals.Add((c, n));
            c[EffectHandlers.Hp] = (byte)Math.Min(c[EffectHandlers.Hp] + n, c[EffectHandlers.HpMax]);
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

    // ---- Pools of Darkness's FIX (tpov_006b:26f2, the POOLS choice) ------------------------------------------------

    private static EclCharacter Cleric(string name, byte l1, byte l3, byte wis = 12, byte hp = 10, byte max = 10)
    {
        var c = Member(name, hp, max, l1);
        c[CampSpells.SlotBase + 3] = l3;
        c[0x12] = wis;
        c[CampSpells.Known + CampFix.CureLight] = 1;
        c[CampSpells.Known + CampFix.CureBlindness] = 1;
        c[CampSpells.Known + CampFix.RemoveCurse] = 1;
        return c;
    }

    private static void Afflict(EclCharacter c, byte id) => c.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);

    [Fact]
    public void Pools_capacity_time_and_dice_follow_pods_routines()
    {
        // Two clerics: 3 and 2 level 1 slots, 1 level 3 slot each. Capacity 9 × 5 = 45; time the longest, 3 × 15 = 45.
        var (fix, _, _, _) = Make(_ => 0, Cleric("A", 3, 1), Cleric("B", 2, 1), Member("F", 1, 51));
        var n = new CampFix.PoolsCounts();
        fix.Capacity(n);
        Assert.Equal(45, n.Pool);
        Assert.Equal(2, n.RemoveCurse);
        Assert.Equal(2, n.CureBlindness);
        Assert.Equal(5, fix.PoolsRestMinutes(n.Pool, out ushort m));   // dice: one 1d8 per level 1 slot
        Assert.Equal(45, m);                                            // missing 50 ≥ capacity 45: not divided
        // Little missing (10): 45 div (45 div 10 = 4) = 11 minutes.
        var (fix2, _, _, _) = Make(_ => 0, Cleric("A", 3, 1), Cleric("B", 2, 1), Member("F", 41, 51));
        Assert.Equal(5, fix2.PoolsRestMinutes(45, out ushort m2));
        Assert.Equal(11, m2);
        // Wisdom 3 or less: no dice, no time (it still adds capacity); not okay: nothing.
        var low = Cleric("L", 3, 1, wis: 3);
        var dead = Cleric("D", 3, 1);
        dead[EffectHandlers.Status] = 6;
        var (fix3, _, _, _) = Make(_ => 0, low, dead, Member("F", 1, 51));
        var n3 = new CampFix.PoolsCounts();
        fix3.Capacity(n3);
        Assert.Equal(27, n3.Pool);
        Assert.Equal(0, fix3.PoolsRestMinutes(n3.Pool, out ushort m3));
        Assert.Equal(0, m3);
    }

    [Fact]
    public void Pools_heals_the_dice_only_and_cures_blind_and_cursed_members()
    {
        var cleric = Cleric("CLERIC", 2, 1);
        var blind = Member("BLIND", 20, 20);
        Afflict(blind, CampFix.Blind);
        var cursed = Member("CURSED", 20, 20);
        Afflict(cursed, CampFix.Cursed);
        var hurt = Member("HURT", 1, 60);
        var (fix, state, m, heals) = Make(n => (ushort)(n - 1), cleric, blind, cursed, hurt); // each d8 rolls 8
        fix.Pools = () => true;
        var said = new List<(string, EffectEvent)>();
        fix.Said = (c, e) => said.Add((c.Name, e));
        var ui = new Ui();
        Assert.False(fix.Run(ui));
        Assert.Equal(0, ui.Menus);                                      // quiet: no rest-time menu
        // pool = 2 × 8 = 16 (the program also kept the capacity 18 in it: fixed), all to HURT (missing 59)
        Assert.Equal([("HURT", (byte)16)], heals.Select(h => (h.Item1.Name, h.Item2)));
        Assert.False(blind.HasEffect(CampFix.Blind));
        Assert.False(cursed.HasEffect(CampFix.Cursed));
        Assert.Contains(("BLIND", EffectEvent.SpellBlindnessCured), said);
        Assert.Contains(("CURSED", EffectEvent.SpellCurseLifted), said);
        Assert.Equal("00:30", GameClock.Format(m));                     // 2 × 15 minutes, then a second round of 0
        Assert.Equal(0, state.RestTime[CampTime.Hours]);                 // the rest time put back
    }

    [Fact]
    public void Pools_cures_only_as_many_as_it_has_spells_and_the_second_round_casts_the_rest()
    {
        // One level 3 slot: the first round cures the first blind member; the second round adds the slot again
        // (45 minutes for the one still blind) and cures the second.
        var cleric = Cleric("CLERIC", 1, 1, hp: 5);
        cleric[CampSpells.Known + CampFix.RemoveCurse] = 0;
        var b1 = Member("B1", 20, 20);
        var b2 = Member("B2", 20, 20);
        Afflict(b1, CampFix.Blind);
        Afflict(b2, CampFix.Blind);
        var (fix, _, _, _) = Make(x => (ushort)(x - 1), cleric, b1, b2);
        var n = new CampFix.PoolsCounts();
        fix.Capacity(n);
        Assert.Equal(1, n.CureBlindness);
        fix.Cures(n);
        Assert.False(b1.HasEffect(CampFix.Blind));
        Assert.True(b2.HasEffect(CampFix.Blind));                        // counted down (the program never did)
        Assert.Equal(45, fix.SecondRound(n));                           // min(1 blind, 1 spell) × 45
        fix.Cures(n);
        Assert.False(b2.HasEffect(CampFix.Blind));
        // The whole FIX: 15 minutes, then 45: the clock shows 01:00.
        var cleric2 = Cleric("CLERIC", 1, 1, hp: 5);
        cleric2[CampSpells.Known + CampFix.RemoveCurse] = 0;
        var c1 = Member("B1", 20, 20);
        var c2 = Member("B2", 20, 20);
        Afflict(c1, CampFix.Blind);
        Afflict(c2, CampFix.Blind);
        var (fix2, _, m2, _) = Make(x => (ushort)(x - 1), cleric2, c1, c2);
        fix2.Pools = () => true;
        Assert.False(fix2.Run(new Ui()));
        Assert.False(c2.HasEffect(CampFix.Blind));
        Assert.Equal("01:00", GameClock.Format(m2));
    }

    [Fact]
    public void Pools_does_nothing_where_magic_is_forbidden_or_no_hp_are_missing()
    {
        var (fix, _, m, heals) = Make(_ => 0, Cleric("CLERIC", 2, 1, hp: 5));
        fix.Pools = () => true;
        m.Write(CampSpells.AntiMagicCell, 1);
        Assert.False(fix.Run(new Ui()));
        Assert.Empty(heals);
        Assert.Equal("00:00", GameClock.Format(m));
        var blind = Member("BLIND", 20, 20);
        Afflict(blind, CampFix.Blind);
        var (fix2, _, m2, _) = Make(_ => 0, Cleric("CLERIC", 2, 1), blind);  // blind but nobody hurt: no cure (PoD)
        fix2.Pools = () => true;
        Assert.False(fix2.Run(new Ui()));
        Assert.True(blind.HasEffect(CampFix.Blind));
        Assert.Equal("00:00", GameClock.Format(m2));
    }

    [Fact]
    public void Pools_on_Curse_reads_Curses_no_magic_cell()
    {
        // User, s119: PoD's gate with Curse's cell $4BE5; PoR's $49E5 means nothing there.
        var curse = GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13;
        var (fix, _, m, heals) = Make(curse, _ => 0, Cleric("CLERIC", 2, 1, hp: 5));
        fix.Pools = () => true;
        m.Write(CampSpells.CotabAntiMagicCell, 1);
        Assert.False(fix.Run(new Ui()));
        Assert.Empty(heals);
        Assert.Equal("00:00", GameClock.Format(m));
        var (fix2, _, m2, _) = Make(curse, _ => 0, Cleric("CLERIC", 2, 1, hp: 5));
        fix2.Pools = () => true;
        m2.Write(CampSpells.AntiMagicCell, 1);
        fix2.Run(new Ui());
        Assert.NotEqual("00:00", GameClock.Format(m2));                  // not gated: the rest ran
    }

    [Fact]
    public void Pools_rests_without_finishing_pending_spells()
    {
        var cleric = Cleric("CLERIC", 8, 0, hp: 1, max: 60);            // 8 × 15 = 120 minutes
        cleric[CampSpells.Memorised] = CampFix.CureLight + 0x80;         // pending
        var (fix, _, m, _) = Make(_ => 0, cleric);
        fix.Pools = () => true;
        Assert.False(fix.Run(new Ui()));
        Assert.Equal("02:00", GameClock.Format(m));
        Assert.Equal(CampFix.CureLight + 0x80, cleric[CampSpells.Memorised]);
    }
}

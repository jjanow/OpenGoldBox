using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's recalculations wired to the effect engine (<see cref="EffectHandlers.PodRecalcs"/>): the effect undo PoD
/// <c>tpov_00e2:00bd</c> runs PoD's handler with "removed", the removal PoD <c>tpov_00e2:0104</c> reruns PoD's abilities
/// (not Curse's), and the handlers' calls out (stat <c>tpov_00ec:0ebf</c>, class <c>tpov_0102:02f5</c>, heal
/// <c>tpov_00e2:212c</c>, level <c>tpov_0102:1276</c>, experience <c>tpov_0102:12d1</c>) reach the ports.
/// </summary>
public sealed class PodRecalcWiringTests
{
    private static EclCharacter Member()
    {
        var r = new byte[0x1FE];
        r[0x151 + 2] = 5; // fighter 5
        r[0x18] = r[0x19] = 15;
        r[0x10] = r[0x11] = 12;
        r[0x1A] = r[0x1B] = 10;
        r[0xB2] = 40;
        r[0x17C] = 40;
        return new EclCharacter(r, 0x1FE, CreatureLayout.Pod) { Name = "A" };
    }

    /// <summary>PoD tpov_00e2:186e mode 4 below Constitution 20 removes effect 0x3E through tpov_00e2:0104; its byte 4
    /// set, the undo tpov_00e2:00bd runs PoD's handler 0x3E with "removed" on the creature.</summary>
    [Fact]
    public void Pod_recalc_undo_tpov_00e2_00bd_runs_the_pod_handler_removed()
    {
        var calls = new List<(byte Id, EclCharacter C, bool Removed)>();
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        fx.PodHandler = (id, c, node, removed) => calls.Add((id, c, removed));
        var recalc = new PodRecalc(new byte[0x10000]);
        fx.PodRecalcs = recalc;
        var c = Member();
        c.Effects.Add([PodRecalc.ConEffect, 60, 0, 0xFF, 1, 0, 0, 0, 0]);
        recalc.Abilities(c, 4);
        Assert.Empty(c.Effects);
        Assert.Equal([(PodRecalc.ConEffect, c, true)], calls);
    }

    /// <summary>PoD tpov_00e2:0104 through the engine: Strength effect 0x26 leaving reruns PoD's Strength (mode 0:
    /// 0x11 back to the permanent 0x10), not Curse's routine.</summary>
    [Fact]
    public void Pod_engine_removal_tpov_00e2_0104_reruns_pods_strength()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true, PodRecalcs = new PodRecalc(new byte[0x10000]) };
        var c = Member();
        c[0x11] = 18;
        c.Effects.Add([0x26, 60, 0, 3, 0, 0, 0, 0, 0]);
        fx.RemoveEffect(c, 0x26);
        Assert.Empty(c.Effects);
        Assert.Equal(12, c[0x11]);
    }

    /// <summary>The handlers' calls out on a PoD engine with the recalculations set: PoD tpov_00ec:0ebf,
    /// tpov_0102:02f5, tpov_00e2:212c, tpov_0102:1276 and tpov_0102:12d1 run, none reported missing.</summary>
    [Fact]
    public void Pod_handler_calls_reach_the_recalculations()
    {
        var ds = new byte[0x10000];
        ds[PodRecalc.Thac0 + 2 * 0x16 + 5] = 16;               // fighter level 5's THAC0
        ds[PodTraining.Experience + 2 * 0x12D + 6 * 4] = 0x40; // fighter level 6 at 0x40
        var fx = new EffectHandlers(_ => 0)
        {
            Cotab = true, PodRolls = true, PodRecalcs = new PodRecalc(ds), PodTrainingRules = new PodTraining(ds),
            PodInFight = () => false,
        };
        var calls = fx.UsePodEngine().Calls;
        var c = Member();
        c[0x1FC] = 10;
        c[0x1ED] = 4;                                          // unconscious
        calls.Recalc(c);
        calls.ClassRecalc(c);
        Assert.Equal(16, c[0xAC]);
        Assert.True(calls.Heal(c, 5, 0));
        Assert.Equal(15, c[0x1FC]);
        Assert.Equal(0, c[0x1ED]);                             // outside a fight: up
        Assert.Equal(5, calls.Roll1276(c, 2));
        Assert.Equal(0x40, calls.LevelXp(c, 6, 2));
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet"));
    }

    private sealed class NoModifyCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    /// <summary>s186 lane S5: the level drain's hit points PoD tpov_00aa:36ba (raise 0: the lowering, bounded by the most
    /// hit points tpov_00aa:3975) reach PodTraining.HitPointsLower through the wiring, with the engine's rolls, and the
    /// drain gets its tables DS:71AE (experience) and DS:6DB9 (class bits) from the program's segment.</summary>
    [Fact]
    public void Pod_level_drain_hit_points_tpov_00aa_36ba_are_wired()
    {
        var ds = new byte[0x10000];
        ds[PodTraining.ClassBits + 2] = 0x04;
        ds[PodTraining.NameLevels + 2] = 9;
        ds[PodTraining.HpDiceCount + 2] = 1;
        ds[PodTraining.HpDiceSides + 2] = 10;
        ds[PodTraining.Experience + 2 * 0x12D + 2 * 4] = 0x77;
        var fx = new EffectHandlers(r => (ushort)(r - 1)) { Cotab = true, PodRolls = true, PodInFight = () => true };
        var unit = fx.UsePodEngine();
        FightSpells.PodWireEffects(fx, new PodRecalc(ds));
        Assert.Equal(0x04, unit.ClassTable![2]);
        Assert.Equal(0x77, unit.XpTable![2 * 0x12D + 2 * 4]);
        Assert.NotNull(fx.PodSeams.LevelLost);

        var drained = Member();
        drained[0x1FC] = 30;
        var want = Member();
        want[0x1FC] = 30;
        fx.PodSeams.LevelLost!(drained, 0x04, 1, 0);
        new PodTraining(ds).HitPointsLower(want, 1, 0x04, n => n - 1, r => new PodModify(want, ds, new NoModifyCalls()).MaxHp(r));
        Assert.Equal(want.Record, drained.Record);
        Assert.True(drained[0xB2] < 40);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("tpov_00aa:36ba"));
    }

    private static (PodRecalc Recalc, EclCharacter C) MageWithSword()
    {
        var ds = new byte[0x10000];
        ds[PodRecalc.ClassItemBits + 5] = 0x01;                 // magic-user
        ds[PodRecalc.ItemTable + 16 * 1 + 0] = 0;               // type 1: slot 0 (weapon)
        ds[PodRecalc.ItemTable + 16 * 1 + 13] = 0x08;           // fighters only
        var r = new byte[0x1FE];
        r[0x151 + 5] = 3;
        var c = new EclCharacter(r, 0x1FE, CreatureLayout.Pod);
        var it = new byte[0x3F];
        it[0x2E] = 1;
        it[0x34] = 1;
        c.Items.Add(it);
        return (new PodRecalc(ds), c);
    }

    /// <summary>PoD tpov_0102:02f5 unreadies by the equipment slots tpov_00ec:0ebf builds (in the program, pointers in
    /// the record): on a fresh copy the plain class pass sees no slots, ClassWithSlots runs the stat pass first.</summary>
    [Fact]
    public void Pod_class_pass_on_a_fresh_copy_runs_the_stat_pass_first()
    {
        var (recalc, c) = MageWithSword();
        recalc.Class(c);
        Assert.Equal(1, c.Items[0][0x34]);
        (recalc, c) = MageWithSword();
        recalc.ClassWithSlots()(c);
        Assert.Equal(0, c.Items[0][0x34]);
    }

    /// <summary>PoD's Create rules on the recalculations (PodCreationRecalcs): the effect add tpov_00e2:13e5 and the
    /// stat pass after the starting items tpov_0075:5478.</summary>
    [Fact]
    public void Pod_creation_rules_run_the_recalculations()
    {
        var (recalc, c) = MageWithSword();
        IPodCreationRules rules = new PodCreationRecalcs(recalc);
        rules.AddEffect(c, 8);
        Assert.Equal([8, 0, 0, 0xFF, 0, 0, 0, 0, 0], c.Effects.Single());
        rules.ItemsGiven(c);
        Assert.Same(c.Items[0], recalc.Equipment(c.Record)[0]);
        rules.ClassRecalc(c);
        Assert.Equal(0, c.Items[0][0x34]);
    }

    /// <summary>The handlers' calls out that had no host (lane S2, s186): the Strength damage bonus PoD
    /// <c>tpov_00ec:1712</c> (handlers 0x4B and 0x74), the ammunition PoD <c>tpov_00ec:330e</c> (the missile of
    /// <c>tpov_007c:0f85</c>) and the team count PoD <c>tpov_00ec:2a17</c> (the charm <c>tpov_007c:031b</c>) reach their
    /// ports, none reported missing.</summary>
    [Fact]
    public void Pod_handler_calls_reach_strength_ammunition_and_team_count()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, PodRolls = true };
        var calls = fx.UsePodEngine().Calls;

        var c = Member();
        c[0x11] = 3;
        Assert.Equal(PodRecalc.StrDamage(c.Record), (sbyte)calls.StrengthBonus(c));
        Assert.NotEqual(0, (sbyte)calls.StrengthBonus(c));

        var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
        table[5 * BaseItemTable.EntrySize + BaseItemTable.Slot] = FightRules.SlotWeapon;
        table[5 * BaseItemTable.EntrySize + BaseItemTable.Flags] = 0x10; // a thrown weapon is its own missile
        fx.Items = new BaseItemTable(table);
        var dagger = new byte[0x3F];
        dagger[0x2E] = 5;
        dagger[0x34] = 1;
        c.Items.Add(dagger);
        Assert.Same(dagger, calls.FindAmmo(c));

        var state = new FightState();
        fx.PodUseFightState(state);
        var foe = Member();
        foe[0x1EF] = 1;
        c[0x1EE] = foe[0x1EE] = 1;
        fx.List = () => [c, foe];
        calls.CountTeams();
        Assert.Equal([1, 1], state.TeamCount);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet"));
    }
}

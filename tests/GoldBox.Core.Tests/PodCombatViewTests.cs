using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The combat record view PoD's handler unit reads (<c>PodEffects.CombatOf</c>, record +0x1E7 in PoD) over the fight's
/// records (<see cref="EffectHandlers.UsePodCombatView"/>; docs/re/pod-combat.md "Hosting"): PoD's raw bytes map to ours
/// (<see cref="PodCombatRecord"/>), nested handler runs share one view, and only what the handlers changed is written
/// back (a creature downed meanwhile, PoD tpov_0135:0f14, keeps its cleared bytes).
/// </summary>
public class PodCombatViewTests
{
    [Fact]
    public void Handlers_write_back_only_what_they_changed()
    {
        var fx = new EffectHandlers(_ => 0) { PodRolls = true };
        var unit = fx.UsePodEngine();
        fx.UsePodCombatView();
        var state = new FightState();
        fx.PodUseFightState(state);
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var other = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var rec = state.Record(c);
        rec[PodCombatRecord.ToModel(3)] = 9;
        rec[PodCombatRecord.ToModel(6)] = 7;
        rec[CombatRecord.SweepBudget] = 4;
        int calls = 0;
        unit.SpellUnit = (id, carrier, node, removed) =>
        {
            calls++;
            var v = unit.CombatOf(carrier);
            Assert.Equal(9, v[3]);           // PoD raw +3 = our +3
            Assert.Equal(7, v[6]);           // PoD raw +6 = our +7 (no sweep budget in PoD)
            Assert.Same(v, unit.CombatOf(carrier)); // one view per run
            v[0x0F] = 1;                     // the handler's change
            v.Target = other;
            rec[PodCombatRecord.ToModel(6)] = 0; // the fight's own change meanwhile (a downing)
            return true;
        };
        fx.PodRun(0x53, c, null, false); // an id of the spell unit (PodEffects.SpellUnit)
        Assert.Equal(1, calls);
        Assert.Equal(1, rec[PodCombatRecord.ToModel(0x0F)]);
        Assert.Equal(0, rec[PodCombatRecord.ToModel(6)]);
        Assert.Equal(9, rec[PodCombatRecord.ToModel(3)]);
        Assert.Equal(4, rec[CombatRecord.SweepBudget]);
        Assert.Same(other, rec.Other);
    }
}

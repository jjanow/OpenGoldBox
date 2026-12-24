using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Pools of Darkness's fight end, the clean-up PoD <c>tpov_005f:0000</c> (docs/re/pod-combat.md section 5).</summary>
public sealed partial class Fight
{
    /// <summary>PoD: the effect whose bearer, still okay at the fight's end, counts as fled while more than one enemy
    /// stands (<c>tpov_005f:0000</c>; effect 0x0B, in the flee classes 15 / 17 / 19).</summary>
    public const byte PodFledEffect = 0x0B;

    /// <summary>[Test seam] Replaces the dropped-effects removal PoD <c>tpov_00e2:15a0</c> the clean-up runs on every
    /// creature (else <see cref="EffectHandlers.RemoveEffectsHp0"/> when the effects are the engine's).</summary>
    internal Action<EclCharacter>? PodDropSeam { get; set; }

    /// <summary>
    /// PoD <c>tpov_005f:0000</c>, the fight's clean-up after the last round (and the ageing <c>:03e1</c>): the cloud
    /// list DS:AE5D freed (0x1F-byte entries: the host's), then for every creature in list order: one bearing effect
    /// 0x0B (<see cref="PodFledEffect"/>, the effect search <c>tpov_00ec:27c1</c>) whose status is okay gets status 3
    /// (fled) when the other side's count DS:A7CF is above 1, else stays okay; then the dropped effects leave it
    /// (<c>tpov_00e2:15a0</c>: <see cref="EffectHandlers.RemoveEffectsHp0"/>). The arena freed, two lists reset, art
    /// slots 13..34 freed and DS:AB3E restored (the host's). Confirmed by pod_cleanup_oracle.py (PodFightEndProgramTests).
    /// </summary>
    internal void EndPod()
    {
        if (Effects is EffectHandlers { SotsbCell7D44: not 0 } age) // PoD DS:9CFE → tpov_005f:03e1
        {
            PodAging.AfterFight(List, Record, age.SotsbCalls, SotsbAgingPage);
            age.SotsbCell7D44 = 0;
        }
        foreach (var c in List)
        {
            if (Dqk) // 0x22401, after the ageing 0x2252F
                foreach (byte id in DqkEndedEffects)
                    FightRules.RemoveFirstEffect(c, id, Effects);
            if (c.HasEffect(PodFledEffect) && c[FightRules.Status] == (byte)CreatureStatus.Okay)
                c[FightRules.Status] = State.TeamCount[1] > 1 ? (byte)CreatureStatus.Fled : (byte)CreatureStatus.Okay;
            if (PodDropSeam is { } drop)
                drop(c);
            else if (Effects is EffectHandlers fx)
                fx.RemoveEffectsHp0(c); // PoD tpov_00e2:15a0
        }
    }
}

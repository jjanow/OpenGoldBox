using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn's step routines in unit <c>tpov_0088</c> that differ from Curse's <c>tpov_008d</c>. Taken when
/// <see cref="Fight.Cok"/> is set.
/// </summary>
public sealed partial class FightMoves
{
    /// <summary>The effect whose carrier makes no free attack in DKoK (<c>tpov_0089:0860</c>); CoK has no such test.</summary>
    public const byte DkkNoFreeAttack = 6;

    /// <summary>
    /// <c>tpov_0088:0986</c>, CoK's free attacks before a step. SotSB's shape (<see cref="FreeAttacksSotsb"/>): the
    /// enemies adjacent now (<c>tpov_00e6:26e2</c>, range 1) kept only when not helpless (<c>tpov_00e6:0cdb</c>) and
    /// not turned (combat +0x10 = 0), less those still adjacent one step on; then each, while the mover is in play,
    /// able to target the mover (<c>:11d4</c>, Curse's <c>tpov_008d:1143</c>, <see cref="CanTarget"/>: the attacker's
    /// trigger 0 runs) and with no readied ranged weapon (<c>tpov_00e6:3043</c>) unless it is throwable
    /// (<c>tpov_00e6:30bd</c>), makes one attack from behind (<c>:1a45</c> with 1) in its last phase with attacks left
    /// (at least 1) when its initiative (combat +3) is above 0, or it was not attacked this turn (+0x0F = 0), or the
    /// mover is in the cone of one of its facing − 2 … + 2 (<c>tpov_0111:054a</c>); its +0x0A–0x0D put back after;
    /// the mover's panel when still in play. Curse skips attackers with effect 0x4B or 0x4A instead of the weapon and
    /// +0x10 tests and tests helplessness at the attack. DS:71AC / DS:71AD = 1 (display); an empty loop at
    /// <c>:0a7e</c> for a mover of side 0 does nothing.
    /// </summary>
    public void FreeAttacksCok(Fight fight, EclCharacter c, int direction)
    {
        int slot = Map.Slot(c);
        int n = Map.CountTargets(c, 1);
        if (n == 0)
            return;
        var kept = new List<int>();
        foreach (int s in Map.PotentialTargets.Take(n))
            if (Map.SlotCreature(s) is { } a && !FightRules.IsHelpless(a) && fight.Record(a)[CombatRecord.Turned] == 0
                && !(fight.Dkk && a.HasEffect(DkkNoFreeAttack)))
                kept.Add(s);
        var (x, y) = Map.SlotPosition(slot);
        Map.SetSlotPosition(slot, (sbyte)(byte)(x + CombatTables.DirDx[direction & 0xFF]),
            (sbyte)(byte)(y + CombatTables.DirDy[direction & 0xFF]));
        int after = Map.CountTargets(c, 1);
        var still = Map.PotentialTargets.Take(after).ToHashSet();
        Map.SetSlotPosition(slot, x, y);
        for (int i = 0; i < kept.Count; i++)
            if (still.Contains(kept[i]))
                kept[i] = 0;
        foreach (int s in kept)
        {
            if (s == 0 || c[FightRules.InPlay] == 0 || Map.SlotCreature(s) is not { } attacker)
                continue;
            if (!CanTarget(fight, attacker, c))
                continue;
            if (FightRules.HasRangedWeapon(attacker, fight.Items) && !FightRules.HasThrowableWeapon(attacker, fight.Items))
                continue;
            var a = fight.Record(attacker);
            byte facing = a[CombatRecord.Facing];
            for (int f = (byte)(facing + 6); f <= (byte)(facing + 10); f++)
            {
                if (a.InitiativeValue < 1 && a[CombatRecord.FlankCount] != 0 && !IsInCone(attacker, c, f % 8))
                    continue;
                int phase = attacker[FightRules.BaseAttacksPrimary] == 0 ? 2 : 1;
                for (int p = 1; p <= 2; p++)
                    if (attacker[FightRules.AttacksLeft + p] != 0)
                        phase = p;
                if (attacker[FightRules.AttacksLeft + phase] == 0)
                    attacker[FightRules.AttacksLeft + phase] = 1;
                a[CombatRecord.AttackPhase] = (byte)phase;
                var saved = a.Other;
                fight.MakeAttack(attacker, c, fromBehind: true);
                a.Other = saved;
                if (c[FightRules.InPlay] != 0)
                    fight.PanelShown?.Invoke(c); // DS:71AC = 1, tpov_00e6:0af6
                break;
            }
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades' step routines in unit <c>tpov_00c9</c> (docs/re/sotsb-party.md §4b "Moves"): the free
/// attacks <c>:0902</c>, the flee <c>:0d3b</c> and the can-target test <c>:1144</c>; the guards <c>:060e</c> are PoR's
/// 0x12E22 (<see cref="GuardsAttack"/>). Taken when <see cref="Fight.Sotsb"/> is set.
/// </summary>
public sealed partial class FightMoves
{
    /// <summary>[Test seam] Replaces the attack <c>tpov_00c9:16c7</c>(…, from behind, mover, attacker) the free attacks
    /// make (the oracle traps it): attacker, mover, from behind.</summary>
    internal Action<EclCharacter, EclCharacter, bool>? SotsbAttackSeam { get; set; }

    /// <summary>
    /// <c>tpov_00c9:1144</c>(target, attacker): may <paramref name="attacker"/> attack <paramref name="target"/>? No
    /// target → false; itself → true; else DS:87DB = 0 and the target's trigger-1 effects; true when DS:87DB stayed 0.
    /// Unlike PoR's 0x13880 (<see cref="CanTarget"/>) and Curse's, the attacker's trigger-0 effects are not run: the
    /// program saves the attacker's +0x0A, sets it to the target and puts it back with no call between.
    /// </summary>
    public static bool CanTargetSotsb(Fight fight, EclCharacter attacker, EclCharacter? target)
    {
        if (target is null)
            return false;
        if (ReferenceEquals(attacker, target))
            return true;
        fight.State.TargetBlocked = 0;
        fight.Effects.Trigger(TriggerCanBeTargeted, target, fight.State);
        return fight.State.TargetBlocked == 0;
    }

    /// <summary><c>tpov_0151:3466</c>: the readied weapon (+0x165) has a range (item table byte 12, DS:7530) of 2 or more.
    /// <c>:34a9</c>: and its flags (byte 14, DS:7532) have both 0x14 bits, or its type is 0x43.</summary>
    public static bool SotsbRangedWeapon(EclCharacter c, BaseItemTable items, out bool throwable)
    {
        throwable = false;
        if (FightRules.Equipment(c, items, SotsbRecalc.ArrowType, SotsbRecalc.BoltType)[FightRules.SlotWeapon] is not { } w ||
            items[w[0x2E], BaseItemTable.Range] < 2)
            return false;
        throwable = (items[w[0x2E], BaseItemTable.Flags] & 0x14) == 0x14 || w[0x2E] == 0x43;
        return true;
    }

    /// <summary>
    /// <c>tpov_00c9:0902</c>(direction, mover), the free attacks before a step. The adjacent enemies
    /// (<c>tpov_0151:2b70(1, c)</c> = <see cref="CombatMap.CountTargets"/>, range 1), <b>kept only when not helpless
    /// (<c>tpov_0151:0e75</c>) and not forced to flee (combat +0x10 = 0)</b>; less those still adjacent from the square
    /// one step on (the slot moved there for the count and back). Each remaining one in order, while the mover is in
    /// play: when it may attack the mover (<see cref="CanTargetSotsb"/>) and has no ranged weapon readied, or a
    /// throwable one (<see cref="SotsbRangedWeapon"/>), it makes one attack when its initiative is above 0 (signed), or
    /// it was not attacked this turn (+0x0F = 0), or the mover lies in the cone of one of its facing − 2 … + 2
    /// (<c>tpov_0186:0543</c>, tried in that order): the phase (2 when +0x121 = 0, else 1; then the last of 1, 2 with
    /// attacks left +0x1AC + phase; none → that phase gets 1) in +4, its +0x0A kept, the attack <c>tpov_00c9:16c7</c>
    /// from behind (<see cref="Fight.MakeAttack"/>), +0x0A put back, the mover's panel when still in play. PoR's /
    /// Curse's free attacks (<see cref="AttacksOfOpportunity"/>) test helplessness at the attack, run the attacker's
    /// trigger 0 in the target test and skip attackers with effect 0x4B or 0x4A instead of the weapon and +0x10 tests.
    /// </summary>
    public void FreeAttacksSotsb(Fight fight, EclCharacter c, int direction)
    {
        int slot = Map.Slot(c);
        int n = Map.CountTargets(c, 1);
        if (n == 0)
            return;
        var kept = new List<int>();
        foreach (int s in Map.PotentialTargets.Take(n))
            if (Map.SlotCreature(s) is { } a && !FightRules.IsHelpless(a) && fight.Record(a)[CombatRecord.Turned] == 0)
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
            if (!CanTargetSotsb(fight, attacker, c))
                continue;
            if (SotsbRangedWeapon(attacker, fight.Items, out bool throwable) && !throwable)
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
                if (SotsbAttackSeam is { } seam)
                    seam(attacker, c, true);
                else
                    fight.MakeAttack(attacker, c, fromBehind: true);
                a.Other = saved;
                if (c[FightRules.InPlay] != 0)
                    fight.PanelShown?.Invoke(c); // DS:8E28 = 1, tpov_0151:0c8f
                break;
            }
        }
    }

    /// <summary>
    /// <c>tpov_00c9:0d3b</c>, the flee (Move's yes at the arena's edge): away when no enemy is on the map
    /// (<c>tpov_0151:2b70(0xFF, c)</c>), else when the fastest enemy in play (<c>tpov_00c9:2ae2</c>: the low byte of
    /// <c>tpov_0151:25ea</c> ÷ 2 over the other side, list order) is slower than the creature's own (the same), or as
    /// fast and 1d2 = 1. Away: <c>tpov_0145:12e5</c>(text, 3, c) (<see cref="PutOutOfPlay"/> with status 3, fled;
    /// its message first); else the message <c>tpov_0151:16e3</c>. Either way the actions end (<c>tpov_0151:2dec</c>).
    /// <c>:25ea</c> (<see cref="FightRules.SotsbMovement"/>) also rebuilds 0x1B6 of each creature it measures, the
    /// mover first. Returns whether it got away.
    /// </summary>
    public bool FleeSotsb(Fight fight, EclCharacter c)
    {
        bool away = false;
        if (Map.CountTargets(c, 0xFF) == 0)
            away = true;
        else
        {
            ushort party = fight.Memory.Read(FightRules.CotabPartyMoveCell);
            byte own = (byte)(FightRules.SotsbMovement(c, party, fight.Items) >> 1);
            byte enemySide = c[FightRules.Hostile] == 0 ? (byte)1 : (byte)0;
            byte fastest = 0;
            foreach (var o in fight.List)
                if (o[FightRules.Hostile] == enemySide && o[FightRules.InPlay] != 0)
                {
                    byte m = (byte)(FightRules.SotsbMovement(o, party, fight.Items) >> 1);
                    if (fastest < m)
                        fastest = m;
                }
            if (fastest < own)
                away = true;
            else if (fastest == own && FightRules.Dice(fight.Random, 1, 2) == 1)
                away = true;
        }
        if (!away || c[FightRules.InPlay] != 0)
            fight.State.FleeMessage?.Invoke(c, away);
        if (away)
            PutOutOfPlay(fight, c, CreatureStatus.Fled);
        FightRules.EndActions(fight.Record(c));
        return away;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's Aim attack <c>tpov_00c9:2e7c</c> and its attack-ally check <c>:2b73</c>
/// (docs/re/sotsb-party.md §4b "Aim's attack"); taken by <see cref="SotsbAim"/>. Checked:
/// <c>sotsb_round_oracle.py --target</c>.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>The side-changed mark of +0xFF (<c>tpov_00c9:2b73</c> leaves such a creature on its side).</summary>
    public const byte SotsbSideChanged = 0xB3;

    /// <summary>
    /// <c>tpov_00c9:2e7c</c>(creature, target, attack mode 1, var done, var result), attack mode: done = the attack-ally
    /// check <see cref="SotsbCanAttack"/>; not allowed → not done. Then the sweep <c>:0f46</c>
    /// (<see cref="SweepAttack.Try"/>: Curse's, with SotSB's fields) → the end of actions (<c>tpov_0151:2dec</c>, done 1);
    /// else the note <c>:1638</c> and the attack <c>:16c7</c> (<see cref="Fight.Attack"/>, not from behind) with the
    /// ammunition <c>tpov_0151:34fd</c> of a ranged weapon (<c>:3466</c>), none for a throwable one (<c>:34a9</c>) at
    /// distance 1 (<c>:2d10</c>); done = the attack's. Returns done.
    /// </summary>
    public bool SotsbTargetAttack(EclCharacter target)
    {
        var c = Creature;
        if (!SotsbCanAttack(target))
            return false;
        if (SweepAttack.Try(Fight, c, target, Notice))
        {
            Fight.EndActions(c);
            return true;
        }
        byte[]? ammo = null;
        if (FightMoves.SotsbRangedWeapon(c, Fight.Items, out bool throwable) && SotsbFindAmmo(c, Fight.Items, out var a))
        {
            ammo = a;
            if (throwable && Fight.Geometry.Distance(c, target) == 1)
                ammo = null;
        }
        return Fight.Attack(c, target, false, ammo).ActionsDone;
    }

    /// <summary><c>tpov_0151:34fd</c>: <see cref="FightRules.FindRangedAmmo"/> on SotSB's slots (the weapon +0x165, the
    /// arrows +0x191, the bolts +0x195: SotSB's arrow and bolt types).</summary>
    public static bool SotsbFindAmmo(EclCharacter c, BaseItemTable items, out byte[]? ammo)
    {
        var eq = FightRules.Equipment(c, items, SotsbRecalc.ArrowType, SotsbRecalc.BoltType);
        ammo = null;
        byte flags = 0;
        if (eq[FightRules.SlotWeapon] is { } w)
        {
            flags = items[w[0x2E], BaseItemTable.Flags];
            if ((flags & 0x10) != 0)
                ammo = w;
            if ((flags & 8) != 0)
            {
                if ((flags & 1) != 0)
                    ammo = eq[FightRules.SlotArrows];
                if ((flags & 0x80) != 0)
                    ammo = eq[FightRules.SlotBolts];
            }
        }
        return ammo is not null || flags == 0x0A;
    }

    /// <summary>
    /// <c>tpov_00c9:2b73</c>(target, creature): Curse's check (<see cref="CanAttack"/>): a target on the creature's enemy
    /// side (<c>tpov_0151:2af8</c>) or a computer-controlled creature (+0x1A9) attacks without a question; else the
    /// question (<c>tpov_016b:1885</c>); yes: DS:8DC6 = 1, VM $7F33 = 1, every creature with status 0 and +0xFF above
    /// 0x7F <b>but not 0xB3</b> (a side changed by 0x4D, Curse has no such test) turns hostile and forgets its target,
    /// the teams are counted again (<c>tpov_0151:2b1c</c>).
    /// </summary>
    public bool SotsbCanAttack(EclCharacter defender)
    {
        var c = Creature;
        if (FightSearch.EnemySide(defender) == c[FightRules.Hostile] || c[CombatRules.AutoCombat] != 0)
            return true;
        if (!Chooser.ConfirmAttackAlly(this, defender))
            return false;
        Fight.Memory.Write(CotabAttackedAlliesCell, 1);
        foreach (var x in Fight.List)
        {
            if (x[FightRules.Status] == 0 && x[CombatRules.Npc] > 0x7F && x[CombatRules.Npc] != SotsbSideChanged)
            {
                x[FightRules.Hostile] = 1;
                Fight.Record(x).Other = null;
            }
        }
        FightRules.CountTeams(Fight.List, Fight.State);
        return true;
    }
}

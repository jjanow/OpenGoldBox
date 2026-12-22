using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Aim <c>tpov_0088:3b80</c> (menu <c>:3026</c>, cursor walk <c>:33ce</c>, list <c>:38d2</c>,
/// step <c>:39ad</c>; read s227 lane I): Secret of the Silver Blades' code, not Curse's, so <see cref="SotsbAim"/> plays
/// it. The candidates are only those the aimer can target, an extended key does nothing in the menu, a walk left by
/// Escape goes on from what it left, and Target ends the aim whether the attack was made or not. What differs under it
/// is below: the target test <c>:11d4</c> (both triggers, <see cref="Targetable"/>), a body square (terrain 0x1F
/// only), the weapon tests (<c>tpov_00e6:3043</c> / <c>:3111</c> / <c>:30bd</c>) and the attack <c>:3219</c>
/// (<see cref="TargetAttack"/>). Checked: <c>cok_aim_oracle.py</c> (CokAimProgramTests).
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>The target test: CoK <c>:11d4</c>, SotSB <c>:1144</c>; Death Knights' walk <c>tpov_0089:2f3d</c> asks
    /// <c>:10ab</c> with its own side allowed.</summary>
    private bool AimCanTarget(EclCharacter c, EclCharacter target) =>
        Fight.Dkk ? MonsterAi.CanTargetDkk(Fight, c, target, own: true) : Fight.Cok ? Targetable(Fight, c, target) : FightMoves.CanTargetSotsb(Fight, c, target);

    /// <summary>Whether the readied weapon is a ranged one, and whether it can be thrown.</summary>
    private bool AimRangedWeapon(EclCharacter c, out bool throwable)
    {
        if (!Fight.Cok)
            return FightMoves.SotsbRangedWeapon(c, Fight.Items, out throwable);
        throwable = FightRules.HasThrowableWeapon(c, Fight.Items);
        return FightRules.HasRangedWeapon(c, Fight.Items);
    }

    private bool AimHasAmmo(EclCharacter c) =>
        Fight.Cok ? FightRules.FindRangedAmmo(c, Fight.Items, out _) : SotsbFindAmmo(c, Fight.Items, out _);

    /// <summary>Target's attack: CoK <c>:3219</c>, SotSB <c>:2e7c</c>.</summary>
    private bool AimAttack(EclCharacter target) => Fight.Cok ? TargetAttack(target) : SotsbTargetAttack(target);
}

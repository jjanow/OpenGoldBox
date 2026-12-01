namespace GoldBox.Client;

// The COMBAT group of the OPTIONS page (docs/qol-plan.md "Melee and missile weapons"). Off = Pool of Radiance's fight.
public sealed partial class ClientSettings
{
    /// <summary>
    /// Option, off = original (user, s86): each party character has a melee set (weapon and shield) and a missile set
    /// (a missile weapon, its ammunition readied all the time); the fight menu gets FIRE, which readies the missile set
    /// and aims, and Aim at an adjacent enemy readies the melee set (Core <c>WeaponSets</c>). No Gold Box
    /// game has it.
    /// </summary>
    public bool WeaponSets { get; set; }
}

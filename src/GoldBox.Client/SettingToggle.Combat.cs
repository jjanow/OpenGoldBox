namespace GoldBox.Client;

// The COMBAT group of the OPTIONS page (docs/qol-plan.md "Melee and missile weapons").
public sealed partial class SettingToggle
{
    /// <summary>Option <see cref="ClientSettings.WeaponSets"/>: OFF (one readied weapon, as the original) or ON.</summary>
    public static SettingToggle WeaponSets(ClientSettings settings, Action? saved = null) =>
        new("WEAPON SETS", ["OFF", "ON"], () => settings.WeaponSets ? 1 : 0, i =>
        {
            settings.WeaponSets = i != 0;
            (saved ?? settings.Save)();
        },
            ["MELEE AND MISSILE WEAPONS BOTH READY;", "FIGHT MENU FIRE SWAPS TO THE MISSILE"])
        {
            Explanation = "OFF: ONE READIED WEAPON, AS THE ORIGINAL. ON: A MELEE SET (WEAPON, SHIELD) AND A MISSILE SET. FIGHT " +
                "MENU FIRE (F) READIES THE MISSILE SET AND AIMS; AIM BESIDE AN ENEMY READIES THE MELEE SET. SWAPS ARE " +
                "FREE. ITEMS PAGE: M MARKS MELEE OR SHIELD, F MISSILE; UNMARKED: THE BEST. NO GOLD BOX GAME HAS IT.",
            PadExplanation = "OFF: ONE READIED WEAPON, AS THE ORIGINAL. ON: A MELEE SET (WEAPON, SHIELD) AND A MISSILE SET. FIGHT " +
                "MENU FIRE (X) READIES THE MISSILE SET AND AIMS; AIM BESIDE AN ENEMY READIES THE MELEE SET. SWAPS ARE " +
                "FREE. ITEMS PAGE: L3 STEPS AN ITEM'S MARK; UNMARKED: THE BEST. NO GOLD BOX GAME HAS IT.",
        };
}

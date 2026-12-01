namespace GoldBox.Client;

// Lane A of phase 6: the CAMP group of the OPTIONS page (docs/qol-plan.md "Lane A").
public sealed partial class SettingToggle
{
    /// <summary>Option <see cref="ClientSettings.CampFix"/>: OFF (PoR's camp menu), CURSE (Curse's Fix in the camp menu)
    /// or POOLS (Pools of Darkness's Fix, <see cref="ClientSettings.CampFixPools"/>).</summary>
    public static SettingToggle Fix(ClientSettings settings, Action? saved = null) =>
        new("CAMP FIX", ["OFF", "CURSE", "POOLS"], () => !settings.CampFix ? 0 : settings.CampFixPools ? 2 : 1, i =>
        {
            settings.CampFix = i != 0;
            settings.CampFixPools = i == 2;
            (saved ?? settings.Save)();
        },
            ["CAMP F: CLERICS HEAL OVER A REST;", "POOLS ALSO CURES THE BLIND, CURSED"])
        {
            Explanation = "ADDS FIX TO THE CAMP MENU: CLERICS HEAL THE PARTY WITH CURE LIGHT WOUNDS OVER A REST AND " +
                "KEEP THEIR SPELLS; AN ENCOUNTER CAN INTERRUPT IT. CURSE: AS CURSE OF THE AZURE BONDS. POOLS: AS " +
                "POOLS OF DARKNESS, ALSO CURING BLINDNESS AND CURSES, WITH A SECOND ROUND OF CURES. OFF IS THE " +
                "ORIGINAL GAME.",
        };

    /// <summary>Option <see cref="ClientSettings.CampSpellSets"/>: OFF or ON (Sets in the camp menu: Store, Restore).</summary>
    public static SettingToggle SpellSets(ClientSettings settings, Action? saved = null) =>
        new("SPELL SETS", ["OFF", "ON"], () => settings.CampSpellSets ? 1 : 0, i =>
        {
            settings.CampSpellSets = i != 0;
            (saved ?? settings.Save)();
        },
            ["CAMP SETS: STORE THE MEMORIZED SPELLS,", "RESTORE THEM TO MEMORIZE (GBC)"])
        {
            Explanation = "ADDS SETS TO THE CAMP MENU. STORE KEEPS EACH MEMBER'S MEMORIZED SPELLS. RESTORE MAKES THE " +
                "STORED SPELLS PENDING AGAIN, AS MEMORIZE WOULD; THE NEXT REST MEMORIZES THEM IN THE USUAL TIME. OFF " +
                "IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC). GBC RESTORES AT ONCE; HERE THE REST IS " +
                "KEPT.",
        };

    /// <summary>Option <see cref="ClientSettings.CampRestRememorise"/>: OFF (a cast spell is gone) or ON.</summary>
    public static SettingToggle RestRememorise(ClientSettings settings, Action? saved = null) =>
        new("REST MEMORIZES", ["OFF", "ON"], () => settings.CampRestRememorise ? 1 : 0, i =>
        {
            settings.CampRestRememorise = i != 0;
            (saved ?? settings.Save)();
        },
            ["ON: A CAMP REST MEMORIZES AGAIN THE", "SPELLS CAST SINCE (LATER GAMES)"])
        {
            Explanation = "ON: A CAST SPELL STAYS IN ITS SLOT AS PENDING, SO THE NEXT CAMP REST MEMORIZES IT AGAIN " +
                "WITHOUT THE MEMORIZE MENU, IN THE USUAL TIME. OFF: A CAST SPELL IS GONE UNTIL MEMORIZED AGAIN, AS " +
                "THE ORIGINAL GAME. FROM POOLS OF DARKNESS.",
        };
}

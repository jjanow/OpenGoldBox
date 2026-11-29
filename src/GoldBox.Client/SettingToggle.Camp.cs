namespace GoldBox.Client;

// Lane A of phase 6: the CAMP group of the OPTIONS page (docs/qol-plan.md "Lane A").
public sealed partial class SettingToggle
{
    /// <summary>Option <see cref="ClientSettings.CampFix"/>: OFF (PoR's camp menu) or ON (Fix in the camp menu).</summary>
    public static SettingToggle Fix(ClientSettings settings, Action? saved = null) =>
        new("CAMP FIX", ["OFF", "ON"], () => settings.CampFix ? 1 : 0, i =>
        {
            settings.CampFix = i != 0;
            (saved ?? settings.Save)();
        },
            ["CURSE'S FIX: CLERICS' CURES HEAL THE", "PARTY OVER A REST (CAMP MENU F)"]);

    /// <summary>Option <see cref="ClientSettings.CampSpellSets"/>: OFF or ON (Sets in the camp menu: Store, Restore).</summary>
    public static SettingToggle SpellSets(ClientSettings settings, Action? saved = null) =>
        new("SPELL SETS", ["OFF", "ON"], () => settings.CampSpellSets ? 1 : 0, i =>
        {
            settings.CampSpellSets = i != 0;
            (saved ?? settings.Save)();
        },
            ["CAMP SETS: STORE THE MEMORIZED SPELLS,", "RESTORE THEM TO MEMORIZE (GBC)"]);

    /// <summary>Option <see cref="ClientSettings.CampRestRememorise"/>: OFF (a cast spell is gone) or ON.</summary>
    public static SettingToggle RestRememorise(ClientSettings settings, Action? saved = null) =>
        new("REST MEMORIZES", ["OFF", "ON"], () => settings.CampRestRememorise ? 1 : 0, i =>
        {
            settings.CampRestRememorise = i != 0;
            (saved ?? settings.Save)();
        },
            ["ON: A CAMP REST MEMORIZES AGAIN THE", "SPELLS CAST SINCE (LATER GAMES)"]);
}

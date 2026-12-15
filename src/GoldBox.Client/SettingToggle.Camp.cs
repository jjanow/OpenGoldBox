namespace GoldBox.Client;

// Lane A of phase 6: the CAMP group of the OPTIONS page (docs/qol-plan.md "Lane A").
public sealed partial class SettingToggle
{
    /// <summary>Option <see cref="ClientSettings.CampSpellSets"/>: OFF or ON (Store and Restore under the camp's Magic Memorize).</summary>
    public static SettingToggle SpellSets(ClientSettings settings, Action? saved = null) =>
        new("SPELL SETS", ["OFF", "ON"], () => settings.CampSpellSets ? 1 : 0, i =>
        {
            settings.CampSpellSets = i != 0;
            (saved ?? settings.Save)();
        },
            ["MAGIC MEMORIZE: STORE THE MEMORIZED", "SPELLS, RESTORE THEM TO MEMORIZE (GBC)"])
        {
            Explanation = "ADDS STORE AND RESTORE TO THE CAMP'S MAGIC MEMORIZE. STORE KEEPS EACH MEMBER'S MEMORIZED SPELLS. RESTORE MAKES THE " +
                "STORED SPELLS PENDING AGAIN, AS MEMORIZE WOULD; THE NEXT REST MEMORIZES THEM IN THE USUAL TIME. FROM " +
                "THE GOLD BOX COMPANION (GBC), WHICH RESTORES AT ONCE; HERE THE REST IS KEPT.",
        };
}

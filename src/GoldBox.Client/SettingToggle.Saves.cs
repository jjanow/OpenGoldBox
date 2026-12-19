namespace GoldBox.Client;

/// <summary>The SAVES group's rows on the OPTIONS page (docs/saves-qol.md). The save list page, slots K-Z and backups are
/// standard since s207 (no rows); the autosave count is the one left.</summary>
public sealed partial class SettingToggle
{
    /// <summary>The SAVES group, in page order.</summary>
    public static IReadOnlyList<SettingToggle> SaveOptions(ClientSettings settings, Action? saved = null) =>
    [
        Autosaves(settings, saved),
    ];

    /// <summary><see cref="ClientSettings.Autosaves"/>: OFF, 3 (the default), 5 or 9 rotating files.</summary>
    public static SettingToggle Autosaves(ClientSettings settings, Action? saved = null) =>
        new("AUTOSAVE", ["OFF", .. Play.SaveBook.AutosaveCounts.Skip(1).Select(n => $"{n} FILES")],
            () => Math.Max(0, Array.IndexOf(Play.SaveBook.AutosaveCounts, settings.Autosaves)), i =>
            {
                settings.Autosaves = Play.SaveBook.AutosaveCounts[i];
                (saved ?? settings.Save)();
            }, ["SAVES ON AN AREA CHANGE AND BEFORE", "A FIGHT, OVER THE OLDEST FILE"])
        {
            Explanation = "SAVES BY ITSELF WHEN THE PARTY ENTERS ANOTHER AREA AND BEFORE A FIGHT (AS BEFORE THE " +
                "COMMAND THAT LED TO IT), INTO 3, 5 OR 9 FILES IN TURN, OVER THE OLDEST. LOAD THEM FROM THE SAVE " +
                "LIST'S AUTOSAVES. 3 FILES IS THE DEFAULT. OURS: NO GOLD BOX GAME HAS IT.",
        };
}

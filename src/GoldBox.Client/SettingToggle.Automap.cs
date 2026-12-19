namespace GoldBox.Client;

/// <summary>The automap's rows on the OPTIONS page (group AUTOMAP, docs/automap.md).</summary>
public sealed partial class SettingToggle
{
    /// <summary>The AUTOMAP group's rows: REVEAL MAP (a cheat, off), AUTOMAP PANEL (on by default) and EXPORT FOLDER. The
    /// automap itself is standard since s207 (no switch; the module may forbid it or keep the scripts' limit).</summary>
    public static IReadOnlyList<SettingToggle> AutomapGroup(ClientSettings settings, Action? saved = null) =>
    [
        AutomapFlag("REVEAL MAP", () => settings.AutomapReveal, v => settings.AutomapReveal = v, saved ?? settings.Save,
            ["CHEAT: THE AUTOMAP SHOWS THE WHOLE", "MAP, SEEN OR NOT"],
            "A CHEAT: THE AUTOMAP DRAWS EVERY SQUARE OF THE MAP, SEEN OR NOT. NOTHING IS RECORDED, SO TURNED OFF " +
                "AGAIN IT SHOWS ONLY WHAT THE PARTY HAS SEEN. OFF BY DEFAULT. FROM THE " +
                "GOLD BOX COMPANION (GBC)."),
        AutomapFlag("AUTOMAP PANEL", () => settings.AutomapPanel, v => settings.AutomapPanel = v, saved ?? settings.Save,
            ["A WIDE WINDOW SHOWS THE AUTOMAP", "BESIDE THE GAME SCREEN"],
            "IN A WINDOW WIDE ENOUGH, THE AUTOMAP OF THE PARTY'S MAP IS DRAWN BESIDE THE GAME AT THE GAME'S SCALE; " +
                "THE WINDOW WIDENS TO MAKE ROOM. WITHOUT ROOM IT IS LEFT OUT (SEE SHRINK TO FIT). " +
                "ON BY DEFAULT. OURS, AFTER THE GOLD BOX COMPANION (GBC)."),
        AutomapExportFolder(settings, saved),
    ];

    /// <summary>
    /// EXPORT FOLDER: where EXPORT PNG writes (<see cref="ClientSettings.AutomapExportFolder"/>), DEFAULT or the
    /// path shortened to the row; Confirm opens the <see cref="Screens.FolderPickerScreen"/>, which saves the choice.
    /// </summary>
    public static SettingToggle AutomapExportFolder(ClientSettings settings, Action? saved = null) =>
        new("EXPORT FOLDER",
            w => settings.AutomapExportFolder is { Length: > 0 } f ? FolderBrowser.Shorten(f, w) : "DEFAULT",
            (font, host) => new Screens.FolderPickerScreen(font, host, settings.AutomapExportFolder is { Length: > 0 } f
                ? f : Play.AutomapSession.DefaultExportFolder, chosen =>
            {
                settings.AutomapExportFolder = chosen;
                (saved ?? settings.Save)();
            }),
            ["WHERE EXPORT PNG WRITES THE MAPS;", "CONFIRM OPENS THE FOLDER PICKER"])
        {
            Explanation = "WHERE THE AUTOMAP'S EXPORT PNG WRITES ITS PICTURES. DEFAULT: AN AUTOMAP FOLDER IN THE " +
                "SAVES FOLDER. CONFIRM OPENS A FOLDER PICKER: OPEN FOLDERS, MAKE A NEW ONE, THEN USE THIS FOLDER, OR " +
                "DEFAULT. OURS: NO GOLD BOX GAME HAS AN AUTOMAP.",
        };

    private static SettingToggle AutomapFlag(string label, Func<bool> get, Action<bool> set, Action saved, IReadOnlyList<string> help,
        string explanation = "", string padExplanation = "") =>
        new(label, ["OFF", "ON"], () => get() ? 1 : 0, i =>
        {
            set(i != 0);
            saved();
        }, help)
        {
            Explanation = explanation,
            PadExplanation = padExplanation,
        };
}

namespace GoldBox.Client;

/// <summary>The automap's rows on the OPTIONS page (group AUTOMAP, docs/automap.md).</summary>
public sealed partial class SettingToggle
{
    /// <summary>The AUTOMAP group's toggles, all OFF by default: AUTOMAP, MAP EVERYWHERE, REVEAL MAP (a cheat), AUTOMAP PANEL.</summary>
    public static IReadOnlyList<SettingToggle> AutomapGroup(ClientSettings settings, Action? saved = null) =>
    [
        AutomapFlag("AUTOMAP", () => settings.Automap, v => settings.Automap = v, saved ?? settings.Save,
            ["RECORD THE SQUARES SEEN. M, L3 OR A", "RIGHT CLICK ON THE VIEW OPENS THE MAP"]),
        AutomapFlag("MAP EVERYWHERE", () => settings.AutomapEverywhere, v => settings.AutomapEverywhere = v, saved ?? settings.Save,
            ["AUTOMAP ALSO WHERE THE GAME SHOWS", "NO AREA MAP (OFF: THE GAME'S LIMITS)"]),
        AutomapFlag("REVEAL MAP", () => settings.AutomapReveal, v => settings.AutomapReveal = v, saved ?? settings.Save,
            ["CHEAT: THE AUTOMAP SHOWS THE WHOLE", "MAP, SEEN OR NOT"]),
        AutomapFlag("AUTOMAP PANEL", () => settings.AutomapPanel, v => settings.AutomapPanel = v, saved ?? settings.Save,
            ["A WIDE WINDOW SHOWS THE AUTOMAP", "BESIDE THE GAME SCREEN"]),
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
            ["WHERE EXPORT PNG WRITES THE MAPS;", "CONFIRM OPENS THE FOLDER PICKER"]);

    private static SettingToggle AutomapFlag(string label, Func<bool> get, Action<bool> set, Action saved, IReadOnlyList<string> help) =>
        new(label, ["OFF", "ON"], () => get() ? 1 : 0, i =>
        {
            set(i != 0);
            saved();
        }, help);
}

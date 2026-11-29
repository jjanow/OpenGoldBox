namespace GoldBox.Client;

/// <summary>The SAVES group's rows on the OPTIONS page (phase 6 lane F, docs/saves-qol.md); off = the original.</summary>
public sealed partial class SettingToggle
{
    /// <summary>The SAVES group, in page order.</summary>
    public static IReadOnlyList<SettingToggle> SaveOptions(ClientSettings settings, Action? saved = null) =>
    [
        SaveList(settings, saved),
        MoreSaveSlots(settings, saved),
        SaveBackups(settings, saved),
        Autosaves(settings, saved),
        SaveAnywhere(settings, saved),
    ];

    private static SettingToggle OnOff(string label, Func<bool> get, Action<bool> set, Action save, string[] help) =>
        new(label, ["OFF", "ON"], () => get() ? 1 : 0, i =>
        {
            set(i != 0);
            save();
        }, help);

    /// <summary><see cref="ClientSettings.SaveList"/>: OFF (the program's letter menu) or ON (the save list page).</summary>
    public static SettingToggle SaveList(ClientSettings settings, Action? saved = null) =>
        OnOff("SAVE LIST", () => settings.SaveList, v => settings.SaveList = v, saved ?? settings.Save,
            ["LOAD AND SAVE LIST EACH SAVE WITH", "ITS AREA AND GAME TIME"]);

    /// <summary><see cref="ClientSettings.MoreSaveSlots"/>: OFF (A–J) or ON (A–Z, the save list page).</summary>
    public static SettingToggle MoreSaveSlots(ClientSettings settings, Action? saved = null) =>
        OnOff("MORE SLOTS", () => settings.MoreSaveSlots, v => settings.MoreSaveSlots = v, saved ?? settings.Save,
            ["SLOTS K-Z BESIDES A-J (EXPORT TO", "THE DOS GAME ASKS FOR A SLOT A-J)"]);

    /// <summary><see cref="ClientSettings.SaveBackups"/>: OFF or ON (a numbered backup with a note on each overwrite).</summary>
    public static SettingToggle SaveBackups(ClientSettings settings, Action? saved = null) =>
        OnOff("BACKUPS", () => settings.SaveBackups, v => settings.SaveBackups = v, saved ?? settings.Save,
            ["A SAVE OVER A SLOT KEEPS THE OLD ONE", "WITH A NOTE; LOAD'S BACKUPS RESTORES"]);

    /// <summary><see cref="ClientSettings.Autosaves"/>: OFF, 3, 5 or 9 rotating files.</summary>
    public static SettingToggle Autosaves(ClientSettings settings, Action? saved = null) =>
        new("AUTOSAVE", ["OFF", .. Play.SaveBook.AutosaveCounts.Skip(1).Select(n => $"{n} FILES")],
            () => Math.Max(0, Array.IndexOf(Play.SaveBook.AutosaveCounts, settings.Autosaves)), i =>
            {
                settings.Autosaves = Play.SaveBook.AutosaveCounts[i];
                (saved ?? settings.Save)();
            }, ["SAVES ON AN AREA CHANGE AND BEFORE", "A FIGHT, OVER THE OLDEST FILE"]);

    /// <summary><see cref="ClientSettings.SaveAnywhere"/>: OFF (camp and hall only) or ON (F5, the right stick up or SAVE on the command line).</summary>
    public static SettingToggle SaveAnywhere(ClientSettings settings, Action? saved = null) =>
        OnOff("SAVE ANYWHERE", () => settings.SaveAnywhere, v => settings.SaveAnywhere = v, saved ?? settings.Save,
            ["SAVE FROM THE COMMAND LINE OUTSIDE", "A FIGHT: F5, PAD R-STICK UP, SAVE"]);
}

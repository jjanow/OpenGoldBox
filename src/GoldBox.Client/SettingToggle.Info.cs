namespace GoldBox.Client;

/// <summary>The OPTIONS page's INFO group (phase 6 lanes C and D, docs/info-panels.md). Off = the original.</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// QoL <see cref="ClientSettings.CombatInfo"/>: OFF (the program's own combat screens only) or ON (the info key or
    /// a click on the panel's name opens the combat information page). Each change is saved.
    /// </summary>
    public static SettingToggle CombatInfo(ClientSettings settings, Action? saved = null) =>
        new("COMBAT INFO", ["OFF", "ON"], () => settings.CombatInfo ? 1 : 0, i =>
        {
            settings.CombatInfo = i != 0;
            (saved ?? settings.Save)();
        },
            ["FIGHT: TAB / PAD Y OR A CLICK ON THE", "PANEL'S NAME SHOWS ANY CREATURE"]);

    /// <summary>
    /// QoL <see cref="ClientSettings.PartyHud"/>: OFF or ON (the party strip beside the frame, or as a page). Each change
    /// is saved and handed to <paramref name="apply"/> (the window makes room for the strip).
    /// </summary>
    public static SettingToggle PartyHud(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("PARTY HUD", ["OFF", "ON"], () => settings.PartyHud ? 1 : 0, i =>
        {
            settings.PartyHud = i != 0;
            apply?.Invoke(settings.PartyHud);
            (saved ?? settings.Save)();
        },
            ["SIDE STRIP: HP, XP, EFFECTS, DRAIN", "(NO ROOM: TAB / PAD GUIDE SHOWS IT)"]);
}

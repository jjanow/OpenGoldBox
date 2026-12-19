namespace GoldBox.Client;

/// <summary>The debug tools' row on the OPTIONS page (group DEBUG, docs/debug-tools.md).</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// The DEBUG group: only DEBUG TOOLS (OFF by default). Each change is saved and handed to <paramref name="apply"/>
    /// (the automap's EVENTS overlay is installed or taken away).
    /// </summary>
    public static IReadOnlyList<SettingToggle> DebugGroup(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
    [
        new("DEBUG TOOLS", ["OFF", "ON"], () => settings.DebugTools ? 1 : 0, i =>
        {
            settings.DebugTools = i != 0;
            apply?.Invoke(settings.DebugTools);
            (saved ?? settings.Save)();
        },
            ["CTRL-D, GUIDE, MIDDLE CLICK: MONITOR", "AUTOMAP: TELEPORT, SET EVENT, EVENTS"])
        {
            Explanation = "TESTING TOOLS. CTRL+D OR A MIDDLE CLICK: A LIVE SCRIPT (ECL) MONITOR. IN A FIGHT, CTRL+W " +
                "PUTS EVERY ENEMY AT 1 HP. ON THE AUTOMAP: TELEPORT (T, FACING F), SET EVENT (E) AND AN EVENTS " +
                "OVERLAY. THE CONTROLS PAGE'S START WORD (HALL J, ALT-X). OFF IS THE DEFAULT. FROM THE GOLD BOX " +
                "COMPANION (GBC).",
            PadExplanation = "TESTING TOOLS. GUIDE OR A MIDDLE CLICK: A LIVE SCRIPT (ECL) MONITOR. IN A FIGHT, Y " +
                "PUTS EVERY ENEMY AT 1 HP (WITH COMBAT INFO ON: THE MONITOR'S 1 HP). ON THE AUTOMAP: TELEPORT (Y, " +
                "FACING RSTICK RIGHT), SET EVENT (R3), EVENTS OVERLAY. START WORD. OFF IS THE DEFAULT. FROM THE GOLD BOX " +
                "COMPANION (GBC).",
        },
    ];
}

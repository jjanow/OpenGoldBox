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
            ["CTRL-D, GUIDE, MIDDLE CLICK: MONITOR", "AUTOMAP: TELEPORT, SET EVENT, EVENTS"]),
    ];
}

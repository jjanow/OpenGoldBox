namespace GoldBox.Client;

/// <summary>The debug tools' settings (phase 6 lane J, docs/debug-tools.md). Off by default: off = the original.</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// Debug switch, key <c>"DebugTools"</c> (GBC features 4, 5 and 10; no original has any of them; <c>--debug</c> /
    /// <c>--no-debug</c>, remembered): the debug keys are read (the ECL monitor, enemies to 1 HP in a fight, teleport and
    /// set event on the automap, its EVENTS overlay). Off, none of them is read and nothing changes.
    /// </summary>
    public bool DebugTools { get; set; }

    /// <summary>The ECL monitor's watched cells, key <c>"DebugWatch"</c>: VM addresses as hex (e.g. <c>"49FB"</c>); null
    /// (default) = <see cref="Core.Qol.EclMonitor.DefaultWatch"/>. The monitor's WATCH command changes it.</summary>
    public List<string>? DebugWatch { get; set; }
}

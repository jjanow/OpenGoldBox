namespace GoldBox.Client;

/// <summary>The automap's settings (phase 6 lane B, docs/automap.md). The automap itself is standard since s207 (no
/// switch; the module may forbid it, <c>features.automap</c>, and keep the scripts' "no area map here" limit,
/// <c>features.automapEverywhere</c>).</summary>
public sealed partial class ClientSettings
{
    /// <summary>Cheat, off: the automap draws every square of the map, seen or not (nothing is recorded by it).</summary>
    public bool AutomapReveal { get; set; }

    /// <summary>A layout preference, on by default (s207): at window sizes with room beside the 320 × 200 frame, the
    /// automap is drawn there too.</summary>
    public bool AutomapPanel { get; set; } = true;

    /// <summary>The automap screen's overlay, key <c>"AutomapOverlay"</c>: <c>"notes"</c> (default) or <c>"none"</c>
    /// (<c>"events"</c> only while a debug overlay is installed).</summary>
    public string AutomapOverlay { get; set; } = "notes";

    /// <summary>Where the automap's PNG export writes; null (default): the <c>automap</c> folder in the saves folder
    /// (<see cref="SavesFolder"/>, e.g. <c>~/.local/share/goldbox/por-saves/automap/</c>). Set in client.json.</summary>
    public string? AutomapExportFolder { get; set; }
}

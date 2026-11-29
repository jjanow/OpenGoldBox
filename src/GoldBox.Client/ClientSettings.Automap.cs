namespace GoldBox.Client;

/// <summary>The automap's settings (phase 6 lane B, docs/automap.md). Every one off by default: off = the original.</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// QoL, off = original (GBC feature 4; no original has it): record the squares the party sees and open the automap
    /// screen with the AUTOMAP action (M, the pad's left-stick click, a right click on the view). Off, nothing is
    /// recorded and the key does nothing (notes and squares already in a save are kept).
    /// </summary>
    public bool Automap { get; set; }

    /// <summary>Option, off = PoR's limit: the automap also shows where the program refuses its area map ($49FB ≠ 0).</summary>
    public bool AutomapEverywhere { get; set; }

    /// <summary>Cheat, off: the automap draws every square of the map, seen or not (nothing is recorded by it).</summary>
    public bool AutomapReveal { get; set; }

    /// <summary>QoL, off: at window sizes with room beside the 320 × 200 frame, the automap is drawn there too.</summary>
    public bool AutomapPanel { get; set; }

    /// <summary>The automap screen's overlay, key <c>"AutomapOverlay"</c>: <c>"notes"</c> (default) or <c>"none"</c>
    /// (<c>"events"</c> only while a debug overlay is installed).</summary>
    public string AutomapOverlay { get; set; } = "notes";

    /// <summary>Where the automap's PNG export writes; null (default): the <c>automap</c> folder in the saves folder
    /// (<see cref="SavesFolder"/>, e.g. <c>~/.local/share/goldbox/por-saves/automap/</c>). Set in client.json.</summary>
    public string? AutomapExportFolder { get; set; }
}

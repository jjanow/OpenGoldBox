namespace GoldBox.Client;

/// <summary>The display settings (docs/qol-plan.md "Lane I"): scaling, shrink to fit and the font. The journal is
/// standard since s207 (no switch).</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// How the frame is scaled to the window (<see cref="FrameScaling"/>), key <c>"Scaling"</c>: <c>"sharp"</c> (default,
    /// whole multiples), <c>"fill"</c>, <c>"smooth"</c>, <c>"scale2x"</c> or <c>"scale3x"</c>. Changed on the OPTIONS
    /// page's DISPLAY group; an unknown word reads as Sharp (the older word <c>"original"</c> too).
    /// </summary>
    public string Scaling { get; set; } = "sharp";

    /// <summary>The scaling as a choice (Sharp for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public FrameScaling ScalingChoice
    {
        get => FrameScalers.Parse(Scaling) ?? FrameScaling.Sharp;
        set => Scaling = FrameScalers.Word(value);
    }

    /// <summary>
    /// A layout preference, on by default (s207; off: a side panel with no room beside the frame at the frame's own scale
    /// is left out): SHRINK TO FIT, the frame and the side panels (party HUD, automap) scale down together until every panel switched on
    /// fits the window (<see cref="GoldBoxGame.Layout"/>, docs/info-panels.md "Placement"). Changed on the OPTIONS page's
    /// DISPLAY group.
    /// </summary>
    public bool ShrinkToFit { get; set; } = true;

    /// <summary>
    /// The font, key <c>"Font"</c> (<see cref="FontChoice"/>): <c>"clear"</c> (default), <c>"game"</c> or <c>"readable"</c>, under both arts.
    /// Runes and other raw glyphs keep the game's. Changed on the OPTIONS page's DISPLAY group; an unknown word reads as clear.
    /// </summary>
    public string Font { get; set; } = "clear";

    /// <summary>The font as a choice.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public FontChoice FontChoice
    {
        get => Enum.TryParse<FontChoice>(Font, ignoreCase: true, out var v) && Enum.IsDefined(v) ? v : FontChoice.Clear;
        set => Font = value.ToString().ToLowerInvariant();
    }

    /// <summary>The setting before v8.1 (on: the readable font), read from an old file and never written.</summary>
    public bool ReadableFont { set { if (value) FontChoice = FontChoice.Readable; } }
}

/// <summary>What the game's text is drawn with (FONT).</summary>
public enum FontChoice
{
    /// <summary>Smooth, proportional letters, capitals and small, at the window's resolution (docs/clear-letters.md).</summary>
    Clear,
    /// <summary>The game's own 8×8 font.</summary>
    Game,
    /// <summary>The Client's clearer 8×8 font in the same cells (<see cref="Core.Explore.ReadableFont"/>).</summary>
    Readable,
}

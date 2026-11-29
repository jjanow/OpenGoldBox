namespace GoldBox.Client;

/// <summary>Lane I's settings (docs/qol-plan.md "Lane I"): the display, the font and the journal. Off = as before.</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// QoL, off = <c>"original"</c>: how the frame is scaled to the window (<see cref="FrameScaling"/>), key
    /// <c>"Scaling"</c>: <c>"original"</c> (whole multiples, sharp), <c>"fill"</c>, <c>"smooth"</c>, <c>"scale2x"</c> or
    /// <c>"scale3x"</c>. Changed on the OPTIONS page's DISPLAY group; an unknown word reads as Original.
    /// </summary>
    public string Scaling { get; set; } = "original";

    /// <summary>The scaling as a choice (Original for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public FrameScaling ScalingChoice
    {
        get => FrameScalers.Parse(Scaling) ?? FrameScaling.Original;
        set => Scaling = FrameScalers.Word(value);
    }

    /// <summary>
    /// QoL, off = false (as before: a side panel with no room beside the frame at the frame's own scale is left out):
    /// SHRINK TO FIT, the frame and the side panels (party HUD, automap) scale down together until every panel switched on
    /// fits the window (<see cref="GoldBoxGame.Layout"/>, docs/info-panels.md "Placement"). Changed on the OPTIONS page's
    /// DISPLAY group.
    /// </summary>
    public bool ShrinkToFit { get; set; }

    /// <summary>
    /// QoL, off = false (the game's own font): text drawn with the Client's readable 8×8 font
    /// (<see cref="Core.Explore.ReadableFont"/>) in the same cells, under both arts. Runes and other raw glyphs keep the
    /// game's. Changed on the OPTIONS page's DISPLAY group.
    /// </summary>
    public bool ReadableFont { get; set; }

    /// <summary>
    /// QoL, off = false: the in-game journal (docs/journal.md): the entries the game's texts send the party to are
    /// recorded with where and when, kept in the engine save, and listed on the journal screen. Off: nothing is recorded
    /// (a journal already in a save is kept) and the journal key does nothing. Changed on the OPTIONS page's JOURNAL group.
    /// </summary>
    public bool Journal { get; set; }
}

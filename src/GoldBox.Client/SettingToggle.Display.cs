namespace GoldBox.Client;

/// <summary>Lane I's rows on the OPTIONS page (groups DISPLAY and JOURNAL).</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// QoL <see cref="ClientSettings.ScalingChoice"/>: ORIGINAL (off), FILL, SMOOTH, SCALE2X, SCALE3X. Each change is
    /// saved and handed to <paramref name="apply"/> (the window's <see cref="GoldBoxGame.Scaling"/>).
    /// </summary>
    public static SettingToggle Scaling(ClientSettings settings, Action<FrameScaling>? apply = null, Action? saved = null) =>
        new("SCALING", Enum.GetValues<FrameScaling>().Select(FrameScalers.Label).ToArray(),
            () => (int)settings.ScalingChoice, i =>
            {
                settings.ScalingChoice = (FrameScaling)i;
                apply?.Invoke(settings.ScalingChoice);
                (saved ?? settings.Save)();
            },
            ["FILL FITS THE WINDOW, SMOOTH FILTERS;", "SCALE2X/3X: PIXEL-ART SCALER + FILTER"]);

    /// <summary>
    /// QoL <see cref="ClientSettings.ShrinkToFit"/>: OFF (a panel with no room is left out) or ON (frame and panels
    /// shrink together until all fit). Each change is saved and handed to <paramref name="apply"/> (the window's
    /// <see cref="GoldBoxGame.ShrinkToFit"/>).
    /// </summary>
    public static SettingToggle ShrinkToFit(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("SHRINK TO FIT", ["OFF", "ON"], () => settings.ShrinkToFit ? 1 : 0, i =>
        {
            settings.ShrinkToFit = i != 0;
            apply?.Invoke(settings.ShrinkToFit);
            (saved ?? settings.Save)();
        },
            ["ON: FRAME AND SIDE PANELS SHRINK", "TOGETHER UNTIL EVERY PANEL FITS"]);

    /// <summary>
    /// QoL <see cref="ClientSettings.ReadableFont"/>: ORIGINAL (off, the game's font) or READABLE. Each change is saved
    /// and handed to <paramref name="apply"/> (the fonts' <see cref="Core.Explore.TextFont.Readable"/>).
    /// </summary>
    public static SettingToggle Font(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("FONT", ["ORIGINAL", "READABLE"], () => settings.ReadableFont ? 1 : 0, i =>
        {
            settings.ReadableFont = i != 0;
            apply?.Invoke(settings.ReadableFont);
            (saved ?? settings.Save)();
        },
            ["READABLE: A CLEARER FONT IN THE SAME", "8X8 CELLS (RUNES KEEP THE GAME'S)"]);

    /// <summary>
    /// QoL <see cref="ClientSettings.Journal"/>: OFF (the original) or ON (entries recorded, the journal key opens the
    /// list). Each change is saved and handed to <paramref name="apply"/>.
    /// </summary>
    public static SettingToggle Journal(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("JOURNAL", ["OFF", "ON"], () => settings.Journal ? 1 : 0, i =>
        {
            settings.Journal = i != 0;
            apply?.Invoke(settings.Journal);
            (saved ?? settings.Save)();
        },
            ["ON: LISTS THE ENTRIES THE TEXTS NAME,", "WHERE AND WHEN; KEY ON CONTROLS PAGE"]);
}

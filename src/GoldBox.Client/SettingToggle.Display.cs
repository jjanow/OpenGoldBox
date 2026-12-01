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
            ["FILL FITS THE WINDOW, SMOOTH FILTERS;", "SCALE2X/3X: PIXEL-ART SCALER + FILTER"])
        {
            Explanation = "HOW THE 320X200 PICTURE FILLS THE WINDOW. ORIGINAL: THE LARGEST WHOLE MULTIPLE, SHARP " +
                "PIXELS, BLACK BARS. FILL: AS LARGE AS FITS, SHARP BUT UNEVEN PIXELS. SMOOTH: FILL, FILTERED. " +
                "SCALE2X, SCALE3X: A PIXEL-ART SCALER, THEN SMOOTH. ORIGINAL IS THE GAME'S LOOK. OURS: NO GOLD BOX " +
                "GAME HAS IT.",
        };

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
            ["ON: FRAME AND SIDE PANELS SHRINK", "TOGETHER UNTIL EVERY PANEL FITS"])
        {
            Explanation = "WHEN THE SIDE PANELS (PARTY HUD, AUTOMAP PANEL) DO NOT FIT BESIDE THE GAME AT ITS SCALE. " +
                "OFF: A PANEL WITH NO ROOM IS LEFT OUT, SO THE GAME NEVER GETS SMALLER. ON: GAME AND PANELS SHRINK " +
                "TOGETHER UNTIL EVERY PANEL FITS. OFF IS THE DEFAULT. OURS: NO GOLD BOX GAME HAS PANELS.",
        };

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
            ["READABLE: A CLEARER FONT IN THE SAME", "8X8 CELLS (RUNES KEEP THE GAME'S)"])
        {
            Explanation = "ORIGINAL: THE GAME'S OWN FONT. READABLE: A CLEARER FONT DRAWN FOR THIS PROJECT, IN THE " +
                "SAME 8X8 CELLS, SO NOTHING MOVES. IT REPLACES LETTERS, DIGITS AND PUNCTUATION ONLY; RUNES, BOX " +
                "LINES AND OTHER GRAPHIC SIGNS KEEP THE GAME'S. ORIGINAL IS THE ORIGINAL GAME. OURS.",
        };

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
            ["ON: LISTS THE ENTRIES THE TEXTS NAME,", "WHERE AND WHEN; KEY ON CONTROLS PAGE"])
        {
            Explanation = "THE TEXTS SEND YOU TO NUMBERED ENTRIES OF THE PRINTED ADVENTURER'S JOURNAL. ON: EACH " +
                "ENTRY, TAVERN TALE AND PROCLAMATION A TEXT NAMES IS LISTED WITH WHERE AND WHEN SEEN; F2 ON THE " +
                "COMMAND LINE OPENS THE LIST. NUMBERS ONLY. OFF IS THE ORIGINAL GAME. OURS: NO GOLD BOX GAME HAS IT.",
            PadExplanation = "THE TEXTS SEND YOU TO NUMBERED ENTRIES OF THE PRINTED ADVENTURER'S JOURNAL. ON: EACH " +
                "ENTRY, TAVERN TALE AND PROCLAMATION A TEXT NAMES IS LISTED WITH WHERE AND WHEN SEEN; RSTICK DOWN " +
                "(OR HOLD BACK: QUICK MENU) OPENS THE LIST. NUMBERS ONLY. OFF IS THE ORIGINAL GAME. OURS.",
        };
}

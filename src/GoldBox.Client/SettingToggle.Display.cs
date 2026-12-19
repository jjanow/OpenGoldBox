namespace GoldBox.Client;

/// <summary>The DISPLAY group's rows on the OPTIONS page.</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// <see cref="ClientSettings.ScalingChoice"/>: SHARP (the default), FILL, SMOOTH, SCALE2X, SCALE3X. Each change is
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
            Explanation = "HOW THE 320X200 PICTURE FILLS THE WINDOW. SHARP: THE LARGEST WHOLE MULTIPLE, SHARP " +
                "PIXELS, BLACK BARS. FILL: AS LARGE AS FITS, SHARP BUT UNEVEN PIXELS. SMOOTH: FILL, FILTERED. " +
                "SCALE2X, SCALE3X: A PIXEL-ART SCALER, THEN SMOOTH. SHARP IS THE DEFAULT. OURS: NO GOLD BOX " +
                "GAME HAS IT.",
        };

    /// <summary>
    /// <see cref="ClientSettings.ShrinkToFit"/>: OFF (a panel with no room is left out) or ON (frame and panels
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
                "TOGETHER UNTIL EVERY PANEL FITS. ON IS THE DEFAULT. OURS: NO GOLD BOX GAME HAS PANELS.",
        };

    /// <summary>
    /// <see cref="ClientSettings.ReadableFont"/>: GAME (the default, the game's font) or READABLE. Each change is saved
    /// and handed to <paramref name="apply"/> (the fonts' <see cref="Core.Explore.TextFont.Readable"/>).
    /// </summary>
    public static SettingToggle Font(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("FONT", ["GAME", "READABLE"], () => settings.ReadableFont ? 1 : 0, i =>
        {
            settings.ReadableFont = i != 0;
            apply?.Invoke(settings.ReadableFont);
            (saved ?? settings.Save)();
        },
            ["READABLE: A CLEARER FONT IN THE SAME", "8X8 CELLS (RUNES KEEP THE GAME'S)"])
        {
            Explanation = "GAME: THE GAME'S OWN FONT. READABLE: A CLEARER FONT DRAWN FOR THIS PROJECT, IN THE " +
                "SAME 8X8 CELLS, SO NOTHING MOVES. IT REPLACES LETTERS, DIGITS AND PUNCTUATION ONLY; RUNES, BOX " +
                "LINES AND OTHER GRAPHIC SIGNS KEEP THE GAME'S. GAME IS THE DEFAULT. OURS.",
        };

    /// <summary>
    /// <see cref="ClientSettings.Stretch43"/>: OFF (square pixels, the default) or ON (the picture 1.2 times taller, as on
    /// a 4:3 CRT). Each change is saved and handed to <paramref name="apply"/> (the window's <see cref="GoldBoxGame.Stretch43"/>).
    /// </summary>
    public static SettingToggle Stretch(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("STRETCH 4:3", ["OFF", "ON"], () => settings.Stretch43 ? 1 : 0, i =>
        {
            settings.Stretch43 = i != 0;
            apply?.Invoke(settings.Stretch43);
            (saved ?? settings.Save)();
        },
            ["ON: PIXELS 1.2 TIMES TALLER, AS ON", "A 4:3 MONITOR OF THE TIME"])
        {
            Explanation = "THE 320X200 PICTURE WAS SHOWN ON 4:3 MONITORS, WHERE EACH PIXEL WAS TALLER THAN WIDE. ON: " +
                "THE PICTURE IS STRETCHED 1.2 TIMES IN HEIGHT, AS IT LOOKED THEN. OFF: SQUARE PIXELS. OFF IS THE " +
                "DEFAULT. ALSO --STRETCH / --NO-STRETCH ON THE COMMAND LINE.",
        };
}

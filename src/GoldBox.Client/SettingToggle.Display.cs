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
    /// <see cref="ClientSettings.FontChoice"/>: CLEAR (the default), GAME (the game's font) or READABLE. Each change is saved and
    /// handed to <paramref name="apply"/> (the window's <see cref="GoldBoxGame.ClearLetters"/>, the fonts' <see cref="Core.Explore.TextFont.Readable"/>).
    /// </summary>
    public static SettingToggle Font(ClientSettings settings, Action<FontChoice>? apply = null, Action? saved = null) =>
        new("FONT", ["CLEAR", "GAME", "READABLE"], () => (int)settings.FontChoice, i =>
        {
            settings.FontChoice = (FontChoice)i;
            apply?.Invoke(settings.FontChoice);
            (saved ?? settings.Save)();
        },
            ["CLEAR: SMOOTH LETTERS, BIG AND SMALL", "READABLE: A CLEARER PIXEL FONT"])
        {
            Explanation = "CLEAR: SMOOTH LETTERS, CAPITALS AND SMALL, DRAWN AS SHARP AS THE WINDOW ALLOWS. GAME: THE GAME'S OWN " +
                "FONT. READABLE: A CLEARER PIXEL FONT DRAWN FOR THIS PROJECT. THE WORDS ARE THE SAME AND STAY IN THEIR PLACES; RUNES " +
                "AND OTHER PICTURE SIGNS KEEP THE GAME'S. CLEAR IS THE DEFAULT. OURS.",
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

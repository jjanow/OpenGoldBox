namespace GoldBox.Client;

/// <summary>
/// A setting shown as a row of the controls screen (<see cref="Screens.ControlsScreen"/>): the label and the word for
/// each value (the first, or the one the setting names, = the original's behaviour), read and written through the
/// settings it stands for. Confirm or a click step to the next value, left / right step back and on (with two values
/// each flips it); the change applies at once. <see cref="Help"/>, when given, is shown under the rows while the row
/// is selected.
/// </summary>
public sealed partial class SettingToggle
{
    private readonly string[] _words;
    private readonly Func<int> _get;
    private readonly Action<int> _set;

    /// <summary>An on/off setting: <paramref name="offWord"/> for false, <paramref name="onWord"/> for true.</summary>
    public SettingToggle(string label, string offWord, string onWord, Func<bool> get, Action<bool> set)
        : this(label, [offWord, onWord], () => get() ? 1 : 0, i => set(i != 0))
    {
    }

    /// <summary>A setting with several values: <paramref name="get"/> / <paramref name="set"/> by index in <paramref name="words"/>.</summary>
    public SettingToggle(string label, IReadOnlyList<string> words, Func<int> get, Action<int> set, IReadOnlyList<string>? help = null)
    {
        Label = label;
        _words = [.. words];
        _get = get;
        _set = set;
        Help = help ?? [];
    }

    /// <summary>
    /// A row that opens a screen instead of stepping a value (the automap's EXPORT FOLDER): <paramref name="shown"/>
    /// gives the value for the cells left after the label, <paramref name="opens"/> makes the screen Confirm, Right
    /// or a click open on the OPTIONS page.
    /// </summary>
    public SettingToggle(string label, Func<int, string> shown, Func<GoldBox.Core.Explore.TextFont, Screens.IScreenHost, Screens.IScreen> opens,
        IReadOnlyList<string>? help = null)
        : this(label, [""], () => 0, _ => { }, help)
    {
        _shown = shown;
        Opens = opens;
    }

    private readonly Func<int, string>? _shown;

    /// <summary>The cells a row may take on the OPTIONS page (columns 3–37).</summary>
    public const int RowWidth = 35;

    /// <summary>The screen this row opens, or null for a row with values.</summary>
    public Func<GoldBox.Core.Explore.TextFont, Screens.IScreenHost, Screens.IScreen>? Opens { get; }

    public string Label { get; }

    /// <summary>The value's index (0 or 1 for an on/off setting).</summary>
    public int Index => Math.Clamp(_get(), 0, _words.Length - 1);

    /// <summary>On (an on/off setting: the second word).</summary>
    public bool Value => Index != 0;

    /// <summary>Lines (up to two, 37 characters) explaining the row in short; the OPTIONS page shows
    /// <see cref="Explanation"/> instead when the row has one.</summary>
    public IReadOnlyList<string> Help { get; }

    /// <summary>
    /// The full explanation the OPTIONS page shows for the highlighted row (user, s86, as OpenPhantasie's descriptions):
    /// what the option does, each value, which value is the original's behaviour, which game or the Gold Box Companion
    /// it comes from, and the keys / buttons it uses. Upper case (the game font draws lower case as capitals), word
    /// wrapped by the page; a newline starts a new line.
    /// </summary>
    public string Explanation { get; init; } = "";

    /// <summary>The wording of <see cref="Explanation"/> while the pad is the input (it names the pad's buttons), or
    /// empty for the same text.</summary>
    public string PadExplanation { get; init; } = "";

    /// <summary>The explanation for the input in use: <see cref="PadExplanation"/> for the pad when given, else
    /// <see cref="Explanation"/>, else the short <see cref="Help"/> lines joined.</summary>
    public string ExplanationFor(Input.InputDevice device) =>
        device == Input.InputDevice.Gamepad && PadExplanation.Length > 0 ? PadExplanation
        : Explanation.Length > 0 ? Explanation
        : string.Join(" ", Help);

    /// <summary>The row as the screen shows it, e.g. <c>AFTER DEFEAT: QUIT</c>.</summary>
    public string Row => _shown is { } shown ? $"{Label}: {shown(Math.Max(4, RowWidth - Label.Length - 2))}" : $"{Label}: {_words[Index]}";

    /// <summary>The next value (the last wraps to the first); with two values, a flip.</summary>
    public void Flip() => Step(true);

    /// <summary>The next (<paramref name="forward"/>) or previous value, wrapping.</summary>
    public void Step(bool forward) => _set((Index + (forward ? 1 : _words.Length - 1)) % _words.Length);

    /// <summary>
    /// QoL <see cref="ClientSettings.AfterDefeatMenu"/>: QUIT (off, the original quits after the party is destroyed,
    /// docs/re/start-menu.md §8) or PARTY MENU. Each change is saved.
    /// </summary>
    public static SettingToggle AfterDefeat(ClientSettings settings, Action? saved = null) =>
        new("AFTER DEFEAT", "QUIT", "PARTY MENU", () => settings.AfterDefeatMenu, v =>
        {
            settings.AfterDefeatMenu = v;
            (saved ?? settings.Save)();
        })
        {
            Explanation = "WHAT HAPPENS WHEN THE WHOLE PARTY IS DESTROYED. QUIT: THE GAME ENDS, AS THE ORIGINAL GAME " +
                "QUITS TO DOS. PARTY MENU: THE PARTY MENU OPENS AGAIN WITH AN EMPTY PARTY, AS AT START-UP, TO LOAD A " +
                "SAVE OR GATHER A NEW PARTY. QUIT IS THE ORIGINAL GAME.",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.EndingPagesWait"/>: WAIT FOR KEY (the default) or TIMED (off, the original's pages
    /// on the clock). Each change is saved; the running game reads the setting when its ending starts.
    /// </summary>
    public static SettingToggle EndingPages(ClientSettings settings, Action? saved = null) =>
        new("ENDING PAGES", "TIMED", "WAIT FOR KEY", () => settings.EndingPagesWait, v =>
        {
            settings.EndingPagesWait = v;
            (saved ?? settings.Save)();
        })
        {
            Explanation = "THE PAGES OF THE GAME'S ENDING. WAIT FOR KEY: EACH PAGE STAYS UNTIL A KEY, A CLICK OR A " +
                "PAD BUTTON, SO NOTHING IS MISSED; ITS ANIMATION PLAYS ON MEANWHILE. TIMED: THE PAGES CHANGE ON " +
                "THE CLOCK, AS IN THE ORIGINAL GAME, WHERE THEIR TIME DEPENDS ON THE GAME SPEED. TIMED IS THE " +
                "ORIGINAL GAME.",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.AnimationSpeed"/>: SLOWEST, SLOWER, ORIGINAL (off, the program's timings), FASTER,
    /// FASTEST, INSTANT. Each change is saved and handed to <paramref name="apply"/> (the running game's
    /// <see cref="Play.ScriptRunner.AnimationSpeed"/> and audio).
    /// </summary>
    public static SettingToggle Animation(ClientSettings settings, Action<Play.AnimationSpeed>? apply = null, Action? saved = null) =>
        new("ANIMATION", Enum.GetValues<Play.AnimationSpeed>().Select(Play.AnimationTiming.Label).ToArray(),
            () => (int)settings.AnimationSpeedChoice, i =>
            {
                settings.AnimationSpeedChoice = (Play.AnimationSpeed)i;
                apply?.Invoke(settings.AnimationSpeedChoice);
                (saved ?? settings.Save)();
            },
            ["FASTEST: INSTANT PLUS GAME SPEED 0", "(CAMP ALTER>SPEED, FIGHT DONE>SPEED)"])
        {
            Explanation = "SPEED OF THE FIXED ANIMATIONS THE GAME SPEED DOES NOT COVER: MISSILE AND SPELL FLIGHTS, " +
                "HIT PICTURES, ATTACK POSES, COMPUTER-RUN STEPS, PICTURE LOOPS. SLOWEST X3, SLOWER X2, FASTER 1/2, " +
                "FASTEST 1/4, INSTANT SKIPS THEM (LOOPS AS FASTEST). ORIGINAL IS THE ORIGINAL GAME. GAME SPEED: " +
                "CAMP ALTER > SPEED.",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.AmigaAltKeys"/>: OFF (the Amiga program's ';' / F8 and F6 only) or ON (DOS's
    /// Alt-M / Alt-Q too under the Amiga art). Each change is saved and handed to <paramref name="apply"/>.
    /// </summary>
    public static SettingToggle AmigaAltKeys(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("AMIGA ALT-M/Q", ["OFF", "ON"], () => settings.AmigaAltKeys ? 1 : 0, i =>
        {
            settings.AmigaAltKeys = i != 0;
            apply?.Invoke(settings.AmigaAltKeys);
            (saved ?? settings.Save)();
        },
            ["AMIGA ART: FIGHTS TAKE ALT-M / ALT-Q", "TOO (OFF: ; F8 AND F6 ONLY)"])
        {
            Explanation = "AMIGA ART ONLY. IN A FIGHT THE AMIGA GAME TAKES ; OR F8 FOR ALT-M (QUICK FIGHTERS USE " +
                "MAGIC) AND F6 FOR ALT-Q (ALL QUICK). OFF: ONLY THOSE KEYS, AS THE AMIGA GAME. ON: THE DOS KEYS " +
                "ALT-M AND ALT-Q WORK TOO. ALT-X STAYS DOS ONLY.",
            PadExplanation = "AMIGA ART ONLY. ON ADDS THE DOS KEYS ALT-M (QUICK FIGHTERS USE MAGIC) AND ALT-Q (ALL " +
                "QUICK) TO THE AMIGA GAME'S ; F8 AND F6 IN A FIGHT. OFF IS THE AMIGA GAME. IT CHANGES ONLY THE " +
                "KEYBOARD: THE PAD'S LT AND RT DO NOT DEPEND ON IT.",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.AmigaGridOffText"/>: OVER TEXT (off: the letter grid of a script's text input
    /// covers the text window) or OFF TEXT (under the Amiga art it is drawn over the view and party list).
    /// </summary>
    public static SettingToggle AmigaGridOffText(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("AMIGA INPUT GRID", ["OVER TEXT", "OFF TEXT"], () => settings.AmigaGridOffText ? 1 : 0, i =>
        {
            settings.AmigaGridOffText = i != 0;
            apply?.Invoke(settings.AmigaGridOffText);
            (saved ?? settings.Save)();
        },
            ["AMIGA ART: THE LETTER GRID OF A TEXT", "INPUT LEAVES THE SCRIPT'S TEXT SHOWN"])
        {
            Explanation = "AMIGA ART ONLY. WHEN THE GAME ASKS YOU TO TYPE A WORD OR NUMBER, THE PAD AND MOUSE GET A " +
                "LETTER GRID. OVER TEXT: THE GRID COVERS THE TEXT WINDOW, AS UNDER DOS. OFF TEXT: IT IS DRAWN OVER " +
                "THE VIEW AND PARTY LIST, SO THE QUESTION STAYS READABLE. OVER TEXT IS THE DEFAULT.",
        };

    /// <summary>
    /// Option <see cref="ClientSettings.RosterDeletes"/> (off by default, user s61): KEEP (the roster keeps every
    /// character) or DELETE (a game Save / Load erases the members' roster files, as the original).
    /// </summary>
    public static SettingToggle RosterDeletes(ClientSettings settings, Action? saved = null) =>
        new("ROSTER ON SAVE", ["KEEP", "DELETE"], () => settings.RosterDeletes ? 1 : 0, i =>
        {
            settings.RosterDeletes = i != 0;
            (saved ?? settings.Save)();
        },
            ["DELETE: SAVE/LOAD TAKES THE PARTY OFF", "THE ROSTER, AS THE ORIGINAL (NO COPY)"])
        {
            Explanation = "WHAT A GAME SAVE OR LOAD DOES TO THE ROSTER OF STORED CHARACTERS. KEEP: EVERY CHARACTER " +
                "STAYS, SO A MEMBER OF A SAVED GAME CAN BE ADDED AGAIN (A COPY). DELETE: SAVE AND LOAD ERASE THE " +
                "MEMBERS' ROSTER FILES, AS THE ORIGINAL GAME DOES. KEEP IS THE DEFAULT.",
        };
}

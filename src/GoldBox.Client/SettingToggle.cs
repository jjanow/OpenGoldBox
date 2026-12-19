namespace GoldBox.Client;

/// <summary>
/// A setting shown as a row of the controls screen (<see cref="Screens.ControlsScreen"/>): the label and the word for
/// each value, read and written through the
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
    /// what the option does, each value, which value is the default, which game or the Gold Box Companion it comes from, and the keys / buttons it uses. Upper case (the game font draws lower case as capitals), word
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

    /// <summary>The row as the screen shows it, e.g. <c>KEY HINTS: ON</c>.</summary>
    public string Row => _shown is { } shown ? $"{Label}: {shown(Math.Max(4, RowWidth - Label.Length - 2))}" : $"{Label}: {_words[Index]}";

    /// <summary>The next value (the last wraps to the first); with two values, a flip.</summary>
    public void Flip() => Step(true);

    /// <summary>The next (<paramref name="forward"/>) or previous value, wrapping.</summary>
    public void Step(bool forward) => _set((Index + (forward ? 1 : _words.Length - 1)) % _words.Length);

    /// <summary>
    /// <see cref="ClientSettings.AnimationSpeed"/>: SLOWEST, SLOWER, NORMAL (the default, the program's timings), FASTER,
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
                "FASTEST 1/4, INSTANT SKIPS THEM (LOOPS AS FASTEST). NORMAL IS THE DEFAULT. GAME SPEED: " +
                "CAMP ALTER > SPEED.",
        };

    /// <summary>
    /// <see cref="ClientSettings.SkipPauses"/>: ON (the default; Confirm or a click ends a message pause, keys pressed
    /// during a pause are dropped) or OFF (the original: pauses run out and keys wait for the next read). Each change
    /// is saved and handed to <paramref name="apply"/> (the window's <see cref="Input.ActionInput.SkipPauses"/>). Only
    /// the screens that run the game's pauses read it: exploring, fights and the party menu.
    /// </summary>
    public static SettingToggle SkipPauses(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("SKIP PAUSES", ["OFF", "ON"], () => settings.SkipPauses ? 1 : 0, i =>
        {
            settings.SkipPauses = i != 0;
            apply?.Invoke(settings.SkipPauses);
            (saved ?? settings.Save)();
        },
            ["ON: ENTER OR A CLICK ENDS A PAUSE", "OFF: PAUSES RUN OUT, AS THE ORIGINAL"])
        {
            Explanation = "THE GAME'S MESSAGE PAUSES WHILE EXPLORING, IN FIGHTS AND AT THE PARTY MENU. ON: ENTER " +
                "OR A CLICK ENDS A PAUSE AT ONCE, AND KEYS PRESSED DURING A PAUSE ARE DROPPED. OFF: AS THE " +
                "ORIGINAL, A PAUSE RUNS OUT AND A KEY PRESSED MEANWHILE WAITS FOR THE NEXT KEY READ. ON IS THE " +
                "DEFAULT. OURS.",
            PadExplanation = "THE GAME'S MESSAGE PAUSES WHILE EXPLORING, IN FIGHTS AND AT THE PARTY MENU. ON: A " +
                "ENDS A PAUSE AT ONCE, AND BUTTONS PRESSED DURING A PAUSE ARE DROPPED. OFF: AS THE ORIGINAL, A " +
                "PAUSE RUNS OUT AND A BUTTON PRESSED MEANWHILE WAITS FOR THE NEXT READ. ON IS THE DEFAULT. OURS.",
        };
}

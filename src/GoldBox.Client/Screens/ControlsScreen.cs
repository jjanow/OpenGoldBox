using GoldBox.Client.Input;
using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// Shows every action with its key and pad button and lets the player rebind them: choose a row, then press the new
/// key or pad button (a click or Escape/Start leaves it as it was). Right on an action row (or a click on its key or
/// pad column) adds another key or button instead, shown as "+1" after the first; left drops the extras (one key, one
/// button). A key or button that another action on the same screen already has is taken, with a note naming that
/// action (<see cref="BindingConflicts"/>). Also: the art setting (ART: ORIGINAL DOS / BEST /
/// AMIGA, when the screen is given a <see cref="ClientArt"/>; Confirm or a click steps to the next, left/right step both
/// ways), the start word (the word after START on the DOS command line, typed or picked on a <see cref="CharGrid"/>,
/// when the screen is given a <see cref="WordSetting"/>), the sound, the OPTIONS row (the QoL options by group,
/// <see cref="OptionsScreen"/>: GENERAL holds AFTER DEFEAT, ANIMATION and the other on/off settings), the key remap
/// (<see cref="KeyRemapScreen"/>: any key gives another, on every screen), reset to defaults (the remap too), MAIN MENU
/// (in a game, <see cref="MainMenu"/>: the Client starts again at its main menu, asked twice since progress since the
/// last save is lost), back (BACK TO THE GAME, or <see cref="BackLabel"/>: BACK TO THE MENU when opened from the main
/// menu), quit. Fully usable with keyboard, mouse or pad alone. The CONTROLS row's pad button is also the
/// quick menu when held (<see cref="QuickMenuScreen"/>); its row says so while selected.
/// </summary>
public sealed class ControlsScreen(TextFont font, IScreenHost host, ClientArt? art = null, WordSetting? word = null,
    SoundSetting? sound = null) : IScreen
{

    private const int FirstRow = 3;

    private static readonly (GameAction Action, string Label)[] Rows =
    [
        (GameAction.Forward, "STEP FORWARD"),
        (GameAction.TurnLeft, "TURN LEFT"),
        (GameAction.TurnRight, "TURN RIGHT"),
        (GameAction.TurnAround, "TURN AROUND"),
        (GameAction.AreaMap, "AREA MAP"),
        (GameAction.Search, "SEARCH ON/OFF"),
        (GameAction.Look, "LOOK"),
        (GameAction.Encamp, "ENCAMP"),
        (GameAction.View, "VIEW"),
        (GameAction.Cast, "CAST"),
        (GameAction.Automap, "AUTOMAP"),
        (GameAction.Controls, "CONTROLS"),
        (GameAction.MenuUp, "MENU UP"),
        (GameAction.MenuDown, "MENU DOWN"),
        (GameAction.MenuLeft, "MENU LEFT"),
        (GameAction.MenuRight, "MENU RIGHT"),
        (GameAction.Confirm, "CHOOSE"),
        (GameAction.Cancel, "BACK"),
        (GameAction.PreviousMember, "PREVIOUS MEMBER"),
        (GameAction.NextMember, "NEXT MEMBER"),
        (GameAction.StepUpLeft, "FIGHT: UP-LEFT"),
        (GameAction.StepUpRight, "FIGHT: UP-RIGHT"),
        (GameAction.StepDownLeft, "FIGHT: DOWN-LEFT"),
        (GameAction.StepDownRight, "FIGHT: DOWN-RIGHT"),
        (GameAction.FightManual, "FIGHT: MANUAL"),
        (GameAction.FightQuickMagic, "FIGHT: MAGIC ON/OFF"),
        (GameAction.FightAllQuick, "FIGHT: ALL QUICK"),
        (GameAction.FightAltX, "FIGHT: ALT-X"),
        (GameAction.FightFire, "FIGHT: FIRE"),
        (GameAction.HallJ, "HALL: J"),
        (GameAction.CombatInfo, "FIGHT: INFO"),
        (GameAction.CombatLog, "FIGHT: LOG"),
        (GameAction.PartyInfo, "PARTY HUD PAGE"),
        (GameAction.SaveAnywhere, "SAVE ANYWHERE"),
        (GameAction.ShareCoins, "SHARE COINS"),
        (GameAction.Journal, "JOURNAL"),
    ];

    /// <summary>The rows under the actions: the art setting, the start word and the sound (when the screen has them),
    /// the options and character manager rows, reset, back, quit.</summary>
    private string[] Extra =>
    [
        .. art is null ? Array.Empty<string>() : ["ART: " + ClientArt.Label(art.Choice)],
        .. word is null ? Array.Empty<string>() : [WordLabel],
        .. sound is null ? Array.Empty<string>() : [sound.Row],
        .. Options is null ? Array.Empty<string>() : ["OPTIONS"],
        .. Journal is null ? Array.Empty<string>() : ["OPEN JOURNAL"],
        .. Characters is null ? Array.Empty<string>() : ["CHARACTER MANAGER"],
        .. PartyTools is null ? Array.Empty<string>() : ["PARTY TOOLS"],
        .. ShareCoins is null ? Array.Empty<string>() : ["SHARE COINS NOW"],
        .. SaveGame is null ? Array.Empty<string>() : ["SAVE GAME"],
        "KEY REMAP" + (KeyRemapCount is > 0 and var n ? $" ({n})" : ""), "RESET TO DEFAULTS",
        .. MainMenu is null ? Array.Empty<string>() : [MainMenuLabel],
        BackLabel, "QUIT",
    ];

    /// <summary>The remaps in force, shown on the KEY REMAP row (set each Update / Draw from the bindings).</summary>
    private int KeyRemapCount;

    /// <summary>The back row's words: BACK TO THE GAME, or BACK TO THE MENU when the main menu opened this screen.</summary>
    public string BackLabel { get; init; } = "BACK TO THE GAME";

    /// <summary>The MAIN MENU row's words.</summary>
    public const string MainMenuLabel = "MAIN MENU";

    /// <summary>The MAIN MENU row's explanation, and the warning its first choice shows (the second goes).</summary>
    public const string MainMenuHelp = "START AGAIN AT THE MAIN MENU.", MainMenuWarning = "LOSE UNSAVED PROGRESS? CHOOSE AGAIN";

    /// <summary>In a game: starts the Client again at its main menu (backlog step 17); null: no such row.</summary>
    public Action? MainMenu { get; init; }

    /// <summary>The MAIN MENU row was chosen once (its warning shows); a second choice goes.</summary>
    private bool _mainMenuAsked;

    /// <summary>The fixed rows: KEY REMAP, RESET TO DEFAULTS, MAIN MENU (in a game), back, QUIT.</summary>
    private int FixedCount => MainMenu is null ? 4 : 5;

    /// <summary>The note row's text (tests).</summary>
    internal string Note => _note;

    /// <summary>The selected row's label (tests).</summary>
    internal string SelectedLabel => _selected < Rows.Length ? Rows[_selected].Label : Extra[_selected - Rows.Length];

    /// <summary>Opens the character manager (<see cref="CharactersScreen"/>); null: no such row.</summary>
    public Func<IScreen>? Characters { get; init; }

    /// <summary>Opens the QoL options (<see cref="OptionsScreen"/>, phase 6); null: no such row.</summary>
    public Func<IScreen>? Options { get; init; }

    /// <summary>QoL JOURNAL: opens the journal (<see cref="JournalScreen"/>; null from the function while the option is
    /// off); null: no such row.</summary>
    public Func<IScreen?>? Journal { get; init; }

    /// <summary>Opens the party tools (<see cref="PartyToolsScreen"/>, the GBC cheats, when any is on); null: no such row.</summary>
    public Func<IScreen>? PartyTools { get; init; }

    /// <summary>Changes the party's coins to the best kind and shares them (<see cref="CoinsScreen"/>); null: no such row.</summary>
    public Func<IScreen?>? ShareCoins { get; init; }

    /// <summary>QoL SAVE ANYWHERE (docs/saves-qol.md): the SAVE GAME row closes this screen and saves; null: no such row.</summary>
    public Action? SaveGame { get; init; }

    /// <summary>Index in <see cref="Extra"/> of the PARTY TOOLS row, or -1.</summary>
    private int PartyToolsExtra => PartyTools is null ? -1 : FirstToggle + (Options is null ? 0 : 1) + (Journal is null ? 0 : 1)
        + (Characters is null ? 0 : 1);

    /// <summary>Index in <see cref="Extra"/> of the SHARE COINS NOW row, or -1.</summary>
    private int ShareCoinsExtra => ShareCoins is null ? -1 : FirstFixedExtra - (SaveGame is null ? 1 : 2);

    /// <summary>Index in <see cref="Extra"/> of the SAVE GAME row (just above KEY REMAP), or -1.</summary>
    private int SaveGameExtra => SaveGame is null ? -1 : FirstFixedExtra - 1;

    /// <summary>Index in <see cref="Extra"/> of the JOURNAL row, or -1.</summary>
    private int JournalExtra => Journal is null ? -1 : FirstToggle + (Options is null ? 0 : 1);

    /// <summary>Index in <see cref="Extra"/> of the OPTIONS row, or -1.</summary>
    private int OptionsExtra => Options is null ? -1 : FirstToggle;

    /// <summary>Index in <see cref="Extra"/> of the CHARACTER MANAGER row, or -1.</summary>
    private int CharactersExtra => Characters is null ? -1 : FirstToggle + (Options is null ? 0 : 1) + (Journal is null ? 0 : 1);

    private string WordLabel => "START WORD: " + (word?.Value is { Length: > 0 } w ? w : "NONE");

    /// <summary>Index in <see cref="Extra"/> of the start word row, or -1.</summary>
    private int WordExtra => word is null ? -1 : art is null ? 0 : 1;

    private int SoundExtra => (art is null ? 0 : 1) + (word is null ? 0 : 1);

    /// <summary>Index in <see cref="Extra"/> of the row after the optional art, word and sound rows.</summary>
    private int FirstToggle => SoundExtra + (sound is null ? 0 : 1);

    /// <summary>Index in <see cref="Extra"/> of KEY REMAP, just above RESET TO DEFAULTS (after the art, word, sound, options and character
    /// manager rows).</summary>
    private int FirstFixedExtra => FirstToggle + (Options is null ? 0 : 1) + (Journal is null ? 0 : 1) + (Characters is null ? 0 : 1)
        + (PartyTools is null ? 0 : 1) + (ShareCoins is null ? 0 : 1) + (SaveGame is null ? 0 : 1);

    /// <summary>The start word being typed (null: not editing).</summary>
    private CharGrid? _grid;

    private const int GridRow = 6;

    private int _selected;
    private bool _waiting;

    /// <summary>The key or button being waited for is added to the action's (right, or a click on its columns), not put first.</summary>
    private bool _adding;
    private string _note = "";

    private int Count => Rows.Length + Extra.Length;

    /// <summary>
    /// The actions scroll in rows 3–16 (one row fewer for each setting row above KEY REMAP and for MAIN MENU; keyboard and
    /// pad move the window with the selection; the mouse clicks the MORE line below them to page). The extras stay on the
    /// rows down to 21 (18–21 without art and toggles), so every device reaches them.
    /// </summary>
    private int VisibleRows => 18 - FixedCount - FirstFixedExtra;
    private int MoreRow => FirstRow + VisibleRows;
    private int ExtraRow => MoreRow + 1;

    private int _top;

    private bool Scrolls => Rows.Length > VisibleRows;

    /// <summary>The screen row of an item, or null when scrolled out of view.</summary>
    private int? RowOf(int item)
    {
        if (item >= Rows.Length)
            return ExtraRow + item - Rows.Length;
        int l = item - _top;
        return l >= 0 && l < VisibleRows ? FirstRow + l : null;
    }

    private int? ItemAt(int y)
    {
        for (int i = 0; i < Count; i++)
            if (RowOf(i) is { } r && y / 8 == r)
                return i;
        return null;
    }

    /// <summary>Keyboard / pad: keep the selected action inside the window (the mouse never moves it).</summary>
    private void KeepSelectionVisible()
    {
        if (_selected >= Rows.Length)
            return;
        if (_selected < _top)
            _top = _selected;
        else if (_selected >= _top + VisibleRows)
            _top = _selected - VisibleRows + 1;
    }

    /// <summary>The MORE line: the next page of actions, back to the first after the last.</summary>
    private void Page() => _top = _top + VisibleRows >= Rows.Length ? 0 : Math.Min(_top + VisibleRows, Rows.Length - VisibleRows);

    public GameAction? MapClick(ScreenClick click)
    {
        if (_grid is { } g)
        {
            if (g.Click(click) == true)
                EndWord(true);
            return null;
        }
        if (_waiting)
        {
            _waiting = false;
            _note = "NOT CHANGED.";
            return null;
        }
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            Page();
            return null;
        }
        if (ItemAt(click.Y) is { } i)
        {
            _selected = i;
            // An action's key or pad column: add a key or button; its label: set the first.
            return i < Rows.Length && click.X >= 16 * 8 ? GameAction.MenuRight : GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_grid is { } g)
        {
            g.Hover(x, y);
            return;
        }
        if (!_waiting && ItemAt(y) is { } i && i != _selected)
        {
            _selected = i;
            if (_mainMenuAsked)
            {
                _mainMenuAsked = false;
                _note = "";
            }
        }
    }

    public void Update(ActionInput input)
    {
        KeyRemapCount = input.Bindings.Remap.Count;
        if (_grid is { } g)
        {
            if (g.Edit(input) is { } done)
                EndWord(done);
            return;
        }
        if (_waiting)
        {
            if (input.NewInput is not { } n)
                return;
            _waiting = false;
            if (n.Name is "Escape" or "Start")
            {
                _note = "NOT CHANGED.";
                return;
            }
            var action = Rows[_selected].Action;
            if (_adding)
                input.Bindings.Add(action, n.Device, n.Name);
            else
                input.Bindings.Rebind(action, n.Device, n.Name);
            host.SaveBindings();
            string label = n.Device == InputDevice.Keyboard ? PromptLabels.Key(n.Name) : PromptLabels.Button(n.Name);
            _note = BindingConflicts.With(input.Bindings, action, n.Device, n.Name) is [var other, ..]
                ? $"{label} IS ALSO {RowLabel(other)}."
                : $"{Rows[_selected].Label} {(_adding ? "ALSO" : "NOW")} {label}.";
            input.Swallow();
            return;
        }
        int before = _selected;
        if (input.Pressed(GameAction.MenuUp))
            _selected = (_selected + Count - 1) % Count;
        if (input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % Count;
        if (_selected != before && _mainMenuAsked)
        {
            _mainMenuAsked = false;
            _note = "";
        }
        KeepSelectionVisible();
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (sound is not null && input.NewInput is (InputDevice.Keyboard, "Ctrl+S"))
        {
            sound.ToggleMute();
            _note = sound.Row + ".";
            return;
        }
        if (sound is not null && _selected - Rows.Length == SoundExtra
            && (input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.MenuRight)))
        {
            sound.Step(!input.Pressed(GameAction.MenuLeft));
            _note = ""; // the row names the choice; the two lines below explain it
            return;
        }
        if (_selected < Rows.Length && input.Pressed(GameAction.MenuRight))
        {
            _waiting = _adding = true;
            _note = "";
            return;
        }
        if (_selected < Rows.Length && input.Pressed(GameAction.MenuLeft))
        {
            input.Bindings.DropExtras(Rows[_selected].Action);
            host.SaveBindings();
            _note = $"{Rows[_selected].Label}: ONE KEY, ONE BUTTON.";
            return;
        }
        bool onArt = art is not null && _selected == Rows.Length;
        if (onArt && (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.MenuRight)))
        {
            // Left / right (keys, d-pad, stick) step through the settings too.
            SetArt(input.Pressed(GameAction.MenuLeft) ? ClientArt.Previous(art!.Choice) : ClientArt.Next(art!.Choice));
            return;
        }
        if (!input.Pressed(GameAction.Confirm))
            return;
        if (_selected < Rows.Length)
        {
            _waiting = true;
            _adding = false;
            _note = "";
            return;
        }
        if (onArt)
        {
            SetArt(ClientArt.Next(art!.Choice));
            return;
        }
        if (_selected - Rows.Length == WordExtra)
        {
            // Letters and digits: the word is compared exactly (docs/re/training.md, the hall's J).
            _grid = new CharGrid("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", GridRow, 20) { Typed = word!.Value ?? "" };
            _note = "";
            input.Swallow();
            return;
        }
        if (Options is { } options && _selected - Rows.Length == OptionsExtra)
        {
            host.Push(options());
            input.Swallow();
            return;
        }
        if (Journal is { } journal && _selected - Rows.Length == JournalExtra)
        {
            if (journal() is { } screen)
                host.Push(screen);
            else
                _note = "JOURNAL IS OFF (OPTIONS, JOURNAL).";
            input.Swallow();
            return;
        }
        if (Characters is { } open && _selected - Rows.Length == CharactersExtra)
        {
            host.Push(open());
            input.Swallow();
            return;
        }
        if (PartyTools is { } tools && _selected - Rows.Length == PartyToolsExtra)
        {
            host.Push(tools());
            input.Swallow();
            return;
        }
        if (ShareCoins is { } coins && _selected - Rows.Length == ShareCoinsExtra)
        {
            if (coins() is { } shared)
                host.Push(shared);
            input.Swallow();
            return;
        }
        if (SaveGame is { } save && _selected - Rows.Length == SaveGameExtra)
        {
            host.Pop();
            input.Swallow();
            save();
            return;
        }
        int fixedRow = _selected - Rows.Length - FirstFixedExtra;
        if (MainMenu is { } toMenu && fixedRow >= 2)
        {
            if (fixedRow == 2)
            {
                // Asked twice: the game is left as quitting leaves it, so the first choice warns.
                if (!_mainMenuAsked)
                {
                    _mainMenuAsked = true;
                    _note = MainMenuWarning;
                    return;
                }
                _mainMenuAsked = false;
                input.Swallow();
                toMenu();
                return;
            }
            fixedRow--;
        }
        switch (fixedRow)
        {
            case 0:
                // The key remap (s105): every key, every screen (KeyRemapScreen).
                host.Push(new KeyRemapScreen(font, host));
                input.Swallow();
                break;
            case 1:
                // The defaults have no remap: a remap that made the keyboard unusable goes with this row too.
                input.Bindings = InputBindings.Defaults();
                host.SaveBindings();
                _note = "DEFAULTS RESTORED.";
                break;
            case 2:
                host.Pop();
                break;
            case 3:
                host.Quit();
                break;
        }
    }

    /// <summary>The start word typed (OK / Enter: kept, empty = none) or given up (Cancel with nothing typed).</summary>
    private void EndWord(bool keep)
    {
        if (keep)
        {
            word!.Value = _grid!.Typed.Length > 0 ? _grid.Typed : null;
            _note = WordLabel + ".";
        }
        else
            _note = "NOT CHANGED.";
        _grid = null;
    }

    private void SetArt(Data.Por.PorArtChoice choice)
    {
        art!.Set(choice);
        _note = $"ART: {ClientArt.Label(choice)}.";
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        if (_grid is { } g)
        {
            Chrome.Text(f, font, 2, 1, "START WORD", Chrome.White);
            Chrome.Text(f, font, 2, 3, "THE WORD AFTER START ON THE DOS", Chrome.Grey);
            Chrome.Text(f, font, 2, 4, "COMMAND LINE: " + g.Typed + "_", Chrome.Green);
            g.Draw(f, font);
            Chrome.Text(f, font, 2, 22, "TYPE, OR PICK; OK KEEPS IT", Chrome.Grey);
            return;
        }
        KeyRemapCount = input.Bindings.Remap.Count;
        Chrome.Text(f, font, 2, 1, "CONTROLS", Chrome.White);
        // The pad driving the game (the OPTIONS page's PAD row picks it): the PAD column's buttons are that pad's.
        Chrome.Text(f, font, 11, 1, Fit("PAD: " + (input.PadName ?? "NONE"), 27), Chrome.Grey);
        Chrome.Text(f, font, 2, 2, "ACTION", Chrome.Grey);
        Chrome.Text(f, font, 16, 2, "KEY", Chrome.Grey);
        Chrome.Text(f, font, 26, 2, "PAD", Chrome.Grey);
        var b = input.Bindings;
        for (int i = 0; i < Rows.Length; i++)
        {
            byte c = i == _selected ? Chrome.White : Chrome.Cyan;
            if (RowOf(i) is not { } row)
                continue;
            Chrome.Text(f, font, 2, row, Rows[i].Label, c);
            Chrome.Text(f, font, 16, row, Column(b.Keys(Rows[i].Action).Count, PromptLabels.For(b, Rows[i].Action, InputDevice.Keyboard), 9), Chrome.Green);
            Chrome.Text(f, font, 26, row, Column(b.Buttons(Rows[i].Action).Count, PromptLabels.For(b, Rows[i].Action, InputDevice.Gamepad), 13), Chrome.Green);
        }
        for (int i = 0; i < Extra.Length; i++)
            if (RowOf(Rows.Length + i) is { } row)
                Chrome.Text(f, font, 2, row, Extra[i], Rows.Length + i == _selected ? Chrome.White : Chrome.Cyan);
        if (RowOf(_selected) is { } sel)
            Chrome.Text(f, font, 1, sel, ">", Chrome.Yellow);
        if (Scrolls)
            Chrome.Text(f, font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + VisibleRows, Rows.Length)} OF {Rows.Length})", Chrome.Grey);

        bool soundRow = sound is not null && !_waiting && _selected - Rows.Length == SoundExtra;
        string help = _waiting
            ? $"PRESS {(_adding ? "ANOTHER" : "A")} KEY OR BUTTON: {Rows[_selected].Label}"
            : soundRow ? sound!.Explanation.Item1
            : _selected < Rows.Length ? ActionHelp(input)
            : input.LastDevice switch
            {
                InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
                InputDevice.Mouse => "CLICK TO CHOOSE  RIGHT CLICK: BACK",
                _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
            };
        Chrome.Text(f, font, 2, 22, Fit(help, 37), Chrome.Grey);
        if (_note.Length > 0)
            Chrome.Text(f, font, 2, 23, Fit(_note, 37), _mainMenuAsked ? Chrome.LightRed : Chrome.Yellow);
        else if (MainMenu is not null && _selected == Rows.Length + FirstFixedExtra + 2)
            Chrome.Text(f, font, 2, 23, Fit(MainMenuHelp, 37), Chrome.Grey);
        else if (soundRow)
            Chrome.Text(f, font, 2, 23, Fit(sound!.Explanation.Item2, 37), Chrome.Grey);
        // The pad's Controls button held is the quick menu (user s77 decision 4, QuickMenuScreen): said on its row.
        else if (!_waiting && _selected < Rows.Length && Rows[_selected].Action == GameAction.Controls
                 && PromptLabels.For(b, GameAction.Controls, InputDevice.Gamepad) is { Length: > 0 } pad)
            Chrome.Text(f, font, 2, 23, Fit($"PAD: HOLD {pad} FOR THE QUICK MENU", 37), Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;

    /// <summary>A key or pad column: the first binding, and "+n" for the n more (cut to fit, the count kept).</summary>
    private static string Column(int count, string first, int width)
    {
        if (count <= 1)
            return Fit(first, width);
        string more = $" +{count - 1}";
        return Fit(first, width - more.Length) + more;
    }

    private static string RowLabel(GameAction a) => Rows.FirstOrDefault(r => r.Action == a).Label ?? a.ToString().ToUpperInvariant();

    /// <summary>The help for an action row: set, add, drop the extras (DROP), in the device used last.</summary>
    private static string ActionHelp(ActionInput input)
    {
        var b = input.Bindings;
        return input.LastDevice switch
        {
            InputDevice.Mouse => "CLICK: SET  CLICK KEY OR PAD: ADD",
            var d => $"{PromptLabels.For(b, GameAction.Confirm, d)} SET  {PromptLabels.For(b, GameAction.MenuRight, d)} ADD  {PromptLabels.For(b, GameAction.MenuLeft, d)} DROP",
        };
    }
}

/// <summary>A text setting the controls screen edits (the start word, <see cref="Play.ClientPlayer.ProgramWord"/>).</summary>
public sealed class WordSetting(Func<string?> get, Action<string?> set)
{
    public string? Value
    {
        get => get();
        set => set(value);
    }
}

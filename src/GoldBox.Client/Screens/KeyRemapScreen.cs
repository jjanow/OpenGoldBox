using GoldBox.Client.Input;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The key remap (decided s105, a baseline Client feature in every game; <see cref="InputBindings.Remap"/>): any key
/// can be made to give another, in front of every key read, so the keys the screens read as the program does (menu
/// letters, Shift + extended keys, the list keypad digits, ',' / '.', the Amiga keys, Ctrl-S, typed text) are
/// rebindable too. Opened from the controls screen's KEY REMAP row. ADD A REMAP waits for the physical key to change,
/// then for the key it should give (the same key again changes nothing); Confirm or a click on a remap drops it;
/// CLEAR ALL gives every key back. The keys are read before the remap (<see cref="ActionInput.NewPhysicalKey"/>), so a
/// key remapped away can still be picked; a click, the pad's Cancel button or its Start leaves a wait unchanged. Fully
/// usable with keyboard, mouse or pad alone (the controls screen's RESET TO DEFAULTS clears the remap as well).
/// </summary>
public sealed class KeyRemapScreen(TextFont font, IScreenHost host) : IScreen
{
    /// <summary>The most remaps the page lists (rows 5–17; CLEAR ALL and BACK below them, the help on 22).</summary>
    public const int MaxRemaps = 13;

    private const int AddRow = 3, FirstEntryRow = 5;

    private enum Wait { None, From, To }

    private Wait _wait;
    private string? _from;
    private int _selected;
    private string _note = "";

    /// <summary>The remaps in a stable order (by physical key name).</summary>
    private static List<KeyValuePair<string, string>> Entries(InputBindings b) =>
        [.. b.Remap.OrderBy(kv => kv.Key, StringComparer.Ordinal)];

    /// <summary>Rows: ADD, the remaps, CLEAR ALL, BACK.</summary>
    private static int Count(InputBindings b) => b.Remap.Count + 3;

    private static int? RowOf(int item, int entries) =>
        item == 0 ? AddRow
        : item <= entries ? FirstEntryRow + item - 1
        : FirstEntryRow + entries + 1 + (item - entries - 1);

    private InputBindings? _bindings;

    private int? ItemAt(int y)
    {
        int entries = _bindings?.Remap.Count ?? 0;
        for (int i = 0; i < entries + 3; i++)
            if (RowOf(i, entries) == y / 8)
                return i;
        return null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (_wait != Wait.None)
        {
            CancelWait();
            return null;
        }
        if (click.Right)
            return GameAction.Cancel;
        if (ItemAt(click.Y) is { } i)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_wait == Wait.None && ItemAt(y) is { } i)
            _selected = i;
    }

    private void CancelWait()
    {
        _wait = Wait.None;
        _from = null;
        _note = "NOT CHANGED.";
    }

    public void Update(ActionInput input)
    {
        var b = input.Bindings;
        _bindings = b;
        if (_wait != Wait.None)
        {
            // The pad leaves a wait (every key is a key to remap here, Escape too).
            if (input.NewInput is (InputDevice.Gamepad, var button)
                && (button == "Start" || input.Bindings.Buttons(GameAction.Cancel).Contains(button)))
            {
                CancelWait();
                input.Swallow();
                return;
            }
            if (input.NewPhysicalKey is not { } key)
                return;
            if (_wait == Wait.From)
            {
                _from = key;
                _wait = Wait.To;
                _note = "";
                return;
            }
            _wait = Wait.None;
            string from = _from!;
            _from = null;
            if (from == key && !b.Remap.ContainsKey(from))
                _note = "NOT CHANGED.";
            else
            {
                b.SetRemap(from, key);
                host.SaveBindings();
                _note = from == key ? $"{Label(from)} GIVES ITSELF AGAIN." : $"{Label(from)} NOW GIVES {Label(key)}.";
            }
            input.Swallow();
            return;
        }
        int count = Count(b);
        _selected = Math.Min(_selected, count - 1);
        if (input.Pressed(GameAction.MenuUp))
            _selected = (_selected + count - 1) % count;
        if (input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % count;
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (!input.Pressed(GameAction.Confirm))
            return;
        var entries = Entries(b);
        if (_selected == 0)
        {
            if (entries.Count >= MaxRemaps)
            {
                _note = $"AT MOST {MaxRemaps} REMAPS.";
                return;
            }
            _wait = Wait.From;
            _note = "";
            input.Swallow();
            return;
        }
        if (_selected <= entries.Count)
        {
            string from = entries[_selected - 1].Key;
            b.ClearRemap(from);
            host.SaveBindings();
            _note = $"{Label(from)} GIVES ITSELF AGAIN.";
            return;
        }
        if (_selected == entries.Count + 1)
        {
            b.Remap.Clear();
            host.SaveBindings();
            _note = "EVERY KEY GIVES ITSELF.";
            _selected = 0;
            return;
        }
        host.Pop();
    }

    /// <summary>A key's name on the page: the prompts' names, the modifiers and the rest spelt out.</summary>
    public static string Label(string name) => name switch
    {
        "LeftShift" => "LEFT SHIFT",
        "RightShift" => "RIGHT SHIFT",
        "LeftAlt" => "LEFT ALT",
        "RightAlt" => "RIGHT ALT",
        "LeftControl" => "LEFT CTRL",
        "RightControl" => "RIGHT CTRL",
        "LeftWindows" => "LEFT WIN",
        "RightWindows" => "RIGHT WIN",
        "CapsLock" => "CAPS LOCK",
        "OemComma" => ",",
        "OemPeriod" => ".",
        "OemSemicolon" => ";",
        "OemQuestion" => "/",
        "OemQuotes" => "'",
        "OemMinus" => "-",
        "OemPlus" => "=",
        "OemOpenBrackets" => "[",
        "OemCloseBrackets" => "]",
        "OemPipe" => "\\",
        "OemTilde" => "`",
        _ => PromptLabels.Key(name),
    };

    public void Draw(IndexedFrame f, ActionInput input)
    {
        var b = input.Bindings;
        _bindings = b;
        var entries = Entries(b);
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "KEY REMAP", Chrome.White);
        Chrome.Text(f, font, 13, 1, "(EVERY KEY, EVERY SCREEN)", Chrome.Grey);
        for (int i = 0; i < entries.Count + 3; i++)
        {
            int row = RowOf(i, entries.Count)!.Value;
            byte c = i == _selected ? Chrome.White : Chrome.Cyan;
            if (i == 0)
                Chrome.Text(f, font, 2, row, "ADD A REMAP", c);
            else if (i <= entries.Count)
            {
                var (from, to) = entries[i - 1];
                Chrome.Text(f, font, 2, row, Fit(Label(from), 14), c);
                Chrome.Text(f, font, 17, row, "GIVES", Chrome.Grey);
                Chrome.Text(f, font, 23, row, Fit(Label(to), 15), Chrome.Green);
            }
            else
                Chrome.Text(f, font, 2, row, i == entries.Count + 1 ? "CLEAR ALL" : "BACK", c);
        }
        if (entries.Count == 0)
            Chrome.Text(f, font, 2, FirstEntryRow, "NONE: EVERY KEY GIVES ITSELF", Chrome.Grey);
        if (_wait == Wait.None)
            Chrome.Text(f, font, 1, RowOf(_selected, entries.Count)!.Value, ">", Chrome.Yellow);
        string help = _wait switch
        {
            Wait.From => "PRESS THE KEY TO CHANGE",
            Wait.To => $"PRESS THE KEY {Label(_from!)} SHOULD GIVE",
            _ when _selected > 0 && _selected <= entries.Count => "CHOOSE: DROP THIS REMAP",
            _ => input.LastDevice == InputDevice.Mouse ? "CLICK TO CHOOSE  RIGHT CLICK: BACK"
                : $"{PromptLabels.For(b, GameAction.Confirm, input.LastDevice)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, input.LastDevice)} BACK",
        };
        Chrome.Text(f, font, 2, 22, Fit(help, 37), Chrome.Grey);
        if (_note.Length > 0)
            Chrome.Text(f, font, 2, 23, Fit(_note, 37), Chrome.Yellow);
        else if (_wait != Wait.None)
            Chrome.Text(f, font, 2, 23, Fit($"CLICK OR {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)}: LEAVE AS IT WAS", 37), Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

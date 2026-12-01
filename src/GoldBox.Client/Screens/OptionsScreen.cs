using GoldBox.Client.Input;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The QoL options (phase 6, docs/qol-plan.md), opened from the controls screen's OPTIONS row: every
/// <see cref="SettingToggle"/> under its group's heading (CAMP, AUTOMAP, COMBAT…), paged in rows 3–11. Up / down choose
/// a row (group headings are skipped), Confirm or a click step to the next value, left / right step back and on. Under
/// the rows a description box (rows 13–22) shows the highlighted row's name and its full explanation
/// (<see cref="SettingToggle.ExplanationFor"/>, word wrapped; the pad's wording while the pad is the input; user, s86,
/// as OpenPhantasie); row 23 keeps the key prompts (or the last change). The mouse highlights a row by hovering and
/// pages with the MORE line; Cancel, Controls or a right click go back. Each value change applies and is saved by the
/// toggle itself. Off (the first value) is always the original. A row that opens a screen
/// (<see cref="SettingToggle.Opens"/>, the automap's EXPORT FOLDER) opens it on Confirm, Right or a click; its value is
/// read again when the screen closes.
/// </summary>
public sealed class OptionsScreen(TextFont font, IScreenHost host, IReadOnlyList<OptionGroup> groups) : IScreen
{
    internal const int FirstRow = 3, PageRows = 9, MoreRow = FirstRow + PageRows, DescRow = MoreRow + 1, DescLines = 9,
        PromptRow = DescRow + 1 + DescLines, DescWidth = 37;

    /// <summary>The lines: a heading (toggle null) or a toggle, in group order. Empty groups are left out.</summary>
    private readonly (string Text, SettingToggle? Toggle)[] _lines =
    [
        .. groups.Where(g => g.Toggles.Count > 0).SelectMany(g =>
            new (string, SettingToggle?)[] { (g.Name, null) }.Concat(g.Toggles.Select(t => ("", (SettingToggle?)t)))),
    ];

    private int _selected = -1;
    private int _top;
    private string _note = "";

    private int[] Selectable => [.. Enumerable.Range(0, _lines.Length).Where(i => _lines[i].Toggle is not null)];

    private bool Scrolls => _lines.Length > PageRows;

    private SettingToggle? Selected => _selected >= 0 ? _lines[_selected].Toggle : null;

    private void EnsureSelected()
    {
        if (_selected < 0 && Selectable is [var first, ..])
            _selected = first;
    }

    private void Move(bool down)
    {
        var s = Selectable;
        if (s.Length == 0)
            return;
        int k = Array.IndexOf(s, _selected);
        _selected = s[(k + (down ? 1 : s.Length - 1)) % s.Length];
        _note = "";
        // Keep the selection (and its heading, when it is the group's first row) on the page.
        int want = _selected > 0 && _lines[_selected - 1].Toggle is null ? _selected - 1 : _selected;
        if (want < _top)
            _top = want;
        else if (_selected >= _top + PageRows)
            _top = _selected - PageRows + 1;
    }

    private void Page() => _top = _top + PageRows >= _lines.Length ? 0 : Math.Min(_top + PageRows, _lines.Length - PageRows);

    private int? LineAt(int y)
    {
        int l = y / 8 - FirstRow;
        return l >= 0 && l < PageRows && _top + l < _lines.Length ? _top + l : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            Page();
            return null;
        }
        if (LineAt(click.Y) is { } i && _lines[i].Toggle is not null)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (LineAt(y) is { } i && _lines[i].Toggle is not null && i != _selected)
        {
            _selected = i;
            _note = "";
        }
    }

    /// <summary>The description box's lines for the highlighted row: its explanation for <paramref name="device"/>,
    /// wrapped to <see cref="DescWidth"/> (empty when the row has none).</summary>
    internal IReadOnlyList<string> Description(InputDevice device) =>
        Selected is { } t && t.ExplanationFor(device) is { Length: > 0 } text ? TextWrap.Lines(text, DescWidth) : [];

    public void Update(ActionInput input)
    {
        EnsureSelected();
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Move(false);
        if (input.Pressed(GameAction.MenuDown))
            Move(true);
        if (Selected is { Opens: { } open } && (input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.MenuRight)))
        {
            _note = "";
            host.Push(open(font, host));
            return;
        }
        if (Selected is { Opens: null } t && (input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.MenuLeft)
                                  || input.Pressed(GameAction.MenuRight)))
        {
            t.Step(!input.Pressed(GameAction.MenuLeft));
            _note = t.Row + ".";
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        EnsureSelected();
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "OPTIONS", Chrome.White);
        Chrome.Text(f, font, 12, 1, "(FIRST VALUE = ORIGINAL)", Chrome.Grey);
        if (_lines.Length == 0)
            Chrome.Text(f, font, 2, FirstRow, "NO OPTIONS YET.", Chrome.Grey);
        for (int l = 0; l < PageRows && _top + l < _lines.Length; l++)
        {
            int i = _top + l;
            var (text, toggle) = _lines[i];
            if (toggle is null)
                Chrome.Text(f, font, 2, FirstRow + l, Fit(text, 36), Chrome.Grey);
            else
            {
                Chrome.Text(f, font, 3, FirstRow + l, Fit(toggle.Row, 35), i == _selected ? Chrome.White : Chrome.Cyan);
                if (i == _selected)
                    Chrome.Text(f, font, 1, FirstRow + l, ">", Chrome.Yellow);
            }
        }
        if (Scrolls)
            Chrome.Text(f, font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + PageRows, _lines.Length)} OF {_lines.Length})", Chrome.Grey);
        var b = input.Bindings;
        string prompt = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} CHANGE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "CLICK TO CHANGE  RIGHT CLICK: BACK",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} CHANGE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        if (Selected is { } selected && Description(input.LastDevice) is { Count: > 0 } desc)
        {
            Chrome.Text(f, font, 2, DescRow, Fit(selected.Label, DescWidth), Chrome.Yellow);
            for (int i = 0; i < Math.Min(DescLines, desc.Count); i++)
                Chrome.Text(f, font, 2, DescRow + 1 + i, Fit(desc[i], DescWidth), Chrome.Grey);
        }
        if (_note.Length > 0)
            Chrome.Text(f, font, 2, PromptRow, Fit(_note, DescWidth), Chrome.Yellow);
        else
            Chrome.Text(f, font, 2, PromptRow, Fit(prompt, DescWidth), Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

/// <summary>A heading on the <see cref="OptionsScreen"/> and its settings (one group per phase 6 lane).</summary>
public sealed record OptionGroup(string Name, IReadOnlyList<SettingToggle> Toggles);

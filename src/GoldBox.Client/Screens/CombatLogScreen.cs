using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// COMBAT LOG (ours, docs/info-panels.md): the fight's messages so far (<see cref="CombatLog"/>), the newest at the bottom, where
/// the page opens. Up / down (keys, pad, the mouse's wheel) scroll by a row, left / right and the member keys by a page; the mouse
/// clicks OLDER and NEWER. Cancel, the log's own key, Controls or a right click go back. The fight waits meanwhile, as under
/// <see cref="CombatInfoScreen"/>: nothing answers its request.
/// </summary>
public sealed class CombatLogScreen : IScreen
{
    internal const int FirstRow = 3, PageRows = 18, PagerRow = 21, HelpRow = 22, Width = 36, NewerCol = 11;
    internal const string Older = "< OLDER", Newer = "NEWER >";

    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly List<Line> _lines = [];
    private int _top;

    /// <summary>A row of the page: the name on it (first row of a message) and the words after it.</summary>
    internal sealed record Line(string Name, byte NameColour, string Text);

    public CombatLogScreen(TextFont font, IScreenHost host, CombatLog log)
    {
        (_font, _host) = (font, host);
        foreach (var e in log.Entries)
            _lines.AddRange(Rows(e));
        _top = Last;
    }

    /// <summary>A message on as many rows as it needs, the later ones set in by two.</summary>
    internal static IEnumerable<Line> Rows(CombatLogEntry e)
    {
        string name = e.Name.ToUpperInvariant();
        // Wrapped with letters for the name's cells, so a space in it is not a place to break.
        string held = name.Length == 0 ? "" : new string('X', name.Length) + " ";
        var rows = ScreenText.Wrap(held + e.Text, Width - 2);
        for (int i = 0; i < rows.Count; i++)
            yield return i > 0 ? new("", 0, "  " + rows[i])
                : new(name, e.NameColour, name.Length == 0 ? rows[0] : rows[0][Math.Min(name.Length, rows[0].Length)..]);
    }

    /// <summary>The top row that shows the newest message.</summary>
    private int Last => Math.Max(0, _lines.Count - PageRows);

    /// <summary>The page's rows (tests).</summary>
    internal IReadOnlyList<string> Shown => [.. _lines.Skip(_top).Take(PageRows).Select(l => l.Name + l.Text)];

    private void Scroll(int by) => _top = Math.Clamp(_top + by, 0, Last);

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        int col = click.X / 8 - 2;
        if (click.Y / 8 == PagerRow && col >= 0 && col < Older.Length)
            Scroll(-PageRows);
        else if (click.Y / 8 == PagerRow && col >= NewerCol - 2 && col < NewerCol - 2 + Newer.Length)
            Scroll(PageRows);
        return null;
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.CombatLog) || input.Pressed(GameAction.Controls))
        {
            _host.Pop();
            input.Swallow();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Scroll(-1);
        if (input.Pressed(GameAction.MenuDown))
            Scroll(1);
        if (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.StepUpRight))
            Scroll(-PageRows);
        if (input.Pressed(GameAction.MenuRight) || input.Pressed(GameAction.NextMember) || input.Pressed(GameAction.StepDownRight))
            Scroll(PageRows);
        if (input.WheelSteps != 0)
            Scroll(-3 * input.WheelSteps);
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, _font, 2, 1, "COMBAT LOG", Chrome.White);
        if (_lines.Count == 0)
            Chrome.Text(f, _font, 2, FirstRow, "NOTHING HAS HAPPENED YET.", Chrome.Grey);
        for (int i = 0; i < PageRows && _top + i < _lines.Count; i++)
        {
            var l = _lines[_top + i];
            Chrome.Text(f, _font, 2, FirstRow + i, l.Name, l.NameColour);
            Chrome.Text(f, _font, 2 + l.Name.Length, FirstRow + i, l.Text, Chrome.Green);
        }
        if (Last > 0)
        {
            Chrome.Text(f, _font, 2, PagerRow, Older, _top > 0 ? Chrome.White : Chrome.Grey);
            Chrome.Text(f, _font, NewerCol, PagerRow, Newer, _top < Last ? Chrome.White : Chrome.Grey);
            Chrome.TextRight(f, _font, 37, PagerRow, $"{_top + 1}-{Math.Min(_top + PageRows, _lines.Count)} OF {_lines.Count}", Chrome.Grey);
        }
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Mouse => "WHEEL: SCROLL  RIGHT CLICK: BACK",
            InputDevice.Gamepad => $"DPAD: SCROLL, PAGE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)}: BACK",
            _ => $"ARROWS: SCROLL, PAGE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)}: BACK",
        };
        Chrome.Text(f, _font, 2, HelpRow, help.Length > 37 ? help[..37] : help, Chrome.Grey);
    }
}

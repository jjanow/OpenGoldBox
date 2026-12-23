using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// QoL JOURNAL (docs/journal.md; ours, no original has it): the journal entries the party's texts named, in the order
/// first seen, each with where (area script, square, facing) and when (day and time). The text of each entry is in the
/// game's printed journal, by its number. Up / down (keys, pad) scroll the list of rows 4–20, the mouse pages with the
/// MORE line; Cancel, Journal, Controls or a right click go back.
/// <para>With the player's journal PDF open (option JOURNAL PAGES, <paramref name="reader"/> ready) a row is chosen,
/// the newest at first, and Confirm or a click on a row shows that entry (<see cref="JournalPageScreen"/>); without one the list is
/// only read, and says why when a PDF was named and cannot be used.</para>
/// </summary>
public sealed class JournalScreen(TextFont font, IScreenHost host, JournalLog journal, Paper.JournalReader? reader = null) : IScreen
{
    private const int NoteRow = 21;

    /// <summary>The chosen row while pages can be shown (-1: none chosen yet).</summary>
    private int _selected = -1;

    /// <summary>Rows open their page: the PDF is open. The first time, the newest entry is chosen.</summary>
    private bool Pages
    {
        get
        {
            if (reader?.Ready != true || Count == 0)
                return false;
            if (_selected < 0)
                Select(Count - 1);
            return true;
        }
    }

    private void Select(int row)
    {
        _selected = Math.Clamp(row, 0, Count - 1);
        _top = Math.Clamp(_top, Math.Max(0, _selected - PageRows + 1), _selected);
    }

    private void Show() => host.Push(new JournalPageScreen(font, host, reader!, [.. journal.Entries], _selected));

    /// <summary>The chosen row (tests).</summary>
    internal int Selected => _selected;

    private const int FirstRow = 4, PageRows = 16, MoreRow = FirstRow + PageRows, HelpRow = 22;

    private int _top;

    private int Count => journal.Entries.Count;

    private bool Scrolls => Count > PageRows;

    private void Scroll(int by) => _top = Math.Clamp(_top + by, 0, Math.Max(0, Count - PageRows));

    private void Page() => _top = _top + PageRows >= Count ? 0 : Math.Min(_top + PageRows, Count - PageRows);

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            Page();
            if (Pages)
                Select(Math.Clamp(_selected, _top, Math.Min(_top + PageRows, Count) - 1));
        }
        else if (Pages && RowAt(click.Y) is { } i)
        {
            Select(i);
            return GameAction.Confirm;
        }
        return null;
    }

    private int? RowAt(int y) => y / 8 - FirstRow is >= 0 and < PageRows and var l && _top + l < Count ? _top + l : null;

    public void Hover(int x, int y)
    {
        if (Pages && RowAt(y) is { } i)
            _selected = i;
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Journal) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (Pages)
        {
            if (input.Pressed(GameAction.MenuUp))
                Select(_selected - 1);
            if (input.Pressed(GameAction.MenuDown))
                Select(_selected + 1);
            if (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.PreviousMember))
                Select(_selected - PageRows);
            if (input.Pressed(GameAction.MenuRight) || input.Pressed(GameAction.NextMember))
                Select(_selected + PageRows);
            if (input.WheelSteps != 0)
                Select(_selected - input.WheelSteps);
            if (input.Pressed(GameAction.Confirm))
                Show();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Scroll(-1);
        if (input.Pressed(GameAction.MenuDown))
            Scroll(1);
        if (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.PreviousMember))
            Scroll(-PageRows);
        if (input.Pressed(GameAction.MenuRight) || input.Pressed(GameAction.NextMember) || input.Pressed(GameAction.Confirm))
            Scroll(PageRows);
    }

    /// <summary>A row: the entry number, where, when (at most 37 characters).</summary>
    public static string Row(JournalEntry e)
    {
        string s = $"{e.Label,-9} {e.Place.WhereText,-11} {e.Place.WhenText}";
        return s.Length > 37 ? s[..37] : s;
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "JOURNAL", Chrome.White);
        bool pages = Pages;
        Chrome.Text(f, font, 11, 1, pages ? "(CHOOSE ONE TO READ IT" : "(READ THEM IN THE PRINTED", Chrome.Grey);
        Chrome.Text(f, font, 11, 2, pages ? " FROM YOUR PDF)" : " JOURNAL BY NUMBER)", Chrome.Grey);
        if (reader is { On: true, Problem: { } why } && (reader.Named || reader.NoReader))
            Chrome.Text(f, font, 2, NoteRow, why.Length > 37 ? why[..37] : why, Chrome.Yellow);
        Chrome.Text(f, font, 2, 3, "NO.       AREA X,Y    WHEN", Chrome.Grey);
        if (Count == 0)
            Chrome.Text(f, font, 2, FirstRow, journal.Recording ? "NO ENTRIES YET." : "NO ENTRIES (THE OPTION IS OFF).", Chrome.Grey);
        for (int l = 0; l < PageRows && _top + l < Count; l++)
        {
            bool chosen = pages && _top + l == _selected;
            Chrome.Text(f, font, 2, FirstRow + l, Row(journal.Entries[_top + l]), chosen ? Chrome.White : Chrome.Cyan);
            if (chosen)
                Chrome.Text(f, font, 1, FirstRow + l, ">", Chrome.Yellow);
        }
        if (Scrolls)
            Chrome.Text(f, font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + PageRows, Count)} OF {Count})", Chrome.Grey);
        var b = input.Bindings;
        string help = pages ? input.LastDevice switch
        {
            InputDevice.Mouse => "CLICK: READ  RIGHT CLICK: BACK",
            var d => $"{PromptLabels.For(b, GameAction.Confirm, d)} READ  {PromptLabels.For(b, GameAction.Cancel, d)} BACK",
        } : input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.MenuUp, InputDevice.Gamepad)}/DOWN SCROLL  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "RIGHT CLICK: BACK",
            _ => $"UP/DOWN SCROLL  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, font, 2, HelpRow, help.Length > 37 ? help[..37] : help, Chrome.Grey);
    }
}

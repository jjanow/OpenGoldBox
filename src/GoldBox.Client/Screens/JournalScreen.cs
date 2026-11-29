using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// QoL JOURNAL (docs/journal.md; ours, no original has it): the journal entries the party's texts named, in the order
/// first seen, each with where (area script, square, facing) and when (day and time). The text of each entry is in the
/// game's printed journal, by its number. Up / down (keys, pad) scroll the list of rows 4–20, the mouse pages with the
/// MORE line; Cancel, Journal, Controls or a right click go back.
/// </summary>
public sealed class JournalScreen(TextFont font, IScreenHost host, JournalLog journal) : IScreen
{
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
            Page();
        return null;
    }

    public void Hover(int x, int y)
    {
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Journal) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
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
        Chrome.Text(f, font, 11, 1, "(READ THEM IN THE PRINTED", Chrome.Grey);
        Chrome.Text(f, font, 11, 2, " JOURNAL BY NUMBER)", Chrome.Grey);
        Chrome.Text(f, font, 2, 3, "NO.       AREA X,Y    WHEN", Chrome.Grey);
        if (Count == 0)
            Chrome.Text(f, font, 2, FirstRow, journal.Recording ? "NO ENTRIES YET." : "NO ENTRIES (THE OPTION IS OFF).", Chrome.Grey);
        for (int l = 0; l < PageRows && _top + l < Count; l++)
            Chrome.Text(f, font, 2, FirstRow + l, Row(journal.Entries[_top + l]), Chrome.Cyan);
        if (Scrolls)
            Chrome.Text(f, font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + PageRows, Count)} OF {Count})", Chrome.Grey);
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.MenuUp, InputDevice.Gamepad)}/DOWN SCROLL  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "RIGHT CLICK: BACK",
            _ => $"UP/DOWN SCROLL  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, font, 2, HelpRow, help.Length > 37 ? help[..37] : help, Chrome.Grey);
    }
}

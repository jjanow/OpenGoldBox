using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Screens;

/// <summary>
/// s176 lane W3 (docs/re/pod-explore.md section 6a): the PoD screens that need more than a word answered.
/// <list type="bullet">
/// <item>The key menu (<see cref="PodKeyMenuRequest"/>: Modify, the icon editor): PoD's menu <c>tpov_0108:1009</c>
/// (<see cref="PodMenu"/>) with Up / Down / Home handed back as extended keys and Escape as 0x1B.</item>
/// <item>Raw keys (<see cref="PodRawKeyRequest"/>: Modify's name): printable keys, Backspace, Return, Escape, and Up /
/// Down / Left / Right / Delete / Home as (0, scan).</item>
/// <item>The vertical lists (every vertical <see cref="ChoiceRequest"/>): PoD's list <c>tpov_0108:1d45</c>
/// (<see cref="PodListWindow"/>, lane M3); a last row reading Exit becomes the widget's own Exit word. The window and
/// word are the caller's when it sets them (<see cref="PodClientPlayer.SetListWindow"/>: the take list
/// <c>tpov_004f:0d89</c>, s185); else the text window (columns 1–38, rows 17–22) and "Select" (the other callers'
/// rectangles not passed yet [?]).</item>
/// <item>The full-screen page (<see cref="PodClientPlayer.PageDraws"/>: the View page, Modify).</item>
/// </list>
/// </summary>
public sealed partial class PodExploreScreen
{
    private PodMenu? _keyMenu;
    private PlayerRequest? _keyMenuFor;
    private PodListWindow? _list;
    private PlayerRequest? _listFor;
    private bool _listExit;
    private PodListWindowSpec? _listWindow;

    /// <summary>The last request asked (other than a pause) was a vertical list: a bottom line keeps its window up.</summary>
    private bool _listLast;

    /// <summary>The list window as its last answer left it (the lit row), drawn under a bottom line.</summary>
    private PodListWindow? _listAnswered;

    /// <summary><see cref="PodClientPlayer.TextWrites"/> when the list was answered.</summary>
    private int _listAnsweredWrites;

    /// <summary>The window the lists use (columns, rows).</summary>
    private const int ListLeft = 1, ListRight = 38;

    private PodMenu KeyMenuFor(PodKeyMenuRequest r)
    {
        if (_keyMenu is null || !ReferenceEquals(_keyMenuFor, r))
        {
            _keyMenuFor = r;
            _menuState.ShowFirst((byte)Math.Max(0, r.Items.Count - 1));
            if (_player.TakeMenuLit() is { } lit)
                _menuState.Lit = lit;
            _keyMenu = new PodMenu(_menuState, r.Prompt ?? "", string.Join(' ', r.Items), false);
        }
        return _keyMenu;
    }

    /// <summary>The key menu, the raw keys and the lists; true when the request was one of them.</summary>
    private bool UpdateKeys(PlayerRequest pending, ActionInput input)
    {
        switch (pending)
        {
            case PodKeyMenuRequest r:
            {
                if (r.Members && (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.NextMember)))
                {
                    // the Client's member keys (Home / End, the pad's triggers) as Up / Down to tpov_00aa:2f7b
                    _keyMenu = null;
                    _player.MenuAnswered(_menuState.Lit);
                    _runner.Answer((input.Pressed(GameAction.NextMember) ? 0x50 : 0x48, true));
                    return true;
                }
                var menu = KeyMenuFor(r);
                if (input.Pressed(GameAction.MenuLeft)) menu.Key(0, 0x4B);
                else if (input.Pressed(GameAction.MenuRight)) menu.Key(0, 0x4D);
                else if (input.Pressed(GameAction.MenuUp)) menu.Key(0, 0x48);
                else if (input.Pressed(GameAction.MenuDown)) menu.Key(0, 0x50);
                else if (input.Pressed(GameAction.Confirm)) menu.Key(0x0D);
                else if (input.Pressed(GameAction.Cancel)) menu.Key(0x1B);
                else if (input.NewInput is (InputDevice.Keyboard, "Home")) menu.Key(0, 0x47);
                else if (input.NewInput is (InputDevice.Keyboard, var name) && name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
                    menu.Key((byte)char.ToUpperInvariant(name[0]));
                if (!menu.Done)
                    return true;
                _keyMenu = null;
                // (int, bool): PodClientPlayer.KeyMenu takes only a ValueTuple<int, bool>; a (byte, bool) read as Escape (s184)
                _player.MenuAnswered(_menuState.Lit);
                _runner.Answer(((int)(menu.Answer ?? 0xFF), _menuState.Extended));
                return true;
            }
            case PodAmountRequest amount when _amountKeys.Count > 0 || input.LastDevice == InputDevice.Gamepad && PadAmount(amount.Input, input):
                // the pad's amount (the Client's own mapping, s186): its keys typed one per request
                _runner.Answer(_amountKeys.Dequeue());
                return true;
            case PodRawKeyRequest or PodAmountRequest:
            {
                (byte, byte)? key = null;
                if (input.Pressed(GameAction.MenuUp)) key = (0, 0x48);
                else if (input.Pressed(GameAction.MenuDown)) key = (0, 0x50);
                else if (input.Pressed(GameAction.Confirm)) key = (0x0D, 0);
                else if (input.Pressed(GameAction.Cancel)) key = (0x1B, 0);
                else if (input.NewInput is (InputDevice.Keyboard, var name))
                    key = name switch
                    {
                        "Back" => (0x08, 0),
                        "Delete" => (0, 0x53),
                        "Home" => (0, 0x47),
                        "Left" => (0, 0x4B),
                        "Right" => (0, 0x4D),
                        _ => DosKeys.Printable(name, input.NewShifted) is { } ch && ch < 0x80 ? ((byte)ch, (byte)0) : null,
                    };
                if (key is { } k)
                    _runner.Answer(k);
                return true;
            }
            case ChoiceRequest { Vertical: true } c when c.Items.Count > 0:
                UpdateList(c, input);
                return true;
        }
        return false;
    }

    private readonly Queue<(byte, byte)> _amountKeys = new();

    /// <summary>
    /// The amount question (<see cref="PodAmountInput"/>, PoD <c>tpov_00b5:019b</c>) takes digits, Backspace, Return and
    /// Escape only; a pad has no digits, so the Client maps its directions onto those keys (our input mapping, not the
    /// program's): Up / Down the amount one more / less (the digits typed again), Right one more digit 0 (×10), Left
    /// Backspace. Return / Escape stay Confirm / Cancel. True when a direction queued keys.
    /// </summary>
    private bool PadAmount(PodAmountInput q, ActionInput input)
    {
        string? next = null;
        if (input.Pressed(GameAction.MenuUp))
            next = (PodAmountInput.Val(q.Digits) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        else if (input.Pressed(GameAction.MenuDown))
            next = PodAmountInput.Val(q.Digits) is > 1 and var v ? (v - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        else if (input.Pressed(GameAction.MenuRight))
            next = q.Digits.Length > 0 ? q.Digits + "0" : null;
        else if (input.Pressed(GameAction.MenuLeft))
        {
            if (q.Digits.Length > 0)
                _amountKeys.Enqueue((0x08, 0));
            return _amountKeys.Count > 0;
        }
        if (next is null)
            return false;
        for (int k = 0; k < q.Digits.Length; k++)
            _amountKeys.Enqueue((0x08, 0));
        foreach (char ch in next)
            _amountKeys.Enqueue(((byte)ch, 0));
        return _amountKeys.Count > 0;
    }

    private PodListWindow ListFor(ChoiceRequest c)
    {
        if (_list is null || !ReferenceEquals(_listFor, c))
        {
            // the same request again (a key that answered nothing, Escape on a list with no Exit): its window and words
            // stay (s186 lane R2: the start menu fell back to the text window and "Select" after an Escape)
            bool again = ReferenceEquals(_listFor, c);
            _listFor = c;
            int n = c.Items.Count;
            _listExit = n > 1 && c.Items[n - 1].Trim().Equals("Exit", StringComparison.OrdinalIgnoreCase);
            var rows = c.Items.Take(_listExit ? n - 1 : n).Select(i => new PodListEntry(i)).ToList();
            var w = _listWindow = again ? _listWindow : _player.TakeListWindow();
            byte last = 0;
            if (w?.Shown is { } shown)
            {
                // the caller's word table (tpov_0108:00ab, e.g. the Items page tpov_00aa:1067's entries), last word given
                Array.Fill(_menuState.Table, (byte)0xFF);
                byte count = 0;
                foreach (int word in shown)
                    _menuState.Show(ref count, (byte)word);
                last = w.Last;
            }
            else
                _menuState.ShowFirst(0);
            if (_player.TakeMenuLit() is { } lit)
                _menuState.Lit = lit;
            _list = w is { } s
                ? new PodListWindow(_menuState, c.Prompt ?? "", s.Word, s.Left, s.Top, s.Right, s.Bottom,
                    rows, _listExit, last, Math.Clamp(c.Selected, 0, rows.Count - 1), true)
                : new PodListWindow(_menuState, c.Prompt ?? "", "Select", ListLeft, TextRow, ListRight, PromptRow - 1,
                    rows, _listExit, 0, Math.Clamp(c.Selected, 0, rows.Count - 1), true);
        }
        return _list;
    }

    /// <summary>
    /// A click while a vertical list is up (s185 lane H): on a row of the list's window (the caller's, else the text
    /// window) the list steps down to that row, then Confirm takes it; on a word of its menu line (Select, Next, Prev,
    /// Exit) the word is lit, then Confirm answers it. Before, a row click took the lit row and the words did nothing.
    /// </summary>
    private GameAction? ListClick(ChoiceRequest c, int col, int row)
    {
        var l = ListFor(c);
        if (row == MenuRow)
        {
            if (l.Menu is not { TwoRows: false } m)
                return null;
            int x = m.PromptText.Length - 1; // Entry positions are 1-based in the shown words, after the prompt
            for (int i = 1; i <= m.Count; i++)
            {
                var (first, last) = m.Entry(i);
                if (col >= x + first && col <= x + last)
                {
                    _menuState.Lit = (byte)i;
                    return GameAction.Confirm;
                }
            }
            return null;
        }
        var (left, top, right, bottom) = _listWindow is { } w
            ? (w.Left, w.Top, w.Right, w.Bottom)
            : (ListLeft, TextRow, ListRight, PromptRow - 1);
        if (row < top || row > bottom || col < left || col > right)
            return null;
        int target = _menuState.Top + row - top;
        if (target >= c.Items.Count - (_listExit ? 1 : 0))
            return null;
        // tpov_0108:1c80 steps (wrapping inside the window, past labels): at most a window's rows to reach it
        for (int i = 0; i <= bottom - top && l.Index != target && l.Answer is null; i++)
            l.Key(0, 0x50);
        _selected = l.Index;
        if (l.Index != target || _listWindow?.Shown is not null)
            return null; // with the caller's words (the Items page) the row is only lit: a word answers for it
        _menuState.Lit = 1; // Select: Return takes the row (a word lit before, Next / Prev / Exit, would answer instead)
        return GameAction.Confirm;
    }

    private void UpdateList(ChoiceRequest c, ActionInput input)
    {
        var l = ListFor(c);
        if (input.Pressed(GameAction.MenuUp)) l.Key(0, 0x48);
        else if (input.Pressed(GameAction.MenuDown)) l.Key(0, 0x50);
        else if (input.Pressed(GameAction.MenuLeft)) l.Key(0, 0x4B);
        else if (input.Pressed(GameAction.MenuRight)) l.Key(0, 0x4D);
        else if (input.Pressed(GameAction.Confirm)) l.Key(0x0D);
        else if (input.Pressed(GameAction.Cancel)) l.Key(0x1B);
        else if (input.NewInput is (InputDevice.Keyboard, "PageDown")) l.Key(0, 0x51);
        else if (input.NewInput is (InputDevice.Keyboard, "PageUp")) l.Key(0, 0x49);
        else if (input.NewInput is (InputDevice.Keyboard, var name) && name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
            l.Key((byte)char.ToUpperInvariant(name[0]));
        _selected = l.Index;
        if (l.Answer is null)
            return;
        _listAnswered = l;
        _listAnsweredWrites = _player.TextWrites;
        _list = null;
        if (_listWindow?.Shown is not null)
        {
            // PodClientPlayer.ListKeys: the word's key (0x1B for Escape and Exit) and the row (-1: none)
            _player.MenuAnswered(_menuState.Lit);
            _runner.Answer(((int)l.Answer.Value, l.Result ?? -1));
            return;
        }
        if (l.Result is int r && r < c.Items.Count)
            _runner.Answer(r);
        else if (_listExit)
            _runner.Answer(c.Items.Count - 1);
        else if (c.CancelIndex is { } ci)
            _runner.Answer(ci);
        // else: the list again next frame
    }

    /// <summary>Cells of a PoD screen model drawn on the frame, rows <paramref name="fromRow"/>..<paramref name="toRow"/>.</summary>
    private void DrawCells(IndexedFrame frame, PodScreen screen, int fromRow, int toRow)
    {
        for (int row = fromRow; row <= toRow; row++)
            for (int col = 0; col < PodScreen.Columns; col++)
            {
                var cell = screen[col, row];
                if (cell.Paper != 0)
                    frame.FillRect(col * 8, row * 8, 8, 8, cell.Paper);
                if (cell.Glyph != 0x20)
                    Chrome.Text(frame, _font, col, row, cell.Char.ToString(), cell.Ink);
            }
    }

    /// <summary>
    /// A list whose caller drew PoD <c>root:14f4</c> first (the take list): the screen above row 23 cleared, the outer frame,
    /// the list in its window and its menu line, nothing else; true when shown.
    /// </summary>
    private bool DrawScreenList(IndexedFrame frame)
    {
        if (_runner.Pending is not ChoiceRequest { Vertical: true } c || c.Items.Count == 0)
            return false;
        var list = ListFor(c);
        if (_listWindow is not { OuterFrame: true })
            return false;
        frame.Clear(0);
        if (M.GameMode == 0)
            _listLast = true; // the start menu's list: its questions keep it drawn under them (DrawList)
        PodClientWiring.View?.DrawOuterFrame(frame);
        if (M.GameMode == 0 && M.Party?.Current is not null)
            DrawParty(frame); // the start menu tpov_0075:011f: with a current character, the list tpov_00ec:07c0 after root:14f4(1)
        var screen = new PodScreen();
        screen.Apply(list.Draws);
        DrawCells(frame, screen, 0, MenuRow);
        return true;
    }

    /// <summary>The list window and its menu line; true when a vertical list is shown.</summary>
    private bool DrawList(IndexedFrame frame)
    {
        ChoiceRequest c;
        bool under = false;
        if (_runner.Pending is ChoiceRequest { Vertical: true } asked && asked.Items.Count > 0)
        {
            c = asked;
            _listLast = true;
        }
        else
        {
            // the start menu's questions (tpov_0075:05cf / :05f3, tpov_0108:2254 on row 24): the program leaves the list
            // it answered on the screen under them (DOSBox-X s187: "Quit to DOS Yes No" under the five rows)
            bool question = M.GameMode == 0 && _runner.Pending is PodKeyMenuRequest && _listLast && _player.PageDraws.Count == 0
                && _player.TextWrites == _listAnsweredWrites; // nothing printed or cleared since (Add clears its window)
            if (!question && _runner.Pending is not (null or DelayRequest))
                _listLast = false;
            // PoD tpov_00ec:1aac / root:54b0 over a list (the Items page's "Must be readied", Ready's refusals, the
            // training hall's): the program draws the line on row 24 and leaves the list's window up under it (s186
            // lane U: the Client blanked the list for the line's delay)
            if (!_listLast || (_player.BottomLineShown is null && !question) || _listFor is not ChoiceRequest last
                || _listWindow is null || _listAnswered is null)
                return false;
            c = last;
            under = true;
        }
        var screen = new PodScreen();
        screen.Apply((under ? _listAnswered! : ListFor(c)).Draws); // under the line: the list as it was answered
        if (_listWindow is { } w)
        {
            // the caller's window (tpov_0108:1726 clears it) and the menu rows
            frame.FillRect(8 * w.Left, 8 * w.Top, 8 * (w.Right - w.Left + 1), 8 * (w.Bottom - w.Top + 1), 0);
            frame.FillRect(0, 8 * MenuRow, 320, 8, 0); // the menu row (row 23 is the frame's)
            DrawCells(frame, screen, w.Top, under ? MenuRow - 1 : MenuRow);
            if (under && _player.BottomLineShown is { } bottom)
                DrawSteps(frame, [new(0, MenuRow, 0, null, 0x27, MenuRow), new(0, MenuRow, bottom.Ink, Cut(bottom.Text, 40))]);
            return true;
        }
        frame.FillRect(0, 8 * TextRow, 320, 8 * (MenuRow - TextRow + 1), 0);
        DrawCells(frame, screen, TextRow, MenuRow);
        return true;
    }

    /// <summary>The key menu's bottom rows; true when one is shown.</summary>
    private bool DrawKeyMenu(IndexedFrame frame)
    {
        if (_runner.Pending is not PodKeyMenuRequest r || r.Items.Count == 0)
            return false;
        var screen = new PodScreen();
        screen.Apply(KeyMenuFor(r).Draws);
        DrawCells(frame, screen, 0x17, 0x18);
        return true;
    }

    /// <summary>The full-screen page (PoD's character page) when one is up; true when drawn.</summary>
    private bool DrawPage(IndexedFrame frame)
    {
        var page = _player.PageDraws;
        if (page.Count == 0)
            return false;
        frame.Clear(0);
        DrawSteps(frame, page);
        return true;
    }

    /// <summary>PoD drawing steps (<see cref="PodCharacterPage.Draw"/>) on the frame: texts on black, cleared
    /// rectangles, the whole-screen clear, the outer frame.</summary>
    private void DrawSteps(IndexedFrame frame, IEnumerable<PodCharacterPage.Draw> steps)
    {
        foreach (var d in steps)
        {
            if (d.Clear)
                frame.Clear(0);
            else if (d.Frame)
                PodClientWiring.View?.DrawOuterFrame(frame);
            else if (d.Text is null)
                frame.FillRect(d.Col * 8, d.Row * 8, (d.Col2 - d.Col + 1) * 8, (d.Row2 - d.Row + 1) * 8, 0);
            else
            {
                frame.FillRect(d.Col * 8, d.Row * 8, d.Text.Length * 8, 8, 0);
                Chrome.Text(frame, _font, d.Col, d.Row, Cut(d.Text, Math.Max(0, 40 - d.Col)), (byte)d.Colour);
            }
        }
    }
}

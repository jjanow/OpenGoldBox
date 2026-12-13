using System.Text;

namespace GoldBox.Core.Game;

/// <summary>One node of a PoD list (PoD <c>tpov_0108:22b0</c>'s 0x2E-byte records): the text at +0 (a Pascal string)
/// and the label byte +0x29 (a label row: drawn in DS:AB37, never lit).</summary>
public sealed record PodListEntry(byte[] Text, bool Label)
{
    public PodListEntry(string text, bool label = false) : this(Encoding.Latin1.GetBytes(text), label)
    {
    }
}

/// <summary>
/// PoD's vertical list <c>tpov_0108:1d45</c>(prompt, words, left, top, right, bottom, list, exit, last, redraw, index,
/// result) as a screen model (docs/re/pod-start-menu.md section 9), with its rows PoD <c>tpov_0108:1726</c> (the
/// window cleared, each row's text in DS:AB37 for a label else DS:AB36, the rest of the row filled with spaces),
/// <c>:192d</c> / <c>:19cb</c> (the row lit: its text without leading and trailing spaces, ink 0 on DS:AB38; unlit: ink
/// DS:AB36, labels too), <c>:0000</c> (node k), <c>:0067</c> (the length), <c>:1693</c> (its result unused),
/// <c>:189b</c> / <c>:18e7</c> (first and last non-space), <c>:1ac4</c> (past label and empty rows, wrapping inside
/// the window), <c>:1c80</c> (a row up / down, wrapping inside the window), <c>:1be8</c> (a page) and <c>:1cfe</c>
/// (the pick). The menu line is <see cref="PodMenu"/> (<c>tpov_0108:1009</c> with the keypad) on the caller's words
/// plus " Next" (rows below), " Prev" (rows above the first non-label) and " Exit" (the flag), added to the word table
/// after the caller's words (<c>last</c> + 1 on). Up / Down step, PgUp / PgDn and Prev / Next page, keypad '+' (0x4E)
/// pages down, Escape (and Exit, extended 0x45 and 0) answers 0x1B with no result; a word answers with the node under
/// the lit row. DS:AAE3 (the top) and DS:AAE5 persist between calls. Confirmed whole under emulation
/// (<c>tools/scripts/pod_menu_widgets_oracle.py</c>, <c>PodMenuWidgetTests</c>).
/// Routines (each PoD): PoD <c>tpov_0108:1d45</c> the list; PoD <c>tpov_0108:0000</c> node k; PoD <c>tpov_0108:0067</c> the
/// length; PoD <c>tpov_0108:1693</c> the last label at or above k (its result unused); PoD <c>tpov_0108:1726</c> the rows;
/// PoD <c>tpov_0108:189b</c> the first non-space; PoD <c>tpov_0108:18e7</c> the last non-space; PoD <c>tpov_0108:192d</c>
/// the row lit; PoD <c>tpov_0108:19cb</c> the row unlit; PoD <c>tpov_0108:1ac4</c> past labels; PoD <c>tpov_0108:1be8</c>
/// a page; PoD <c>tpov_0108:1c80</c> a row; PoD <c>tpov_0108:1cfe</c> the pick.
/// </summary>
public sealed class PodListWindow
{
    private readonly PodMenuState s;
    private readonly byte[] prompt;
    private readonly byte[] words;
    private readonly int left, top, right, bottom, rows, width, labels;
    private readonly IReadOnlyList<PodListEntry> list;
    private readonly bool exit;
    private readonly byte last;
    private readonly int shownCount;
    private byte? nextAt, prevAt, exitAt;
    private bool nextAdded, prevAdded;

    public List<PodDraw> Draws { get; } = [];
    public PodMenu? Menu { get; private set; }
    public int Index { get; private set; }
    public bool Redraw { get; private set; }
    public byte? Answer { get; private set; }
    /// <summary>The picked node's position in the list (null: none).</summary>
    public int? Result { get; private set; }
    /// <summary>The row table DS:AAED (row of each shown node, 1-based; 0xFF none) for the mouse.</summary>
    public byte[] Rows { get; } = Enumerable.Repeat((byte)0xFF, 26).ToArray();
    /// <summary>Set when a lit row's node is missing (the program reads through a nil pointer).</summary>
    public bool NilRow { get; private set; }

    public PodListWindow(PodMenuState state, string prompt, string words, int left, int top, int right, int bottom,
        IReadOnlyList<PodListEntry> list, bool exit, byte last, int index, bool redraw)
    {
        s = state;
        var p = Encoding.Latin1.GetBytes(prompt);
        this.prompt = p.Length > 40 ? p[..40] : p;
        this.words = Encoding.Latin1.GetBytes(words);
        this.list = list;
        this.exit = exit;
        this.last = last;
        this.left = (sbyte)left;
        this.top = (sbyte)top;
        this.right = (sbyte)right;
        this.bottom = (sbyte)bottom;
        Index = index;
        Redraw = redraw;
        if (list.Count == 0)
        {
            Index = 0;
            s.ColumnFirst = 0x7F;
            s.ColumnLast = 0x80;
            Answer = 0;
            return;
        }
        s.ColumnFirst = (byte)left;
        s.ColumnLast = (byte)right;
        width = (byte)(this.right - this.left + 1);
        rows = this.bottom - this.top + 1;
        while (labels < list.Count && list[labels].Label)
            labels++;
        if (list.Count <= rows)
            s.Top = 0;
        if (s.Top > Index)
        {
            s.Top = Index;
            Redraw = true;
        }
        if (s.Top > list.Count)
        {
            s.Top = 0;
            Redraw = true;
        }
        Index++;
        Step(false);
        if (Redraw)
            DrawRows(s.Top);
        Redraw = false;
        if (last != 0xFF)
            for (int j = 0; j < 20; j++)
                if (s.Table[2 * j] != 0xFF)
                    shownCount++;
        Open();
    }

    /// <summary>PoD <c>tpov_0108:0000</c>: node k (0-based) or null.</summary>
    private PodListEntry? Node(int k) => k >= 0 && k < list.Count ? list[k] : null;

    private void Open()
    {
        s.Clicked = false;
        Lit(Index, true);
        var w = new List<byte>(words);
        nextAdded = prevAdded = false;
        byte count = (byte)shownCount;
        byte word = (byte)((sbyte)last + 1);
        if (list.Count - rows > s.Top)
        {
            w.AddRange(" Next"u8.ToArray());
            nextAt = word;
            s.Show(ref count, word++);
            nextAdded = true;
        }
        if (s.Top > labels)
        {
            w.AddRange(" Prev"u8.ToArray());
            prevAt = word;
            s.Show(ref count, word++);
            prevAdded = true;
        }
        if (exit)
        {
            w.AddRange(" Exit"u8.ToArray());
            exitAt = word;
            s.Show(ref count, word++);
        }
        Menu = new PodMenu(s, prompt, [.. w], true, Draws);
    }

    public void Key(byte ascii, byte scan = 0)
    {
        if (Answer is not null || Menu is null)
            return;
        Menu.Key(ascii, scan);
        if (Menu.Answer is byte a)
            Answered(a);
    }

    private void Answered(byte r)
    {
        byte k = r;
        if (!s.Extended && r > shownCount - 1)
        {
            s.Extended = true;
            if (r == nextAt && nextAdded)
                k = 0x51;
            else if (r == prevAt && prevAdded)
                k = 0x49;
            else if (r == exitAt)
                k = 0x1B;
            else
                s.Extended = false;
        }
        Lit(Index, false);
        if (s.Extended)
        {
            switch (k)
            {
                case 0x48: Step(false); break;
                case 0x50: Step(true); break;
                case 0x49: if (prevAdded) Page(false); break;
                case 0x51: if (nextAdded) Page(true); break;
                case 0x4E: Page(true); break;
                case 0x1B or 0x45 or 0:
                    Result = null;
                    Answer = 0x1B;
                    s.ColumnFirst = 0x7F;
                    s.ColumnLast = 0x80;
                    return;
            }
            Open();
            return;
        }
        // tpov_0108:1cfe (the mouse off): the node under the lit row
        Result = Node(Index) is null ? null : Index;
        Answer = r;
        s.ColumnFirst = 0x7F;
        s.ColumnLast = 0x80;
    }

    /// <summary>PoD <c>tpov_0108:1c80</c>(down): a row down / up, wrapping inside the window, then past labels.</summary>
    private void Step(bool down)
    {
        if (down)
        {
            Index++;
            if (s.Top + rows - 1 < Index)
                Index = s.Top;
        }
        else
        {
            Index--;
            if (Index < s.Top)
                Index = s.Top + rows - 1;
        }
        Skip(down);
    }

    /// <summary>PoD <c>tpov_0108:1ac4</c>(down): past empty and label rows, at most a window's rows.</summary>
    private void Skip(bool down)
    {
        for (int i = 0; i < rows && (Node(Index) is not { } n || n.Label); i++)
        {
            if (down)
            {
                Index++;
                if (s.Top + rows - 1 < Index)
                    Index = s.Top;
            }
            else
            {
                Index--;
                if (Index < s.Top)
                    Index = s.Top + rows - 1;
            }
        }
    }

    /// <summary>PoD <c>tpov_0108:1be8</c>(down): a page down / up (the top kept within 0 .. length − rows), the index
    /// at the same row, past labels, the rows redrawn.</summary>
    private void Page(bool down)
    {
        int off = Index - s.Top;
        if (down)
        {
            s.Top += rows;
            if (list.Count - rows < s.Top)
                s.Top = list.Count - rows;
        }
        else
        {
            s.Top -= rows;
            if (s.Top < 0)
                s.Top = 0;
        }
        Index = s.Top + off;
        Skip(down);
        DrawRows(s.Top);
    }

    /// <summary>PoD <c>tpov_0108:1726</c>(first): the window cleared and its rows from node <paramref name="first"/>.</summary>
    private void DrawRows(int first)
    {
        Array.Fill(Rows, (byte)0xFF, 1, 25);
        Draws.Add(new PodDraw("clear", [(byte)left, (byte)top, (byte)right, (byte)bottom]));
        int row = top, c = 1;
        for (var k = first; Node(k) is { } n && row <= bottom; k++, row++, c++)
        {
            if (c < Rows.Length)
                Rows[c] = (byte)row;
            int len = n.Text.Length;
            Draws.Add(new PodDraw("text", [(byte)left, (byte)row, n.Label ? s.Prompt : s.Words, 0],
                Encoding.Latin1.GetString(n.Text)));
            if (len < width)
                Draws.Add(new PodDraw("glyph", [(byte)(left + len), (byte)row, 0, 0, (byte)(width - len), 0x20, 1]));
        }
    }

    /// <summary>PoD <c>tpov_0108:192d</c> (lit) / <c>:19cb</c> (unlit): row k's text from its first to its last
    /// non-space character (<c>:189b</c>, <c>:18e7</c>).</summary>
    private void Lit(int k, bool lit)
    {
        if (Node(k) is not { } n)
        {
            NilRow = true;
            return;
        }
        var t = n.Text.Length > 40 ? n.Text[..40] : n.Text;
        int len = t.Length, first = 1, lastNs = len;
        while (first < len && t[first - 1] == ' ')
            first++;
        while (lastNs > 1 && t[lastNs - 1] == ' ')
            lastNs--;
        int count = (byte)(lastNs - first + 1);
        string text = Copy(t, first, count);
        int row = (byte)(k - s.Top + top);
        Draws.Add(new PodDraw("text", lit ? [(byte)(left + first - 1), (byte)row, 0, s.Bright]
            : [(byte)(left + first - 1), (byte)row, s.Words, 0], text));
    }

    /// <summary>Turbo Pascal's Copy(s, index, count).</summary>
    private static string Copy(byte[] t, int index, int count)
    {
        if (index > t.Length || count <= 0)
            return "";
        count = Math.Min(count, t.Length - index + 1);
        return Encoding.Latin1.GetString(t, index - 1, count);
    }
}

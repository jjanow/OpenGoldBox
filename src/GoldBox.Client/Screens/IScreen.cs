using GoldBox.Client.Input;
using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>One screen of the Client. Screens read actions only (never keys or buttons) and draw into the 320×200 frame.</summary>
public interface IScreen
{
    /// <summary>The action a mouse click on this screen stands for, or null.</summary>
    GameAction? MapClick(ScreenClick click);

    /// <summary>Called when the mouse points at a frame pixel (menus highlight what is under it).</summary>
    void Hover(int x, int y) { }

    void Update(ActionInput input);

    void Draw(IndexedFrame frame, ActionInput input);
}

/// <summary>What screens may ask of the game: open and close screens, quit.</summary>
public interface IScreenHost
{
    void Push(IScreen screen);
    void Pop();
    /// <summary>Closes every screen and opens <paramref name="screen"/> (a game ends: the party menu, another game).</summary>
    void Replace(IScreen screen)
    {
        Pop();
        Push(screen);
    }
    void Quit();
    void SaveBindings();
}

/// <summary>Text and frame drawing in the original's 40 × 25 text-cell grid.</summary>
public static class Chrome
{
    public const int Columns = 40, Rows = 25;

    /// <summary>EGA colours the original screens use for text (measured in DOSBox-X: hotkey letter white, rest green).</summary>
    public const byte White = 15, Green = 10, Cyan = 11, Yellow = 14, Red = 4, LightRed = 12, Grey = 7;

    public static void Text(IndexedFrame f, TextFont font, int col, int row, string text, byte colour) =>
        font.Draw(f, col * 8, row * 8, text, colour);

    /// <summary>
    /// A text window's draws on rows <paramref name="top"/>–<paramref name="bottom"/> (<see cref="Play.TextWindow.Runs"/>) in the
    /// order they were made, the printed ones as one running text (<see cref="TextProse"/>); <paramref name="special"/> draws a cell itself (PROTECT's runes) and says so.
    /// </summary>
    public static void TextRuns(IndexedFrame f, TextFont font, Play.TextWindow window, int top, int bottom,
        Func<int, int, char, bool>? special = null)
    {
        var prose = f.Text is null ? null : new TextProse(window.FirstColumn, window.PrintRight, window.StartsMidSentence, window.Wrapped, window.Rest);
        foreach (var run in window.Runs(top, bottom))
        {
            if (f.Text is { } layer)
                layer.Prose = run.Whole ? null : prose;
            if (run.Text.Length == 1 && special?.Invoke(run.Column, run.Row, run.Text[0]) == true)
            {
                f.Text?.NoteSign();
                continue;
            }
            Text(f, font, run.Column, run.Row, run.Text, run.Colour);
        }
        if (f.Text is { } done)
            done.Prose = null;
    }

    /// <summary>The menu routine's prompt on the bottom row.</summary>
    public static void MenuPrompt(IndexedFrame f, TextFont font, int col, int row, string text, byte colour) =>
        font.Draw(f, col * 8, row * 8, text, colour);

    /// <summary>
    /// A lit entry: a party member's name in <paramref name="colour"/>, or a list row (<paramref name="listRow"/>) as a bar of
    /// that colour with the text dark on it.
    /// </summary>
    public static void Lit(IndexedFrame f, TextFont font, int col, int row, string text, byte colour, bool listRow)
    {
        // Curse's list window lit row (tpov_0104:0a65 → root:5029(text, lit colour, 0): colour 0 on the lit colour, where
        // the unlit row :0b07 passes 0, colour), from the row's first to its last non-space character (:09d3 / :0a1f).
        if (listRow && text.Length > 0)
        {
            var (start, length) = CurseLitSpan(text);
            if (length > 0)
                font.Draw(f, (col + start) * 8, row * 8, text.Substring(start, length), 0, colour);
        }
        else
            Text(f, font, col, row, text, colour);
    }

    /// <summary>
    /// Curse's list window lit span (<c>tpov_0104:0a65</c>): <c>:09d3</c> the first non-space position (1-based; it stops
    /// at the length n), <c>:0a1f</c> the last (it stops at 1), then <c>Copy(row, first, last − first + 1)</c> with the
    /// count a byte, zero-extended into Copy (<c>:0af4</c>). So a row with text lights from its first to its last character; a row of spaces only lights one
    /// space at column n (n = 1, or n ≥ 3 where the count wraps to a large byte and Copy keeps the last character), and
    /// nothing when n = 2 (count 0). DOSBox-X s131: the camp Display's " " head entry is one white cell at (1, 4).
    /// Returns the 0-based start and the length.
    /// </summary>
    internal static (int Start, int Length) CurseLitSpan(string text)
    {
        int n = text.Length, first = 1, last = n;
        while (first < n && text[first - 1] == ' ')
            first++;
        while (last > 1 && text[last - 1] == ' ')
            last--;
        int count = (byte)(last - first + 1);
        return (first - 1, Math.Min(count, Math.Max(0, n - first + 1)));
    }

    /// <summary>Blank <paramref name="cells"/> cells from (col, row).</summary>
    public static void Clear(IndexedFrame f, int col, int row, int cells)
    {
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < cells * 8; x++)
                f[col * 8 + x, row * 8 + y] = 0;
    }

    /// <summary>Right-aligned text ending at column <paramref name="endCol"/> (inclusive).</summary>
    public static void TextRight(IndexedFrame f, TextFont font, int endCol, int row, string text, byte colour) =>
        font.Draw(f, (endCol - text.Length + 1) * 8, row * 8, text, colour, right: true);

    /// <summary>
    /// Curse's lit entry (<c>tpov_0104:01e9</c>) over a drawn menu line: the cells from entry <paramref name="selected"/>'s
    /// hotkey (<c>Cap</c>) to two cells before the next entry's (the gap and the next word's letters before its hotkey
    /// included), the last entry to its word's end, in colour 0 on <paramref name="lit"/>. A lit colour 0 lights nothing.
    /// With a font whose capitals fill their top row (<see cref="TextFont.CapitalsFillTopRow"/>) the lit cells also get
    /// one paper row above (shell presentation, s211). With a text layer the bar is the entry's whole word, to the cell before the next word.
    /// </summary>
    public static void InverseEntry(IndexedFrame f, TextFont font, int row, IReadOnlyList<(int Col, int Cap, string Word)> placed,
        int selected, byte lit)
    {
        if (selected < 0 || selected >= placed.Count || lit == 0)
            return;
        if (f.Text is not null) // whole words under the clear letters: no bar that ends inside the next one
            placed = [.. placed.Select(p => (p.Col, p.Col, p.Word))];
        var line = new char[Columns];
        Array.Fill(line, ' ');
        foreach (var (c, _, w) in placed)
            for (int j = 0; j < w.Length && c + j < Columns; j++)
                line[c + j] = w[j];
        var (col, cap, word) = placed[selected];
        int last = selected + 1 < placed.Count ? placed[selected + 1].Cap - 2 : col + word.Length - 1;
        for (int c = cap; c <= last && c < Columns; c++)
            font.Draw(f, c * 8, row * 8, line[c].ToString(), 0, lit);
        PaperEdge(f, font, row, cap, Math.Min(last, Columns - 1), lit);
    }

    /// <summary>Shell presentation (s211): a font whose capitals fill their top row (Pools of Darkness, the Krynn games) leaves
    /// a lit word without a top edge, so its cells <paramref name="first"/> to <paramref name="last"/> get one paper row above.</summary>
    public static void PaperEdge(IndexedFrame f, TextFont font, int row, int first, int last, byte lit)
    {
        if (row > 0 && font.CapitalsFillTopRow)
            for (int x = first * 8; x <= last * 8 + 7; x++)
                f[x, row * 8 - 1] = lit;
    }

    /// <summary>
    /// The party list (START 0x1307, read s21): "NAME" at <paramref name="col"/> and "AC" / "HP" right-aligned at 34 / 38
    /// on row 2 (white); the members from row 4. The current member's name is white, the others take the name colour of
    /// START 0x23B6 (out of play light red, hostile yellow, else cyan). AC is |0x111 − 60| with "-" first when 0x111 &gt; 60
    /// (START 0x148F), green; HP is 0x11B, yellow below 0x32 else green (START 0x1513, flag 0). Members for which
    /// <paramref name="hide"/> answers true are left out (their rows close up).
    /// </summary>
    public static void PartyList(IndexedFrame f, TextFont font, EclParty? party, int col, int? highlighted = null,
        Func<EclCharacter, bool>? hide = null, Func<EclCharacter, bool>? heldOutOfPlay = null,
        Func<EclCharacter, EclCharacter>? asDrawn = null, int up = 0)
    {
        Text(f, font, col, 2 - up, "NAME", White);
        TextRight(f, font, 34, 2 - up, "AC", White);
        TextRight(f, font, 38, 2 - up, "HP", White);
        if (party is null)
            return;
        for (int i = 0, row = 4 - up; i < party.Members.Count && row < 12 - up; i++)
        {
            var live = party.Members[i];
            if (hide?.Invoke(live) == true)
                continue;
            var m = asDrawn?.Invoke(live) ?? live; // the values the list last drew
            var name = m.Name.Length > 15 ? m.Name[..15] : m.Name;
            bool lit = i == (highlighted ?? party.CurrentIndex);
            byte nameColour = lit ? White : m[CreatureField.InPlay] == 0 || heldOutOfPlay?.Invoke(live) == true ? LightRed : m[CreatureField.Hostile] == 1 ? Yellow : Cyan;
            if (lit)
                Lit(f, font, col, row, TextCase.Name(name), nameColour, listRow: false);
            else
                Text(f, font, col, row, TextCase.Name(name), nameColour);
            TextRight(f, font, 34, row, (60 - m[CreatureField.Ac]).ToString(CultureInfo.InvariantCulture), Green);
            var hp = m.Hp.ToString(CultureInfo.InvariantCulture);
            // Amiga (hunk 13 +0x3DF6–0x3E0A): hit points below the maximum in colour 8, else 10 (pens 24 / 26), not
            // the DOS colours' usual pens.
            TextRight(f, font, 38, row, hp, m.Hp < m.HpMax ? Yellow : Green);
            row++;
        }
    }

    /// <summary>A bar of the shell's frame (<see cref="ShellFrame"/>) across a row, down a column, a box, a joint.</summary>
    public static void HLine(IndexedFrame f, int row, int col0, int col1) => ShellFrame.Across(f, row, col0, col1);

    public static void VLine(IndexedFrame f, int col, int row0, int row1) => ShellFrame.Down(f, col, row0, row1);

    public static void Box(IndexedFrame f, int col0, int row0, int col1, int row1) => ShellFrame.Box(f, col0, row0, col1, row1);

    /// <summary>A block where bars meet.</summary>
    public static void Joint(IndexedFrame f, int col, int row) => ShellFrame.Cell(f, col, row, ShellFrame.Piece.Corner);
}

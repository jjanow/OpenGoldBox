namespace GoldBox.Core.Explore;

/// <summary>
/// Where PoD's text routines put their output (docs/re/pod-art.md section 8): the glyph routine, the two box clears, the
/// page prompt and Delay. <see cref="PodTextScreen"/> draws into a VGA screen; tests record the calls.
/// </summary>
public interface IPodTextOut
{
    /// <summary>PoD <c>root:49cf</c> pushed (column, row, foreground, background, count, character, upper-case flag).</summary>
    void Glyph(int col, int row, byte ch, int count, byte bg, byte fg, bool upper);

    /// <summary>PoD <c>root:56f7(x0, y0, x1, y1)</c>: the box filled with colour 0 (PoD <c>root:5524</c>, no retrace wait).</summary>
    void Clear(int x0, int y0, int x1, int y1);

    /// <summary>PoD <c>root:1637</c> (CLEARBOX): the same fill, after a retrace wait (machine timing).</summary>
    void ClearBox(int x0, int y0, int x1, int y1);

    /// <summary>
    /// PoD <c>root:5715</c>, the page prompt (<see cref="PodText.PagePrompt"/>: the prompt in 0 on 15).
    /// </summary>
    void PagePrompt();

    /// <summary>Turbo Pascal's Delay (PoD <c>root:76ac</c>), in milliseconds.</summary>
    void Delay(int ms);
}

/// <summary>
/// PoD's text drawing in VGA (docs/re/pod-art.md section 8), the program's routines whole:
/// <list type="bullet">
/// <item>the glyph routine PoD <c>root:49cf</c> and its VGA pixel loop PoD <c>root:5996</c> (<see cref="DrawGlyph"/>);</item>
/// <item>the string at a cell PoD <c>root:4b44</c> (<see cref="String"/>);</item>
/// <item>the text-window print PoD <c>root:4c88</c> with its word drawer PoD <c>root:4bd3</c> and space skip PoD <c>root:4c4e</c>
/// (<see cref="Print"/>), the cursor DS:9D92 / DS:9D93;</item>
/// <item>the menu line PoD <c>tpov_0108:025a</c> (<see cref="MenuLine"/>).</item>
/// </list>
/// Checked against the program (<c>tools/scripts/pod_text_oracle.py</c>, PodTextTests) and DOSBox-X (the welcome
/// frames' text window and menu row).
/// </summary>
public sealed class PodText(IPodTextOut output)
{
    /// <summary>The text window PRINT uses (PoD <c>tpov_0040:09e9</c>): columns 1–38, rows 17–22.</summary>
    public const int Left = 1, Top = 17, Right = 38, Bottom = 22;

    /// <summary>PRINT's colour when global byte 0x38 ($0039) is 0 or above 15 (PoD <c>tpov_0040:09e9</c>).</summary>
    public const byte DefaultColour = 10;

    /// <summary>The menu line's colours DS:AB36 (the words) and DS:AB38 (hotkeys, the lit entry's background), as set at start-up.</summary>
    public const byte MenuColour = 10, MenuLitColour = 15;

    public IPodTextOut Output { get; } = output;

    /// <summary>The text cursor: DS:9D92 (column), DS:9D93 (row); bytes, as the program's.</summary>
    public byte Column { get; set; }

    public byte Row { get; set; }

    /// <summary>DS:8815: set by PRINT / PRINTCLR around the print, so each glyph is followed by the typing wait.</summary>
    public bool Typing { get; set; }

    /// <summary>Global byte 0x11 ($0012, the delay factor): the typing wait is 3 × this in milliseconds (PoD <c>root:4c26</c>).</summary>
    public byte Speed { get; set; }

    /// <summary>
    /// The original's hang on a word ending at character 255 (the word drawer's byte counter wraps, as PoR's START
    /// 0x7737; original-bugs.md, fixed for PoR s48). Off: the word ends. On only to compare with the program.
    /// </summary>
    public bool OriginalWordEndHang { get; set; }

    /// <summary>Called where the program's print never returns (a box with x1 &lt; x0 whose last word is one character).</summary>
    public Action? Hang { get; set; }

    /// <summary>PRINT's foreground: global byte 0x38 ($0039), 10 when it is 0 or above 15 (PoD <c>tpov_0040:09e9</c>).</summary>
    public static byte PrintColour(byte globalByte38) => globalByte38 == 0 || globalByte38 > 15 ? DefaultColour : globalByte38;

    /// <summary>The word cut's delimiters, the Pascal set DS:0E04: ! , - . : ; ?</summary>
    public static bool Delimiter(byte c) => c is (byte)'!' or (byte)',' or (byte)'-' or (byte)'.' or (byte)':' or (byte)';' or (byte)'?';

    /// <summary>The menu line's hotkey set CS:023A of PoD <c>tpov_0108</c>: '0'–'9' and 'A'–'Z'.</summary>
    public static bool Hotkey(byte c) => c is >= (byte)'0' and <= (byte)'9' or >= (byte)'A' and <= (byte)'Z';

    /// <summary>The program's text bytes (Latin-1, cut to a string[255]).</summary>
    public static byte[] Bytes(string text)
    {
        var b = System.Text.Encoding.Latin1.GetBytes(text);
        return b.Length > 255 ? b[..255] : b;
    }

    /// <summary>
    /// PoD <c>root:49cf</c> + PoD <c>root:5996</c> (VGA, DS:8834 = 2): nothing when column &gt; 39 or row &gt; 24; the glyph is
    /// the character, or with the flag its upper case (Turbo Pascal's UpCase: a–z only) modulo 64; drawn
    /// <paramref name="count"/> times from the column on (the column, a byte, counting up with no further check). Each
    /// draw writes the 8 × 8 cell at offset (row · 320 + column) · 8 (16-bit) of A000: font bit 7 the left pixel, a set
    /// bit <paramref name="fg"/>, a clear one <paramref name="bg"/> (every pixel written). Offsets past 63,999 are off the
    /// screen. The font is the 8 bytes per glyph at DS:9D86; a glyph past the font's end reads as blank here `[?]`
    /// (the program reads whatever follows the 1,416-byte font in memory).
    /// </summary>
    public static void DrawGlyph(byte[] screen, ReadOnlySpan<byte> font, int col, int row, byte ch, int count, byte bg, byte fg, bool upper)
    {
        if ((byte)col > 0x27 || (byte)row > 0x18)
            return;
        int g = upper ? (ch is >= (byte)'a' and <= (byte)'z' ? ch - 0x20 : ch) % 0x40 : ch;
        int c = (byte)col;
        for (int n = 1; n <= count; n++)
        {
            ushort di = (ushort)(((byte)row * 0x140 + c) * 8);
            for (int y = 0; y < 8; y++)
            {
                int k = g * 8 + y;
                byte bits = k < font.Length ? font[k] : (byte)0;
                for (int x = 0, m = 0x80; x < 8; x++, m >>= 1, di++)
                    if (di < screen.Length)
                        screen[di] = (bits & m) != 0 ? fg : bg;
                di += 0x138;
            }
            c = (c + 1) & 0xFF;
        }
    }

    /// <summary>
    /// PoD <c>root:4b44(column, row, fg, bg, text)</c>: nothing when column &gt; 39 or row &gt; 39; else each character
    /// through the glyph routine (count 1, upper case) from the column on (a byte; the glyph routine drops cells past
    /// column 39). The cursor is not moved.
    /// </summary>
    public void String(int col, int row, byte fg, byte bg, string text) => String(col, row, fg, bg, Bytes(text));

    public void String(int col, int row, byte fg, byte bg, byte[] s)
    {
        if ((byte)col > 0x27 || (byte)row > 0x27)
            return;
        byte c = (byte)col;
        foreach (var ch in s)
            Output.Glyph(c++, (byte)row, ch, 1, bg, fg, true);
    }

    /// <summary>
    /// PoD <c>root:4c88(x0, y0, x1, y1, fg, bg, clear, text)</c> whole (the PoR / Curse text-window print, CHANGED: the
    /// colours are arguments, the background included; y0 is limited to 24):
    /// <list type="number">
    /// <item>x0 &gt; 39, y0 &gt; 24, x1 &gt; 39 or y1 &gt; 39: nothing.</item>
    /// <item>A cursor outside the box goes to (x0, y0); with clear the box is cleared (PoD <c>root:56f7</c>) and the cursor
    /// goes there. An empty text ends here.</item>
    /// <item>Words: leading delimiters, then characters up to a space or a delimiter, then (when it did not stop on a
    /// space) the delimiters that follow. A word whose last cell would pass x1 wraps: column x0, row + 1, spaces
    /// skipped (PoD <c>root:4c4e</c>); past y1 with text left, the cursor goes to (x0, y0), the page prompt runs
    /// (PoD <c>root:5715</c>), the box is cleared and the word drawn. Past y1 with only the last character left, it is
    /// drawn on the row below the box. (A branch at <c>:4e43</c> that would drop a word's trailing space is never
    /// taken: it tests for equality right after a greater-than.)</item>
    /// <item>Each character through the glyph routine (count 1, upper case, fg on bg), then the typing wait
    /// (<see cref="Typing"/>: <see cref="Speed"/> × 3 ms) and column + 1 (PoD <c>root:4bd3</c>).</item>
    /// <item>After the text, a cursor past x1 goes to column x0 of the next row.</item>
    /// </list>
    /// </summary>
    public void Print(int x0, int y0, int x1, int y1, byte fg, byte bg, bool clear, string text) =>
        Print(x0, y0, x1, y1, fg, bg, clear, Bytes(text));

    public void Print(int x0, int y0, int x1, int y1, byte fg, byte bg, bool clear, byte[] s)
    {
        if (x0 > 0x27 || y0 > 0x18 || x1 > 0x27 || y1 > 0x27)
            return;
        if (Column < x0 || Column > x1 || Row < y0 || Row > y1)
        {
            Column = (byte)x0;
            Row = (byte)y0;
        }
        if (clear)
        {
            Output.Clear(x0, y0, x1, y1);
            Column = (byte)x0;
            Row = (byte)y0;
        }
        if (s.Length > 255)
            s = s[..255];
        int len = s.Length;
        if (len == 0)
            return;
        byte S(int i) => i == 0 ? (byte)len : s[i - 1];
        int p = 1;
        bool original = OriginalWordEndHang;
        void Word(int i)
        {
            // root:4bd3: while p <= i (p a byte in the program)
            while (p <= i)
            {
                Output.Glyph(Column, Row, S(p), 1, bg, fg, true);
                if (Typing)
                    Output.Delay(Speed * 3);
                p = original ? (p + 1) & 0xFF : p + 1;
                Column++;
            }
        }
        do
        {
            int i = p;
            while (i < len && Delimiter(S(i)))
                i++;
            while (i < len && !Delimiter(S(i)) && S(i) != ' ')
                i++;
            if (S(i) != ' ')
                while (i + 1 < len && Delimiter(S(i + 1)))
                    i++;
            if (i - p + Column > x1)
            {
                if (p == len && x0 > x1)
                {
                    // The last word, one character, fits no row of a box with x1 < x0: the program counts the row on
                    // for ever and draws nothing.
                    Hang?.Invoke();
                    return;
                }
                Column = (byte)x0;
                Row++;
                while (p < len && S(p) == ' ')
                    p++;
                if (Row > y1 && p < len)
                {
                    Column = (byte)x0;
                    Row = (byte)y0;
                    Output.PagePrompt();
                    Output.Clear(x0, y0, x1, y1);
                    Word(i);
                }
            }
            else
                Word(i);
        }
        while (p <= len);
        if (Column > x1)
        {
            Column = (byte)x0;
            Row++;
        }
    }

    /// <summary>
    /// The menu routine's entry ranges (PoD <c>tpov_0108:0135</c>, nested in the menu routine <c>tpov_0108:1009</c>):
    /// walking the line, the first hotkey ('0'–'9', 'A'–'Z', set CS:0115) starts entry 1; every later hotkey ends the
    /// current entry two characters before it and starts the next; the last entry ends at the line's end (1-based
    /// characters; a line with no hotkey is one entry from 0). An '@' records the entry the second row starts with
    /// (<paramref name="breakEntry"/>); the menu routine puts a line holding '@' on rows 23 and 24, else on row 24
    /// (<c>:1041</c>). At most 20 entries (the frame's table); the program does not check.
    /// </summary>
    public static List<(int First, int Last)> MenuRanges(ReadOnlySpan<byte> line, out int breakEntry)
    {
        var first = new List<int> { 0 };
        var last = new List<int> { 0 };
        breakEntry = 0;
        for (int k = 1; k <= line.Length; k++)
        {
            byte ch = line[k - 1];
            if (Hotkey(ch))
            {
                if (first[^1] == 0)
                    first[^1] = k;
                else
                {
                    last[^1] = (k - 2) & 0xFF;
                    first.Add(k);
                    last.Add(0);
                }
            }
            else if (ch == (byte)'@')
                breakEntry = first.Count;
        }
        last[^1] = line.Length;
        return [.. first.Select((f, i) => (f, last[i]))];
    }

    /// <summary>The row the menu routine starts its line on (<c>tpov_0108:1041</c>): 23 when the line holds '@', else 24.</summary>
    public static int MenuRow(ReadOnlySpan<byte> line) => line.IndexOf((byte)'@') >= 0 ? 23 : 24;

    /// <summary>
    /// PoD <c>root:5715</c>, the page prompt: the key buffer flushed (PoD <c>root:6a11</c>), row 24 blanked (PoD
    /// PoD <c>root:4afb</c>: 40 spaces, 0 on 0), the prompt DS:0E12 at (0, 24) in <b>0 on 15</b> (inverse: PoD
    /// PoD <c>root:531e</c> hands its arguments 0, 15 to PoD <c>root:4b44</c> as foreground, background), a key of the set CS:0B0E
    /// (Return, Escape; <paramref name="wait"/>) and the mouse buttons up, then row 24 cleared (PoD <c>root:56f7(0, 24, 39, 24)</c>).
    /// </summary>
    public static void PagePrompt(IPodTextOut o, byte[] prompt, Action? wait)
    {
        o.Glyph(0, 24, (byte)' ', 40, 0, 0, true);
        new PodText(o).String(0, 24, 0, 15, prompt);
        wait?.Invoke();
        o.Clear(0, 24, 39, 24);
    }

    /// <summary>
    /// PoD <c>tpov_0108:025a</c>, the menu routine's line (a nested procedure; its frame holds the line, the first column,
    /// the row and each entry's range of characters, 1-based). Character k of the line at column start + c − 1 (c
    /// counting from 1 per row): '@' clears the rest of the row (CLEARBOX from that column to 39) and goes on at the start
    /// of the next row; a character of the current entry's range, when the lit colour is not 0, is drawn in 0 on the lit
    /// colour; a hotkey ('0'–'9', 'A'–'Z') in the lit colour on 0; any other character in the menu colour on 0 (every
    /// glyph upper-cased). After the line, when its next column is at most 39, CLEARBOX clears the rest of the row.
    /// </summary>
    public void MenuLine(ReadOnlySpan<byte> line, int start, int row, IReadOnlyList<(int First, int Last)> ranges, int current,
        byte colour = MenuColour, byte lit = MenuLitColour)
    {
        var (first, last) = current < ranges.Count ? ranges[current] : (0, 0);
        byte r = (byte)row;
        int c = 1;
        for (int k = 1; k <= line.Length; k++)
        {
            byte ch = line[k - 1];
            int col = (start + c - 1) & 0xFF;
            if (ch == (byte)'@')
            {
                Output.ClearBox(col, r, 0x27, r);
                r++;
                c = 1;
                continue;
            }
            if (k >= first && k <= last && lit != 0)
                Output.Glyph(col, r, ch, 1, lit, 0, true);
            else if (Hotkey(ch))
                Output.Glyph(col, r, ch, 1, 0, lit, true);
            else
                Output.Glyph(col, r, ch, 1, 0, colour, true);
            c = (c + 1) & 0xFF;
        }
        if (start + c - 1 <= 0x27)
            Output.ClearBox((start + c - 1) & 0xFF, r, 0x27, r);
    }
}

/// <summary>
/// <see cref="IPodTextOut"/> on a 320 × 200 VGA screen (<see cref="IndexedFrame"/>) with PoD's font (<c>8X8D0</c>
/// block 201, 8 bytes per glyph): glyphs by <see cref="PodText.DrawGlyph"/>, both clears as <see cref="PodFrame.Clear"/>.
/// The page prompt and Delay are the host's (<see cref="Prompt"/>, <see cref="Wait"/>); without them the prompt draws
/// its row and returns at once.
/// </summary>
public sealed class PodTextScreen(IndexedFrame screen, byte[] font) : IPodTextOut
{
    public IndexedFrame Screen { get; } = screen;

    /// <summary>The page prompt's text (DS:0E12, the program's; the host reads it from the program).</summary>
    public string PromptText { get; set; } = "";

    /// <summary>The host's key wait for the page prompt (after the prompt row is drawn); null returns at once.</summary>
    public Action? Prompt { get; set; }

    /// <summary>The host's wait for the typing delay; null skips it.</summary>
    public Action<int>? Wait { get; set; }

    public void Glyph(int col, int row, byte ch, int count, byte bg, byte fg, bool upper) =>
        PodText.DrawGlyph(Screen.Pixels, font, col, row, ch, count, bg, fg, upper);

    public void Clear(int x0, int y0, int x1, int y1) => PodFrame.Clear(Screen, new PodFrame.Box(x0, y0, x1, y1));

    public void ClearBox(int x0, int y0, int x1, int y1) => Clear(x0, y0, x1, y1);

    public void PagePrompt() => PodText.PagePrompt(this, PodText.Bytes(PromptText), Prompt);

    public void Delay(int ms) => Wait?.Invoke(ms);
}

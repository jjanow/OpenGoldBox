namespace GoldBox.Core.Game;

/// <summary>One text cell of PoD's 40 × 25 screen: the glyph (0..63 of the font, case folded) and its ink and paper.</summary>
public readonly record struct PodCell(byte Glyph, byte Ink, byte Paper)
{
    /// <summary>The glyph as a character (letters upper case, as the font folds them).</summary>
    public char Char => Glyph < 0x20 ? (char)('@' + Glyph) : (char)Glyph;
}

/// <summary>
/// PoD's text cells for the Client to render the screen models' <see cref="PodDraw"/> lists (docs/re/pod-start-menu.md
/// section 9): "glyph" (root:49cf(column, row, ink, paper, count, character, fold): <c>count</c> cells from the column,
/// the character upper-cased and taken modulo 64 when <c>fold</c> is set; nothing when the column is past 0x27 or the
/// row past 0x18), "text" (root:4b44(column, row, ink, paper, text): one folded glyph a character; nothing when the
/// column or the row is past 0x27), "blank" (root:4afb(column, row, colour, count): <c>count</c> spaces in the colour)
/// and "clear" (root:1637(column 1, row 1, column 2, row 2): the cells blanked in
/// colour 0). Cells past column 0x27 are dropped here (the EGA routine writes on into the next row).
/// Routines (each PoD): PoD <c>root:49cf</c> the glyph run; PoD <c>root:4b44</c> the string; PoD <c>root:4afb</c> the blank;
/// PoD <c>root:1637</c> the clear; PoD <c>root:5827</c> the EGA glyph write (write mode 2: the glyph's bits the first
/// colour, ink; the rest the second, paper; machine level; the VGA write is the same).
/// </summary>
public sealed class PodScreen
{
    public const int Columns = 40, Lines = 25;
    private readonly PodCell[] cells = new PodCell[Columns * Lines];

    public PodScreen() => Array.Fill(cells, new PodCell(0x20, 0, 0));

    public PodCell this[int col, int row] => cells[row * Columns + col];

    public string Row(int row) => new(Enumerable.Range(0, Columns).Select(c => this[c, row].Char).ToArray());

    public void Apply(IEnumerable<PodDraw> draws)
    {
        foreach (var d in draws)
            Apply(d);
    }

    public void Apply(PodDraw d)
    {
        var a = d.Args;
        switch (d.Kind)
        {
            case "glyph":
                Glyph(a[0], a[1], a[2], a[3], a[4], a[5], a[6] != 0);
                break;
            case "text":
                if (a[0] > 0x27 || a[1] > 0x27)
                    return;
                int col = a[0];
                foreach (char ch in d.Text ?? "")
                    Glyph(col++, a[1], a[2], a[3], 1, (byte)ch, true);
                break;
            case "blank":
                if (a[0] <= 0x27 && a[1] <= 0x18)
                    Glyph(a[0], a[1], a[2], a[2], a[3], 0x20, true);
                break;
            case "clear":
                for (int r = a[1]; r <= a[3] && r < Lines; r++)
                    for (int c = a[0]; c <= a[2] && c < Columns; c++)
                        cells[r * Columns + c] = new PodCell(0x20, 0, 0);
                break;
        }
    }

    private void Glyph(int col, int row, byte ink, byte paper, int count, byte ch, bool fold)
    {
        if (col > 0x27 || row > 0x18)
            return;
        byte g = fold ? (byte)((ch is >= (byte)'a' and <= (byte)'z' ? ch - 0x20 : ch) % 64) : ch;
        for (int i = 0; i < count && col + i < Columns; i++)
            cells[row * Columns + col + i] = new PodCell(g, ink, paper);
    }
}

/// <summary>
/// PoD's bottom-line message <c>root:54b0</c>(text, ink, paper) (PoD; Curse's <c>root:579f</c>): row 0x18 blanked
/// (root:4afb(0, 0x18, 0, 0x28)), the text (40 characters at most) at column 0 (root:4b44), the game-speed delay PoD
/// <c>root:550a</c> (PoD; global byte 0x11 × 100 ms through Turbo Pascal's Delay root:76ac, a loop calibrated per
/// millisecond; Curse's same delay measured 0.40 s at speed 4 on DOSBox-X), the row blanked again. Train's refusals use it in colour
/// 14 (DOSBox-X: the not-enough-experience line, <c>PodMenuScreenTests</c>).
/// </summary>
public static class PodBottomLine
{
    public static IReadOnlyList<PodDraw> Shown(string text, byte ink, byte paper = 0) =>
    [
        new PodDraw("blank", [0, 0x18, 0, 0x28]),
        new PodDraw("text", [0, 0x18, ink, paper], text.Length > 40 ? text[..40] : text),
    ];

    /// <summary>PoD <c>root:550a</c>: the delay in milliseconds for the game speed (global byte 0x11, 0 fastest .. 9).</summary>
    public static int DelayMs(byte gameSpeed) => gameSpeed * 100;

    public static IReadOnlyList<PodDraw> Cleared() => [new PodDraw("blank", [0, 0x18, 0, 0x28])];
}

using System.Runtime.CompilerServices;
using GoldBox.Core.Explore;
using GoldBox.Data.Module;

namespace GoldBox.Client.Screens;

/// <summary>
/// SotSB's window frame (docs/re/sotsb-start-menu.md §6): fixed symbols (<see cref="LineFrameDocument"/>), no tables.
/// The program's routines draw rows of <see cref="LineFrameDocument.Across"/> over their whole length (corners and joints
/// included) and columns between them with a cap on the first cell under a row and on the last cell over one
/// (<c>root:19d0</c> the full window, <c>root:1c69</c> column 16 and the view box, <c>root:1dbd</c> the fight's
/// columns); a full-width divider <c>root:1a90</c>(row) also puts the caps on columns 0 and 39 at row − 1 and row + 1.
/// The credits page <c>root:1bba</c> draws its columns without caps (<see cref="NoCaps"/>).
/// The Client draws frames as lines in its own order, so a column's caps are picked from the rows already standing
/// above and below it, and a row drawn across an edge column caps that column's cells next to it.
/// </summary>
public static class SotsbFrame
{
    /// <summary>Columns are drawn plain, without caps (<c>root:1bba</c>, the credits page).</summary>
    [ThreadStatic] public static bool NoCaps;

    // The symbol each frame cell was last drawn with (0: none), per frame; a cell counts only while its pixels still
    // show that symbol (text or pictures drawn over it since end it).
    private static readonly ConditionalWeakTable<IndexedFrame, int[]> Drawn = new();

    private static int[] Cells(IndexedFrame f) => Drawn.GetValue(f, _ => new int[Chrome.Columns * Chrome.Rows]);

    /// <summary>A row from <paramref name="col0"/> to <paramref name="col1"/>.</summary>
    public static void Across(IndexedFrame f, LineFrameDocument d, int row, int col0, int col1, bool view = false)
    {
        for (int c = col0; c <= col1; c++)
            Cell(f, c, row, view ? d.ViewAcross : d.Across);
        if (!view)
            foreach (int edge in (int[])[0, 39])
                if (edge >= col0 && edge <= col1)
                    CapEdge(f, d, edge, row);
    }

    /// <summary>A joint or corner: a row cell; on column 0 or 39 the divider's caps beside it (<c>root:1a90</c>).</summary>
    public static void Joint(IndexedFrame f, LineFrameDocument d, int col, int row)
    {
        Cell(f, col, row, d.Across);
        if (col is 0 or 39)
            CapEdge(f, d, col, row);
    }

    /// <summary>
    /// A column from <paramref name="row0"/> to <paramref name="row1"/>: cells already holding a row stay (the joints);
    /// each run between them takes the caps where a row stands just above or below it.
    /// </summary>
    public static void Down(IndexedFrame f, LineFrameDocument d, int col, int row0, int row1, bool view = false)
    {
        int across = view ? d.ViewAcross : d.Across;
        for (int r = row0; r <= row1; r++)
        {
            if (Holds(f, col, r, across))
                continue;
            int a = r;
            while (r + 1 <= row1 && !Holds(f, col, r + 1, across))
                r++;
            for (int k = a; k <= r; k++)
            {
                int s = view ? d.ViewDown : d.Down;
                if (!NoCaps && k == a && Holds(f, col, a - 1, across))
                    s = view ? d.ViewCapTop : d.CapTop;
                else if (!NoCaps && k == r && Holds(f, col, r + 1, across))
                    s = view ? d.ViewCapBottom : d.CapBottom;
                Cell(f, col, k, s);
            }
        }
    }

    /// <summary>A box: its two rows, then its two columns between them.</summary>
    public static void Box(IndexedFrame f, LineFrameDocument d, int col0, int row0, int col1, int row1)
    {
        bool view = (col0, row0, col1, row1) == (2, 2, 14, 14); // root:1c69's view box
        Across(f, d, row0, col0, col1, view);
        Across(f, d, row1, col0, col1, view);
        Down(f, d, col0, row0, row1, view);
        Down(f, d, col1, row0, row1, view);
    }

    /// <summary>
    /// The character page's frame <c>root:1e40</c> (<c>tpov_0100:0041</c>'s first call): the window's frame
    /// (<c>root:1b26</c>), the divider on row 8 (<c>root:1a90</c>), column 19 drawn cell by cell from row 9 to 19
    /// (0x134 on row 9, 0x136 on row 19, 0x135 between: through row 16, which the next divider covers again), then
    /// the dividers on rows 16 and 20. The text inside is cleared first (<c>root:1ee9</c>, rows 1–22, columns 1–38).
    /// </summary>
    public static void CharacterPage(IndexedFrame f, LineFrameDocument d)
    {
        Box(f, d, 0, 0, 39, 23);
        Across(f, d, 8, 0, 39);
        for (int row = 9; row <= 19; row++)
            Cell(f, 19, row, row == 9 ? d.CapTop : row == 19 ? d.CapBottom : d.Down);
        Across(f, d, 16, 0, 39);
        Across(f, d, 20, 0, 39);
    }

    /// <summary>A cell drawn on its own: a row piece, or a plain column piece.</summary>
    public static void Piece(IndexedFrame f, LineFrameDocument d, int col, int row, Chrome.FramePiece piece) =>
        Cell(f, col, row, piece == Chrome.FramePiece.Vertical ? d.Down : d.Across);

    // root:1a90: the column cells at row − 1 and row + 1 of an edge column become the caps (only cells that hold a
    // column piece now, on rows 1..22: the program's caps at row 23 are cleared again by the fight's root:1dbd).
    private static void CapEdge(IndexedFrame f, LineFrameDocument d, int col, int row)
    {
        if (NoCaps)
            return;
        if (row - 1 >= 1 && IsColumn(f, d, col, row - 1))
            Cell(f, col, row - 1, d.CapBottom);
        if (row + 1 <= 22 && IsColumn(f, d, col, row + 1))
            Cell(f, col, row + 1, d.CapTop);
    }

    /// <summary>The frame symbol standing at (<paramref name="col"/>, <paramref name="row"/>), or 0.</summary>
    public static int SymbolAt(IndexedFrame f, int col, int row)
    {
        int s = col is >= 0 and < Chrome.Columns && row is >= 0 and < Chrome.Rows ? Cells(f)[row * Chrome.Columns + col] : 0;
        return s != 0 && Holds(f, col, row, s) ? s : 0;
    }

    private static bool IsColumn(IndexedFrame f, LineFrameDocument d, int col, int row) =>
        Holds(f, col, row, d.Down) || Holds(f, col, row, d.CapTop) || Holds(f, col, row, d.CapBottom);

    private static bool Holds(IndexedFrame f, int col, int row, int symbol)
    {
        if (col < 0 || col >= Chrome.Columns || row < 0 || row >= Chrome.Rows)
            return false;
        if (Cells(f)[row * Chrome.Columns + col] != symbol)
            return false;
        var tile = Tile(symbol);
        if (tile.Length != SymbolSet.TilePixels)
            return true;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                if (f[col * 8 + x, row * 8 + y] != tile[y * 8 + x])
                    return false;
        return true;
    }

    /// <summary>Tests: tiles for this thread instead of <see cref="Chrome.FrameSymbols"/>.</summary>
    [ThreadStatic] internal static SymbolSet? Symbols;

    private static ReadOnlySpan<byte> Tile(int symbol) => (Symbols ?? Chrome.FrameSymbols) is { } s ? s.Tile(symbol) : [];

    private static void Cell(IndexedFrame f, int col, int row, int symbol)
    {
        if (col < 0 || col >= Chrome.Columns || row < 0 || row >= Chrome.Rows)
            return;
        var tile = Tile(symbol);
        int x0 = col * 8, y0 = row * 8;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                f[x0 + x, y0 + y] = tile.Length == SymbolSet.TilePixels ? tile[y * 8 + x] : StandIn(symbol, x, y);
        Cells(f)[row * Chrome.Columns + col] = symbol;
    }

    // Without the art (tests): a pattern per symbol, so cells of different symbols differ.
    private static byte StandIn(int symbol, int x, int y) => (byte)((x + y + symbol) % 4 == 0 ? 9 : 0);
}

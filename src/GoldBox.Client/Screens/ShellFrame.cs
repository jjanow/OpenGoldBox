using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The shell's window frame, the engine's own drawing for every module (backlog step 18b merge step 13): a bevelled stone
/// bar, light from the top left, with a studded block where bars meet. Drawn in the 16 text colours, so it looks the same
/// under an EGA and a VGA module; a cell is drawn whole (no see-through pixel).
/// </summary>
public static class ShellFrame
{
    /// <summary>A frame cell: a corner or joint, a cell of a left / right column, a cell of a top / bottom row.</summary>
    public enum Piece { Corner, Vertical, Horizontal }

    // 0 black, 7 grey, 8 dark grey, 9 blue, F white: across a bar from its lit edge to its shaded one
    private const string Bar = "0F777780";

    private static readonly string[] Stud =
    [
        "0FFFFFF0",
        "F7777778",
        "F77FF878",
        "F7F99878",
        "F7F99878",
        "F7788878",
        "F7777778",
        "08888880",
    ];

    /// <summary>The colour of pixel (<paramref name="x"/>, <paramref name="y"/>) of a <paramref name="piece"/> cell.</summary>
    public static byte Pixel(Piece piece, int x, int y) => Colour(piece switch
    {
        Piece.Corner => Stud[y][x],
        Piece.Vertical => Bar[x],
        _ => Bar[y],
    });

    private static byte Colour(char c) => c == 'F' ? (byte)15 : (byte)(c - '0');

    public static void Cell(IndexedFrame f, int col, int row, Piece piece)
    {
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                f[col * 8 + x, row * 8 + y] = Pixel(piece, x, y);
    }

    /// <summary>A bar across <paramref name="row"/>, columns <paramref name="col0"/>..<paramref name="col1"/>.</summary>
    public static void Across(IndexedFrame f, int row, int col0, int col1)
    {
        for (int c = col0; c <= col1; c++)
            Cell(f, c, row, Piece.Horizontal);
    }

    /// <summary>A bar down <paramref name="col"/>, rows <paramref name="row0"/>..<paramref name="row1"/>.</summary>
    public static void Down(IndexedFrame f, int col, int row0, int row1)
    {
        for (int r = row0; r <= row1; r++)
            Cell(f, col, r, Piece.Vertical);
    }

    /// <summary>A frame on the cells (<paramref name="col0"/>, <paramref name="row0"/>)–(<paramref name="col1"/>,
    /// <paramref name="row1"/>), its inside left as it is.</summary>
    public static void Box(IndexedFrame f, int col0, int row0, int col1, int row1)
    {
        Across(f, row0, col0, col1);
        Across(f, row1, col0, col1);
        Down(f, col0, row0, row1);
        Down(f, col1, row0, row1);
        Cell(f, col0, row0, Piece.Corner);
        Cell(f, col1, row0, Piece.Corner);
        Cell(f, col0, row1, Piece.Corner);
        Cell(f, col1, row1, Piece.Corner);
    }

    /// <summary>The main screen: the outer frame, the bar over the text window, the bar between the view and the party, and
    /// the view's own box (<paramref name="viewBox"/>; a picture or map that fills the window has none).</summary>
    public static void MainScreen(IndexedFrame f, bool viewBox)
    {
        Box(f, 0, 0, 39, 23);
        Across(f, 16, 1, 38);
        Down(f, 16, 1, 15);
        if (viewBox)
            Box(f, 2, 2, 14, 14);
        Cell(f, 16, 0, Piece.Corner);
        Cell(f, 0, 16, Piece.Corner);
        Cell(f, 16, 16, Piece.Corner);
        Cell(f, 39, 16, Piece.Corner);
    }

    /// <summary>The main screen with one picture over the whole upper window (an outdoor map, a big picture).</summary>
    public static void WideScreen(IndexedFrame f)
    {
        Box(f, 0, 0, 39, 23);
        Across(f, 16, 1, 38);
        Cell(f, 0, 16, Piece.Corner);
        Cell(f, 39, 16, Piece.Corner);
    }
}

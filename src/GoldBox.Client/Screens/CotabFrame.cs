using GoldBox.Data.Module;

namespace GoldBox.Client.Screens;

/// <summary>
/// Curse's stone window frame (docs/re/cotab-frame.md): which 8 × 8 symbol a frame cell takes, from the tables of
/// <see cref="WindowFrameDocument"/>. The program draws whole frames in a fixed order (<c>root:1330</c>: top, the left
/// and right columns, the bottom; <c>root:1466</c> then the divider row 16, column 16 rows 0–16 and the view box
/// (2, 2)–(14, 14); <c>root:1403</c> / <c>17bd</c> / <c>1582</c> divider rows 3 and 8 / 2 / 16; <c>root:16c7</c> the fight
/// screen's top, columns 0 / 22 / 39 and row 22), each later cell over an earlier one; the Client draws its frames as
/// lines, so the cell's symbol is picked from where it stands with the same precedence.
/// </summary>
public static class CotabFrame
{
    /// <summary>The cell lies on the 3D view's box (set while <see cref="Chrome.Box"/> draws (2, 2)–(14, 14)).</summary>
    [ThreadStatic] public static bool InViewBox;

    /// <summary>The fight screen's frame (<c>root:16c7</c>) is being drawn.</summary>
    [ThreadStatic] public static bool InFight;

    /// <summary>The symbol of frame cell (<paramref name="col"/>, <paramref name="row"/>) drawn as <paramref name="piece"/>.</summary>
    public static int Symbol(WindowFrameDocument t, int col, int row, Chrome.FramePiece piece)
    {
        if (InViewBox)
            return t.ViewSymbol + (col == 2 ? At(t.ViewLeft, row) : col == 14 ? At(t.ViewRight, row)
                : row == 2 ? At(t.ViewTop, col) : At(t.ViewBottom, col));
        return t.Symbol + Piece(t, col, row, piece);
    }

    private static int Piece(WindowFrameDocument t, int col, int row, Chrome.FramePiece piece)
    {
        if (InFight)
            return row == 22 ? At(t.Bottom, col)
                : col == 0 ? At(t.FightLeft, row) : col == 22 ? At(t.FightMiddle, row) : col == 39 ? At(t.FightRight, row)
                : row == 0 ? At(t.Top, col) : Fallback(t, col, row, piece);
        // root:1466: column 16 over everything on rows 0–16 (only where the layout has that column: drawn as a column cell
        // or a joint, not as part of row 0 / 16).
        if (col == 16 && row <= 16 && piece != Chrome.FramePiece.Horizontal)
            return At(t.Middle, row);
        if (row == 23)
            return At(t.Bottom, col);
        // A divider row (2, 3, 8, 16) runs over the left and right columns' cells (its joints).
        if (row is > 0 and < 23 && (piece == Chrome.FramePiece.Horizontal || (piece == Chrome.FramePiece.Corner && col is 0 or 39)))
            return At(t.Divider, col);
        if (col == 0)
            return At(t.Left, row);
        if (col == 39)
            return At(t.Right, row);
        if (row == 0)
            return At(t.Top, col);
        return Fallback(t, col, row, piece);
    }

    // A frame line none of the seven routines draws (a smaller window) does not occur in Curse: tpov_019c:0171, the frame
    // cell draw, has 27 call sites, the seven routines' 24 and the 3D view's 3 wall pieces (s116 byte scan, cotab-frame.md).
    // Only a Client-own frame reaches this: the divider's piece across, the left column's down (the Client's choice).
    private static int Fallback(WindowFrameDocument t, int col, int row, Chrome.FramePiece piece) =>
        piece == Chrome.FramePiece.Vertical ? At(t.Left, row) : At(t.Divider, col);

    private static int At(int[] table, int i) => table.Length == 0 ? 0 : table[Math.Clamp(i, 0, table.Length - 1)];
}

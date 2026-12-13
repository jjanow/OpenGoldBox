namespace GoldBox.Core.Explore;

/// <summary>A window-frame piece at a screen cell: symbol 296 + <see cref="Piece"/> (BORDERS item <see cref="Piece"/>).</summary>
public readonly record struct FramePiece(int Column, int Row, int Piece);

/// <summary>
/// PoD's window frames (docs/re/pod-view3d.md section 5): runs of BORDERS pieces drawn unmasked at 8 × 8 screen cells
/// (the symbol put PoD <c>tpov_017e:0157(0, 0, 296 + piece, row, col)</c>, kind 0), and the black box CLEARBOX.
/// </summary>
public static class PodFrame
{
    /// <summary>
    /// PoD <c>tpov_017e:02e6(col1, row1, col2, row2, start, end)</c> with PoD <c>tpov_017e:0246</c>: a horizontal run when
    /// row1 = row2 (columns from the lower to the higher, signed), else a vertical one (rows likewise); n = cells. The
    /// first cell gets piece <paramref name="start"/>, then the middle piece (4 across, 5 down) while the count left is
    /// above 2, one more middle at 2, and <paramref name="end"/> at 1: so a run of n ≥ 3 is start, n − 2 middles, end;
    /// n = 2 is start and a middle; n = 1 start and a middle one cell further.
    /// </summary>
    public static List<FramePiece> Run(int col1, int row1, int col2, int row2, int start, int end)
    {
        var o = new List<FramePiece>();
        int orientation, count;
        sbyte c1 = (sbyte)col1, r1 = (sbyte)row1, c2 = (sbyte)col2, r2 = (sbyte)row2;
        if (r1 == r2)
        {
            orientation = 0;
            if (c1 > c2)
                (c1, c2) = (c2, c1);
            count = (sbyte)(c2 - c1 + 1);
        }
        else
        {
            orientation = 1;
            if (r1 > r2)
                (r1, r2) = (r2, r1);
            count = (sbyte)(r2 - r1 + 1);
        }
        int col = c1, row = r1;
        void Piece(int kind)
        {
            int p = kind switch { 1 => orientation + 4, 2 => start, 3 => end, _ => -1 };
            if ((sbyte)p >= 0)
                o.Add(new FramePiece(col, row, (sbyte)p));
            if (orientation == 0)
                col = (sbyte)(col + 1);
            else
                row = (sbyte)(row + 1);
            count = (sbyte)(count - 1);
        }
        Piece(2);
        Piece(1);
        while (count > 2)
            Piece(1);
        if (count == 2)
            Piece(1);
        if (count == 1)
            Piece(3);
        return o;
    }

    /// <summary>PoD <c>root:1420</c>: a list of 6-byte runs (col1, row1, col2, row2, start, end) ending with 0xFE.</summary>
    public static List<FramePiece> List(ReadOnlySpan<byte> runs)
    {
        var o = new List<FramePiece>();
        for (int i = 0; i < runs.Length && runs[i] != 0xFE; i += 6)
            o.AddRange(Run(runs[i], runs[i + 1], runs[i + 2], runs[i + 3], runs[i + 4], runs[i + 5]));
        return o;
    }

    /// <summary>A CLEARBOX: cells (x1, y1)..(x2, y2) inclusive.</summary>
    public readonly record struct Box(int X1, int Y1, int X2, int Y2);

    /// <summary>
    /// PoD <c>root:1637</c> (CLEARBOX) in VGA: the screen bytes of cells x1..x2, rows y1·8..(y2 + 1)·8 − 1, set to 0.
    /// </summary>
    public static void Clear(IndexedFrame f, Box b) =>
        f.FillRect(b.X1 * 8, b.Y1 * 8, (b.X2 - b.X1 + 1) * 8, (b.Y2 - b.Y1 + 1) * 8, 0);

    /// <summary>One frame layout: its CLEARBOXes, then its pieces, in the program's order; the text window it sets (DS:9D97–9D9A).</summary>
    public sealed record Layout(IReadOnlyList<Box> Clears, IReadOnlyList<FramePiece> Pieces, Box? TextWindow);

    /// <summary>
    /// The layouts (PoD <c>root:14e6</c>, <c>root:14f4</c>, <c>root:1557</c>, <c>root:153b</c>, <c>root:159b</c>) from the program's
    /// three run lists: <paramref name="outer"/> (DS:0DAA), <paramref name="viewBox"/> (DS:0DC4), <paramref name="wide"/>
    /// (DS:0DE4).
    /// </summary>
    public static IReadOnlyDictionary<string, Layout> Layouts(ReadOnlySpan<byte> outer, ReadOnlySpan<byte> viewBox, ReadOnlySpan<byte> wide)
    {
        var o = List(outer);
        var threeD = new List<FramePiece>(o);
        threeD.AddRange(Run(0, 16, 39, 16, 9, 7)); // root:1519(39, 0, 16) from PoD root:1557
        var text = new Box(1, 17, 38, 22);
        var withView = new List<FramePiece>(threeD);
        withView.AddRange(List(viewBox));
        return new Dictionary<string, Layout>
        {
            ["outer"] = new([], o, null),                                    // PoD root:14e6
            ["clearOuter"] = new([new Box(0, 0, 38, 22)], o, null),          // PoD root:14f4
            ["text"] = new([new Box(1, 1, 38, 22)], threeD, text),           // PoD root:1557
            ["view"] = new([new Box(1, 1, 38, 22)], withView, text),         // PoD root:153b
            ["wide"] = new([new Box(1, 1, 38, 21), new Box(0, 23, 39, 23)], List(wide), new Box(23, 1, 23, 21)), // PoD root:159b
        };
    }
}

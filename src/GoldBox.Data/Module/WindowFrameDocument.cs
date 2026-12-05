namespace GoldBox.Data.Module;

/// <summary>
/// <c>rules/windowFrame.json</c> (Curse): the stone window frame's tile tables from START.EXE's data segment
/// (docs/re/cotab-frame.md). Each cell of a frame line is the 8 × 8 symbol <see cref="Symbol"/> + table[i] (the view
/// box: <see cref="ViewSymbol"/> + table[i]), drawn unmasked through <c>tpov_019c:0171</c>. Indices are cell numbers
/// along the line (column for a row table, row for a column table); the view box's tables are indexed 2–14 as the
/// program does (entries 0–1 unused).
/// </summary>
public sealed record WindowFrameDocument
{
    public const string RelativePath = "rules/windowFrame.json";

    /// <summary>First symbol of the outer frame's pieces (0x11E: 8X8D1 block 202 tile 30).</summary>
    public int Symbol { get; init; } = 0x11E;
    /// <summary>First symbol of the 3D view box's pieces (0x114: block 202 tile 20).</summary>
    public int ViewSymbol { get; init; } = 0x114;

    /// <summary>Row 0, columns 0–39 (DS:0B50).</summary>
    public required int[] Top { get; init; }
    /// <summary>A full-width divider row, columns 0–39 (DS:0B78; rows 2, 3, 8, 16).</summary>
    public required int[] Divider { get; init; }
    /// <summary>Row 23 (fight screen: row 22), columns 0–39 (DS:0BA0).</summary>
    public required int[] Bottom { get; init; }
    /// <summary>Column 0, rows 0–23 (DS:0BE2).</summary>
    public required int[] Left { get; init; }
    /// <summary>The 3D layout's column 16, rows 0–16 (DS:0BFA).</summary>
    public required int[] Middle { get; init; }
    /// <summary>Column 39, rows 0–23 (DS:0C0B).</summary>
    public required int[] Right { get; init; }
    /// <summary>The view box's top row 2, columns 2–14 (DS:0BC6 + column).</summary>
    public required int[] ViewTop { get; init; }
    /// <summary>The view box's bottom row 14 (DS:0BD3 + column).</summary>
    public required int[] ViewBottom { get; init; }
    /// <summary>The view box's left column 2, rows 2–14 (DS:0C21 + row).</summary>
    public required int[] ViewLeft { get; init; }
    /// <summary>The view box's right column 14 (DS:0C2E + row).</summary>
    public required int[] ViewRight { get; init; }
    /// <summary>The fight screen's column 0, rows 0–22 (DS:0C3D).</summary>
    public required int[] FightLeft { get; init; }
    /// <summary>The fight screen's column 22 (DS:0C54).</summary>
    public required int[] FightMiddle { get; init; }
    /// <summary>The fight screen's column 39 (DS:0C6B).</summary>
    public required int[] FightRight { get; init; }

    /// <summary>The DS offsets the tables were read from (Top, Divider, Bottom, Left, Middle, Right, ViewTop, ViewBottom,
    /// ViewLeft, ViewRight, FightLeft, FightMiddle, FightRight).</summary>
    public int[]? Source { get; init; }
}

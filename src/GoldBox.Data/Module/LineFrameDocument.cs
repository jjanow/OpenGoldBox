namespace GoldBox.Data.Module;

/// <summary>
/// <c>rules/lineFrame.json</c> (SotSB): a window frame of fixed 8 × 8 symbols, read from the immediates of the frame
/// routines in START.EXE (docs/re/sotsb-start-menu.md §6). Rows are <see cref="Across"/> over their whole length,
/// corners and joints included; a column is <see cref="Down"/>, with <see cref="CapTop"/> on its first cell under a row
/// and <see cref="CapBottom"/> on its last cell over one. The 3D view's box has its own four symbols.
/// </summary>
public sealed record LineFrameDocument
{
    public const string RelativePath = "rules/lineFrame.json";

    /// <summary>A row cell (v1.3: 0x137, <c>root:1a90</c>).</summary>
    public required int Across { get; init; }
    /// <summary>A column cell (v1.3: 0x135, <c>root:1c69</c>'s column 16).</summary>
    public required int Down { get; init; }
    /// <summary>A column's first cell, under a row (v1.3: 0x134).</summary>
    public required int CapTop { get; init; }
    /// <summary>A column's last cell, over a row (v1.3: 0x136).</summary>
    public required int CapBottom { get; init; }
    /// <summary>The view box's rows 2 and 14 (v1.3: 0x13B).</summary>
    public required int ViewAcross { get; init; }
    /// <summary>The view box's columns 2 and 14, rows 4–12 (v1.3: 0x139).</summary>
    public required int ViewDown { get; init; }
    /// <summary>The view box's columns on row 3 (v1.3: 0x138).</summary>
    public required int ViewCapTop { get; init; }
    /// <summary>The view box's columns on row 13 (v1.3: 0x13A).</summary>
    public required int ViewCapBottom { get; init; }

    /// <summary>The START.EXE image offsets the symbols were read at (the divider routine, the 3D layout routine).</summary>
    public int[]? Source { get; init; }
}

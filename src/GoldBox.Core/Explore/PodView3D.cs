namespace GoldBox.Core.Explore;

/// <summary>
/// Pools of Darkness's 3D view (docs/re/pod-view3d.md). The composer PoD <c>tpov_012a:0737</c> is
/// <see cref="View3D.Compose"/> step for step (its piece table DS:0D64 holds PoR's values; the oracle
/// <c>pod_view3d_oracle.py</c> proves every put equal); what differs is the area map's symbol numbering, the three
/// symbol blocks of the piece drawer PoD <c>tpov_017e:0157</c>, and the VGA backdrop (<see cref="PodBackdrop"/>).
/// </summary>
public static class PodView3D
{
    /// <summary>
    /// PoD <c>tpov_012a:0737</c> (Draw3DView): <see cref="View3D.Compose"/> with PoD's tables, drawn masked. Its parts:
    /// the wall accessor PoD <c>tpov_012a:05b9</c> (<see cref="AreaMap.Wall"/>, Bounded for scripts 0 and 80), the range
    /// test PoD <c>tpov_012a:0459</c> (<see cref="AreaMap.InMap"/>) and the piece drawer PoD <c>tpov_012a:034b</c>
    /// (View3D's piece draw: rows, then columns, clipped to 0..10, symbol 0 skipped), all run in the oracle.
    /// </summary>
    public static List<ViewSymbol> Compose(AreaMap map, int x, int y, int facing, ViewLayout layout, WallBuffer walls) =>
        View3D.Compose(map, x, y, facing, layout, walls);

    /// <summary>First symbol of the area map's squares: 0x100 + the wall bits (bit 0 N, 1 E, 2 S, 3 W).</summary>
    public const int AreaMapSquares = 0x100;

    /// <summary>First symbol of the party arrows: 0x110 + facing / 2.</summary>
    public const int AreaMapArrows = 0x110;

    /// <summary>
    /// PoD <c>tpov_012a:0000</c> (the A command's area map, run instead of the 3D view while DS:A9F2 ≠ 0): an 11×11
    /// window clamped to 0..5, square symbols 0x100 + wall bits (SotSB's were 0x104 + bits), then the party arrow
    /// 0x110 + facing / 2 (SotSB 0x100 + facing / 2). Drawn unmasked: PoD <c>tpov_017e:0157(0, 1, symbol, row, col)</c>.
    /// </summary>
    public static List<ViewSymbol> ComposeAreaMap(AreaMap map, int x, int y, int facing)
    {
        var o = new List<ViewSymbol>(View3D.Cells * View3D.Cells + 1);
        int x0 = Math.Clamp(x - 5, 0, 5), y0 = Math.Clamp(y - 5, 0, 5);
        for (int r = 0; r < View3D.Cells; r++)
            for (int c = 0; c < View3D.Cells; c++)
            {
                int s = AreaMapSquares;
                if (map.Wall(x0 + c, y0 + r, Facing.North) != 0) s |= 1;
                if (map.Wall(x0 + c, y0 + r, Facing.East) != 0) s += 2;
                if (map.Wall(x0 + c, y0 + r, Facing.South) != 0) s += 4;
                if (map.Wall(x0 + c, y0 + r, Facing.West) != 0) s += 8;
                o.Add(new ViewSymbol(c, r, s));
            }
        o.Add(new ViewSymbol(x - x0, y - y0, AreaMapArrows + (facing >> 1)));
        return o;
    }
}

/// <summary>
/// The piece drawer PoD <c>tpov_017e:0157</c>'s symbol blocks: block k holds the symbols up to
/// <see cref="Limits"/>[k] (DS:3EA6, words) and its tile is symbol − <see cref="Bases"/>[k] (DS:3EA0). Three blocks,
/// the pictures DS:9DA8 + 4k loaded by PoD <c>tpov_017e:004b</c>: 0 = 8X8D1 (the wall set's tiles), 1 = 8X8D0 (block 202,
/// the area map), 2 = BORDERS. Symbol 0, a symbol above the last limit and an empty block draw nothing.
/// </summary>
public sealed record PodSymbolBlocks(IReadOnlyList<int> Bases, IReadOnlyList<int> Limits)
{
    public const int Count = 3;

    /// <summary>The block and the item inside it of <paramref name="symbol"/>, or null when nothing is drawn.</summary>
    public (int Block, int Item)? Resolve(int symbol)
    {
        int k = 0;
        while (k < Count && Limits[k] < symbol)
            k++;
        if (symbol == 0 || k >= Count)
            return null;
        return (k, symbol - Bases[k]);
    }
}

/// <summary>
/// PoD's VGA backdrop <c>tpov_012a:019d</c> (docs/re/pod-view3d.md section 4) and the palette step at the end of
/// Draw3DView PoD <c>tpov_012a:0737</c>. The three fills (sky DS:A9EE 44 rows from y 16, DS:A9F0 2 rows from y 60, DS:A9F1
/// 42 rows from y 62, 11 cells from column 2) are drawn first and then covered: the backdrop is one 88×88 picture drawn
/// unmasked at cell (2, 2). On a square whose event byte (DS:A9F7) has bit 7 clear it is SKYGRND block
/// <see cref="SkyKind"/>, else BACK1 block = the wall set (DS:A9F8). Both own colours 144..175; the program keeps each
/// one's colours (DS:C61E, DS:C91E) and loads them into the DAC at the end of the view when it switched.
/// </summary>
public sealed class PodBackdrop
{
    /// <summary>DS:C615: the SKYGRND block loaded (0 = none; zeroed by PoD <c>tpov_0040:0837</c>, <c>tpov_0065:1c51</c>, <c>tpov_0079:057b</c>).</summary>
    public int SkyKind { get; set; }

    /// <summary>DS:C613: the colours 144..175 last chosen are BACK1's (true) or SKYGRND's (false).</summary>
    public bool BackColours { get; set; }

    /// <summary>DS:C612: the colours 144..175 are to be loaded at the end of the view.</summary>
    public bool PaletteDue { get; set; }

    /// <summary>DS:C616: a BACK1 picture is loaded (the wall-set loader PoD <c>tpov_012a:0fdc</c> loads it through <c>:0f5f</c>).</summary>
    public int? BackBlock { get; set; }

    /// <summary>The three fills: (colour cell, rows, first screen row); 11 cells wide from column 2.</summary>
    public static IReadOnlyList<(int Cell, int Rows, int Y)> Fills { get; } = [(0, 44, 16), (1, 2, 60), (2, 42, 62)];

    /// <summary>What one redraw does: the picture drawn and the picture (re)loaded, if any.</summary>
    public readonly record struct Draw(bool Sky, int Block, bool Loaded);

    /// <summary>
    /// PoD <c>tpov_012a:019d</c>. Outdoors (event bit 7 clear) the kind is 1; when global byte 0x39 is in the Pascal set at
    /// PoD <c>tpov_012a:0175</c> ({0, 4} in v1.10; <paramref name="inSkySet"/>) global byte 7 ≥ 14 makes it 2, else a
    /// non-zero global byte 0x3A makes it 3; outside the set it is 4. A new kind frees and loads SKYGRND (see-through
    /// 13, flags 0) and keeps its colours; then DS:C612 := 1 / DS:C613 := 0 when C613 was set. Indoors BACK1 block
    /// <paramref name="wallSet"/> is loaded when none is (see-through DS:A9EE, flags 0), and DS:C612 := DS:C613 := 1
    /// when C613 was clear. The global-byte meanings are not chased (presentation, s193).
    /// </summary>
    public Draw Redraw(int eventByte, bool inSkySet, int globalByte7, int globalByte3A, int wallSet)
    {
        if ((eventByte & 0x80) == 0)
        {
            int previous = SkyKind;
            int kind = 1;
            if (inSkySet)
            {
                if (globalByte7 >= 14)
                    kind = 2;
                else if (globalByte3A != 0)
                    kind = 3;
            }
            else
                kind = 4;
            SkyKind = kind;
            bool loaded = previous != kind;
            if (loaded)
                BackColours = true; // :030a, cleared at once below
            if (BackColours)
            {
                PaletteDue = true;
                BackColours = false;
            }
            return new Draw(true, kind, loaded);
        }
        bool load = BackBlock is null;
        if (load)
        {
            BackBlock = wallSet;
            PaletteDue = true; // PoD tpov_012a:0fa3
        }
        if (!BackColours)
        {
            PaletteDue = true;
            BackColours = true;
        }
        return new Draw(false, BackBlock!.Value, load);
    }

    /// <summary>
    /// The end of Draw3DView PoD <c>tpov_012a:0737</c>: when DS:C612 is set, colours 144..175 go to the DAC from BACK1's
    /// (DS:C91E, C613 set) or SKYGRND's (DS:C61E) kept colours and C612 is cleared. Returns which, or null.
    /// </summary>
    public bool? EndOfView()
    {
        if (!PaletteDue)
            return null;
        PaletteDue = false;
        return BackColours;
    }

    /// <summary>The colours both backdrop families own (PoD <c>root:3acd</c> / <c>root:3b54</c> with first 0x90, count 0x20).</summary>
    public const int FirstColour = 0x90, ColourCount = 0x20;
}

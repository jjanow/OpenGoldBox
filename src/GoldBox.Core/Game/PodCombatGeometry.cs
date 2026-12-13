namespace GoldBox.Core.Game;

/// <summary>
/// PoD's combat map bookkeeping of unit <c>tpov_0135</c> (docs/re/pod-combat-ai.md section 9): an icon's cells (PoD
/// <c>tpov_0135:0000</c>; PoD icons take up to six squares, Curse's four) and the cell → slot map with the slots' screen
/// offsets (PoD <c>tpov_0135:04f4</c>, and the offsets alone PoD <c>tpov_0135:006a</c>). Program data: the icon cell
/// table DS:3FC6 (12 bytes per icon size 0..5: six (dx, dy) pairs; a dx below 0 ends the icon).
/// </summary>
public static class PodCombatGeometry
{
    /// <summary>The map's width and size (DS:A0A5, 50 × 25 bytes).</summary>
    public const int Width = 50, MapSize = 0x4E2;
    /// <summary>The cells an icon may take.</summary>
    public const int MaxCells = 6;

    /// <summary>PoD <c>tpov_0135:0000</c>(var dy, var dx, k, size): cell k of an icon of <paramref name="size"/>: none for
    /// size 0 or a dx below 0 (signed); else (dx, dy) from DS:3FC6 + 12·size + 2k.</summary>
    public static bool IconCell(ReadOnlySpan<byte> table, int size, int k, out int dx, out int dy)
    {
        dx = dy = 0;
        if (size == 0)
            return false;
        int at = size * 12 + k * 2;
        dx = (sbyte)table[at];
        dy = (sbyte)table[at + 1];
        return dx >= 0;
    }

    /// <summary>
    /// PoD <c>tpov_0135:04f4</c>: the map cleared, then for every slot 1..count with an icon size each of its cells
    /// (y + dy) · 50 + x + dx := the slot (no bounds kept: a cell past the row's end lands on the next row; one outside
    /// the map is skipped here, the program writes past it), and the slot's screen offsets (x − view x, y − view y; the
    /// view origin [DS:A6E0] + 2 / + 3) <see cref="ScreenOffsets"/>; a slot with no size keeps its old offsets.
    /// </summary>
    public static void RebuildSlotMap(byte[] map, ReadOnlySpan<byte> table, IReadOnlyList<(int X, int Y, int Size)> slots,
        int viewX, int viewY, byte[] screenX, byte[] screenY)
    {
        Array.Clear(map, 0, MapSize);
        for (int s = 1; s <= slots.Count; s++)
        {
            var (x, y, size) = slots[s - 1];
            if (size == 0)
                continue;
            for (int k = 0; k < MaxCells; k++)
                if (IconCell(table, size, k, out int dx, out int dy))
                {
                    int at = ((sbyte)(byte)y + dy) * Width + (sbyte)(byte)x + dx;
                    if (at >= 0 && at < MapSize)
                        map[at] = (byte)s;
                }
            screenX[s] = (byte)(x - viewX);
            screenY[s] = (byte)(y - viewY);
        }
    }

    /// <summary>PoD <c>tpov_0135:006a</c>: every slot's screen offsets (x − view x, y − view y), sized or not.</summary>
    public static void ScreenOffsets(IReadOnlyList<(int X, int Y, int Size)> slots, int viewX, int viewY, byte[] screenX, byte[] screenY)
    {
        for (int s = 1; s <= slots.Count; s++)
        {
            screenX[s] = (byte)(slots[s - 1].X - viewX);
            screenY[s] = (byte)(slots[s - 1].Y - viewY);
        }
    }
}

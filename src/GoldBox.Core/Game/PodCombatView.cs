namespace GoldBox.Core.Game;

/// <summary>
/// PoD's 7 × 7 combat view of unit <c>tpov_0135</c> (docs/re/pod-combat-ai.md section 12): the view origin is the
/// arena's +2 / +3 (x, y of the top left square), each slot's screen offsets DS:A014 / DS:A05C (its square − the
/// origin, as PoD <c>tpov_0135:04f4</c> / <c>:006a</c> leave them, <see cref="PodCombatGeometry"/>).
/// </summary>
public static class PodCombatView
{
    /// <summary>The view's size in squares.</summary>
    public const int Size = 7;

    /// <summary>PoD <c>tpov_0135:07d4</c>(row, column): both 0..6 (signed).</summary>
    public static bool InView(int row, int col) => (sbyte)row is >= 0 and <= 6 && (sbyte)col is >= 0 and <= 6;

    /// <summary>
    /// PoD <c>tpov_0135:0805</c>(all, creature): an icon with no size (or no slot: slot 0's size byte, the slot count)
    /// is not in view; else over its cells (PoD <c>tpov_0135:0000</c>) at the slot's screen offsets: with
    /// <paramref name="all"/> 0, yes at the first cell in view; with it set, no at the first cell out of view; else the
    /// last cell's answer (yes for an icon with no cell).
    /// </summary>
    public static bool IconInView(bool all, int slot, int size, ReadOnlySpan<byte> iconCells, byte screenX, byte screenY)
    {
        if (size == 0)
            return false;
        bool r = true;
        for (int k = 0; k < PodCombatGeometry.MaxCells; k++)
        {
            if (!PodCombatGeometry.IconCell(iconCells, size, k, out int dx, out int dy))
                continue;
            if (!InView((sbyte)screenY + dy, (sbyte)screenX + dx))
            {
                r = false;
                if (all)
                    return false;
            }
            else
            {
                r = true;
                if (!all)
                    return true;
            }
        }
        return r;
    }

    /// <summary>
    /// PoD <c>tpov_0135:08bf</c>(margin, y, x), the view scroll (Curse <c>tpov_0121:081b</c>): the centre is the origin
    /// + 3 (bytes). Margin 0xFF counts as 0 and always scrolls; else only when (x, y) lies more than the margin from the
    /// centre on either axis. Then on x: below centre − margin, the centre steps down while x is below it and it is above
    /// 3; above centre + margin, up while below x and below 0x2E; on y the same with 3 and 0x15. The origin := centre −
    /// 3, the 49 view squares redrawn row by row (<paramref name="drawTile"/>: PoD <c>tpov_0135:010a</c>(y, x, row,
    /// column) with the square), the screen offsets rebuilt (<c>:006a</c>, <paramref name="offsets"/>). Returns whether it
    /// scrolled.
    /// </summary>
    public static bool Scroll(CombatArena arena, byte margin, int y, int x, Action<int, int, int, int>? drawTile = null,
        Action? offsets = null)
    {
        sbyte cx = (sbyte)(arena.Bytes[2] + 3), cy = (sbyte)(arena.Bytes[3] + 3);
        byte m = margin == 0xFF ? (byte)0 : margin;
        sbyte sx = (sbyte)x, sy = (sbyte)y;
        if (!(margin == 0xFF || sx < (sbyte)(cx - m) || (sbyte)(cx + m) < sx || sy < (sbyte)(cy - m) ||
              (sbyte)(cy + m) < sy))
            return false;
        if (sx < (sbyte)(cx - m))
            while (sx < cx && cx > 3)
                cx--;
        else if ((sbyte)(cx + m) < sx)
            while (cx < sx && cx < 0x2E)
                cx++;
        if (sy < (sbyte)(cy - m))
            while (sy < cy && cy > 3)
                cy--;
        else if ((sbyte)(cy + m) < sy)
            while (cy < sy && cy < 0x15)
                cy++;
        arena.Bytes[2] = (byte)(cx - 3);
        arena.Bytes[3] = (byte)(cy - 3);
        byte ty = arena.Bytes[3];
        for (int row = 0; row < Size; row++, ty++)
        {
            byte tx = arena.Bytes[2];
            for (int col = 0; col < Size; col++, tx++)
                drawTile?.Invoke(ty, tx, row, col);
        }
        offsets?.Invoke();
        return true;
    }
}

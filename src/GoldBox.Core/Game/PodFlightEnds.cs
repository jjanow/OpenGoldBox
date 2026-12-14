namespace GoldBox.Core.Game;

/// <summary>
/// PoD <c>tpov_00ec:1eb8</c>(var x, var y), a nested procedure of the flight <c>tpov_00ec:1f07</c>: a square kept on
/// the 50 × 25 combat map, x to 0..0x31 and y to 0..0x18 (signed words). The flight runs it on both ends (from, then to)
/// before it lays its path; Curse's flight (<c>tpov_00ed:1aa4</c>) has no such step.
/// </summary>
public static class PodFlightEnds
{
    public const int MaxX = 0x31, MaxY = 0x18;

    /// <summary>PoD <c>tpov_00ec:1eb8</c>: x below 0 → 0, above 0x31 → 0x31; then y below 0 → 0, above 0x18 → 0x18.</summary>
    public static (int X, int Y) Clamp(int x, int y)
    {
        short sx = (short)x, sy = (short)y;
        sx = sx < 0 ? (short)0 : sx > MaxX ? (short)MaxX : sx;
        sy = sy < 0 ? (short)0 : sy > MaxY ? (short)MaxY : sy;
        return (sx, sy);
    }

    /// <summary>The flight's two calls (<c>tpov_00ec:1f07</c> at <c>:1f1a</c> and <c>:1f29</c>) on its ends.</summary>
    public static FlightAnimation Clamp(FlightAnimation a)
    {
        var (fx, fy) = Clamp(a.FromX, a.FromY);
        var (tx, ty) = Clamp(a.ToX, a.ToY);
        return fx == a.FromX && fy == a.FromY && tx == a.ToX && ty == a.ToY
            ? a
            : a with { FromX = fx, FromY = fy, ToX = tx, ToY = ty };
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// Champions of Krynn v1.2's overland step (docs/re/cok-explore.md section 4, read s220 from the cok12 project): the
/// movement routine <c>tpov_0092:0e77</c> (called by the area loop <c>tpov_003e:3c28</c> at :3e73) takes, in game mode
/// 3 (DS:4B49) and with $7EC9 (view block +0x592, the map-loaded cell) below 0xFF, the step <c>tpov_0092:08d5</c>:
/// the party's overland square $4BC3 / $4BC4 (area block DS:4B28 +0x186 / +0x188) is copied to $4BF0 / $4BF1
/// (+0x1E0 / +0x1E2), moved one square along the facing DS:6D87 by the tables DS:1ED6 (dx) and DS:1EDF (dy), clamped
/// to x 0–37 and y 0–14, and the clock counts up 12 hours (<c>tpov_00af:0549</c>(3, 12): hours word $4BC6 + 3, carried
/// each hour). There is no tile test: every step moves unless it is clamped at the map's edge. With $7EC9 at 0xFF or
/// above nothing happens (unlike the 3D branch, the cell is not cleared).
/// </summary>
public static class CokOverland
{
    /// <summary>The party's overland square and where it stood before the step.</summary>
    public const ushort CellX = 0x4BC3, CellY = 0x4BC4, FromX = 0x4BF0, FromY = 0x4BF1;

    /// <summary>DS:4B49, the game mode the step runs in (4 is the 3D map's branch).</summary>
    public const int GameMode = 3;

    /// <summary>$7EC9: the step runs while it is below 0xFF.</summary>
    public const ushort CancelCell = 0x7EC9;

    /// <summary>The clamp of <c>tpov_0092:08d5</c>: x 0–0x25, y 0–0x0E.</summary>
    public const int MaxX = 37, MaxY = 14;

    /// <summary>The overland's big picture: PICTURE of it draws the party marker after the map (<c>tpov_003e:096c</c>).</summary>
    public const byte MapPicture = 0x79;

    /// <summary>The marker is CURSOR.DAX block 1 (DS:8965, loaded by the start-up <c>tpov_0061:005b</c> with
    /// <c>root:2901</c>'s see-through colour 13), as Pools of Darkness's (<see cref="PodOverlandMarker"/>).</summary>
    public const byte MarkerBlock = 1, MarkerTransparent = 13;

    /// <summary>
    /// (Death Knights' <c>tpov_00e2:0000</c> is the same on BIGPIC 0x70.)
    /// The 8 × 8 screen cell of the party marker (<c>tpov_0096:0005</c>, read s228): ($4BC3 + 1, $4BC4 + 1) while the
    /// big picture <paramref name="bigPicture"/> is the overland's in Champions; null otherwise. It does not blink. The
    /// program draws it after PICTURE 0x79, after a fight, on the script's CALL and with every step (the old cell put
    /// back first); the Client draws the whole screen each frame, so it is there whenever the map is.
    /// </summary>
    public static (int Column, int Row)? MarkerCell(EclMemory m, byte bigPicture) =>
        SotsbPictures.IsCok(m) && bigPicture == SotsbPictures.OverlandId(m)
            ? ((m.Cell(CellX) ?? 0) + 1, (m.Cell(CellY) ?? 0) + 1)
            : null;

    /// <summary>The clock call after the move: unit 3 (hours), counted 12 times.</summary>
    public const byte ClockUnit = 3, ClockCount = 12;

    /// <summary>DS:1ED6 and DS:1EDF by facing 0–8 (0 north, 2 east, 4 south, 6 west; 8 does not move).</summary>
    public static ReadOnlySpan<sbyte> Dx => [0, 1, 1, 1, 0, -1, -1, -1, 0];
    public static ReadOnlySpan<sbyte> Dy => [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>
    /// <c>tpov_0092:0e77</c>'s overland branch: steps when DS:4B49 = 3 and $7EC9 &lt; 0xFF. Returns whether the step ran
    /// (a step clamped at the edge still ran: the from-cells and the clock are written).
    /// </summary>
    public static bool TryStep(EclMemory m, IEclHost? host) =>
        TryStep(m, host is null ? null : (unit, count) => host.AdvanceClock((byte)count, (byte)unit));

    /// <summary>
    /// <see cref="TryStep(EclMemory, IEclHost?)"/> with the clock routine given as (unit, count): the game host's
    /// <see cref="AreaLoop.AdvanceClock"/> (<c>tpov_00af:0549</c>, then the effect timeout <c>tpov_00af:0171</c>).
    /// </summary>
    public static bool TryStep(EclMemory m, Action<int, int>? clock)
    {
        if (m.GameMode != GameMode || (m.Cell(CancelCell) ?? 0) >= 0xFF)
            return false;
        Step(m, m.Position.Facing, clock);
        return true;
    }

    /// <summary><c>tpov_0092:08d5</c>: the move along <paramref name="facing"/>, the clamp and the 12 hours.</summary>
    public static void Step(EclMemory m, int facing, IEclHost? host) =>
        Step(m, facing, host is null ? null : (unit, count) => host.AdvanceClock((byte)count, (byte)unit));

    /// <summary><c>tpov_0092:08d5</c> with the clock routine given as (unit, count).</summary>
    public static void Step(EclMemory m, int facing, Action<int, int>? clock)
    {
        ushort x = m.Cell(CellX) ?? 0, y = m.Cell(CellY) ?? 0;
        m.StoreRaw(FromX, x);
        m.StoreRaw(FromY, y);
        // char(int x + char dx): the low byte of the sum, signed, then clamped and stored sign-extended. The tables
        // are read at DS:1ED6 + facing with no bound; facings above 8 are outside them, and never set (the program keeps 0–7).
        int f = facing is >= 0 and <= 8 ? facing : 8;
        int nx = Math.Clamp((int)(sbyte)(byte)(x + Dx[f]), 0, MaxX);
        int ny = Math.Clamp((int)(sbyte)(byte)(y + Dy[f]), 0, MaxY);
        m.StoreRaw(CellX, (ushort)nx);
        m.StoreRaw(CellY, (ushort)ny);
        clock?.Invoke(ClockUnit, ClockCount);
    }
}

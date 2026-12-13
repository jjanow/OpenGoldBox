using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The party marker on PoD's overland map, <c>tpov_00ff</c> (PoD; docs/re/pod-explore.md section 10), as part of the
/// overland's drawing: the map is a full-screen picture of 8 × 8 cells, square (x, y) ($0025 0–37, $0026 0–14) at cell
/// column x + 1, row y + 1, so the frame's border is cell 0. The marker is the 8 × 8 picture <c>cursor</c> (DS:C5A1,
/// CURSOR.DAX block 1, loaded by the start-up <c>tpov_0079:01d1</c>).
/// <list type="bullet">
/// <item><c>tpov_00ff:0000</c> (<see cref="Draw"/>): the cell grabbed into DS:9DB8 (<c>root:28f4</c>(x + 1, y + 1,
/// DS:9DB8)), DS:9DBC := DS:9DB8 (<c>root:23f4</c>, opaque), the marker put over DS:9DBC (<c>root:23f4</c>, its
/// transparent colour), DS:9DBC put back at the cell (<c>root:2b1b</c>), then the screen's row tables DS:884E / 88F6 /
/// 8A46 / 8B96 reset (root's dirty spans for the next copy to the screen: rule (b), nothing here).</item>
/// <item><c>tpov_00ff:00cc</c> (<see cref="Erase"/>): DS:9DB8 put back at the party's cell (before the overland move
/// <c>tpov_0068:0153</c> changes it).</item>
/// <item><c>tpov_00ff:00f6</c>: the unit's empty initialisation.</item>
/// </list>
/// The coordinates are bytes + 1 pushed as words (255 → cell 256, off the screen: the put draws nothing there here).
/// Confirmed under emulation (<c>tools/scripts/pod_startup_oracle.py</c> "marker" / "unmark": the calls and their
/// arguments; <c>PodStartOracleTests</c>).
/// </summary>
public sealed class PodOverlandMarker
{
    // PoD tpov_00ff:0000 the marker drawn (Draw); PoD tpov_00ff:00cc the marker erased (Erase);
    // PoD tpov_00ff:00f6 the unit's empty initialisation (nothing to port)

    /// <summary>The cell's size in pixels.</summary>
    public const int Cell = 8;

    /// <summary>The marker's transparent colour: the start-up loads <c>cursor</c> block 1 with <c>root:1f82</c>(name, 1,
    /// 1, 13, DS:C5A1), whose 13 goes to the picture's byte +0x16, the colour the VGA compose <c>root:448b</c> skips.</summary>
    public const byte Transparent = 13;

    private readonly byte[] _under = new byte[Cell * Cell]; // DS:9DB8

    /// <summary>The marker's cell (column, row) for the party's overland square: ($0025 + 1, $0026 + 1).</summary>
    public static (int Column, int Row) CellOf(EclMemory m) =>
        (m.PodGlobals[PodExplore.OverlandXByte] + 1, m.PodGlobals[PodExplore.OverlandYByte] + 1);

    /// <summary><c>tpov_00ff:0000</c> (PoD): saves the cell under the marker and draws <paramref name="marker"/> (64
    /// chunky pixels) over it, <paramref name="transparent"/> left showing the map.</summary>
    public void Draw(IndexedFrame screen, EclMemory m, ReadOnlySpan<byte> marker, byte transparent = Transparent)
    {
        var (c, r) = CellOf(m);
        int x0 = c * Cell, y0 = r * Cell;
        Span<byte> composed = stackalloc byte[Cell * Cell];
        for (int i = 0; i < Cell * Cell; i++)
        {
            int x = x0 + i % Cell, y = y0 + i / Cell;
            _under[i] = x < screen.Width && y < screen.Height ? screen.Pixels[y * screen.Width + x] : (byte)0; // root:28f4
            composed[i] = i < marker.Length && marker[i] != transparent ? marker[i] : _under[i];             // root:23f4 × 2
        }
        Put(screen, x0, y0, composed); // root:2b1b
    }

    /// <summary><c>tpov_00ff:00cc</c> (PoD): the saved cell put back at the party's (current) square.</summary>
    public void Erase(IndexedFrame screen, EclMemory m)
    {
        var (c, r) = CellOf(m);
        Put(screen, c * Cell, r * Cell, _under);
    }

    private static void Put(IndexedFrame screen, int x0, int y0, ReadOnlySpan<byte> cell)
    {
        for (int i = 0; i < Cell * Cell; i++)
        {
            int x = x0 + i % Cell, y = y0 + i / Cell;
            if (x < screen.Width && y < screen.Height)
                screen.Pixels[y * screen.Width + x] = cell[i];
        }
    }
}

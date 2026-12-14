using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls PoD's burst <c>tpov_00ec:3b46</c> makes (<see cref="PodBurst.Run"/>), in its order.</summary>
public interface IPodBurstHost
{
    /// <summary>PoD <c>tpov_0135:0a4d</c>(x, y, 0xFF, 8) in the order pushed: the view on the aimed square, redrawn.</summary>
    void View(byte x, byte y);
    /// <summary>Root 05A0:0000(sound): the sound.</summary>
    void Sound(byte sound);
    /// <summary>PoD <c>tpov_00ec:1cbc</c>(set, a, b, c) in the order pushed: a frame of picture set <c>set</c> loaded
    /// into DS:AEE0 (<see cref="IPodMissileHost.Frame"/>; b the item, by the pattern of <c>root:3d50</c>).</summary>
    void Frame(byte set, byte a, byte b, byte c);
    /// <summary>Root <c>24f0</c>(column, row, item, 1, DS:AEE0, DS:8836) in the order pushed: item <paramref name="item"/>
    /// of DS:AEE0 drawn masked at 8-pixel cell (<paramref name="column"/>, <paramref name="row"/>) of the screen buffer.</summary>
    void Draw(int column, int row, byte item);
    /// <summary>Root <c>2d2d</c>: the screen buffer's changed rows flushed (<see cref="Explore.PodScreenBuffer.Flush"/>).</summary>
    void Flush();
}

/// <summary>
/// PoD <c>tpov_00ec:3b46(rings, set, sound)</c> (pushed in that order), the burst round the aimed square DS:AE5B / AE5C (x, y), read s185 and
/// confirmed under emulation (<c>pod_flight_picture_oracle.py</c> "bursts"). Callers: the spells
/// <c>tpov_00bb:121c</c> (five calls) and <c>:5eb8</c> (1, 0x17, DS:3E00).
/// <list type="number">
/// <item>The view on (x, y) (<c>tpov_0135:0a4d</c>), the sound, then four frames of picture set <c>set</c> into DS:AEE0:
/// <c>tpov_00ec:1cbc</c>(set, 0, 0, 0), (set, 0, 1, 1), (set, 1, 2, 0), (set, 1, 3, 1) in the order pushed.</item>
/// <item>Where the view cannot centre the square, an offset in cells: x &lt; 3 → (x − 3) · 3, x &gt; 0x2E → (x − 0x2E) · 3;
/// y &lt; 3 → (y − 3) · 3, y &gt; 0x15 → (y − 0x15) · 3 (signed bytes; the view's 7 × 7 squares, 3 cells each).</item>
/// <item>Rings r = 1 .. rings · 3 + 1 (a byte: rings · 3 + 1 = 0 draws none). Each ring: for k = 2r − 2 (a byte) down to 0:
/// θ = Random · 2 · π (Turbo Pascal Reals, <see cref="TurboPascalReal"/>), column = Trunc(Cos θ · r) + the x offset,
/// row = Trunc(Sin θ · r) + the y offset (both bytes); when both are within −9 .. 9 a random item (Random(4)) is drawn
/// masked at cell (column + 9, row + 9). After each ring the flush (root <c>2d2d</c>).</item>
/// <item>The view on (x, y) again.</item>
/// </list>
/// </summary>
public static class PodBurst
{
    /// <summary>2.0 and π as the program's constants (CS-immediate Reals at <c>tpov_00ec:3c81</c> / <c>:3c8d</c>).</summary>
    public static readonly Real48 Two = new(0x0082, 0, 0), Pi = new(0x2182, 0xDAA2, 0x490F);

    /// <summary>PoD <c>tpov_00ec:3b46(rings, set, sound)</c> on the aimed square (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static void Run(IPodBurstHost host, TurboPascalRandom random, byte sound, byte set, byte rings, byte x, byte y)
    {
        host.View(x, y);
        host.Sound(sound);
        host.Frame(set, 0, 0, 0);
        host.Frame(set, 0, 1, 1);
        host.Frame(set, 1, 2, 0);
        host.Frame(set, 1, 3, 1);
        sbyte offX = 0, offY = 0;
        if ((sbyte)x < 3)
            offX = (sbyte)(((sbyte)x - 3) * 3);
        else if ((sbyte)x > 0x2E)
            offX = (sbyte)(((sbyte)x - 0x31 + 3) * 3);
        if ((sbyte)y < 3)
            offY = (sbyte)(((sbyte)y - 3) * 3);
        else if ((sbyte)y > 0x15)
            offY = (sbyte)(((sbyte)y - 0x18 + 3) * 3);
        byte last = (byte)(rings * 3 + 1);
        for (int r = 1; r <= last; r++)
        {
            var radius = TurboPascalReal.FromLongint(r);
            for (int k = (byte)(r * 2 - 2); k >= 0; k--)
            {
                var theta = TurboPascalReal.Mul(TurboPascalReal.Mul(TurboPascalReal.Random(random), Two), Pi);
                sbyte col = (sbyte)(TurboPascalReal.Trunc(TurboPascalReal.Mul(TurboPascalReal.Cos(theta), radius)) + offX);
                sbyte row = (sbyte)(TurboPascalReal.Trunc(TurboPascalReal.Mul(TurboPascalReal.Sin(theta), radius)) + offY);
                if (col >= -9 && col <= 9 && row >= -9 && row <= 9)
                {
                    byte item = (byte)random.Next(4);
                    host.Draw(col + 9, row + 9, item);
                }
            }
            host.Flush();
        }
        host.View(x, y);
    }
}

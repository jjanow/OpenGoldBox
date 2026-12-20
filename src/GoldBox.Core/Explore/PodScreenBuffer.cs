namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's three screen primitives in VGA (DS:8834 = 2; read s185, confirmed under emulation by
/// <c>tools/scripts/pod_screen_buffer_oracle.py</c>, <c>PodScreenBufferProgramTests</c>). They work on the VGA segment
/// A000 as 16-bit offsets (a Move with DI wrapping at 64 KB; the first 64,000 bytes are the 320 × 200 screen).
/// <list type="bullet">
/// <item><see cref="Grab"/> PoD <c>root:28f4</c>(column, row, var picture): the picture's rows × (groups · 8) pixels read
/// from the screen at 8-pixel cell (column, row) into its data (+0x1B), row by row.</item>
/// <item><see cref="Put"/> PoD <c>root:2b1b</c>(column, row, picture): the reverse, straight to the screen (the dirty
/// rows are not touched).</item>
/// <item><see cref="Flush"/> PoD <c>root:2d2d</c>: the screen buffer DS:8836 (a picture, its pixels from +0x1B) copied to
/// the screen for each of the 168 buffer rows r marked in DS:884E: bytes DS:8A46[r] .. DS:8B96[r] of the buffer to
/// offset (r + 8) · 320 + DS:88F6[r] + 8 (the buffer's origin is pixel (8, 8)); then DS:884E := 0, DS:8A46 := 0xFFFF,
/// DS:8B96 := 0 (DS:88F6 kept); the mouse hidden around it (root <c>6e21</c> / <c>6e00</c>).</item>
/// </list>
/// A span shorter than the segment (a 320 × 200 frame) reads 0 past its end and drops writes there (the VGA memory
/// past the screen holds whatever was put there last; presentation, s193). A nil picture makes 28f4 / 2b1b do nothing. EGA (DS:8834 = 0, the planes through ports 3C4 / 3CE) and Tandy (1)
/// branches: not ported (the Client draws VGA). The Client redraws whole frames, so the flush's effect is that the
/// buffer's marked spans reach the screen; the dirty marks are made by the masked draws (root <c>4355</c>, EGA, and the
/// VGA composers).
/// </summary>
public static class PodScreenBuffer
{
    /// <summary>The VGA segment's size: offsets wrap here.</summary>
    public const int Segment = 0x10000;
    /// <summary>The screen buffer rows the dirty tables cover (DS:884E, 168 bytes; the words DS:88F6 / 8A46 / 8B96).</summary>
    public const int Rows = 168;
    public const int Width = 320;

    /// <summary>PoD <c>root:28f4</c> (VGA): <paramref name="data"/> (rows × groups · 8) := the screen's pixels at cell
    /// (<paramref name="column"/>, <paramref name="row"/>): source offset row · 0xA00 + column · 8, + 320 per row.</summary>
    public static void Grab(ReadOnlySpan<byte> vram, int column, int row, Span<byte> data, int rows, int groups)
    {
        int w = groups * 8;
        ushort at = (ushort)(row * 0xA00 + column * 8);
        for (int y = 0; y < rows; y++, at = (ushort)(at + Width))
            for (int x = 0; x < w; x++)
            {
                int o = (ushort)(at + x);
                data[y * w + x] = o < vram.Length ? vram[o] : (byte)0;
            }
    }

    /// <summary>PoD <c>root:2b1b</c> (VGA): the picture's rows put at cell (<paramref name="column"/>,
    /// <paramref name="row"/>): offset column · 8 + (row · 8 + y) · 320 per row y (16-bit).</summary>
    public static void Put(Span<byte> vram, int column, int row, ReadOnlySpan<byte> data, int rows, int groups)
    {
        int w = groups * 8;
        for (int y = 0; y < rows; y++)
        {
            ushort at = (ushort)(column * 8 + (row * 8 + y) * Width);
            for (int x = 0; x < w; x++)
                if ((ushort)(at + x) < vram.Length)
                    vram[(ushort)(at + x)] = data[y * w + x];
        }
    }

    /// <summary>PoD <c>root:2d2d</c> (VGA) on the buffer's pixels <paramref name="buffer"/> (DS:8836 + 0x1B) and the
    /// tables: count = DS:8B96[r] − DS:8A46[r] + 1 (16-bit) bytes per marked row; then the tables reset. A count past the
    /// buffer reads what follows it in the program (machine artifact, s193): here the copy stops at the buffer's end.</summary>
    public static void Flush(Span<byte> vram, ReadOnlySpan<byte> buffer, Span<byte> dirty, ReadOnlySpan<ushort> startX,
        Span<ushort> from, Span<ushort> to)
    {
        for (int r = 0; r < Rows; r++)
        {
            if (dirty[r] == 0)
                continue;
            int count = (ushort)(to[r] - from[r] + 1);
            ushort dst = (ushort)((r + 8) * Width + startX[r] + 8);
            for (int i = 0; i < count; i++)
            {
                int src = (ushort)(from[r] + i);
                if (src >= buffer.Length)
                    break;
                if ((ushort)(dst + i) < vram.Length)
                    vram[(ushort)(dst + i)] = buffer[src];
            }
        }
        dirty[..Rows].Clear();
        from[..Rows].Fill(0xFFFF);
        to[..Rows].Clear();
    }
}

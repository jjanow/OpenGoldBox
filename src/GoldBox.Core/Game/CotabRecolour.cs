using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse's picture recolour <c>root:3853(frame, random, index, to, from)</c> (read s116), ported whole: for each colour i
/// of the 16-byte list <c>from</c> whose <c>to</c> entry differs, every pixel of that colour in the frame (as it was
/// before the call: the routine reads the frame and writes a copy, then moves the copy back over the frame, so the
/// change is <b>in place</b> and adds up over calls) becomes <c>to[i]</c>; with <c>random</c> only some of them, drawn
/// from the game's generator in the video mode's own way. The end game calls it through the PIC frame draw
/// <c>tpov_0110:000a</c> with $4CFF ≠ 0 (the spirit, PIC 0x4D), as <c>(frame, 1, 0, DS:0AAA, DS:0A9A)</c>
/// (<see cref="CotabEndGame.SpiritRecolour"/>), on <b>every</b> redraw of <c>tpov_00ac:0b79</c>'s clock loop. The
/// frame layouts (DS:5000):
/// <list type="bullet">
/// <item>1 EGA: per row, groups of 8 pixels as 4 plane bytes (plane k = colour bit k, DS:2590 = 1 2 4 8; bit 7 the
/// left pixel); per group one mask Random(256) and Random(256), so each matching pixel changes with chance 1 in 4.</item>
/// <item>2 Tandy: 2 pixels a byte (high nibble first); each matching pixel draws Random(4) and changes on a 0.</item>
/// <item>0 CGA: 4 pixels a byte (2 bits, the masks DS:2587 C0 30 0C 03 and values DS:2594); the colour's 2-bit value is
/// the frame's own nibble map at +9 (<c>root:22db</c>: byte c / 2, the low nibble for an odd c); Random(4) per matching
/// pixel.</item>
/// </list>
/// The routine also leaves DS:7761 = the frame index (0). Matched under unicorn (<c>cotab_endgame_oracle.py</c> kind
/// <c>recolour</c>, CotabFireworksProgramTests).
/// </summary>
public static class CotabRecolour
{
    private static ReadOnlySpan<byte> CgaMasks => [0xC0, 0x30, 0x0C, 0x03];

    /// <summary>
    /// DS:2594: the 2-bit value v at pixel k of a CGA byte, v·4 + k (v = 0..3); a map nibble of 4..15 reads on into the
    /// program's next initialised data (START image, DS:25A4..25D3, kept here as it is).
    /// </summary>
    private static ReadOnlySpan<byte> CgaValues =>
    [
        0x00, 0x00, 0x00, 0x00, 0x40, 0x10, 0x04, 0x01, 0x80, 0x20, 0x08, 0x02, 0xC0, 0x30, 0x0C, 0x03,
        0x00, 0x11, 0x22, 0x12, 0x01, 0x21, 0x30, 0x33, 0xFF, 0x00, 0x00, 0x00, 0x01, 0x00, 0x02, 0x00,
        0x03, 0x00, 0x04, 0x00, 0x05, 0x00, 0x06, 0x00, 0x07, 0x00, 0x08, 0x00, 0x09, 0x00, 0x0A, 0x00,
        0x0B, 0x00, 0x0C, 0x00, 0x0D, 0x00, 0x0E, 0x00, 0x0F, 0x00, 0x17, 0x49, 0x6E, 0x73, 0x65, 0x72,
    ];

    private static byte CgaColour(ReadOnlySpan<byte> map, int c) => (c & 1) != 0 ? (byte)(map[c >> 1] & 0xF) : (byte)(map[c >> 1] >> 4);

    /// <summary>
    /// The frame's data <paramref name="data"/> (<paramref name="rows"/> × <paramref name="width"/> units of 8 pixels, the
    /// frame header's +0 / +2) recoloured in place in <paramref name="video"/>'s layout; <paramref name="cgaMap"/> is the
    /// header's 8 bytes at +9 (CGA only).
    /// </summary>
    public static void Recolour(byte video, Span<byte> data, int rows, int width, ReadOnlySpan<byte> cgaMap,
        ReadOnlySpan<byte> from, ReadOnlySpan<byte> to, bool random, TurboPascalRandom rnd)
    {
        var orig = data.ToArray();
        for (int i = 0; i < 16; i++)
        {
            if (from[i] == to[i])
                continue;
            int at = 0;
            switch (video)
            {
                case 0:
                {
                    int bytes = width * 2;
                    for (int r = 0; r < rows; r++)
                        for (int b = 0; b < bytes; b++, at++)
                            for (int k = 0; k < 4; k++)
                                if ((orig[at] & CgaMasks[k]) == CgaValues[CgaColour(cgaMap, from[i]) * 4 + k]
                                    && (!random || rnd.Next(4) == 0))
                                    data[at] = (byte)((data[at] & ~CgaMasks[k]) | CgaValues[CgaColour(cgaMap, to[i]) * 4 + k]);
                    break;
                }
                case 1:
                {
                    Span<byte> want = stackalloc byte[4];
                    for (int k = 0; k < 4; k++)
                        want[k] = (byte)((from[i] & (1 << k)) == 0 ? 0xFF : 0);
                    for (int r = 0; r < rows; r++)
                        for (int g = 0; g < width; g++, at += 4)
                        {
                            byte m = 0xFF;
                            if (random)
                            {
                                byte b4 = (byte)rnd.Next(0x100);
                                byte b5 = (byte)rnd.Next(0x100);
                                m = (byte)(b5 & b4);
                            }
                            for (int k = 0; k < 4; k++)
                                m = (byte)((orig[at + k] ^ want[k]) & m);
                            for (int k = 0; k < 4; k++)
                                data[at + k] = (to[i] & (1 << k)) == 0 ? (byte)(data[at + k] & ~m) : (byte)(data[at + k] | m);
                        }
                    break;
                }
                case 2:
                {
                    int bytes = width * 4;
                    byte hiFrom = (byte)(from[i] << 4), hiTo = (byte)(to[i] << 4);
                    for (int r = 0; r < rows; r++)
                        for (int b = 0; b < bytes; b++, at++)
                        {
                            if ((orig[at] & 0xF0) == hiFrom && (!random || rnd.Next(4) == 0))
                                data[at] = (byte)((data[at] & 0x0F) | hiTo);
                            if ((orig[at] & 0x0F) == from[i] && (!random || rnd.Next(4) == 0))
                                data[at] = (byte)((data[at] & 0xF0) | to[i]);
                        }
                    break;
                }
            }
        }
    }

    /// <summary>Chunky pixels (one colour a byte, rows of <paramref name="width8"/> × 8) to the EGA frame layout.</summary>
    public static byte[] ToPlanar(ReadOnlySpan<byte> chunky, int rows, int width8)
    {
        var p = new byte[rows * width8 * 4];
        for (int r = 0; r < rows; r++)
            for (int g = 0; g < width8; g++)
                for (int b = 0; b < 8; b++)
                {
                    byte c = chunky[r * width8 * 8 + g * 8 + b];
                    for (int k = 0; k < 4; k++)
                        if ((c & (1 << k)) != 0)
                            p[(r * width8 + g) * 4 + k] |= (byte)(0x80 >> b);
                }
        return p;
    }

    /// <summary>The EGA frame layout back to chunky pixels.</summary>
    public static void FromPlanar(ReadOnlySpan<byte> planar, Span<byte> chunky, int rows, int width8)
    {
        for (int r = 0; r < rows; r++)
            for (int g = 0; g < width8; g++)
                for (int b = 0; b < 8; b++)
                {
                    int c = 0;
                    for (int k = 0; k < 4; k++)
                        if ((planar[(r * width8 + g) * 4 + k] & (0x80 >> b)) != 0)
                            c |= 1 << k;
                    chunky[r * width8 * 8 + g * 8 + b] = (byte)c;
                }
    }

    /// <summary>The identity list DS:0A9A (0..15), the <c>from</c> of the spirit's recolour.</summary>
    public static ReadOnlySpan<byte> Identity => [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    /// <summary>
    /// The spirit's recolour on chunky pixels (EGA, the Client's art): <see cref="Recolour"/> with
    /// <see cref="Identity"/> → <see cref="CotabEndGame.SpiritRecolour"/>, random, in place.
    /// </summary>
    public static void Spirit(Span<byte> chunky, int rows, int width8, TurboPascalRandom rnd)
    {
        var planar = ToPlanar(chunky, rows, width8);
        Recolour(1, planar, rows, width8, default, Identity, CotabEndGame.SpiritRecolour, true, rnd);
        FromPlanar(planar, chunky, rows, width8);
    }
}

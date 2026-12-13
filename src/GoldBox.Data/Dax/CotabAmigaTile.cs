using System.Buffers.Binary;

namespace GoldBox.Data.Dax;

/// <summary>The encodings of a "TILE" entry (the low nibble of its mode byte).</summary>
public enum CotabAmigaTileKind
{
    Planar = 0,
    Masked = 1,
    PackBits = 2,
    Sparse = 3,
    Palette = 8,
    Composite = 9,
}

/// <summary>
/// One entry of a Curse Amiga "TILE" library (docs/re/cotab-amiga-art.md §3; drawn by the program's
/// <c>h0:3b9c8</c>). Big-endian 8-byte header: u16 height, i16 row offset, i16 column offset (both subtracted from
/// the draw position, <c>h0:3bc1e</c>), u8 row bytes (width = 8 × row bytes), u8 mode (low nibble the
/// <see cref="CotabAmigaTileKind"/>, bit 7 <see cref="RowInterleaved"/>, bits 4–6 not read by the drawer).
/// Pixels decode to colour indices 0–15, <see cref="Transparent"/> where a masked or sparse picture leaves the
/// screen alone. Four planes (the screen depth), plane k = bit k.
/// <para>
/// Pools of Darkness Amiga v1.0 (docs/re/pod-amiga-art.md section 1): a mode whose high nibble is 0xE has <b>five</b>
/// planes (colours 0–31; the PoD drawer <c>h0:4024e</c> reads the plane count from that nibble: 0 → 4, 0xE → 5), its
/// PackBits rows always hold the five plane rows in turn (<c>h0:4011a</c>) and its palette entry 32 colours. No Curse or
/// SotSB tile has that nibble (theirs are 0x0_, 0x82 and 0xD2).
/// </para>
/// </summary>
public sealed class CotabAmigaTile
{
    public const int HeaderSize = 8;
    public const int Planes = 4;
    public const byte Transparent = 0xFF;

    public required int Height { get; init; }
    public required int RowOffset { get; init; }
    public required int ColumnOffset { get; init; }
    public required int RowBytes { get; init; }
    public required int Mode { get; init; }
    public CotabAmigaTileKind Kind => (CotabAmigaTileKind)(Mode & 0x0F);
    /// <summary>Mode bit 7: a PackBits picture's rows hold four plane rows in turn, not 4-bit chunky pixels.</summary>
    public bool RowInterleaved => (Mode & 0x80) != 0;
    /// <summary>Mode high nibble 0xE: a five-plane PoD Amiga tile (PoD h0:4024e; see the class remarks).</summary>
    public bool FivePlanes => (Mode & 0xF0) == 0xE0;
    /// <summary>The planes the picture is stored in: 5 for a <see cref="FivePlanes"/> tile, else <see cref="Planes"/>.</summary>
    public int PlaneCount => FivePlanes ? 5 : Planes;
    public int Width => RowBytes * 8;
    /// <summary>The entry's bytes after the header.</summary>
    public required byte[] Payload { get; init; }

    public static CotabAmigaTile Parse(ReadOnlySpan<byte> e)
    {
        if (e.Length < HeaderSize)
            throw new DaxFormatException("Curse Amiga tile: header past the end");
        return new CotabAmigaTile
        {
            Height = BinaryPrimitives.ReadUInt16BigEndian(e),
            RowOffset = BinaryPrimitives.ReadInt16BigEndian(e[2..]),
            ColumnOffset = BinaryPrimitives.ReadInt16BigEndian(e[4..]),
            RowBytes = e[6],
            Mode = e[7],
            Payload = e[HeaderSize..].ToArray(),
        };
    }

    /// <summary>
    /// A palette entry's colours as 8-bit RGB (16 on the disks, one entry has none): each stored byte becomes the
    /// 4-bit OCS level (v + 8) / 17 (<c>h0:3f2d6</c>, which loads 16), shown here as level × 17.
    /// </summary>
    public byte[] PaletteRgb()
    {
        if (Kind != CotabAmigaTileKind.Palette)
            throw new DaxFormatException("Curse Amiga tile: not a palette");
        var rgb = new byte[Math.Min(FivePlanes ? 96 : 48, Payload.Length / 3 * 3)];
        for (int i = 0; i < rgb.Length; i++)
            rgb[i] = (byte)((Payload[i] + 8) / 17 * 17);
        return rgb;
    }

    /// <summary>Decodes a picture to Width × Height colour indices (row-major), <see cref="Transparent"/> for holes.</summary>
    public byte[] Decode()
    {
        int w = Width, h = Height, wb = RowBytes;
        var px = new byte[w * h];
        var p = Payload;
        int plane = wb * h, n = PlaneCount;
        switch (Kind)
        {
            case CotabAmigaTileKind.Planar when !RowInterleaved || FivePlanes:
                Need(n * plane);
                FromPlanes(px, k => p.AsSpan(k * plane, plane), wb, h, n);
                break;
            case CotabAmigaTileKind.Masked when !RowInterleaved || FivePlanes:
                Need((n + 1) * plane);
                FromPlanes(px, k => p.AsSpan((k + 1) * plane, plane), wb, h, n);
                for (int i = 0; i < px.Length; i++)
                    if ((p[i / 8] >> (7 - i % 8) & 1) != 0) // stored mask: 1 = hole (the program inverts it, h0:3b6aa)
                        px[i] = Transparent;
                break;
            case CotabAmigaTileKind.PackBits:
                DecodePackBits(px);
                break;
            case CotabAmigaTileKind.Sparse when !RowInterleaved || FivePlanes:
                DecodeSparse(px);
                break;
            default:
                throw new DaxFormatException($"Curse Amiga tile: mode {Mode:X2} has no picture decoder");
        }
        return px;
    }

    private void Need(int n)
    {
        if (Payload.Length < n)
            throw new DaxFormatException($"Curse Amiga tile: {Payload.Length} bytes, mode {Mode:X2} needs {n}");
    }

    private static void FromPlanes(byte[] px, Func<int, ReadOnlySpan<byte>> plane, int wb, int h, int planes = Planes)
    {
        int w = wb * 8;
        for (int k = 0; k < planes; k++)
        {
            var pl = plane(k);
            for (int i = 0; i < w * h; i++)
                if ((pl[i / 8] >> (7 - i % 8) & 1) != 0)
                    px[i] |= (byte)(1 << k);
        }
    }

    /// <summary>
    /// Mode 2 (<c>h0:3b89c</c>): each row is PackBits-unpacked (<c>h0:406ce</c>, a fresh count per row) to 4 × row
    /// bytes: 4-bit chunky pixels, high nibble first (turned into planes by <c>h0:405a0</c>), or with bit 7 the four
    /// plane rows in turn.
    /// </summary>
    private void DecodePackBits(byte[] px)
    {
        int n = PlaneCount, wb = RowBytes, w = Width, rowLen = n * wb;
        var row = new byte[rowLen + 130];
        int si = 0;
        for (int y = 0; y < Height; y++)
        {
            si = UnpackBits(Payload, si, row, rowLen);
            if (RowInterleaved || FivePlanes)
            {
                for (int x = 0; x < w; x++)
                {
                    int c = 0;
                    for (int k = 0; k < n; k++)
                        c |= (row[k * wb + x / 8] >> (7 - x % 8) & 1) << k;
                    px[y * w + x] = (byte)c;
                }
            }
            else
                for (int x = 0; x < w; x++)
                    px[y * w + x] = (byte)(x % 2 == 0 ? row[x / 2] >> 4 : row[x / 2] & 0x0F);
        }
    }

    /// <summary>
    /// PackBits as the program runs it (<c>h0:406ce</c>): a control byte c ≥ 0 copies c + 1 bytes, c &lt; 0 repeats the
    /// next byte −c + 1 times (0x80 included, 129 times), until at least <paramref name="count"/> bytes are out.
    /// </summary>
    public static int UnpackBits(ReadOnlySpan<byte> src, int si, Span<byte> dst, int count)
    {
        int o = 0;
        while (o < count)
        {
            if (si >= src.Length)
                throw new DaxFormatException("Curse Amiga PackBits: stream ends early");
            int c = src[si++];
            if (c < 0x80)
            {
                if (si + c + 1 > src.Length || o + c + 1 > dst.Length)
                    throw new DaxFormatException("Curse Amiga PackBits: literal past the end");
                src.Slice(si, c + 1).CopyTo(dst[o..]);
                si += c + 1;
                o += c + 1;
            }
            else
            {
                int n = (byte)-(sbyte)c;
                n = (n == 0 ? 0x80 : n) + 1;
                if (si >= src.Length || o + n > dst.Length)
                    throw new DaxFormatException("Curse Amiga PackBits: run past the end");
                dst.Slice(o, n).Fill(src[si++]);
                o += n;
            }
        }
        return si;
    }

    /// <summary>
    /// Mode 3 (<c>h0:3b65e</c>, <c>h0:3f57e</c>): u16 control length, u16 plane length, the control bytes, then four
    /// planes of that length. The control stream, read again for each plane, runs row by row in byte columns:
    /// 00 ends the row; 00nnnnnn skips n bytes; 01nnnnnn draws n plane bytes through the next n control bytes as masks
    /// (bit 1 = drawn); 10nnnnnn repeats one plane byte n times; 11nnnnnn copies n plane bytes.
    /// </summary>
    private void DecodeSparse(byte[] px)
    {
        var p = Payload;
        Need(4);
        int ctlLen = BinaryPrimitives.ReadUInt16BigEndian(p);
        int planeLen = BinaryPrimitives.ReadUInt16BigEndian(p.AsSpan(2));
        int np = PlaneCount;
        Need(4 + ctlLen + np * planeLen);
        int wb = RowBytes, w = Width, h = Height;
        var opaque = new byte[wb * h];
        var planes = new byte[np][];
        for (int k = 0; k < np; k++)
        {
            var dst = planes[k] = new byte[wb * h];
            int ci = 4, di = 4 + ctlLen + k * planeLen, end = di + planeLen;
            for (int y = 0; y < h; y++)
            {
                int x = 0;
                while (true)
                {
                    if (ci >= 4 + ctlLen)
                        throw new DaxFormatException("Curse Amiga sparse tile: control stream ends early");
                    int c = p[ci++], n = c & 0x3F;
                    if (c == 0)
                        break;
                    if (x + n > wb)
                        throw new DaxFormatException($"Curse Amiga sparse tile: row {y} runs past {wb} bytes");
                    switch (c >> 6)
                    {
                        case 0:
                            break;
                        case 1:
                            for (int i = 0; i < n; i++)
                            {
                                byte m = p[ci++];
                                Check(di, end);
                                dst[y * wb + x + i] = (byte)(p[di++] & m);
                                if (k == 0) opaque[y * wb + x + i] = m;
                            }
                            break;
                        case 2:
                            Check(di, end);
                            byte b = p[di++];
                            for (int i = 0; i < n; i++)
                            {
                                dst[y * wb + x + i] = b;
                                if (k == 0) opaque[y * wb + x + i] = 0xFF;
                            }
                            break;
                        default:
                            for (int i = 0; i < n; i++)
                            {
                                Check(di, end);
                                dst[y * wb + x + i] = p[di++];
                                if (k == 0) opaque[y * wb + x + i] = 0xFF;
                            }
                            break;
                    }
                    x += n;
                }
            }
        }
        FromPlanes(px, k => planes[k], wb, h, np);
        for (int i = 0; i < px.Length; i++)
            if ((opaque[i / 8] >> (7 - i % 8) & 1) == 0)
                px[i] = Transparent;
    }

    private static void Check(int di, int end)
    {
        if (di >= end)
            throw new DaxFormatException("Curse Amiga sparse tile: plane data ends early");
    }
}

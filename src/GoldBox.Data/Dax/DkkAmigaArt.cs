namespace GoldBox.Data.Dax;

/// <summary>
/// Death Knights of Krynn Amiga v1.0's picture files (docs/re/dkk-amiga-art.md): Champions of Krynn's containers, unpackers and
/// layouts (<see cref="CokAmigaArt"/>) with three changes. Every still has five planes and its own 32 colours, the wall
/// tiles too; an animated picture's header has room for ten frames (94 bytes, <c>h49:7a0</c>); SPRIT's later frames are
/// whole pictures, not changes to the first (<c>h49:cf0</c>).
/// </summary>
public static class DkkAmigaArt
{
    /// <summary>Bytes of an animated picture's unpacked header.</summary>
    public const int SequenceHeader = 94;

    /// <summary>The see-through pen of every family that has one (<c>h25:99e</c>'s callers, <c>h49:90a</c>).</summary>
    public const byte Hole = 16;

    /// <summary>The EGA colour that pens 17 to 31 stand for on every picture; pen 0 is black. Pens 1 to 15 are each picture's own.</summary>
    private static ReadOnlySpan<byte> EgaPens => [8, 7, 15, 4, 5, 6, 2, 1, 9, 10, 11, 12, 13, 14, 3];

    /// <summary>The EGA colour of a pen, or null for the see-through pen and a picture's own (1 to 16).</summary>
    public static byte? Ega(byte pen) => pen == 0 ? (byte)0 : pen is > Hole and < 32 ? EgaPens[pen - Hole - 1] : null;

    /// <summary>The pictures of a <c>.DAA</c> container by id; <paramref name="fileName"/> tells the animated files apart.</summary>
    public static IReadOnlyList<(int Id, CokAmigaPicture? Picture)> Read(string fileName, ReadOnlySpan<byte> file)
    {
        var name = Path.GetFileName(fileName).ToUpperInvariant();
        // The name only picks the layout: under its own, CoK's reader would take 8X8D's tiles for four planes without colours.
        return CokAmigaArt.Read(name.StartsWith("8X8", StringComparison.Ordinal) ? "TILES" : name, file, SequenceHeader,
            deltas: !name.StartsWith("SPRIT", StringComparison.Ordinal));
    }

    /// <summary>A picture's items cut into tiles of <paramref name="width"/> pixels, left to right (8X8D holds 64 tiles in a row).</summary>
    public static List<byte[]> Tiles(CokAmigaPicture p, int width)
    {
        if (width <= 0 || p.Width % width != 0)
            throw new DaxFormatException($"DKoK Amiga picture: {p.Width} pixels do not divide into tiles of {width}");
        var o = new List<byte[]>();
        foreach (var item in p.Frames[0])
            for (int x0 = 0; x0 < p.Width; x0 += width)
            {
                var px = new byte[width * p.Height];
                for (int y = 0; y < p.Height; y++)
                    item.AsSpan(y * p.Width + x0, width).CopyTo(px.AsSpan(y * width));
                o.Add(px);
            }
        return o;
    }
}

using System.Buffers.Binary;

namespace GoldBox.Data.Dax;

/// <summary>
/// Gateway to the Savage Frontier's picture blocks (docs/re/gtsf-art.md): the DaxBlock header up to the item count, then a flag byte.
/// With none of the bits of <see cref="PlainMask"/> set there is no flag: the 8-byte CGA map and packed nibbles follow, as in every other game
/// (<c>tpov_0149:044b</c>). Else bit 0 = an 8-byte CGA map, bit 1 = a 16-byte EGA map, bit 3 = 24 bytes of colours 16–31, in that order, and with
/// bit 2 each row is five bit planes of width / 8 bytes, plane 0 first (<c>tpov_0149:09aa</c>).
/// </summary>
public sealed partial class DaxPicture
{
    /// <summary>The flag byte's bits that say it is one (<c>tpov_0149:044b</c> tests 0xCC).</summary>
    public const byte PlainMask = 0xCC;
    public const byte CgaMapBit = 1, EgaMapBit = 2, PlanesBit = 4, ColoursBit = 8;

    /// <summary>Gateway: the flag byte, or null for a plain 16-colour block.</summary>
    public byte? Flag { get; init; }
    /// <summary>Gateway: the CGA map, EGA map and colours after the flag, as stored (those the flag names).</summary>
    public byte[]? Maps { get; init; }

    private static int MapsLength(byte flag) => ((flag & CgaMapBit) != 0 ? 8 : 0) + ((flag & EgaMapBit) != 0 ? 16 : 0) + ((flag & ColoursBit) != 0 ? 24 : 0);

    /// <summary>
    /// The picture's own colours 16–31 as RGB triplets, or null when it brings none. Colour 16 + i has its guns in bytes 3i, 3i + 1, 3i + 2 (R, G, B):
    /// the low nibbles are colours 16–23, the high ones 24–31. The program loads nibble × 4 into the 6-bit DAC. The upload at
    /// <c>tpov_0150:17ce</c> starts at colour 18; 16 and 17 are the same two golds in every file and the running game shows them so (title page 4).
    /// </summary>
    public byte[]? OwnColours
    {
        get
        {
            if (Flag is not { } flag || (flag & ColoursBit) == 0 || Maps is not { } maps)
                return null;
            var raw = maps.AsSpan(maps.Length - 24);
            var rgb = new byte[48];
            for (int i = 0; i < 48; i++)
            {
                int six = (i < 24 ? raw[i] & 15 : raw[i - 24] >> 4) * 4;
                rgb[i] = (byte)(six << 2 | six >> 4);
            }
            return rgb;
        }
    }

    /// <summary>One block of Gateway's at <paramref name="offset"/>, plain or with planes; <paramref name="end"/> is the byte after it.</summary>
    public static DaxPicture DecodePlanes(ReadOnlySpan<byte> b, int offset, out int end)
    {
        const int head = 9;
        if (b.Length - offset < head + 1)
            throw new DaxFormatException("picture header past the end");
        byte flag = b[offset + head];
        if ((flag & PlainMask) == 0)
            return Decode(b, offset, out end);
        int h = BinaryPrimitives.ReadUInt16LittleEndian(b[offset..]), w8 = BinaryPrimitives.ReadUInt16LittleEndian(b[(offset + 2)..]);
        int x = BinaryPrimitives.ReadInt16LittleEndian(b[(offset + 4)..]), y = BinaryPrimitives.ReadInt16LittleEndian(b[(offset + 6)..]);
        int n = b[offset + 8], row = w8 * ((flag & PlanesBit) != 0 ? 5 : 4), p = offset + head + 1, maps = MapsLength(flag);
        long size = (long)h * row;
        if (p + maps + n * size > b.Length || n > 0 && size * 2 > int.MaxValue)
            throw new DaxFormatException($"picture of {n} items {w8 * 8}×{h} past the end");
        var held = b.Slice(p, maps).ToArray();
        p += maps;
        var items = new List<byte[]>(n);
        for (int i = 0; i < n; i++)
        {
            var px = new byte[w8 * 8 * h];
            for (int r = 0, o = 0; r < h; r++, p += row)
                for (int c = 0; c < w8 * 8; c++, o++)
                    if ((flag & PlanesBit) == 0)
                        px[o] = (byte)((c & 1) == 0 ? b[p + c / 2] >> 4 : b[p + c / 2] & 15);
                    else
                        for (int plane = 0; plane < 5; plane++)
                            px[o] |= (byte)((b[p + plane * w8 + c / 8] >> (7 - (c & 7)) & 1) << plane);
            items.Add(px);
        }
        end = p;
        return new DaxPicture(w8 * 8, h, x, y, items) { Flag = flag, Maps = held };
    }

    private byte[] EncodeFlagged(byte flag)
    {
        int w8 = Width / 8, row = w8 * ((flag & PlanesBit) != 0 ? 5 : 4);
        var maps = Maps ?? [];
        if (maps.Length != MapsLength(flag))
            throw new DaxFormatException("the picture's maps do not fit its flag byte");
        var o = new byte[10 + maps.Length + Items.Count * Height * row];
        BinaryPrimitives.WriteUInt16LittleEndian(o, (ushort)Height);
        BinaryPrimitives.WriteUInt16LittleEndian(o.AsSpan(2), (ushort)w8);
        BinaryPrimitives.WriteInt16LittleEndian(o.AsSpan(4), (short)X);
        BinaryPrimitives.WriteInt16LittleEndian(o.AsSpan(6), (short)Y);
        o[8] = (byte)Items.Count;
        o[9] = flag;
        maps.CopyTo(o.AsSpan(10));
        int p = 10 + maps.Length;
        foreach (var px in Items)
            for (int r = 0, i = 0; r < Height; r++, p += row)
                for (int c = 0; c < Width; c++, i++)
                    if ((flag & PlanesBit) == 0)
                        o[p + c / 2] |= (byte)((c & 1) == 0 ? px[i] << 4 : px[i] & 15);
                    else
                        for (int plane = 0; plane < 5; plane++)
                            o[p + plane * w8 + c / 8] |= (byte)((px[i] >> plane & 1) << (7 - (c & 7)));
        return o;
    }

    /// <summary>
    /// The frames of a block of Gateway's: a lone picture, or an animation (u8 count, then u32 delay and picture per frame). The later frames of
    /// an animation are XOR deltas with no colours of their own: the first frame's hold (<c>tpov_011e:0166</c>).
    /// </summary>
    public static IReadOnlyList<DaxPicture> DecodePlaneFrames(ReadOnlySpan<byte> b, out bool animation)
    {
        animation = false;
        try
        {
            var one = DecodePlanes(b, 0, out int end);
            if (end == b.Length)
                return [one];
        }
        catch (DaxFormatException)
        {
            // Not a lone picture.
        }
        animation = true;
        if (b.Length < 1 || b[0] == 0)
            throw new DaxFormatException("neither a picture nor an animation");
        var frames = new List<DaxPicture>(b[0]);
        int p = 1;
        for (int i = 0; i < b[0]; i++)
        {
            if (p + 4 > b.Length)
                throw new DaxFormatException("animation past the end");
            uint delay = BinaryPrimitives.ReadUInt32LittleEndian(b[p..]);
            var f = DecodePlanes(b, p + 4, out p);
            frames.Add(new DaxPicture(f.Width, f.Height, f.X, f.Y, [.. f.Items]) { Delay = delay, Cga = f.Cga, Flag = f.Flag, Maps = f.Maps });
        }
        if (p != b.Length)
            throw new DaxFormatException($"animation block has {b.Length - p} bytes after its frames");
        return frames;
    }
}

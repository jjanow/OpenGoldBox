using System.Buffers.Binary;

namespace GoldBox.Data.Dqk;

/// <summary>What an art part's last header byte says (docs/re/survey-dqk.md section 5).</summary>
public enum DqkArtKind : byte
{
    /// <summary>Whole planes, every pixel drawn.</summary>
    Planar = 0x10,
    /// <summary>Two sets of planes: the AND mask (0xFF keeps the ground), then the pixels.</summary>
    Masked = 0x11,
    /// <summary>Runs; unpacked, each line holds its four planes one after the other.</summary>
    Packed = 0x12,
    /// <summary>Whole planes, 0xFF see-through.</summary>
    Keyed = 0x15,
    /// <summary>Skips and copies, plane by plane, line by line.</summary>
    Runs = 0x17,
    /// <summary>A colours entry, no picture.</summary>
    Colours = 0x18,
    /// <summary>Other parts put together (<see cref="DqkPartRow"/>).</summary>
    List = 0x19,
}

/// <summary>One row of a list part (kind 0x19): part <paramref name="Part"/> of the same library at (<paramref name="X"/>,
/// <paramref name="Y"/>) from the list's own place. The drawer (retrore <c>1000:744c</c>) reads as many rows as the last row
/// read says.</summary>
public readonly record struct DqkPartRow(int Part, int X, int Y)
{
    private const int Size = 6;

    public static IReadOnlyList<DqkPartRow> Decode(ReadOnlySpan<byte> part)
    {
        if (DqkPicture.KindOf(part) != DqkArtKind.List)
            throw new InvalidDataException("not a list part");
        var rows = new List<DqkPartRow>();
        for (int at = 8, count = 1; rows.Count < count; at += Size)
        {
            if (at + Size > part.Length)
                throw new InvalidDataException("list part: cut off");
            rows.Add(new DqkPartRow(part[at], BinaryPrimitives.ReadInt16LittleEndian(part[(at + 4)..]),
                BinaryPrimitives.ReadInt16LittleEndian(part[(at + 2)..])));
            count = part[at + 1];
        }
        return rows;
    }
}

/// <summary>A picture part: its size in pixels, its hot spot (the header holds y before x; the drawer takes it from the
/// place asked for, so a part belongs at (-X, -Y)), screen colours row by row, and which pixels are see-through (null:
/// none).</summary>
public sealed record DqkPicture(DqkArtKind Kind, int Width, int Height, int X, int Y, byte[] Pixels, bool[]? Clear)
{
    private const int HeaderSize = 8;

    public static DqkArtKind KindOf(ReadOnlySpan<byte> part) =>
        part.Length < HeaderSize ? throw new InvalidDataException("art part: no header") : (DqkArtKind)part[7];

    /// <summary>The picture of <paramref name="part"/>, or null for a part that holds none.</summary>
    public static DqkPicture? Decode(ReadOnlySpan<byte> part)
    {
        var kind = KindOf(part);
        int height = BinaryPrimitives.ReadUInt16LittleEndian(part), columns = part[6], size = height * columns * 4;
        var body = part[HeaderSize..];
        byte[] pixels;
        bool[]? clear = null;
        switch (kind)
        {
            case DqkArtKind.Planar:
                pixels = FromPlanes(Take(body, size), columns, height);
                break;
            case DqkArtKind.Keyed:
                pixels = FromPlanes(Take(body, size), columns, height);
                clear = Array.ConvertAll(pixels, p => p == 0xFF);
                break;
            case DqkArtKind.Masked:
                clear = Array.ConvertAll(FromPlanes(Take(body, size), columns, height), m => m != 0);
                pixels = FromPlanes(Take(body[size..], size), columns, height);
                break;
            case DqkArtKind.Packed:
                pixels = FromLines(Unpack(body, size), columns, height);
                break;
            case DqkArtKind.Runs:
                (pixels, clear) = Runs(body, columns, height);
                break;
            default:
                return null;
        }
        return new DqkPicture(kind, columns * 4, height, BinaryPrimitives.ReadInt16LittleEndian(part[4..]),
            BinaryPrimitives.ReadInt16LittleEndian(part[2..]), pixels, clear);
    }

    /// <summary>The picture as a part of kind 0x10, or 0x15 with see-through pixels: no colour 0xFF then.</summary>
    public byte[] Encode()
    {
        int columns = Width / 4;
        if (Width % 4 != 0 || columns > 255 || (Clear is not null && Pixels.Where((p, i) => p == 0xFF && !Clear[i]).Any()))
            throw new FormatException("does not fit an art part");
        var part = new byte[HeaderSize + Pixels.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(part, (ushort)Height);
        BinaryPrimitives.WriteInt16LittleEndian(part.AsSpan(2), (short)Y);
        BinaryPrimitives.WriteInt16LittleEndian(part.AsSpan(4), (short)X);
        part[6] = (byte)columns;
        part[7] = (byte)(Clear is null ? DqkArtKind.Planar : DqkArtKind.Keyed);
        for (int i = 0; i < Pixels.Length; i++)
        {
            int px = PlanePixel(i, columns, Height);
            part[HeaderSize + i] = Clear?[px] == true ? (byte)0xFF : Pixels[px];
        }
        return part;
    }

    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> body, int size) =>
        body.Length < size ? throw new InvalidDataException("art part: cut off") : body[..size];

    private static byte[] FromPlanes(ReadOnlySpan<byte> planes, int columns, int height)
    {
        var px = new byte[planes.Length];
        for (int i = 0; i < px.Length; i++)
            px[PlanePixel(i, columns, height)] = planes[i];
        return px;
    }

    /// <summary>Where byte <paramref name="i"/> of plane-after-plane data goes: plane p's column c is pixel 4c + p.</summary>
    private static int PlanePixel(int i, int columns, int height)
    {
        int plane = i / (columns * height), row = i / columns % height;
        return row * columns * 4 + i % columns * 4 + plane;
    }

    private static byte[] FromLines(ReadOnlySpan<byte> lines, int columns, int height)
    {
        var px = new byte[lines.Length];
        int width = columns * 4;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                px[y * width + x] = lines[y * width + x % 4 * columns + x / 4];
        return px;
    }

    /// <summary>MONCHA's run rule (<see cref="HlibFile.Unpack"/>) without its size word.</summary>
    private static byte[] Unpack(ReadOnlySpan<byte> packed, int size)
    {
        if (size > ushort.MaxValue)
            throw new InvalidDataException("art part: too large");
        var sized = new byte[packed.Length + 2];
        BinaryPrimitives.WriteUInt16BigEndian(sized, (ushort)size);
        packed.CopyTo(sized.AsSpan(2));
        return HlibFile.Unpack(sized);
    }

    /// <summary>Per plane, per line: 0 ends the line, below 0x80 copy that many, from 0x80 skip 256 minus that many.</summary>
    private static (byte[] Pixels, bool[] Clear) Runs(ReadOnlySpan<byte> body, int columns, int height)
    {
        var px = new byte[columns * height * 4];
        var clear = new bool[px.Length];
        Array.Fill(clear, true);
        int at = 0;
        for (int line = 0; line < height * 4; line++)
        {
            for (int x = 0; ;)
            {
                if (at >= body.Length)
                    throw new InvalidDataException("art part: the runs are cut off");
                int c = body[at++];
                if (c == 0)
                    break;
                int n = c < 0x80 ? c : 256 - c;
                if (x + n > columns || (c < 0x80 && at + n > body.Length))
                    throw new InvalidDataException("art part: a run goes past the line");
                if (c < 0x80)
                {
                    for (int k = 0; k < n; k++)
                    {
                        int to = PlanePixel(line * columns + x + k, columns, height);
                        px[to] = body[at++];
                        clear[to] = false;
                    }
                }
                x += n;
            }
        }
        return (px, clear);
    }
}

/// <summary>One colour-cycle range: <paramref name="Count"/> screen colours from <paramref name="First"/>. The stepper
/// (retrore <c>1000:676e</c>) turns it by one colour every <paramref name="Speed"/> ticks of the program's 72 Hz clock: up (the last
/// colour comes first), or down with bit 0 of <paramref name="Flag"/>.</summary>
public readonly record struct DqkCycle(byte Flag, byte Speed, byte First, byte Count);

/// <summary>A colours entry (kind 0x18): the screen colours a picture library owns, 8 bits a gun, its colour-cycle ranges
/// and the EGA colour of each. The program keeps the upper six bits of a gun (retrore <c>1000:6261</c>).</summary>
public sealed record DqkColours(int First, byte[] Rgb, IReadOnlyList<DqkCycle> Cycles, byte[] Ega)
{
    public int Count => Rgb.Length / 3;

    public static DqkColours Decode(ReadOnlySpan<byte> part)
    {
        if (DqkPicture.KindOf(part) != DqkArtKind.Colours)
            throw new InvalidDataException("not a colours entry");
        int first = BinaryPrimitives.ReadUInt16LittleEndian(part[2..]), count = BinaryPrimitives.ReadUInt16LittleEndian(part[4..]);
        int cycles = part[6], ega = 8 + count * 3 + cycles * 4;
        if (first + count > 256 || part.Length < ega + (count + 1) / 2)
            throw new InvalidDataException("colours entry: does not fit its counts");
        var list = new DqkCycle[cycles];
        for (int i = 0; i < cycles; i++)
        {
            var c = part.Slice(8 + count * 3 + i * 4, 4);
            list[i] = new DqkCycle(c[0], c[1], c[2], c[3]);
        }
        var remap = new byte[count];
        for (int i = 0; i < count; i++) // high nibble first: that way the EGA colours are the nearer ones
            remap[i] = (byte)(i % 2 == 0 ? part[ega + i / 2] >> 4 : part[ega + i / 2] & 15);
        return new DqkColours(first, part.Slice(8, count * 3).ToArray(), list, remap);
    }

    public byte[] Encode()
    {
        var part = new byte[8 + Rgb.Length + Cycles.Count * 4 + (Count + 1) / 2];
        part[0] = (byte)(Cycles.Count > 0 ? 7 : 5);
        BinaryPrimitives.WriteUInt16LittleEndian(part.AsSpan(2), (ushort)First);
        BinaryPrimitives.WriteUInt16LittleEndian(part.AsSpan(4), (ushort)Count);
        part[6] = (byte)Cycles.Count;
        part[7] = (byte)DqkArtKind.Colours;
        Rgb.CopyTo(part, 8);
        int at = 8 + Rgb.Length;
        foreach (var c in Cycles)
        {
            ((byte[])[c.Flag, c.Speed, c.First, c.Count]).CopyTo(part, at);
            at += 4;
        }
        for (int i = 0; i < Count; i++)
            part[at + i / 2] |= (byte)(i % 2 == 0 ? Ega[i] << 4 : Ega[i]);
        return part;
    }
}

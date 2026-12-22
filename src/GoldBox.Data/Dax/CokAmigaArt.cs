using System.Buffers.Binary;

namespace GoldBox.Data.Dax;

/// <summary>
/// One picture of Champions of Krynn's Amiga files: <see cref="Items"/> images of <see cref="Width"/> × <see cref="Height"/>
/// pens per frame, the text cell the header places it at, the frame delays (animated pictures) and its own 32 colours
/// (RGB triplets; null for the wall tiles, which carry none).
/// </summary>
/// <param name="Frames">Each frame's items, whole (a later frame's changes already laid over the first).</param>
public sealed record CokAmigaPicture(int Width, int Height, int X, int Y, IReadOnlyList<IReadOnlyList<byte[]>> Frames,
    IReadOnlyList<int> Delays, byte[]? Palette)
{
    public int Items => Frames[0].Count;
}

/// <summary>
/// Champions of Krynn Amiga v1.0's picture files (docs/re/cok-amiga-art.md): the <c>.DAA</c> containers (big-endian index),
/// the program's two unpackers <c>h28:9dc</c> and <c>h88:c</c>, the two picture layouts (<c>h29:a0e</c>; PIC and SPRIT
/// <c>h42:40c</c>) and the title screens' IFF ILBM files. The unpackers are checked against the program's own routines on every
/// block (tools/scripts/cok_amiga_art_oracle.py, CokAmigaArtTests).
/// </summary>
public static class CokAmigaArt
{
    private const int Colours = 32;

    /// <summary>Bytes of an animated picture's unpacked header: 74, then a packed size for each of up to six frames.</summary>
    public const int SequenceHeader = 86;

    /// <summary>The picture files under <paramref name="dir"/> (three folders deep): every <c>*.DAA</c> and the title's
    /// <c>*.LBM</c>, ordered by folder, then name.</summary>
    public static IReadOnlyList<string> Files(string dir) =>
        Directory.Exists(dir)
            ? [.. Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 })
                .Where(p => Path.GetExtension(p).ToUpperInvariant() is ".DAA" or ".LBM"
                    || Path.GetFileName(p).ToUpperInvariant() is "WALLDEF1.DAX" or "WALLDEF2.DAX")
                .OrderBy(p => Path.GetFileName(Path.GetDirectoryName(p)), StringComparer.OrdinalIgnoreCase)
                .ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ThenBy(p => p, StringComparer.Ordinal)]
            : [];

    /// <summary>
    /// The DAX rule as the program runs it (<c>h28:9dc</c>): a code up to 0x7E copies code + 1 bytes, 0x7F–0xFE repeats
    /// the next byte 256 − code times. Code 0xFF keeps the previous code's case: after a run, a run of one; after a literal, a
    /// literal of 256 bytes, of which the shipped blocks only use the first (a block's closing <c>FF 00</c>; the rest falls in the
    /// loader's 0x100 bytes of slack, <c>h28:dd8</c>). The result is exactly <paramref name="rawSize"/> bytes.
    /// </summary>
    public static byte[] Unpack(ReadOnlySpan<byte> src, int rawSize)
    {
        var o = new byte[rawSize];
        int s = 0, d = 0;
        bool run = false;
        while (s < src.Length)
        {
            int c = src[s];
            run = c switch { <= 0x7E => false, <= 0xFE => true, _ => run };
            int n = run ? 256 - c : c + 1;
            if (s + 1 >= src.Length)
                throw new DaxFormatException("CoK Amiga block: stream ends early");
            for (int k = 0; k < n && d + k < rawSize && (run || s + 1 + k < src.Length); k++)
                o[d + k] = src[run ? s + 1 : s + 1 + k];
            s += run ? 2 : n + 1;
            d += n;
        }
        if (d < rawSize)
            throw new DaxFormatException($"CoK Amiga block: {d} bytes, the index says {rawSize}");
        return o;
    }

    /// <summary>
    /// PIC's and SPRIT's unpacker (<c>h88:c</c>, IFF ByteRun1): a code c up to 0x7F copies c + 1 bytes, 0x81–0xFF repeats the
    /// next byte 257 − c times, 0x80 does nothing. The result must be exactly <paramref name="size"/> bytes.
    /// </summary>
    public static byte[] UnpackRow(ReadOnlySpan<byte> src, int size)
    {
        var o = new byte[size];
        int s = 0, d = 0;
        while (s < src.Length && d < size)
        {
            int c = src[s++];
            if (c == 0x80)
                continue;
            int n = c < 0x80 ? c + 1 : 257 - c;
            if (d + n > size || s + (c < 0x80 ? n : 1) > src.Length)
                throw new DaxFormatException("CoK Amiga picture: packed data does not fit its size");
            if (c < 0x80)
            {
                src.Slice(s, n).CopyTo(o.AsSpan(d));
                s += n;
            }
            else
                o.AsSpan(d, n).Fill(src[s++]);
            d += n;
        }
        if (d != size)
            throw new DaxFormatException($"CoK Amiga picture: {d} bytes unpacked, {size} expected");
        return o;
    }

    /// <summary>True when the file name is one of the animated kind (PIC, FINAL, SPRIT: <c>h42:40c</c>).</summary>
    public static bool IsSequence(string fileName) =>
        Path.GetFileName(fileName).ToUpperInvariant() is var n && (n.StartsWith("PIC", StringComparison.Ordinal)
            || n.StartsWith("SPRIT", StringComparison.Ordinal) || n.StartsWith("FINAL", StringComparison.Ordinal));

    /// <summary>The unpacked data of every block of a 9-byte-entry container (id, offset, raw size, packed size); null where the
    /// block does not unpack (8X8D1's blanked 201).</summary>
    public static IReadOnlyList<(int Id, byte[]? Data)> Blocks(ReadOnlySpan<byte> file)
    {
        int n = IndexSize(file, 9);
        var o = new List<(int, byte[]?)>();
        for (int p = 2; p < n; p += 9)
        {
            int at = checked(n + (int)BinaryPrimitives.ReadUInt32BigEndian(file[(p + 1)..]));
            int raw = U16(file, p + 5), packed = U16(file, p + 7);
            if (at + packed > file.Length)
                throw new DaxFormatException($"CoK Amiga container: block {file[p]} reaches past the end");
            byte[]? data;
            try
            {
                data = Unpack(file.Slice(at, packed), raw);
            }
            catch (DaxFormatException)
            {
                data = null;
            }
            o.Add((file[p], data));
        }
        return o;
    }

    /// <summary>
    /// The pictures of a container by id; null where the block holds no picture. <paramref name="fileName"/> decides the
    /// layout, as the program's name tests do: <c>8X8</c>… has four planes and no palette, <see cref="IsSequence"/> files the
    /// animated layout. Death Knights of Krynn's files (<see cref="DkkAmigaArt"/>) have a longer
    /// <paramref name="sequenceHeader"/> and no <paramref name="deltas"/> in SPRIT.
    /// </summary>
    public static IReadOnlyList<(int Id, CokAmigaPicture? Picture)> Read(string fileName, ReadOnlySpan<byte> file,
        int sequenceHeader = SequenceHeader, bool deltas = true)
    {
        if (!IsSequence(fileName))
        {
            bool tiles = Path.GetFileName(fileName).StartsWith("8X8", StringComparison.OrdinalIgnoreCase);
            return [.. Blocks(file).Select(b => (b.Id, b.Data is null ? null : Picture(b.Data, tiles)))];
        }
        var o = new List<(int, CokAmigaPicture?)>();
        int n = IndexSize(file, 6);
        for (int p = 2; p < n; p += 6)
            o.Add((file[p], Sequence(file[checked(n + (int)BinaryPrimitives.ReadUInt32BigEndian(file[(p + 2)..]))..], sequenceHeader, deltas)));
        return o;
    }

    /// <summary>
    /// A block of <c>h29:a0e</c>: rows, width in bytes, text column and row, item count (nine bytes), the 32 colours (not in
    /// the wall tiles), then the planes one after the other, the items side by side in rows padded to a word.
    /// </summary>
    private static CokAmigaPicture Picture(ReadOnlySpan<byte> d, bool tiles)
    {
        int head = tiles ? 9 : 9 + 2 * Colours, planes = tiles ? 4 : 5;
        if (d.Length < head)
            throw new DaxFormatException("CoK Amiga picture: header cut short");
        int h = U16(d, 0), wb = U16(d, 2), items = d[8];
        var sheet = Planes(d[head..], wb * items, h, planes);
        int w = 8 * wb;
        var list = new List<byte[]>(items);
        for (int k = 0; k < items; k++)
        {
            var px = new byte[w * h];
            for (int y = 0; y < h; y++)
                sheet.AsSpan(y * w * items + k * w, w).CopyTo(px.AsSpan(y * w));
            list.Add(px);
        }
        if (items == 0)
            throw new DaxFormatException("CoK Amiga picture: no items");
        return new CokAmigaPicture(w, h, U16(d, 4), U16(d, 6), [list], [0], tiles ? null : Rgb(d.Slice(9, 2 * Colours)));
    }

    /// <summary>The unpacked parts of block <paramref name="id"/> of an animated file: its header, then each frame's planes
    /// as stored (the unpacker's check).</summary>
    public static IReadOnlyList<byte[]> PackedParts(ReadOnlySpan<byte> file, int id, int sequenceHeader = SequenceHeader)
    {
        int n = IndexSize(file, 6);
        for (int p = 2; p < n; p += 6)
            if (file[p] == id)
                return Parts(file[checked(n + (int)BinaryPrimitives.ReadUInt32BigEndian(file[(p + 2)..]))..], sequenceHeader).Parts;
        throw new DaxFormatException($"CoK Amiga container: no block {id}");
    }

    /// <summary>
    /// A picture of <c>h42:40c</c>: the packed header's length, the header (86 bytes: rows, width in bytes, column, row, frame
    /// count, 32 colours, six packed sizes), then per frame its packed planes and its delay.
    /// </summary>
    private static (List<byte[]> Parts, List<int> Delays) Parts(ReadOnlySpan<byte> s, int headSize)
    {
        int maxFrames = (headSize - 74) / 2;
        int packed = U16(s, 0);
        var h = UnpackRow(s.Slice(2, packed), headSize);
        int rows = U16(h, 0), wb = U16(h, 2), count = U16(h, 8), p = 2 + packed;
        if (count < 1 || count > maxFrames)
            throw new DaxFormatException($"CoK Amiga picture: {count} frames");
        var parts = new List<byte[]> { h };
        var delays = new List<int>();
        for (int f = 0; f < count; f++)
        {
            int size = U16(h, 74 + 2 * f);
            parts.Add(UnpackRow(s.Slice(p, size), rows * ((wb + 1) & ~1) * 5));
            p += size;
            delays.Add(U16(s, p));
            p += 2;
        }
        return (parts, delays);
    }

    /// <summary>The picture of <see cref="Parts"/>: a later frame is XORed onto the first (<c>h42:3bc</c>, blitter minterm 0x60).</summary>
    private static CokAmigaPicture Sequence(ReadOnlySpan<byte> s, int headSize, bool deltas)
    {
        var (parts, delays) = Parts(s, headSize);
        var h = parts[0];
        int rows = U16(h, 0), wb = U16(h, 2);
        var frames = new List<IReadOnlyList<byte[]>>();
        foreach (var part in parts.Skip(1))
        {
            var px = Planes(part, wb, rows, 5);
            if (deltas && frames.Count > 0)
                for (int i = 0; i < px.Length; i++)
                    px[i] ^= frames[0][0][i];
            frames.Add([px]);
        }
        return new CokAmigaPicture(8 * wb, rows, U16(h, 4), U16(h, 6), frames, delays, Rgb(h.AsSpan(10, 2 * Colours)));
    }

    /// <summary>
    /// A title screen (IFF ILBM, ByteRun1 or plain rows, five planes). Two of the files have an odd-sized chunk with no pad
    /// byte after it: the next chunk's name decides.
    /// </summary>
    public static CokAmigaPicture ReadIlbm(ReadOnlySpan<byte> b)
    {
        if (b.Length < 12 || !b[..4].SequenceEqual("FORM"u8) || !b.Slice(8, 4).SequenceEqual("ILBM"u8))
            throw new DaxFormatException("not an IFF ILBM file");
        ReadOnlySpan<byte> bmhd = default, cmap = default, body = default;
        for (int i = 12; i + 8 <= b.Length;)
        {
            var name = b.Slice(i, 4);
            int n = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(b[(i + 4)..]), (uint)(b.Length - i - 8));
            var data = b.Slice(i + 8, n);
            if (name.SequenceEqual("BMHD"u8))
                bmhd = data;
            else if (name.SequenceEqual("CMAP"u8))
                cmap = data;
            else if (name.SequenceEqual("BODY"u8))
            {
                body = data;
                break;
            }
            i += 8 + n;
            if ((n & 1) != 0 && !(i + 4 <= b.Length && ChunkName(b.Slice(i, 4))))
                i++;
        }
        if (bmhd.Length < 11 || cmap.Length < 3 || body.IsEmpty)
            throw new DaxFormatException("ILBM: a chunk is missing");
        int w = U16(bmhd, 0), h = U16(bmhd, 2), planes = bmhd[8], rb = (w + 15) / 16 * 2;
        if (planes is < 1 or > 5)
            throw new DaxFormatException($"ILBM: {planes} planes");
        int stored = planes + (bmhd[9] == 1 ? 1 : 0); // masking 1: a mask row after each line's planes (SCRN2; not drawn)
        var rows = bmhd[10] == 1 ? UnpackRow(body, h * stored * rb) : body[..(h * stored * rb)].ToArray();
        var px = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int q = 0; q < planes; q++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] |= (byte)((rows[(y * stored + q) * rb + x / 8] >> (7 - x % 8) & 1) << q);
        var pal = new byte[3 * Colours];
        cmap[..Math.Min(cmap.Length, pal.Length)].CopyTo(pal);
        for (int i = 0; i < pal.Length; i++)
            pal[i] = (byte)((pal[i] >> 4) * 17); // the Amiga's 4 bits a gun
        return new CokAmigaPicture(w, h, 0, 0, [[px]], [0], pal);
    }

    private static bool ChunkName(ReadOnlySpan<byte> n) => !n.ContainsAnyExceptInRange((byte)'A', (byte)'Z');

    /// <summary>Pens of <paramref name="planes"/> planes stored one after the other, rows padded to a word.</summary>
    private static byte[] Planes(ReadOnlySpan<byte> d, int widthBytes, int h, int planes)
    {
        int rb = (widthBytes + 1) & ~1, w = 8 * widthBytes;
        if (d.Length < planes * h * rb)
            throw new DaxFormatException("CoK Amiga picture: planes cut short");
        var px = new byte[w * h];
        for (int q = 0; q < planes; q++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] |= (byte)((d[(q * h + y) * rb + x / 8] >> (7 - x % 8) & 1) << q);
        return px;
    }

    /// <summary>Big-endian 0RGB words as RGB triplets.</summary>
    private static byte[] Rgb(ReadOnlySpan<byte> words)
    {
        var o = new byte[words.Length / 2 * 3];
        for (int i = 0; i < words.Length / 2; i++)
        {
            int v = U16(words, 2 * i);
            o[3 * i] = (byte)((v >> 8 & 15) * 17);
            o[3 * i + 1] = (byte)((v >> 4 & 15) * 17);
            o[3 * i + 2] = (byte)((v & 15) * 17);
        }
        return o;
    }

    private static int IndexSize(ReadOnlySpan<byte> file, int entry)
    {
        int n = U16(file, 0);
        if (n < 2 + entry || n > file.Length || (n - 2) % entry != 0)
            throw new DaxFormatException("not a CoK Amiga container");
        return n;
    }

    private static int U16(ReadOnlySpan<byte> b, int at) =>
        at + 2 <= b.Length ? BinaryPrimitives.ReadUInt16BigEndian(b[at..]) : throw new DaxFormatException("CoK Amiga file: cut short");
}

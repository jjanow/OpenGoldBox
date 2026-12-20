using System.Buffers.Binary;
using GoldBox.Data.Dax;

namespace GoldBox.Data.Pod;

/// <summary>
/// The colours a Pools of Darkness VGA block owns (docs/re/pod-art.md sections 2–4): <see cref="Count"/> colours from
/// <see cref="First"/> of the 256-entry screen palette, their 6-bit RGB, the EGA remap nibbles the EGA / Tandy modes
/// draw them with, and the tail the loaders skip (machine bytes, s193).
/// </summary>
public sealed record PodColours(int First, int Count, byte[] Rgb6, byte[] Remap, byte[] Tail)
{
    /// <summary>The EGA colour of colour <see cref="First"/> + i (high nibble first, two colours per remap byte).</summary>
    public byte[] EgaFallback()
    {
        var r = new byte[Remap.Length * 2];
        for (int k = 0; k < Remap.Length; k++)
        {
            r[2 * k] = (byte)(Remap[k] >> 4);
            r[2 * k + 1] = (byte)(Remap[k] & 0xF);
        }
        return r;
    }

    /// <summary>The remap bytes of per-colour EGA nibbles (the inverse of <see cref="EgaFallback"/>).</summary>
    public static byte[] RemapOf(IReadOnlyList<int> ega)
    {
        if (ega.Count % 2 != 0)
            throw new ArgumentException("the remap holds two colours per byte");
        var r = new byte[ega.Count / 2];
        for (int k = 0; k < r.Length; k++)
        {
            if (ega[2 * k] is < 0 or > 15 || ega[2 * k + 1] is < 0 or > 15)
                throw new ArgumentException("an EGA colour is 0–15");
            r[k] = (byte)(ega[2 * k] << 4 | ega[2 * k + 1]);
        }
        return r;
    }

    /// <summary>The 256-entry RGB palette of a picture: the owned colours (6-bit widened as v &lt;&lt; 2 | v &gt;&gt; 4), the
    /// standard EGA colours at 0–15 outside the range, black elsewhere.</summary>
    public byte[] ScreenPalette(ReadOnlySpan<byte> ega16)
    {
        var p = new byte[768];
        ega16[..48].CopyTo(p);
        for (int i = 0; i < Count * 3; i++)
        {
            byte v = Rgb6[i];
            p[First * 3 + i] = (byte)(v << 2 | v >> 4);
        }
        return p;
    }

    /// <summary>The 6-bit RGB of the owned colours read back from a screen palette; null when a value does not narrow
    /// back exactly (the widening is only invertible for 0–63).</summary>
    public static byte[]? Rgb6From(ReadOnlySpan<byte> palette, int first, int count)
    {
        if (palette.Length < (first + count) * 3)
            return null;
        var r = new byte[count * 3];
        for (int i = 0; i < r.Length; i++)
        {
            byte v8 = palette[first * 3 + i];
            byte v = (byte)(v8 >> 2);
            if ((byte)(v << 2 | v >> 4) != v8)
                return null;
            r[i] = v;
        }
        return r;
    }

    internal bool Valid => First + Count <= 256 && Rgb6.Length == Count * 3 && Remap.Length == Count / 2 && Rgb6.All(v => v <= 63);
}

/// <summary>
/// A still block (docs/re/pod-art.md section 2; read by <c>root:1CE9</c>): <c>u8 height, u8 width/8, i16 x, i16 y, u16
/// count, u8 first, u8 colours − 1</c>, palette, remap, tail (4 bytes, 32 for the 8X8D1 wall tiles), then
/// <see cref="Items"/> chunky 8-bit images.
/// </summary>
public sealed record PodStill(int Width, int Height, int X, int Y, PodColours Colours, IReadOnlyList<byte[]> Items)
{
    /// <summary>The tail the loader skips: 32 bytes when the first colour is 32 and there are 112 colours, else 4.</summary>
    public static int TailLength(int first, int count) => first == 0x20 && count == 0x70 ? 32 : 4;

    /// <summary>The block as a still, or null when it is not one (sizes do not add up to the block's length).</summary>
    public static PodStill? TryDecode(ReadOnlySpan<byte> b)
    {
        if (b.Length < 10)
            return null;
        int h = b[0], w = b[1] * 8, count = BinaryPrimitives.ReadUInt16LittleEndian(b[6..]), first = b[8], n = b[9] + 1;
        int x = BinaryPrimitives.ReadInt16LittleEndian(b[2..]), y = BinaryPrimitives.ReadInt16LittleEndian(b[4..]);
        if (first + n > 256 || n % 2 != 0)
            return null;
        int tail = TailLength(first, n);
        int p = 10 + 3 * n + n / 2 + tail;
        if (p + (long)count * h * w != b.Length)
            return null;
        var colours = new PodColours(first, n, b.Slice(10, 3 * n).ToArray(), b.Slice(10 + 3 * n, n / 2).ToArray(),
            b.Slice(10 + 3 * n + n / 2, tail).ToArray());
        var items = new List<byte[]>(count);
        for (int i = 0; i < count; i++, p += h * w)
            items.Add(b.Slice(p, h * w).ToArray());
        return new PodStill(w, h, x, y, colours, items);
    }

    public byte[] Encode()
    {
        var c = Colours;
        if (Width % 8 != 0 || Width / 8 > 255 || Height > 255 || c.Count is < 1 or > 256 || Items.Count > 0xFFFF)
            throw new FormatException("does not fit a PoD still block header");
        using var ms = new MemoryStream();
        Span<byte> h = stackalloc byte[10];
        h[0] = (byte)Height;
        h[1] = (byte)(Width / 8);
        BinaryPrimitives.WriteInt16LittleEndian(h[2..], (short)X);
        BinaryPrimitives.WriteInt16LittleEndian(h[4..], (short)Y);
        BinaryPrimitives.WriteUInt16LittleEndian(h[6..], (ushort)Items.Count);
        h[8] = (byte)c.First;
        h[9] = (byte)(c.Count - 1);
        ms.Write(h);
        ms.Write(c.Rgb6);
        ms.Write(c.Remap);
        if (c.Tail.Length != TailLength(c.First, c.Count))
            throw new FormatException("the tail's length does not fit the colours");
        ms.Write(c.Tail);
        foreach (var it in Items)
        {
            if (it.Length != Width * Height)
                throw new FormatException("an item is not width × height");
            ms.Write(it);
        }
        return ms.ToArray();
    }
}

/// <summary>One frame of a <see cref="PodAnimation"/>: the delay byte (presentation, not chased: s193) and the unpacked bytes as stored (the
/// base frame whole, every other frame an XOR delta against it).</summary>
public sealed record PodAnimationFrame(int Delay, byte[] Pixels);

/// <summary>
/// An encounter picture or sprite (<c>PIC1</c>, <c>SPRIT1</c>; docs/re/pod-art.md section 3; read by
/// <c>tpov_0111:01F1</c>): <c>u16 height, u16 width/8, i16 x, i16 y, u8 frames − 1, u8 first, u8 colours</c>, palette,
/// remap, 4-byte tail, <c>u8 base frame, u8 loop frame</c>, (u16 packed size, u8 delay) per frame, then the frames
/// packed with <see cref="PodRle"/>.
/// </summary>
public sealed record PodAnimation(int Width, int Height, int X, int Y, PodColours Colours, int BaseFrame, int LoopFrame,
    IReadOnlyList<PodAnimationFrame> Frames)
{
    public static PodAnimation? TryDecode(ReadOnlySpan<byte> b)
    {
        if (b.Length < 11)
            return null;
        int h = BinaryPrimitives.ReadUInt16LittleEndian(b), w = BinaryPrimitives.ReadUInt16LittleEndian(b[2..]) * 8;
        int x = BinaryPrimitives.ReadInt16LittleEndian(b[4..]), y = BinaryPrimitives.ReadInt16LittleEndian(b[6..]);
        int frames = b[8] + 1, first = b[9], n = b[10];
        if (first + n > 256 || n % 2 != 0)
            return null;
        int p = 11 + 3 * n + n / 2 + 4;
        if (p + 2 + 3 * frames > b.Length)
            return null;
        var colours = new PodColours(first, n, b.Slice(11, 3 * n).ToArray(), b.Slice(11 + 3 * n, n / 2).ToArray(),
            b.Slice(11 + 3 * n + n / 2, 4).ToArray());
        int baseFrame = b[p], loop = b[p + 1];
        p += 2;
        var sizes = new int[frames];
        var delays = new int[frames];
        for (int i = 0; i < frames; i++, p += 3)
        {
            sizes[i] = BinaryPrimitives.ReadUInt16LittleEndian(b[p..]);
            delays[i] = b[p + 2];
        }
        var list = new List<PodAnimationFrame>(frames);
        for (int i = 0; i < frames; i++)
        {
            if (p + sizes[i] > b.Length)
                return null;
            var px = PodRle.Decode(b.Slice(p, sizes[i]), w * h);
            if (px is null)
                return null;
            list.Add(new PodAnimationFrame(delays[i], px));
            p += sizes[i];
        }
        if (p != b.Length || baseFrame >= frames)
            return null;
        return new PodAnimation(w, h, x, y, colours, baseFrame, loop, list);
    }

    /// <summary>Frame <paramref name="i"/> as shown: the base frame, or the frame's delta XOR the base frame.</summary>
    public byte[] Compose(int i)
    {
        var bas = Frames[BaseFrame].Pixels;
        if (i == BaseFrame)
            return (byte[])bas.Clone();
        var d = Frames[i].Pixels;
        var r = new byte[d.Length];
        for (int k = 0; k < r.Length; k++)
            r[k] = (byte)(d[k] ^ bas[k]);
        return r;
    }

    public byte[] Encode()
    {
        var c = Colours;
        if (Frames.Count is < 1 or > 256 || c.Count > 255 || c.Tail.Length != 4)
            throw new FormatException("does not fit a PoD animation header");
        using var ms = new MemoryStream();
        Span<byte> h = stackalloc byte[11];
        BinaryPrimitives.WriteUInt16LittleEndian(h, (ushort)Height);
        BinaryPrimitives.WriteUInt16LittleEndian(h[2..], (ushort)(Width / 8));
        BinaryPrimitives.WriteInt16LittleEndian(h[4..], (short)X);
        BinaryPrimitives.WriteInt16LittleEndian(h[6..], (short)Y);
        h[8] = (byte)(Frames.Count - 1);
        h[9] = (byte)c.First;
        h[10] = (byte)c.Count;
        ms.Write(h);
        ms.Write(c.Rgb6);
        ms.Write(c.Remap);
        ms.Write(c.Tail);
        ms.WriteByte((byte)BaseFrame);
        ms.WriteByte((byte)LoopFrame);
        var packed = Frames.Select(f =>
        {
            if (f.Pixels.Length != Width * Height)
                throw new FormatException("a frame is not width × height");
            return PodRle.Encode(f.Pixels);
        }).ToList();
        for (int i = 0; i < Frames.Count; i++)
        {
            Span<byte> e = stackalloc byte[3];
            BinaryPrimitives.WriteUInt16LittleEndian(e, (ushort)packed[i].Length);
            e[2] = (byte)Frames[i].Delay;
            ms.Write(e);
        }
        foreach (var p in packed)
            ms.Write(p);
        return ms.ToArray();
    }
}

/// <summary>
/// The animation frames' packing (<c>0116:00FF</c>; docs/re/pod-art.md section 3). Not the DAX container's: control c
/// ≤ 0x7F copies c + 1 bytes, c ≥ 0x80 repeats the next byte 257 − c times.
/// </summary>
public static class PodRle
{
    /// <summary>Unpacks <paramref name="packed"/>; null unless it is used up exactly and gives <paramref name="size"/> bytes.</summary>
    public static byte[]? Decode(ReadOnlySpan<byte> packed, int size)
    {
        var o = new byte[size];
        int i = 0, n = 0;
        while (i < packed.Length)
        {
            int c = packed[i];
            if (c <= 0x7F)
            {
                int k = c + 1;
                if (i + 1 + k > packed.Length || n + k > size)
                    return null;
                packed.Slice(i + 1, k).CopyTo(o.AsSpan(n));
                n += k;
                i += k + 1;
            }
            else
            {
                int k = 257 - c;
                if (i + 1 >= packed.Length || n + k > size)
                    return null;
                o.AsSpan(n, k).Fill(packed[i + 1]);
                n += k;
                i += 2;
            }
        }
        return n == size ? o : null;
    }

    /// <summary>
    /// Packs the way the shipped frames are packed (inferred from all 168 of them, not read from SSI's packer): runs of 2
    /// to 127 equal bytes repeat, the rest go in literals of at most 128, and a last byte not in a run is a literal of
    /// its own.
    /// </summary>
    public static byte[] Encode(ReadOnlySpan<byte> px)
    {
        var o = new List<byte>(px.Length + px.Length / 64 + 2);
        var lit = new List<byte>(128);
        void Flush()
        {
            if (lit.Count == 0)
                return;
            o.Add((byte)(lit.Count - 1));
            o.AddRange(lit);
            lit.Clear();
        }
        int i = 0;
        while (i < px.Length)
        {
            int j = i;
            while (j < px.Length && px[j] == px[i] && j - i < 127)
                j++;
            if (j - i >= 2)
            {
                Flush();
                o.Add((byte)(257 - (j - i)));
                o.Add(px[i]);
                i = j;
            }
            else
            {
                if (i == px.Length - 1)
                    Flush();
                lit.Add(px[i++]);
                if (lit.Count == 128)
                    Flush();
            }
        }
        Flush();
        return [.. o];
    }
}

/// <summary>
/// The text font, <c>8X8D0</c> block 201 (docs/re/pod-art.md section 5; loaded raw by <c>047F:017C</c>, drawn by
/// <c>047F:01DF</c>): 8 bytes per 8 × 8 glyph, one per row, bit 7 the left pixel.
/// </summary>
public static class PodFont
{
    public const string Container = "8X8D0";
    public const int Block = 201;

    /// <summary>The glyphs as 8 × 8 items of 0 / 1, or null when the length is not a multiple of 8.</summary>
    public static IReadOnlyList<byte[]>? Decode(ReadOnlySpan<byte> b)
    {
        if (b.Length == 0 || b.Length % 8 != 0)
            return null;
        var r = new List<byte[]>(b.Length / 8);
        for (int g = 0; g < b.Length / 8; g++)
        {
            var px = new byte[64];
            for (int row = 0; row < 8; row++)
                for (int col = 0; col < 8; col++)
                    px[row * 8 + col] = (byte)(b[g * 8 + row] >> (7 - col) & 1);
            r.Add(px);
        }
        return r;
    }

    public static byte[] Encode(IReadOnlyList<byte[]> glyphs)
    {
        var r = new byte[glyphs.Count * 8];
        for (int g = 0; g < glyphs.Count; g++)
            for (int row = 0; row < 8; row++)
            {
                int v = 0;
                for (int col = 0; col < 8; col++)
                {
                    byte p = glyphs[g][row * 8 + col];
                    if (p > 1)
                        throw new FormatException("a font pixel is 0 or 1");
                    v |= p << (7 - col);
                }
                r[g * 8 + row] = (byte)v;
            }
        return r;
    }
}

/// <summary>The art files of a PoD folder and which reader each block takes (docs/re/pod-art.md section 1).</summary>
public static class PodArtFiles
{
    /// <summary>Every DAX file of PoD that holds art, by its name without extension (WALLDEF1 holds wall-set records, kept raw).</summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "8X8D0", "8X8D1", "BACK1", "BIGPIC1", "BORDERS", "CBODY", "CHEAD", "COMSPR", "CPIC1", "CURSOR", "DUNGCOM",
        "PIC1", "SKYGRND", "SPRIT1", "TITLE", "WALLDEF1", "WILDCOM",
    ];

    /// <summary>PIC and SPRIT blocks are animations (<see cref="PodAnimation"/>).</summary>
    public static bool IsAnimation(string name) => name is "PIC1" or "SPRIT1";

    public static bool IsData(string name) => name.StartsWith("WALLDEF", StringComparison.Ordinal);

    public static bool IsFont(string name, int id) => name == PodFont.Container && id == PodFont.Block;

    /// <summary>A DAX file of the folder, found case-insensitively, or null.</summary>
    public static DaxFile? Open(string gameDir, string name)
    {
        var path = Directory.EnumerateFiles(gameDir)
            .FirstOrDefault(f => Path.GetFileName(f).Equals(name + ".DAX", StringComparison.OrdinalIgnoreCase));
        return path is null ? null : DaxFile.Open(path);
    }
}

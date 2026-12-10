using System.Buffers.Binary;
using System.Text;

namespace GoldBox.Data.Dax;

/// <summary>
/// A Curse of the Azure Bonds Amiga v1.0 library (<c>*.TLB</c>, also <c>*.GLB</c>): the "GLIB" container
/// (docs/re/cotab-amiga-art.md §1). Big-endian: "GLIB", u32 size (the whole library, unpacked), u16 entry count,
/// u8 compression (0 none, 3 LZW; the program also has 1 PackBits and 2 a table code, unused on the disks), u8 index
/// flag, a 4-char type ("TILE" pictures, "GLIB"/"HLIB" nested libraries, "DIG8" sounds), then count + 1 u32 offsets
/// from the library's start. With the index flag, entry 0 is a u16 count and that many (u16 id, u16 entry) pairs.
/// A compressed library keeps its 16-byte header; its body (the offsets and entries) is the LZW stream at +18
/// (<see cref="Lzw"/>).
/// </summary>
public sealed class CotabAmigaLibrary
{
    public const int HeaderSize = 16;

    public required string Type { get; init; }
    /// <summary>The compression byte as stored (0 or 3 on the disks); <see cref="Entries"/> are always unpacked.</summary>
    public required int Compression { get; init; }
    public required bool HasIndex { get; init; }
    /// <summary>Every entry by position, the index entry (0) included when <see cref="HasIndex"/>.</summary>
    public required IReadOnlyList<CotabAmigaLibraryEntry> Entries { get; init; }
    /// <summary>The index's (id, entry) pairs, empty without one.</summary>
    public required IReadOnlyList<(int Id, int Entry)> Index { get; init; }

    /// <summary>The entries that hold data (all but the index entry).</summary>
    public IEnumerable<CotabAmigaLibraryEntry> Items => HasIndex ? Entries.Skip(1) : Entries;

    /// <summary>The entry the index maps <paramref name="id"/> to, or null.</summary>
    public CotabAmigaLibraryEntry? ById(int id)
    {
        foreach (var (i, e) in Index)
            if (i == id)
                return e < Entries.Count ? Entries[e] : null;
        return null;
    }

    public static bool IsLibrary(ReadOnlySpan<byte> d) => d.Length >= HeaderSize && d[..4].SequenceEqual("GLIB"u8);

    /// <summary>Reads a library (and, recursively, its nested libraries).</summary>
    public static CotabAmigaLibrary Read(ReadOnlySpan<byte> d)
    {
        if (!IsLibrary(d))
            throw new DaxFormatException("Curse Amiga library: no GLIB header");
        int size = (int)BinaryPrimitives.ReadUInt32BigEndian(d[4..]);
        int n = BinaryPrimitives.ReadUInt16BigEndian(d[8..]);
        int comp = d[10];
        bool hasIndex = d[11] != 0;
        string type = Encoding.ASCII.GetString(d[12..16]);
        byte[] lib;
        if (comp == 0)
            lib = d.ToArray();
        else if (comp == 3)
        {
            if (d.Length < HeaderSize + 4)
                throw new DaxFormatException("Curse Amiga library: compressed body missing");
            lib = new byte[size];
            d[..HeaderSize].CopyTo(lib);
            Lzw.Unpack(d[(HeaderSize + 2)..], lib.AsSpan(HeaderSize));
        }
        else if (comp == 5)
        {
            if (d.Length < HeaderSize + 3)
                throw new DaxFormatException("Amiga library: compressed body missing");
            lib = new byte[size];
            d[..HeaderSize].CopyTo(lib);
            Lz.Unpack(d[(HeaderSize + 2)..], lib.AsSpan(HeaderSize));
        }
        else
            throw new DaxFormatException($"Amiga library: compression {comp} not on the disks");
        if (lib.Length < HeaderSize + 4 * (n + 1))
            throw new DaxFormatException("Curse Amiga library: offsets past the end");
        var offs = new int[n + 1];
        for (int i = 0; i <= n; i++)
            offs[i] = (int)BinaryPrimitives.ReadUInt32BigEndian(lib.AsSpan(HeaderSize + 4 * i));
        if (offs[n] > lib.Length)
            throw new DaxFormatException($"Curse Amiga library: last offset {offs[n]} past {lib.Length}");
        var index = new List<(int, int)>();
        var raw = new byte[n][];
        for (int i = 0; i < n; i++)
        {
            if (offs[i + 1] < offs[i])
                throw new DaxFormatException($"Curse Amiga library: entry {i} has a negative length");
            raw[i] = lib[offs[i]..offs[i + 1]];
        }
        if (hasIndex && n > 0)
        {
            var e = raw[0];
            int count = BinaryPrimitives.ReadUInt16BigEndian(e);
            if (e.Length < 2 + 4 * count)
                throw new DaxFormatException("Curse Amiga library: index past its entry");
            for (int k = 0; k < count; k++)
                index.Add((BinaryPrimitives.ReadUInt16BigEndian(e.AsSpan(2 + 4 * k)), BinaryPrimitives.ReadUInt16BigEndian(e.AsSpan(4 + 4 * k))));
        }
        var entries = new List<CotabAmigaLibraryEntry>(n);
        for (int i = 0; i < n; i++)
        {
            bool isIndex = hasIndex && i == 0;
            int? id = isIndex ? null : index.Where(p => p.Item2 == i).Select(p => (int?)p.Item1).FirstOrDefault();
            var child = !isIndex && IsLibrary(raw[i]) ? Read(raw[i]) : null;
            entries.Add(new CotabAmigaLibraryEntry(i, id, raw[i], child));
        }
        return new CotabAmigaLibrary { Type = type, Compression = comp, HasIndex = hasIndex, Entries = entries, Index = index };
    }

    /// <summary>
    /// Secret of the Silver Blades Amiga's library LZ77 (compression 5; docs/re/sotsb-amiga-art.md §1; the program's
    /// unpacker <c>h0:417a4</c> calls <c>h0:454f2</c> once per 0x2000-byte output chunk, the source carrying on).
    /// Tokens: <c>0ooooooo LLLmmlll</c> (m literals, then a copy of l + 3 bytes from distance (L:o) + 1);
    /// <c>10oooooo LLLlllll hhhhhhmm</c> (m literals, then l + 3 bytes from distance (h:L:o) + 1); <c>1100nnnn</c>
    /// (4 (n + 1) literals) / <c>1101nnnn</c> (n literals); <c>111xxxxx</c> ends the chunk. A chunk's last copy may run
    /// past the chunk; the next chunk overwrites it, as in the program.
    /// </summary>
    public static class Lz
    {
        public static void Unpack(ReadOnlySpan<byte> src, Span<byte> dst)
        {
            var buf = new byte[dst.Length + 0x10000];
            int si = 0;
            for (int pos = 0; pos < dst.Length; pos += 0x2000)
            {
                int o = pos;
                while (true)
                {
                    if (si >= src.Length)
                        throw new DaxFormatException("Amiga library LZ: stream ends early");
                    int t = src[si++];
                    int lits, dist, len;
                    if ((t & 0x80) == 0)
                    {
                        int b = src[si++];
                        lits = (b >> 3) & 3;
                        dist = (((b >> 5) << 7) | t) + 1;
                        len = (b & 7) + 3;
                    }
                    else if ((t & 0x40) == 0)
                    {
                        int b1 = src[si++], b2 = src[si++];
                        lits = b2 & 3;
                        dist = (((b2 >> 2) << 9) | ((b1 >> 5) << 6) | (t & 0x3F)) + 1;
                        len = (b1 & 0x1F) + 3;
                    }
                    else if ((t & 0x20) == 0)
                    {
                        int n = (t & 0x10) != 0 ? t & 0x0F : ((t & 0x0F) + 1) * 4;
                        if (n == 0 || o + n > buf.Length || si + n > src.Length)
                            throw new DaxFormatException("Amiga library LZ: bad literal run");
                        src.Slice(si, n).CopyTo(buf.AsSpan(o));
                        si += n;
                        o += n;
                        continue;
                    }
                    else
                        break;
                    if (o + lits + len > buf.Length || si + lits > src.Length)
                        throw new DaxFormatException("Amiga library LZ: output past the end");
                    for (int k = 0; k < lits; k++)
                        buf[o++] = src[si++];
                    if (dist > o)
                        throw new DaxFormatException("Amiga library LZ: distance before the start");
                    for (int k = 0; k < len; k++, o++)
                        buf[o] = buf[o - dist];
                }
            }
            buf.AsSpan(0, dst.Length).CopyTo(dst);
        }
    }

    /// <summary>
    /// The library LZW (docs/re/cotab-amiga-art.md §2; the program's <c>h0:3d1b6</c> / <c>3d55e</c> / <c>3dae2</c>):
    /// 10-bit codes, MSB first; the output is made in 0x2000-byte chunks, each starting a fresh bit reader with a
    /// 16-bit word (its top 10 bits the first code) while the dictionary carries over. A full dictionary frees at
    /// least 85 entries not used as a prefix since the last sweep (<c>h0:3d472</c>). This mirrors the program's
    /// tables byte for byte, including its handling of a code not yet defined.
    /// </summary>
    public static class Lzw
    {
        public static void Unpack(ReadOnlySpan<byte> src, Span<byte> dst)
        {
            var t = new Table();
            int si = 0, pos = 0;
            var buf = new byte[dst.Length + 0x10000];
            while (pos < dst.Length)
            {
                int n = Math.Min(0x2000, dst.Length - pos);
                int dp = pos;
                si = Chunk(t, src, si, buf, ref dp, pos + n);
                pos += n;
            }
            buf.AsSpan(0, dst.Length).CopyTo(dst);
        }

        private sealed class Table
        {
            public readonly byte[] Flag = new byte[0x402];
            public readonly byte[] Suffix = new byte[0x400];
            public readonly ushort[] Prefix = new ushort[0x400];
            public int Next = 0x100;

            public Table()
            {
                for (int i = 0; i < 0x100; i++) { Flag[i] = 0xFF; Suffix[i] = (byte)i; }
                Array.Fill(Prefix, (ushort)0xFFFF);
            }
        }

        private static byte Get(ReadOnlySpan<byte> s, int i) =>
            i < s.Length ? s[i] : throw new DaxFormatException("Curse Amiga LZW: stream ends early");

        private static void Put(byte[] buf, ref int dp, byte b)
        {
            if (dp >= buf.Length)
                throw new DaxFormatException("Curse Amiga LZW: output overruns");
            buf[dp++] = b;
        }

        // h0:3da8c: writes the string of code, returns its first byte.
        private static byte Emit(Table t, int code, byte[] buf, ref int dp, int depth = 0)
        {
            short c = (short)code;
            if (c >= 0x100)
            {
                if (depth > 0x400)
                    throw new DaxFormatException("Curse Amiga LZW: prefix loop");
                byte first = Emit(t, t.Prefix[c], buf, ref dp, depth + 1);
                Put(buf, ref dp, t.Suffix[c]);
                return first;
            }
            Put(buf, ref dp, (byte)c);
            return (byte)c;
        }

        private static int Reclaim(Table t, int prev, int low)
        {
            while (true)
            {
                int freed = 0;
                for (int c = 0x100; c < 0x400; c++)
                {
                    sbyte f = (sbyte)t.Flag[c];
                    if (f < 0 && c != prev)
                    {
                        t.Flag[c] = 0;
                        freed++;
                        if (c < low) low = c;
                    }
                    else if (f > 0)
                        t.Flag[c] = 0xFF;
                }
                for (int c = 0x100; c < 0x400; c++)
                    if (t.Flag[c] != 0 && t.Prefix[c] < 0x400)
                        t.Flag[t.Prefix[c]] = 1;
                if (freed >= 0x55)
                    return low;
            }
        }

        private static int Chunk(Table t, ReadOnlySpan<byte> src, int si, byte[] buf, ref int dp, int end)
        {
            int w = Get(src, si) << 8 | Get(src, si + 1);
            si += 2;
            int prev = w >> 6;
            Emit(t, prev, buf, ref dp);
            int bits = w, left = 6, next = t.Next;
            while (dp < end)
            {
                if (left != 0)
                {
                    bits = (bits << 8 | Get(src, si++)) & 0xFFFF;
                    left -= 2;
                }
                else
                {
                    bits = Get(src, si) << 8 | Get(src, si + 1);
                    si += 2;
                    left = 6;
                }
                int code = (bits >> left) & 0x3FF;
                byte first = Emit(t, code, buf, ref dp);
                if (next >= 0x400)
                    next = Reclaim(t, prev, next);
                t.Flag[prev] = 1;
                t.Flag[next] = 0xFF;
                t.Suffix[next] = first;
                t.Prefix[next] = (ushort)prev;
                int a = next + 1;
                while (t.Flag[a] != 0) a++;
                next = a;
                prev = code;
            }
            t.Next = next;
            return si;
        }
    }
}

/// <summary>One library entry: its position, the id the index gives it, its bytes, and the library it holds.</summary>
public sealed record CotabAmigaLibraryEntry(int Position, int? Id, byte[] Data, CotabAmigaLibrary? Library);

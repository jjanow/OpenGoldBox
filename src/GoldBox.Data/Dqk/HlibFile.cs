using System.Buffers.Binary;

namespace GoldBox.Data.Dqk;

/// <summary>
/// An HLIB container, the Dark Queen's <c>.GLB</c> / <c>.TLB</c> files (docs/re/survey-dqk.md section 2): "HLIB", the
/// size, a count, a directory flag, a four-letter kind and the parts' offsets. With a directory, part 0 lists (id, part)
/// pairs; without one the part number is the id.
/// </summary>
public sealed class HlibFile
{
    private const int HeaderSize = 16;
    private readonly byte[] _data;
    private readonly int[] _offsets;
    private readonly SortedDictionary<int, int> _parts = [];

    public string Kind { get; }

    /// <summary>The ids, ascending.</summary>
    public IReadOnlyCollection<int> Ids => _parts.Keys;

    public HlibFile(byte[] data)
    {
        if (!IsHlib(data))
            throw new InvalidDataException("not an HLIB file");
        _data = data;
        int count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(8));
        Kind = System.Text.Encoding.ASCII.GetString(data, 12, 4);
        if (data.Length < HeaderSize + (count + 1) * 4)
            throw new InvalidDataException("HLIB: the offset table is cut off");
        _offsets = new int[count + 1];
        for (int i = 0; i <= count; i++)
        {
            uint o = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(HeaderSize + i * 4));
            if (o > data.Length || (i > 0 && o < _offsets[i - 1]))
                throw new InvalidDataException($"HLIB: part {i} has a bad offset");
            _offsets[i] = (int)o;
        }
        if (data[11] == 0)
        {
            for (int i = 0; i < count; i++)
                _parts[i] = i;
            return;
        }
        var directory = Part(0);
        int entries = directory.Length < 2 ? 0 : BinaryPrimitives.ReadUInt16LittleEndian(directory);
        if (directory.Length < 2 + entries * 4)
            throw new InvalidDataException("HLIB: the directory is cut off");
        for (int i = 0; i < entries; i++)
        {
            int part = BinaryPrimitives.ReadUInt16LittleEndian(directory[(4 + i * 4)..]);
            if (part >= count)
                throw new InvalidDataException("HLIB: the directory names a part past the end");
            // The program's search (retrore 1000:9809) takes the first: CPIC lists 87 and 215 twice, for two creatures.
            _parts.TryAdd(BinaryPrimitives.ReadUInt16LittleEndian(directory[(2 + i * 4)..]), part);
        }
    }

    /// <summary>A library of <paramref name="parts"/> without a directory (the part number is the id).</summary>
    public static byte[] Build(string kind, IReadOnlyList<byte[]> parts)
    {
        int at = HeaderSize + (parts.Count + 1) * 4;
        var data = new byte[at + parts.Sum(p => p.Length)];
        "HLIB"u8.CopyTo(data);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), data.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(8), (ushort)parts.Count);
        System.Text.Encoding.ASCII.GetBytes(kind).CopyTo(data, 12);
        for (int i = 0; i <= parts.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(HeaderSize + i * 4), at);
            if (i < parts.Count)
            {
                parts[i].CopyTo(data, at);
                at += parts[i].Length;
            }
        }
        return data;
    }

    public static bool IsHlib(ReadOnlySpan<byte> data) => data.Length >= HeaderSize && data[..4].SequenceEqual("HLIB"u8);

    /// <summary>The stored bytes of <paramref name="id"/>, or null without it.</summary>
    public byte[]? Entry(int id) => _parts.TryGetValue(id, out int part) ? Part(part).ToArray() : null;

    /// <summary>Part 1 when there is a directory that does not list it (the art files' own colours), or null.</summary>
    public byte[]? Unlisted => _data[11] != 0 && _offsets.Length > 2 && !_parts.ContainsValue(1) ? Part(1).ToArray() : null;

    private ReadOnlySpan<byte> Part(int i) => _data.AsSpan(_offsets[i], _offsets[i + 1] - _offsets[i]);

    /// <summary>
    /// The packed entries (MONCHA): a big-endian size, then runs: below 0x80 copy that many plus one, above it repeat the
    /// next byte 257 minus that many times, 0x80 nothing.
    /// </summary>
    public static byte[] Unpack(ReadOnlySpan<byte> packed)
    {
        if (packed.Length < 2)
            throw new InvalidDataException("packed entry: no size");
        var data = new byte[BinaryPrimitives.ReadUInt16BigEndian(packed)];
        int at = 2, to = 0;
        while (to < data.Length)
        {
            if (at >= packed.Length)
                throw new InvalidDataException("packed entry: cut off");
            int c = packed[at++];
            if (c == 0x80)
                continue;
            int n = c < 0x80 ? c + 1 : 257 - c;
            if (to + n > data.Length || at + (c < 0x80 ? n : 1) > packed.Length)
                throw new InvalidDataException("packed entry: a run goes past the end");
            if (c < 0x80)
            {
                packed.Slice(at, n).CopyTo(data.AsSpan(to));
                at += n;
            }
            else
            {
                data.AsSpan(to, n).Fill(packed[at++]);
            }
            to += n;
        }
        return data;
    }
}

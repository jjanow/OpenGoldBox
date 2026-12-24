using System.Buffers.Binary;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Data.Dqk;

/// <summary>A map of GEO.GLB: its own size, six header bytes (three wall sets, three backdrops: <c>AreaMap.Header</c>) and PoR's four planes, row by row.</summary>
public sealed record DqkMap(int Id, int Width, int Height, byte[] Header, byte[] Planes)
{
    public int Squares => Width * Height;

    /// <summary>Byte (x, y) of plane 0-3.</summary>
    public byte At(int plane, int x, int y) => Planes[plane * Squares + y * Width + x];

    /// <summary>The map as the exploring code reads it (0x60D3E-0x610E6: walls, one-bit barriers, square bytes).</summary>
    public AreaMap ToAreaMap() => new(Planes, Width, Height, Id) { OneBitBarriers = true };
}

/// <summary>
/// The Dark Queen of Krynn's data files (DOS v1.0 / v1.1, docs/re/survey-dqk.md): scripts, maps, monsters and item
/// templates of an installed folder (<c>DISK1</c>-<c>DISK3</c> below the program), found by name in any case. One library
/// per kind: the disk number of the older games is always 1.
/// </summary>
public sealed class DqkFiles(string root) : IEclScriptSource
{
    public const string Program = "DQK.EXE";

    /// <summary>ITEM.DAT's templates: ids 1-254, 17 bytes each.</summary>
    public const int ItemTemplates = 254;

    private readonly Dictionary<string, HlibFile?> _libraries = new(StringComparer.OrdinalIgnoreCase);
    private byte[]? _items;

    public string Root { get; } = root;

    /// <summary>A folder that may not be read counts as empty: the library's scan asks <see cref="IsGame"/> about every folder it meets.</summary>
    private static readonly EnumerationOptions Readable = new() { IgnoreInaccessible = true, AttributesToSkip = 0 };

    /// <summary>The folder and its DISK folders, in order.</summary>
    public static IEnumerable<string> Folders(string root) => Directory.EnumerateDirectories(root, "*", Readable)
        .Where(d => Path.GetFileName(d).StartsWith("DISK", StringComparison.OrdinalIgnoreCase))
        .Order(StringComparer.OrdinalIgnoreCase).Prepend(root);

    /// <summary>The path of <paramref name="name"/> in the folder or one of its DISK folders, or null.</summary>
    public static string? Find(string root, string name)
    {
        if (!Directory.Exists(root))
            return null;
        foreach (var dir in Folders(root))
        {
            if (Directory.EnumerateFiles(dir, "*", Readable).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase)) is { } f)
                return f;
        }
        return null;
    }

    /// <summary>Whether the folder holds the game: its program and an HLIB script library.</summary>
    public static bool IsGame(string root) => Find(root, Program) is not null && Find(root, "ECL.GLB") is not null;

    public byte[]? Read(string name) => Find(Root, name) is { } f ? File.ReadAllBytes(f) : null;

    public HlibFile? Library(string name)
    {
        lock (_libraries)
        {
            if (!_libraries.TryGetValue(name, out var lib))
            {
                try
                {
                    _libraries[name] = lib = Read(name) is { } d ? new HlibFile(d) : null;
                }
                catch (InvalidDataException e)
                {
                    throw new InvalidDataException($"{name} is damaged or cut short ({e.Message})", e);
                }
            }
            return lib;
        }
    }

    public IReadOnlyCollection<int> ScriptIds => Library("ECL.GLB")?.Ids ?? [];

    public byte[]? LoadBlock(int disk, int script) => Library("ECL.GLB")?.Entry(script);

    public IReadOnlyCollection<int> MapIds => Library("GEO.GLB")?.Ids ?? [];

    /// <summary>Map <paramref name="id"/>, or null. The first byte is the height, the second the width (the step 0x41446
    /// wraps x at the second and y at the first; the walls of neighbouring squares agree only that way).</summary>
    public DqkMap? Map(int id)
    {
        if (Library("GEO.GLB")?.Entry(id) is not { } b)
            return null;
        if (b.Length < 8 || b.Length != 8 + 4 * b[0] * b[1])
            throw new InvalidDataException($"GEO.GLB map {id}: {b.Length} bytes do not fit its size");
        return new DqkMap(id, b[1], b[0], b[2..8], b[8..]);
    }

    public IReadOnlyCollection<int> MonsterIds => Library("MONCHA.GLB")?.Ids ?? [];

    /// <summary>Monster <paramref name="id"/>'s block, unpacked and repaired (<see cref="MendMonster"/>), or null without it.</summary>
    public byte[]? MonsterBlock(int id) => Library("MONCHA.GLB")?.Entry(id) is { } b ? MendMonster(id, HlibFile.Unpack(b)) : null;

    /// <summary>The Sahuagin Lord (27), whose record both English releases ship 16 bytes short.</summary>
    public const int ShortMonster = 27;

    private const int ShortMonsterLength = 434, ShortMonsterGap = 16, ShortMonsterAt = 0x160;

    /// <summary>
    /// Puts back the 16 zeros missing from the English Sahuagin Lord (docs/re/original-bugs.md): without them everything
    /// behind byte 0x17A is read 16 bytes late, so he has no hit points and his trident and shield are not counted. The
    /// German release has the full 450 bytes, which is where the gap is known from. Any other block comes back as it is.
    /// </summary>
    public static byte[] MendMonster(int id, byte[] block)
    {
        if (id != ShortMonster || block.Length != ShortMonsterLength || block.AsSpan(ShortMonsterAt, ShortMonsterGap).ContainsAnyExcept((byte)0))
            return block;
        return [.. block[..ShortMonsterAt], .. new byte[ShortMonsterGap], .. block[ShortMonsterAt..]];
    }

    public EclCharacter? Monster(int id) => MonsterBlock(id) is { } b ? DqkRecord.MonsterFromFile(b) : null;

    /// <summary>Item template <paramref name="id"/> (1-254) in the engine's order, or null: past the table or an entry whose
    /// first byte is 0xFF (an unused id).</summary>
    public byte[]? ItemTemplate(int id)
    {
        _items ??= Read("ITEM.DAT") ?? [];
        int at = (id - 1) * DqkRecord.FileItemSize;
        if (id is < 1 or > ItemTemplates || at + DqkRecord.FileItemSize > _items.Length || _items[at] == 0xFF)
            return null;
        return DqkRecord.TemplateFromFile(_items.AsSpan(at, DqkRecord.FileItemSize));
    }
}

/// <summary>
/// A saved game (<c>SAVE\SavGam?.QSV</c>, the shipped <c>SAVGAMA.QSV</c>), as the writer 0x36307 lays it out: the 1,024 global
/// bytes ($0001 up), x, y, facing, wall ahead and square byte, four words, the member count, then per member (0x35360) the
/// 414-byte record with its item count at +8, the 17-byte items, the 9-byte effects. The rest up to 7,965 bytes is filler.
/// </summary>
public sealed partial class DqkSave
{
    public const int Size = 7965, Globals = 1024;

    /// <summary>The scroll-bundle item type: its amount says how many scrolls follow it in the file.</summary>
    public const byte ScrollBundle = 0x49;

    public required byte[] GlobalBytes { get; init; }
    public required byte[] Position { get; init; }

    /// <summary>DS:AE67, the mode before this one.</summary>
    public required ushort PreviousMode { get; init; }

    /// <summary>DS:AE57, the mode.</summary>
    public required ushort Mode { get; init; }

    /// <summary>DS:CA03, the loaded wall set.</summary>
    public required ushort WallSet { get; init; }

    /// <summary>DS:CA05, a word only saving, loading and the start touch: kept as it came.</summary>
    public required ushort Word1035 { get; init; }

    public required IReadOnlyList<EclCharacter> Members { get; init; }

    /// <summary>The run-time pointers the file had, by member; only <see cref="Write"/> uses them (null: none).</summary>
    public IReadOnlyList<DqkMemberPointers>? Pointers { get; init; }

    /// <summary>What followed the last member: the start of the item table in memory, which no reader looks at (null: none).</summary>
    public byte[]? Filler { get; init; }

    public static DqkSave Read(ReadOnlySpan<byte> d)
    {
        if (d.Length < Globals + 15)
            throw new InvalidDataException("saved game: too short");
        int at = Globals + 5;
        ushort Word(ReadOnlySpan<byte> s) { at += 2; return BinaryPrimitives.ReadUInt16LittleEndian(s[(at - 2)..]); }
        ushort previous = Word(d), mode = Word(d), walls = Word(d), other = Word(d);
        int count = Word(d);
        if (count > 8)
            throw new InvalidDataException($"saved game: {count} members");
        var members = new List<EclCharacter>();
        var pointers = new List<DqkMemberPointers>();
        for (int k = 0; k < count; k++)
        {
            members.Add(Member(d, ref at, k + 1, out var left));
            pointers.Add(left);
        }
        return new DqkSave
        {
            GlobalBytes = d[..Globals].ToArray(), Position = d.Slice(Globals, 5).ToArray(), PreviousMode = previous,
            Mode = mode, WallSet = walls, Word1035 = other, Members = members, Pointers = pointers,
            Filler = at < d.Length ? d[at..].ToArray() : null,
        };
    }

    /// <summary>One member at <paramref name="at"/>: the record, its items, its effects (0x35360 writes them).</summary>
    private static EclCharacter Member(ReadOnlySpan<byte> d, ref int at, int number, out DqkMemberPointers pointers)
    {
        if (at + DqkRecord.Size > d.Length)
            throw new InvalidDataException($"saved game: member {number} is cut off");
        var record = d.Slice(at, DqkRecord.Size).ToArray();
        at += DqkRecord.Size;
        int items = BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(8));
        var head = record[..PointerBytes];
        var links = new List<byte>();
        bool effects = BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(4)) != 0;
        foreach (int o in (int[])[0x000, 0x004, 0x008])
            record.AsSpan(o, 4).Clear();
        record.AsSpan(0x0C, 0x38).Clear(); // the readied-item pointers and the fight pointer
        var c = new EclCharacter(record, DqkRecord.Size, CreatureLayout.Dqk);
        c.Items.AddRange(ReadItems(d, ref at, items));
        while (effects)
        {
            if (at + 9 > d.Length)
                throw new InvalidDataException($"saved game: member {number}'s effects are cut off");
            c.Effects.Add(DqkRecord.EffectFromFile(d.Slice(at, DqkRecord.FileEffectSize)));
            links.AddRange(d.Slice(at + 5, 4));
            effects = BinaryPrimitives.ReadUInt32LittleEndian(d[(at + 5)..]) != 0;
            at += 9;
        }
        pointers = new DqkMemberPointers { Head = head, Effects = [.. links] };
        return c;
    }

    /// <summary>A roster file (<c>NAME.QCH</c>): one member in the saved game's form.</summary>
    public static EclCharacter ReadMember(ReadOnlySpan<byte> d)
    {
        int at = 0;
        return Member(d, ref at, 1, out _);
    }

    private static byte[] Item(ReadOnlySpan<byte> d, ref int at)
    {
        if (at + DqkRecord.FileItemSize > d.Length)
            throw new InvalidDataException("saved game: an item is cut off");
        at += DqkRecord.FileItemSize;
        return DqkRecord.ItemFromFile(d.Slice(at - DqkRecord.FileItemSize, DqkRecord.FileItemSize));
    }
}

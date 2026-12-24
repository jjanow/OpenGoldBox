using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dqk;

/// <summary>
/// DS offsets of The Dark Queen of Krynn v1.1's program tables (docs/re/dqk-program-tables.md), each the immediate of the
/// instruction in DQK.EXE that reads it (<see cref="DqkProgram.Readers"/>). The program is written in C: every table
/// starts at its first row, unlike the older games' bases one row before it.
/// </summary>
/// <param name="Spells">22 bytes x spell id (ids 1..140).</param>
/// <param name="SpellNames">Far pointer x spell id.</param>
/// <param name="ItemWords">Far pointer x word (1..154).</param>
/// <param name="Experience">0x4C x experience row + 4 x level (0..18): DKoK's eleven rows.</param>
/// <param name="Increments">4 x row: the experience of each level past 17.</param>
/// <param name="SlotMap">Experience row to slot table (0xFF none).</param>
/// <param name="Slots">0x105 x slot table + 9 x (level - 1) + spell level - 1, levels 1..29: whole counts.</param>
/// <param name="Thac0">22 x class + level.</param>
/// <param name="Saves">0x6E x class + 5 x level + save 0..4, levels 0..21.</param>
/// <param name="SpellLists">0x5A x list (0 cleric, 1 white, 2 red and black) + 10 x (spell level - 1) + n, 0 ends.</param>
/// <param name="ItemClassBits">The item usability bit of class 0..6.</param>
/// <param name="ClassLevels">Per class the level from which the hit dice stop.</param>
/// <param name="ThiefBase">8 x (level - 1) + skill - 1.</param>
/// <param name="ThiefRace">8 x race + skill - 1.</param>
/// <param name="ThiefDex">5 x (Dexterity - 9) + skill - 1.</param>
/// <param name="ClassesByRace">29 x race: count, then words.</param>
/// <param name="LevelLimits">7 x race + class.</param>
/// <param name="TurnUndead">11 x (row - 1) + column.</param>
/// <param name="AiSteps">6 x row + attempt.</param>
public sealed record DqkProgramOffsets(int Spells, int SpellNames, int ItemWords, int Experience, int Increments, int SlotMap,
    int Slots, int Thac0, int Saves, int SpellLists, int ItemClassBits, int ClassLevels, int ThiefBase, int ThiefRace, int ThiefDex,
    int ClassesByRace, int LevelLimits, int TurnUndead, int AiSteps);

/// <summary>
/// The Dark Queen of Krynn DOS's program tables and names, v1.1's and by <see cref="DqkRelease"/> the other two releases' (docs/re/dqk-program-tables.md). Nothing of the program is
/// in our code. Classes are 0 cleric, 1 knight, 2 fighter, 3 paladin, 4 ranger, 5 mage, 6 thief.
/// </summary>
public sealed class DqkProgram
{
    /// <summary>v1.1's size and where its data segment starts in the file.</summary>
    public const int V11Size = 449664, DataSegment = 0x63A20;

    /// <summary>The spell table's last id. The name table ends 3 ids earlier (<see cref="SpellCount"/>): 138..140 are item powers
    /// without a name.</summary>
    public const int SpellTableCount = 140;

    public const int SpellCount = 137, ItemWordCount = 154, Classes = 7, ExperienceRows = 11, SlotTables = 8;

    /// <summary>The combat map's tables; directions (dx, dy) at DS:6189.</summary>
    public static CombatMapOffsets CombatMap11 { get; } =
        new(0x6189, 0x6197, 0x62CB, 0x5D0B, 0x5D1B, 0x5D2B, 0x5D2F, 0x5D37, 0x5D3F, null)
        {
            TerrainCount = 77, IconCells = 6, WildClass = 0x5D7B,
        };

    /// <summary>One reader of each table: the file offset of an instruction with a 16-bit displacement or immediate (four
    /// bytes, the table's offset in the last two).</summary>
    public static readonly IReadOnlyDictionary<string, int> Readers = new Dictionary<string, int>
    {
        [nameof(DqkProgramOffsets.Spells)] = 0x620DD,
        [nameof(DqkProgramOffsets.SpellNames)] = 0x4CF2F,
        [nameof(DqkProgramOffsets.ItemWords)] = 0xA1D3,
        [nameof(DqkProgramOffsets.Experience)] = 0x62BC3,
        [nameof(DqkProgramOffsets.Increments)] = 0x62BF7,
        [nameof(DqkProgramOffsets.SlotMap)] = 0x61DA1,
        [nameof(DqkProgramOffsets.Slots)] = 0x61DAE,
        [nameof(DqkProgramOffsets.Thac0)] = 0x62528,
        [nameof(DqkProgramOffsets.Saves)] = 0x62A14,
        [nameof(DqkProgramOffsets.SpellLists)] = 0x5B024,
        [nameof(DqkProgramOffsets.ItemClassBits)] = 0x62673,
        [nameof(DqkProgramOffsets.ClassLevels)] = 0x3E078,
        [nameof(DqkProgramOffsets.ThiefBase)] = 0x6287B,
        [nameof(DqkProgramOffsets.ThiefRace)] = 0x62826,
        [nameof(DqkProgramOffsets.ThiefDex)] = 0x6291D,
        [nameof(DqkProgramOffsets.ClassesByRace)] = 0x3CA5E,
        [nameof(DqkProgramOffsets.LevelLimits)] = 0xBC51,
        [nameof(DqkProgramOffsets.TurnUndead)] = 0x25F6D,
        [nameof(DqkProgramOffsets.AiSteps)] = 0x2E26D,
    };

    /// <summary>The readers of the combat map's tables, in <see cref="CombatMap11"/>'s order.</summary>
    public static readonly IReadOnlyList<(int Reader, int Table)> CombatReaders =
    [
        (0x2B713, 0x6189), (0x23893, 0x6197), (0x2A346, 0x62CB), (0x2D243, 0x5D0B), (0x2CFB9, 0x5D1B), (0x2CFFF, 0x5D2B),
        (0x2D03D, 0x5D2F), (0x2D070, 0x5D37), (0x2D47D, 0x5D3F),
        (0x2C47E, 0x5D7B),
    ];

    private readonly byte[] _exe, _ds;

    /// <summary>The tables' offsets in <see cref="Ds"/>, or null when the program is none of <see cref="DqkRelease.All"/> (another size, or an
    /// instruction of <see cref="Readers"/> is not there).</summary>
    public DqkProgramOffsets? Offsets { get; }

    /// <summary>The data segment by v1.1's offsets: v1.1's own, or another release's tables laid out like it (<see cref="DqkRelease.Shape"/>).</summary>
    public ReadOnlySpan<byte> Ds => _ds;

    /// <summary>The release by the program's length, or null for one that is not known.</summary>
    public DqkRelease? Release { get; }

    public DqkProgram(byte[] exe)
    {
        _exe = exe;
        Release = DqkRelease.Of(exe);
        _ds = Release?.Shape(exe) ?? [];
        if (Release is not { } release)
            return;
        int? Named(int reader) => release.Code(reader) is { } own && Imm(exe, own) is { } table ? release.Table(table) : null;
        var at = Readers.ToDictionary(kv => kv.Key, kv => Named(kv.Value));
        if (at.Values.Any(v => v is null) || CombatReaders.Any(r => Named(r.Reader) != r.Table))
            return;
        int A(string name) => at[name]!.Value;
        Offsets = new DqkProgramOffsets(A(nameof(DqkProgramOffsets.Spells)), A(nameof(DqkProgramOffsets.SpellNames)),
            A(nameof(DqkProgramOffsets.ItemWords)), A(nameof(DqkProgramOffsets.Experience)), A(nameof(DqkProgramOffsets.Increments)),
            A(nameof(DqkProgramOffsets.SlotMap)), A(nameof(DqkProgramOffsets.Slots)), A(nameof(DqkProgramOffsets.Thac0)),
            A(nameof(DqkProgramOffsets.Saves)), A(nameof(DqkProgramOffsets.SpellLists)), A(nameof(DqkProgramOffsets.ItemClassBits)),
            A(nameof(DqkProgramOffsets.ClassLevels)), A(nameof(DqkProgramOffsets.ThiefBase)), A(nameof(DqkProgramOffsets.ThiefRace)),
            A(nameof(DqkProgramOffsets.ThiefDex)), A(nameof(DqkProgramOffsets.ClassesByRace)), A(nameof(DqkProgramOffsets.LevelLimits)),
            A(nameof(DqkProgramOffsets.TurnUndead)), A(nameof(DqkProgramOffsets.AiSteps)));
    }

    public static DqkProgram? Open(DqkFiles files) => files.Read(DqkFiles.Program) is { } exe ? new DqkProgram(exe) : null;

    /// <summary>The word an instruction names: <c>add bx,imm</c>, <c>mov r,[bx+disp]</c>, <c>cmp [bx+disp],..</c> or
    /// <c>push [bx+disp]</c>; null for another one.</summary>
    internal static int? Imm(byte[] exe, int at) => (exe[at], exe[at + 1]) switch
    {
        (0x81, 0xC3) or (0x8A or 0x8B or 0xFF or 0x80, >= 0x80 and < 0xC0) => BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 2)),
        (0x1E, 0xB8) => BinaryPrimitives.ReadUInt16LittleEndian(exe.AsSpan(at + 2)), // push ds; mov ax, imm16
        _ => null,
    };

    /// <summary>The slot table of experience row <paramref name="row"/>, or null (the fighter, the Crown knight,
    /// the thief).</summary>
    public int? SlotTableOf(int row) => Offsets is { } o && _ds[o.SlotMap + row] is var t and not 0xFF ? t : null;

    /// <summary>The string a far pointer of the table at <paramref name="table"/> names.</summary>
    private string Name(int table, int index)
    {
        int at = BinaryPrimitives.ReadUInt16LittleEndian(_ds.AsSpan(table + 4 * index)); // the release's own place
        var s = _exe.AsSpan(Release!.DataSegment + at);
        return System.Text.Encoding.Latin1.GetString(s[..s.IndexOf((byte)0)]);
    }

    /// <summary>Spell names 1..137 (empty for the ids without one), or null.</summary>
    public List<string>? SpellNames() =>
        Offsets is { } o ? [.. Enumerable.Range(1, SpellCount).Select(id => Name(o.SpellNames, id))] : null;

    /// <summary>The item name words, keyed as Curse's (<see cref="Cotab.CotabTextCatalog.ItemWordKey"/> + word).</summary>
    public Dictionary<string, string> ItemWords() => Offsets is { } o
        ? Enumerable.Range(1, ItemWordCount).Select(w => (w, s: Name(o.ItemWords, w))).Where(p => p.s.Length > 0)
            .ToDictionary(p => Cotab.CotabTextCatalog.ItemWordKey + p.w, p => p.s, StringComparer.Ordinal)
        : [];

    /// <summary>The program's texts by key: the item words and <see cref="DqkTextCatalog"/>'s messages and names.</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = ItemWords();
        if (Offsets is not null)
            foreach (var (key, s) in DqkTextCatalog.Read(_exe, Release!))
                texts[key] = s;
        return texts;
    }
}

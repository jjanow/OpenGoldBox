using System.Buffers.Binary;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dkk;

/// <summary>
/// DS offsets of Death Knights of Krynn v1.10's program tables (docs/re/dkk-program-tables.md section 3), each the
/// immediate of the instruction in GAME.OVR that reads it (<see cref="DkkProgram.Readers"/>).
/// </summary>
/// <param name="Spells">16 bytes x spell id (ids 1..114).</param>
/// <param name="SpellNames">string[40], 41 x spell id.</param>
/// <param name="ItemWords">string[20], 21 x word (1..125).</param>
/// <param name="Experience">0xCC x experience row + 4 x level: eleven rows, CoK's ten and the paladin's.</param>
/// <param name="SlotGains">0xCC x row + 8 x level + spell level: the rows' tails.</param>
/// <param name="Thac0">19 x class + level.</param>
/// <param name="Saves">0x5A x class + 5 x level + save.</param>
/// <param name="ItemClassBits">The item usability bit of class 0..7.</param>
/// <param name="ClassLevels">Per class the level from which Constitution and the hit dice stop.</param>
/// <param name="ThiefBase">8 x level + skill 1..8.</param>
/// <param name="ThiefRace">8 x race + skill.</param>
/// <param name="ThiefDex">5 x Dexterity + skill 1..5.</param>
/// <param name="ClassesByRace">15 x race: count, class ids.</param>
/// <param name="TurnUndead">11 x row (1..13) + column 0..10.</param>
/// <param name="AiSteps">5 x row + attempt.</param>
/// <param name="CombatMap">The combat map's tables.</param>
/// <param name="StockFirst">First index of stock list 1..8 (ECL 0x3C).</param>
/// <param name="StockCount">Its count.</param>
/// <param name="StockIds">The ITEM0 template ids by index.</param>
public sealed record DkkProgramOffsets(int Spells, int SpellNames, int ItemWords, int Experience, int SlotGains, int Thac0,
    int Saves, int ItemClassBits, int ClassLevels, int ThiefBase, int ThiefRace, int ThiefDex, int ClassesByRace,
    int TurnUndead, int AiSteps, CombatMapOffsets CombatMap, int StockFirst, int StockCount, int StockIds);

/// <summary>
/// Death Knights of Krynn DOS v1.10's program tables and texts (docs/re/dkk-program-tables.md) over the shared program
/// reader <see cref="PorProgram"/>. Champions' tables taken to levels 14 and 18 and 8 spell levels, with the paladin.
/// Nothing of the program is in our code.
/// </summary>
public sealed class DkkProgram
{
    /// <summary>Size of v1.10's GAME.OVR, the one the reader places and text offsets belong to.</summary>
    public const int V110OverlaySize = 252469;

    public const int SpellCount = 114, ItemWordCount = 125;

    /// <summary>The experience rows with spell-slot gains (<c>tpov_00e5:0000</c>, <c>:071e</c>): 0 / 1 the cleric by deity,
    /// 3..5 the knight by order, 6 the ranger (columns 1..4 druid, 5..8 mage), 7 / 8 the mage by robe, 10 the paladin.
    /// Row 2 (fighter) and 9 (thief) have none.</summary>
    public static readonly IReadOnlyList<int> SlotGainRows = [0, 1, 3, 4, 5, 6, 7, 8, 10];

    /// <summary>
    /// One reader of each table: the GAME.OVR offset of <c>mov al / dl,[di+imm]</c> (8A 85 / 8A 95), <c>mov ax,[di+imm]</c>
    /// (8B 85) or <c>add di,imm</c> (81 C7), and the routine it is in.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> Readers = new Dictionary<string, int>
    {
        [nameof(DkkProgramOffsets.Spells)] = 0xED00,         // tpov_0057:0768 (byte 0, the class)
        [nameof(DkkProgramOffsets.SpellNames)] = 0x2A115,    // tpov_00a3:0509
        [nameof(DkkProgramOffsets.ItemWords)] = 0x327F0,     // tpov_00cf:0659
        [nameof(DkkProgramOffsets.Experience)] = 0x194CD,    // tpov_0061:44c9
        [nameof(DkkProgramOffsets.SlotGains)] = 0x361B9,     // tpov_00e5:00c5
        [nameof(DkkProgramOffsets.Thac0)] = 0x36639,         // tpov_00e5:0545
        [nameof(DkkProgramOffsets.Saves)] = 0x36ABB,         // tpov_00e5:09c7
        [nameof(DkkProgramOffsets.ItemClassBits)] = 0x3672C, // tpov_00e5:0638
        [nameof(DkkProgramOffsets.ClassLevels)] = 0x27288,   // tpov_0092:35e8
        [nameof(DkkProgramOffsets.ThiefBase)] = 0x36C84,     // tpov_00e5:0b90
        [nameof(DkkProgramOffsets.ThiefRace)] = 0x36C6A,     // tpov_00e5:0b76
        [nameof(DkkProgramOffsets.ThiefDex)] = 0x36CBE,      // tpov_00e5:0bca
        [nameof(DkkProgramOffsets.ClassesByRace)] = 0x159D3, // tpov_0061:09cf
        [nameof(DkkProgramOffsets.TurnUndead)] = 0x1FFAF,    // tpov_0089:12a0
        [nameof(DkkProgramOffsets.AiSteps)] = 0xA917,        // tpov_004e:06fc
        [nameof(DkkProgramOffsets.StockFirst)] = 0x3159,     // tpov_002f:293c
        [nameof(DkkProgramOffsets.StockCount)] = 0x3167,     // tpov_002f:294a
        [nameof(DkkProgramOffsets.StockIds)] = 0x319A,       // tpov_002f:297d
    };

    public PorProgram Program { get; }

    /// <summary>The tables' offsets, or null when the program is not v1.10's (its GAME.OVR has another size or an instruction
    /// of <see cref="Readers"/> is not there).</summary>
    public DkkProgramOffsets? Offsets { get; }

    public DkkProgram(PorProgram program)
    {
        Program = program;
        Offsets = Locate(program);
    }

    /// <summary>The program in <paramref name="dir"/>, or null without START.EXE.</summary>
    public static DkkProgram? Open(DaxGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe
            ? new DkkProgram(new PorProgram(File.ReadAllBytes(exe), dir.Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null))
            : null;

    /// <summary>The DS offset an instruction of the overlay reads (see <see cref="Readers"/>), or null when it is another one.</summary>
    internal static int? Imm(byte[] o, int at) =>
        at + 4 <= o.Length && (o[at], o[at + 1]) is (0x8A, 0x85) or (0x8A, 0x95) or (0x8B, 0x85) or (0x81, 0xC7)
            ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(at + 2)) : null;

    private static DkkProgramOffsets? Locate(PorProgram p)
    {
        if (p.Overlay is not { Length: V110OverlaySize } o || DkkFightTables.CombatMap(p) is not { } map)
            return null;
        var at = Readers.ToDictionary(kv => kv.Key, kv => Imm(o, kv.Value));
        if (at.Values.Any(v => v is null || v >= p.Ds.Length))
            return null;
        int A(string name) => at[name]!.Value;
        return new DkkProgramOffsets(A(nameof(DkkProgramOffsets.Spells)), A(nameof(DkkProgramOffsets.SpellNames)),
            A(nameof(DkkProgramOffsets.ItemWords)), A(nameof(DkkProgramOffsets.Experience)), A(nameof(DkkProgramOffsets.SlotGains)),
            A(nameof(DkkProgramOffsets.Thac0)), A(nameof(DkkProgramOffsets.Saves)), A(nameof(DkkProgramOffsets.ItemClassBits)),
            A(nameof(DkkProgramOffsets.ClassLevels)), A(nameof(DkkProgramOffsets.ThiefBase)), A(nameof(DkkProgramOffsets.ThiefRace)),
            A(nameof(DkkProgramOffsets.ThiefDex)), A(nameof(DkkProgramOffsets.ClassesByRace)), A(nameof(DkkProgramOffsets.TurnUndead)),
            A(nameof(DkkProgramOffsets.AiSteps)), map, A(nameof(DkkProgramOffsets.StockFirst)),
            A(nameof(DkkProgramOffsets.StockCount)), A(nameof(DkkProgramOffsets.StockIds)));
    }

    /// <summary>The item name words, keyed as Curse's (<see cref="CotabTextCatalog.ItemWordKey"/> + word).</summary>
    public Dictionary<string, string> ItemWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Offsets is { } o)
            for (int w = 1; w <= ItemWordCount; w++)
                if (Program.PascalString(o.ItemWords + 21 * w, 20) is { Length: > 0 } s)
                    words[CotabTextCatalog.ItemWordKey + w] = s;
        return words;
    }

    /// <summary>The program's texts by key: the item words and <see cref="DkkTextCatalog"/>'s strings.</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = ItemWords();
        foreach (var (key, s) in DkkTextCatalog.Dkk110.Read(Program))
            texts[key] = s;
        return texts;
    }

    /// <summary>Spell names 1..114 (empty for the ids without one), or null.</summary>
    public List<string>? SpellNames() => Offsets is { } o
        ? [.. Enumerable.Range(1, SpellCount).Select(id => Program.PascalString(o.SpellNames + 41 * id, 40) ?? "")] : null;
}

using GoldBox.Core.Ecl;
using static GoldBox.Characters.PorCharacterCodec;

namespace GoldBox.Characters;

/// <summary>
/// Champions of Krynn DOS v1.2: the 409-byte creature record (<c>CHRDATxn.SAV</c>, the roster's <c>NAME.WHO</c>;
/// docs/re/cok-records.md, <c>CreatureLayout.Cok</c>), 63-byte items (<c>.STF</c>, PoR's layout) and 9-byte effects
/// (<c>.SFX</c>). Gender, alignment and status codes are PoR's; races, the class code 7 and the level slot 7 (knight),
/// the money words and the knight's order, the deity and the mage's robe are Krynn's (<see cref="KrynnInfo"/>). Same
/// rules as the other codecs: a field is written only where the document differs from the bytes, so
/// Encode(Decode(x)) == x; what the document has no field for (cure uses, study countdown, level at the last class
/// change) rides in the native record.
/// </summary>
public sealed class CokCharacterCodec() : KrynnCharacterCodec(CreatureLayout.Cok, "Champions of Krynn")
{
    public const int RecordSize = 0x199, MemorizedSlots = 58, SpellCount = 0x6B;
    public const string FormatId = "cok-dos", TableId = "cok";

    /// <summary>The race codes 0..7 (names DS:1140).</summary>
    public static IReadOnlyList<string> Races { get; } =
        ["silvanesti-elf", "qualinesti-elf", "half-elf", "mountain-dwarf", "hill-dwarf", "kender", "human", "monster"];

    /// <summary>The level slots 0xF9..0x100: PoR's with the knight in the monk's place.</summary>
    public static IReadOnlyList<string> LevelSlots { get; } =
        ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "knight"];

    /// <summary>The seven money words from 0xEB.</summary>
    public static IReadOnlyList<string> MoneyKinds { get; } =
        ["silver", "copper", "bronze", "platinum", "steel", "gems", "jewelry"];

    /// <summary>The base classes of class code 0..17 (record 0x5B): PoR's, code 7 the knight.</summary>
    public static IReadOnlyList<string> ClassesOf(int code) => code == 7 ? ["knight"] : PorCharacterCodec.ClassesOf(code);

    /// <summary>The class code naming exactly these classes; 17 for none.</summary>
    public static byte ClassCode(IReadOnlyCollection<string> classes) =>
        classes.Count == 1 && classes.Contains("knight") ? (byte)7
        : classes.Contains("monk") ? throw new FormatException("Champions of Krynn has no monks")
        : PorCharacterCodec.ClassCode(classes);

    internal static int Slot(string cls)
    {
        for (int i = 0; i < LevelSlots.Count; i++)
            if (LevelSlots[i] == cls)
                return i;
        return -1;
    }

    /// <summary>A one-based term (0 = none: null).</summary>
    internal static string? Term(IReadOnlyList<string> terms, int code) =>
        code == 0 ? null : code <= terms.Count ? terms[code - 1] : $"code-{code}";

    /// <summary>The one-based code of a term or <c>code-N</c>; null = 0.</summary>
    internal static int TermCode(IReadOnlyList<string> terms, string? name, string what, string game)
    {
        if (name is null)
            return 0;
        for (int i = 0; i < terms.Count; i++)
            if (terms[i] == name)
                return i + 1;
        int c = CharacterTerms.Code([], name);
        return c is >= 0 and <= 255 ? c : throw new FormatException($"'{name}' is no {what} of {game}");
    }

    public override string Format => FormatId;
    public override string Table => TableId;
    protected override byte[] NewRecord() => Template();

    /// <summary>A new CoK record: zero-filled, with the in-play byte and the icon size create gives.</summary>
    public static byte[] Template()
    {
        var r = new byte[RecordSize];
        r[0x189] = 1;
        r[0x138] = 1;
        return r;
    }

    public static CharacterItem DecodeItem(byte[] it)
    {
        if (it.Length != ItemSize)
            throw new FormatException($"a CoK item record is {ItemSize} bytes, this one {it.Length}");
        return PorCharacterCodec.DecodeItem(it, TableId);
    }

    public static byte[] EncodeItem(CharacterItem item)
    {
        if (item.Table != TableId)
            throw new FormatException($"an item of table {item.Table}; Champions of Krynn's item ids are not mapped from it");
        return PorCharacterCodec.EncodeItem(item, TableId);
    }
}

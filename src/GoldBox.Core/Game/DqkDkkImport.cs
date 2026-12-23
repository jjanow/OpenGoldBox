using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's import of a Death Knights character (docs/re/dqk-dkk-import.md; DQK.EXE file offsets): the record
/// 0x33EC5, its caster part 0x35181, the effects 0x34858, the items 0x3497B, with the program's three number maps (0x34D51 item name
/// words, 0x34E27 effects, 0x35003 spells) and its fight icon (0x3A4C1). Oracle: <c>tools/scripts/dqk_dkk_import_oracle.py</c>.
/// Not here: the cap of the hit points at the most a class and level can roll (0x600FB; we cap no hit points). The statistics and class values after the
/// load are <see cref="Recalculations"/>; putting readied items of type 0x3A on again (0x5E515) needs a game: the host's <c>DqkCharacterLoad</c>.
/// </summary>
public static class DqkDkkImport
{
    /// <summary>The record's copies (Death Knights' offset, Dark Queen's, bytes) in the program's order.</summary>
    public static readonly (int From, int To, int Count)[] Moves =
    [
        (0x10, 0x78, 12), (0x1C, 0x84, 1), (0x1D, 0x85, 1), (0x1E, 0x86, 1), (0x1F, 0x87, 1), (0x20, 0x58, 1), (0x21, 0x5A, 1),
        (0x22, 0x19A, 1), (0x23, 0x19B, 1), (0x24, 0x19D, 1), (0x25, 0x88, 1), (0x26, 0x52, 2), (0x28, 0x89, 1), (0x29, 0x8A, 1),
        (0x2A, 0x8B, 5), (0x2F, 0x90, 1), (0x30, 0x91, 1), (0x31, 0x5C, 1), (0x32, 0x93, 8), (0x3E, 0x9B, 1), (0x3F, 0x4C, 6),
        (0x4D, 0x9E, 8), (0x45, 0xA5, 8), (0x55, 0x60, 1), (0x56, 0x62, 1), (0x57, 0xB3, 2), (0x59, 0xB5, 2), (0x5B, 0xB7, 2),
        (0x5D, 0xB9, 2), (0x5F, 0xBB, 1), (0x60, 0xBC, 1), (0x61, 0xBD, 1), (0x62, 0x44, 4), (0x66, 0x48, 4), (0x6A, 0xBE, 1),
        (0x6B, 0xBF, 1), (0x6C, 0xC0, 1), (0x6D, 0x54, 2), (0x70, 0xC3, 1), (0x71, 0xC4, 1), (0x72, 0xC5, 1), (0x73, 0xC6, 1),
        (0x7A, 0xC7, 1), (0x7B, 0xC8, 1), (0x7C, 0xC9, 1), (0xB5, 0xCA, 1), (0xB6, 0xCB, 1), (0xB7, 0x56, 2), (0xC1, 0xCC, 1),
        (0xC6, 0xCD, 1), (0xC7, 0x64, 1), (0xC8, 0x18B, 1), (0xC9, 0x66, 1), (0xCA, 0x18C, 1), (0xCB, 0x18D, 1), (0xCC, 0x18E, 2),
        (0xCE, 0x190, 2), (0xD0, 0x192, 2), (0xD2, 0x194, 2), (0xD4, 0x196, 2), (0xD6, 0x198, 1),
    ];

    /// <summary>The bytes the program caps by class and level (rolled, maximum, current hit points and those before a drain).</summary>
    public static readonly int[] HitPointBytes = [0x89, 0xBE, 0xC0, 0x198];

    /// <summary>The caster part's slot lists: eight levels each.</summary>
    private static readonly (int From, int To)[] SlotLists = [(0xBC, 0x167), (0xC4, 0x170), (0xCC, 0x182), (0xD4, 0x179)];

    private const int Memorised = 0x4A, MemorisedTo = 0xCE, KnownFrom = 0x4A, KnownCount = 0x72, Icon = 0xC4;

    private const byte Dropped = 0x36;

    private static readonly Dictionary<byte, byte> Words = Map(
        "12:138 38:139 40:140 52:141 59:142 67:126 68:143 69:127 74:144 75:145 76:146 77:129 84:147 85:148 86:149 96:150 105:135 119:151 "
        + "120:152 124:153");

    private static readonly Dictionary<byte, byte> Effects = Map(
        "2:129 6:130 7:131 9:74 13:71 32:69 34:32 40:0 48:13 57:118 58:123 59:57 60:122 61:68 65:6 66:60 67:101 68:102 69:132 70:133 "
        + "74:121 75:134 76:135 77:136 78:0 79:137 80:138 81:124 85:0 87:79 90:0 91:140 93:66 96:141 97:142 99:143 100:0 104:0 106:0 "
        + "108:0 114:200 115:145 116:146 117:147 118:148 120:0 121:0");

    private static readonly Dictionary<byte, byte> Spells = Map(
        "2:90 4:96 7:105 17:102 40:56 53:36 56:110 57:127 59:53 60:111 61:130 62:131 63:112 64:133 65:134 66:113 72:114 90:119 95:135 "
        + "96:132 97:136 98:118 99:137 101:57 102:59 103:60 104:61 105:62 106:63 107:64 108:115 109:116 110:117 111:120 112:122 113:121 "
        + "114:123");

    private static Dictionary<byte, byte> Map(string pairs) => pairs.Split(' ').Select(p => p.Split(':'))
        .ToDictionary(p => byte.Parse(p[0]), p => byte.Parse(p[1]));

    /// <summary>An item name word, an effect id, a spell id in Dark Queen's numbers; what the program doesn't list stays.</summary>
    public static byte Word(byte id) => Words.GetValueOrDefault(id, id);
    public static byte Effect(byte id) => Effects.GetValueOrDefault(id, id);
    public static byte Spell(byte id) => Spells.GetValueOrDefault(id, id);

    /// <summary>
    /// The fight icon 0x3A4C1 gives by gender, race and class; 0 where it names none. Rows: male, female; columns: classes 0-16.
    /// Classes 0 and 11 (cleric) and 5 (mage) have a second icon for an alignment that isn't good (number not a multiple of 3).
    /// </summary>
    public static byte FightIcon(int gender, int race, int cls, int alignment)
    {
        if (cls is < 0 or > 16)
            return 0;
        bool female = gender != 0;
        if (race is not (3 or 4 or 5) && alignment % 3 != 0)
            switch (cls)
            {
                case 0 or 11: return (byte)(female ? 0x19 : 0x1A);
                case 5: return (byte)(female ? 0x20 : 0x1C);
            }
        ReadOnlySpan<byte> row = (race, female) switch
        {
            (3 or 4, false) => [0x25, 0, 0x22, 0x22, 0x22, 0, 0x27, 0, 0x22, 0x22, 0x22, 0x25, 0x27, 0x22, 0x22, 0x22, 0x27],
            (3 or 4, true) => [0x26, 0, 0x24, 0x24, 0x24, 0, 0x28, 0, 0x24, 0x24, 0x24, 0x26, 0x28, 0x24, 0x24, 0x24, 0x28],
            (5, false) => [0x2F, 0, 0x2B, 0, 0x2A, 0, 0x2E, 0, 0x2B, 0x2B, 0x2A, 0x2F, 0x2E, 0x2B, 0x2B, 0x2B, 0x2E],
            (5, true) => [0x2B, 0, 0x2D, 0, 0x2C, 0, 0x2D, 0, 0x2D, 0x2D, 0x2C, 0x2B, 0x2D, 0x2D, 0x2D, 0x2D, 0x2D],
            (_, false) => [0x17, 0, 0x03, 0x02, 0x08, 0x1B, 0x11, 0x01, 0x03, 0x03, 0x08, 0x17, 0x11, 0x03, 0x03, 0x03, 0x11],
            (_, true) => [0x18, 0x0C, 0x0A, 0x0B, 0x0E, 0x1F, 0x14, 0, 0x0A, 0x0A, 0x0E, 0x18, 0x14, 0x0A, 0x0A, 0x0A, 0x14],
        };
        return row[cls];
    }

    /// <summary>The 414-byte record of a joined Death Knights record (<see cref="DkkRecord"/>), no list attached and no hit points capped.</summary>
    public static byte[] Record(ReadOnlySpan<byte> dkk)
    {
        var (from, caster) = DkkRecord.Split(dkk);
        var r = new byte[DqkRecord.Size];
        from.AsSpan(1, 15).CopyTo(r.AsSpan(DqkRecord.NameOffset));
        r[DqkRecord.NameOffset + Math.Min((int)from[0], 15)] = 0;
        foreach (var (at, to, count) in Moves)
        {
            from.AsSpan(at, count).CopyTo(r.AsSpan(to));
            // the second of the eight levels (druid there, knight here) comes from the last one; the second list starts on that one's place
            if (at is 0x4D or 0x45)
                r[to + 1] = r[to + 7];
            if (at == 0x45)
                r.AsSpan(to + 7, 8).Clear();
        }
        if (r[0x5A] == 7)
            r[0x5A] = 1; // the knight's class number
        r[Icon] = FightIcon(r[0x60], r[0x58], r[0x5A], r[0x62]);
        if (caster is null)
            return r;
        for (int i = 0; i < Memorised; i++)
            r[MemorisedTo + i] = Spell(caster[i]);
        for (int i = 0; i < KnownCount; i++)
            if (caster[KnownFrom + i] != 0)
            {
                int bit = Spell((byte)(i + 1)) - 1;
                r[DqkRecord.KnownSpells + bit / 8] |= (byte)(1 << (bit % 8));
            }
        foreach (var (at, to) in SlotLists)
            caster.AsSpan(at, 8).CopyTo(r.AsSpan(to));
        return r;
    }

    /// <summary>
    /// An item in Dark Queen's numbers (both in our 63-byte form, where the two games' 17 bytes stand alike). The effect bytes: three spells on a scroll; else the second is an effect when the third is 0x80 and a spell when not.
    /// </summary>
    public static byte[] Item(ReadOnlySpan<byte> dkk)
    {
        const int type = PodRecord.ItemType, words = type + 1, effect = type + 14;
        var item = new byte[EclCharacter.ItemRecordSize];
        dkk.Slice(type, DqkRecord.FileItemSize).CopyTo(item.AsSpan(type));
        for (int i = words; i < words + 3; i++)
            item[i] = Word(item[i]);
        static byte Marked(byte b) => (byte)(Spell((byte)(b & 0x7F)) | b & 0x80);
        if (item[type] is 0x27 or 0x28 or 0x49)
            for (int i = effect; i < effect + 3; i++)
                item[i] = Marked(item[i]);
        else
            item[effect + 1] = item[effect + 2] == 0x80 ? Effect(item[effect + 1]) : Marked(item[effect + 1]);
        if (item[type] == 0x34)
            (item[type], item[effect + 2]) = (0x33, 0);
        return item;
    }

    /// <summary>
    /// The whole import: record, items, effects (an effect whose number has no counterpart stays as number 0, as in the program).
    /// Items of type 0x36 stay behind. The program's walk ends at the first one it removes, whose link it has just cleared, so a second
    /// one came along: fixed (docs/re/original-bugs.md), <paramref name="faithful"/> keeps it.
    /// </summary>
    public static EclCharacter Import(ReadOnlySpan<byte> dkk, IEnumerable<byte[]> items, IEnumerable<byte[]> effects, bool faithful = false)
    {
        var c = new EclCharacter(Record(dkk), DqkRecord.Size, CreatureLayout.Dqk);
        bool dropped = false;
        foreach (var i in items)
            if (i[PodRecord.ItemType] == Dropped && !(faithful && dropped))
                dropped = true;
            else
                c.Items.Add(Item(i));
        foreach (var e in effects)
        {
            var effect = DqkRecord.EffectFromFile(e);
            effect[0] = Effect(effect[0]);
            c.Effects.Add(effect);
        }
        return c;
    }

    /// <summary>What follows the import: the statistics 0x0A7C2 and the class values 0x624E1. The program leaves the second out for a whole save (original-bugs.md).
    /// The statistics once more, as her character page does before anything is seen: the armour and to-hit with items the class pass took off.</summary>
    public static Action<EclCharacter> Recalculations(PodRecalc recalc, sbyte partyModifier = 0) => c =>
    {
        recalc.Stat(c, partyModifier);
        recalc.Class(c);
        recalc.Stat(c, partyModifier);
    };
}

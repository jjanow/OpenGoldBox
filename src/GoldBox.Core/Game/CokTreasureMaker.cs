using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// CoK's random item maker <c>tpov_00b3:1039</c>(type, buffer) (docs/re/cok-items.md section 10), TREASURE's random
/// items. Curse's partner is <see cref="TreasureMaker.MakeCotab"/>; CoK's branches differ: the plussed types are
/// 1–0x25, 0x32, 0x3B, 0x46 and 0x47 with the plus <see cref="PlusRoll"/>; 0x27 and 0x28 are scrolls of 1d3 spells
/// from the program's spell lists (DS:423A..); 0x30, 0x34 and 0x35 copy an entry of the random item array (DS:0B88);
/// any other type keeps only its type. The two tables are the player's program data (GoldBox.Data); without them the
/// copy step or the spell ids are skipped and noted in <see cref="Diagnostics"/>.
/// </summary>
public sealed class CokTreasureMaker
{
    /// <summary>Words of the random item array the maker reads (entry 0x31 + 7).</summary>
    public const int TableWords = 0x39;

    /// <summary>Bytes of the scroll spell lists from DS:423A (the last list, DS:42A8, has four).</summary>
    public const int ScrollBytes = 0x73;

    private readonly ushort[]? _table;
    private readonly byte[]? _scrolls;

    /// <param name="table">The words at DS:0B88 onward (at least <see cref="TableWords"/>), or null.</param>
    /// <param name="scrolls">The bytes at DS:423A onward (at least <see cref="ScrollBytes"/>), or null.</param>
    public CokTreasureMaker(IReadOnlyList<ushort>? table, IReadOnlyList<byte>? scrolls)
    {
        _table = table is { Count: >= TableWords } ? table.Take(TableWords).ToArray() : null;
        _scrolls = scrolls is { Count: >= ScrollBytes } ? scrolls.Take(ScrollBytes).ToArray() : null;
    }

    /// <summary>Problems met (a table missing).</summary>
    public List<string> Diagnostics { get; } = [];

    private const int Type = 0x2E, Word3 = 0x2F, Word2 = 0x30, Word1 = 0x31, Plus = 0x32, SaveBonus = 0x33,
        Hidden = 0x35, Weight = 0x37, Count = 0x39, Value = 0x3A, Props = 0x3C;

    /// <summary>The plus (<c>tpov_00b3:1005</c>): 1d10 1–9 → 1, 10 → 2.</summary>
    public static byte PlusRoll(int d10) => d10 == 10 ? (byte)2 : (byte)1;

    /// <summary>Whether <paramref name="type"/> gets a plus and the weapon / armour words.</summary>
    public static bool Plussed(byte type) => type is >= 1 and <= 0x25 or 0x32 or 0x3B or 0x46 or 0x47;

    /// <summary>
    /// One item of base <paramref name="type"/>. <paramref name="random"/> answers Random(n) (0..n−1); the program's
    /// dice (<c>tpov_00db:1216</c>) are 1 + Random(n).
    /// </summary>
    public byte[] Make(byte type, Func<int, int> random)
    {
        int D(int sides) => random(sides) + 1;
        var r = new byte[EclCharacter.ItemRecordSize]; // zeroed, next = nil
        r[Hidden] = 6;
        r[Type] = type;
        byte magic = 0;
        if (Plussed(type))
        {
            r[Plus] = PlusRoll(D(10));
            byte plusWord = (byte)(r[Plus] + 0x6E);
            switch (type)
            {
                case 7: // 1d5 after the plus roll; a 5 copies entry 0x31
                    if (D(5) == 5)
                        magic = 0x31;
                    r[Word1] = 7;
                    r[Word2] = plusWord;
                    break;
                case 0x0C or 0x1E:
                    r[Word1] = type;
                    r[Word2] = plusWord;
                    break;
                case 0x1F:
                    r[Word1] = type;
                    r[Word2] = 0x30;
                    r[Word3] = plusWord;
                    r[Hidden] = 4;
                    break;
                case >= 0x20 and <= 0x24:
                    r[Word1] = type;
                    r[Word2] = 0x2F;
                    r[Word3] = plusWord;
                    r[Hidden] = 4;
                    break;
                case 0x32:
                    r[Word1] = 0x32;
                    r[Word2] = 0x5A;
                    r[Plus] = 4;
                    r[Word3] = 0x6B;
                    break;
                case 0x3B:
                    r[Word1] = 0x2E;
                    r[Word2] = 0x31;
                    r[Word3] = plusWord;
                    break;
                default:
                    r[Word1] = type;
                    r[Word2] = plusWord;
                    break;
            }
            r[SaveBonus] = 0;
            r[Count] = 0;
            var (weight, count) = WeaponWeight(type);
            Put16(r, Weight, weight);
            if (count != 0)
                r[Count] = count;
            Put16(r, Value, unchecked((ushort)((sbyte)r[Plus] * ValueMultiplier(type))));
        }
        else if (type is 0x27 or 0x28)
            Scroll(r, type, D);
        else
            magic = type switch
            {
                0x34 => 0x21,
                0x35 => 0x09,
                0x30 => D(8) <= 5 ? (byte)0x11 : (byte)0x01,
                _ => 0,
            };
        if (magic != 0)
            CopyFromTable(r, magic);
        return r;
    }

    /// <summary>
    /// The scrolls (0x27 and 0x28): 1d3 spells (word 3 = 99 + that), plus 1, weight 25. Type 0x27 rolls 1d2 for its
    /// list pair (1: words 0x78 / 0x28, 0x35 = 0x14; 2: 0x77 / 0x28, 0x35 = 0x24); type 0x28 has one pair (words
    /// 0x26 / 0x27, 0x35 = 0). Per spell 1d4 for the level, then the id from that level's list (sizes 8 3 6 7, 7 6 6 4
    /// and 4 7 4 4); value += 150 × level.
    /// </summary>
    private void Scroll(byte[] r, byte type, Func<int, int> d)
    {
        r[Hidden] = 4;
        int n = d(3);
        int kind;
        if (type == 0x27)
        {
            kind = d(2) == 1 ? 3 : 2;
            r[Word1] = (byte)(kind == 3 ? 0x78 : 0x77);
            r[Word2] = 0x28;
        }
        else
        {
            kind = 0;
            r[Word1] = 0x26;
            r[Word2] = 0x27;
        }
        r[Word3] = (byte)(n + 99);
        r[Plus] = 1;
        Put16(r, Weight, 25);
        r[Count] = 0;
        for (int k = 1; k <= n; k++)
        {
            int level = d(4);
            // (list base from DS:423A, sides) per level 1..4
            (int Base, int Sides) list = (kind, level) switch
            {
                (2, 1) => (0x28, 8), (2, 2) => (0x32, 3), (2, 3) => (0x3C, 6), (2, _) => (0x46, 7),
                (3, 1) => (0x50, 7), (3, 2) => (0x5A, 6), (3, 3) => (0x64, 6), (3, _) => (0x6E, 4),
                (_, 1) => (0x00, 4), (_, 2) => (0x0A, 7), (_, 3) => (0x14, 4), _ => (0x1E, 4),
            };
            int id = d(list.Sides);
            if (_scrolls is null)
                Diagnostics.Add($"CoK scroll spell lists missing: spell {k} of a type {type:X2} scroll left 0");
            else
                r[Props + k - 1] = _scrolls[list.Base + id];
            Put16(r, Value, unchecked((ushort)(Get16(r, Value) + level * 150)));
        }
        r[Hidden] = kind switch { 2 => 0x24, 3 => 0x14, _ => 0 };
    }

    /// <summary>Weight and count of a plussed item (the program's list order); unlisted types get 4 with count 20.</summary>
    public static (ushort Weight, byte Count) WeaponWeight(byte type) => type switch
    {
        1 or 0x11 => (75, 0),
        6 or 0x0E or 0x0F or 0x17 or 0x19 or 0x25 or 0x1D or 0x43 => (50, 0),
        9 => (125, 0),
        8 or 0x10 or 0x18 => (100, 0),
        0x46 or 0x1F => (150, 0),
        0x47 => (175, 0),
        4 or 0x32 => (10, 0),
        5 => (5, 20),
        0x0A or 0x12 => (60, 0),
        0x16 => (80, 0),
        7 => (20, 0),
        0x0D => (40, 0),
        0x13 => (35, 0),
        0x14 or 0x20 => (250, 0),
        0x21 => (400, 0),
        0x22 => (300, 0),
        0x23 => (350, 0),
        0x24 => (450, 0),
        0x1C or 0x3B => (1, 0),
        _ => (4, 20),
    };

    /// <summary>Value per point of plus.</summary>
    public static int ValueMultiplier(byte type) => type switch
    {
        0x25 => 1250,
        0x1E => 75,
        0x20 or 0x21 or 0x32 => 1500,
        0x22 => 1750,
        0x23 => 2000,
        0x24 => 2500,
        _ => 1000,
    };

    /// <summary>Entry <paramref name="magic"/> of the random item array: the low bytes of words n..n+2 → 0x2F..0x31,
    /// plus and save bonus 1, weight word n+3, count 0, value word n+4, low bytes of n+5..n+7 → props.</summary>
    private void CopyFromTable(byte[] r, byte magic)
    {
        r[Plus] = 1;
        r[SaveBonus] = 1;
        r[Count] = 0;
        if (_table is null)
        {
            Diagnostics.Add($"CoK random item array missing: entry {magic} not copied");
            return;
        }
        for (int f = 0; f < 3; f++)
            r[Word3 + f] = (byte)_table[magic + f];
        Put16(r, Weight, _table[magic + 3]);
        Put16(r, Value, _table[magic + 4]);
        for (int f = 0; f < 3; f++)
            r[Props + f] = (byte)_table[magic + 5 + f];
    }

    private static void Put16(byte[] r, int o, ushort v) { r[o] = (byte)v; r[o + 1] = (byte)(v >> 8); }
    private static ushort Get16(byte[] r, int o) => (ushort)(r[o] | r[o + 1] << 8);
}

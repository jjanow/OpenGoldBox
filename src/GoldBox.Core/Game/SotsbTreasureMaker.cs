namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's random treasure (read s160, docs/re/sotsb-town.md section 3 "Random treasure"): TREASURE
/// with an item id of 0x80 + n (<c>tpov_0050:1e3d</c>) rolls n item types (<see cref="RollType"/>) and makes each with
/// <c>tpov_013c:10f2</c> (<see cref="Make"/>), each new record the treasure list's new head. Not PoR's maker: its own
/// type roll (every 1d100 lands on a type, no leftover), 67-byte records, its own plus roll, weights and values, scrolls
/// from two spell tables (DS:580C cleric, DS:585C magic-user) and seven rows of the random item array DS:0A28 (rows 1,
/// 9, … 0x31, eight words each, as PoR's layout). Dice are <c>tpov_0145:11c6(sides, 1)</c> = 1 + Random(sides), in the
/// program's order.
/// </summary>
public sealed class SotsbTreasureMaker(IReadOnlyList<ushort>? rows)
{
    public const int RecordSize = 0x43;
    /// <summary>DS:580C..58A7: the scroll spell tables (cleric rows at 580C + 10·(level − 1), magic-user rows at
    /// 585C + 11·(level − 1); index the die, 1-based).</summary>
    public const int ScrollTablesDs = 0x580C, ScrollTablesLength = 0x9C;

    /// <summary>The program's scroll spell ids at DS:580C..58A7 (v1.3), the maker's rule table (as its weights and
    /// values): byte i is DS:580C + i.</summary>
    public static readonly byte[] ScrollTables =
    [
        0x07, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x00, 0x00, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x00, 0x00,
        0x00, 0x25, 0x26, 0x27, 0x28, 0x2E, 0x2A, 0x2B, 0x2C, 0x00, 0x00, 0x3A, 0x42, 0x43, 0x44, 0x45, 0x46, 0x00, 0x00, 0x00,
        0x00, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x00, 0x00, 0x00, 0x00, 0x24, 0x38, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x4D, 0x4E, 0x4F, 0x50, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x5A, 0x60, 0x62, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x09, 0x0A, 0x0D, 0x10, 0x11, 0x13, 0x14, 0x0E, 0x0F, 0x0C, 0x00, 0x1D, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x00,
        0x00, 0x00, 0x00, 0x2D, 0x2E, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x2F, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56,
        0x57, 0x58, 0x59, 0x64, 0x00, 0x5B, 0x5C, 0x5D, 0x5E, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x6F, 0x70, 0x71, 0x72,
        0x6E, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x73, 0x74, 0x75, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    ];
    /// <summary>The random item rows the maker reaches: 1, 9, 0x11, 0x19, 0x21, 0x29, 0x31 (seven entries).</summary>
    public const int RowCount = 7;

    private const int Type = 0x2E, Words = 0x2F, Plus = 0x32, Bonus = 0x33, Hidden = 0x35, Weight = 0x37, Count = 0x39,
        Value = 0x3A, Props = 0x3B;

    /// <summary>Problems met (no random item array).</summary>
    public List<string> Diagnostics { get; } = [];

    /// <summary><c>tpov_0050:1e3d</c>'s type roll for one item (<paramref name="random"/> answers Random(n)).</summary>
    public static byte RollType(Func<int, int> random)
    {
        int D(int sides) => random(sides) + 1;
        int x = D(100);
        if (x <= 0x1F)
        {
            int y = D(100);
            if (y <= 20)
                return D(10) switch { <= 2 => 6, <= 6 => 8, <= 8 => 0x46, 9 => 0x0F, _ => 0x1D };
            if (y <= 44)
                return D(3) switch { 1 => 5, 2 => 0x0C, _ => 0x1E };
            if (y <= 60)
                return D(20) switch { <= 3 => 7, <= 6 => 0x18, <= 9 => 0x16, <= 12 => 0x19, <= 14 => 0x17, <= 17 => 0x1C, _ => 0x0F };
            if (D(4) < 4)
                return D(20) switch { <= 8 => 0x12, <= 13 => 0x11, 14 => 0x0D, 15 => 0x10, <= 18 => 0x13, _ => 0x14 };
            return D(8) switch { 1 => 1, <= 3 => 4, <= 5 => 9, 6 => 0x0A, 7 => 0x0E, _ => 0x47 };
        }
        if (x <= 0x3E) return 0x27;
        if (x <= 0x46) return 0x28;
        if (x <= 0x50) return 0x25;
        if (x <= 0x55) return 0x3B;
        if (x <= 0x5F)
            return D(20) switch { <= 3 => 0x1F, <= 11 => 0x23, <= 16 => 0x24, 17 => 0x20, 18 => 0x21, _ => 0x22 };
        return D(6) switch { <= 2 => 0x32, <= 4 => 0x2F, 5 => 0x34, _ => 0x35 };
    }

    /// <summary><c>tpov_013c:10b0</c>: the plus, 1d10: 1–6 → 1, 7–9 → 2, 10 → 3.</summary>
    public static byte PlusRoll(int d10) => d10 <= 6 ? (byte)1 : d10 <= 9 ? (byte)2 : (byte)3;

    /// <summary><c>tpov_013c:10f2</c>(type, var item): one 67-byte record (zeroed; +0x35 = 6, +0x2E = the type).</summary>
    public byte[] Make(byte type, Func<int, int> random)
    {
        int D(int sides) => random(sides) + 1;
        var r = new byte[RecordSize];
        r[Hidden] = 6;
        r[Type] = type;
        int row = 0; // [bp-4]
        if (type is >= 1 and <= 0x25 or 0x32 or 0x46 or 0x47 or 0x3B)
        {
            byte plus = PlusRoll(D(10));
            r[Plus] = plus;
            byte plusWord = (byte)(plus + 0x6E); // item words 111.. = "+1".."+3"
            switch (type)
            {
                case 0x1D: r[Words + 2] = 0x1D; r[Words + 1] = 0x1C; r[Words] = plusWord; r[Hidden] = 4; break;
                case 7:
                    if (D(5) == 5)
                        row = 0x31;
                    r[Words + 2] = 7; r[Words + 1] = plusWord;
                    break;
                case 0x0C or 0x1E: r[Words + 2] = type; r[Words + 1] = plusWord; break;
                case 0x1F: r[Words + 2] = 0x1F; r[Words + 1] = 0x30; r[Words] = plusWord; r[Hidden] = 4; break;
                case >= 0x20 and <= 0x24: r[Words + 2] = type; r[Words + 1] = 0x2F; r[Words] = plusWord; r[Hidden] = 4; break;
                case 0x32: r[Words + 2] = 0x32; r[Words + 1] = 0x5A; r[Plus] = 4; r[Words] = 0x6B; break;
                case 0x3B: r[Plus] = 1; r[Bonus] = 1; r[Words + 2] = 0x2E; r[Words + 1] = 0x31; r[Words] = 0x6F; break;
                default: r[Words + 2] = type; r[Words + 1] = plusWord; break;
            }
            r[Count] = 0;
            ushort weight;
            switch (type)
            {
                case 1 or 0x11: weight = 0x4B; break;
                case 6 or 0x0E or 0x0F or 0x17 or 0x19 or 0x25 or 0x1D: weight = 0x32; break;
                case 9: weight = 0x7D; break;
                case 8 or 0x10 or 0x18: weight = 100; break;
                case 0x46 or 0x1F: weight = 0x96; break;
                case 0x47: weight = 0xAF; break;
                case 4 or 0x32: weight = 10; break;
                case 5: weight = 5; r[Count] = 0x14; break;
                case 0x0A or 0x12: weight = 0x3C; break;
                case 0x16: weight = 0x50; break;
                case 7: weight = 0x14; break;
                case 0x0D: weight = 0x28; break;
                case 0x13: weight = 0x23; break;
                case 0x14 or 0x20: weight = 0xFA; break;
                case 0x21: weight = 400; break;
                case 0x22: weight = 300; break;
                case 0x23: weight = 0x15E; break;
                case 0x24: weight = 0x1C2; break;
                case 0x1C or 0x3B: weight = 1; break;
                default: weight = 4; r[Count] = 0x14; break;
            }
            SetWord(r, Weight, weight);
            int p = (sbyte)r[Plus];
            int value = type switch
            {
                0x0C or 5 or 0x1E => p * 0x32,
                0x25 => p * 0x4E2,
                0x20 or 0x21 => p * 0x5DC,
                0x22 => p * 0x6D6,
                0x23 => p * 2000,
                0x24 => p * 0x9C4,
                0x32 => p * 0x5DC,
                _ => p * 1000,
            };
            SetWord(r, Value, (ushort)value);
        }
        else if (type is 0x27 or 0x28)
        {
            int n = D(3);
            r[Words] = (byte)(n + 0x63);     // "1 Spell".."3 Spells"
            r[Words + 1] = 0x27;              // "Scroll"
            r[Words + 2] = type == 0x28 ? (byte)0x26 : (byte)0x28; // "Cler" / "Mage"
            r[Plus] = 1;
            SetWord(r, Weight, 0x19);
            r[Count] = 0;
            for (int k = 1; k <= n; k++)
            {
                int level;
                byte spell;
                if (type == 0x27)
                {
                    level = D(7);
                    r[Hidden] = 4;
                    int sides = level switch { 1 => 10, 2 => 7, 3 => 11, 4 => 10, 5 => 4, 6 => 5, _ => 3 };
                    int[] bases = [0x585C, 0x5867, 0x5872, 0x587D, 0x5888, 0x5893, 0x589E];
                    spell = Scroll(bases[level - 1] + D(sides));
                }
                else
                {
                    level = D(6);
                    r[Hidden] = 0;
                    int sides = level switch { 1 => 8, 2 => 7, 3 => 8, 4 => 6, 5 => 6, _ => 2 };
                    int[] bases = [0x580C, 0x5816, 0x5820, 0x582A, 0x5834, 0x583E];
                    spell = Scroll(bases[level - 1] + D(sides));
                }
                r[Props + k] = spell;
                SetWord(r, Value, (ushort)(level * 0x96 + Word(r, Value)));
            }
        }
        else
        {
            row = type switch
            {
                0x34 => 0x21,
                0x35 => 9,
                0x2F => D(8) switch { <= 2 => 1, <= 4 => 0x11, <= 6 => 0x19, _ => 0x29 },
                _ => 0,
            };
        }
        if (row != 0)
            CopyRow(r, row);
        return r;
    }

    // tpov_013c:1873: the row's eight words (index row + field from DS:0A28): three name words, plus 1, bonus 0, the
    // weight, count 0, the value and three property bytes (+0x3C..0x3E).
    private void CopyRow(byte[] r, int row)
    {
        if (rows is null || rows.Count < row + 8)
        {
            Diagnostics.Add($"(b) a host without that part (play wires it): SotSB random item row {row}: no random item array (DS:0A28); skipped");
            return;
        }
        for (int k = 0; k <= 2; k++)
            r[Words + k] = (byte)rows[row + k];
        r[Plus] = 1;
        r[Bonus] = 0;
        SetWord(r, Weight, rows[row + 3]);
        r[Count] = 0;
        SetWord(r, Value, rows[row + 4]);
        for (int k = 1; k <= 3; k++)
            r[Props + k] = (byte)rows[row + 4 + k];
    }

    private byte Scroll(int ds)
    {
        return ScrollTables[ds - ScrollTablesDs];
    }

    private static ushort Word(byte[] r, int o) => (ushort)(r[o] | r[o + 1] << 8);

    private static void SetWord(byte[] r, int o, ushort v)
    {
        r[o] = (byte)v;
        r[o + 1] = (byte)(v >> 8);
    }
}

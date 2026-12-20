using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// CoK's TREASURE (<c>tpov_003e:1d21</c>, docs/re/cok-ecl.md section 7.4), checked against the program by
/// <c>tools/scripts/cok_ecl_monster_oracle.py</c> (CokEclMonsterProgramTests). Operands 1–7 set the seven money dwords
/// (DS:6B0C, high words 0). Operand 8 = k: below 0x80 item block k of the item file, cut into 0x3F-byte items, each the
/// treasure list's new head (an empty block: a message and the program quits, <c>root:6140</c>); 0xFF nothing;
/// 0x80–0xFE: k − 0x80 random items, each a type from <see cref="RollType"/> made by the item maker
/// <c>tpov_00b3:1039</c> (a seam: Curse's <see cref="TreasureMaker"/> variant, not this lane's) and pushed on the head.
/// The naming pass <c>tpov_00e6:0488</c> over the whole list after a random treasure only builds each item's name
/// text (presentation; not run here).
/// </summary>
public static class CokEclTreasure
{
    public const int ItemSize = 0x3F;

    /// <summary>
    /// The type roll for one random item (<c>tpov_003e:1d21</c>; <paramref name="random"/>
    /// answers Turbo Pascal's Random(n), a die is Random(sides) + 1 as tpov_00db:1216 with one die). Every roll lands on
    /// a type.
    /// </summary>
    public static byte RollType(Func<int, int> random)
    {
        int D(int sides) => random(sides) + 1;
        int r = D(100);
        if (r <= 20)
        {
            int s = D(100);
            if (s <= 10)
                return D(10) switch { <= 2 => 6, <= 6 => 8, <= 8 => 0x46, 9 => 0x0F, _ => 0x1D };
            if (s <= 25)
                return D(20) switch
                {
                    <= 3 => 5, <= 5 => 7, <= 8 => 0x18, <= 10 => 0x16, <= 12 => 0x19, <= 14 => 0x17, <= 16 => 0x1C,
                    <= 18 => 0x1D, _ => 0x1E,
                };
            if (D(4) < 4)
                return D(20) switch { <= 8 => 0x12, <= 13 => 0x11, 14 => 0x0D, 15 => 0x10, <= 18 => 0x13, _ => 0x14 };
            return D(8) switch { 1 => 1, <= 3 => 4, <= 5 => 8, 6 => 0x0A, 7 => 0x0E, _ => 0x47 };
        }
        if (r <= 65) return 0x27;
        if (r <= 70) return 0x28;
        if (r <= 80) return 0x25;
        if (r <= 85) return 0x3B;
        if (r <= 95)
            return D(20) switch { <= 3 => 0x1F, <= 11 => 0x23, <= 16 => 0x24, 17 => 0x20, 18 => 0x21, _ => 0x22 };
        return D(6) switch { <= 2 => 0x32, <= 4 => 0x30, 5 => 0x34, _ => 0x35 };
    }

    /// <summary>
    /// TREASURE on <paramref name="state"/>: <paramref name="values"/> are the eight operand values;
    /// <paramref name="block"/> answers item block k (null or empty: the program quits; false is returned with nothing
    /// added); <paramref name="make"/> is the item maker (type → a 0x3F-byte record). Items are pushed on the head of
    /// <see cref="EncounterState.TreasureItems"/>; what was there stays.
    /// </summary>
    public static bool Run(EncounterState state, IReadOnlyList<ushort> values, Func<int, IReadOnlyList<byte[]>?> block,
        Func<byte, byte[]> make, Func<int, int> random, Action<string>? diag = null)
    {
        for (int i = 0; i < 7; i++)
            state.Money[i] = values[i];
        byte k = (byte)values[7];
        if (k < 0x80)
        {
            var items = block(k);
            if (items is null || items.Count == 0)
            {
                diag?.Invoke($"TREASURE: item block {k} is empty (the program prints its message and quits, root:6140)");
                return false;
            }
            foreach (var it in items)
                state.TreasureItems.Insert(0, (byte[])it.Clone());
            return true;
        }
        if (k == 0xFF)
            return true;
        for (int n = k - 0x80; n > 0; n--)
            state.TreasureItems.Insert(0, make(RollType(random)));
        return true;
    }
}

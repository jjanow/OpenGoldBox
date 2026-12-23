using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's money layer (unit <c>tpov_00b5</c>; docs/re/pod-town.md section 8): Curse's routines
/// (<see cref="ShopRules"/>, <see cref="Money"/>) on PoD's three money words (platinum 0x14B, gems 0x14D, jewelry 0x14F;
/// kinds 0..2), the carried weight 0x1E1, the NPC byte 0x147 and the pool's three dwords DS:A7BE. Unlike PoR's, PoD's
/// carry test adds as 32 bits (weight + amount with the carry), so a large amount never wraps. Confirmed under emulation:
/// <c>tools/scripts/pod_money_oracle.py</c>, <c>PodMoneyProgramTests</c>.
/// </summary>
public static class PodMoney
{
    public const int Coins = 0x14B, Weight = 0x1E1, Npc = 0x147, Kinds = 3;

    /// <summary>PoD <c>tpov_00b5:0000</c>: the carry limit, the strength allowance <c>tpov_00ec:178d</c> + 1500 (a word).</summary>
    public static ushort Limit(int allowance) => unchecked((ushort)(allowance + 1500));

    /// <summary>PoD <c>tpov_00b5:005e</c>(room, n, member): overloaded when weight + n (32-bit, signed) is above the limit;
    /// then room = limit − weight (0 when the weight is already above it); else room 0.</summary>
    public static bool Overloaded(EclCharacter c, uint n, int allowance, out ushort room)
    {
        ushort limit = Limit(allowance), w = c.Pools.Word(Weight);
        room = 0;
        if (unchecked((int)(w + n)) <= limit)
            return false;
        room = w > limit ? (ushort)0 : (ushort)(limit - w);
        return true;
    }

    /// <summary>PoD <c>tpov_00b5:0020</c> / PoD <c>tpov_00b5:003f</c>: the weight word less / plus a word (the dword argument's low word).</summary>
    private static void AddWeight(EclCharacter c, int n) => c.Pools.SetWord(Weight, unchecked((ushort)(c.Pools.Word(Weight) + n)));

    private static void AddCoins(EclCharacter c, int kind, int n)
    {
        c.Pools.SetWord(Coins + 2 * kind, unchecked((ushort)(c.Pools.Word(Coins + 2 * kind) + n)));
        AddWeight(c, n);
    }

    /// <summary>PoD <c>tpov_00b5:010d</c>(n): platinum to the member; what does not fit (overloaded, the message) goes to
    /// the pool's platinum (32-bit). Returns true when some went to the pool.</summary>
    public static bool AddPlatinum(EclCharacter c, uint[] pool, ushort n, int allowance)
    {
        if (Overloaded(c, n, allowance, out ushort room))
        {
            AddCoins(c, 0, room);
            pool[0] = unchecked(pool[0] + (uint)(n - room));
            return true;
        }
        AddCoins(c, 0, n);
        return false;
    }

    /// <summary>PoD <c>tpov_00b5:0368</c>(kind, n, to, from): Trade's coins. When <paramref name="to"/> would be
    /// overloaded, nothing (the message); else n leaves <paramref name="from"/> and joins <paramref name="to"/>, the
    /// weights with it (words).</summary>
    public static bool Trade(EclCharacter from, EclCharacter to, int kind, uint n, int allowanceTo)
    {
        if (Overloaded(to, n, allowanceTo, out _))
            return false;
        AddCoins(from, kind, -(int)n);
        AddCoins(to, kind, (int)n);
        return true;
    }

    /// <summary>The members Pool and Share count: NPC byte 0x147 = 0 or 0xB3 (PoD <c>tpov_00b5:050d</c>).</summary>
    private static bool Counted(EclCharacter c) => c.Pools[Npc] is 0 or 0xB3;

    /// <summary>PoD <c>tpov_00b5:0453</c>: Pool. Each counted member's three words join the pool (32-bit), its weight loses
    /// them, the words are cleared. Sets DS:AE62 (the pool flag; returned).</summary>
    public static bool Pool(IEnumerable<EclCharacter> party, uint[] pool)
    {
        foreach (var c in party)
        {
            if (!Counted(c))
                continue;
            for (int k = 0; k < Kinds; k++)
            {
                ushort v = c.Pools.Word(Coins + 2 * k);
                pool[k] = unchecked(pool[k] + v);
                AddWeight(c, -v);
            }
            for (int k = 0; k < Kinds; k++)
                c.Pools.SetWord(Coins + 2 * k, 0);
        }
        return true;
    }

    /// <summary>
    /// PoD <c>tpov_00b5:0567</c>: Share, Curse's routine (<see cref="ShopRules.Share"/> with its one-coin test) on three
    /// kinds and the 32-bit carry test. n = counted members; per kind with a positive pool (signed 32-bit) the share is
    /// pool div n and the remainder pool mod n (words). Members with 0x147 below 0x80, kinds 2 down to 0: the share if
    /// it fits, then one coin of the remainder if one coin fits; else what fits (the rest joins the remainder). Then
    /// each remainder (kinds 2 down to 0) goes to every member in order up to the room each has (limit − weight, a
    /// word). The pool keeps the remainders; returns DS:AE62 (anything left). With n = 0 and money in the pool the
    /// program stops with run-time error 200 (the longint division), raised as <see cref="ProgramHaltException"/>
    /// before anything changes.
    /// </summary>
    public static bool Share(IReadOnlyList<EclCharacter> party, uint[] pool, Func<EclCharacter, int> allowance)
    {
        int n = party.Count(Counted) & 0xFF;
        var per = new ushort[Kinds];
        var rem = new ushort[Kinds];
        for (int k = 0; k < Kinds; k++)
        {
            int v = (int)pool[k];
            if (v <= 0)
                continue;
            if (n == 0)
                throw new ProgramHaltException(200, "PoD Share: no counted member (pool div 0, run-time error 200)");
            per[k] = (ushort)(v / n);
            rem[k] = (ushort)(v % n);
        }
        foreach (var c in party)
        {
            if (c.Pools[Npc] >= 0x80)
                continue;
            int a = allowance(c);
            for (int k = Kinds - 1; k >= 0; k--)
            {
                if (!Overloaded(c, per[k], a, out ushort room))
                {
                    AddCoins(c, k, per[k]);
                    if (rem[k] != 0 && !Overloaded(c, 1, a, out _))
                    {
                        AddCoins(c, k, 1);
                        rem[k]--;
                    }
                }
                else
                {
                    AddCoins(c, k, room);
                    rem[k] = unchecked((ushort)(rem[k] + per[k] - room));
                }
            }
        }
        for (int k = Kinds - 1; k >= 0; k--)
        {
            if (rem[k] == 0)
                continue;
            foreach (var c in party)
            {
                ushort room = unchecked((ushort)(Limit(allowance(c)) - c.Pools.Word(Weight)));
                if (room == 0)
                    continue;
                ushort give = room < rem[k] ? room : rem[k];
                AddCoins(c, k, give);
                rem[k] -= give;
            }
        }
        bool left = false;
        for (int k = 0; k < Kinds; k++)
        {
            pool[k] = rem[k];
            left |= rem[k] != 0;
        }
        return left;
    }

    /// <summary>PoD <c>tpov_00b5:0966</c>(kind, n, member): coins dropped: the word and the weight less n; into the pool
    /// (32-bit) when DS:880C (the screen) is 6, 1 (shop) or 10 (vault).</summary>
    public static void Drop(EclCharacter c, uint[] pool, int kind, uint n, int screen)
    {
        AddCoins(c, kind, -(int)n);
        if (screen is 6 or 1 or 10)
            pool[kind] = unchecked(pool[kind] + n);
    }

    /// <summary>PoD <c>tpov_00b5:09f5</c>(kind, n, member): Take. Overloaded: nothing (the message); else n, cut to the
    /// pool's (signed 32-bit compare), leaves the pool and joins the member's word and weight.</summary>
    public static bool Take(EclCharacter c, uint[] pool, int kind, uint n, int allowance)
    {
        if (Overloaded(c, n, allowance, out _))
            return false;
        if ((int)pool[kind] < (int)n)
            n = pool[kind];
        pool[kind] = unchecked(pool[kind] - n);
        AddCoins(c, kind, (int)n);
        return true;
    }

    /// <summary>PoD <c>tpov_00b5:0e45</c>: (items, money): the pool holds money (any dword ≠ 0) / the treasure list DS:A7CA
    /// is not empty. Take and Share are offered only with money or items.</summary>
    public static (bool Items, bool Money) Holds(uint[] pool, bool treasure) => (treasure, pool.Any(p => p != 0));
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public static partial class CokShop
{
    /// <summary>Id's price in steel (tpov_00a8:2a59, the constant 0x64; "For 100 steel pieces I'll identify your").</summary>
    public const ushort IdentifyPrice = 100;

    /// <summary>
    /// Id after the yes (tpov_00a8:2a59, 2adb..2c0b; docs/re/cok-items.md section 12). The character pays when its
    /// steel total (<see cref="CharacterSteel"/>, signed 32-bit, not only the low word as Buy and the temple test it) is
    /// at least 100: every coin becomes steel, the low word of total − 100 (tpov_00b3:0155). Else the pool pays when its
    /// signed total (<see cref="PoolSteelTotal"/>) is at least 100: every coin dword becomes steel, total − 100
    /// (tpov_00b3:018f). <b>Original bug, fixed:</b> :018f takes a word, so a pool worth more than 65535 steel after
    /// paying keeps only the low 16 bits; here it keeps the whole remainder (<paramref name="asProgram"/> keeps the
    /// word; the same bug as <see cref="Pay"/>). Paid: when the item's three identify bits +0x35 are clear, nothing new
    /// (the money is spent); else they are cleared (the bits above kept).
    /// </summary>
    public static ShopRules.IdentifyResult Identify(EclCharacter c, uint[] pool, byte[] item, bool asProgram = false)
    {
        if (DkkShop.Is(c))
            return DkkShop.Identify(c, pool, item);
        int mine = unchecked((int)CharacterSteel(c));
        if (mine >= IdentifyPrice)
            SetSteel(c, unchecked((ushort)(mine - IdentifyPrice)));
        else
        {
            int total = PoolSteelTotal(pool);
            if (total < IdentifyPrice)
                return ShopRules.IdentifyResult.NotEnoughMoney;
            int left = total - IdentifyPrice;
            if (asProgram)
                SetPoolSteel(pool, unchecked((ushort)left));
            else
            {
                SetPoolSteel(pool, 0);
                pool[PoolSteel] = (uint)left;
            }
        }
        if ((item[IdentifyBits] & 7) == 0)
            return ShopRules.IdentifyResult.AlreadyIdentified;
        item[IdentifyBits] &= 0xF8;
        return ShopRules.IdentifyResult.Identified;
    }

    /// <summary>The item byte whose low three bits Id clears (tpov_00a8:2b65).</summary>
    public const int IdentifyBits = 0x35;

    /// <summary>Record offset of the first of Take's seven coin words (k = 0..6: copper .. steel 0xF3, gems 0xF5, jewelry 0xF7).</summary>
    public const int Coins = 0xEB;

    /// <summary>
    /// Take's amount maximum (CoK): the program asks for at most the pool's low word (tpov_00b3:0d01 → :028d with
    /// DS:6B0C + 4k) and adds the amount to the coin word and the weight unchecked. <b>Original bugs, fixed</b> as in
    /// PoR (<see cref="ShopRules.TakeMaximum"/>, s48 / s50): the pool, at most 65535 − the coin word of that kind and
    /// 65535 − the weight, so nothing wraps.
    /// </summary>
    public static ushort TakeMaximum(EclCharacter c, uint pool, int kind)
    {
        uint max = Math.Min(pool, ushort.MaxValue);
        max = Math.Min(max, (uint)(ushort.MaxValue - FightItemScreens.Coins(c, kind)));
        max = Math.Min(max, (uint)(ushort.MaxValue - c.Word(CreatureField.Encumbrance)));
        return (ushort)max;
    }

    /// <summary>
    /// Take (tpov_00b3:0a81; docs/re/cok-items.md section 13): when <paramref name="amount"/> would overload the
    /// character (<see cref="Overloaded"/>, :006d) nothing moves and the caller shows "Overloaded"; else the amount,
    /// cut to the pool's dword of that kind when above it (signed 32-bit compare), leaves the pool and is added to the
    /// coin word 0xEB + 2k and the weight (:0053), both words. The fix (not <paramref name="asProgram"/>) first cuts the
    /// amount to what neither word can wrap with (<see cref="TakeMaximum"/>), before the overload test as in PoR.
    /// </summary>
    public static bool Take(EclCharacter c, uint[] pool, int kind, ushort amount, int strengthAllowance, bool asProgram = false)
    {
        if (!asProgram)
            amount = Math.Min(amount, TakeMaximum(c, ushort.MaxValue, kind));
        if (Overloaded(c, amount, strengthAllowance, out _))
            return false;
        if ((int)pool[kind] < amount)
            amount = (ushort)pool[kind];
        pool[kind] = unchecked(pool[kind] - amount);
        FightItemScreens.SetCoins(c, kind, unchecked((ushort)(FightItemScreens.Coins(c, kind) + amount)));
        c.SetWord(CreatureField.Encumbrance, unchecked((ushort)(c.Word(CreatureField.Encumbrance) + amount)));
        return true;
    }

    /// <summary>The money half of tpov_00b3:0fb1: any of the pool's seven coin dwords DS:6B0C non-zero.</summary>
    public static bool PoolHasMoney(uint[] pool)
    {
        for (int k = 0; k < 7; k++)
            if (pool[k] != 0)
                return true;
        return false;
    }

    /// <summary>
    /// tpov_00b3:0fb1: (money, items) — money when <see cref="PoolHasMoney"/>, items when the stock list head DS:6B28
    /// is not null (<paramref name="hasStock"/>).
    /// </summary>
    public static (bool Money, bool Items) Loot(uint[] pool, bool hasStock) => (PoolHasMoney(pool), hasStock);

    /// <summary>
    /// The copy step tpov_004a:034c (Buy's, and the after-combat item Take's, tpov_0047:0ec5): the carry check
    /// tpov_00a8:32b0 (<paramref name="canCarry"/>, <see cref="CanCarry(EclCharacter, byte[], Action{EclCharacter}?)"/>
    /// live; refused: false, nothing moves), else a copy of the item (its next pointer +0x2A..+0x2D cleared) appended at
    /// the end of the character's list and the recalculation tpov_00e6:0d20 (<paramref name="recalc"/>). The loot then
    /// unlinks and frees the original from the treasure list; the shop keeps it.
    /// </summary>
    public static bool GiveCopy(EclCharacter c, byte[] item, Func<byte[], bool> canCarry, Action recalc)
    {
        if (!canCarry(item))
            return false;
        var copy = (byte[])item.Clone();
        Array.Clear(copy, 0x2A, 4); // the next pointer
        c.Items.Add(copy);
        if (DkkShop.Is(c) && copy[0x39] != 0)
            FightItemScreens.Join(c, copy); // Death Knights tpov_003e:033b: a counted item joins its stack
        recalc();
        return true;
    }
}

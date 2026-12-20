using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2 shop rules (GAME.OVR tpov_00a8 Sell, tpov_00b3 money; docs/re/cok-items.md). CoK keeps
/// five coin words at record 0xEB (0xF3 the fifth, "steel", which is what shops pay in) and the pool as five dwords
/// at DS:6B0C (steel DS:6B1C, index 4); the weight word is 0x17D.
/// </summary>
public static class CokShop
{
    /// <summary>Record offsets: the steel word (tpov_00b3:0155 sets it after clearing 0xEB..0xF1), the weight word.</summary>
    public const int Steel = 0xF3, Weight = 0x17D;
    /// <summary>The pool's steel dword, DS:6B1C = DS:6B0C + 4*4.</summary>
    public const int PoolSteel = 4;

    /// <summary>DS:0F46: the five coins' worth (copper-sized units, 32-bit), steel last; DS:0F56: steel's worth, the
    /// divisor of the totals.</summary>
    public static readonly int[] CoinWorth = [1, 5, 10, 25, 50];
    public const int SteelWorth = 50;

    /// <summary>
    /// The current character's money in steel (tpov_00a8:3424): Σ coin word +0xEB + 2k × <see cref="CoinWorth"/>[k]
    /// (32-bit), divided by 50 (Turbo Pascal's signed longint division), returned in DX:AX. The temple and Buy keep
    /// only AX (a word); a total above 65535 steel needs more coin weight than any character can carry.
    /// </summary>
    public static uint CharacterSteel(EclCharacter c)
    {
        int sum = 0;
        for (int k = 0; k < 5; k++)
            sum = unchecked(sum + c.Word(0xEB + 2 * k) * CoinWorth[k]);
        return (uint)(sum / SteelWorth);
    }

    /// <summary>The pool's money in steel (tpov_00b3:00d3): Σ dword k × <see cref="CoinWorth"/>[k] (32-bit products
    /// and sum, wrapping), divided by 50 (signed).</summary>
    public static int PoolSteelTotal(uint[] pool)
    {
        int sum = 0;
        for (int k = 0; k < 5; k++)
            sum = unchecked(sum + (int)pool[k] * CoinWorth[k]);
        return sum / SteelWorth;
    }

    /// <summary>Who paid (<see cref="Pay"/>).</summary>
    public enum Payer { None, Character, Pool }

    /// <summary>
    /// The temple's and Buy's payment (tpov_0044:00f2 after its yes, tpov_004a:0484): the character pays when its
    /// steel total's low word (<see cref="CharacterSteel"/>) covers the price: every coin becomes steel, total − price
    /// (tpov_00b3:0155; what is not a whole steel is lost, as in the program). Else the pool pays unless its signed
    /// total (<see cref="PoolSteelTotal"/>) is below 0x10000 and negative or below the price: every coin dword becomes
    /// steel, total − price (tpov_00b3:018f). <b>Original bug, fixed:</b> :018f takes a word, so a pool worth more
    /// than 65535 steel after paying keeps only the low 16 bits; here it keeps the whole 32-bit remainder
    /// (<paramref name="asProgram"/> keeps the word).
    /// </summary>
    public static Payer Pay(EclCharacter c, uint[] pool, ushort price, bool asProgram = false)
    {
        ushort mine = (ushort)CharacterSteel(c);
        if (mine >= price)
        {
            SetSteel(c, (ushort)(mine - price));
            return Payer.Character;
        }
        int total = PoolSteelTotal(pool);
        if (total < 0x10000 && (total < 0 || (ushort)total < price))
            return Payer.None;
        uint left = unchecked((uint)(total - price));
        if (asProgram)
            SetPoolSteel(pool, (ushort)left);
        else
        {
            SetPoolSteel(pool, 0);
            pool[PoolSteel] = left;
        }
        return Payer.Pool;
    }

    /// <summary>
    /// The price of a stock item at a shop of price class <paramref name="priceClass"/> (the word at far DS:4B2C +
    /// 0x6DA; tpov_004a:0484 and its list :004e): value 0x3A shifted, class 1 → value / 16, 2 → / 8, 4 → / 4, 8 → / 2,
    /// 16 → value, 32 → × 2, 64 → × 4, 128 → × 8 (16-bit). Null for any other class: the list shows the value, but
    /// Buy charges a stale local (an original bug; <see cref="BuyPrice"/> charges the value shown).
    /// </summary>
    public static ushort? ClassPrice(ushort value, int priceClass) => priceClass switch
    {
        1 => (ushort)(value >> 4),
        2 => (ushort)(value >> 3),
        4 => (ushort)(value >> 2),
        8 => (ushort)(value >> 1),
        16 => value,
        32 => unchecked((ushort)(value << 1)),
        64 => unchecked((ushort)(value << 2)),
        128 => unchecked((ushort)(value << 3)),
        _ => null,
    };

    /// <summary>The price shown in the stock list (tpov_004a:004e), which first sets a value 0 to 1 in the stock item
    /// itself; any other class shows the value.</summary>
    public static ushort ListPrice(byte[] stock, int priceClass)
    {
        if (stock[0x3A] == 0 && stock[0x3B] == 0)
            stock[0x3A] = 1;
        ushort value = (ushort)(stock[0x3A] | stock[0x3B] << 8);
        return ClassPrice(value, priceClass) ?? value;
    }

    /// <summary>Buy's price (tpov_004a:0484). <b>Original bug, fixed:</b> for a price class outside the eight, the
    /// program charges an uninitialized local; here the value the list shows (as Curse's fix).</summary>
    public static ushort BuyPrice(byte[] stock, int priceClass) => ListPrice(stock, priceClass);

    /// <summary>How a Buy ended.</summary>
    public enum Bought { NoMoney, CannotCarry, Bought }

    /// <summary>
    /// Buy after the list's B or Enter (tpov_004a:0484). The character pays when its steel total's low word covers the
    /// price; else the pool when its total passes the test of <see cref="Pay"/>, else "not enough money"
    /// (<paramref name="message"/>, <see cref="Bought.NoMoney"/>). Before paying, the copy step :034c: the carry check
    /// tpov_00a8:32b0 (<paramref name="canCarry"/>; refused: its message, nothing paid), else a copy of the stock item
    /// (0x3F bytes) appended at the end of the character's list and the recalculation tpov_00e6:0d20
    /// (<paramref name="recalc"/>); then the money set (<see cref="SetSteel"/> / the pool as <see cref="Pay"/>) and the
    /// bought message (its wording by the item's count 0x39, zero or not). The pool keeps 32 bits here
    /// (<paramref name="asProgram"/>: 16, the bug <see cref="Pay"/> fixes).
    /// </summary>
    public static Bought Buy(EclCharacter c, uint[] pool, byte[] stock, int priceClass, Func<byte[], bool> canCarry,
        Action recalc, Action<Bought> message, bool asProgram = false)
    {
        ushort price = BuyPrice(stock, priceClass);
        ushort mine = (ushort)CharacterSteel(c);
        bool fromPool = mine < price;
        int total = 0;
        if (fromPool)
        {
            total = PoolSteelTotal(pool);
            if (total < 0x10000 && (total < 0 || (ushort)total < price))
            {
                message(Bought.NoMoney);
                return Bought.NoMoney;
            }
        }
        if (!canCarry(stock))
        {
            message(Bought.CannotCarry);
            return Bought.CannotCarry;
        }
        var copy = (byte[])stock.Clone();
        Array.Clear(copy, 0x2A, 4); // the next pointer
        c.Items.Add(copy);
        recalc();
        if (!fromPool)
            SetSteel(c, (ushort)(mine - price));
        else
        {
            uint left = unchecked((uint)(total - price));
            SetPoolSteel(pool, asProgram ? (ushort)left : (ushort)0);
            if (!asProgram)
                pool[PoolSteel] = left;
        }
        message(Bought.Bought);
        return Bought.Bought;
    }

    /// <summary>The price offered (tpov_00a8:2822, 2822..2886): the same as Curse's (value / 2, a stack count × that / 20
    /// as a 16-bit product; the arrows / bolts branch is unreachable, its test asks for type 0x1E and 0x0C at once).</summary>
    public static ushort SellPrice(byte[] item) => ShopRules.SellPrice(item);

    /// <summary>Most a character may carry (tpov_00b3:0019): the strength allowance (tpov_00e6:153b) + 1500, a word.</summary>
    public static ushort CarryLimit(int strengthAllowance) => unchecked((ushort)(strengthAllowance + 1500));

    /// <summary>
    /// Whether <paramref name="add"/> more would overload the character (tpov_00b3:006d): weight + add (word) above the
    /// limit. The room left is limit − weight, or 0 when the weight is already above the limit (Curse's 0x24CA6 lets
    /// that subtraction wrap; CoK does not).
    /// </summary>
    public static bool Overloaded(EclCharacter c, ushort add, int strengthAllowance, out ushort room)
    {
        ushort limit = CarryLimit(strengthAllowance);
        ushort w = c.Word(Weight);
        room = 0;
        if (unchecked((ushort)(w + add)) <= limit)
            return false;
        if (w <= limit)
            room = (ushort)(limit - w);
        return true;
    }

    /// <summary>
    /// Add steel to the current character (tpov_00b3:01f2; Curse's add platinum 0x24E8C): overloaded ("Overloaded.
    /// Money will be put in pool.", then a key wait root:5d5b / root:659c), the room left goes to the character and its
    /// weight (tpov_00b3:0053), the rest to the pool's steel (32-bit); else all of it to the steel word and the weight.
    /// Returns true when some went to the pool. Read, no oracle of its own (its overload check is the one Sell's
    /// oracle covers).
    /// </summary>
    public static bool AddSteel(EclCharacter c, uint[] pool, ushort amount, int strengthAllowance)
    {
        if (Overloaded(c, amount, strengthAllowance, out var room))
        {
            c.SetWord(Steel, unchecked((ushort)(c.Word(Steel) + room)));
            c.SetWord(Weight, unchecked((ushort)(c.Word(Weight) + room)));
            pool[PoolSteel] = unchecked(pool[PoolSteel] + amount - room);
            return true;
        }
        c.SetWord(Steel, unchecked((ushort)(c.Word(Steel) + amount)));
        c.SetWord(Weight, unchecked((ushort)(c.Word(Weight) + amount)));
        return false;
    }

    /// <summary>Set the current character's money to <paramref name="steel"/> steel (tpov_00b3:0155): the four other
    /// coin words 0xEB..0xF1 are cleared.</summary>
    public static void SetSteel(EclCharacter c, ushort steel)
    {
        for (int k = 0; k < 4; k++)
            c.SetWord(0xEB + 2 * k, 0);
        c.SetWord(Steel, steel);
    }

    /// <summary>Set the pool's money to <paramref name="steel"/> steel (tpov_00b3:018f): the four other coin dwords
    /// DS:6B0C..6B18 are cleared.</summary>
    public static void SetPoolSteel(uint[] pool, ushort steel)
    {
        for (int k = 0; k < 4; k++)
            pool[k] = 0;
        pool[PoolSteel] = steel;
    }

    /// <summary>
    /// Sell after a yes (tpov_00a8:2822, 291d..29b5): "Sold!", the item leaves the inventory (tpov_00e6:1697), and the
    /// price is paid in steel. Overloaded ("Money will be put in pool"): if the room left is above the price, all of
    /// it to the character; else the room to the character and the rest to the pool's steel. The weight word is not
    /// updated here. Returns true when the overload message is shown.
    /// </summary>
    public static bool Sell(EclCharacter c, uint[] pool, byte[] item, int strengthAllowance)
    {
        ushort price = SellPrice(item);
        c.Items.Remove(item);
        if (Overloaded(c, price, strengthAllowance, out var room))
        {
            if (room > price) // never true: Overloaded means room < price (kept as the program has it)
                c.SetWord(Steel, unchecked((ushort)(c.Word(Steel) + price)));
            else
            {
                c.SetWord(Steel, unchecked((ushort)(c.Word(Steel) + room)));
                pool[PoolSteel] = unchecked(pool[PoolSteel] + (uint)(price - room));
            }
            return true;
        }
        c.SetWord(Steel, unchecked((ushort)(c.Word(Steel) + price)));
        return false;
    }
}

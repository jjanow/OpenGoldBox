using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2 shop rules (GAME.OVR tpov_00a8 Sell, tpov_00b3 money; docs/re/cok-items.md). CoK keeps
/// five coin words at record 0xEB (0xF3 the fifth, "steel", which is what shops pay in) and the pool as five dwords
/// at DS:6B0C (steel DS:6B1C, index 4); the weight word is 0x17D.
/// </summary>
public static partial class CokShop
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
        if (DkkShop.Is(c))
            return c.Word(CreatureField.Steel); // its one coin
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
        if (DkkShop.Is(c))
            return DkkShop.Pay(c, pool, price) ? Payer.Character : Payer.None;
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
        if (DkkShop.Is(c))
            return DkkShop.Buy(c, pool, stock, priceClass, canCarry, recalc, message);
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
        if (!GiveCopy(c, stock, canCarry, recalc))
        {
            message(Bought.CannotCarry);
            return Bought.CannotCarry;
        }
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
    /// <summary>The offer on this member's record: Death Knights' own (<see cref="DkkShop.SellPrice"/>), else CoK's.</summary>
    public static ushort SellPrice(EclCharacter c, byte[] item) => DkkShop.Is(c) ? DkkShop.SellPrice(item) : SellPrice(item);

    public static ushort SellPrice(byte[] item) => ShopRules.SellPrice(item);

    /// <summary>Most a character may carry (tpov_00b3:0019): the strength allowance (tpov_00e6:153b) + 1500, a word.</summary>
    public static ushort CarryLimit(int strengthAllowance) => unchecked((ushort)(strengthAllowance + 1500));

    /// <summary>
    /// Whether the character can take <paramref name="item"/> (tpov_00a8:32b0, true = it fits; the program returns
    /// AL = 1 for "cannot"). It first recalculates (tpov_00e6:0d20), then refuses at more than 15 items (0x142), or
    /// when the weight word 0x17D + the item's weight (word 0x37, times its count 0x39 when that is above 0, a 16-bit
    /// product) as a word is above the limit allowance + 1500; the limit is a signed word widened to a long, so a
    /// negative limit (allowance + 1500 above 0x7FFF) refuses everything.
    /// </summary>
    public static bool CanCarry(EclCharacter c, byte[] item, Action? recalc, int strengthAllowance) =>
        CanCarry(c, item, recalc, () => strengthAllowance);

    /// <summary>The live form: the allowance is read after the recalculation, as the program calls :153b then
    /// (<see cref="Carrying.StrengthAllowance"/>, the same table CoK's tpov_00e6:153b reads).</summary>
    public static bool CanCarry(EclCharacter c, byte[] item, Action<EclCharacter>? recalc) =>
        CanCarry(c, item, recalc is null ? null : () => recalc(c), () => Carrying.StrengthAllowance(c));

    private static bool CanCarry(EclCharacter c, byte[] item, Action? recalc, Func<int> allowance)
    {
        recalc?.Invoke();
        if (DkkShop.Is(c))
            return !DkkShop.Refuses(c, item, stack: true);
        if (c[CreatureField.ItemCount] > 15)
            return false;
        ushort w = BitConverter.ToUInt16(item, 0x37);
        if (item[0x39] > 0)
            w = unchecked((ushort)(item[0x39] * w));
        short limit = unchecked((short)(allowance() + 1500));
        if (limit < 0)
            return false;
        return unchecked((ushort)(c.Word(CreatureField.Encumbrance) + w)) <= (ushort)limit;
    }

    /// <summary>
    /// Whether <paramref name="add"/> more would overload the character (tpov_00b3:006d): weight + add (word) above the
    /// limit. The room left is limit − weight, or 0 when the weight is already above the limit (Curse's 0x24CA6 lets
    /// that subtraction wrap; CoK does not).
    /// </summary>
    public static bool Overloaded(EclCharacter c, ushort add, int strengthAllowance, out ushort room)
    {
        ushort limit = CarryLimit(strengthAllowance);
        ushort w = c.Word(CreatureField.Encumbrance);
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
            c.SetWord(CreatureField.Steel, unchecked((ushort)(c.Word(CreatureField.Steel) + room)));
            c.SetWord(CreatureField.Encumbrance, unchecked((ushort)(c.Word(CreatureField.Encumbrance) + room)));
            pool[PoolSteel] = unchecked(pool[PoolSteel] + amount - room);
            return true;
        }
        c.SetWord(CreatureField.Steel, unchecked((ushort)(c.Word(CreatureField.Steel) + amount)));
        c.SetWord(CreatureField.Encumbrance, unchecked((ushort)(c.Word(CreatureField.Encumbrance) + amount)));
        return false;
    }

    /// <summary>Record offsets: the gems word and the jewelry word Appraise reads (tpov_00b3:1929).</summary>
    public const int Gems = 0xF5, Jewelry = 0xF7;

    /// <summary>
    /// One pass of Appraise (tpov_00b3:1929, the temple's tpov_0044:0fc5 and the shop's tpov_004a:0925; the menu
    /// "Gems Jewelry Exit" of the current character, each pass ending in the recount tpov_00e6:0d20; with no gems and no
    /// jewelry the screen says so and is not entered). The gems word 0xF5 (or jewelry 0xF7) goes down by one and the
    /// value is rolled (<paramref name="d100"/> = tpov_00db:1216(100, 1), <paramref name="random"/> = Random root:b5d9):
    /// the bands are PoD's and SotSB's (<see cref="PodItems.GemValue"/>, <see cref="PodItems.JewelryValue"/>). Keep is
    /// possible when one more coin does not overload the character (<see cref="Overloaded"/>, tpov_00b3:006d) and the
    /// item count byte 0x142 is below 16; Keep then adds a 63-byte item (type 0x2F, name word 0x7A gem / 0x7B jewelry,
    /// value word 0x3A, count word 0x37 = 1) at the end of the list; any other answer (or Keep when not possible) sells
    /// it for its whole value in steel (<see cref="AddSteel"/>, tpov_00b3:01f2). Returns the value, or null with none of
    /// that kind; <paramref name="toPool"/>: some of the sale went to the pool. <b>Original bug, fixed</b> (as Curse's,
    /// SotSB's and PoD's, docs/re/original-bugs.md): with no items the program puts the new item in a local and loses
    /// it; <paramref name="asProgram"/> keeps that.
    /// </summary>
    public static ushort? Appraise(EclCharacter c, uint[] pool, bool jewelry, Func<int> d100, Func<ushort, ushort> random,
        Func<ushort, bool, bool> keep, int strengthAllowance, out bool toPool, bool asProgram = false)
    {
        toPool = false;
        CreatureRef at = jewelry ? CreatureField.Jewelry : CreatureField.Gems;
        if (c.Word(at) == 0)
            return null;
        c.SetWord(at, (ushort)(c.Word(at) - 1));
        int roll = d100();
        ushort value = jewelry ? PodItems.JewelryValue(roll, random) : PodItems.GemValue(roll);
        bool canKeep = !Overloaded(c, 1, strengthAllowance, out _) && c[CreatureField.ItemCount] < 16;
        if (keep(value, canKeep) && canKeep)
        {
            var it = new byte[0x3F];
            it[0x2E] = 0x2F;
            it[0x31] = (byte)(jewelry ? 0x7B : 0x7A);
            it[0x3A] = (byte)value;
            it[0x3B] = (byte)(value >> 8);
            it[0x37] = 1;
            if (!asProgram || c.Items.Count > 0)
                c.Items.Add(it);
        }
        else
            toPool = AddSteel(c, pool, value, strengthAllowance);
        return value;
    }

    /// <summary>Set the current character's money to <paramref name="steel"/> steel (tpov_00b3:0155): the four other
    /// coin words 0xEB..0xF1 are cleared.</summary>
    public static void SetSteel(EclCharacter c, ushort steel)
    {
        for (int k = 0; k < 4 && !DkkShop.Is(c); k++)
            c.SetWord(0xEB + 2 * k, 0);
        c.SetWord(CreatureField.Steel, steel);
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
        ushort price = SellPrice(c, item);
        c.Items.Remove(item);
        if (Overloaded(c, price, strengthAllowance, out var room))
        {
            if (room > price) // never true: Overloaded means room < price (kept as the program has it)
                c.SetWord(CreatureField.Steel, unchecked((ushort)(c.Word(CreatureField.Steel) + price)));
            else
            {
                c.SetWord(CreatureField.Steel, unchecked((ushort)(c.Word(CreatureField.Steel) + room)));
                pool[PoolSteel] = unchecked(pool[PoolSteel] + (uint)(price - room));
            }
            return true;
        }
        c.SetWord(CreatureField.Steel, unchecked((ushort)(c.Word(CreatureField.Steel) + price)));
        return false;
    }
}

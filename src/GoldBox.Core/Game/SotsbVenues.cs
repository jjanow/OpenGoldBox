using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's shop (<c>tpov_0079</c>), read against Curse's <c>tpov_0048</c>
/// (<see cref="CotabVenues"/>; docs/re/sotsb-town.md §4). Confirmed under emulation: <c>tools/scripts/sotsb_shop_oracle.py</c>,
/// <c>SotsbShopProgramTests</c>. Where SotSB differs from Curse: the list rows are 38 columns (Curse 30); Buy knows the
/// class 16 (the value as it is) besides Curse's seven; the member's gold and the pool's are compared as longints; a
/// purchase says so on row 24 ("NAME buys a ITEM", or "NAME buys ITEM" for an item with a count). Original bug fixed
/// (docs/re/original-bugs.md): in a shop of a class Buy does not know the program charges what its stack holds; the
/// engine charges the price shown.
/// </summary>
public static class SotsbShop
{
    /// <summary>The classes Buy prices (<c>tpov_0079:0469</c>): the value shifted right (1, 2, 4, 8), as it is (16) or
    /// shifted left (32, 64, 128).</summary>
    public static readonly int[] PriceClasses = [1, 2, 4, 8, 16, 32, 64, 128];

    /// <summary>The width of a Buy row (<c>tpov_0079:0033</c> writes 0x26 into the name's length byte).</summary>
    public const int RowWidth = 38;

    /// <summary>The price the list shows (<c>:0033</c>) and Buy charges (<c>:0469</c>): Curse's shifts
    /// (<see cref="CotabVenues.ListPrice"/>); a class neither knows shows the value.</summary>
    public static ushort Price(ushort value, int priceClass) => CotabVenues.ListPrice(value, priceClass);

    /// <summary>
    /// A row of Buy's list (<c>tpov_0079:0033</c>): 38 spaces, the price's digits ending at column 38, then the item's
    /// name over the start (a long name hides the digits), cut to 38 characters. As Curse's, the row is written into the
    /// item's name field and the naming routine <c>tpov_0151:0438</c> builds the name again after the list.
    /// </summary>
    public static string ListRow(string name, ushort price)
    {
        var row = new char[RowWidth];
        Array.Fill(row, ' ');
        string digits = price.ToString(System.Globalization.CultureInfo.InvariantCulture);
        digits.CopyTo(0, row, RowWidth - digits.Length, digits.Length);
        for (int i = 0; i < Math.Min(name.Length, RowWidth); i++)
            row[i] = name[i];
        return new string(row);
    }

    public enum BuyResult { Bought, CannotCarry, NotEnoughMoney }

    /// <summary>
    /// Buy's purchase (<c>tpov_0079:0469</c> after the list): the member pays when its gold (<c>tpov_0100:3a8e</c>,
    /// <see cref="Money.CharacterGold"/>) covers the price, else the pool when its gold (<c>tpov_013c:00e9</c>) does,
    /// both compared as longints; neither: <see cref="BuyResult.NotEnoughMoney"/> (row 24 "Not enough Money."). Then the
    /// copy step <c>tpov_0079:0338</c>: the carry test <c>tpov_0100:392a</c> (<paramref name="canCarry"/>; refused: its
    /// row-24 message), else a 0x43 copy at the end of the member's items (<see cref="SotsbItems.CopyFor"/>) and the stat
    /// recalculation <c>tpov_0151:2141</c>; only then the payer's coins become the remainder (<c>tpov_013c:0164</c>
    /// member, <c>:01b9</c> pool: platinum and gold of the 16-bit remainder, as Curse's).
    /// </summary>
    public static BuyResult Buy(EclCharacter c, uint[] pool, byte[] stockItem, ushort price,
        Func<EclCharacter, byte[], bool> canCarry, Action<EclCharacter> recalculate)
    {
        long gold = CharacterGold(c);
        bool member = gold >= price;
        long poolGold = PoolGold(pool);
        if (!member && poolGold < price)
            return BuyResult.NotEnoughMoney;
        if (!canCarry(c, stockItem))
            return BuyResult.CannotCarry;
        c.Items.Add(SotsbItems.CopyFor(c, stockItem));
        recalculate(c);
        if (member)
            Money.SetCharacterGold(c, unchecked((ushort)(gold - price)));
        else
            Money.SetPoolGold(pool, unchecked((ushort)(poolGold - price)));
        return BuyResult.Bought;
    }

    /// <summary>
    /// A member's coins in gold pieces (<c>tpov_0100:3a8e</c>): Σ coins × value (copper 1 … platinum 1000, signed 32-bit)
    /// div 200, <b>truncated</b>: Curse's <c>tpov_00af:33ae</c> and PoR's round half up (+100 first,
    /// <see cref="Money.CharacterGold"/>); SotSB's drops the + 100.
    /// </summary>
    public static int CharacterGold(EclCharacter c)
    {
        int sum = 0;
        for (int k = 0; k < 5; k++)
            sum = unchecked(sum + c.Word(Money.Coins + 2 * k) * Money.CoinValue[k]);
        return sum / 200;
    }

    /// <summary>The pool's gold (<c>tpov_013c:00e9</c>): the same truncated rule on the dwords.</summary>
    public static int PoolGold(uint[] pool)
    {
        int sum = 0;
        for (int k = 0; k < 5; k++)
            sum = unchecked(sum + (int)pool[k] * Money.CoinValue[k]);
        return sum / 200;
    }

    /// <summary>The joint of the purchase line (CS:044E " buys a " for an item with no count +0x39, else CS:0447
    /// " buys "): the member's name, this, then the item's name.</summary>
    public static string BoughtJoint(byte[] item) => item[0x39] == 0 ? " buys a " : " buys ";

    /// <summary>The value word +0x3A.</summary>
    public static ushort Value(byte[] item) => CotabVenues.Value(item);
}

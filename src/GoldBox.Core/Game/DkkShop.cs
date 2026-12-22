using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights of Krynn's money and shop rules (<c>tpov_003e</c>, <c>tpov_009d</c>, <c>tpov_0092</c>) on its own record.
/// One coin, steel, beside gems and jewelry: the pool's kinds 4, 5 and 6 as in Champions (DS:BE48 + 4k), kinds 0 to 3
/// empty. <see cref="CokShop"/> calls this class on a Death Knights record; what is not here is its body, the fields by
/// layout (<c>tpov_009d:00ba</c>, <c>:0dc2</c>, the take and the overload test). Oracle: tools/scripts/dkk_town_oracle.py.
/// </summary>
public static class DkkShop
{
    /// <summary>A Death Knights record.</summary>
    public static bool Is(EclCharacter c) => ReferenceEquals(c.Layout, CreatureLayout.Dkk);

    /// <summary>The kinds the record and the pool hold.</summary>
    public static readonly int[] Kinds = [4, 5, 6];

    private static CreatureField Field(int kind) => kind switch
    {
        4 => CreatureField.Steel,
        5 => CreatureField.Gems,
        6 => CreatureField.Jewelry,
        _ => throw new CreatureFieldException($"Death Knights has no coin kind {kind}"),
    };

    /// <summary>The coins of a kind; the kinds the game does not have are 0.</summary>
    public static ushort Coins(EclCharacter c, int kind) => kind is >= 4 and <= 6 ? c.Word(Field(kind)) : (ushort)0;

    /// <summary>Sets a kind's coins; nothing for a kind the game does not have.</summary>
    public static void SetCoins(EclCharacter c, int kind, ushort value)
    {
        if (kind is >= 4 and <= 6)
            c.SetWord(Field(kind), value);
    }

    /// <summary>The record offset of a kind's word (4 to 6 only).</summary>
    public static int CoinField(EclCharacter c, int kind) => c.OffsetOf(Field(kind));

    /// <summary>
    /// The price (<c>tpov_003e:0000</c>): Pools of Darkness' (<see cref="PodShop.Price"/>): the value (0 becomes 1) shifted by
    /// the shop's class, times the count when that is above 1, at least 1.
    /// </summary>
    public static ushort Price(byte[] item, int priceClass)
    {
        if (item[0x3A] == 0 && item[0x3B] == 0)
            item[0x3A] = 1;
        return PodShop.Price(item, priceClass);
    }

    /// <summary>A row of Buy's list (<c>tpov_003e:00b1</c>): <see cref="CotabVenues.ListRow"/>'s 30 cells. <b>Original bug,
    /// fixed</b>: a long name is written over the price's first digits, so the list shows less than Buy charges; such a row
    /// grows to name, space, price (the list window has 38 cells).</summary>
    public static string ListRow(string name, ushort price)
    {
        string digits = price.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return name.Length + 1 + digits.Length <= 30 ? CotabVenues.ListRow(name, price)
            : name[..Math.Min(name.Length, 37 - digits.Length)] + " " + digits;
    }

    /// <summary>
    /// The payment of <c>tpov_003e:0453</c>'s buy: the member's steel when it covers the price, else the member's and the
    /// pool's together (a signed 32-bit sum): the member goes to 0 and the pool pays the rest. False: neither can.
    /// </summary>
    public static bool Pay(EclCharacter c, uint[] pool, ushort price)
    {
        if (!CanPay(c, pool, price))
            return false;
        ushort member = c.Word(CreatureField.Steel);
        if (member >= price)
            c.SetWord(CreatureField.Steel, (ushort)(member - price));
        else
        {
            c.SetWord(CreatureField.Steel, 0);
            pool[CokShop.PoolSteel] = unchecked(pool[CokShop.PoolSteel] - (uint)(price - member));
        }
        return true;
    }

    private static bool CanPay(EclCharacter c, uint[] pool, ushort price)
    {
        ushort member = c.Word(CreatureField.Steel);
        return member >= price || unchecked((int)(pool[CokShop.PoolSteel] + member)) >= price;
    }

    /// <summary>
    /// The carry test <c>tpov_0092:2a0a</c>(stack): Pools of Darkness' (<see cref="PodShop.Refuses(EclCharacter, byte[], bool)"/>)
    /// on the item count and weight words of this record. A counted item that stacks needs no free place.
    /// </summary>
    public static bool Refuses(EclCharacter c, byte[] item, bool stack) =>
        PodShop.Refuses(c, item, stack, c[CreatureField.ItemCount], c.Word(CreatureField.Encumbrance));

    /// <summary>Buy (<c>tpov_003e:0453</c>): the money test, the copy step <c>:033b</c>, then the payment.</summary>
    public static CokShop.Bought Buy(EclCharacter c, uint[] pool, byte[] stock, int priceClass, Func<byte[], bool> canCarry,
        Action recalc, Action<CokShop.Bought> message)
    {
        ushort price = Price(stock, priceClass);
        var r = !CanPay(c, pool, price) ? CokShop.Bought.NoMoney
            : !CokShop.GiveCopy(c, stock, canCarry, recalc) ? CokShop.Bought.CannotCarry : CokShop.Bought.Bought;
        if (r == CokShop.Bought.Bought)
            Pay(c, pool, price);
        message(r);
        return r;
    }

    /// <summary>The offer (<c>tpov_0092:2077</c>): half the value, times the count when it is not 0 (16-bit). No rule for
    /// arrows and bolts of its own.</summary>
    public static ushort SellPrice(byte[] item)
    {
        ushort p = (ushort)((item[0x3A] | item[0x3B] << 8) >> 1);
        return item[0x39] == 0 ? p : unchecked((ushort)(p * item[0x39]));
    }

    /// <summary>Identify (<c>tpov_0092:21d3</c>): 100 steel as <see cref="Pay"/>; an item already known costs it too.</summary>
    public static ShopRules.IdentifyResult Identify(EclCharacter c, uint[] pool, byte[] item)
    {
        if (!Pay(c, pool, CokShop.IdentifyPrice))
            return ShopRules.IdentifyResult.NotEnoughMoney;
        if ((item[CokShop.IdentifyBits] & 7) == 0)
            return ShopRules.IdentifyResult.AlreadyIdentified;
        item[CokShop.IdentifyBits] &= 0xF8;
        return ShopRules.IdentifyResult.Identified;
    }
}

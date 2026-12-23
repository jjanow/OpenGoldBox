using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The shop's texts (data segment Pascal strings of PoD v1.10, read by the host): Buy's lines DS:2297 (a counted
/// item) / DS:22C0, "not enough" DS:22E9, and the two lines of the question when the pool still holds money DS:2312 /
/// DS:2363.</summary>
public sealed record PodShopTexts(string BuysCounted, string Buys, string NotEnough, string LeftMoney, string GoBack)
{
    public const int DsBuysCounted = 0x2297, DsBuys = 0x22C0, DsNotEnough = 0x22E9, DsLeftMoney = 0x2312, DsGoBack = 0x2363;

    /// <summary>The texts read through <paramref name="ds"/> (a DS address).</summary>
    public static PodShopTexts Read(Func<int, string> ds) =>
        new(ds(DsBuysCounted), ds(DsBuys), ds(DsNotEnough), ds(DsLeftMoney), ds(DsGoBack));
}

/// <summary>
/// Pools of Darkness v1.10's shop (unit <c>tpov_0052</c>, opened by ECL 0x3C on a stock set; docs/re/pod-town.md
/// section 2). PoD keeps three money words on the record (platinum 0x14B, gems 0x14D, jewelry 0x14F; no copper..gold)
/// and the pool's platinum as the dword DS:A7BE, so a price is paid in platinum alone. Confirmed under emulation:
/// <c>tools/scripts/pod_shop_oracle.py</c> (fixture <c>program-v1.10/pod_shop.json</c>), <c>PodShopProgramTests</c>;
/// a purchase in DOSBox-X (<c>trace_shop_buy/after</c>) byte for byte.
/// </summary>
public static class PodShop
{
    /// <summary>The platinum word on a PoD record (gems 0x14D, jewelry 0x14F follow).</summary>
    public const int Platinum = 0x14B;

    /// <summary>The record's item count byte and carried-weight word (pod-records.md).</summary>
    public const int ItemCount = 0x1A6, CarriedWeight = 0x1E1;

    /// <summary>A PoD item record: 63 bytes (the <c>.THG</c> files and memory).</summary>
    public const int ItemSize = 0x3F;

    /// <summary>The width of a Buy row (PoD <c>tpov_0052:00d2</c>, as Curse's 30; the purchased item's name field keeps the
    /// row, DOSBox-X <c>trace_shop_buy/after</c>).</summary>
    public const int RowWidth = 30;

    /// <summary>The price classes Buy knows (PoD <c>tpov_0052:0484</c>): the value shifted right (1, 2, 4, 8), as it is (16) or
    /// shifted left (32, 64, 128). The scripts set global byte 0x27 ($0028) to 16 before 0x3C.</summary>
    public static readonly int[] PriceClasses = [1, 2, 4, 8, 16, 32, 64, 128];

    /// <summary>
    /// The price Buy charges (PoD <c>tpov_0052:0484</c>): the value word +0x3A by the class (<see cref="CotabVenues.ListPrice"/>'s
    /// shifts, 16-bit), times the count byte +0x39 when it is above 1 (16-bit product), and 0 becomes 1. <b>Original bug,
    /// fixed</b> (docs/re/original-bugs.md, as Curse's and SotSB's): for a class not in <see cref="PriceClasses"/> the
    /// program charges whatever word its stack holds; the engine charges the value as the list shows it.
    /// </summary>
    public static ushort Price(byte[] item, int priceClass)
    {
        ushort value = (ushort)(item[0x3A] | item[0x3B] << 8);
        ushort p = CotabVenues.ListPrice(value, priceClass);
        if (item[0x39] > 1)
            p = unchecked((ushort)(item[0x39] * p));
        return p == 0 ? (ushort)1 : p;
    }

    /// <summary>A row of Buy's list: Curse's 30-column row (<see cref="CotabVenues.ListRow"/>), PoD <c>tpov_0052:00d2</c>.</summary>
    public static string ListRow(string name, ushort price) => CotabVenues.ListRow(name, price);

    /// <summary>
    /// Buy's row of a stock item (PoD <c>tpov_0052:00d2</c>): a value word of 0 set to 1 first (a rule: the item then costs
    /// the class's price of 1), then <see cref="ListRow"/> over the name with the price by the class.
    /// </summary>
    public static string BuyRow(byte[] item, string name, int priceClass)
    {
        if (item[0x3A] == 0 && item[0x3B] == 0)
            item[0x3A] = 1;
        return ListRow(name, Price(item, priceClass));
    }

    public enum BuyResult { Bought, Refused, NotEnoughMoney }

    /// <summary>
    /// Buy's purchase (PoD <c>tpov_0052:0484</c> after the list): price <paramref name="price"/> (<see cref="Price"/>). When
    /// the member's platinum (word 0x14B) covers it, the copy step runs and, if it takes the item, the member pays.
    /// Otherwise, when the member's platinum plus the pool's (dword DS:A7BE; the sum compared as a signed 32-bit number) covers it, the copy step runs
    /// and the member pays all its platinum, the pool the rest (32-bit). Else <see cref="BuyResult.NotEnoughMoney"/>
    /// (the message box <c>tpov_00ec:1aac</c>). <paramref name="copy"/> is the copy step <c>tpov_0052:035e</c>
    /// (<see cref="Copy"/>): false when the carry test refuses (its own message).
    /// </summary>
    public static BuyResult Buy(EclCharacter c, ref uint poolPlatinum, ushort price, Func<bool> copy)
    {
        ushort member = c.Pools.Word(Platinum);
        if (member >= price)
        {
            if (!copy())
                return BuyResult.Refused;
            c.Pools.SetWord(Platinum, (ushort)(member - price));
            return BuyResult.Bought;
        }
        if (unchecked((int)(poolPlatinum + member)) < price) // a signed 32-bit sum: a pool of 2^31 or more never pays
            return BuyResult.NotEnoughMoney;
        if (!copy())
            return BuyResult.Refused;
        c.Pools.SetWord(Platinum, 0);
        poolPlatinum = unchecked(poolPlatinum - (uint)(price - member));
        return BuyResult.Bought;
    }

    /// <summary>
    /// The copy step (PoD <c>tpov_0052:035e</c>): the carry test <see cref="Refuses"/> with the stack flag 1 (refused: the
    /// overloaded message, nothing copied); else a 63-byte copy of the stock item, its list link +0x2A cleared, at the
    /// end of the member's items; a counted item (+0x39 ≠ 0) is joined with a like one (<c>tpov_00aa:1c04</c>,
    /// <paramref name="join"/>); then the stat recalculation <c>tpov_00ec:0ebf</c> (<paramref name="recalculate"/>; the
    /// item count 0x1A6 and carried weight 0x1E1 are recounted there, <see cref="Recount"/>).
    /// </summary>
    public static bool Copy(EclCharacter c, byte[] stockItem, Action<EclCharacter> recalculate,
        Action<EclCharacter, byte[]>? join = null)
    {
        recalculate(c); // tpov_00aa:2dd0 runs tpov_00ec:0ebf first
        if (Refuses(c, stockItem, stack: true))
            return false;
        var copy = new byte[ItemSize];
        Array.Copy(stockItem, copy, Math.Min(stockItem.Length, copy.Length));
        Array.Clear(copy, 0x2A, 4);
        c.Items.Add(copy);
        if (copy[0x39] != 0)
            join?.Invoke(c, copy);
        recalculate(c);
        return true;
    }

    /// <summary>
    /// The carry test (PoD <c>tpov_00aa:2dd0</c>; every Buy and Take, after the stat recalculation): refused when the member
    /// carries more than 15 items (0x1A6) and the item does not stack, or when the carried weight 0x1E1 plus the item's
    /// weight (word +0x37, times the count +0x39 when it is not 0; 16-bit) is above the strength allowance + 1,500
    /// (<see cref="Allowance"/>, the sum taken as a signed word). The item stacks when <paramref name="stack"/> is set,
    /// its count is not 0, and a carried item has the same bytes +0x2E..+0x33, +0x36, word +0x37, +0x3C (below 2),
    /// +0x3D and +0x3E.
    /// </summary>
    public static bool Refuses(EclCharacter c, byte[] item, bool stack) =>
        Refuses(c, item, stack, c.PoolsRecord[ItemCount], c.Pools.Word(CarriedWeight));

    /// <summary>The same test on another record's item count and weight (Death Knights <c>tpov_0092:2a0a</c>).</summary>
    public static bool Refuses(EclCharacter c, byte[] item, bool stack, byte count, ushort weight)
    {
        bool stacks = false;
        if (item[0x39] != 0 && stack)
            stacks = c.Items.Any(it => Stacks(it, item));
        bool refused = count > 15 && !stacks;
        ushort w = (ushort)(item[0x37] | item[0x38] << 8);
        if (item[0x39] != 0)
            w = unchecked((ushort)(item[0x39] * w));
        ushort sum = unchecked((ushort)(weight + w));
        int limit = unchecked((short)(Allowance(c) + 1500));
        return refused || sum > limit;
    }

    private static bool Stacks(byte[] a, byte[] b) =>
        a[0x2F] == b[0x2F] && a[0x30] == b[0x30] && a[0x31] == b[0x31] && a[0x2E] == b[0x2E] && a[0x32] == b[0x32]
        && a[0x33] == b[0x33] && a[0x36] == b[0x36] && a[0x37] == b[0x37] && a[0x38] == b[0x38] && a[0x3C] == b[0x3C]
        && a[0x3C] < 2 && a[0x3D] == b[0x3D] && a[0x3E] == b[0x3E];

    /// <summary>
    /// The strength allowance (PoD <c>tpov_00ec:178d</c> on the strength code <c>tpov_00ec:15e2</c>): Curse's and PoR's table
    /// (<see cref="Carrying.AllowanceForCode"/>), confirmed by the oracle's carry cases.
    /// </summary>
    public static int Allowance(EclCharacter c) => Carrying.StrengthAllowance(c);

    /// <summary>
    /// The item count and carried weight the stat recalculation <c>tpov_00ec:0ebf</c> writes: 0x1A6 = the items; 0x1E1 =
    /// Σ weight (word +0x37) × count (+0x39 when not 0) + the three money words 0x14B..0x14F (16-bit). The rest of the
    /// recalculation (readied slots, AC, THAC0) is not this unit's.
    /// </summary>
    public static void Recount(EclCharacter c)
    {
        var carried = c.PoolsRecord.IsDqk ? [.. DqkBundles.Top(c.Items)] : c.Items; // a bundle's scrolls hang off it
        c.PoolsRecord[ItemCount] = (byte)carried.Count;
        ushort w = 0;
        foreach (var it in carried)
        {
            ushort iw = (ushort)(it[0x37] | it[0x38] << 8);
            if (it[0x39] != 0)
                iw = unchecked((ushort)(it[0x39] * iw));
            w = unchecked((ushort)(w + iw));
        }
        for (int k = 0; k < 3; k++)
            w = unchecked((ushort)(w + c.Pools.Word(Platinum + 2 * k)));
        c.Pools.SetWord(CarriedWeight, w);
    }
}

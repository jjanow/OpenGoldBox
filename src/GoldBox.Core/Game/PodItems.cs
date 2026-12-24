using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's item routines of the Items page (unit <c>tpov_00aa</c>; docs/re/pod-town.md section 9):
/// the let-go test, Halve, Join, Sell and Id, on PoD's 63-byte items (count +0x39, value word +0x3A, readied +0x34,
/// hidden bits +0x35 &amp; 7, type +0x2E) and its platinum word 0x14B and pool DS:A7BE. Curse's (<see cref="FightItemScreens"/>,
/// <see cref="ShopRules"/>) with PoD's money: the sale pays platinum only, Id costs 20 platinum. Confirmed under emulation:
/// <c>tools/scripts/pod_items_oracle.py</c>, <c>PodItemsProgramTests</c>.
/// </summary>
public static class PodItems
{
    public const int Count = 0x39, Value = 0x3A, Readied = 0x34, Hidden = 0x35, Type = 0x2E;

    /// <summary>Id's price in platinum (PoD <c>tpov_00aa:2564</c>).</summary>
    public const ushort IdPrice = 20;

    public enum LetGo { Refused, Asks, Free }

    /// <summary>PoD <c>tpov_00aa:0f54</c> (Trade, Drop, Deposit, Sell): a readied item is refused (its message); a scroll
    /// (<c>tpov_00bb:6c36</c>) with a spell byte +0x3C..+0x3E above 0x7F asks (default No; Yes lets it go); anything else is free.</summary>
    public static LetGo CanLetGo(byte[] item, bool isScroll)
    {
        if (item[Readied] != 0)
            return LetGo.Refused;
        if (isScroll && (item[0x3C] > 0x7F || item[0x3D] > 0x7F || item[0x3E] > 0x7F))
            return LetGo.Asks;
        return LetGo.Free;
    }

    /// <summary>PoD <c>tpov_00aa:1b54</c>: Curse's Halve (<see cref="FightItemScreens.Halve"/>): half = count shr 1; 0 refuses;
    /// else a copy with count half and readied 0 right after the item, which keeps count − half.</summary>
    public static bool Halve(EclCharacter c, byte[] item) =>
        c.PoolsRecord.IsDqk ? DqkBundles.Halve(c.Items, item) : FightItemScreens.Halve(c, item);

    /// <summary>
    /// PoD <c>tpov_00aa:1c04</c>: Curse's Join (<see cref="FightItemScreens.Join"/>) with the hidden byte +0x35 compared too:
    /// every other item of the current character, in list order, with a count, equal +0x2E..+0x33, +0x35, +0x36 and word
    /// +0x37, and charges +0x3C below 2 (the program compares the other item's +0x3C..+0x3E with themselves) joins:
    /// while the total stays within 255 it is added and the other item goes (<c>tpov_00ec:18ef</c>); else the one being
    /// filled gets 255 and the other, keeping the rest, becomes the one filled. The last one filled gets the total.
    /// </summary>
    public static void Join(EclCharacter c, byte[] item, Action<byte[]>? removed = null)
    {
        if (c.PoolsRecord.IsDqk && DqkBundles.IsBundle(item))
            return; // 0x5EB8A adds the numbers and throws the other bundle's scrolls away (docs/re/original-bugs.md)
        byte[] target = item;
        int total = item[Count];
        foreach (var o in c.Items.ToList())
        {
            if (ReferenceEquals(o, target) || o[Count] == 0)
                continue;
            if (o[0x2F] != target[0x2F] || o[0x30] != target[0x30] || o[0x31] != target[0x31] || o[Hidden] != target[Hidden] ||
                o[Type] != target[Type] || o[0x32] != target[0x32] || o[0x33] != target[0x33] || o[0x36] != target[0x36] ||
                o[0x37] != target[0x37] || o[0x38] != target[0x38] || o[0x3C] >= 2)
                continue;
            if (total + o[Count] < 0x100)
            {
                total += o[Count];
                c.Items.Remove(o);
                removed?.Invoke(o);
            }
            else
            {
                target[Count] = 0xFF;
                o[Count] = (byte)(o[Count] - (0xFF - total));
                total = o[Count];
                target = o;
            }
        }
        target[Count] = (byte)total;
    }

    /// <summary>PoD <c>tpov_00aa:21e2</c>: the price Sell offers: value / 2; for a count above 1, ammunition (type 0x1E or
    /// 0x0C) count × that (16-bit) / 20, anything else count × that (16-bit). (Curse's same test could not be met:
    /// PoD reads it as "or".)</summary>
    public static ushort SellPrice(byte[] item, bool dqk = false)
    {
        if (dqk)
            return DqkItems.SellPrice(item);
        ushort p = (ushort)((item[Value] | item[Value + 1] << 8) >> 1);
        if (item[Count] > 1)
        {
            ushort prod = unchecked((ushort)(item[Count] * p));
            p = item[Type] is 0x1E or 0x0C ? (ushort)(prod / 20) : prod;
        }
        return p;
    }

    /// <summary>
    /// PoD <c>tpov_00aa:21e2</c> after a Yes (the question defaults to Yes): the item leaves the member
    /// (<c>tpov_00ec:18ef</c>; a price of 0 throws it away), then the price in platinum: when it would overload the member
    /// (<see cref="PodMoney.Overloaded"/>, the message) the room left goes to the member and the rest to the pool's
    /// platinum (32-bit); else all to the member. The weight word is left to the Items page's recount
    /// (<c>tpov_00ec:0ebf</c>). Returns true when some went to the pool.
    /// </summary>
    public static bool Sell(EclCharacter c, uint[] pool, byte[] item, int allowance)
    {
        bool dqk = c.PoolsRecord.IsDqk;
        ushort price = SellPrice(item, dqk);
        if (dqk)
            DqkBundles.Remove(c.Items, item);
        else
            c.Items.Remove(item);
        if (PodMoney.Overloaded(c, price, allowance, out ushort room))
        {
            c.Pools.SetWord(PodMoney.Coins, unchecked((ushort)(c.Pools.Word(PodMoney.Coins) + room)));
            pool[0] = unchecked(pool[0] + (ushort)(price - room));
            return true;
        }
        c.Pools.SetWord(PodMoney.Coins, unchecked((ushort)(c.Pools.Word(PodMoney.Coins) + price)));
        return false;
    }

    public enum IdResult { Identified, AlreadyIdentified, NotEnoughMoney }

    /// <summary>
    /// PoD <c>tpov_00aa:2564</c> after a Yes (default Yes): 20 platinum from the member when it holds 20; else, when member +
    /// pool (signed 32-bit) reach 20, the member's platinum goes to 0 and the pool pays the rest; else the "not enough"
    /// message. Paid: hidden bits +0x35 &amp; 7 of 0 → "already identified" (the money is spent); else they are cleared
    /// (the name rebuilt, the redraw flag set).
    /// </summary>
    public static IdResult Identify(EclCharacter c, uint[] pool, byte[] item)
    {
        ushort member = c.Pools.Word(PodMoney.Coins);
        if (member >= IdPrice)
            c.Pools.SetWord(PodMoney.Coins, (ushort)(member - IdPrice));
        else if (unchecked((int)(pool[0] + member)) >= IdPrice)
        {
            c.Pools.SetWord(PodMoney.Coins, 0);
            pool[0] = unchecked(pool[0] - (uint)(IdPrice - member));
        }
        else
            return IdResult.NotEnoughMoney;
        if ((item[Hidden] & 7) == 0)
            return IdResult.AlreadyIdentified;
        item[Hidden] &= 0xF8;
        return IdResult.Identified;
    }

    /// <summary>PoD <c>tpov_00b5:0eb7</c>'s gem value from a 1d100: 5, 25, 50, 250, 500 or 2500 (SotSB's bands,
    /// <see cref="ShopRules.GemValue"/> with sotsb).</summary>
    public static ushort GemValue(int d100) => ShopRules.GemValue(d100, sotsb: true);

    /// <summary>PoD <c>tpov_00b5:0eb7</c>'s jewelry value: a 1d100 band, then Random(n) + base: 1–10 → 50 + R(450), 11–20 →
    /// 100 + R(500), 21–40 → 150 + R(750), 41–50 → 250 + R(1250), 51–70 → 500 + R(2500), 71–90 → 1000 + R(3000),
    /// 91–100 → 1000 + R(5000) (SotSB's). Dark Queen (0x49B6C): R(1500) for 41–50.</summary>
    public static ushort JewelryValue(int d100, Func<ushort, ushort> random, bool dqk = false)
    {
        var (n, b) = d100 switch
        {
            <= 10 => (450, 50),
            <= 20 => (500, 100),
            <= 40 => (750, 150),
            <= 50 => (dqk ? 1500 : 1250, 250),
            <= 70 => (2500, 500),
            <= 90 => (3000, 1000),
            _ => (5000, 1000),
        };
        return (ushort)(random((ushort)n) + b);
    }

    /// <summary>
    /// One pass of Appraise (PoD <c>tpov_00b5:0eb7</c>, the menu "Gems Jewelry Exit" of the current member, each pass
    /// ending in the recount <c>tpov_00ec:0ebf</c>; with no gems and no jewelry the screen says so and is not entered, and
    /// it ends by itself when a pass leaves none): the gems word
    /// 0x14D (or jewelry 0x14F) goes down by one and the value is rolled (<paramref name="d100"/> =
    /// <c>tpov_00e2:1374(100, 1)</c>, <paramref name="random"/> = Random). Keep is possible when one coin does not overload
    /// the member (<see cref="PodMoney.Overloaded"/>) and the item count byte 0x1A6 is below 16; Keep then adds a 63-byte
    /// item (type 0x2F, name word 0x7A gem / 0x7B jewelry, value, weight 1, identified) at the end of the list; any other
    /// answer (or Keep when not possible) sells it for its whole value in platinum (<see cref="PodMoney.AddPlatinum"/>,
    /// Curse's value div 5 being gold to platinum). Returns the value, or null with none of that kind; <paramref name="toPool"/>: some
    /// of the sale went to the pool (the overloaded message). <b>Original bug,
    /// fixed</b> (as Curse's and SotSB's, docs/re/original-bugs.md): with no items the program puts the new item in a
    /// local and loses it; <paramref name="asProgram"/> keeps that.
    /// </summary>
    public static ushort? Appraise(EclCharacter c, uint[] pool, bool jewelry, Func<int> d100, Func<ushort, ushort> random,
        Func<ushort, bool, bool> keep, int allowance, out bool toPool, bool asProgram = false)
    {
        toPool = false;
        int at = PodMoney.Coins + (jewelry ? 4 : 2);
        if (c.Pools.Word(at) == 0)
            return null;
        c.Pools.SetWord(at, (ushort)(c.Pools.Word(at) - 1));
        int roll = (byte)d100();
        ushort value = jewelry ? JewelryValue(roll, random, c.PoolsRecord.IsDqk) : GemValue(roll);
        bool canKeep = !PodMoney.Overloaded(c, 1, allowance, out _) && c.Pools[0x1A6] < 16;
        if (keep(value, canKeep) && canKeep)
        {
            var it = new byte[PodShop.ItemSize];
            it[0x31] = (byte)(jewelry ? 0x7B : 0x7A);
            it[Type] = 0x2F;
            int worth = c.PoolsRecord.IsDqk ? value << 1 : value; // Dark Queen's shops then pay the appraised value for it
            it[Value] = (byte)worth;
            it[Value + 1] = (byte)(worth >> 8);
            it[0x37] = 1;
            if (!asProgram || c.Items.Count > 0)
                c.Items.Add(it);
        }
        else
            toPool = PodMoney.AddPlatinum(c, pool, value, allowance);
        return value;
    }
}

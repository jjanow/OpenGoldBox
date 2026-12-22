using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The shop's rules (GAME.OVR 0x7212 and the routines its menu calls; docs/re/shop-format.md), headless: the menus
/// and messages stay with the caller. The shop's stock is the treasure list (<see cref="EncounterState.TreasureItems"/>)
/// and the pool is <see cref="EncounterState.Money"/>. <c>strengthAllowance</c> is START 0x1F4B for the character
/// (its strength's carrying allowance, character-format.md "Movement recalculation"), which the caller supplies.
/// </summary>
public static class ShopRules
{
    /// <summary>Most items a character carries: the copy refuses a 17th (item count +0xC7 &gt; 15).</summary>
    public static readonly CreatureRef ItemCount = CreatureField.ItemCount;
    public const int MaxItems = 16;
    /// <summary>Identify costs 200 gold (0x23025).</summary>
    public const ushort IdentifyPrice = 200;

    private const int ItemWeight = 0x37, ItemCountByte = 0x39, ItemValue = 0x3A, ItemType = 0x2E, ItemHidden = 0x35;

    /// <summary>
    /// Whether a character can take an item (0x23795): no if it already has more than 15 items, or if weight +
    /// the item's weight × count (count 0 = 1) is above the carrying limit. The program first recalculates the
    /// character (START 0x1758), which refreshes +0x102.
    /// </summary>
    public static bool CanCarry(EclCharacter c, byte[] item, int strengthAllowance)
    {
        if (c[ItemCount] > 15)
            return false;
        ushort w = Word(item, ItemWeight);
        if (item[ItemCountByte] > 0)
            w = unchecked((ushort)(w * item[ItemCountByte]));
        return unchecked((ushort)(c.Word(Money.Weight) + w)) <= Money.CarryLimit(strengthAllowance); // 16-bit sum
    }

    /// <summary>
    /// The Buy list's set-up (0x6D04–0x6E17): before listing, every stock item whose value word is 0 gets value 1
    /// (written into the record), so nothing in a shop is free. The list then shows each name with its value
    /// right-aligned in a 30-character field.
    /// </summary>
    public static void PriceStock(IEnumerable<byte[]> stock)
    {
        foreach (var it in stock)
            if (Word(it, ItemValue) == 0)
            {
                it[ItemValue] = 1;
                it[ItemValue + 1] = 0;
            }
    }

    /// <summary>
    /// The copy step (0x6F0D, on DS:5D92) that Buy (0x7035) and the loot's item Take (0x6184, through the stub 0028:002A)
    /// share: the carry test 0x23795 first runs the stat recalculation START 0x1758 on the character
    /// (<paramref name="recalculate"/>, 0x237A1), then refuses (false, the overloaded message START 0x1693) when
    /// <see cref="CanCarry"/> says no; else a copy with <c>next</c> cleared goes to the end of the character's items and
    /// START 0x1758 runs again (0x7018), which sets the item count 0xC7 and the weight. The loot then unlinks and frees
    /// the original from the treasure list; the shop keeps it.
    /// </summary>
    public static bool GiveCopy(EclCharacter c, byte[] item, int strengthAllowance, Action<EclCharacter> recalculate)
    {
        recalculate(c);
        if (!CanCarry(c, item, strengthAllowance))
            return false;
        c.Items.Add(SotsbItems.CopyFor(c, item)); // next = nil (SotSB: a 0x43 record)
        recalculate(c);
        return true;
    }

    public enum BuyResult { Bought, CannotCarry, NotEnoughMoney }

    /// <summary>
    /// Buy (0x7035): price = the item's value word. If the character's gold covers it, or else the pool's, a copy
    /// goes to the end of the character's items (<see cref="GiveCopy"/>, 0x6F0D, with its two recalculations; the stock
    /// keeps its item) and only then is the price paid (<see cref="Money.Pay"/>), with no recalculation after it: the
    /// weight word keeps the coins paid until the next one. A copy refused by <see cref="CanCarry"/> costs nothing.
    /// </summary>
    public static BuyResult Buy(EclCharacter c, uint[] pool, byte[] stockItem, int strengthAllowance,
        Action<EclCharacter> recalculate)
    {
        ushort price = Word(stockItem, ItemValue);
        bool charPays = (ushort)Money.CharacterGold(c) >= price;
        if (!charPays && Money.PoolGoldTotal(pool) < price)
            return BuyResult.NotEnoughMoney;
        if (!GiveCopy(c, stockItem, strengthAllowance, recalculate))
            return BuyResult.CannotCarry;
        Money.Pay(c, pool, price, wideCharacterTotal: false);
        return BuyResult.Bought;
    }

    /// <summary>
    /// The price offered for an item (0x22D28): value / 2; for a stack (count &gt; 1) count × that / 20 (16-bit
    /// product, high word dropped). The program's separate branch for types 73 and 28 (count × half value) cannot be
    /// reached: its test asks for a type equal to both.
    /// </summary>
    public static ushort SellPrice(byte[] item)
    {
        ushort p = (ushort)(Word(item, ItemValue) / 2);
        if (item[ItemCountByte] > 1)
            p = (ushort)(unchecked((ushort)(item[ItemCountByte] * p)) / 20);
        return p;
    }

    /// <summary>
    /// Whether Sell may go ahead without a question (0x21DAA): a readied item is refused ("must be unreadied"); a
    /// scroll with a spell flagged for scribing (a props byte &gt; 0x7F) asks first. Returns null when refused, else
    /// whether the extra question is asked.
    /// </summary>
    public static bool? SellCheck(byte[] item, bool isScroll)
    {
        if (item[0x34] != 0)
            return null;
        return isScroll && (item[0x3C] > 0x7F || item[0x3D] > 0x7F || item[0x3E] > 0x7F);
    }

    /// <summary>
    /// Sell after a yes (0x22E34–0x22EE6): the item leaves the inventory (START 0x20A9), the price is paid as
    /// platinum (price div 5) and gold (price mod 5). When that overloads the character, platinum up to the room
    /// left goes to the character and the rest to the pool's platinum; the gold always goes to the character. The
    /// weight word is not updated here. Returns true when some went to the pool.
    /// </summary>
    public static bool Sell(EclCharacter c, uint[] pool, byte[] item, int strengthAllowance)
    {
        ushort price = SellPrice(item);
        c.Items.Remove(item); // START 0x1509: the item count 0xC7 is left to the Items loop's recalculation (0x224AF)
        ushort pp = (ushort)(price / 5), gp = (ushort)(price % 5);
        bool toPool = false;
        if (Money.Overloaded(c, (ushort)(pp + gp), strengthAllowance, out var room))
        {
            if (room > pp)
                c.SetWord(Money.Platinum, unchecked((ushort)(c.Word(Money.Platinum) + pp)));
            else
            {
                c.SetWord(Money.Platinum, unchecked((ushort)(c.Word(Money.Platinum) + room)));
                pool[Money.PoolPlatinum] = unchecked(pool[Money.PoolPlatinum] + (uint)(pp - room));
                toPool = true;
            }
        }
        else
            c.SetWord(Money.Platinum, unchecked((ushort)(c.Word(Money.Platinum) + pp)));
        c.SetWord(Money.Gold, unchecked((ushort)(c.Word(Money.Gold) + gp)));
        return toPool;
    }

    public enum IdentifyResult { Identified, AlreadyIdentified, NotEnoughMoney }

    /// <summary>
    /// Identify (0x22F8C, after the yes): 200 gold from the character (32-bit total) or else the pool; then, if the
    /// item was already identified, only a message (the money is spent), else <c>hidden</c> := 0.
    /// </summary>
    public static IdentifyResult Identify(EclCharacter c, uint[] pool, byte[] item)
    {
        if (Money.Pay(c, pool, IdentifyPrice, wideCharacterTotal: true) == Money.Payer.None)
            return IdentifyResult.NotEnoughMoney;
        if (item[ItemHidden] == 0)
            return IdentifyResult.AlreadyIdentified;
        item[ItemHidden] = 0;
        return IdentifyResult.Identified;
    }

    /// <summary>
    /// Gem value from the appraiser's 1d100 (0x268FB): 10, 50, 100, 500, 1000 or 5000 gold. SotSB
    /// (<paramref name="sotsb"/>, <c>tpov_013c:1cc4</c>, read s161): the same bands at half the value, 5, 25, 50, 250,
    /// 500 or 2500 (a longint).
    /// </summary>
    public static ushort GemValue(int d100, bool sotsb = false)
    {
        ushort v = d100 switch
        {
            <= 25 => 10,
            <= 50 => 50,
            <= 70 => 100,
            <= 90 => 500,
            <= 99 => 1000,
            _ => 5000,
        };
        return sotsb ? (ushort)(v / 2) : v;
    }

    /// <summary>
    /// Jewellery value (0x26B88): a 1d100 picks a band, then Random(n) + base: 1–10 → 100 + R(900), 11–20 → 200 +
    /// R(1000), 21–40 → 300 + R(1500), 41–50 → 500 + R(2500), 51–70 → 1000 + R(5000), 71–90 → 2000 + R(6000),
    /// 91–100 → 2000 + R(10000). <paramref name="random"/> answers Random(n) (0..n−1). SotSB (<paramref name="sotsb"/>,
    /// <c>tpov_013c:1f6d</c>, read s161): the same bands with every n and base halved (50 + R(450), 100 + R(500),
    /// 150 + R(750), 250 + R(1250), 500 + R(2500), 1000 + R(3000), 1000 + R(5000)), a longint.
    /// </summary>
    public static ushort JewelleryValue(Func<int, int> random, bool sotsb = false)
    {
        int d = random(100) + 1;
        var (n, b) = d switch
        {
            <= 10 => (900, 100),
            <= 20 => (1000, 200),
            <= 40 => (1500, 300),
            <= 50 => (2500, 500),
            <= 70 => (5000, 1000),
            <= 90 => (6000, 2000),
            _ => (10000, 2000),
        };
        if (sotsb)
            (n, b) = (n / 2, b / 2);
        return (ushort)(random(n) + b);
    }

    /// <summary>
    /// Appraise one gem or piece of jewellery of the current character (0x2663B): the count word goes down by one and
    /// the value is rolled. Keep (offered only when the character is not overloaded by 1 coin of weight and has
    /// fewer than 16 items) adds an identified item of type 70, weight 1, that value and word 0x65 (gem) or 0xD6
    /// (jewellery) at the end of the inventory; anything else sells it for value div 5 platinum
    /// (<see cref="Money.AddPlatinum"/>). Returns the value, or null when the character has none of that kind. The
    /// Keep test reads the stored weight and item count; the caller recalculates (START 0x1758, 0x26EC2) after each
    /// pass of the menu, Exit included.
    /// SotSB (<paramref name="sotsb"/>, <c>tpov_013c:19f2</c>, read s161 by an instruction compare with Curse's
    /// <c>tpov_00ba:1928</c>): Curse's routine (the same menu, keys, Keep test and sale) but for the halved values
    /// (<see cref="GemValue"/>, <see cref="JewelleryValue"/>) and the kept record: 0x43 bytes, type 0x2F, word 0x7A
    /// (gem) or 0x7B (jewellery).
    /// </summary>
    public static ushort? Appraise(EclCharacter c, uint[] pool, bool jewellery, Func<int, int> random,
        Func<ushort, bool, bool> keep, int strengthAllowance, bool sotsb = false)
    {
        var at = jewellery ? Money.Jewellery : Money.Gems;
        if (c.Word(at) == 0)
            return null;
        c.SetWord(at, (ushort)(c.Word(at) - 1));
        ushort value = jewellery ? JewelleryValue(random, sotsb) : GemValue(random(100) + 1, sotsb);
        bool canKeep = !Money.Overloaded(c, 1, strengthAllowance, out _) && c[ItemCount] < MaxItems;
        if (keep(value, canKeep) && canKeep)
        {
            // 0x26AFB / 0x26E4E: with no items the program puts the new record into a local, never into the item
            // list head 0xC8, so the kept gem or jewellery is lost (count down, no item, no platinum). Original bug,
            // fixed (user, s53): it is added as the first item. SotSB has the same slip (tpov_013c:1edf / :2247).
            var it = new byte[sotsb ? SotsbItems.RecordSize : EclCharacter.ItemRecordSize];
            it[0x31] = (byte)(sotsb ? (jewellery ? 0x7B : 0x7A) : jewellery ? 0xD6 : 0x65);
            it[ItemType] = (byte)(sotsb ? 0x2F : 70);
            it[ItemValue] = (byte)value;
            it[ItemValue + 1] = (byte)(value >> 8);
            it[ItemWeight] = 1;
            c.Items.Add(it); // 0xC7 is left to the recalculation that ends each pass (0x26EC2)
        }
        else
            Money.AddPlatinum(c, pool, (ushort)(value / 5), strengthAllowance);
        return value;
    }

    /// <summary>
    /// Pool (0x25191): every party member whose byte 0x84 is 0 or 0xB3 puts its seven money words into the pool and
    /// loses that weight. Sets the "pooled" byte DS:6DC0 (returned as true). CoK's <c>tpov_00b3:0511</c> (read s227) is
    /// the same loop on its own seven coin words (<see cref="CokShop.Coins"/>) and NPC byte 0xE7.
    /// </summary>
    public static bool PoolMoney(IEnumerable<EclCharacter> party, uint[] pool)
    {
        foreach (var c in party)
        {
            if (c[CreatureField.Npc] is not (0 or 0xB3))
                continue;
            for (int k = 0; k < 7; k++)
            {
                ushort v = FightItemScreens.Coins(c, k);
                pool[k] = unchecked(pool[k] + v);
                c.SetWord(Money.Weight, unchecked((ushort)(c.Word(Money.Weight) - v)));
                FightItemScreens.SetCoins(c, k, 0);
            }
        }
        return true;
    }

    /// <summary>
    /// Share (0x252C3). n = party members with 0x84 = 0 or 0xB3 (0x25269); per kind each share is pool div n and
    /// the remainder pool mod n (signed 32-bit, taken as words). Members with 0x84 &lt; 0x80 then receive, kinds 6
    /// down to 0: the share if it fits (and then one coin of the remainder if the whole remainder would fit), else as much as fits
    /// (the rest joins the remainder). Then each remainder, kinds 6 down to 0, goes to every member in list order
    /// (no 0x84 test) up to the room each has left. The pool keeps what is left; returns the new "pooled" byte
    /// (DS:6DC0 = 1 when anything is left). With n = 0 (every member an NPC other than 0xB3) and money in the pool, the
    /// first positive kind reaches the longint division (START 0xB9F6) with a zero divisor: run-time error 200
    /// (0xBA5D → 0xB062), the program quits to DOS. That is raised as <see cref="ProgramHaltException"/>; nothing
    /// has changed by then.
    /// Curse (<c>tpov_00ba:0659</c>, read s150) is the same routine but for the coin of the remainder: its carry test
    /// is for that one coin (<c>tpov_00ba:006d</c>(room, 1, c)), not for the whole remainder (<paramref name="cotab"/>).
    /// CoK's <c>tpov_00b3:063a</c> and its count <c>:05e0</c> (read s227) are Curse's instruction for instruction, on
    /// CoK's record (coins 0xEB, NPC 0xE7, weight 0x17D).
    /// </summary>
    public static bool Share(IReadOnlyList<EclCharacter> party, uint[] pool, Func<EclCharacter, int> strengthAllowance,
        bool cotab = false)
    {
        int n = party.Count(c => c[CreatureField.Npc] is 0 or 0xB3);
        var per = new ushort[7];
        var rem = new ushort[7];
        for (int k = 0; k < 7; k++)
        {
            int v = (int)pool[k];
            if (v > 0)
            {
                if (n == 0)
                    throw new ProgramHaltException(200, "Share: no member with 0x84 = 0 or 0xB3 (pool div 0, run-time error 200)");
                per[k] = (ushort)(v / n);
                rem[k] = (ushort)(v % n);
            }
        }
        foreach (var c in party)
        {
            if (c[CreatureField.Npc] >= 0x80)
                continue;
            int sa = strengthAllowance(c);
            for (int k = 6; k >= (DkkShop.Is(c) ? 4 : 0); k--) // Death Knights has kinds 4 to 6 only (tpov_009d:04dc)
            {
                var at = FightItemScreens.CoinField(c, k);
                if (!Money.Overloaded(c, per[k], sa, out var room))
                {
                    AddCoins(c, at, per[k]);
                    // PoR tests the whole remainder, then adds one coin (0x25450); Curse tests the one coin
                    if (rem[k] > 0 && !Money.Overloaded(c, cotab ? (ushort)1 : rem[k], sa, out _))
                    {
                        AddCoins(c, at, 1);
                        rem[k]--;
                    }
                }
                else
                {
                    if (KrynnRecord.IsKrynn(c) && c.Word(Money.Weight) > Money.CarryLimit(sa))
                        room = 0; // tpov_00b3:006d, tpov_009d:0054: nothing for a member already above the limit
                    AddCoins(c, at, room);
                    rem[k] = unchecked((ushort)(rem[k] + per[k] - room));
                }
            }
        }
        for (int k = 6; k >= 0; k--)
        {
            if (rem[k] == 0)
                continue;
            foreach (var c in party)
            {
                ushort room = unchecked((ushort)(Money.CarryLimit(strengthAllowance(c)) - c.Word(Money.Weight)));
                if (room == 0)
                    continue;
                ushort give = rem[k] > room ? room : rem[k];
                AddCoins(c, FightItemScreens.CoinField(c, k), give);
                rem[k] -= give;
            }
        }
        bool left = false;
        for (int k = 0; k < 7; k++)
        {
            pool[k] = rem[k];
            left |= rem[k] != 0;
        }
        return left;
    }

    /// <summary>
    /// Take's amount maximum. The program caps the input at the pool's low word (0x25B89) and adds the amount to the
    /// coin word and the weight unchecked (0x25711's carry test is weight + amount in 16 bits), so a large amount
    /// wraps both. Original bugs, fixed (user, s48 and s50; shop-format.md "Take"): the pool, at most
    /// 65535 − the character's coin word of that kind and 65535 − its weight, so nothing wraps.
    /// </summary>
    public static ushort TakeMaximum(EclCharacter c, uint pool, int kind)
    {
        uint max = Math.Min(pool, ushort.MaxValue);
        max = Math.Min(max, (uint)(ushort.MaxValue - c.Word(Money.Coins + 2 * kind)));
        max = Math.Min(max, (uint)(ushort.MaxValue - c.Word(Money.Weight)));
        return (ushort)max;
    }

    /// <summary>
    /// Take (0x25711): if <paramref name="amount"/> would overload the character, nothing (a message); else the
    /// amount, limited to what the pool holds of that kind, moves to the character, whose weight grows by it.
    /// The amount is first cut to what neither the coin word nor the weight can wrap with (the s50 fix,
    /// <see cref="TakeMaximum"/>); the overload test then sees it as the program does, before the cut to the pool.
    /// </summary>
    public static bool Take(EclCharacter c, uint[] pool, int kind, ushort amount, int strengthAllowance)
    {
        amount = Math.Min(amount, TakeMaximum(c, ushort.MaxValue, kind));
        if (Money.Overloaded(c, amount, strengthAllowance, out _))
            return false;
        if ((int)pool[kind] < amount)
            amount = (ushort)pool[kind];
        pool[kind] = unchecked(pool[kind] - amount);
        AddCoins(c, FightItemScreens.CoinField(c, kind), amount);
        return true;
    }

    private static void AddCoins(EclCharacter c, int at, ushort n)
    {
        c.SetWord(at, unchecked((ushort)(c.Word(at) + n)));
        c.SetWord(Money.Weight, unchecked((ushort)(c.Word(Money.Weight) + n)));
    }

    private static ushort Word(byte[] r, int o) => (ushort)(r[o] | r[o + 1] << 8);
}

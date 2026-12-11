using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>Money, shop and temple rules (docs/re/shop-format.md).</summary>
public class ShopRulesTests
{
    private const int Allowance = 0; // carrying limit 1500

    private static EclCharacter Char(ushort cp = 0, ushort sp = 0, ushort ep = 0, ushort gp = 0, ushort pp = 0, ushort weight = 0)
    {
        var c = new EclCharacter();
        c.SetWord(Money.Coins, cp);
        c.SetWord(Money.Coins + 2, sp);
        c.SetWord(Money.Coins + 4, ep);
        c.SetWord(Money.Gold, gp);
        c.SetWord(Money.Platinum, pp);
        c.SetWord(Money.Weight, weight);
        return c;
    }

    private static byte[] Item(ushort value, ushort weight = 10, byte count = 0)
    {
        var r = new byte[EclCharacter.ItemRecordSize];
        r[0x3A] = (byte)value; r[0x3B] = (byte)(value >> 8);
        r[0x37] = (byte)weight; r[0x38] = (byte)(weight >> 8);
        r[0x39] = count;
        r[0x35] = 6;
        return r;
    }

    [Theory]
    [InlineData(0, 0, 0, 1, 0, 1)]
    [InlineData(0, 0, 1, 0, 0, 1)]   // 1 ep = 100 cp: (100 + 100) / 200 = 1, rounds half up
    [InlineData(99, 0, 0, 0, 0, 0)]
    [InlineData(0, 10, 0, 0, 0, 1)]
    [InlineData(0, 0, 0, 3, 2, 13)]
    public void Character_gold_rounds_half_up(int cp, int sp, int ep, int gp, int pp, int gold) =>
        Assert.Equal(gold, Money.CharacterGold(Char((ushort)cp, (ushort)sp, (ushort)ep, (ushort)gp, (ushort)pp)));

    [Fact]
    public void Paying_rewrites_the_coins_as_platinum_and_gold()
    {
        var c = Char(cp: 150, sp: 7, gp: 12, pp: 3);  // (150 + 70 + 2400 + 3000 + 100) / 200 = 28
        var pool = new uint[7];
        Assert.Equal(Money.Payer.Character, Money.Pay(c, pool, 10, false));
        Assert.Equal(0, c.Word(Money.Coins));
        Assert.Equal(0, c.Word(Money.Coins + 2));
        Assert.Equal(3, c.Word(Money.Platinum)); // 18 = 3 pp + 3 gp
        Assert.Equal(3, c.Word(Money.Gold));
    }

    [Fact]
    public void Pool_pays_when_the_character_cannot()
    {
        var c = Char(gp: 1);
        var pool = new uint[] { 0, 0, 0, 100, 0, 7, 0 };
        Assert.Equal(Money.Payer.Pool, Money.Pay(c, pool, 50, false));
        Assert.Equal(new uint[] { 0, 0, 0, 0, 10, 7, 0 }, pool);
        Assert.Equal(Money.Payer.None, Money.Pay(c, pool, 51, false));
    }

    /// <summary>START 0x1758 as far as these tests need it: weight and item count.</summary>
    private static void Recalc(EclCharacter c)
    {
        Carrying.RecalculateWeight(c);
        c[ShopRules.ItemCount] = (byte)c.Items.Count;
    }

    [Fact]
    public void Buy_copies_then_pays_and_the_stock_stays()
    {
        var c = Char(pp: 20, weight: 999); // a stale weight word: the copy step recalculates it
        var pool = new uint[7];
        var stock = Item(60);
        Assert.Equal(ShopRules.BuyResult.Bought, ShopRules.Buy(c, pool, stock, Allowance, Recalc));
        Assert.Single(c.Items);
        Assert.NotSame(stock, c.Items[0]);
        Assert.Equal(8, c.Word(Money.Platinum));
        Assert.Equal(0, c.Word(Money.Gold));
        Assert.Equal(1, c[ShopRules.ItemCount]);
        Assert.Equal(30, c.Word(Money.Weight)); // 20 pp + the item's 10, recalculated before the payment (no recalculation after it)
        Assert.Equal(ShopRules.BuyResult.NotEnoughMoney, ShopRules.Buy(c, pool, Item(41), Allowance, Recalc));
        var heavy = Char(pp: 20);
        heavy.SetWord(Money.Coins, 1475); // 1495 coins' weight once recalculated
        Assert.Equal(ShopRules.BuyResult.CannotCarry, ShopRules.Buy(heavy, pool, Item(10, weight: 6), Allowance, Recalc));
        Assert.Equal(20, heavy.Word(Money.Platinum));
        Assert.Equal(1495, heavy.Word(Money.Weight));
    }

    [Theory]
    [InlineData(100, 0, 50)]
    [InlineData(101, 1, 50)]
    [InlineData(40, 10, 10)]   // 10 × 20 / 20
    [InlineData(1, 5, 0)]
    public void Sell_price(int value, int count, int price) =>
        Assert.Equal(price, ShopRules.SellPrice(Item((ushort)value, count: (byte)count)));

    [Fact]
    public void Sell_pays_platinum_and_gold()
    {
        var c = Char();
        var it = Item(46); // 23 gp = 4 pp + 3 gp
        c.Items.Add(it);
        ShopRules.Sell(c, new uint[7], it, Allowance);
        Assert.Empty(c.Items);
        Assert.Equal(4, c.Word(Money.Platinum));
        Assert.Equal(3, c.Word(Money.Gold));
        var ready = Item(1);
        ready[0x34] = 1;
        Assert.Null(ShopRules.SellCheck(ready, false));
        Assert.Equal(false, ShopRules.SellCheck(Item(1), false));
    }

    [Fact]
    public void Identify_costs_200_even_when_known()
    {
        var c = Char(pp: 80); // 400 gold
        var it = Item(10);
        Assert.Equal(ShopRules.IdentifyResult.Identified, ShopRules.Identify(c, new uint[7], it));
        Assert.Equal(0, it[0x35]);
        Assert.Equal(40, c.Word(Money.Platinum));
        Assert.Equal(ShopRules.IdentifyResult.AlreadyIdentified, ShopRules.Identify(c, new uint[7], it));
        Assert.Equal(0, c.Word(Money.Platinum));
        Assert.Equal(ShopRules.IdentifyResult.NotEnoughMoney, ShopRules.Identify(c, new uint[7], it));
    }

    [Theory]
    [InlineData(25, 10)]
    [InlineData(26, 50)]
    [InlineData(70, 100)]
    [InlineData(90, 500)]
    [InlineData(99, 1000)]
    [InlineData(100, 5000)]
    public void Gem_values(int d100, int value) => Assert.Equal(value, ShopRules.GemValue(d100));

    [Fact]
    public void Appraise_keep_or_sell()
    {
        var c = Char();
        c.SetWord(Money.Gems, 2);
        c.SetWord(Money.Jewellery, 1);
        var pool = new uint[7];
        Assert.Equal((ushort)500, ShopRules.Appraise(c, pool, false, _ => 79, (_, _) => false, Allowance));
        Assert.Equal(100, c.Word(Money.Platinum));
        Assert.Equal(1, c.Word(Money.Gems));
        // Keep with no items: the program loses the gem (0x26AFB); fixed (user, s53): it becomes the first item.
        Assert.Equal((ushort)10, ShopRules.Appraise(c, pool, false, _ => 0, (_, can) => can, Allowance));
        Assert.Equal(0, c.Word(Money.Gems));
        Assert.Single(c.Items);
        Assert.Equal(0x65, c.Items[0][0x31]);
        Assert.Equal(100, c.Word(Money.Platinum));
        var rolls = new Queue<int>([94, 123]); // 1d100 = 95 → 2000 + Random(10000)
        Assert.Equal((ushort)2123, ShopRules.Appraise(c, pool, true, _ => rolls.Dequeue(), (_, can) => can, Allowance));
        Assert.Equal(2, c.Items.Count);
        Assert.Equal(70, c.Items[1][0x2E]);
        Assert.Equal(0xD6, c.Items[1][0x31]);
        Assert.Equal(2123, c.Items[1][0x3A] | c.Items[1][0x3B] << 8);
        Assert.Null(ShopRules.Appraise(c, pool, true, _ => 0, (_, _) => true, Allowance));
    }

    /// <summary>SotSB's Appraise (tpov_013c:19f2, read s161): Curse's bands at half the value, and a kept gem or
    /// jewellery is a 0x43-byte record of type 0x2F with word 0x7A / 0x7B.</summary>
    [Theory]
    [InlineData(1, 5)]
    [InlineData(25, 5)]
    [InlineData(26, 25)]
    [InlineData(70, 50)]
    [InlineData(90, 250)]
    [InlineData(99, 500)]
    [InlineData(100, 2500)]
    public void Sotsb_gem_values(int d100, int value) => Assert.Equal(value, ShopRules.GemValue(d100, sotsb: true));

    [Fact]
    public void Sotsb_appraise_halves_the_values_and_keeps_its_own_record()
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        c.SetWord(Money.Gems, 2);
        c.SetWord(Money.Jewellery, 2);
        var pool = new uint[7];
        Assert.Equal((ushort)250, ShopRules.Appraise(c, pool, false, _ => 79, (_, _) => false, Allowance, sotsb: true));
        Assert.Equal(50, c.Word(Money.Platinum)); // sold: value div 5
        Assert.Equal((ushort)5, ShopRules.Appraise(c, pool, false, _ => 0, (_, can) => can, Allowance, sotsb: true));
        var gem = Assert.Single(c.Items);
        Assert.Equal(SotsbItems.RecordSize, gem.Length);
        Assert.Equal(0x2F, gem[0x2E]);
        Assert.Equal(0x7A, gem[0x31]);
        Assert.Equal(5, gem[0x3A] | gem[0x3B] << 8);
        var rolls = new Queue<int>([94, 4999]); // 1d100 = 95 → 1000 + Random(5000)
        Assert.Equal((ushort)5999, ShopRules.Appraise(c, pool, true, _ => rolls.Dequeue(), (_, can) => can, Allowance, sotsb: true));
        Assert.Equal(0x7B, c.Items[1][0x31]);
        rolls = new Queue<int>([0, 449]); // 1d100 = 1 → 50 + Random(450)
        Assert.Equal((ushort)499, ShopRules.Appraise(c, pool, true, _ => rolls.Dequeue(), (_, _) => false, Allowance, sotsb: true));
    }

    [Fact]
    public void Pool_and_share_split_with_remainders_first_come()
    {
        var a = Char(gp: 5, weight: 5);
        var b = Char(gp: 2, weight: 2);
        var npc = Char(gp: 9, weight: 9);
        npc[0x84] = 0x82;
        var party = new List<EclCharacter> { a, b, npc };
        var pool = new uint[7];
        ShopRules.PoolMoney(party, pool);
        Assert.Equal(7u, pool[Money.PoolGold]);
        Assert.Equal(9, npc.Word(Money.Gold));
        Assert.Equal(0, a.Word(Money.Weight));
        bool left = ShopRules.Share(party, pool, _ => Allowance);
        Assert.False(left);
        Assert.Equal(4, a.Word(Money.Gold)); // 7 / 2 = 3 each, the odd coin to the first
        Assert.Equal(3, b.Word(Money.Gold));
        Assert.Equal(9, npc.Word(Money.Gold));
        Assert.All(pool, v => Assert.Equal(0u, v));
    }

    [Theory]
    [InlineData(false, 10, 11, 11)] // PoR (0x25450): the whole remainder (2) would overload the first member
    [InlineData(true, 11, 11, 10)]  // Curse (tpov_00ba:0659): one coin fits, so the first member gets it
    public void Share_remainder_coin_tests_the_whole_remainder_on_por_and_one_coin_on_curse(bool cotab, int a1, int b1, int c1)
    {
        var a = Char(weight: 1489); // after its share of 10: room for one more coin under the limit 1500
        var b = Char();
        var c = Char();
        var party = new List<EclCharacter> { a, b, c };
        var pool = new uint[] { 0, 0, 0, 32, 0, 0, 0 }; // 32 gold: 10 each, remainder 2
        Assert.False(ShopRules.Share(party, pool, _ => Allowance, cotab));
        Assert.Equal(a1, a.Word(Money.Gold));
        Assert.Equal(b1, b.Word(Money.Gold));
        Assert.Equal(c1, c.Word(Money.Gold));
    }

    [Fact]
    public void Share_with_no_eligible_member_halts_like_the_program()
    {
        // n = 0 (only NPCs, 0x84 ≠ 0 / 0xB3): the program's longint division by 0 is run-time error 200 (START 0xBA5D).
        var npc = Char(weight: 9);
        npc[0x84] = 0xB1;
        var party = new List<EclCharacter> { npc };
        var pool = new uint[] { 0, 0, 0, 7, 0, 0, 0 };
        var e = Assert.Throws<ProgramHaltException>(() => ShopRules.Share(party, pool, _ => Allowance));
        Assert.Equal(200, e.Code);
        Assert.Equal(7u, pool[Money.PoolGold]);
        Assert.Equal(9, npc.Word(Money.Weight));
        // An empty pool never divides.
        Assert.False(ShopRules.Share(party, new uint[7], _ => Allowance));
    }

    [Fact]
    public void Share_gives_the_odd_coin_only_when_the_whole_remainder_would_fit()
    {
        // 11 gold over 4 members: share 2, remainder 3. The first member has room for 3 more coins: its share
        // fits, and one more coin would too, but the program tests the whole remainder (3), so it gets no odd coin.
        var a = Char(weight: 1497);
        var b = Char();
        var c = Char();
        var d = Char();
        var party = new List<EclCharacter> { a, b, c, d };
        var pool = new uint[] { 0, 0, 0, 11, 0, 0, 0 };
        ShopRules.Share(party, pool, _ => Allowance);
        Assert.Equal(2, a.Word(Money.Gold));
        Assert.Equal(1499, a.Word(Money.Weight));
        Assert.Equal(3, b.Word(Money.Gold));
        Assert.Equal(3, c.Word(Money.Gold));
        Assert.Equal(3, d.Word(Money.Gold));
        Assert.All(pool, v => Assert.Equal(0u, v));
    }

    [Fact]
    public void Remove_curse_clears_effect_36_or_the_first_cursed_item()
    {
        var c = Char();
        var i1 = Item(1); i1[0x36] = 1;
        var i2 = Item(1); i2[0x36] = 1;
        c.Items.AddRange([i1, i2]);
        c.Effects.Add([36, 0, 0, 255, 0, 0, 0, 0, 0]);
        var said = new List<EffectEvent>();
        TempleRules.RemoveCurse(c, null, (_, e) => said.Add(e));
        Assert.Empty(c.Effects);
        Assert.Equal(1, i1[0x36]);
        // 0x2BF6B's message before the removal, then 0x29558's own (s60).
        Assert.Equal([EffectEvent.SpellEffectRemoved, EffectEvent.SpellCurseLifted], said);
        said.Clear();
        TempleRules.RemoveCurse(c, null, (_, e) => said.Add(e));
        Assert.Equal(0, i1[0x36]);
        Assert.Equal(1, i2[0x36]);
        Assert.Equal([EffectEvent.SpellItemUncursed], said);
        i2[0x36] = 0;
        said.Clear();
        TempleRules.RemoveCurse(c, null, (_, e) => said.Add(e));
        Assert.Empty(said); // nothing cursed: nothing said
    }

    [Fact]
    public void Take_moves_at_most_the_pool()
    {
        var c = Char();
        var pool = new uint[] { 0, 0, 0, 5, 0, 0, 0 };
        Assert.True(ShopRules.Take(c, pool, Money.PoolGold, 9, Allowance));
        Assert.Equal(5, c.Word(Money.Gold));
        Assert.Equal(5, c.Word(Money.Weight));
        Assert.Equal(0u, pool[Money.PoolGold]);
        Assert.False(ShopRules.Take(Char(weight: 1500), pool, Money.PoolGold, 1, Allowance));
    }

    [Fact]
    public void Take_of_nothing_refuses_only_a_member_already_overloaded()
    {
        // 0x25711 tests weight + amount against the limit before anything (0x24CDD), an amount of 0 included.
        var pool = new uint[] { 0, 0, 0, 5, 0, 0, 0 };
        var c = Char();
        Assert.True(ShopRules.Take(c, pool, Money.PoolGold, 0, Allowance));
        Assert.Equal((0, 0, 5u), (c.Word(Money.Gold), c.Word(Money.Weight), pool[Money.PoolGold]));
        Assert.True(ShopRules.Take(Char(weight: 1500), pool, Money.PoolGold, 0, Allowance));  // at the limit: fits
        Assert.False(ShopRules.Take(Char(weight: 1501), pool, Money.PoolGold, 0, Allowance));
        Assert.Equal(5u, pool[Money.PoolGold]);
    }

    // ---- Temple ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Temple_heal_is_capped_and_blocked_by_effect_50()
    {
        var c = Char();
        c[0x32] = 20;
        c[0x11B] = 5;
        TempleRules.Apply(TempleRules.Cure.CureCritical, c, _ => 7); // 3 × 8 + 3 = 27
        Assert.Equal(20, c[0x11B]);
        c[0x11B] = 5;
        c.Effects.Add([50, 0, 0, 255, 0, 0, 0, 0, 0]);
        TempleRules.Apply(TempleRules.Cure.CureLight, c, _ => 7);
        Assert.Equal(5, c[0x11B]);
        Assert.Equal(1000, TempleRules.Price(TempleRules.Cure.Disease));
        Assert.True(TempleRules.Applies(TempleRules.Cure.Disease, c));
        TempleRules.Apply(TempleRules.Cure.Disease, c, _ => 0);
        Assert.Empty(c.Effects);
    }

    /// <summary>
    /// The poison cure with doubled records (shop-format.md "Temple", original bug fixed s51): the program's handler 22
    /// kills on a second 55 and writes the lock 0, so a second 15 re-adds itself and takes a hit point. The engine
    /// removes every 55, 22 and 15 under the lock: nothing harmed, nothing left.
    /// </summary>
    [Fact]
    public void Poison_cure_removes_every_record_and_never_harms()
    {
        var rng = new TurboPascalRandom(7);
        var fx = new EffectHandlers(rng.Next);
        foreach (var ids in new[] { new byte[] { 55, 22, 15, 15 }, [55, 55, 22], [55, 55, 22, 22, 15, 15, 15, 33] })
        {
            var c = Char();
            c[0x32] = 20;
            c[0x11B] = 11;
            c[0x10D] = 1;
            fx.List = () => [c];
            foreach (var id in ids)
                EffectHandlers.AddEffect(c, id, 10, 0, onRemove: true);
            Assert.True(TempleRules.Applies(TempleRules.Cure.Poison, c));
            TempleRules.Apply(TempleRules.Cure.Poison, c, _ => 0, fx);
            Assert.Equal(11, c[0x11B]);
            Assert.Equal(0, c[0x10C]);
            Assert.Equal(ids.Contains((byte)33) ? [33] : Array.Empty<byte>(), c.Effects.Select(e => e[0]));
            Assert.Equal(0, fx.Cells.Lock);
            // Without the engine the records go the same way.
            var d = Char();
            foreach (var id in ids)
                EffectHandlers.AddEffect(d, id, 10, 0, onRemove: true);
            TempleRules.Apply(TempleRules.Cure.Poison, d, _ => 0);
            Assert.Equal(ids.Contains((byte)33) ? [33] : Array.Empty<byte>(), d.Effects.Select(e => e[0]));
        }
    }

    /// <summary>The loot menu's extended keys (user s51): Del / Shift-F1 / Shift-F3 = Share / Take / View as the
    /// program's loop compares them; F10 = Detect only with Detect on the line; others nothing.</summary>
    [Theory]
    [InlineData(0x53, false, "Share")]
    [InlineData(0x54, false, "Take")]
    [InlineData(0x56, true, "View")]
    [InlineData(0x44, true, "Detect")]
    [InlineData(0x44, false, null)]
    [InlineData(0x50, true, null)]   // Down = P: the program tests the extended cell there
    [InlineData(0x3B, true, null)]
    public void Loot_extended_keys(int scan, bool detectOnLine, string? word) =>
        Assert.Equal(word, LootRules.ExtendedKey((byte)scan, detectOnLine));

    /// <summary>The hall's tables with DS:408E as the program's (3 → −2, 4–6 → −1, 7–14 → 0, 15 → +1, 16+ → +2).</summary>
    private static TrainingTables ConTables()
    {
        var ds = new byte[0x5000];
        for (int con = 0; con <= 25; con++)
            ds[0x408E + con] = unchecked((byte)(sbyte)(con switch { <= 3 => -2, <= 6 => -1, <= 14 => 0, 15 => 1, _ => 2 }));
        return new TrainingTables
        {
            Data = ds,
            Levels = new LevelStatsTables
            {
                Data = ds, Thac0 = 0, ClericSlots = 0, MageSlots = 0, SpellTable = 0, Saves = 0, ThiefBase = 0,
                ThiefRace = 0, ThiefDex = 0,
            },
        };
    }

    /// <summary>
    /// Raise dead's max HP, the original bug fixed (user s61, not an option): the hall's Constitution bonus for the
    /// old Con minus that for the new Con, per level (lane C's worked cases, level 5); the program's d div s is gone.
    /// </summary>
    [Theory]
    [InlineData(2, 15, 5)]  // fighter 15 → 14: +1 → 0 (program: 5)
    [InlineData(2, 16, 5)]  // fighter 16 → 15: +2 → +1 (program: 2)
    [InlineData(2, 17, 5)]  // fighter 17 → 16: +3 → +2 (program: 1)
    [InlineData(2, 18, 5)]  // fighter 18 → 17: +4 → +3 (program: 1)
    [InlineData(5, 15, 5)]  // magic-user 15 → 14 (program: 1)
    [InlineData(5, 16, 5)]  // magic-user 16 → 15 (program: 2)
    [InlineData(5, 17, 0)]  // magic-user 17 → 16: +2 both
    [InlineData(5, 14, 0)]  // any 14 → 13
    [InlineData(5, 7, 5)]   // 7 → 6: 0 → −1 (program: skipped below Con 14)
    [InlineData(5, 0, 0)]   // Con 0 stays 0
    public void Raise_dead_takes_off_the_halls_con_bonus_per_level(int cls, int con, int loss)
    {
        var c = Char();
        c[0x10C] = 6;
        c[0x14] = (byte)con;
        c[0x2F] = (byte)cls; // the class byte: 2 = fighter (its extra +1s above 16 and 17)
        c[0x32] = 60;
        c[0xB1] = 30;
        c[0x96 + cls] = 5;
        Assert.True(TempleRules.Applies(TempleRules.Cure.RaiseDead, c));
        TempleRules.Apply(TempleRules.Cure.RaiseDead, c, _ => 0, tables: ConTables());
        Assert.Equal(0, c[0x10C]);
        Assert.Equal(1, c[0x10D]);
        Assert.Equal(1, c[0x11B]);
        Assert.Equal(Math.Max(0, con - 1), c[0x14]);
        Assert.Equal(60 - loss, c[0x32]);
    }

    [Fact]
    public void Raise_dead_divides_by_the_classes_and_keeps_max_hp_at_least_1()
    {
        var c = Char();
        c[0x10C] = 6;
        c[0x14] = 16;          // 16 → 15: 1 a level
        c[0x2F] = 9;           // a multi-class byte (no fighter extras)
        c[0x96 + 2] = 6;       // fighter 6
        c[0x96 + 5] = 4;       // magic-user 4: (6 + 4) div 2 = 5
        c[0x32] = 40;
        TempleRules.Apply(TempleRules.Cure.RaiseDead, c, _ => 0, tables: ConTables());
        Assert.Equal(35, c[0x32]);

        var d = Char();
        d[0x10C] = 6;
        d[0x14] = 16;
        d[0x96 + 5] = 9;       // 9 points lost from a max of 3
        d[0x32] = 3;
        TempleRules.Apply(TempleRules.Cure.RaiseDead, d, _ => 0, tables: ConTables());
        Assert.Equal(1, d[0x32]);

        var e = Char();        // no tables (no program data): max HP left as it is
        e[0x10C] = 6;
        e[0x14] = 16;
        e[0x96 + 5] = 9;
        e[0x32] = 30;
        TempleRules.Apply(TempleRules.Cure.RaiseDead, e, _ => 0);
        Assert.Equal(30, e[0x32]);
    }
}

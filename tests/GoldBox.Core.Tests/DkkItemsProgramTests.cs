using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' Items page, View, coins, loot and the step after a fight against the program under unicorn:
/// tools/scripts/dkk_items_oracle.py, private fixture tests/fixtures-private/dkk/program-v1.10/items.json. The item types and
/// the spell table are the player's own files (GOLDBOX_DKK_DIR).
/// </summary>
public class DkkItemsProgramTests
{
    private static readonly string? FixturePath = Find();
    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => DkkFight.Kit(DkkData.Open())!);

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "items.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/dkk/program-v1.10/items.json";
        }
    }

    public sealed class OracleDataFactAttribute : FactAttribute
    {
        public OracleDataFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/dkk/program-v1.10/items.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private const int Program = 0xD8, Caster = 0xDC;

    private static EclCharacter Make(JsonElement hex, JsonElement? items = null, JsonElement? caster = null, JsonElement? effects = null)
    {
        var bytes = new byte[Program + Caster];
        Convert.FromHexString(hex.GetString()!).CopyTo(bytes, 0);
        if (caster is { } b)
            Convert.FromHexString(b.GetString()!).CopyTo(bytes, Program);
        var c = new EclCharacter(bytes, bytes.Length, CreatureLayout.Dkk);
        if (items is { } l)
            c.Items.AddRange(Bytes(l));
        if (effects is { } f)
            c.Effects.AddRange(f.EnumerateArray().Select(x => new byte[] { x.GetByte(), 0, 0, 0, 0, 0, 0, 0, 0 }));
        return c;
    }

    private static EclCharacter Full(JsonElement c) => Make(c.GetProperty("record"), c.GetProperty("items"));
    private static IEnumerable<byte[]> Bytes(JsonElement l) => l.EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!));
    private static uint[] Pool(JsonElement e) => [0, 0, 0, 0, .. e.EnumerateArray().Select(x => x.GetUInt32())];
    private static int Int(JsonElement c, string name) => c.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement c, string name) => [.. c.GetProperty(name).EnumerateArray().Select(x => x.GetInt32())];

    private static void Each(string list, int count, Func<JsonElement, IEnumerable<string>> run)
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Root.Value.GetProperty(list).EnumerateArray())
        {
            fails.AddRange(run(c).Select(x => $"{list} {n}: {x}"));
            n++;
        }
        Assert.Equal(count, n);
        Assert.True(fails.Count == 0, $"{fails.Count}:\n" + string.Join("\n", fails.Take(20)));
    }

    /// <summary>The record's program bytes but the far pointers (effects, items, the readied items, next, fight, caster part).</summary>
    private static IEnumerable<string> Record(JsonElement want, EclCharacter c)
    {
        var w = Convert.FromHexString(want.GetString()!);
        for (int i = 0; i < Program; i++)
            if (w[i] != c.Record[i] && i is not (>= 0x3A and < 0x3E or >= 0x7D and < 0xB5 or >= 0xB9 and < 0xC6))
                yield return $"record {i:X2}: {c.Record[i]:X2} want {w[i]:X2}";
    }

    /// <summary>The items without the name cache and the next pointer.</summary>
    private static IEnumerable<string> Items(JsonElement want, IEnumerable<byte[]> got)
    {
        string a = string.Join(' ', Bytes(want).Select(x => Convert.ToHexString(x, 0x2E, 0x11)));
        string b = string.Join(' ', got.Select(x => Convert.ToHexString(x, 0x2E, 0x11)));
        if (a != b)
            yield return $"items [{b}] want [{a}]";
    }

    private static IEnumerable<string> Same(string what, IEnumerable<string> got, IEnumerable<string> want)
    {
        string a = string.Join("; ", got), b = string.Join("; ", want);
        if (a != b)
            yield return $"{what} [{a}] want [{b}]";
    }

    private static IEnumerable<string> Same<T>(string what, T got, T want)
    {
        if (!Equals(got, want))
            yield return $"{what} {got} want {want}";
    }

    private static IEnumerable<string> Log(JsonElement c, string? prefix = null) =>
        c.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).Where(x => prefix is null || x.StartsWith(prefix, StringComparison.Ordinal));

    private static IEnumerable<string> After(JsonElement c, EclCharacter m) =>
        Record(c.GetProperty("after"), m).Concat(Items(c.GetProperty("items_after"), m.Items));

    private sealed class Calls(List<string> log, List<byte[]> items) : ICokItemsCalls
    {
        public void ItemEffect(EclCharacter c, byte[] item, byte id, bool removed) =>
            log.Add($"effect {id} {items.IndexOf(item)} {(removed ? 1 : 0)}");
        public void Strength(EclCharacter c) => log.Add("recalc 0");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"remove {id} 0");
    }

    /// <summary>Ready <c>tpov_0092:1717</c> and its item handler <c>:15f2</c>.</summary>
    [OracleDataFact]
    public void Ready_matches_tpov_0092_1717() => Each("ready", 728, c =>
    {
        var m = Full(c);
        var items = m.Items.ToList();
        var worn = Ints(c, "equipment").Select(i => i >= 0 ? items[i] : null).ToArray();
        var log = new List<string>();
        var calls = new Calls(log, items);
        var r = CokItems.Ready(m, items[Int(c, "pick")], worn, (t, k) => Kit.Value.Items[t, k], (byte)Int(c, "mode"),
            (readied, it) => CokItems.Handler(m, readied, it, calls));
        if (r.Message == CokItems.Message.AlreadyUsing)
            log.Insert(0, $"name {items.IndexOf(r.InTheWay!)}");
        if (r.Message != CokItems.Message.None)
            log.Add("box " + r.Message switch
            {
                CokItems.Message.Cursed => "It's Cursed", CokItems.Message.WrongClass => "Wrong Class",
                CokItems.Message.AlreadyUsing => "already using", CokItems.Message.HandsFull => "Your hands are full!",
                CokItems.Message.WrongOrder => "Wrong Magical Order", CokItems.Message.KenderOnly => "Usable Only By Kender",
                _ => "Thief Level Too Low",
            });
        return Same("log", log, Log(c)).Concat(After(c, m));
    });

    /// <summary>Use <c>tpov_0092:1dd7</c> in and out of a fight: the spell, who can read, what is spent.</summary>
    [OracleDataFact]
    public void Use_matches_tpov_0092_1dd7() => Each("use", 500, c =>
    {
        var m = Full(c);
        var items = m.Items.ToList();
        var item = items[Int(c, "pick")];
        ushort Roll(ushort _) => (ushort)(Int(c, "roll") - 1);
        var log = new List<string>();
        var spells = new FightSpells(Kit.Value.Spells, new EffectHandlers(Roll) { Cotab = true, Cok = true, Dkk = true }, Roll)
        {
            Cotab = true,
            ItemUsed = (_, i) => log.AddRange(["say uses an item", $"name {items.IndexOf(i)}"]),
            ScrollFailed = _ => log.Add("say oops!"),
        };
        bool Cast(int spell, bool ai)
        {
            log.Add($"cast {spell} {(ai ? 1 : 0)}");
            return Int(c, "castdone") != 0;
        }
        bool scroll = FightSpells.IsScroll(Kit.Value.Items, item), done;
        if (Int(c, "mode") == 5)
        {
            var fight = new Fight(new EclMemory(profile: EclProfiles.Dkk110), new EncounterState(), Kit.Value.Items, Roll, new EndActionsController(),
                new GridGeometry()) { Program = FightProgram.Cotab, Spells = spells };
            if (scroll)
                log.Add("scrollspell");
            var record = fight.Record(m);
            record[CombatRecord.Movement] = 1;
            done = spells.UseItemNow(fight, m, item, Int(c, "scroll"), cast: Cast);
            if (record[CombatRecord.Movement] == 0)
                log.Add("end");
        }
        else
        {
            done = new CampCast(spells, new EclParty { Members = { m }, CurrentIndex = 0 }).UseItem(Kit.Value.Items, item, () =>
            {
                log.Add("scrollspell");
                return Int(c, "scroll");
            }, spells.ItemUsed, new CampCast.Hooks(), spells.ScrollFailed, s => Cast(s, m[CreatureField.AutoCombat] != 0));
        }
        return Same("log", log, Log(c).Where(x => !x.StartsWith("dice", StringComparison.Ordinal))).Concat(Same("done", done ? 1 : 0, Int(c, "done")))
            .Concat(After(c, m));
    });

    private sealed class Script(bool yes, List<string> log) : IItemScreenChooser
    {
        public ViewEntry ChooseView(EclCharacter c, IReadOnlyList<ViewEntry> entries) => ViewEntry.Exit;
        public ItemChoice ChooseItem(EclCharacter c, IReadOnlyList<ItemsEntry> entries, IReadOnlyList<byte[]> items) => new(ItemsEntry.Exit, null);
        public bool ConfirmLoseScroll(EclCharacter c, byte[] scroll)
        {
            log.Add("yesno " + (yes ? 'Y' : 'N'));
            return yes;
        }
        public void Notice(ItemNotice notice, EclCharacter c, byte[]? item) => log.Add("box " + (notice == ItemNotice.MustBeUnreadied ? "Must be unreadied" : notice.ToString()));
    }

    /// <summary>What must hold before an item is traded, dropped or sold: <c>tpov_0092:0efb</c>.</summary>
    [OracleDataFact]
    public void Letting_an_item_go_matches_tpov_0092_0efb() => Each("letgo", 200, c =>
    {
        var m = Full(c);
        var log = new List<string>();
        bool ok = new FightItemScreens(new Script(c.GetProperty("answer").GetString() == "Y", log)).CanLetGo(Kit.Value.Items, m, m.Items[0]);
        return Same("log", log, Log(c)).Concat(Same("ok", ok ? 1 : 0, Int(c, "ok")));
    });

    [OracleFact]
    public void Halve_matches_tpov_0092_1aff() => Each("halve", 200, c =>
    {
        var m = Full(c);
        bool ok = FightItemScreens.Halve(m, m.Items[Int(c, "pick")]);
        return Same("log", ok ? [] : ["box Can't halve that"], Log(c)).Concat(After(c, m));
    });

    [OracleFact]
    public void Join_matches_tpov_0092_1be6() => Each("join", 200, c =>
    {
        var m = Full(c);
        FightItemScreens.Join(m, m.Items[Int(c, "pick")]);
        return After(c, m);
    });

    /// <summary>The item trade <c>tpov_0092:1a28</c> with its carry test <c>:2a0a</c>.</summary>
    [OracleFact]
    public void Item_trade_matches_tpov_0092_1a28() => Each("trade", 200, c =>
    {
        var members = c.GetProperty("members").EnumerateArray().Select(Full).ToList();
        var after = c.GetProperty("after").EnumerateArray().ToList();
        var log = new List<string>();
        int to = Int(c, "to");
        if (to >= 0 && !TradeRules.GiveItem(members[0], members[to], members[0].Items[Int(c, "pick")], Carrying.StrengthAllowance,
            x => log.Add($"stat {members.IndexOf(x)}")))
            log.Add("box Overloaded");
        return Same("log", log, Log(c)).Concat(members.SelectMany((m, i) => Record(after[i][0], m).Concat(Items(after[i][1], m.Items)).Select(x => $"member {i} {x}")));
    });

    /// <summary>View's Heal: when it is offered (<c>tpov_0092:2e95</c>) and what it does (<c>:2f47</c>).</summary>
    [OracleFact]
    public void Lay_on_hands_matches_tpov_0092_2f47() => Each("heal", 150, c =>
    {
        var members = c.GetProperty("records").EnumerateArray().Select(r => Make(r, effects: c.GetProperty("effects"))).ToList();
        var after = c.GetProperty("after").EnumerateArray().ToList();
        var effects = c.GetProperty("effects_after").EnumerateArray().ToList();
        bool shown = FightItemScreens.HealShownDkk(members[0], (byte)Int(c, "mode"));
        var log = new List<string>();
        bool wraps = false; // original bug: the sum of hit points is a byte (original-bugs.md); ours is not
        if (Int(c, "to") is >= 0 and var to)
        {
            wraps = members[to].Hp + 2 * members[0][CreatureField.Levels + 3] > 255;
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, Dkk = true, InCombat = Int(c, "mode") == 5 };
            log.Add("box NAME " + (FightItemScreens.LayOnHandsDkk(fx, members[0], members[to]) ? "feels better" : "is unaffected"));
        }
        return Same("shown", shown ? 1 : 0, Int(c, "shown")).Concat(Same("log", log, Log(c)))
            .Concat(members.SelectMany((m, i) => Record(after[i], m).Where(x => !wraps || !x.StartsWith("record D6", StringComparison.Ordinal)).Concat(Same("effects", m.Effects.Select(e => Convert.ToHexString(e, 0, 5)),
                Bytes(effects[i]).Select(e => Convert.ToHexString(e, 0, 5)))).Select(x => $"member {i} {x}")));
    });

    private static byte Context(JsonElement c) => Int(c, "mode") is var m && m == 7 ? FightItemScreens.SotsbDepositMode : (byte)m;

    /// <summary>View's entries <c>tpov_0092:0c66</c>. Its Cure (6) does nothing in the program and is not offered.</summary>
    [OracleFact]
    public void View_entries_match_tpov_0092_0c66() => Each("view", 200, c =>
    {
        var m = Make(c.GetProperty("record"), c.GetProperty("items"), c.GetProperty("caster"), c.GetProperty("effects"));
        bool vault = Int(c, "mode") == 7;
        var got = FightItemScreens.ViewEntriesCok(m, Context(c)).Select(e => e switch
        {
            ViewEntry.Items => 0, ViewEntry.Spells => 1, ViewEntry.Trade => 2, ViewEntry.Drop => vault ? 3 : 4, ViewEntry.Heal => 5,
            ViewEntry.Cure => 6, _ => 7,
        });
        return Same("entries", got.Select(x => $"{x}"), Ints(c, "entries").Where(x => x != 6).Select(x => $"{x}"));
    });

    /// <summary>The Items page's entries <c>tpov_0092:0ffa</c>.</summary>
    [OracleFact]
    public void Items_entries_match_tpov_0092_0ffa() => Each("page", 200, c =>
    {
        var m = Full(c);
        var memory = new EclMemory(profile: EclProfiles.Dkk110);
        memory.WriteByteAt(FightItemScreens.CotabNoMagicCell, (byte)Int(c, "nouse"));
        var record = new CombatRecord();
        record[CombatRecord.ItemUseAllowed] = (byte)Int(c, "use");
        bool vault = Int(c, "mode") == 7;
        var got = FightItemScreens.ItemsEntriesCotab(m, Context(c), record, memory).Select(e => e switch
        {
            ItemsEntry.Ready => 0, ItemsEntry.Use => 1, ItemsEntry.Trade => 2, ItemsEntry.Drop => vault ? 3 : 4, ItemsEntry.Halve => 5,
            ItemsEntry.Join => 6, ItemsEntry.Sell => 7, ItemsEntry.Id => 8, _ => 9,
        });
        return Same("entries", got.Select(x => $"{x}"), Ints(c, "entries").Select(x => $"{x}"));
    });

    // ---- coins

    private static IEnumerable<string> Coins(JsonElement c, Func<List<EclCharacter>, uint[], int, ushort, bool> run)
    {
        var members = c.GetProperty("records").EnumerateArray().Select(r => Make(r)).ToList();
        var pool = Pool(c.GetProperty("pool"));
        var after = c.GetProperty("after").EnumerateArray().ToList();
        int kind = Int(c, "kind");
        bool moved = run(members, pool, kind, (ushort)Int(c, "amount"));
        return Same("log", moved ? [] : ["box Overloaded"], Log(c, "box"))
            .Concat(Same("pool", string.Join(',', pool), string.Join(',', Pool(c.GetProperty("pool_after")))))
            .Concat(members.SelectMany((m, i) => Record(after[i], m).Select(x => $"member {i} {x}")));
    }

    private static bool Give(List<EclCharacter> m, uint[] pool, int kind, ushort amount) =>
        TradeRules.GiveCoins(m[0], m[1], kind, Math.Min(amount, FightItemScreens.Coins(m[0], kind)), Carrying.StrengthAllowance(m[1]));

    private static bool Drop(JsonElement c, List<EclCharacter> m, uint[] pool, int kind, ushort amount)
    {
        FightItemScreens.DropCoins(m[0], kind, Math.Min(amount, FightItemScreens.Coins(m[0], kind)), Context(c), pool);
        return true;
    }

    [OracleFact]
    public void Coins_given_match_tpov_009d_0306() => Each("give", 150, c => Coins(c, Give));

    /// <summary>One pass of the money trade <c>tpov_0092:23a0</c>: the member, the coin row, the amount.</summary>
    [OracleFact]
    public void Money_trade_matches_tpov_0092_23a0() => Each("trademoney", 150, c =>
        Same("kind", FightItemScreens.KindsHeld(Make(c.GetProperty("records")[0]))[Int(c, "row")], Int(c, "kind")).Concat(Coins(c, Give)));

    [OracleFact]
    public void Coins_dropped_match_tpov_009d_0891() => Each("dropcoins", 150, c => Coins(c, (m, p, k, a) => Drop(c, m, p, k, a)));

    [OracleFact]
    public void Money_dropped_matches_tpov_0092_26d0() => Each("dropmoney", 147, c =>
        Same("kind", FightItemScreens.KindsHeld(Make(c.GetProperty("records")[0]))[Int(c, "row")], Int(c, "kind"))
            .Concat(Coins(c, (m, p, k, a) => Drop(c, m, p, k, a))));

    [OracleFact]
    public void Coins_taken_match_tpov_009d_0912() => Each("takecoins", 150, c => Coins(c, (m, p, k, a) =>
        CokShop.Take(m[0], p, k, a, Carrying.StrengthAllowance(m[0]), asProgram: true)));

    /// <summary>
    /// The Take loop <c>tpov_009d:0ac4</c> with its row parser <c>:09e4</c>: the kinds that have money (the program lists them last
    /// kind first; the order is the shell's), the amount's limit, and the list again until the pool is empty. The program's limit is the
    /// pool's low word and lets the coin word and the weight wrap; <see cref="CokShop.TakeMaximum"/> is that limit where neither happens.
    /// </summary>
    [OracleFact]
    public void Take_loop_matches_tpov_009d_0ac4() => Each("take", 150, c =>
    {
        var m = Make(c.GetProperty("record"));
        var pool = Pool(c.GetProperty("pool"));
        var log = new Queue<string>(Log(c));
        var amounts = Ints(c, "amounts");
        var rows = c.GetProperty("rows").EnumerateArray().Select(r => r.EnumerateArray().Select(x => x.GetString()!).ToArray()).ToList();
        var fails = new List<string>();
        for (int n = 0; n < rows.Count; n++)
        {
            var kinds = Enumerable.Range(0, 7).Where(k => pool[k] > 0).ToList(); // Trading.Take
            fails.AddRange(Same($"list {n}", kinds.Select(k => $"{Coin(k)} {pool[k]}").Reverse(), rows[n]));
            if (n == amounts.Length)
                return fails.Concat(End()); // the oracle leaves here
            int kind = "SGJ".IndexOf(rows[n][n == 0 ? Int(c, "first") : 0][0]) + 4;
            ushort low = (ushort)pool[kind];
            fails.AddRange(Same("limit", $"max {low}", log.Dequeue()));
            if (pool[kind] == low && FightItemScreens.Coins(m, kind) + low <= 65535 && m.Word(CreatureField.Encumbrance) + low <= 65535)
                fails.AddRange(Same("our limit", CokShop.TakeMaximum(m, pool[kind], kind), low));
            bool taken = CokShop.Take(m, pool, kind, (ushort)Math.Min(amounts[n], low), Carrying.StrengthAllowance(m), asProgram: true);
            fails.AddRange(Same("taken", taken, !(log.TryPeek(out var next) && next == "box Overloaded")));
            if (!taken)
                log.TryDequeue(out _);
        }
        return fails.Concat(Same("pool", pool.All(p => p == 0), true)).Concat(End());

        IEnumerable<string> End() => Same("pool after", string.Join(',', pool), string.Join(',', Pool(c.GetProperty("pool_after"))))
            .Concat(Record(c.GetProperty("after"), m));

        static string Coin(int k) => k switch { 4 => "Steel", 5 => "Gems", 6 => "Jewelry", _ => $"kind {k}" };
    });

    // ---- loot

    [OracleFact]
    public void Items_taken_match_tpov_003b_0ce8() => Each("takeitems", 200, c =>
    {
        var m = Full(c);
        var treasure = Bytes(c.GetProperty("treasure")).ToList();
        var log = new List<string>();
        foreach (var item in Ints(c, "picks").Select(i => treasure[i]).ToList())
        {
            if (CokShop.GiveCopy(m, item, it => CokShop.CanCarry(m, it, recalc: null), () => { }))
                treasure.Remove(item);
            else
                log.Add("box Overloaded");
        }
        return Same("log", log, Log(c)).Concat(After(c, m)).Concat(Items(c.GetProperty("treasure_after"), treasure));
    });

    /// <summary>The loot menu <c>tpov_003b:0eed</c>: its entries and the spell Detect casts.</summary>
    [OracleFact]
    public void Loot_entries_match_tpov_003b_0eed() => Each("loot", 200, c =>
    {
        var m = Make(c.GetProperty("record"), caster: c.GetProperty("caster"));
        bool items = Int(c, "treasure") > 0, money = Pool(c.GetProperty("pool")).Any(v => v != 0);
        int spell = LootRules.DetectSpell(m, items);
        int[] want = [0, .. items || money ? [1] : Array.Empty<int>(), 2, .. money ? [3] : Array.Empty<int>(), .. spell != 0 ? [4] : Array.Empty<int>(), 5];
        return Same("cast", spell, Int(c, "cast")).Concat(Same("entries", want.Select(x => $"{x}"), Ints(c, "entries").Select(x => $"{x}")));
    });

    /// <summary>The whole step <c>tpov_003b:1318</c>: the results <c>:0506</c>, the removal <c>:11bc</c>, the summary and the end.</summary>
    [OracleFact]
    public void Step_after_a_fight_matches_tpov_003b_1318()
    {
        Assert.Equal(AfterCombat.DkkEndedEffects.Select(x => (int)x), Ints(Root.Value, "ended"));
        var training = DkkTownProgramTests.Training();
        var area = Root.Value.GetProperty("area");
        Each("after", 300, c =>
        {
            var items = c.GetProperty("items").EnumerateArray().ToList();
            var all = c.GetProperty("records").EnumerateArray().Select((r, i) => Make(r, items[i])).ToList();
            var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(all);
            var state = new EncounterState { Duel = Int(c, "duel") != 0 };
            foreach (var (x, i) in Ints(c, "notparty").Select((x, i) => (x, i)))
                if (x == 1)
                    state.NotParty.Add(all[i]);
            state.TreasureItems.AddRange(Bytes(c.GetProperty("treasure")));
            Pool(c.GetProperty("pool")).CopyTo(state.Money, 0);
            ushort Cell(string word) => (ushort)(0x6B00 + Int(area, word));
            foreach (var word in new[] { "83E", "840", "85E", "860", "862" })
                EncounterHost.WriteCell(memory, Cell(word), 9);
            EncounterHost.WriteCell(memory, Cell("854"), (ushort)Int(c, "mirror"));
            EncounterHost.WriteCell(memory, Cell("852"), (ushort)Int(c, "noitems"));
            EncounterHost.WriteCell(memory, Cell("858"), (ushort)Int(c, "size"));
            memory.WriteByteAt(AfterCombat.SotsbNoExperienceCell, (byte)Int(c, "noexp"));
            List<string> removed = [];
            List<int> recalculated = [];
            var step = new AfterCombat(memory, state, _ => 0, [])
            {
                EndMindEffects = false, // ours: before the program's test
                RemoveEffect = (_, id) => removed.Add($"remove {id} 0"),
                Recalculate = m => recalculated.Add(all.IndexOf(m)),
                CanTrain = m => DkkTempleSpells.SetCanTrain(m, training),
            };
            var o = step.Run();
            bool loot = false;
            if (!o.PartyDefeated || state.Duel)
            {
                o = step.DkkSummary(o);
                loot = state.TreasureItems.Count > 0 || state.Money.Any(v => v != 0);
            }
            step.Finish(o);
            var left = memory.Party.Members;
            var after = c.GetProperty("after").EnumerateArray().ToList();
            return Same("left", left.Select(m => $"{all.IndexOf(m)}"), Ints(c, "left").Select(x => $"{x}"))
                .Concat(Same("current", left.Count == 0 ? -1 : all.IndexOf(memory.Party.Current!), Int(c, "current")))
                .Concat(Same("effects", removed, c.GetProperty("removed").EnumerateArray().Select(x => x.GetString()!)))
                .Concat(Same("recalculated", recalculated.Select(x => $"{x}"), Ints(c, "recalculated").Select(x => $"{x}")))
                .Concat(Same("defeated", o.PartyDefeated ? 1 : 0, Int(c, "leave")))
                .Concat(Same("found", step.CokHostileFound ? 1 : 0, Int(c, "found")))
                .Concat(Same("loot menu", loot, Ints(c, "loot").Length > 0))
                .Concat(Same("mode", (int)memory.GameMode, Int(c, "mode_after")))
                // hired members' share: the program's step has none, the pool stays whole (records with $3E = B3 among the cases)
                .Concat(Same("shares", FightRules.NpcTreasureShare(left, state.Money).Count, 0))
                .Concat(o.PartyDefeated && !state.Duel ? [] : Same("treasure", state.TreasureItems.Count, Int(c, "treasure_after")))
                .Concat(Same("pool", string.Join(',', state.Money.Take(7)), string.Join(',', Pool(c.GetProperty("pool_after")))))
                .Concat(c.GetProperty("cells").EnumerateObject().SelectMany(p =>
                    Same($"cell {p.Name}", (int)EncounterHost.ReadCell(memory, Cell(p.Name)), p.Value.GetInt32())))
                .Concat(Same("$4CF5", (int)memory.ReadByteAt(0x4CF5), Ints(c, "globals")[0]))
                .Concat(Same("$4CF8", (int)memory.ReadByteAt(0x4CF8), Ints(c, "globals")[1]))
                .Concat(left.Count == after.Count
                    ? left.SelectMany((m, i) => Record(after[i][0], m).Concat(Items(after[i][1], m.Items)).Select(x => $"member {all.IndexOf(m)} {x}"))
                    : []);
        });
    }
}

using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's temple (unit <c>tpov_0042</c>) and shop (<c>tpov_0048</c>) against the program itself
/// (docs/re/cotab-shops.md): the private fixture <c>cotab/venue-oracle.json</c> (<c>tools/scripts/cotab_venue_oracle.py</c>)
/// runs the ten heal entries with their questions, the effect handlers, the heal, Remove Curse and the money routines
/// for real, Buy with its list and copy step, the heal list's dispatch and the shop / temple loops on the program's own
/// stack. <see cref="CotabVenues"/> (with <see cref="CotabVenues.AsProgram"/> for the fixed bugs) must leave the same
/// record, items, effects, pool, lock and RandSeed, and make the same calls.
/// </summary>
public class CotabVenueProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "venue-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/venue-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private const int Rec = 0x1A6;

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    private static IEnumerable<JsonElement> Of(string kind) => Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind);

    private static bool PointerByte(int i) => i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x189 and < 0x191;

    private static string Item(byte[] b) => Convert.ToHexString(b, 0, 0x2A) + Convert.ToHexString(b, 0x2E, b.Length - 0x2E);

    private static EclCharacter Load(JsonElement c, bool effects = true)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), Rec, CreatureLayout.Cotab);
        if (effects && c.TryGetProperty("effects", out var es))
            foreach (var e in es.EnumerateArray())
            {
                var r = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
                x.Effects.Add(r);
            }
        if (c.TryGetProperty("items", out var its))
            foreach (var it in its.EnumerateArray())
                x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    private static uint[] Pool(JsonElement c) =>
        c.TryGetProperty("pool", out var p) ? p.EnumerateArray().Select(v => v.GetUInt32()).ToArray() : new uint[7];

    /// <summary>The oracle's trapped calls as Core makes them (<see cref="ICotabTempleCalls"/>), logged the same way.</summary>
    private sealed class Calls(Queue<char> answers) : ICotabTempleCalls
    {
        public readonly List<string> Log = [];
        public void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause) =>
            Log.Add($"message {row} {(pause ? 1 : 0)}");
        public bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure)
        {
            char a = answers.Count > 0 ? answers.Dequeue() : 'N';
            Log.Add($"yesno {a}");
            return a == 'Y';
        }
        public void ClearBox() => Log.Add("clear");
        public void PriceText(CotabVenues.Cure cure, ushort price) => Log.Add("root5178");
        public void NoMoney() => Log.Add("row24");
        public void SpellMessage(EclCharacter c, EffectEvent e) => Log.Add("effectMessage");
    }

    private static string OracleLog(JsonElement log, params string[] kinds) => string.Join(" | ", log.EnumerateArray()
        .Where(e => kinds.Contains(e[0].GetString()))
        .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()))));

    private static void CompareState(List<string> fails, string what, EclCharacter c, byte[] before, uint[] pool, JsonElement o,
        TurboPascalRandom? rng = null, EffectHandlers? fx = null)
    {
        var want = Convert.FromHexString(o.GetProperty("record").GetString()!);
        var diffs = Enumerable.Range(0, Rec).Where(b => !PointerByte(b) && want[b] != c.Record[b])
            .Select(b => $"+{b:X2} {c.Record[b]} vs {want[b]} (was {before[b]})").ToList();
        if (diffs.Count > 0)
            fails.Add($"{what}: {string.Join(", ", diffs.Take(6))}");
        string got = string.Join(" ", c.Effects.Select(e => Convert.ToHexString(e, 0, 5))),
            wantE = string.Join(" ", o.GetProperty("effects").EnumerateArray().Select(e => e.GetString()!.ToUpperInvariant()));
        if (got != wantE)
            fails.Add($"{what} effects: {got} vs {wantE}");
        string gotI = string.Join(" ", c.Items.Select(Item)),
            wantI = string.Join(" ", o.GetProperty("items").EnumerateArray().Select(e => Item(Convert.FromHexString(e.GetString()!))));
        if (gotI != wantI)
            fails.Add($"{what} items differ");
        var wantPool = o.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
        if (!wantPool.SequenceEqual(pool))
            fails.Add($"{what} pool {string.Join(",", pool)} vs {string.Join(",", wantPool)}");
        if (rng is not null && rng.Seed != o.GetProperty("seed").GetUInt32())
            fails.Add($"{what}: RandSeed differs ({rng.Draws} draws here)");
        if (fx is not null && fx.Cells.Lock != o.GetProperty("lock").GetInt32())
            fails.Add($"{what}: lock {fx.Cells.Lock} vs {o.GetProperty("lock").GetInt32()}");
    }

    private static (EffectHandlers Fx, TurboPascalRandom Rng) Engine(JsonElement k, EclCharacter c)
    {
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fx = new EffectHandlers(rng.Next, Kit.Value.Names) { Cotab = true, CotabClassLevels = Kit.Value.CotabClassLevels, HealWrapsAsProgram = true };
        fx.List = () => [c];
        return (fx, rng);
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void Heal_entries_match_tpov_0042()
    {
        var fails = new List<string>();
        int n = 0;
        var perEntry = new int[10];
        foreach (var k in Of("cure"))
        {
            var c = Load(k);
            var before = (byte[])c.Record.Clone();
            var pool = Pool(k);
            var (fx, rng) = Engine(k, c);
            var calls = new Calls(new Queue<char>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetString()![0])));
            var venue = new CotabVenues(fx, n2 => rng.Next((ushort)n2), calls, Kit.Value.CotabClassLevels) { AsProgram = true };
            int entry = k.GetProperty("entry").GetInt32();
            venue.Run((CotabVenues.Cure)entry, c, pool);
            var o = k.GetProperty("out");
            string what = $"case {n} entry {entry}";
            CompareState(fails, what, c, before, pool, o, rng, fx);
            string want = OracleLog(o.GetProperty("log"), "root5178", "yesno", "clear", "message", "row24", "effectMessage");
            // After "is cured" the effect handlers the removals run say their own texts (Core's EffectHandlers events);
            // only Remove Curse's own calls are compared past it.
            if (entry != (int)CotabVenues.Cure.RemoveCurse && want.IndexOf("message 0 1", StringComparison.Ordinal) is var cut and >= 0)
                want = want[..(cut + "message 0 1".Length)];
            string got = string.Join(" | ", calls.Log);
            if (got != want)
                fails.Add($"{what} calls: {got} vs {want}");
            if (o.GetProperty("flag759c").GetInt32() != 0)
                fails.Add($"{what}: DS:759C left set");
            perEntry[entry]++;
            n++;
        }
        Assert.All(perEntry, e => Assert.True(e >= 50));
        Done(fails, n, 500);
    }

    [OracleFact]
    public void Buy_matches_tpov_0048_0474()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("buy"))
        {
            var c = Load(k, effects: false);
            var before = (byte[])c.Record.Clone();
            var pool = Pool(k);
            var stock = k.GetProperty("stock").EnumerateArray().Select(s => Convert.FromHexString(s.GetString()!)).ToList();
            int cls = k.GetProperty("priceClass").GetInt32();
            var carry = new Queue<int>(k.GetProperty("carry").EnumerateArray().Select(v => v.GetInt32()));
            var log = new List<string>();
            var rows = new List<string>();
            foreach (var pick in k.GetProperty("picks").EnumerateArray())
            {
                CotabVenues.PriceStock(stock); // :004e on every pass
                rows.Add(string.Join("/", stock.Select(s => CotabVenues.ListRow(Encoding.Latin1.GetString(s, 1, s[0]),
                    CotabVenues.ListPrice(CotabVenues.Value(s), cls)))));
                int key = pick[0].GetInt32(), row = Math.Min(pick[1].GetInt32(), stock.Count - 1);
                if (key is not ('B' or 13))
                    break;
                var item = stock[row];
                var r = CotabVenues.Buy(c, pool, item, CotabVenues.BuyPrice(CotabVenues.Value(item), cls),
                    (_, _) =>
                    {
                        int a = carry.Count > 0 ? carry.Dequeue() : 0;
                        log.Add($"carry {a}");
                        return a == 0;
                    },
                    _ => log.Add("recalc"));
                if (r != CotabVenues.BuyResult.Bought)
                    log.Add("row24");
            }
            var o = k.GetProperty("out");
            string what = $"case {n} class {cls}";
            CompareState(fails, what, c, before, pool, o);
            string want = OracleLog(o.GetProperty("log"), "carry", "recalc", "row24");
            if (string.Join(" | ", log) != want)
                fails.Add($"{what} calls: {string.Join(" | ", log)} vs {want}");
            var wantRows = o.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "list")
                .Select(e => string.Join("/", e[1].EnumerateArray().Select(v => v.GetString()))).ToList();
            if (!wantRows.SequenceEqual(rows))
                fails.Add($"{what} rows: {rows.FirstOrDefault()} vs {wantRows.FirstOrDefault()}");
            var wantStock = o.GetProperty("stock").EnumerateArray().Select(s => Item(Convert.FromHexString(s.GetString()!)));
            if (!wantStock.SequenceEqual(stock.Select(Item)))
                fails.Add($"{what} stock differs");
            n++;
        }
        Done(fails, n, 300);
    }

    /// <summary>
    /// The shop and temple loops on the program's own stack: the heal list starts on row 0 (its position word is the
    /// menu call's 0 argument) and Buy in a shop of another price class charges 15 gold whatever the item (the menu
    /// call's colour argument left in [bp−8]); <see cref="CotabVenues.BuyPrice"/> with that stale word gives the
    /// program's coins.
    /// </summary>
    [OracleFact]
    public void Shop_and_temple_loops_on_the_programs_stack()
    {
        var fails = new List<string>();
        int n = 0, stale = 0;
        foreach (var k in Of("loop"))
        {
            var o = k.GetProperty("out");
            var lists = o.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "list").ToList();
            string what = $"loop {n} {k.GetProperty("venue").GetString()}";
            if (k.GetProperty("venue").GetString() == "temple")
            {
                if (lists.Count > 0 && lists[0][2].GetInt32() != 0)
                    fails.Add($"{what}: heal list starts at {lists[0][2].GetInt32()}");
                n++;
                continue;
            }
            var c = Load(k, effects: false);
            var before = (byte[])c.Record.Clone();
            var pool = new uint[7];
            int cls = k.GetProperty("priceClass").GetInt32();
            var stock = k.GetProperty("stock").EnumerateArray().Select(s => Convert.FromHexString(s.GetString()!)).ToList();
            var picks = k.GetProperty("picks").EnumerateArray().ToList();
            int buys = k.GetProperty("keys").EnumerateArray().Count(v => v.GetInt32() == 'B');
            int p = 0;
            for (int b = 0; b < buys; b++)
                while (p < picks.Count)
                {
                    CotabVenues.PriceStock(stock);
                    var pick = picks[p++];
                    if (pick[0].GetInt32() is not ('B' or 13))
                        break;
                    var item = stock[Math.Min(pick[1].GetInt32(), stock.Count - 1)];
                    ushort price = CotabVenues.BuyPrice(CotabVenues.Value(item), cls, staleWord: 15);
                    if (!CotabVenues.PriceClasses.Contains(cls))
                        stale++;
                    CotabVenues.Buy(c, pool, item, price, (_, _) => true, _ => { });
                }
            CompareState(fails, what, c, before, pool, o);
            n++;
        }
        Assert.True(stale > 0, "no shop of another price class");
        Done(fails, n, 40);
    }

    [OracleFact]
    public void Heal_list_dispatch_matches_tpov_0042_0b11()
    {
        string[] names = ["blindness", "disease", "cure 1", "cure 2", "cure 3", "cure 4", "poison", "raise", "curse", "stone"];
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("heallist"))
        {
            var got = new List<string>();
            foreach (var pick in k.GetProperty("picks").EnumerateArray())
            {
                int key = pick[0].GetInt32(), row = Math.Min(pick[1].GetInt32(), CotabVenues.HealRows - 1);
                if (key == 0)
                    break;
                if (key is 'H' or 13)
                    got.Add(names[row]);
            }
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "entry")
                .Select(e => e[2].GetInt32() == -1 ? e[1].GetString()! : $"{e[1].GetString()} {e[2].GetInt32()}").ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: {string.Join(",", got)} vs {string.Join(",", want)}");
            n++;
        }
        Done(fails, n, 50);
    }

    // ---- the fixed bugs (no oracle) ----------------------------------------------------------------------------------

    private static EclCharacter Member()
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cotab);
        c.Record[0x195] = 0;
        c.Record[0x196] = 1;
        return c;
    }

    private sealed class Quiet : ICotabTempleCalls
    {
        public void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause) { }
        public bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure) => true;
        public void ClearBox() { }
        public void PriceText(CotabVenues.Cure cure, ushort price) { }
        public void NoMoney() { }
        public void SpellMessage(EclCharacter c, EffectEvent e) { }
    }

    [Fact]
    public void Heal_near_full_hp_takes_no_hit_points_away()
    {
        foreach (bool program in new[] { false, true })
        {
            var c = Member();
            c.Record[0x78] = 40;
            c.Record[0x1A4] = 39;
            Money.SetCharacterGold(c, 6000);
            var fx = new EffectHandlers(_ => 3) { Cotab = true, HealWrapsAsProgram = program };
            var v = new CotabVenues(fx, _ => 3, new Quiet(), null) { AsProgram = program };
            Assert.True(v.Run(CotabVenues.Cure.Heal, c, new uint[7]));
            // the die is 4: 40 − 39 − 4 wraps to 253 in the program, HP 39 + 253 = 36 (byte)
            Assert.Equal(program ? 36 : 39, c.Record[0x1A4]);
        }
    }

    [Fact]
    public void Heal_removes_the_diseases_under_the_lock()
    {
        foreach (bool program in new[] { false, true })
        {
            var c = Member();
            c.Record[0x78] = 40;
            c.Record[0x1A4] = 10;
            Money.SetCharacterGold(c, 6000);
            var node = EffectHandlers.AddEffect(c, 0x2B, 0x100, 5, true);
            var fx = new EffectHandlers(_ => 0) { Cotab = true };
            new CotabVenues(fx, _ => 0, new Quiet(), null) { AsProgram = program }.Run(CotabVenues.Cure.Heal, c, new uint[7]);
            Assert.Equal(program, EffectHandlers.FindEffect(c, 0x2B) is not null); // the program's handler puts it back
            Assert.Equal(0, fx.Cells.Lock);
        }
    }

    [Fact]
    public void Buy_in_a_plain_shop_charges_the_price_shown()
    {
        var c = Member();
        Money.SetCharacterGold(c, 1000);
        var item = new byte[EclCharacter.ItemRecordSize];
        item[0x3A] = 200;
        ushort price = CotabVenues.BuyPrice(CotabVenues.Value(item), 16);
        Assert.Equal(CotabVenues.ListPrice(200, 16), price);
        Assert.Equal(CotabVenues.BuyResult.Bought, CotabVenues.Buy(c, new uint[7], item, price, (_, _) => true, _ => { }));
        Assert.Equal(800, Money.CharacterGold(c));
        Assert.Equal(15, CotabVenues.BuyPrice(200, 16, staleWord: 15)); // the program's charge
        Assert.Equal(100, CotabVenues.BuyPrice(200, 8, staleWord: 15));
    }

    [Fact]
    public void Raise_dead_loses_the_constitution_hit_points_of_the_point()
    {
        byte[] classLevels = [10, 15, 10, 10, 11, 12, 11, 19];
        var c = Member();
        c.Record[0x195] = 6;
        c.Record[0x196] = 0;
        c.Record[0x19] = 17;
        c.Record[0x18] = 17;
        c.Record[0x109 + 2] = 5; // fighter 5: Con 17 gives 3 a level, Con 16 gives 2
        c.Record[0x12C] = 30;
        c.Record[0x78] = 45;
        Money.SetCharacterGold(c, 6000);
        var fx = new EffectHandlers(_ => 0) { Cotab = true };
        new CotabVenues(fx, _ => 0, new Quiet(), classLevels).Run(CotabVenues.Cure.RaiseDead, c, new uint[7]);
        Assert.Equal(16, c.Record[0x19]);
        Assert.Equal(16, c.Record[0x18]); // the permanent point goes too (s105)
        Assert.Equal(40, c.Record[0x78]);
        Assert.Equal(1, c.Record[0x1A4]);
        Assert.Equal(0, c.Record[0x195]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Raise_dead_lowers_the_permanent_constitution_only_when_fixed(bool program)
    {
        var c = Member();
        c.Record[0x195] = 6;
        c.Record[0x196] = 0;
        c.Record[0x19] = 15;
        c.Record[0x18] = 15;
        Money.SetCharacterGold(c, 6000);
        var fx = new EffectHandlers(_ => 0) { Cotab = true };
        new CotabVenues(fx, _ => 0, new Quiet(), null) { AsProgram = program }.Run(CotabVenues.Cure.RaiseDead, c, new uint[7]);
        Assert.Equal(14, c.Record[0x19]);
        Assert.Equal(program ? 15 : 14, c.Record[0x18]);
    }
}

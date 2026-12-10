using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Buy against the program itself: the private fixture <c>sotsb/program-v1.30/shop.json</c>
/// (<c>tools/scripts/sotsb_shop_oracle.py</c>, docs/re/sotsb-town.md §4) holds made-up members, pools and stocks run
/// through <c>tpov_0079:0469</c> with the list and the carry test scripted. <see cref="SotsbShop"/> must give the same
/// rows, positions, messages, records, items, pool and stock values.
/// </summary>
public class SotsbShopProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "shop.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/shop.json";
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    private static string NameField(byte[] item) =>
        new(item.Skip(1).Take(Math.Min((int)item[0], 0x28)).Select(b => (char)b).ToArray());

    [OracleFact]
    public void Buy_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, bought = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            int cls = k.GetProperty("priceClass").GetInt32();
            var c = new EclCharacter(Hex(k.GetProperty("record")), EclCharacter.SotsbRecordSize);
            var pool = k.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            var stock = k.GetProperty("stock").EnumerateArray().Select(Hex).ToList();
            var picks = new Queue<(int Key, int Row)>(k.GetProperty("picks").EnumerateArray()
                .Select(p => (p[0].GetInt32(), p[1].GetInt32())));
            var carry = new Queue<int>(k.GetProperty("carry").EnumerateArray().Select(v => v.GetInt32()));
            var log = new List<string>();
            int position = 0;
            bool known = SotsbShop.PriceClasses.Contains(cls);
            while (true)
            {
                ShopRules.PriceStock(stock); // :0033: a value 0 becomes 1
                var rows = stock.Select(it => SotsbShop.ListRow(NameField(it), SotsbShop.Price(SotsbShop.Value(it), cls)));
                var (key, row) = picks.Count > 0 ? picks.Dequeue() : ('E', 0);
                log.Add($"list {string.Join("|", rows)} {position} {key} {row}");
                position = Math.Min(row, stock.Count - 1);
                if (key is not ('B' or 13) || !known)
                    break;
                var item = stock[position];
                var r = SotsbShop.Buy(c, pool, item, SotsbShop.Price(SotsbShop.Value(item), cls),
                    (_, _) =>
                    {
                        int a = carry.Count > 0 ? carry.Dequeue() : 0;
                        log.Add($"carry {a}");
                        return a == 0;
                    },
                    _ => log.Add("recalc"));
                if (r == SotsbShop.BuyResult.NotEnoughMoney)
                    log.Add("row24 Not enough Money.");
                else if (r == SotsbShop.BuyResult.CannotCarry)
                    log.Add("row24 OverLoaded");
                else
                {
                    bought++;
                    log.Add("row24 " + c.Name + SotsbShop.BoughtJoint(item) + NameField(item));
                }
            }
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(l => l[0].GetString() switch
            {
                "list" => $"list {string.Join("|", l[1].EnumerateArray().Select(x => x.GetString()))} {l[2].GetInt32()} {l[3].GetInt32()} {l[4].GetInt32()}",
                "carry" => $"carry {l[1].GetInt32()}",
                "recalc" => "recalc",
                _ => "row24 " + l[1].GetString(),
            }).ToList();
            string what = $"case {n} class {cls}";
            if (!want.SequenceEqual(log))
            {
                fails.Add($"{what}: log\n  want {string.Join("\n       ", want)}\n  got  {string.Join("\n       ", log)}");
                continue;
            }
            if (!known)
                continue; // the program's price is its stack's residue there (original bug): only the list is compared
            if (!Hex(o.GetProperty("record")).AsSpan(0, 0x161).SequenceEqual(c.Record.AsSpan(0, 0x161))
                || !Hex(o.GetProperty("record")).AsSpan(0x165).SequenceEqual(c.Record.AsSpan(0x165)))
            {
                var w = Hex(o.GetProperty("record"));
                var at = Enumerable.Range(0, w.Length).Where(i => (i < 0x161 || i >= 0x165) && w[i] != c.Record[i]).ToList();
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{w[i]:X2}/{c.Record[i]:X2}"))}");
            }
            var items = o.GetProperty("items").EnumerateArray().Select(Hex).ToList();
            if (items.Count != c.Items.Count || items.Zip(c.Items).Any(p => p.First.Length != p.Second.Length
                    || !p.First.AsSpan(0, 0x2A).SequenceEqual(p.Second.AsSpan(0, 0x2A))
                    || !p.First.AsSpan(0x2E).SequenceEqual(p.Second.AsSpan(0x2E))))
                fails.Add($"{what}: items");
            if (!o.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).SequenceEqual(pool))
                fails.Add($"{what}: pool want {string.Join(",", o.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()))} got {string.Join(",", pool)}");
            var after = o.GetProperty("stock").EnumerateArray().Select(Hex).ToList();
            if (after.Count != stock.Count || after.Zip(stock).Any(p => !p.First.AsSpan(0x2E).SequenceEqual(p.Second.AsSpan(0x2E))))
                fails.Add($"{what}: stock");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
        Assert.True(bought > 50, $"only {bought} purchases");
    }

    [Fact]
    public void A_row_is_38_columns_with_the_price_at_its_end()
    {
        Assert.Equal("LONG SWORD" + new string(' ', 25) + "120", SotsbShop.ListRow("LONG SWORD", 120));
        Assert.Equal(38, SotsbShop.ListRow(new string('X', 50), 5).Length);
    }

    [Fact]
    public void Take_and_buy_give_a_sotsb_member_67_byte_records()
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        var placed = new byte[EclCharacter.ItemRecordSize];
        placed[0x2A] = 9;
        placed[0x3A] = 5;
        var copy = SotsbItems.CopyFor(c, placed);
        Assert.Equal(SotsbItems.RecordSize, copy.Length);
        Assert.Equal(0, copy[0x2A]);
        Assert.Equal(5, copy[0x3A]);
        Assert.Equal(EclCharacter.ItemRecordSize, SotsbItems.CopyFor(new EclCharacter(null, 0x1A6), placed).Length);
    }
}

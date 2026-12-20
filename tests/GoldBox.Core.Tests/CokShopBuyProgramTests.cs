using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Buy <c>tpov_004a:0484</c> with its copy step <c>:034c</c> (<see cref="CokShop.Buy"/>) against the program
/// under unicorn (tools/scripts/cok_buy_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/buy.json,
/// 400 cases): the calls (carry check, recalculation, message), the record, the item list and the pool after.
/// </summary>
public class CokShopBuyProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "buy.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/buy.json";
        }
    }

    private static uint[] Pool(JsonElement e) => e.EnumerateArray().Select(x => x.GetUInt32()).ToArray();

    [OracleFact]
    public void Cok_buy_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x199, CreatureLayout.Cok);
            foreach (var it in c.GetProperty("items").EnumerateArray())
            {
                var b = Convert.FromHexString(it.GetString()!);
                Array.Clear(b, 0x2A, 4);
                ch.Items.Add(b);
            }
            var pool = Pool(c.GetProperty("pool"));
            var stock = Convert.FromHexString(c.GetProperty("stock").GetString()!);
            Array.Clear(stock, 0x2A, 4);
            var log = new List<string>();
            bool carry = c.GetProperty("can_carry").GetBoolean();
            CokShop.Buy(ch, pool, stock, c.GetProperty("class").GetInt32(),
                _ => { log.Add("carry"); return carry; }, () => log.Add("recalc"), _ => log.Add("message"), asProgram: true);
            var want = c.GetProperty("log").EnumerateArray().Select(l => l[0].GetString()!).ToList();
            Assert.True(want.SequenceEqual(log), $"{tag}: log {string.Join(",", log)}");
            Assert.True(Pool(c.GetProperty("pool_after")).SequenceEqual(pool), $"{tag}: pool");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            var got = (byte[])ch.Record.Clone();
            Array.Copy(after, 0x143, got, 0x143, 4); // the list pointer the emulator wrote
            Assert.True(after.AsSpan().SequenceEqual(got), $"{tag}: record");
            var items = c.GetProperty("items_after").EnumerateArray().Select(x => x.GetString()!).ToList();
            Assert.Equal(items.Count, ch.Items.Count);
            for (int k = 0; k < items.Count; k++)
                Assert.Equal(items[k], Convert.ToHexString(ch.Items[k]), ignoreCase: true);
            n++;
        }
        Assert.Equal(400, n);
    }

    [Fact]
    public void Other_price_class_charges_the_value_shown()
    {
        var stock = new byte[0x3F];
        stock[0x3A] = 0x34;
        stock[0x3B] = 0x12;
        Assert.Equal((ushort)0x1234, CokShop.BuyPrice(stock, 3));
        Assert.Equal((ushort)0x123, CokShop.BuyPrice(stock, 1));
        Assert.Equal((ushort)1, CokShop.ListPrice(new byte[0x3F], 16));
    }
}

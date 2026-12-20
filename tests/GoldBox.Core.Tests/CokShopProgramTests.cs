using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Sell <c>tpov_00a8:2822</c> with its overload check <c>tpov_00b3:006d</c> (<see cref="CokShop"/>) against the
/// program under unicorn (tools/scripts/cok_sell_oracle.py; private fixture
/// tests/fixtures-private/cok/program-v1.2/sell.json, 400 cases): the price offered, the steel word, the weight word
/// and the pool's steel after, and whether the overload message shows.
/// </summary>
public class CokShopProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "sell.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/sell.json";
        }
    }

    /// <summary>CoK <c>tpov_00a8:2822</c>: every case equals the program.</summary>
    [OracleFact]
    public void Cok_sell_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var item = Convert.FromHexString(c.GetProperty("item").GetString()!);
            var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var ch = new EclCharacter(rec, 0x199, CreatureLayout.Cok);
            ch.SetWord(CokShop.Steel, (ushort)c.GetProperty("steel").GetInt32());
            ch.SetWord(CokShop.Weight, (ushort)c.GetProperty("weight").GetInt32());
            ch.Items.Add(item);
            var pool = new uint[5];
            pool[CokShop.PoolSteel] = c.GetProperty("pool").GetUInt32();
            var calls = c.GetProperty("calls").EnumerateArray().ToList();
            Assert.Equal(calls[0][1].GetInt32(), CokShop.SellPrice(item));
            if (c.GetProperty("answer").GetString() == "Y")
            {
                bool over = CokShop.Sell(ch, pool, item, c.GetProperty("allowance").GetInt32());
                Assert.True(over == calls.Any(x => x.GetArrayLength() > 1 && x[1].ValueKind == JsonValueKind.String
                    && x[1].GetString() == "overloaded"), $"{tag}: overloaded");
                Assert.Empty(ch.Items);
            }
            Assert.True(c.GetProperty("steel_after").GetInt32() == ch.Word(CokShop.Steel), $"{tag}: steel");
            Assert.True(c.GetProperty("weight_after").GetInt32() == ch.Word(CokShop.Weight), $"{tag}: weight");
            Assert.Equal(c.GetProperty("record_after").GetString()!, Convert.ToHexString(ch.Record), ignoreCase: true);
            Assert.True(c.GetProperty("pool_after").GetUInt32() == pool[CokShop.PoolSteel], $"{tag}: pool");
            n++;
        }
        Assert.Equal(400, n);
    }
}

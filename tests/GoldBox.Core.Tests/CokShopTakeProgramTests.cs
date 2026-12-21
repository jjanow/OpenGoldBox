using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Take <c>tpov_00b3:0a81</c> (<see cref="CokShop.Take"/>) and the money / items check <c>tpov_00b3:0fb1</c>
/// (<see cref="CokShop.Loot"/>) against the program under unicorn (tools/scripts/cok_take_oracle.py; private fixture
/// tests/fixtures-private/cok/program-v1.2/take.json, 400 cases): the record and the pool's seven dwords after, the
/// "Overloaded" message, and both flags.
/// </summary>
public class CokShopTakeProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "take.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/take.json";
        }
    }

    /// <summary>CoK <c>tpov_00b3:0a81</c> and <c>:0fb1</c> as the program: every case equals the program.</summary>
    [OracleFact]
    public void Cok_take_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, refused = 0, money = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x199, CreatureLayout.Cok);
            var pool = c.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            bool took = CokShop.Take(ch, pool, c.GetProperty("kind").GetInt32(), (ushort)c.GetProperty("amount").GetInt32(),
                c.GetProperty("allowance").GetInt32(), asProgram: true);
            bool shown = c.GetProperty("calls").EnumerateArray().Any(x => x[0].GetString() == "box");
            Assert.True(took != shown, $"case {n}: took {took}, message {shown}");
            Assert.True(c.GetProperty("record_after").GetString()!.Equals(Convert.ToHexString(ch.Record), StringComparison.OrdinalIgnoreCase), $"case {n}: record");
            Assert.Equal(c.GetProperty("pool_after").EnumerateArray().Select(v => v.GetUInt32()), pool);
            var (m, items) = CokShop.Loot(pool, c.GetProperty("stock").GetBoolean());
            Assert.Equal(c.GetProperty("has_money").GetInt32() == 1, m);
            Assert.Equal(c.GetProperty("has_items").GetInt32() == 1, items);
            refused += took ? 0 : 1;
            money += m ? 1 : 0;
            n++;
        }
        Assert.Equal(400, n);
        Assert.InRange(refused, 20, 380);
        Assert.InRange(money, 20, 395);
    }

    /// <summary>The fix: a take that would wrap the coin word or the weight is cut to what fits (s48 / s50 as PoR).</summary>
    [Fact]
    public void Take_never_wraps_the_coin_word()
    {
        var ch = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        ch.SetWord(CokShop.Coins + 2 * 2, 65000);
        var pool = new uint[7];
        pool[2] = 100000;
        Assert.Equal((ushort)535, CokShop.TakeMaximum(ch, pool[2], 2));
        Assert.True(CokShop.Take(ch, pool, 2, 60000, 60000));
        Assert.Equal((ushort)65535, ch.Word(CokShop.Coins + 4));
        Assert.Equal(100000u - 535, pool[2]);
    }
}

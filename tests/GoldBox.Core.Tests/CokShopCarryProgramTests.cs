using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's carry check <c>tpov_00a8:32b0</c> (<see cref="CokShop.CanCarry"/>) against the program under unicorn
/// (tools/scripts/cok_carry_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/carry.json, 400 cases):
/// the answer and the calls (recalculation, strength allowance).
/// </summary>
public class CokShopCarryProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "carry.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/carry.json";
        }
    }

    [OracleFact]
    public void Cok_carry_check_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x199, CreatureLayout.Cok);
            var item = Convert.FromHexString(c.GetProperty("item").GetString()!);
            var log = new List<string>();
            bool fits = CokShop.CanCarry(ch, item, () => log.Add("recalc"), c.GetProperty("allowance").GetInt32());
            log.Add("allowance");
            Assert.True(c.GetProperty("refused").GetInt32() == (fits ? 0 : 1), $"case {n}");
            Assert.Equal(c.GetProperty("log").EnumerateArray().Select(x => x.GetString()!), log);
            n++;
        }
        Assert.Equal(400, n);
    }

    [Fact]
    public void Sixteen_items_refuse_and_the_limit_is_allowance_plus_1500()
    {
        var ch = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var item = new byte[0x3F];
        item[0x37] = 100;
        ch.Record[0x17D] = 0x90; ch.Record[0x17E] = 0x01; // 400
        Assert.True(CokShop.CanCarry(ch, item, null, 0)); // 500 <= 1500
        item[0x39] = 12; // 1200 + 400 > 1500
        Assert.False(CokShop.CanCarry(ch, item, null, 0));
        Assert.True(CokShop.CanCarry(ch, item, null, 100));
        ch.Record[0x142] = 16;
        Assert.False(CokShop.CanCarry(ch, item, null, 9000));
    }
}

using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Pool <c>tpov_00b3:0511</c> (<see cref="ShopRules.PoolMoney"/>) and Share <c>tpov_00b3:063a</c>
/// (<see cref="ShopRules.Share"/>, Curse's rule) against the program under unicorn (tools/scripts/cok_pool_oracle.py;
/// private fixture tests/fixtures-private/cok/program-v1.2/pool.json, 450 parties): every member's coins and weight,
/// the pool's seven dwords and the "pooled" byte after.
/// </summary>
public class CokShopPoolProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "pool.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/pool.json";
        }
    }

    [OracleFact]
    public void Cok_pool_and_share_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, left = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var allowance = new Dictionary<EclCharacter, int>(ReferenceEqualityComparer.Instance);
            var party = new List<EclCharacter>();
            foreach (var m in c.GetProperty("party").EnumerateArray())
            {
                var ch = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
                ch.Record[0xE7] = m.GetProperty("npc").GetByte();
                int k = 0;
                foreach (var v in m.GetProperty("coins").EnumerateArray())
                    ch.SetWord(CokShop.Coins + 2 * k++, v.GetUInt16());
                ch.SetWord(0x17D, m.GetProperty("weight").GetUInt16());
                allowance[ch] = m.GetProperty("allowance").GetInt32();
                party.Add(ch);
            }
            var pool = c.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            bool pooled = c.GetProperty("op").GetString() == "pool"
                ? ShopRules.PoolMoney(party, pool)
                : ShopRules.Share(party, pool, ch => allowance[ch], cotab: true);
            int i = 0;
            foreach (var a in c.GetProperty("after").EnumerateArray())
            {
                var got = Enumerable.Range(0, 7).Select(k => (int)party[i].Word(CokShop.Coins + 2 * k));
                Assert.True(a.GetProperty("coins").EnumerateArray().Select(v => v.GetInt32()).SequenceEqual(got), $"case {n}, member {i}: coins");
                Assert.True(a.GetProperty("weight").GetInt32() == party[i].Word(0x17D), $"case {n}, member {i}: weight");
                i++;
            }
            Assert.Equal(c.GetProperty("pool_after").EnumerateArray().Select(v => v.GetUInt32()), pool);
            Assert.True(c.GetProperty("pooled").GetInt32() == 1 == pooled, $"case {n}: pooled");
            left += pooled ? 1 : 0;
            n++;
        }
        Assert.Equal(450, n);
        Assert.InRange(left, 160, 440); // the 150 Pools, and Shares that left coins behind
    }
}

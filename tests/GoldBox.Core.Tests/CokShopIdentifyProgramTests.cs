using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Id on the Items page <c>tpov_00a8:2a59</c> (<see cref="CokShop.Identify"/>) against the program under unicorn
/// (tools/scripts/cok_identify_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/identify.json, 400
/// cases): who pays 100 steel, the coin words and pool dwords after, the identify bits and which message shows.
/// </summary>
public class CokShopIdentifyProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "identify.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/identify.json";
        }
    }

    private static (EclCharacter Ch, uint[] Pool, byte[] Item) Setup(JsonElement c)
    {
        var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
        var ch = new EclCharacter(rec, 0x199, CreatureLayout.Cok);
        int k = 0;
        foreach (var v in c.GetProperty("coins").EnumerateArray())
            ch.SetWord(0xEB + 2 * k++, (ushort)v.GetInt32());
        var pool = c.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
        return (ch, pool, Convert.FromHexString(c.GetProperty("item").GetString()!));
    }

    private static string? Shown(JsonElement c)
    {
        foreach (var x in c.GetProperty("calls").EnumerateArray())
        {
            string? code = x.GetArrayLength() > 1 ? x[1].GetString() : null;
            if (code is "nothing" or "looks" or "nomoney")
                return code;
        }
        return null;
    }

    /// <summary>CoK <c>tpov_00a8:2a59</c> as the program (the pool keeps a word): every case equals the program.</summary>
    [OracleFact]
    public void Cok_identify_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n++}";
            var (ch, pool, item) = Setup(c);
            int flag = c.GetProperty("flag").GetInt32();
            if (c.GetProperty("answer").GetString() == "Y")
            {
                var r = CokShop.Identify(ch, pool, item, asProgram: true);
                string expect = r switch
                {
                    ShopRules.IdentifyResult.NotEnoughMoney => "nomoney",
                    ShopRules.IdentifyResult.AlreadyIdentified => "nothing",
                    _ => "looks",
                };
                Assert.True(expect == Shown(c), $"{tag}: {expect} vs {Shown(c)}");
                if (r == ShopRules.IdentifyResult.Identified)
                    flag = 1;
            }
            else
                Assert.Null(Shown(c));
            Assert.True(c.GetProperty("record_after").GetString()!.Equals(Convert.ToHexString(ch.Record), StringComparison.OrdinalIgnoreCase), $"{tag}: record");
            Assert.True(c.GetProperty("item_after").GetString()!.Equals(Convert.ToHexString(item), StringComparison.OrdinalIgnoreCase), $"{tag}: item");
            Assert.Equal(c.GetProperty("pool_after").EnumerateArray().Select(v => v.GetUInt32()).ToArray(), pool);
            Assert.True(c.GetProperty("flag_after").GetInt32() == flag, $"{tag}: flag");
        }
        Assert.Equal(400, n);
    }

    /// <summary>The fix: a pool worth more than 65535 steel after paying keeps the whole remainder in its steel dword.</summary>
    [Fact]
    public void Identify_from_a_rich_pool_keeps_the_whole_remainder()
    {
        var ch = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var pool = new uint[] { 0, 0, 0, 0, 70000 };
        var item = new byte[0x3F];
        item[CokShop.IdentifyBits] = 0xF9;
        Assert.Equal(ShopRules.IdentifyResult.Identified, CokShop.Identify(ch, pool, item));
        Assert.Equal(new uint[] { 0, 0, 0, 0, 69900 }, pool);
        Assert.Equal(0xF8, item[CokShop.IdentifyBits]);
        pool = [0, 0, 0, 0, 70000];
        item[CokShop.IdentifyBits] = 1;
        CokShop.Identify(ch, pool, item, asProgram: true);
        Assert.Equal(69900u & 0xFFFF, pool[CokShop.PoolSteel]);
    }
}

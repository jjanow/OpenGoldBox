using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The CoK oracle kit's example (<c>tools/scripts/cok_oracle.py</c>, s219 lane K2): CoK's end-of-round enemy hit-point
/// percentage <c>tpov_0088:2df3</c> (GAME.OVR 0x17B5D, DS:7197; a reuse row, same code as Curse's and PoR's 0x15074)
/// run under emulation on random 409-byte lists, against Curse's port <see cref="FightRules.UpdateHostileHpPercent"/>
/// on <see cref="CreatureLayout.Cok"/> (hostile +0x18A, in play +0x189, HP +0x197, max HP +0x62). Private fixture
/// <c>cok/program-v1.2/hostile_hp.json</c>; a trial whose max is 0 keeps the preset 0xEE.
/// </summary>
public class CokOracleTests
{
    private static readonly string? File_ = Find("hostile_hp.json");

    internal static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", name);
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
                Skip = "needs the private fixture cok/program-v1.2/hostile_hp.json";
        }
    }

    [OracleFact]
    public void Enemy_hit_point_percentage_matches_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            var list = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToList();
            var fight = new FightState { HostileHpPercent = 0xEE };
            FightRules.UpdateHostileHpPercent(list, fight);
            Assert.True(t.GetProperty("percent").GetInt32() == fight.HostileHpPercent, $"trial {n}");
            n++;
        }
        Assert.True(n >= 50);
    }
}

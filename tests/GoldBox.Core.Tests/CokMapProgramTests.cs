using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's step probe <c>tpov_0116:0c9d</c> (<see cref="CombatMap.ProbeCotab"/> with <see cref="CombatMap.Cok"/>) and
/// the Constitution HP adjustment <c>tpov_00a4:257c</c> (<see cref="CokModify.ConAdjust"/>) against the program
/// (tools/scripts/cok_map_oracle.py, fixture cok/program-v1.2/map.json).
/// </summary>
public class CokMapProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "map.json");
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
                Skip = "needs the private fixture cok/program-v1.2/map.json";
        }
    }

    public sealed class CokOracleFactAttribute : FactAttribute
    {
        public CokOracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/map.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    [CokOracleFact]
    public void Probe_matches_tpov_0116_0c9d()
    {
        var kit = CokFight.Kit(CokData.Open())!;
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("probe").EnumerateArray())
        {
            var map = new CombatMap(kit.Tables) { Cok = true };
            Convert.FromHexString(c.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
            var places = c.GetProperty("places").EnumerateArray().ToList();
            var all = places.Select(_ => new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok)).ToList();
            for (int i = 0; i < places.Count; i++)
            {
                map.SetSlotCreature(i + 1, all[i]);
                map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
                map.SetSlotSize(i + 1, places[i][2].GetInt32());
            }
            map.SlotCount = places.Count + 1;
            map.Rebuild();
            var p = map.ProbeCotab(all[0], c.GetProperty("dir").GetInt32());
            string got = $"{p.Slot},{p.Terrain},{(p.Has1E ? 1 : 0)},{(p.Has1C ? 1 : 0)}";
            string want = string.Join(",", c.GetProperty("result").EnumerateArray().Select(e => e.GetInt32()));
            if (got != want)
                fails.Add($"case {n}: {got} vs {want}");
            n++;
        }
        Assert.True(n >= 300, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void ConAdjust_matches_tpov_00a4_257c()
    {
        int n = 0;
        foreach (var t in Root.Value.GetProperty("con").EnumerateArray())
        {
            var r = new byte[0x199];
            r[0x19] = (byte)t[0].GetInt32();
            Assert.True(CokModify.ConAdjust(r, t[1].GetInt32(), faithfulConClasses: true) == t[2].GetInt32(), $"Con {t[0]} class {t[1]}");
            n++;
        }
        Assert.Equal(170, n);
    }

    [Fact]
    public void Paladin_gets_the_con_bonus_unless_faithful()
    {
        var r = new byte[0x199];
        r[0x19] = 18;
        Assert.Equal(4, CokModify.ConAdjust(r, 3));
        Assert.Equal(2, CokModify.ConAdjust(r, 3, faithfulConClasses: true));
        Assert.Equal(4, CokModify.ConAdjust(r, 7));
        Assert.Equal(2, CokModify.ConAdjust(r, 0));
    }
}

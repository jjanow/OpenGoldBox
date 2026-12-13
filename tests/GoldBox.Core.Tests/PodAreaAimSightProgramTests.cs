using System.Text.Json;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's AI area aim PoD <c>tpov_00a1:4334</c> end to end with the real sight walk PoD <c>tpov_0130:03ec</c>
/// (<see cref="CombatMap.PodSightWalk"/>) on made-up arenas and terrain rows (docs/re/pod-combat-ai.md section 3):
/// <c>tools/scripts/pod_combat_ai_oracle.py</c> gridsight, private fixture <c>pod/program-v1.10/combat-ai-gridsight.json</c>.
/// </summary>
public class PodAreaAimSightProgramTests
{
    [FixtureFact("combat-ai-gridsight.json")]
    public void The_area_aim_with_the_real_sight_walk_matches_pod_tpov_00a1_4334()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-gridsight.json")!));
        var shape = Find("combat-ai-grid.json") is { } g
            ? Convert.FromHexString(JsonDocument.Parse(File.ReadAllText(g)).RootElement.GetProperty("shape").GetString()!)
            : throw new InvalidOperationException("combat-ai-grid.json (the shape table) is missing");
        var fails = new List<string>();
        int n = 0, found = 0, blocked = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var a = k.GetProperty("arena");
            var map = rig.Map;
            Convert.FromHexString(a.GetProperty("terrain").GetString()!).CopyTo(map.Tables.Terrain, 0);
            map.Arena.LineMode = (byte)a.GetProperty("mode").GetInt32();
            byte ground = (byte)a.GetProperty("ground").GetInt32();
            for (int x = 0; x < CombatArena.Width; x++)
                for (int y = 0; y < CombatArena.Height; y++)
                    map.Arena[x, y] = ground;
            foreach (var s in a.GetProperty("squares").EnumerateArray())
                map.Arena[s[0].GetInt32(), s[1].GetInt32()] = (byte)s[2].GetInt32();
            var aim = Aim(rig, k);
            aim.AreaShape = shape;
            aim.SightSeam = (x, y, fx, fy, range) =>
            {
                rig.Log.Add($"sight {x} {y} {fx} {fy} {range}");
                bool open = map.PodSightWalk(x, y, ref fx, ref fy, ref range); // PoD tpov_0130:03ec, the map's own
                blocked += open ? 0 : 1;
                return open;
            };
            byte g21 = (byte)k.GetProperty("g21").GetInt32();
            aim.GlobalByte21 = () => g21;
            bool got = aim.AimArea(k.GetProperty("spell").GetInt32(), out var sq);
            bool want = k.GetProperty("result").GetInt32() != 0;
            var o = Convert.FromHexString(k.GetProperty("out").GetString()!);
            if (got != want)
                fails.Add($"case {n}: found {got}");
            else if (got && (o[4] != (byte)sq.X || o[5] != (byte)sq.Y))
                fails.Add($"case {n}: square ({sq.X},{sq.Y}) != ({o[4]},{o[5]})");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            if (rig.Rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            found += got ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n == 700 && found > 100 && blocked > 50, $"{n} cases, {found} found, {blocked} sight walks blocked");
    }
}

using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's combat map unit <c>tpov_0130</c> (<see cref="CombatMap"/> on six-cell icons, docs/re/pod-combat-ai.md
/// section 10) against the program run under emulation: <c>tools/scripts/pod_combat_map_oracle.py</c>, private
/// fixtures <c>pod/program-v1.10/combat-map-*.json</c> (made-up arenas, terrain rows and slots; the program's answers).
/// </summary>
public class PodCombatMapProgramTests
{
    private static JsonElement Load(string name) => JsonDocument.Parse(File.ReadAllText(Find(name)!)).RootElement;

    /// <summary>A PoD combat map from a case: the arena (line mode, ground, squares), terrain rows 0..15 and the slots.</summary>
    internal static CombatMap Map(JsonElement root, JsonElement k)
    {
        var a = k.GetProperty("arena");
        var terrain = new byte[66 * CombatTables.TerrainEntrySize];
        Convert.FromHexString(a.GetProperty("terrain").GetString()!).CopyTo(terrain, 0);
        var tables = new CombatTables(terrain, new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8],
            new byte[60]);
        var map = new CombatMap(tables) { PodIconCells = Convert.FromHexString(root.GetProperty("icon_cells").GetString()!) };
        map.Arena.LineMode = (byte)a.GetProperty("mode").GetInt32();
        byte ground = (byte)a.GetProperty("ground").GetInt32();
        for (int x = 0; x < CombatArena.Width; x++)
            for (int y = 0; y < CombatArena.Height; y++)
                map.Arena[x, y] = ground;
        foreach (var s in a.GetProperty("squares").EnumerateArray())
            map.Arena[s[0].GetInt32(), s[1].GetInt32()] = (byte)s[2].GetInt32();
        if (k.TryGetProperty("slots", out var slots))
        {
            int i = 0;
            foreach (var s in slots.EnumerateArray())
            {
                i++;
                map.SetSlotPosition(i, s[0].GetInt32(), s[1].GetInt32());
                map.SetSlotSize(i, s[2].GetInt32());
            }
            map.SlotCount = i;
        }
        return map;
    }

    private static int[] Args(JsonElement k) => k.GetProperty("args").EnumerateArray().Select(v => v.GetInt32()).ToArray();

    /// <summary>PoD <c>tpov_0130:0549</c>, the cone test (<see cref="CombatMap.IsDirToward"/>, Curse's).</summary>
    [FixtureFact("combat-map-cone.json")]
    public void The_cone_test_matches_pod_tpov_0130_0549()
    {
        var root = Load("combat-map-cone.json");
        var bad = new List<string>();
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var a = Args(k);
            bool got = CombatMap.IsDirToward(a[0], a[1], a[2], a[3], a[4]);
            if (got != (k.GetProperty("result").GetInt32() != 0))
                bad.Add($"{string.Join(',', a)}: {got}");
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0130:03ec</c>, the sight walk (<see cref="CombatMap.PodSightWalk"/>): the answer and the
    /// three vars.</summary>
    [FixtureFact("combat-map-sight.json")]
    public void The_sight_walk_matches_pod_tpov_0130_03ec()
    {
        var root = Load("combat-map-sight.json");
        var bad = new List<string>();
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var a = Args(k);
            var map = Map(root, k);
            int tx = a[2], ty = a[3], range = a[4];
            bool got = map.PodSightWalk(a[0], a[1], ref tx, ref ty, ref range);
            string want = $"{k.GetProperty("result").GetInt32() != 0} {(sbyte)k.GetProperty("tx").GetInt32()} " +
                $"{(sbyte)k.GetProperty("ty").GetInt32()} {k.GetProperty("range").GetInt32()}";
            string have = $"{got} {tx} {ty} {range}";
            if (want != have)
                bad.Add($"{string.Join(',', a)}: want {want}, got {have}");
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0130:08d7</c>, the area search with its sort PoD <c>tpov_0130:002e</c>
    /// (<see cref="CombatMap.PodAreaSearch"/>): every entry (slot, distance, direction) and the count.</summary>
    [FixtureFact("combat-map-search.json")]
    public void The_area_search_matches_pod_tpov_0130_08d7()
    {
        var root = Load("combat-map-search.json");
        var bad = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var a = Args(k);
            var map = Map(root, k);
            map.PodAreaSearch(a[0], a[1], a[2], a[3], a[4]);
            string want = string.Join(' ', k.GetProperty("list").EnumerateArray()
                .Select(e => $"{e[0].GetInt32()}/{e[1].GetInt32()}/{e[2].GetInt32()}"));
            string have = string.Join(' ', map.Targets.Select(t => $"{t.Slot}/{t.Dist}/{t.Dir}"));
            if (want != have)
                bad.Add($"case {n} {string.Join(',', a)}: want [{want}], got [{have}]");
            n++;
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0135:04f4</c>'s cell → slot map on the fight's own <see cref="CombatMap"/> with PoD's six-cell
    /// icons (<see cref="CombatMap.PodIconCells"/>, <see cref="CombatMap.Rebuild"/>): every square inside the map as the
    /// program wrote it (lane D's fixture <c>combat-ai-slots.json</c>).</summary>
    [FixtureFact("combat-ai-slots.json")]
    public void The_combat_map_grid_takes_six_cell_icons_as_pod_tpov_0135_04f4()
    {
        var root = Load("combat-ai-slots.json");
        var table = Convert.FromHexString(root.GetProperty("icon_cells").GetString()!);
        var bad = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16],
                new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
            var map = new CombatMap(tables) { PodIconCells = table };
            int i = 0;
            foreach (var s in k.GetProperty("slots").EnumerateArray())
            {
                i++;
                map.SetSlotPosition(i, s[0].GetInt32(), s[1].GetInt32());
                map.SetSlotSize(i, s[2].GetInt32());
            }
            map.SlotCount = i;
            map.Rebuild();
            var want = new byte[PodCombatGeometry.MapSize];
            foreach (var c in k.GetProperty("cells").EnumerateObject())
                want[int.Parse(c.Name)] = (byte)c.Value.GetInt32();
            for (int at = 0; at < CombatArena.Width * CombatArena.Height; at++)
                if (map.SlotAt(at % CombatArena.Width, at / CombatArena.Width) != want[at])
                {
                    bad.Add($"case {n}: square {at}");
                    break;
                }
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0130:01a0</c> / PoD <c>tpov_0130:0247</c> (and the sign PoD <c>tpov_0130:0000</c>), the line (<see cref="FightSpells.CotabLine"/>): every step's
    /// answer, square, distance and direction (DS:3DAE).</summary>
    [FixtureFact("combat-map-dirs.json")]
    public void The_line_matches_pod_tpov_0130_01a0_0247()
    {
        var root = Load("combat-map-dirs.json");
        var bad = new List<string>();
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var a = Args(k);
            var line = new FightSpells.CotabLine(a[0], a[1], a[2], a[3]);
            foreach (var s in k.GetProperty("steps").EnumerateArray())
            {
                bool moved = line.Step();
                string want = $"{s[0].GetInt32() != 0} {s[1].GetInt32()} {s[2].GetInt32()} {s[3].GetInt32()} {s[4].GetInt32()}";
                string have = $"{moved} {line.Cx} {line.Cy} {line.Dist} {line.Dir}";
                if (want != have)
                {
                    bad.Add($"{string.Join(',', a)}: want {want}, got {have}");
                    break;
                }
            }
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0135:08bf</c>, the view scroll (<see cref="PodCombatView.Scroll"/>): the answer, the origin
    /// after and the tile and offset calls in order.</summary>
    [FixtureFact("combat-map-view.json")]
    public void The_view_scroll_matches_pod_tpov_0135_08bf()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var k in Load("combat-map-view.json").GetProperty("cases").EnumerateArray())
        {
            n++;
            var arena = new CombatArena();
            arena.Bytes[2] = (byte)k.GetProperty("origin")[0].GetInt32();
            arena.Bytes[3] = (byte)k.GetProperty("origin")[1].GetInt32();
            var a = Args(k);
            var log = new List<string>();
            bool got = PodCombatView.Scroll(arena, (byte)a[2], a[1], a[0], (y, x, row, col) => log.Add($"tile {y} {x} {row} {col}"),
                () => log.Add("offsets"));
            string want = $"{k.GetProperty("result").GetInt32() != 0} {k.GetProperty("origin_after")[0]} {k.GetProperty("origin_after")[1]}";
            string have = $"{got} {arena.Bytes[2]} {arena.Bytes[3]}";
            if (want != have || !WantLog(k).SequenceEqual(log))
                bad.Add($"case {n}: want {want}, got {have}");
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }

    /// <summary>PoD <c>tpov_0135:0805</c>, an icon in the view (<see cref="PodCombatView.IconInView"/>) with the slot
    /// search PoD <c>tpov_0135:0d1a</c> and the in-view test PoD <c>tpov_0135:07d4</c>.</summary>
    [FixtureFact("combat-map-inview.json")]
    public void The_icon_in_view_matches_pod_tpov_0135_0805()
    {
        var root = Load("combat-map-inview.json");
        var cells = Convert.FromHexString(root.GetProperty("icon_cells").GetString()!);
        var bad = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var s = k.GetProperty("slots")[k.GetProperty("who").GetInt32()];
            bool got = PodCombatView.IconInView(k.GetProperty("all").GetInt32() != 0, k.GetProperty("who").GetInt32() + 1,
                s[0].GetInt32(), cells, (byte)s[1].GetInt32(), (byte)s[2].GetInt32());
            if (got != (k.GetProperty("result").GetInt32() != 0))
                bad.Add($"case {n}: got {got}");
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad.Take(10)));
    }
}

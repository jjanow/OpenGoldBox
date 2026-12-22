using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's combat-map helpers against the program (tools/scripts/cok_c3_map_oracle.py, fixture
/// cok/program-v1.2/c3_map.json, s221 lane C3): the slot of a record <c>tpov_0116:0c43</c> (<see cref="CombatMap.Slot"/>),
/// its cell <c>:0bcb</c> / <c>:0bf3</c> (<see cref="CombatMap.Position"/>), its icon size <c>:0c1b</c>
/// (<see cref="CombatMap.IconSize"/>), the AI's direction <c>tpov_00e6:34e9</c>
/// (<see cref="CombatMap.DirectionTowardCotab(EclCharacter, EclCharacter?)"/> with <see cref="CombatMap.Cok"/>), a cell's
/// slot and terrain <c>tpov_0116:0493</c> (<see cref="CombatMap.Contents"/>) and the target sort <c>tpov_0111:0033</c>.
/// </summary>
public class CokCombatMapProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "c3_map.json");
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
                Skip = "needs the private fixture cok/program-v1.2/c3_map.json";
        }
    }

    /// <summary>An oracle fact that also reads the game's own tables.</summary>
    public sealed class OracleGameFactAttribute : FactAttribute
    {
        public OracleGameFactAttribute() => Skip = new OracleFactAttribute().Skip ?? (CokData.Present ? null : CokData.SkipReason);
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    private static CombatTables NoTables() => new(new byte[0x400], new byte[64], new byte[16], new byte[16],
        new byte[4], new byte[8], new byte[8], new byte[60]);

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    [OracleFact]
    public void Slot_cell_and_direction_match_tpov_00e6_34e9()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("dir").EnumerateArray())
        {
            var map = new CombatMap(NoTables()) { Cok = true };
            var sizes = Ints(c.GetProperty("sizes"));
            var places = c.GetProperty("places").EnumerateArray().Select(Ints).ToList();
            var recs = Enumerable.Range(0, places.Count + 1)
                .Select(_ => new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok)).ToList();
            for (int i = 0; i < places.Count; i++)
            {
                map.SetSlotCreature(i + 1, recs[i]);
                map.SetSlotPosition(i + 1, places[i][0], places[i][1]);
                map.SetSlotSize(i + 1, sizes[i]);
            }
            var s0 = Ints(c.GetProperty("slot0"));
            map.SetSlotPosition(0, s0[0], s0[1]);
            var ex = Ints(c.GetProperty("extra"));
            map.SetSlotPosition(places.Count + 1, ex[0], ex[1]);
            map.SlotCount = c.GetProperty("count").GetInt32();
            var per = c.GetProperty("per").EnumerateArray().Select(Ints).ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                var (x, y) = map.Position(recs[i]);
                // A record with no slot reads slot 0's size byte, which is the slot count DS:6242 itself in the program;
                // the port keeps the count apart (SlotCount), so the size is compared for slotted records only.
                int slot = map.Slot(recs[i]);
                string got = $"{slot},{x & 0xFF},{y & 0xFF},{(slot > 0 ? map.IconSize(recs[i]) : per[i][3])}";
                string want = string.Join(",", per[i]);
                if (got != want)
                    fails.Add($"case {n} rec {i}: slot,x,y,size {got} vs {want}");
            }
            foreach (var p in c.GetProperty("pairs").EnumerateArray().Select(Ints))
            {
                int d = map.DirectionTowardCotab(recs[p[0]], recs[p[1]]);
                if (d != p[2])
                    fails.Add($"case {n} {map.Position(recs[p[0]])} -> {map.Position(recs[p[1]])}: {d} vs {p[2]}");
            }
            n++;
        }
        Assert.True(n >= 300, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Cell_contents_match_tpov_0116_0493()
    {
        var cell = Root.Value.GetProperty("cell");
        var map = new CombatMap(NoTables()) { Cok = true };
        Convert.FromHexString(cell.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var grid = Convert.FromHexString(cell.GetProperty("grid").GetString()!);
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.SetSlotAt(x, y, grid[y * CombatArena.Width + x]);
        int n = 0;
        var fails = new List<string>();
        foreach (var t in cell.GetProperty("cases").EnumerateArray().Select(Ints))
        {
            var (slot, terrain) = map.Contents(t[0], t[1]);
            if (slot != t[2] || terrain != t[3])
                fails.Add($"({t[0]},{t[1]}): {slot},{terrain} vs {t[2]},{t[3]}");
            n++;
        }
        Assert.True(n >= 300, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Target_sort_matches_tpov_0111_0033()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("sort").EnumerateArray())
        {
            var map = new CombatMap(NoTables()) { Cok = true };
            map.SetTargets(c.GetProperty("before").EnumerateArray().Select(Ints)
                .Select(e => new CombatMap.Target(e[0], e[1], e[2])).ToList());
            map.SortTargets();
            string got = string.Join(" ", map.Targets.Select(t => $"{t.Slot},{t.Dist},{t.Dir}"));
            string want = string.Join(" ", c.GetProperty("after").EnumerateArray().Select(Ints).Select(e => string.Join(",", e)));
            if (got != want)
                fails.Add($"case {n}: {got} vs {want}");
            n++;
        }
        Assert.True(n >= 300, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    /// <summary>The round start's cast test <c>tpov_0088:0000</c> (<see cref="CombatMap.CastBlockedCok"/>): the probe
    /// at the creature's own cells with one byte for slot and terrain; byte 2 of the result is the 0x1E flag.</summary>
    [OracleGameFact]
    public void Cast_block_matches_tpov_0088_0000_probe()
    {
        var kit = CokFight.Kit(CokData.Open())!;
        int n = 0, blocked = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("cast").EnumerateArray())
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
            bool want = c.GetProperty("result")[2].GetInt32() != 0;
            if (map.CastBlockedCok(all[0]) != want)
                fails.Add($"case {n}: want {want}");
            blocked += want ? 1 : 0;
            n++;
        }
        Assert.True(n >= 300 && blocked > 20, $"only {n} cases, {blocked} blocked");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }
}

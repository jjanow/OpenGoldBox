using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>CoK's gate-in handler 76 (tpov_0065:272a) against the program (tools/scripts/cok_effects_d6_oracle.py;
/// docs/re/cok-effects.md section 2), and its fixed original bugs (docs/re/original-bugs.md "CoK gate-in").</summary>
public class CokEffectsD6Tests
{
    private static readonly string? File_ = CokOracleTests.Find("effects_d6.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effects_d6.json";
        }
    }

    private static CombatMap NewMap() => new(new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64],
        new byte[16], new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]));

    private static EclCharacter Rec() => new(new byte[0x199], 0x199, CreatureLayout.Cok);

    [OracleFact]
    public void Gate_in_matches_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var dirs = root.GetProperty("dirs").EnumerateArray().Select(d => d.EnumerateArray().Select(x => (sbyte)(byte)x.GetInt32()).ToArray()).ToArray();
        for (int d = 0; d < 8; d++)
        {
            Assert.Equal(dirs[0][d], CombatTables.DirDx[d]);
            Assert.Equal(dirs[1][d], CombatTables.DirDy[d]);
        }
        int n = 0, compared = 0, gated = 0;
        foreach (var t in root.GetProperty("trials").EnumerateArray())
        {
            n++;
            if (t.GetProperty("bug").GetBoolean())
                continue; // the program gates a creature that is not waiting there: original bug, fixed
            var recs = t.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToArray();
            var c = recs[t.GetProperty("c").GetInt32()];
            EffectHandlers.AddEffect(c, 0x4C, 0, 0, false);
            var map = NewMap();
            var terrain = Convert.FromHexString(t.GetProperty("terrain").GetString()!);
            for (int y = 0; y < 25; y++)
                for (int x = 0; x < 50; x++)
                    map.Arena[x, y] = terrain[y * 50 + x];
            var slots = t.GetProperty("slots").EnumerateArray().Select(s => s.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToArray();
            map.SlotCount = slots.Length;
            for (int k = 0; k < slots.Length; k++)
            {
                map.SetSlotCreature(k + 1, k < recs.Length ? recs[k] : Rec());
                map.SetSlotPosition(k + 1, slots[k][0], slots[k][1]);
                map.SetSlotSize(k + 1, slots[k][2]);
            }
            map.Rebuild();
            var outObj = t.GetProperty("out");
            var calls = outObj.GetProperty("calls").EnumerateArray().Select(x => x.EnumerateArray().ToArray()).ToList();
            var answers = new Queue<bool>(calls.Where(x => x[0].GetString() == "gate").Select(x => x[4].GetInt32() != 0));
            var got = new List<string>();
            var fx = new EffectHandlers(_ => 0)
            {
                Cotab = true, Cok = true, InCombat = true, CurrentCharacter = () => c, List = () => recs, Geometry = map,
                CokGateSeam = (f, hp, text) =>
                {
                    Assert.Equal(CokD5Texts.GatesIn, text);
                    got.Add($"gate {Array.IndexOf(recs, f)} {hp}");
                    return answers.Dequeue();
                },
            };

            fx.CallHandler(76, c, null, false);

            var want = calls.Where(x => x[0].GetString() == "gate").Select(x => $"gate {x[1].GetInt32()} {x[2].GetInt32()}").ToList();
            Assert.True(want.SequenceEqual(got),
                $"trial {n - 1}: gates\n want {string.Join(" | ", want)}\n got  {string.Join(" | ", got)}");
            bool removed = calls.Any(x => x[0].GetString() == "remove");
            if (removed)
                Assert.Equal(0x4C, calls.Single(x => x[0].GetString() == "remove")[2].GetInt32());
            Assert.Equal(removed, EffectHandlers.FindEffect(c, 0x4C) is null);
            var after = outObj.GetProperty("slots").EnumerateArray().Select(s => s.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToArray();
            for (int k = 0; k < slots.Length; k++)
            {
                var (x, y) = map.SlotPosition(k + 1);
                Assert.True(after[k][0] == (byte)x && after[k][1] == (byte)y && after[k][2] == map.SlotSize(k + 1),
                    $"trial {n - 1} slot {k + 1}: want {string.Join(",", after[k])} got {x},{y},{map.SlotSize(k + 1)}");
            }
            compared++;
            if (got.Count > 0)
                gated++;
        }
        Assert.Equal(300, n);
        Assert.True(compared > 250 && gated > 80, $"{compared} compared, {gated} gated");
    }

    [Fact]
    public void Off_map_cell_is_skipped_not_hung()
    {
        // Original bug, fixed: the program does not advance the direction on a cell off the map and hangs; a foe at
        // (0, 0) has five such cells, the creature waiting comes in on the first one inside.
        var c = Rec();
        var foe = Rec();
        var wait = Rec();
        c[0x62] = 20;
        c[0x197] = 3;
        foe[0x18A] = 1;
        wait[0x188] = EffectHandlers.CokWaiting;
        wait[0x62] = 33;
        EffectHandlers.AddEffect(c, 0x4C, 0, 0, false);
        var map = NewMap();
        for (int y = 0; y < 25; y++)
            for (int x = 0; x < 50; x++)
                map.Arena[x, y] = 0x17;
        map.SlotCount = 3;
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, foe);
        map.SetSlotPosition(2, 0, 0);
        map.SetSlotSize(2, 1);
        map.SetSlotCreature(3, wait);
        map.Rebuild();
        var got = new List<(EclCharacter, byte)>();
        var fx = new EffectHandlers(_ => 0)
        {
            Cotab = true, Cok = true, InCombat = true, List = () => [c, foe, wait], Geometry = map,
            CokGateSeam = (f, hp, _) => { got.Add((f, hp)); return true; },
        };

        fx.CallHandler(76, c, null, false);

        Assert.Equal([(wait, (byte)33)], got);
        Assert.NotEqual((0, 0), map.SlotPosition(3));
        Assert.Null(EffectHandlers.FindEffect(c, 0x4C));
    }

    [Fact]
    public void Failed_gate_at_the_end_gates_nobody_else()
    {
        // Original bug, fixed: after a failed gate-in with no creature waiting after it, the program goes on gating
        // the creature its walk stopped on (here the foe, which would come in at full HP); the port stops.
        var c = Rec();
        var foe = Rec();
        var wait = Rec();
        c[0x62] = 20;
        foe[0x18A] = 1;
        wait[0x188] = EffectHandlers.CokWaiting;
        var map = NewMap();
        for (int y = 0; y < 25; y++)
            for (int x = 0; x < 50; x++)
                map.Arena[x, y] = 0x17;
        map.SlotCount = 3;
        map.SetSlotCreature(1, c);
        map.SetSlotPosition(1, 5, 5);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, foe);
        map.SetSlotPosition(2, 20, 12);
        map.SetSlotSize(2, 1);
        map.SetSlotCreature(3, wait);
        map.Rebuild();
        var got = new List<EclCharacter>();
        var fx = new EffectHandlers(_ => 0)
        {
            Cotab = true, Cok = true, InCombat = true, List = () => [c, wait, foe], Geometry = map,
            CokGateSeam = (f, _, _) => { got.Add(f); return false; },
        };

        fx.CallHandler(76, c, null, false);

        Assert.Equal([wait], got);
    }

    [Fact]
    public void At_half_hp_or_more_nothing_happens()
    {
        var c = Rec();
        c[0x62] = 20;
        c[0x197] = 10;
        EffectHandlers.AddEffect(c, 0x4C, 0, 0, false);
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, InCombat = true, List = () => [c], Geometry = NewMap() };

        fx.CallHandler(76, c, null, false);

        Assert.NotNull(EffectHandlers.FindEffect(c, 0x4C));
        Assert.DoesNotContain(fx.Diagnostics, d => d.StartsWith("Missing"));
    }
}

using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's combat view and square routines of unit <c>tpov_0135</c> (<see cref="PodCombatSquares"/>, docs/re/pod-combat-ai.md
/// section 13) against the program run under emulation: <c>tools/scripts/pod_combat_view_oracle.py</c>, private
/// fixtures <c>pod/program-v1.10/combat-view-*.json</c> (made-up fights; the program's answers and the world after:
/// view origin, squares, slots, screen offsets, bodies, combat records and the downed sound). The program's drawing
/// calls in the fixtures are not compared (backlog step 18b merge step 10: the screen is the shell's); the routines
/// that only draw (tile <c>:010a</c>, square <c>:0429</c>, cursor <c>:02ac</c>, redraw <c>:067c</c>) are not ported.
/// </summary>
public class PodCombatViewProgramTests
{
    private static JsonElement Load(string name) => JsonDocument.Parse(File.ReadAllText(Find(name)!)).RootElement;

    /// <summary>The downed sounds started (root:5a00 in the program's log).</summary>
    private sealed class Log
    {
        public List<string> Lines { get; } = [];
    }

    private sealed record World(PodCombatSquares Screen, CombatMap Map, List<EclCharacter> Creatures,
        List<CombatRecord> Combats, Log Log, byte[] Before);

    private static World Build(JsonElement root, JsonElement k)
    {
        var terrain = Convert.FromHexString(root.GetProperty("terrain").GetString()!);
        var tables = new CombatTables(terrain, new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8],
            new byte[60]);
        var map = new CombatMap(tables) { PodIconCells = Convert.FromHexString(root.GetProperty("icon_cells").GetString()!) };
        var a = k.GetProperty("arena");
        var o = a.GetProperty("origin");
        var cur = a.GetProperty("cursor");
        map.Arena.Bytes[2] = (byte)o[0].GetInt32();
        map.Arena.Bytes[3] = (byte)o[1].GetInt32();
        map.Arena.Bytes[4] = (byte)cur[0].GetInt32();
        map.Arena.Bytes[5] = (byte)cur[1].GetInt32();
        map.Arena.LineMode = (byte)a.GetProperty("mode").GetInt32();
        byte ground = (byte)a.GetProperty("ground").GetInt32();
        for (int x = 0; x < CombatArena.Width; x++)
            for (int y = 0; y < CombatArena.Height; y++)
                map.Arena[x, y] = ground;
        foreach (var s in a.GetProperty("squares").EnumerateArray())
            map.Arena[s[0].GetInt32(), s[1].GetInt32()] = (byte)s[2].GetInt32();
        var crs = new List<EclCharacter>();
        var combats = new List<CombatRecord>();
        foreach (var c in k.GetProperty("creatures").EnumerateArray())
        {
            var rec = new byte[0x1FE];
            rec[PodCombatSquares.IconField] = (byte)c.GetProperty("icon").GetInt32();
            rec[PodCombatSquares.SizeField] = (byte)c.GetProperty("size").GetInt32();
            rec[PodCombatSquares.StatusField] = (byte)c.GetProperty("status").GetInt32();
            rec[PodCombatSquares.InPlayField] = (byte)c.GetProperty("inPlay").GetInt32();
            crs.Add(new EclCharacter(rec, 0x1FE, CreatureLayout.Pod));
            var comb = new CombatRecord();
            PodCombatRecord.Load(comb, c.GetProperty("combat").EnumerateArray().Select(b => (byte)b.GetInt32()).ToArray());
            combats.Add(comb);
        }
        int n = 0;
        foreach (var s in k.GetProperty("slots").EnumerateArray())
        {
            n++;
            map.SetSlotCreature(n, crs[s[0].GetInt32()]);
            map.SetSlotPosition(n, s[1].GetInt32(), s[2].GetInt32());
            map.SetSlotSize(n, s[3].GetInt32());
        }
        map.SlotCount = n;
        foreach (var b in k.GetProperty("bodies").EnumerateArray())
            map.Bodies.Add(b[0].GetInt32() is var w and >= 0
                ? new CombatMap.Body(crs[w], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32())
                : null);
        foreach (var cl in k.GetProperty("clouds").EnumerateArray())
        {
            var cloud = new CotabCloud { Caster = crs[0], X = cl.GetProperty("x").GetInt32(), Y = cl.GetProperty("y").GetInt32() };
            for (int i = 0; i < 9; i++)
            {
                cloud.Under[i + 1] = (byte)cl.GetProperty("under")[i].GetInt32();
                cloud.Used[i + 1] = cl.GetProperty("used")[i].GetInt32() != 0;
            }
            map.PodClouds.Add(cloud);
        }
        var log = new Log();
        var screen = new PodCombatSquares(map, c => combats[crs.IndexOf(c)], () => log.Lines.Add("sound"))
        {
            GameMode = (byte)k.GetProperty("mode").GetInt32(),
            Drawing = k.GetProperty("draw").GetInt32() != 0,
        };
        screen.RebuildSlotMap();
        return new World(screen, map, crs, combats, log, map.Arena.Bytes.ToArray());
    }

    private static string Expected(JsonElement w)
    {
        var lines = new List<string>
        {
            "header " + string.Join(' ', w.GetProperty("header").EnumerateArray().Select(v => v.GetInt32())),
            "changed " + string.Join(';', w.GetProperty("changed").EnumerateArray().Select(v => $"{v[0]},{v[1]},{v[2]}")),
            "slots " + string.Join(';', w.GetProperty("slots").EnumerateArray().Select(v => $"{v[0]},{v[1]},{v[3]}")),
            "count " + w.GetProperty("slotCount").GetInt32(),
            "screen " + string.Join(';', w.GetProperty("screen").EnumerateArray().Select(v => $"{v[0]},{v[1]}")),
            "bodies " + w.GetProperty("bodyCount").GetInt32() + " " +
            string.Join(';', w.GetProperty("bodies").EnumerateArray().Select(v => $"{v[0]},{v[1]},{v[2]},{v[3]}")),
            "combat " + string.Join(';', w.GetProperty("combat").EnumerateArray()
                .Select(v => string.Join(',', v.EnumerateArray().Select(b => b.GetInt32())))),
        };
        foreach (var l in w.GetProperty("log").EnumerateArray())
            if (l[0].GetString() == "sound")
                lines.Add("sound");
        return string.Join('\n', lines);
    }

    private static string Actual(World w, JsonElement k)
    {
        var m = w.Map;
        var after = m.Arena.Bytes;
        var changed = new List<string>();
        for (int i = 0; i < CombatArena.Width * CombatArena.Height; i++)
            if (after[7 + i] != w.Before[7 + i])
                changed.Add($"{i % CombatArena.Width},{i / CombatArena.Width},{after[7 + i]}");
        int caseSlots = k.GetProperty("slots").GetArrayLength();
        var slots = Enumerable.Range(1, caseSlots).Select(s =>
        {
            var (x, y) = m.SlotPosition(s);
            return $"{(byte)x},{(byte)y},{m.SlotSize(s)}";
        });
        var screen = Enumerable.Range(1, caseSlots).Select(s => $"{w.Screen.ScreenX[s]},{w.Screen.ScreenY[s]}");
        int shown = Math.Min(8, Math.Max(m.Bodies.Count, k.GetProperty("bodies").GetArrayLength()));
        var bodies = Enumerable.Range(1, shown).Select(i =>
        {
            var b = i <= m.Bodies.Count ? m.Bodies[i - 1] : null;
            return b is null ? "-1,0,0,0" : $"{w.Creatures.IndexOf(b.Creature)},{(byte)b.X},{(byte)b.Y},{b.Terrain}";
        });
        var lines = new List<string>
        {
            "header " + string.Join(' ', after.Take(7)),
            "changed " + string.Join(';', changed),
            "slots " + string.Join(';', slots),
            "count " + m.SlotCount,
            "screen " + string.Join(';', screen),
            "bodies " + m.Bodies.Count + " " + string.Join(';', bodies),
            "combat " + string.Join(';', w.Combats.Select(c => string.Join(',', PodCombatRecord.Raw(c)))),
        };
        lines.AddRange(w.Log.Lines);
        return string.Join('\n', lines);
    }

    private static void Run(string kind, Func<World, JsonElement, int[], int?> act)
    {
        var root = Load($"combat-view-{kind}.json");
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var w = Build(root, k);
            int[] args = k.TryGetProperty("args", out var a) ? a.EnumerateArray().Select(v => v.GetInt32()).ToArray() : [];
            int? result = act(w, k, args);
            if (k.TryGetProperty("result", out var r))
                Assert.True(r.GetInt32() == result, $"case {n}: result {result}, the program's {r.GetInt32()}");
            if (k.TryGetProperty("world", out var world))
            {
                var exp = Expected(world).Split('\n');
                var got = Actual(w, k).Split('\n');
                for (int i = 0; i < Math.Max(exp.Length, got.Length); i++)
                {
                    string e = i < exp.Length ? exp[i] : "(none)", g = i < got.Length ? got[i] : "(none)";
                    Assert.True(e == g, $"case {n} line {i}: expected [{e}] got [{g}]");
                }
            }
            n++;
        }
        Assert.Equal(300, n);
    }

    private static EclCharacter Who(World w, JsonElement k) => w.Creatures[k.GetProperty("who").GetInt32()];

    /// <summary>PoD tpov_0135:1602 (SotSB's direction) on squares and PoD tpov_0135:17f9 on two creatures' slots.</summary>
    [FixtureFact("combat-view-dir.json")]
    public void Direction_tpov_0135_1602_and_17f9_match_the_program()
    {
        var root = Load("combat-view-dir.json");
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var w = Build(root, k);
            var a = k.GetProperty("args").EnumerateArray().Select(v => (sbyte)(byte)v.GetInt32()).ToArray(); // ty, tx, y, x
            Assert.Equal(k.GetProperty("result").GetInt32(), PodCombatSquares.Direction(a[3], a[2], a[1], a[0]));
            var who = k.GetProperty("who");
            Assert.Equal(k.GetProperty("result2").GetInt32(),
                w.Screen.Direction(w.Creatures[who[1].GetInt32()], w.Creatures[who[0].GetInt32()]));
        }
    }

    /// <summary>PoD tpov_0135:14a9, the ground under a square (bodies and the cloud list DS:AE5D).</summary>
    [FixtureFact("combat-view-ground.json")]
    public void Ground_tpov_0135_14a9_matches_the_program() =>
        Run("ground", (w, _, a) => w.Map.GroundPod(a[1], a[0]));

    /// <summary>PoD tpov_0135:010a, one square's tile.</summary>
    [FixtureFact("combat-view-step.json")]
    public void Step_tpov_0135_0a4d_matches_the_program() =>
        Run("step", (w, _, a) => { w.Screen.Step(a[0], a[1], a[2], a[3]); return null; });

    /// <summary>PoD tpov_0135:0baf, a creature turned.</summary>
    [FixtureFact("combat-view-turn.json")]
    public void Turn_tpov_0135_0baf_matches_the_program() =>
        Run("turn", (w, k, a) => { w.Screen.Turn(a[0] != 0, (byte)a[1], (byte)a[2], Who(w, k)); return null; });

    /// <summary>PoD tpov_0135:141f, the view stepped to a creature with the cursor.</summary>
    [FixtureFact("combat-view-panel.json")]
    public void Panel_tpov_0135_141f_matches_the_program() =>
        Run("panel", (w, k, a) => { w.Screen.Panel((byte)a[0], (byte)a[1], Who(w, k)); return null; });

    /// <summary>PoD tpov_0135:0f14, a creature downed (the body laid).</summary>
    [FixtureFact("combat-view-down.json")]
    public void Down_tpov_0135_0f14_matches_the_program() =>
        Run("down", (w, k, _) => { w.Screen.Down(Who(w, k)); return null; });

    /// <summary>PoD tpov_0135:122b, a creature put on a square (its bodies taken up).</summary>
    [FixtureFact("combat-view-place.json")]
    public void Place_tpov_0135_122b_matches_the_program() =>
        Run("place", (w, k, a) => w.Screen.Place(a[0] != 0, (byte)a[1], (byte)a[2], Who(w, k)) ? 1 : 0);

    /// <summary>On a PoD map the older probes answer with PoD's scan PoD tpov_0135:0d94 (<see cref="CombatMap.ProbePod"/>,
    /// itself pinned by PodStepProgramTests): every creature of the place fixture's worlds, every direction.</summary>
    [FixtureFact("combat-view-place.json")]
    public void The_older_probes_follow_PoDs_scan_tpov_0135_0d94_on_a_PoD_map()
    {
        var root = Load("combat-view-place.json");
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            var w = Build(root, k);
            foreach (var c in w.Creatures)
                for (int dir = 0; dir <= 8; dir++)
                {
                    var p = w.Map.ProbePod(c, dir);
                    Assert.Equal((p.Slot, p.Terrain), w.Map.Probe(c, dir));
                    Assert.Equal(new CombatMap.CotabProbe(p.Slot, p.Terrain, p.Special == 0x1D, p.Special == 0x1C), w.Map.ProbeCotab(c, dir));
                    byte slot = 0, terrain = 0, stinking = 0, cloudkill = 0;
                    w.Map.ScanSotsb(c, dir, ref slot, ref terrain, ref stinking, ref cloudkill);
                    Assert.Equal((p.Slot, p.Terrain, p.Special == 0x1D, p.Special == 0x1C),
                        ((int)slot, (int)terrain, stinking == 1, cloudkill == 1));
                }
        }
    }
}

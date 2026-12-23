using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's spell routines of ids below 65 (<c>FightSpells.CotabLow.cs</c>, docs/re/cotab-spells.md §8 and §14)
/// against the program: the oracle's kind <c>lowroutine</c> (<c>tools/scripts/cotab_spell_oracle.py</c>) runs each
/// routine of the table DS:72BA on made-up creatures, with the race level limit <c>tpov_00ed:3138</c> answered from
/// the case and the class recalculation <c>tpov_00fe:03c6</c> logged.
/// </summary>
public partial class CotabSpellProgramTests
{
    /// <summary>Replays one routine case; the fails it finds go to <paramref name="fails"/>.</summary>
    private static void ReplayRoutine(JsonElement k, int n, List<string> fails, Action<Run>? setup = null)
    {
        CombatMap? map = k.TryGetProperty("cells", out _) ? new CombatMap(Kit.Value.Tables) : null;
        var r = Build(k, _ => map);
        int sp = r.Spell;
        var log = new List<string>();
        if (map is not null)
            SetUpMap(k, r, map, log);
        r.Spells.CotabAsProgram = true; // the program's way (Restoration past the experience table: the s112 fix off)
        var stops = k.TryGetProperty("script", out var script) && script.TryGetProperty("raceLimit", out var rl)
            ? rl.EnumerateArray().Select(x => x.GetInt32()).ToHashSet()
            : [];
        r.Effects.RaceLevelLimit = (c, cls) =>
        {
            log.Add($"raceLimit {r.All.IndexOf(c)} {cls}");
            return stops.Contains(cls);
        };
        r.Effects.LevelStats = c => log.Add($"levelStats {r.All.IndexOf(c)}");
        setup?.Invoke(r);
        foreach (var t in k.GetProperty("targets").EnumerateArray())
            r.Spells.Targets.Add(r.All[t.GetInt32()]);
        if (k.TryGetProperty("aim", out var aim))
            r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
        r.Effects.Cells.Spell = (byte)sp;
        r.Spells.Routine(sp, r.Current);
        string what = $"case {n} spell {sp} (tpov_00c2:{FightSpells.CotabRoutines[sp]:x4})";
        var res = r.Result;
        var g = res.GetProperty("g");
        if (r.Spells.Globals.Ds4844 != g[0].GetInt32() || r.Spells.Globals.Ds4845 != g[1].GetInt32())
            fails.Add($"{what}: DS:4CCD/4CCE {r.Spells.Globals.Ds4844}/{r.Spells.Globals.Ds4845} vs {g[0]}/{g[1]}");
        if (r.Effects.Cells.MultiTarget != res.GetProperty("multi").GetInt32())
            fails.Add($"{what}: DS:6FB7 {r.Effects.Cells.MultiTarget}");
        string want = string.Join(" | ", res.GetProperty("log").EnumerateArray()
            .Where(e => e[0].GetString() is "raceLimit" or "levelStats" or "terrain" or "flight")
            .Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))));
        if (map is not null)
            CompareMap(fails, what, k, r, map);
        if (string.Join(" | ", log) != want)
            fails.Add($"{what}: {string.Join(" | ", log)} vs {want}");
        Compare(fails, what, r);
    }

    /// <summary>A map case (the oracle's <c>low_map_setup</c>): the arena cells, the creatures on slots 1.., the bodies,
    /// the two cloud lists, VM $4BE6; Stinking Cloud's terrain checks logged; Dispel Magic with the program's cells.</summary>
    private static void SetUpMap(JsonElement k, Run r, CombatMap map, List<string> log)
    {
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, r.All[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        if (k.TryGetProperty("bodies", out var bodies))
            foreach (var b in bodies.EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(r.All[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32()));
        r.Effects.Geometry = map;
        foreach (var (key, list) in new[] { ("clouds1", r.Effects.CotabClouds), ("clouds2", r.Effects.CotabClouds2) })
            if (k.TryGetProperty(key, out var cl))
                foreach (var c in cl.EnumerateArray())
                {
                    var cloud = new CotabCloud
                    {
                        Caster = r.All[c.GetProperty("caster").GetInt32()], Index = c.GetProperty("index").GetInt32(),
                        X = (sbyte)(byte)c.GetProperty("x").GetInt32(), Y = (sbyte)(byte)c.GetProperty("y").GetInt32(),
                        DispelTried = c.GetProperty("tried").GetInt32() != 0,
                    };
                    var under = c.GetProperty("under").EnumerateArray().ToList();
                    var used = c.GetProperty("used").EnumerateArray().ToList();
                    for (int i = 1; i <= 9; i++)
                    {
                        cloud.Under[i] = (byte)under[i - 1].GetInt32();
                        cloud.Used[i] = used[i - 1].GetInt32() != 0;
                    }
                    list.Add(cloud);
                }
        r.Memory.StoreRaw(FightSpells.CotabFireballRangeCell,
            (ushort)(k.TryGetProperty("area1cc", out var a) ? a.GetInt32() : 1));
        r.Spells.CotabCloudTerrain = c => log.Add($"terrain {r.All.IndexOf(c)} 1");
        if (r.Spell is 51 or 60)
            r.Fight.State.Flight = f => log.Add($"flight {(sbyte)(byte)f.FromX} {(sbyte)(byte)f.FromY} {(sbyte)(byte)f.ToX} {(sbyte)(byte)f.ToY}");
        r.Spells.CotabDispelCellsAsProgram = true;
        r.Spells.CotabAsProgram = true; // Cloud Kill's one check per creature (the s108 fix) off
    }

    private static string CloudText(CotabCloud c, List<EclCharacter> all) =>
        $"{all.IndexOf(c.Caster)} {(byte)c.X},{(byte)c.Y} #{c.Index} t{(c.DispelTried ? 1 : 0)} " +
        string.Join(",", Enumerable.Range(1, 9).Select(i => c.Under[i])) + " " +
        string.Join("", Enumerable.Range(1, 9).Select(i => c.Used[i] ? "1" : "0"));

    private static void CompareMap(List<string> fails, string what, JsonElement k, Run r, CombatMap map)
    {
        var res = r.Result;
        string cells = Convert.ToHexString(map.Arena.Bytes.AsSpan(CombatArena.HeaderSize, 1250)).ToLowerInvariant();
        if (cells != res.GetProperty("cells").GetString())
            fails.Add($"{what}: arena cells differ");
        foreach (var (key, list) in new[] { ("clouds1", r.Effects.CotabClouds), ("clouds2", r.Effects.CotabClouds2) })
        {
            string got = string.Join(" | ", list.Select(c => CloudText(c, r.All)));
            string want = string.Join(" | ", res.GetProperty(key).EnumerateArray().Select(c =>
                $"{c.GetProperty("caster").GetInt32()} {c.GetProperty("x").GetInt32()},{c.GetProperty("y").GetInt32()} " +
                $"#{c.GetProperty("index").GetInt32()} t{c.GetProperty("tried").GetInt32()} " +
                string.Join(",", c.GetProperty("under").EnumerateArray().Select(x => x.GetInt32())) + " " +
                string.Join("", c.GetProperty("used").EnumerateArray().Select(x => x.GetInt32()))));
            if (got != want)
                fails.Add($"{what}: {key} {got} vs {want}");
        }
        string tg = string.Join(" ", r.Spells.Targets.Select(t => t is null ? -1 : r.All.IndexOf(t)));
        string tw = string.Join(" ", res.GetProperty("targetsAfter").EnumerateArray().Select(x => x.GetInt32()));
        if (r.Spell is 47 or 64 && tg != tw)
            fails.Add($"{what}: targets {tg} vs {tw}");
        if (r.Spell == 83 && res.TryGetProperty("slots", out var slots))
        {
            // Dimension Door's move: each slot's square and icon size after (DS:66BD + 4k)
            string sg = string.Join(" ", Enumerable.Range(1, slots.GetArrayLength()).Select(k =>
                $"{(byte)map.SlotPosition(k).X},{(byte)map.SlotPosition(k).Y}/{map.SlotSize(k)}"));
            string sw = string.Join(" ", slots.EnumerateArray().Select(s => $"{s[0].GetInt32()},{s[1].GetInt32()}/{s[3].GetInt32()}"));
            if (sg != sw)
                fails.Add($"{what}: slots {sg} vs {sw}");
        }
    }

    /// <summary>Every lowroutine case: the routine Core runs for the id (all of them modelled), with at least 8
    /// cases per id.</summary>
    [OracleFact]
    public void Low_routines_match_DS_72BA()
    {
        var fails = new List<string>();
        int n = 0;
        var perId = new SortedDictionary<int, int>();
        var notModelled = new SortedSet<int>();
        foreach (var k in Of("lowroutine"))
        {
            int sp = k.GetProperty("spell").GetInt32();
            perId[sp] = perId.GetValueOrDefault(sp) + 1;
            if (!Build(k).Spells.CotabModelled(sp))
            {
                notModelled.Add(sp);
                continue;
            }
            ReplayRoutine(k, n, fails);
            n++;
        }
        var bySpell = fails.Select(f => f.Split(' ')[3]).GroupBy(x => x).Select(g => $"{g.Key}:{g.Count()}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ; spells (fails): {string.Join(" ", bySpell)}\n" + string.Join("\n", fails.Take(40)));
        Assert.True(notModelled.Count == 0, "lowroutine cases of ids not modelled: " + string.Join(" ", notModelled));
        Assert.All(perId, p => Assert.True(p.Value >= 8, $"spell {p.Key}: only {p.Value} cases"));
        Assert.True(n >= 200, $"only {n} cases");
    }

    /// <summary>Curse's handlers of the effects these spells add where they differ from PoR's (Mirror Image 0x1C
    /// <c>tpov_0064:073f</c>, Animated 0x20 <c>:089e</c>), called directly on a made-up creature and record, with the
    /// program's Mirror Image count (<see cref="EffectHandlers.CotabMirrorAsProgram"/>).</summary>
    [OracleFact]
    public void Low_handlers_match_DS_6FC4()
    {
        var fails = new List<string>();
        int n = 0;
        var per = new Dictionary<int, int>();
        foreach (var k in Of("lowroutine-handler"))
        {
            var r = Build(k);
            byte id = (byte)k.GetProperty("handler").GetInt32();
            per[id] = per.GetValueOrDefault(id) + 1;
            var cells = k.GetProperty("cells");
            r.Effects.Cells.Spell = (byte)cells[0].GetInt32();
            r.Effects.Cells.MultiTarget = (byte)cells[1].GetInt32();
            r.Effects.Cells.Lock = (byte)cells[2].GetInt32();
            r.Effects.CotabMirrorAsProgram = r.Effects.MirrorAsProgram = true;
            var c = r.Current;
            r.Effects.CallHandler(id, c, c.Effects[k.GetProperty("node").GetInt32()], k.GetProperty("removed").GetInt32() != 0);
            Compare(fails, $"case {n} handler {id:X2}", r);
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ\n" + string.Join("\n", fails.Take(30)));
        Assert.True(per.GetValueOrDefault(0x1C) >= 8 && per.GetValueOrDefault(0x20) >= 8, "too few handler cases");
    }

    /// <summary>The Mirror Image fix (docs/re/original-bugs.md): an image lost takes 16 off the param (the image
    /// count in the high nibble) and the effect goes with the last image; the program takes 1 off the byte.</summary>
    [OracleFact]
    public void Mirror_image_loses_an_image_per_hit_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
            var node = EffectHandlers.AddEffect(c, 0x1C, 10, 0x25, true); // 2 images, casting level 5
            var fx = new EffectHandlers(_ => 2, Kit.Value.Names) { Cotab = true, CotabMirrorAsProgram = asProgram };
            fx.Cells.Spell = 15;
            fx.CallHandler(0x1C, c, node, false);
            Assert.Equal(asProgram ? 0x24 : 0x15, node[3]);
            fx.CallHandler(0x1C, c, node, false);
            Assert.Equal(asProgram, c.Effects.Count == 1);
        }
    }

    /// <summary>The weapon fix (docs/re/original-bugs.md): without a spell the program never lets an image take the hit;
    /// now it does. A spell at one target is taken either way, a spell over an area never; a die of 1 (draw 0) hits.</summary>
    [OracleFact]
    public void Mirror_image_takes_a_weapon_hit_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
            foreach (var (spell, multi, roll, taken) in new[]
                     { (0, 0, 2, !asProgram), (0, 1, 2, !asProgram), (0, 0, 0, false), (15, 0, 2, true), (15, 1, 2, false) })
            {
                var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
                var node = EffectHandlers.AddEffect(c, 0x1C, 10, 0x25, true); // 2 images, casting level 5
                var fx = new EffectHandlers(_ => (ushort)roll, Kit.Value.Names) { Cotab = true, MirrorAsProgram = asProgram };
                var fight = new FightState { PendingDamage = 7 };
                fx.Cells.Spell = (byte)spell;
                fx.Cells.MultiTarget = (byte)multi;
                fx.Trigger(5, c, fight); // the damage triggers, as a weapon hit runs them
                Assert.Equal((asProgram, spell, multi, roll, taken ? 0x15 : 0x25), (asProgram, spell, multi, roll, node[3]));
                Assert.Equal(taken ? 0 : 7, fight.PendingDamage);
            }
    }

    /// <summary>The Cloud Kill fix (decided s108, docs/re/original-bugs.md): each creature under the cloud gets one
    /// terrain check, in cell order; the program checks a creature over several cells once per cell. Every
    /// lowroutine case of spell 91: the program's checks with the repeats dropped.</summary>
    [OracleFact]
    public void Cloud_kill_checks_each_creature_once_with_the_fix()
    {
        int repeats = 0;
        foreach (var k in Of("lowroutine").Where(c => c.GetProperty("spell").GetInt32() == 91))
        {
            var map = new CombatMap(Kit.Value.Tables);
            var r = Build(k, _ => map);
            var log = new List<string>();
            SetUpMap(k, r, map, log);
            r.Spells.CotabAsProgram = false;
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                r.Spells.Targets.Add(r.All[t.GetInt32()]);
            var aim = k.GetProperty("aim");
            r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
            r.Effects.Cells.Spell = 91;
            r.Spells.Routine(91, r.Current);
            var program = r.Result.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "terrain")
                .Select(e => $"terrain {e[1].GetInt32()} {e[2].GetInt32()}").ToList();
            repeats += program.Count - program.Distinct().Count();
            Assert.Equal(program.Distinct(), log);
        }
        Assert.True(repeats >= 5, $"only {repeats} repeated checks in the program's cases");
    }

    /// <summary>The Dispel Magic fix (docs/re/original-bugs.md): a cloudkill (second list) whose west cell lies by the
    /// aimed square is dispelled; with the program's cells (DS:27D9 + i for both lists) its west, south-west and
    /// north-west cells are never matched and the cloud stays.</summary>
    [OracleFact]
    public void Dispel_magic_reaches_every_cloudkill_cell_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var rec = new byte[0x1A6];
            rec[0x109] = 20; // a cleric of level 20: chance 150 against a cloud caster with no magic-user level
            string hex = Convert.ToHexString(rec);
            var cells = new byte[1250];
            Array.Fill(cells, (byte)23);
            foreach (var (x, y) in new[] { (10, 10), (9, 10), (11, 10), (10, 9), (10, 11), (9, 9), (11, 9), (9, 11), (11, 11) })
                cells[y * 50 + x] = 0x1C;
            string json = $$"""
                {"kind":"lowroutine","spell":41,"current":0,"seed":7,"targets":[],"aim":[7,10],
                 "creatures":[{"record":"{{hex}}","effects":[],"items":[]},{"record":"{{hex}}","effects":["5b05001101"],"items":[]}],
                 "cells":"{{Convert.ToHexString(cells)}}","places":[[3,3,1],[20,20,1]],
                 "clouds2":[{"caster":1,"x":10,"y":10,"index":1,"tried":0,"under":[23,23,23,23,23,23,23,23,23],"used":[1,1,1,1,1,1,1,1,1]}]}
                """;
            using var doc = JsonDocument.Parse(json);
            var k = doc.RootElement;
            var map = new CombatMap(Kit.Value.Tables);
            var r = Build(k, _ => map);
            SetUpMap(k, r, map, []);
            r.All[1][CreatureField.Levels + 5] = 0;
            r.Spells.CotabDispelCellsAsProgram = asProgram;
            r.Spells.Aim = (8, 10);
            r.Effects.Cells.Spell = 41;
            r.Spells.Routine(41, r.Current);
            Assert.Equal(asProgram ? 1 : 0, r.Effects.CotabClouds2.Count);
            Assert.Equal(asProgram ? 1 : 0, r.All[1].Effects.Count);
        }
    }

    /// <summary>CoK's Dispel Magic (<c>tpov_00ba:320f</c>, hand reading): only 0x1E squares are tested (a cloudkill of
    /// Curse's second list on a 0x1C square stays), and the view is redrawn on the aim after each 0x1E square; with
    /// Curse's rules (<c>tpov_00c2:31e4</c>) both clouds go.</summary>
    [OracleFact]
    public void Cok_dispel_magic_tests_0x1e_squares_only()
    {
        foreach (bool cok in new[] { true, false })
        {
            var rec = new byte[0x1A6];
            // a cleric of level 20: chance 150 against a cloud caster with no magic-user level. The record is Curse's in both
            // runs, and both casting levels read the level by its field (+0x109 there).
            rec[0x109] = 20;
            string hex = Convert.ToHexString(rec);
            var cells = new byte[1250];
            Array.Fill(cells, (byte)23);
            cells[10 * 50 + 10] = 0x1E; // the aim (step 0)
            cells[10 * 50 + 9] = 0x1C;  // west of it (step 7)
            string json = $$"""
                {"kind":"lowroutine","spell":41,"current":0,"seed":7,"targets":[],"aim":[10,10],
                 "creatures":[{"record":"{{hex}}","effects":[],"items":[]},{"record":"{{hex}}","effects":["2805001101","5b05002101"],"items":[]}],
                 "cells":"{{Convert.ToHexString(cells)}}","places":[[3,3,1],[20,20,1]],
                 "clouds1":[{"caster":1,"x":10,"y":10,"index":1,"tried":0,"under":[23,23,23,23,23,23,23,23,23],"used":[1,1,1,1,1,1,1,1,1]}],
                 "clouds2":[{"caster":1,"x":9,"y":10,"index":2,"tried":0,"under":[23,23,23,23,23,23,23,23,23],"used":[1,1,1,1,1,1,1,1,1]}]}
                """;
            using var doc = JsonDocument.Parse(json);
            var k = doc.RootElement;
            var map = new CombatMap(Kit.Value.Tables);
            var r = Build(k, _ => map, cok);
            SetUpMap(k, r, map, []);
            r.All[1][CreatureField.Levels + 5] = 0;
            r.Spells.CotabDispelCellsAsProgram = false;
            var redraws = new List<(int, int)>();
            r.Spells.CokDispelRedrawSeen = (x, y) => redraws.Add((x, y));
            r.Spells.Aim = (10, 10);
            r.Effects.Cells.Spell = 41;
            r.Spells.Routine(41, r.Current);
            Assert.Empty(r.Effects.CotabClouds);
            Assert.Equal(cok ? 1 : 0, r.Effects.CotabClouds2.Count);
            Assert.Equal(cok ? [0x5B] : Array.Empty<byte>(), r.All[1].Effects.Select(e => e[0]).ToArray());
            Assert.Equal(cok ? [(10, 10)] : Array.Empty<(int, int)>(), redraws.ToArray());
        }
    }
}

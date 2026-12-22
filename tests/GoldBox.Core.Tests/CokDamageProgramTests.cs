using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>CoK's damage core whole against the program, its own dice included (tools/scripts/cok_damage_oracle.py, s227):
/// the damage tpov_00db:1db7 (with the magic resistance :04f3), the terrain :0dc3 (0x1D, the acid pool), out of play
/// :133c, the effect add :1285 and the death throes :2375. Compared: every record byte, combat record, effect chain,
/// slot size, body, arena cell, side count, the damage cells and the generator's end state.</summary>
public class CokDamageProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("damage.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/damage.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private sealed record Setup(EclCharacter[] Recs, EffectHandlers Fx, Fight Fight, CombatMap Map, TurboPascalRandom Rng,
        byte[] Cells);

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    private static Setup Lay(JsonElement t)
    {
        var recs = t.GetProperty("recs").EnumerateArray().Select(r =>
        {
            var b = new byte[0x199];
            foreach (var p in r.EnumerateArray())
                b[p[0].GetInt32()] = (byte)p[1].GetInt32();
            return new EclCharacter(b, 0x199, CreatureLayout.Cok);
        }).ToArray();
        var map = new CombatMap(Kit.Value.Tables) { Cok = true };
        var cells = Enumerable.Repeat((byte)23, 1250).ToArray();
        foreach (var p in t.GetProperty("cells").EnumerateArray())
            cells[p[0].GetInt32()] = (byte)p[1].GetInt32();
        foreach (var p in t.GetProperty("cellsat").EnumerateArray())
            cells[p[1].GetInt32() * 50 + p[0].GetInt32()] = (byte)p[2].GetInt32();
        cells.CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var places = t.GetProperty("places").EnumerateArray().Select(Ints).ToList();
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        for (int i = 0; i < places.Count; i++)
        {
            memory.Party.Members.Add(recs[i]);
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, places[i][0], places[i][1]);
            map.SetSlotSize(i + 1, places[i][2]);
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        var tp = new TurboPascalRandom(t.GetProperty("seed").GetUInt32());
        Func<ushort, ushort> rng = tp.Next;
        var fx = new EffectHandlers(rng) { Cotab = true, Cok = true, CotabRecalcObservedOnly = true };
        var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true };
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true, Spells = spells };
        map.State = fight.State;
        fight.State.Current = recs[0];
        fx.CokEquipment = _ => new byte[]?[13];
        fx.Attach(fight);
        fx.SpellTable = Kit.Value.Spells;
        fx.LeaveMap = c => map.Downed(c, fight.State);
        var pre = t.GetProperty("pre");
        fx.Cells.PendingEffect = (byte)pre.GetProperty("pending").GetInt32();
        fx.Cells.Spell = (byte)pre.GetProperty("spell").GetInt32();
        fight.State.DamageFlags = (byte)pre.GetProperty("flags").GetInt32();
        fight.State.PendingDamage = 0x55;
        var teams = Ints(t.GetProperty("teams"));
        fight.State.TeamCount[0] = (byte)teams[0];
        fight.State.TeamCount[1] = (byte)teams[1];
        for (int i = 0; i < recs.Length; i++)
        {
            Convert.FromHexString(t.GetProperty("combat")[i].GetString()!).CopyTo(fight.State.Record(recs[i]).Bytes, 0);
            recs[i].Effects.Clear();
            foreach (var e in t.GetProperty("chains")[i].EnumerateArray().Select(Ints))
                EffectHandlers.AddEffect(recs[i], (byte)e[0], (ushort)e[1], (byte)e[2], e[3] != 0);
        }
        foreach (int w in Ints(t.GetProperty("waiting")))
            fight.QueueCokDeathThroes(recs[w]);
        return new Setup(recs, fx, fight, map, tp, cells);
    }

    private static string Chain(IEnumerable<int[]> c) => string.Join(" ", c.Select(e => string.Join(",", e)));

    private static List<string> Got(Setup k, JsonElement t)
    {
        var o = new List<string>();
        for (int i = 0; i < k.Recs.Length; i++)
        {
            var before = new byte[0x199];
            foreach (var p in t.GetProperty("recs")[i].EnumerateArray())
                before[p[0].GetInt32()] = (byte)p[1].GetInt32();
            var r = k.Recs[i];
            o.Add($"rec {i} " + string.Join(" ", Enumerable.Range(0, 0x199)
                .Where(x => r.Record[x] != before[x] && x is not (>= 0x17F and < 0x187) and not (>= 0xE3 and < 0xE7))
                .Select(x => $"{x:x}={r.Record[x]:x}")));
            o.Add($"combat {i} " + Convert.ToHexString(k.Fight.State.Record(r).Bytes).ToLowerInvariant());
            o.Add($"chain {i} " + Chain(r.Effects.Select(e => new int[] { e[0], e[1] | e[2] << 8, e[3], e[4] })));
        }
        o.Add("sizes " + string.Join(",", k.Recs.Select((_, i) => k.Map.SlotSize(i + 1))));
        o.Add("bodies " + string.Join(" ", k.Map.Bodies.Select(b => $"{Array.IndexOf(k.Recs, b!.Creature)},{b.X},{b.Y},{b.Terrain}")));
        o.Add("arena " + string.Join(" ", Enumerable.Range(0, 1250)
            .Where(i => k.Map.Arena.Bytes[CombatArena.HeaderSize + i] != k.Cells[i])
            .Select(i => $"{i}={k.Map.Arena.Bytes[CombatArena.HeaderSize + i]}")));
        var s = k.Fight.State;
        o.Add($"cells teams {s.TeamCount[0]},{s.TeamCount[1]} pending {k.Fx.Cells.PendingEffect} damage {s.PendingDamage} "
            + $"flags {s.DamageFlags} waiting {k.Fight.CokDeathThroes.Count} seed {k.Rng.Seed}");
        return o;
    }

    private static List<string> Want(JsonElement t)
    {
        var o = new List<string>();
        var x = t.GetProperty("out");
        for (int i = 0; i < t.GetProperty("recs").GetArrayLength(); i++)
        {
            o.Add($"rec {i} " + string.Join(" ", x.GetProperty("recs")[i].EnumerateArray().Select(Ints)
                .Where(p => p[0] is not (>= 0xE3 and < 0xE7)).Select(p => $"{p[0]:x}={p[1]:x}")));
            o.Add($"combat {i} " + x.GetProperty("combat")[i].GetString());
            o.Add($"chain {i} " + Chain(x.GetProperty("chains")[i].EnumerateArray().Select(Ints)));
        }
        o.Add("sizes " + string.Join(",", Ints(x.GetProperty("sizes"))));
        o.Add("bodies " + string.Join(" ", x.GetProperty("bodies").EnumerateArray().Select(b => string.Join(",", Ints(b)))));
        o.Add("arena " + string.Join(" ", x.GetProperty("arena").EnumerateArray().Select(Ints).Select(p => $"{p[0]}={p[1]}")));
        var teams = Ints(x.GetProperty("teams"));
        int I(string n) => x.GetProperty(n).GetInt32();
        o.Add($"cells teams {teams[0]},{teams[1]} pending {I("pending")} damage {I("damage")} flags {I("flags")} "
            + $"waiting {I("waiting")} seed {x.GetProperty("seed").GetUInt32()}");
        return o;
    }

    private static void Check(string kind, int atLeast, Action<Setup, EclCharacter, int[]> run)
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var t in Root.Value.GetProperty("trials").EnumerateArray().Where(t => t.GetProperty("kind").GetString() == kind))
        {
            var k = Lay(t);
            run(k, k.Recs[t.GetProperty("who").GetInt32()], Ints(t.GetProperty("args")));
            var got = Got(k, t);
            var want = Want(t);
            var diff = want.Zip(got).Where(p => p.First != p.Second).Select(p => $"  want {p.First}\n  got  {p.Second}").ToList();
            if (diff.Count > 0)
                fails.Add($"{kind} {n} who {t.GetProperty("who")} args {t.GetProperty("args")} pre {t.GetProperty("pre")} "
                    + $"waiting {t.GetProperty("waiting")} chains {t.GetProperty("chains")}:\n" + string.Join("\n", diff));
            n++;
        }
        Assert.True(n >= atLeast, $"only {n} trials");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(6)));
    }

    [OracleFact]
    public void Damage_1db7_matches_the_program() => Check("dmg", 500, (k, c, a) =>
        k.Fx.NonWeaponDamage(c, (byte)a[0], (byte)a[1], a[2] != 0));

    [OracleFact]
    public void Terrain_0dc3_matches_the_program() => Check("terr", 300, (k, c, a) => k.Fx.TerrainCotab(c, a[0] != 0));

    [OracleFact]
    public void Out_of_play_133c_matches_the_program() => Check("out", 80, (k, c, a) =>
        new FightMoves(k.Map).PutOutOfPlay(k.Fight, c, (CreatureStatus)a[0]));

    [OracleFact]
    public void Add_effect_1285_matches_the_program() => Check("add", 40, (_, c, a) =>
        EffectHandlers.AddEffect(c, (byte)a[0], (ushort)a[1], (byte)a[2], a[3] != 0));

    [OracleFact]
    public void Death_throes_2375_match_the_program() => Check("throes", 200, (k, _, _) => k.Fight.RunCokDeathThroes());
}

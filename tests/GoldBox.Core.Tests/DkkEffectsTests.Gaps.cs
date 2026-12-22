using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// The branches of DKoK's effect handlers the random trials do not reach (a weapon in hand, near and far, items, effects the
/// creature or its enemy already has, outside a fight, on removal) and the engine routines of <c>tpov_00c5</c>: the dispatch
/// :0185, removal :01c6, the trigger of one id :0327, the attack roll :1010, the dice :1233, out of play :1308, every
/// invisibility :13d4, the cure :1479, the Strength codes :14d2 / :14fb / :154a, the recount :16d8 with worn items, the clouds
/// :213c / :21ec. tools/scripts/dkk_effects_oracle.py, more(). There the effect list runs for real in the program.
/// </summary>
public sealed partial class DkkEffectsTests
{
    private static int N(JsonElement t, string name) => t.GetProperty(name).GetInt32();
    private static byte[] H(JsonElement t, string name) => Convert.FromHexString(t.GetProperty(name).GetString()!);
    private static int[] Row(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];
    private static int[][] Rows(JsonElement e) => [.. e.EnumerateArray().Select(Row)];

    private static List<byte[]> Give(EclCharacter c, JsonElement nodes)
    {
        foreach (var n in Rows(nodes))
            c.Effects.Add([(byte)n[0], (byte)n[1], (byte)(n[1] >> 8), (byte)n[2], (byte)n[3], 0, 0, 0, 0]);
        return [.. c.Effects];
    }

    private static string List(EclCharacter c) => string.Join(" ", c.Effects.Select(e => $"{e[0]},{e[1] | e[2] << 8},{e[3]},{e[4]}"));
    private static string List(JsonElement nodes) => string.Join(" ", Rows(nodes).Select(n => string.Join(",", n)));

    /// <summary>The handler calls (id, removed, the record's parameter; -1 without a record).</summary>
    private static List<string> WatchHandlers(EffectHandlers fx, bool skipFirst = false)
    {
        var log = new List<string>();
        fx.HandlerObserver = (id, _, node, removed) =>
        {
            if (!skipFirst)
                log.Add($"{id} {(removed ? 1 : 0)} {(node is null ? -1 : node[3])}");
            skipFirst = false;
        };
        return log;
    }

    private static List<string> HandlerCalls(List<JsonElement[]> calls) =>
        [.. calls.Where(x => Name(x) == "handler").Select(x => $"{x[2]} {x[3]} {x[4]}")];

    private static CombatMap MapOf(params (EclCharacter C, int X, int Y)[] at)
    {
        var map = new CombatMap(Kit.Value!.Tables) { Cok = true, Dkk = true };
        for (int i = 0; i < 1250; i++)
            map.Arena.Bytes[CombatArena.HeaderSize + i] = 23;
        for (int i = 0; i < at.Length; i++)
        {
            map.SetSlotCreature(i + 1, at[i].C);
            map.SetSlotPosition(i + 1, at[i].X, at[i].Y);
            map.SetSlotSize(i + 1, 1);
        }
        map.SlotCount = at.Length + 1;
        map.Rebuild();
        return map;
    }

    private static Fight FightOf(CombatMap map, EffectHandlers fx, BaseItemTable? items = null, FightSpells? spells = null) =>
        new(new EclMemory(profile: EclProfiles.Dkk110), new EncounterState(), items ?? new BaseItemTable(new byte[16 * 128]), _ => 0,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true, Dkk = true, Spells = spells };

    private static string? Gap(JsonElement t)
    {
        int id = N(t, "id");
        var recs = Creatures(t);
        var (c, cur, other) = (recs[0], recs[1], recs[2]);
        var calls = Calls(t);
        var table = new BaseItemTable(H(t, "table")).WithCokTypes();
        var fx = Engine(calls, out var draws, N(t, "fight") == 5);
        var slots = new Dictionary<EclCharacter, byte[]?[]>();
        for (int i = 0; i < 3; i++)
        {
            Give(recs[i], t.GetProperty("have")[i]);
            slots[recs[i]] = new byte[]?[13];
            foreach (var it in t.GetProperty("items")[i].EnumerateArray())
            {
                var item = Convert.FromHexString(it[0].GetString()!);
                recs[i].Items.Add(item);
                if (it[1].GetInt32() is var slot and >= 0)
                    slots[recs[i]][slot] = item;
            }
        }
        var before = recs.Select(r => r.Record.ToArray()).ToArray();
        var had = recs.Select(r => r.Items.ToList()).ToArray();
        var current = recs[N(t, "current")];
        FightState f;
        FightSpells? spells = null;
        if (N(t, "fight") == 5 && id is 71 or 77 or 107)
        {
            var map = MapOf((c, 10, 10), (cur, 11, 10), (other, 16, 10));
            spells = new FightSpells(Kit.Value!.Spells, fx, _ => 0) { Cotab = true, Cok = true, Dkk = true };
            var fight = FightOf(map, fx, table, spells);
            fx.Attach(fight);
            f = fight.State;
            if (t.GetProperty("targets") is { ValueKind: JsonValueKind.Array } targets)
                spells.Targets.AddRange(Row(targets).Select(w => recs[w]));
        }
        else
        {
            fx.Geometry = new Near(N(t, "dist"));
            fx.PodUseFightState(f = new FightState());
        }
        fx.Items = table;
        fx.CokEquipment = who => slots[who];
        fx.CokWeapon = who => slots[who][0];
        fx.CurrentCharacter = () => current;
        fx.List = () => recs;
        fx.CokAround = _ => recs;
        f.Current = current;
        f.RoundCounter = (byte)N(t, "round");
        var rec = f.Record(c);
        rec.Other = other;
        byte[] combat = H(t, "combat"), cells = H(t, "cells"), node = H(t, "node");
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D)
                rec[k] = combat[k];
        foreach (int i in Modelled)
            Cell(fx, f, i, cells[i]);
        int lines = 0, recalcs = 0, falls = 0;
        fx.Event += (_, ev) => lines += ev is EffectEvent.StatusDone or EffectEvent.PanelRedrawn ? 0 : 1;
        fx.Recalculate = _ => recalcs++;
        fx.LeaveMap = _ => falls++;
        var hurt = new List<string>();
        var dropped = 0;
        fx.CokD4Trace = (n, who, a) =>
        {
            if (n == "damage")
                hurt.Add($"{Array.IndexOf(recs, who)} {a[0]} {((bool)a[2] ? 1 : 0)}");
            dropped += n is "drop" or "drop2" ? 1 : 0;
        };
        fx.CokD4DamageTraced = fx.CokHammerAsProgram = fx.NestedHandlersObservedOnly = true;
        var handlers = WatchHandlers(fx, skipFirst: true);
        var after = fx.CokCallHandlerVar((byte)id, c, node, N(t, "removed") == 1);

        if (fx.Diagnostics.FirstOrDefault() is { } diag)
            return "diagnostic: " + diag;
        if (draws.Count > 0)
            return $"{draws.Count} draws left";
        bool saved = calls.Any(x => Name(x) == "save"), rolled = calls.Any(x => Name(x) == "dice");
        byte[] want = H(t, "outcells");
        foreach (int i in Modelled)
            if (!(saved && i is 0 or 0x16 or 0x17 || rolled && i == 7) && Cell(fx, f, i) is var got && got != want[i])
                return $"DS:{0xBE6A + i:X4} {got} want {want[i]} (was {cells[i]})";
        if (Records(recs, before, t.GetProperty("out"), k => k >= Dos) is { } bad)
            return bad;
        byte[] wantCombat = H(t, "outcombat");
        if (!calls.Any(x => Name(x) == "end")) // the trapped end of the actions writes the record itself
            for (int k = 0; k < CombatRecord.Size; k++)
                if (k is < 0x0A or > 0x0D && wantCombat[k] != rec[k] && !(falls > 0 && k is 0 or 3 or 6 or 7))
                    return $"combat +0x{k:X} {rec[k]:X2} want {wantCombat[k]:X2}";
        if (!H(t, "outnode").SequenceEqual(node[..5]))
            return "node " + Convert.ToHexString(node);
        for (int i = 0; i < 3; i++)
        {
            if (List(recs[i]) is var mine && mine != List(t.GetProperty("after")[i]))
                return $"rec {i} effects {mine} want {List(t.GetProperty("after")[i])}";
            if (!recs[i].Items.Select(x => had[i].IndexOf(x)).Where(x => x >= 0).SequenceEqual(Row(t.GetProperty("left")[i])
                    .Except(calls.Where(x => Name(x) == "drop" && x[1].GetInt32() == i).Select(x => x[2].GetInt32()))))
                return $"rec {i} items";
        }
        if (Array.IndexOf(recs, after) != N(t, "var"))
            return $"creature {Array.IndexOf(recs, after)} want {N(t, "var")}";
        if (spells is not null && t.TryGetProperty("outtargets", out var ot) && !spells.Targets.Select(x => Array.IndexOf(recs, x)).SequenceEqual(Row(ot)))
            return "targets";
        var wantHurt = calls.Where(x => Name(x) == "damage").Select(x => $"{x[1]} {x[2]} {(x[4].GetInt32() != 0 ? 1 : 0)}").ToList();
        if (!hurt.SequenceEqual(wantHurt))
            return $"damage {string.Join("; ", hurt)} want {string.Join("; ", wantHurt)}";
        if (!handlers.SequenceEqual(HandlerCalls(calls)))
            return $"handlers {string.Join("; ", handlers)} want {string.Join("; ", HandlerCalls(calls))}";
        int count(params string[] names) => calls.Count(x => names.Contains(Name(x)));
        return recalcs != count("recalc") ? $"recalcs {recalcs}" : falls != count("falls") ? $"falls {falls}"
            : dropped != count("drop", "drop2") ? $"dropped {dropped}"
            : lines != count("line", "message", "healed", "07ba") ? $"lines {lines} want {count("line", "message", "healed", "07ba")}" : null;
    }

    [OracleFact]
    public void The_handlers_rare_branches_match_the_program() => AllMatch("gaps", 716, t => Gap(t) is { } why ? $"id {N(t, "id")}: {why}" : null);

    /// <summary>67 and 68 drain the carrier's other creature by one level and two.</summary>
    [OracleFact]
    public void The_draining_touches_match_the_program() => AllMatch("through", 80, t => Drain(t, true, (byte)N(t, "id")));

    [OracleFact]
    public void The_dispatch_runs_the_id_or_the_item_power() => AllMatch("dispatch", 24, t =>
    {
        var c = Creatures(t)[0];
        var before = c.Record.ToArray();
        var fx = Engine(Calls(t), out _, inCombat: false);
        fx.CallHandler(N(t, "power") != 0 ? fx.ItemPowerId : (byte)N(t, "id"), c, new byte[EclCharacter.ItemRecordSize], false);
        return Records([c], [before], t.GetProperty("out"), k => k >= Dos);
    });

    [OracleFact]
    public void A_status_outside_a_fight_matches_the_program() => AllMatch("fate", 40, t =>
    {
        var c = Creatures(t)[0];
        var before = c.Record.ToArray();
        Engine(Calls(t), out _, inCombat: false).InflictStatus(c, (byte)N(t, "status"), EffectEvent.EffectGained);
        return Records([c], [before], t.GetProperty("out"), k => k >= Dos);
    });

    [OracleFact]
    public void The_recount_with_worn_items_matches_the_program() => AllMatch("worn", 808, t =>
    {
        var c = Creatures(t)[0];
        c.Items.AddRange(t.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
        Give(c, t.GetProperty("have"));
        var before = c.Record.ToArray();
        var fx = Engine(Calls(t), out _);
        CokAbilities.Recalculate(N(t, "ability"), c, CokAbilities.ClassLevels(Ds.Value, KrynnTables.Dkk), fx, asProgram: true);
        return Records([c], [before], t.GetProperty("out"), k => k >= Dos)
            ?? (List(c) != List(t.GetProperty("after")) ? $"effects {List(c)} want {List(t.GetProperty("after"))}" : null);
    });

    [OracleFact]
    public void Removing_effects_matches_the_program() => AllMatch("removal", 300, t =>
    {
        var c = Creatures(t)[0];
        var nodes = Give(c, t.GetProperty("have"));
        var before = c.Record.ToArray();
        var calls = Calls(t);
        var fx = Engine(calls, out _);
        fx.HandlersObservedOnly = true;
        fx.CotabClassLevels = CokAbilities.ClassLevels(Ds.Value, KrynnTables.Dkk);
        var handlers = WatchHandlers(fx);
        int lines = 0;
        bool al = false;
        if (t.GetProperty("what").GetString() is var what && what == "remove")
            fx.RemoveEffect(c, (byte)N(t, "id"), N(t, "given") is var g and >= 0 ? nodes[g] : null);
        else if (what == "unseen")
            fx.RemoveInvisibility(c);
        else
        {
            var spells = new FightSpells(Kit.Value!.Spells, fx, _ => 0) { Cotab = true, Cok = true, Dkk = true };
            spells.Event += (_, _, ev) => lines += ev == EffectEvent.SpellEffectRemoved ? 1 : 0;
            al = spells.RemoveWithMessage(c, (byte)N(t, "id"));
        }
        return Records([c], [before], t.GetProperty("out"), k => k >= Dos)
            ?? (List(c) != List(t.GetProperty("after")) ? $"{what} effects {List(c)} want {List(t.GetProperty("after"))}"
                : !handlers.SequenceEqual(HandlerCalls(calls)) ? $"{what} handlers {string.Join("; ", handlers)}"
                : (al ? 1 : 0) != N(t, "al") || lines != calls.Count(x => Name(x) == "line") ? $"{what} answer {al}, lines {lines}" : null);
    });

    private sealed class Reach(EclCharacter[] recs, int[] reach, List<string> log) : IFightAuraRange
    {
        public bool InAuraRange(EclCharacter carrier, EclCharacter creature, int range)
        {
            int k = Array.IndexOf(recs, carrier);
            log.Add($"area {k} {range}");
            return reach[k] != 0;
        }
    }

    /// <summary>300 random ones, then every id from 1 to 121 with other carriers outside a fight: the four auras.</summary>
    [OracleFact]
    public void The_trigger_of_one_effect_matches_the_program() => AllMatch("aura", 421, t =>
    {
        var recs = Creatures(t);
        for (int i = 0; i < recs.Length; i++)
            Give(recs[i], t.GetProperty("have")[i]);
        var log = new List<string>();
        var fx = Engine([], out _, N(t, "fight") == 5);
        fx.List = () => recs;
        fx.HandlersObservedOnly = true;
        fx.AuraRange = new Reach(recs, Row(t.GetProperty("reach")), log);
        fx.HandlerObserver = (id, who, node, removed) => log.Add($"handler {Array.IndexOf(recs, who)} {id} {(removed ? 1 : 0)} {node![3]}");
        fx.TriggerEffect(recs[N(t, "who")], (byte)N(t, "id"));
        var want = Calls(t).Select(x => string.Join(" ", x.Select(v => v.ToString()))).ToList();
        return log.SequenceEqual(want) && fx.Diagnostics.Count == 0 ? null : $"{string.Join("; ", log)} want {string.Join("; ", want)}";
    });

    private sealed class Classes(EclCharacter[] recs, Queue<int> moves, List<string> log) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int m = moves.Dequeue();
            log.Add($"class {Array.IndexOf(recs, c)} {trigger} {m}");
            if (m >= 0)
                fight.AttackRoll = unchecked((sbyte)m);
        }

        public void Removed(EclCharacter c, byte[] effect)
        {
        }
    }

    [OracleFact]
    public void The_attack_roll_matches_the_program() => AllMatch("attack", 300, t =>
    {
        var recs = Creatures(t);
        var calls = Calls(t);
        recs[0].Effects.Add([FightRules.InvisibilityEffect, 0, 0, 255, 0, 0, 0, 0, 0]);
        var log = new List<string>();
        int roll = calls.First(x => Name(x) == "dice")[3][0].GetInt32();
        var fight = new Fight(new EclMemory(profile: EclProfiles.Dkk110), new EncounterState(), new BaseItemTable(new byte[16 * 128]),
            _ => (ushort)(roll - 1), new EndActionsController(), null!, new Classes(recs, new Queue<int>(Row(t.GetProperty("moves"))), log))
            { Program = FightProgram.Cotab, Cok = true, Dkk = true };
        // the program's two offsets into the area [DS:8C31], as script cells
        int[] at = Row(t.GetProperty("cells"));
        if ((Fight.CotabMonsterThac0Cell, Fight.CotabPartyThac0Cell) != (0x7C00 + at[0], 0x7C00 + at[1]))
            return $"the cells {Fight.CotabMonsterThac0Cell:X4} {Fight.CotabPartyThac0Cell:X4}";
        fight.Memory.Write(Fight.CotabMonsterThac0Cell, (ushort)N(t, "monsters"));
        fight.Memory.Write(Fight.CotabPartyThac0Cell, (ushort)N(t, "party"));
        bool hit = fight.AttackRollCotab(recs[0], recs[1], (byte)N(t, "ac"));
        var want = calls.Where(x => Name(x) == "class").Select(x => $"class {x[1]} {x[2]} {x[3]}");
        return hit != (N(t, "al") == 1) || (byte)fight.State.AttackRoll != N(t, "roll") ? $"hit {hit} roll {fight.State.AttackRoll}"
            : !log.SequenceEqual(want) ? string.Join("; ", log) : List(recs[0]) != List(t.GetProperty("after")) ? "still unseen" : null;
    });

    [OracleFact]
    public void Dice_match_the_program() => AllMatch("dice", 200, t =>
    {
        var rng = new TurboPascalRandom((uint)t.GetProperty("seed").GetInt64());
        var fx = new EffectHandlers(rng.Next) { Cotab = true, Cok = true, Dkk = true };
        var f = new FightState { DamageDice = 0 };
        fx.PodUseFightState(f);
        byte al = N(t, "plain") != 0 ? FightRules.Dice(rng.Next, (byte)N(t, "count"), (byte)N(t, "sides")) : fx.DamageDiceRoll(N(t, "count"), N(t, "sides"));
        return al != N(t, "al") || f.DamageDice != N(t, "dice") || rng.Seed != (uint)t.GetProperty("after").GetInt64()
            ? $"{al} dice {f.DamageDice} seed {rng.Seed}" : null;
    });

    [OracleFact]
    public void Leaving_the_fight_matches_the_program() => AllMatch("out", 120, t =>
    {
        var c = Creatures(t)[0];
        Give(c, t.GetProperty("have"));
        var before = c.Record.ToArray();
        var fx = Engine([], out _);
        var map = MapOf((c, 9, 9));
        var fight = FightOf(map, fx);
        fx.Attach(fight);
        byte[] combat = H(t, "combat"), want = H(t, "outcombat");
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D)
                fight.Record(c)[k] = combat[k];
        new FightMoves(map).PutOutOfPlay(fight, c, (CreatureStatus)N(t, "status"));
        for (int k = 0; k < CombatRecord.Size; k++)
            if (k is < 0x0A or > 0x0D && fight.Record(c)[k] != want[k])
                return $"combat +0x{k:X} {fight.Record(c)[k]:X2} want {want[k]:X2}";
        return Records([c], [before], t.GetProperty("out"), k => k >= Dos)
            ?? (List(c) != List(t.GetProperty("after")) ? $"effects {List(c)} want {List(t.GetProperty("after"))}"
                : map.SlotSize(1) != N(t, "size") ? $"icon size {map.SlotSize(1)}" : null);
    });

    [OracleFact]
    public void Raising_strength_matches_the_program() => AllMatch("strength", 300, t =>
    {
        var c = Creatures(t)[0];
        byte str = (byte)N(t, "str"), exc = (byte)N(t, "exc");
        bool raises = FightSpells.CotabRaises(c, str, exc);
        return raises != (N(t, "al") == 1) || raises && EffectHandlers.StrengthCode(str, exc) != N(t, "code") ? $"{raises} {EffectHandlers.StrengthCode(str, exc)}" : null;
    });

    [OracleFact]
    public void Clouds_end_as_in_the_program() => AllMatch("clouds", 200, t =>
    {
        var c = Creatures(t)[0];
        var fx = Engine([], out _);
        var map = MapOf((c, 1, 1));
        fx.Geometry = map;
        fx.CurrentCharacter = () => c;
        fx.List = () => [c];
        int clears = 0;
        fx.Event += (_, ev) => clears += ev == EffectEvent.AirClears ? 1 : 0;
        byte[] cells = H(t, "ground");
        cells.CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        foreach (var b in Rows(t.GetProperty("bodies")))
            map.Bodies.Add(b[0] == 0 ? null : new CombatMap.Body(c, b[1], b[2], 1));
        var all = new List<CotabCloud>();
        foreach (var cl in t.GetProperty("clouds").EnumerateArray())
        {
            var cloud = new CotabCloud { Caster = c, X = cl[0].GetInt32(), Y = cl[1].GetInt32(), PodRounds = (byte)cl[2].GetInt32(), PodTerrain = (byte)cl[3].GetInt32() };
            for (int i = 1; i <= 9; i++)
                (cloud.Used[i], cloud.Under[i]) = (cl[4][i - 1].GetInt32() != 0, (byte)cl[5][i - 1].GetInt32());
            all.Add(cloud);
        }
        map.PodClouds.AddRange(all);
        fx.PodEndClouds((byte)N(t, "flag"));
        foreach (var p in Rows(t.GetProperty("cells")))
            cells[p[0]] = (byte)p[1];
        if (!map.Arena.Bytes.AsSpan(CombatArena.HeaderSize, cells.Length).SequenceEqual(cells))
            return "ground";
        string left = string.Join(" ", map.PodClouds.Select(x => $"{all.IndexOf(x)},{x.PodRounds}"));
        return left != List(t.GetProperty("left")) ? $"left {left} want {List(t.GetProperty("left"))}" : clears != Calls(t).Count ? $"clears {clears}" : null;
    });

    /// <summary>The same two in Champions, whose program (cok12 tpov_0065:03cd, :0725) does the first alike and kills in the second.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_charms_end_and_the_poison_leave_what_each_program_leaves(bool dkk)
    {
        var layout = dkk ? CreatureLayout.Dkk : CreatureLayout.Cok;
        EclCharacter Member() => new(new byte[dkk ? 436 : 0x199], dkk ? 436 : 0x199, layout) { [CreatureField.InPlay] = 1 };
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, Dkk = dkk, InCombat = true };
        fx.PodUseFightState(new FightState());
        var c = Member();
        (c[CreatureField.Npc], c[CreatureField.AutoCombat]) = (0xB3, 1);
        fx.CallHandler(11, c, [11, 0, 0, 0x20, 1, 0, 0, 0, 0], true);
        Assert.Equal((0, 0), (c[CreatureField.Npc], c[CreatureField.AutoCombat]));
        c = Member();
        EffectHandlers.AddEffect(c, 0x37, 0, 255, false);
        fx.CallHandler(22, c, null, false);
        Assert.Equal(dkk ? 4 : 6, c[CreatureField.Status]);
        Assert.Equal(dkk ? 1 : 0, c.Effects.Count);
    }
}

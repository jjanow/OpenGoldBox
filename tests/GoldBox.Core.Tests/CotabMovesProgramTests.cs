using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's step and its rules (docs/re/cotab-fight.md "The step") against the program itself: the private fixture
/// <c>cotab/moves-oracle.json</c> (<c>tools/scripts/cotab_moves_oracle.py</c>) holds made-up records, effects, items,
/// combat maps and cloud lists run under emulation through the trigger lists <c>tpov_00e3:0414</c>, the helpless test,
/// the effect search, the enemy count, the movement <c>tpov_008d:0124</c> / <c>:2e8f</c>, the bandage
/// <c>tpov_00ed:335f</c>, the attacks left <c>:0dd4</c>, the move <c>:0748</c>, the free attacks <c>:0954</c>, the terrain
/// <c>tpov_00e3:0e47</c> and handlers 40 / 91. Core's ports must leave the same records, combat records, cells, logged
/// calls and RandSeed.
/// </summary>
public class CotabMovesProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "moves-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/moves-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    private static IEnumerable<JsonElement> Of(string kind) => Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind);

    /// <summary>The oracle's trap of the trigger lists <c>tpov_00e3:0414</c>: [trigger, class, creature, DS:6FB4,
    /// DS:6FB0]; class 0x12 then writes the case's rate into DS:6FB0. Trigger 0 (the can-target test's attacker
    /// side) answers as the oracle's scripted <c>:1143</c>.</summary>
    private sealed class Recorder(List<EclCharacter> all, List<string> log) : IFightEffects
    {
        public int? Rate { get; set; }
        public HashSet<int>? CanTarget { get; set; }
        public Fight? Fight { get; set; }

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int i = all.IndexOf(c);
            if (CanTarget is { } can)
            {
                if (trigger == 0)
                {
                    log.Add($"canTarget {i} {all.IndexOf(Fight!.Record(c).Other!)}");
                    if (!can.Contains(i))
                        fight.TargetBlocked = 1;
                }
                return;
            }
            log.Add($"trigger {trigger} {i} {(fight.CalculatingMovement ? 1 : 0)} {fight.RateX2}");
            if (trigger == 0x12 && Rate is int r)
                fight.RateX2 = (byte)r;
        }

        public void Removed(EclCharacter c, byte[] effect) => log.Add($"rm {all.IndexOf(c)} {effect[0]}");
    }

    /// <summary>The terrain's calls as the oracle traps them.</summary>
    private sealed class TerrainCalls(List<EclCharacter> all, List<string> log, Queue<int> saves, FightState state) : ICotabTerrainCalls
    {
        private int I(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);

        public bool Save(EclCharacter c, int type, int modifier)
        {
            log.Add($"save {I(c)} {type & 0xFF} {modifier & 0xFF}");
            return saves.Count > 0 && saves.Dequeue() != 0;
        }

        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, byte saveNegates,
            bool saved, EffectEvent message, string text)
        {
            log.Add($"add {I(c)} {id} {minutes} {param} {(onRemove ? 1 : 0)} {saveNegates} {(saved ? 1 : 0)} {I(state.Current)}");
            c.Effects.Add([id, (byte)minutes, (byte)(minutes >> 8), param, 0, 0, 0, 0, 0]);
        }

        public void Handler(byte id, EclCharacter c, byte[]? node) => log.Add($"handler {I(c)} {id} {(node is null ? 0 : 1)}");
        public void Poisoned(EclCharacter c) => log.Add($"say {I(c)}");
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            log.Add($"addEffect {I(c)} {id} {minutes & 0xFF} {param} {(onRemove ? 1 : 0)}");
        public void Dies(EclCharacter c, byte status) => log.Add($"dies {I(c)} {status}");
    }

    private sealed class Case
    {
        public required Fight Fight;
        public required CombatMap Map;
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
        public required List<string> Log;
        public required Recorder Recorder;
        public EffectHandlers? Effects;
    }

    /// <summary>A marker the attack stand-in leaves in the attacker's +0x0A (the oracle writes 5A A5 33 CC there).</summary>
    private static readonly EclCharacter Scribble = new(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);

    private static Case Build(JsonElement k, bool engine = false)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables);
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var all = k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x1A6, CreatureLayout.Cotab)).ToList();
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var log = new List<string>();
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty() };
        memory.Party.Members.AddRange(all);
        if (k.TryGetProperty("partyMove", out var pm))
            memory.StoreRaw(FightRules.CotabPartyMoveCell, (ushort)pm.GetInt32());
        var recorder = new Recorder(all, log);
        EffectHandlers? eh = engine ? new EffectHandlers(rng.Next) { Cotab = true } : null;
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map,
            (IFightEffects?)eh ?? recorder)
        {
            Program = FightProgram.Cotab,
        };
        recorder.Fight = fight;
        eh?.Attach(fight);
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
        var effs = k.GetProperty("effects").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            foreach (var e in effs[i].EnumerateArray())
            {
                var b = e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
                all[i].Effects.Add([b[0], b[1], b[2], b[3], b[4], 0, 0, 0, 0]);
            }
        if (k.TryGetProperty("items", out var items))
        {
            var lists = items.EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
                foreach (var it in lists[i].EnumerateArray())
                    all[i].Items.Add(Convert.FromHexString(it.GetString()!));
        }
        return new Case { Fight = fight, Map = map, All = all, Rng = rng, Log = log, Recorder = recorder, Effects = eh };
    }

    private static void Check(List<string> fails, int n, string what, object got, object want)
    {
        if (!Equals(got, want))
            fails.Add($"case {n} {what}: {got} vs {want}");
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    /// <summary>The program's far pointers in the Curse record (effect list head +0xF2, item list and readied slots
    /// +0x14D–0x184, next +0x189, combat record +0x18D) are its heap: left out of the comparison.</summary>
    private static readonly (int From, int To)[] Pointers = [(0xF2, 0xF6), (0x14D, 0x185), (0x189, 0x191)];

    private static void CompareState(List<string> fails, int n, JsonElement c, Case k, bool otherScribbled = false)
    {
        var recs = c.GetProperty("records").EnumerateArray().ToList();
        var combats = c.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
        {
            var want = Convert.FromHexString(c.GetProperty("recordsAfter").TryGetProperty(i.ToString(), out var ra)
                ? ra.GetString()! : recs[i].GetString()!);
            var got = (byte[])k.All[i].Record.Clone();
            foreach (var (from, to) in Pointers)
                for (int b = from; b < to; b++)
                    got[b] = want[b];
            if (!got.AsSpan().SequenceEqual(want))
            {
                int at = Enumerable.Range(0, got.Length).First(j => got[j] != want[j]);
                fails.Add($"case {n} record {i}: first difference at +0x{at:X} ({got[at]:x2} vs {want[at]:x2})");
            }
            var wc = Convert.FromHexString(c.GetProperty("combatsAfter").TryGetProperty(i.ToString(), out var ca)
                ? ca.GetString()! : combats[i].GetString()!)[..CombatRecord.Size];
            var gc = (byte[])k.Fight.Record(k.All[i]).Bytes.Clone();
            bool scribbled = wc.AsSpan(0x0A, 4).SequenceEqual(new byte[] { 0x5A, 0xA5, 0x33, 0xCC });
            var other = k.Fight.Record(k.All[i]).Other;
            if (scribbled != ReferenceEquals(other, Scribble))
                fails.Add($"case {n} combat {i}: +0x0A {(scribbled ? "scribbled" : "kept")} by the program, not here");
            for (int b = 0x0A; b < 0x0E; b++)
                gc[b] = wc[b] = 0;
            if (!gc.AsSpan().SequenceEqual(wc))
                fails.Add($"case {n} combat {i}: {Convert.ToHexString(gc)} vs {Convert.ToHexString(wc)}");
        }
        var places = c.GetProperty("placesAfter").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
        {
            var (x, y) = k.Map.SlotPosition(i + 1);
            Check(fails, n, $"place {i}", $"{(byte)x},{(byte)y}", $"{places[i][0].GetInt32()},{places[i][1].GetInt32()}");
        }
        var cells = c.TryGetProperty("cellsAfter", out var cl) ? cl.GetString()! : c.GetProperty("cells").GetString()!;
        Check(fails, n, "cells", Convert.ToHexString(k.Map.Arena.Bytes.AsSpan(CombatArena.HeaderSize)).ToLowerInvariant(), cells);
        Check(fails, n, "seed", k.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
    }

    private static string OracleLog(JsonElement c, params string[] kinds) => string.Join("; ", c.GetProperty("log")
        .EnumerateArray().Select(e => e.EnumerateArray().Select(x => x.ToString()).ToList())
        .Where(e => kinds.Length == 0 || kinds.Contains(e[0])).Select(e => string.Join(' ', e)));

    /// <summary>The oracle's attack trap: [attack, attacker, defender, from behind, phase (combat +4), +0x19C, +0x19D];
    /// the attacker's +0x0A scribbled; with "kill" the attacker drops the mover.</summary>
    private static void TrapAttacks(Case k, JsonElement c)
    {
        int kill = c.TryGetProperty("kill", out var kl) ? kl.GetInt32() : -1;
        var all = k.All;
        k.Fight.NoteSeam = (a, d) => k.Log.Add($"note {all.IndexOf(a)} {all.IndexOf(d)}");
        k.Fight.MakeAttackSeam = (a, d, behind) =>
        {
            int i = all.IndexOf(a);
            k.Log.Add($"attack {i} {all.IndexOf(d)} {(behind ? 1 : 0)} {k.Fight.Record(a)[CombatRecord.AttackPhase]} " +
                      $"{a.Record[0x19C]} {a.Record[0x19D]}");
            k.Fight.Record(a).Other = Scribble;
            if (kill == i)
                all[0][FightRules.InPlay] = 0;
            return new FightRules.AttackOutcome(false, d[FightRules.InPlay] == 0, false, 0, 0);
        };
        k.Fight.PanelShown = m => k.Log.Add($"panel {all.IndexOf(m)}");
    }

    [OracleFact]
    public void Trigger_lists_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("classes"))
        {
            n++;
            int cls = c.GetProperty("class").GetInt32();
            var want = string.Join(",", c.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()));
            var got = EffectHandlers.CotabClasses.TryGetValue(cls, out var ids) ? string.Join(",", ids) : "";
            Check(fails, n, $"class {cls}", got, want);
        }
        Done(fails, n, 256);
    }

    [OracleFact]
    public void Helpless_and_the_effect_search_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, yes = 0;
        foreach (var c in Of("helpless"))
        {
            n++;
            var k = Build(c);
            bool r = FightRules.IsHelpless(k.All[0]);
            yes += r ? 1 : 0;
            Check(fails, n, "helpless", r ? 1 : 0, c.GetProperty("result").GetInt32());
        }
        foreach (var c in Of("search"))
        {
            n++;
            var k = Build(c);
            byte id = (byte)c.GetProperty("id").GetInt32();
            var node = EffectHandlers.FindEffect(k.All[0], id);
            Check(fails, n, "found", node is null ? 0 : 1, c.GetProperty("result").GetInt32());
            Check(fails, n, "node", node is null ? -2 : k.All[0].Effects.IndexOf(node), c.GetProperty("node").GetInt32());
        }
        Done(fails, n, 400);
        Assert.True(yes > 0, "no helpless case");
    }

    [OracleFact]
    public void Enemy_count_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("count"))
        {
            n++;
            var k = Build(c);
            int r = k.Map.CountTargets(k.All[0], c.GetProperty("range").GetInt32());
            Check(fails, n, "count", r, c.GetProperty("result").GetInt32());
            Check(fails, n, "slots", string.Join(",", k.Map.PotentialTargets.Take(r)),
                string.Join(",", c.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32())));
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Movement_rate_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("rate"))
        {
            n++;
            var k = Build(c);
            if (c.TryGetProperty("rate", out var rt))
                k.Recorder.Rate = rt.GetInt32();
            byte r = FightRules.CreatureMovement(k.All[0], k.Fight.Memory.Read(k.Fight.PartyMoveCell), k.Fight.State, k.Recorder);
            Check(fails, n, "rate", (int)r, c.GetProperty("result").GetInt32());
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
        }
        foreach (var c in Of("enemyrate"))
        {
            n++;
            var k = Build(c);
            byte r = FightMoves.HighestEnemyMovement(k.Fight, k.All[0]);
            Check(fails, n, "enemy rate", (int)r, c.GetProperty("result").GetInt32());
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
        }
        Done(fails, n, 400);
    }

    [OracleFact]
    public void Bandage_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, done = 0;
        foreach (var c in Of("bandage"))
        {
            n++;
            var k = Build(c);
            bool flag = c.GetProperty("flag").GetInt32() != 0;
            var dying = FightMenu.Bandage(k.Fight, flag);
            Check(fails, n, "result", dying is null ? 0 : 1, c.GetProperty("result").GetInt32());
            if (dying is not null && flag)
            {
                k.Log.Add($"say {k.All.IndexOf(dying)}");
                done++;
            }
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 200);
        Assert.True(done > 0, "no bandage made");
    }

    [OracleFact]
    public void Attacks_left_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("recalc"))
        {
            n++;
            var k = Build(c);
            if (c.TryGetProperty("rate", out var rt))
                k.Recorder.Rate = rt.GetInt32();
            var a = k.All[0];
            var rec = k.Fight.Record(a);
            byte before = a[CreatureField.Attacks];
            FightRules.RecalcAttacksLeft(a, rec, k.Fight.Items, k.Fight.State, k.Recorder, cotab: true, asOriginal: true);
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
            CompareState(fails, n, c, k);
            // the fix (docs/re/original-bugs.md "Attacks gained by a View / Items visit"): once attacked, never more
            // than before, and the program's value whenever that is not more
            byte original = a[CreatureField.Attacks];
            a[CreatureField.Attacks] = before;
            k.Recorder.Rate = c.TryGetProperty("rate", out rt) ? rt.GetInt32() : null;
            FightRules.RecalcAttacksLeft(a, rec, k.Fight.Items, k.Fight.State, k.Recorder, cotab: true);
            byte fixedValue = a[CreatureField.Attacks];
            if (rec[CombatRecord.MadeAttack] == 0 ? fixedValue != original : fixedValue > before)
                fails.Add($"case {n} fixed: {fixedValue} (program {original}, before {before})");
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Move_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, guarded = 0;
        foreach (var c in Of("move"))
        {
            n++;
            var k = Build(c);
            TrapAttacks(k, c);
            k.Fight.Moves = new FightMoves(k.Map);
            ((FightMoves)k.Fight.Moves).MoveOneCotab(k.Fight, k.All[0], c.GetProperty("dir").GetInt32());
            guarded += k.Log.Count > 0 ? 1 : 0;
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(guarded > 10, $"only {guarded} cases with a guard");
    }

    [OracleFact]
    public void Free_attacks_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, attacked = 0;
        foreach (var c in Of("free"))
        {
            n++;
            var k = Build(c);
            TrapAttacks(k, c);
            k.Recorder.CanTarget = c.GetProperty("canTarget").EnumerateArray().Select(x => x.GetInt32()).ToHashSet();
            var moves = new FightMoves(k.Map);
            moves.FreeAttacksCotab(k.Fight, k.All[0], c.GetProperty("dir").GetInt32());
            attacked += k.Log.Any(l => l.StartsWith("attack")) ? 1 : 0;
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(attacked > 50, $"only {attacked} cases with a free attack");
    }

    private static CotabCloud Cloud(List<EclCharacter> all, int caster, string hex)
    {
        var b = Convert.FromHexString(hex);
        var k = new CotabCloud { Caster = all[caster], X = (sbyte)b[0x1A], Y = (sbyte)b[0x1B], Index = b[0x1C] };
        for (int i = 1; i <= 9; i++)
        {
            k.Under[i] = b[7 + i];
            k.Used[i] = b[0x10 + i] != 0;
        }
        return k;
    }

    [OracleFact]
    public void Terrain_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, added = 0, died = 0;
        foreach (var c in Of("terrain"))
        {
            n++;
            var k = Build(c, engine: true);
            var eh = k.Effects!;
            var casters = c.GetProperty("clouds1Casters").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var nodes = c.GetProperty("clouds1Nodes").EnumerateArray().Select(x => x.GetString()!).ToList();
            for (int i = 0; i < nodes.Count; i++)
                eh.CotabClouds.Add(Cloud(k.All, casters[i], nodes[i]));
            var saves = new Queue<int>(c.GetProperty("saves").EnumerateArray().Select(x => x.GetInt32()));
            eh.CotabTerrainCalls = new TerrainCalls(k.All, k.Log, saves, k.Fight.State);
            eh.CotabCloudSearchAsOriginal = true;
            eh.TerrainCotab(k.All[0], k.Fight.State, c.GetProperty("flag").GetInt32() != 0);
            added += k.Log.Any(l => l.StartsWith("add ")) ? 1 : 0;
            died += k.Log.Any(l => l.StartsWith("dies")) ? 1 : 0;
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c, "save", "add", "handler", "say", "addEffect", "dies"));
            Check(fails, n, "current", k.Fight.State.Current is { } cur ? k.All.IndexOf(cur) : -1, c.GetProperty("currentAfter").GetInt32());
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(added > 20 && died > 20, $"{added} cases with a cloud effect, {died} with a death");
    }

    /// <summary>The scripted saving throw of the "terrainfull" cases; every other call is the engine's own.</summary>
    private sealed class ScriptedSaves(ICotabTerrainCalls engine, List<EclCharacter> all, List<string> log, Queue<int> saves)
        : ICotabTerrainCalls
    {
        public bool Save(EclCharacter c, int type, int modifier)
        {
            log.Add($"save {all.IndexOf(c)} {type & 0xFF} {modifier & 0xFF}");
            return saves.Count > 0 && saves.Dequeue() != 0;
        }

        public void AddWithMessage(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove, byte saveNegates,
            bool saved, EffectEvent message, string text) =>
            engine.AddWithMessage(c, id, minutes, param, onRemove, saveNegates, saved, message, text);
        public void Handler(byte id, EclCharacter c, byte[]? node) => engine.Handler(id, c, node);
        public void Poisoned(EclCharacter c) => engine.Poisoned(c);
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            engine.AddEffect(c, id, minutes, param, onRemove);
        public void Dies(EclCharacter c, byte status) => engine.Dies(c, status);
    }

    /// <summary>The terrain <c>tpov_00e3:0e47</c> with its callees run by the program as they are (the effect with its
    /// message <c>:22e1</c>, the add <c>:13f0</c>, the handler call <c>:00c7</c>, the death <c>:0014</c> with
    /// <c>:15ab</c>, the trigger lists and the map removal): only the saving throw is scripted and the stat recalculation
    /// <c>tpov_00ed:0c20</c> logged.</summary>
    [OracleFact]
    public void Terrain_with_its_callees_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, changed = 0, died = 0;
        foreach (var c in Of("terrainfull"))
        {
            n++;
            var k = Build(c, engine: true);
            var eh = k.Effects!;
            k.Map.State = k.Fight.State;
            eh.LeaveMap = m => k.Map.Remove(m, shown: true);
            eh.Recalculate = m => k.Log.Add($"stats {k.All.IndexOf(m)}");
            var casters = c.GetProperty("clouds1Casters").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var nodes = c.GetProperty("clouds1Nodes").EnumerateArray().Select(x => x.GetString()!).ToList();
            for (int i = 0; i < nodes.Count; i++)
                eh.CotabClouds.Add(Cloud(k.All, casters[i], nodes[i]));
            var saves = new Queue<int>(c.GetProperty("saves").EnumerateArray().Select(x => x.GetInt32()));
            eh.CotabTerrainCalls = new ScriptedSaves(eh, k.All, k.Log, saves);
            eh.CotabCloudSearchAsOriginal = true;
            eh.TerrainCotab(k.All[0], k.Fight.State, c.GetProperty("flag").GetInt32() != 0);
            Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c, "save", "stats"));
            Check(fails, n, "current", k.Fight.State.Current is { } cur ? k.All.IndexOf(cur) : -1, c.GetProperty("currentAfter").GetInt32());
            string before = c.GetProperty("effects").GetRawText(), after = c.GetProperty("effectsAfter").GetRawText();
            changed += before != after ? 1 : 0;
            died += c.GetProperty("recordsAfter").TryGetProperty("0", out var r0) &&
                    Convert.FromHexString(r0.GetString()!)[0x196] == 0 && k.All[0].Record[0x196] == 0 ? 1 : 0;
            var want = c.GetProperty("effectsAfter").EnumerateArray().ToList();
            for (int i = 0; i < k.All.Count; i++)
                Check(fails, n, $"effects {i}",
                    string.Join(" ", k.All[i].Effects.Select(e => Convert.ToHexString(e.AsSpan(0, 5)))),
                    string.Join(" ", want[i].EnumerateArray().Select(e =>
                        Convert.ToHexString(e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray()))));
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(changed > 40 && died > 20, $"{changed} cases with a changed effect list, {died} with a death");
    }

    [OracleFact]
    public void Cloud_handlers_40_and_91_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, gone = 0;
        foreach (var kind in new[] { "cloudgone1", "cloudgone" })
            foreach (var c in Of(kind))
            {
                n++;
                bool first = kind == "cloudgone1";
                var k = Build(c, engine: true);
                var eh = k.Effects!;
                var list = first ? eh.CotabClouds : eh.CotabClouds2;
                var casters = c.GetProperty("clouds2Casters").EnumerateArray().Select(x => x.GetInt32()).ToList();
                var nodes = c.GetProperty("clouds2Nodes").EnumerateArray().Select(x => x.GetString()!).ToList();
                var clouds = nodes.Select((h, i) => Cloud(k.All, casters[i], h)).ToList();
                list.AddRange(clouds);
                foreach (var b in c.GetProperty("bodies").EnumerateArray())
                {
                    int who = b[0].GetInt32();
                    k.Map.Bodies.Add(who < 0 ? null : new CombatMap.Body(k.All[who], b[1].GetInt32(), b[2].GetInt32(), 23));
                }
                eh.Event += (_, e) =>
                {
                    if (e == EffectEvent.AirClears)
                        k.Log.Add("say2");
                };
                int before = list.Count;
                byte param = (byte)c.GetProperty("param").GetInt32();
                eh.CallHandler(first ? (byte)40 : (byte)91, k.All[c.GetProperty("caster").GetInt32()],
                    [first ? (byte)0x28 : (byte)0x5B, 0, 0, param, 1, 0, 0, 0, 0], true);
                if (list.Count < before)
                {
                    k.Log.Add("free 30");
                    gone++;
                }
                Check(fails, n, "log", string.Join("; ", k.Log), OracleLog(c));
                Check(fails, n, "left", string.Join(",", list.Select(x => clouds.IndexOf(x))),
                    string.Join(",", c.GetProperty("clouds2After").EnumerateArray().Select(x => x.GetInt32())));
                CompareState(fails, n, c, k);
            }
        Done(fails, n, 400);
        Assert.True(gone > 100, $"only {gone} clouds gone");
    }
}

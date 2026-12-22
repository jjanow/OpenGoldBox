using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK effect routines against the program (tools/scripts/cok_effect_rows_oracle.py, private fixture
/// cok/program-v1.2/effectrows.json): <c>tpov_00db:1261</c> (damage dice, <see cref="EffectHandlers.DamageDiceRoll"/>),
/// <c>tpov_00db:14b7</c> (the effect leaves with "is Cured", <see cref="FightSpells.RemoveWithMessage"/>),
/// <c>tpov_00db:0352</c> (the trigger of one effect, <see cref="EffectHandlers.TriggerEffect"/>) and
/// <c>tpov_00db:1062</c> (the attack roll, <see cref="Fight.AttackRollCotab"/>). The handler, recalculation, message
/// line, combat-map aura list (<c>tpov_0111:08d8</c>), invisibility removal and trigger calls are trapped by the
/// oracle and answered or observed here through the same seams; return values, cells, RandSeed, the effect lists and
/// the call order are equal. The combat map's range answer itself is its own row (the mock answers what the trap did).
/// </summary>
public class CokEffectRowsProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("effectrows.json");
    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/effectrows.json";
        }
    }

    private static EclCharacter Rec() => new(new byte[0x199], 0x199, CreatureLayout.Cok);

    private static string Line(JsonElement e) =>
        string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()));

    [OracleFact]
    public void Damage_dice_match_the_program()
    {
        var bad = new List<string>();
        foreach (var c in Root.Value.GetProperty("dice").EnumerateArray())
        {
            var v = c.EnumerateArray().Select(x => x.GetInt64()).ToArray();
            var rng = new TurboPascalRandom((uint)v[0]);
            var fx = new EffectHandlers(rng.Next) { Cotab = true, Cok = true };
            var f = new FightState();
            fx.PodUseFightState(f);
            byte al = fx.DamageDiceRoll((int)v[1], (int)v[2]);
            if (al != v[3] || f.DamageDice != v[4] || rng.Seed != (uint)v[5])
                bad.Add($"{string.Join(",", v)}: al {al} dice {f.DamageDice} seed {rng.Seed}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }

    [OracleFact]
    public void Removal_with_message_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var c in Root.Value.GetProperty("cured").EnumerateArray())
        {
            n++;
            var r = Rec();
            foreach (var node in c.GetProperty("nodes").EnumerateArray())
                r.Effects.Add([(byte)node[0].GetInt32(), 0, 0, 0, (byte)node[1].GetInt32(), 0, 0, 0, 0]);
            var nodes = r.Effects.ToList();
            var log = new List<string>();
            var fx = new EffectHandlers(_ => 0)
            {
                Cotab = true, Cok = true, HandlersObservedOnly = true, CotabRecalcObservedOnly = true,
                HandlerObserver = (id, who, node, removed) =>
                    log.Add($"handler {id} {(ReferenceEquals(who, r) ? 0 : -1)} {nodes.FindIndex(x => ReferenceEquals(x, node))} {(removed ? 1 : 0)}"),
                RecalcObserver = (mode, who) => log.Add($"recalc {mode} {(ReferenceEquals(who, r) ? 0 : -1)}"),
                Leaving = (_, _, _) => log.Add("free"),
            };
            var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, _ => 0) { Cotab = true, Cok = true };
            spells.Event += (who, spell, ev) =>
                log.Add(ev == EffectEvent.SpellEffectRemoved && spell == 0 ? $"line 1 10 {(ReferenceEquals(who, r) ? 0 : -1)}" : $"event {ev}");
            bool al = spells.RemoveWithMessage(r, (byte)c.GetProperty("id").GetInt32());
            var want = c.GetProperty("log").EnumerateArray().Select(Line).ToList();
            var after = c.GetProperty("after").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var got = r.Effects.Select(e => (int)e[0]).ToList();
            if ((al ? 1 : 0) != c.GetProperty("al").GetInt32() || !want.SequenceEqual(log) || !after.SequenceEqual(got))
                bad.Add($"case {n}: al {al}, log [{string.Join("; ", log)}] want [{string.Join("; ", want)}], " +
                        $"after [{string.Join(",", got)}] want [{string.Join(",", after)}]");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }

    /// <summary>Handler 0x16 (<c>tpov_0065:0725</c>), Slow Poison run out: a poisoned creature dies (status 6) and one 0x37 leaves with
    /// it, then one 0x0F, whether poisoned or not.</summary>
    [OracleFact]
    public void Slow_poison_running_out_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0, poisoned = 0;
        foreach (var c in Root.Value.GetProperty("poison").EnumerateArray())
        {
            n++;
            var r = Rec();
            var rec = c.GetProperty("rec").EnumerateArray().Select(x => x.GetInt32()).ToList();
            (r.Record[0x188], r.Record[0x189], r.Record[0x197]) = ((byte)rec[0], (byte)rec[1], (byte)rec[2]);
            foreach (var node in c.GetProperty("nodes").EnumerateArray())
                r.Effects.Add([(byte)node[0].GetInt32(), 0, 0, 0, (byte)node[1].GetInt32(), 0, 0, 0, 0]);
            var log = new List<string>();
            var fx = new EffectHandlers(_ => 0)
            {
                Cotab = true, Cok = true, InCombat = c.GetProperty("combat").GetInt32() != 0,
                LeaveMap = _ => log.Add("leavemap 0"), Leaving = (_, _, _) => log.Add("free"),
            };
            fx.Event += (_, e) =>
            {
                if (e == EffectEvent.PoisonDeath)
                    log.Add("line 0 10 0");
            };
            fx.CallHandler(0x16, r, new byte[9], true);
            var want = c.GetProperty("log").EnumerateArray().Select(Line).Where(l => !l.StartsWith("class")).ToList();
            if (want.Count > 0 && want[0].StartsWith("line"))
                poisoned++;
            string got = $"{r.Record[0x188]},{r.Record[0x189]},{r.Record[0x197]} [{string.Join(",", r.Effects.Select(e => e[0]))}] {string.Join("; ", log)}";
            string program = $"{string.Join(",", c.GetProperty("out").EnumerateArray())} [{string.Join(",", c.GetProperty("after").EnumerateArray())}] {string.Join("; ", want)}";
            if (got != program)
                bad.Add($"case {n}: {got} program {program}");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}:\n" + string.Join("\n", bad.Take(10)));
        Assert.True(n >= 240 && poisoned >= 100, $"{n} cases, {poisoned} poisoned");
    }

    private sealed class Range(List<EclCharacter> recs, int[] inrange, List<string> log) : IFightAuraRange
    {
        public bool InAuraRange(EclCharacter carrier, EclCharacter creature, int range)
        {
            int k = recs.IndexOf(carrier);
            log.Add($"area {k} {range}");
            return inrange[k] != 0;
        }
    }

    [OracleFact]
    public void Trigger_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var c in Root.Value.GetProperty("trigger").EnumerateArray())
        {
            n++;
            var recs = new List<EclCharacter>();
            foreach (var rec in c.GetProperty("nodes").EnumerateArray())
            {
                var r = Rec();
                foreach (var node in rec.EnumerateArray())
                    r.Effects.Add([(byte)node[0].GetInt32(), 0, 0, 0, (byte)node[1].GetInt32(), 0, 0, 0, 0]);
                recs.Add(r);
            }
            var log = new List<string>();
            int Index(byte[]? node)
            {
                for (int k = 0; k < recs.Count; k++)
                    if (recs[k].Effects.FindIndex(x => ReferenceEquals(x, node)) is var j and >= 0)
                        return (k << 8) | j;
                return -1;
            }
            var fx = new EffectHandlers(_ => 0)
            {
                Cotab = true, Cok = true, HandlersObservedOnly = true,
                InCombat = c.GetProperty("combat").GetInt32() != 0,
                List = () => recs,
                AuraRange = new Range(recs, c.GetProperty("inrange").EnumerateArray().Select(x => x.GetInt32()).ToArray(), log),
                HandlerObserver = (id, who, node, removed) => log.Add($"handler {id} {recs.IndexOf(who)} {Index(node)} {(removed ? 1 : 0)}"),
            };
            fx.TriggerEffect(recs[c.GetProperty("c").GetInt32()], (byte)c.GetProperty("id").GetInt32());
            var want = c.GetProperty("log").EnumerateArray()
                .Select(e => e[0].GetString() == "area" ? $"area {e[1].GetInt32()} {e[2].GetInt32()}" : Line(e)).ToList();
            if (!want.SequenceEqual(log) || fx.Diagnostics.Count > 0)
                bad.Add($"case {n}: [{string.Join("; ", log)}] want [{string.Join("; ", want)}] {string.Join(" ", fx.Diagnostics)}");
        }
        foreach (var s in Root.Value.GetProperty("sweep").EnumerateArray())
            if (EffectHandlers.AuraEffects.Contains((byte)s[0].GetInt32()) != (s[1].GetInt32() != 0))
                bad.Add($"aura set: id {s[0].GetInt32()}");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }

    private sealed class Log(EclCharacter attacker, Queue<int> moves, List<string> lines) : IFightEffects
    {
        private int Who(EclCharacter c) => ReferenceEquals(c, attacker) ? 0 : 1;

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int m = moves.Count > 0 ? moves.Dequeue() : -1;
            lines.Add($"class {Who(c)} {trigger} {m}");
            if (m >= 0)
                fight.AttackRoll = (sbyte)m;
        }

        public void Removed(EclCharacter c, byte[] effect)
        {
            if (effect[0] == FightRules.InvisibilityEffect)
                lines.Add($"uninvis {Who(c)}");
        }
    }

    [OracleFact]
    public void Attack_roll_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var c in Root.Value.GetProperty("attack").EnumerateArray())
        {
            n++;
            var a = Rec();
            var d = Rec();
            a[FightRules.Hostile] = (byte)c.GetProperty("hostile").GetInt32();
            a[FightRules.Thac0] = (byte)c.GetProperty("thac0").GetInt32();
            // tpov_00db:1408 removes every invisibility record; one is there so the call shows in the log
            a.Effects.Add([FightRules.InvisibilityEffect, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            var rng = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var lines = new List<string>();
            var log = new Log(a, new Queue<int>(c.GetProperty("moves").EnumerateArray().Select(x => x.GetInt32())), lines);
            var fight = new Fight(new EclMemory(profile: EclProfiles.Cok12), new EncounterState(), new BaseItemTable(new byte[16 * 256]),
                rng.Next, new EndActionsController(), null!, log) { Cok = true };
            // [DS:4B2C] + 0x6E0 / + 0x6E2 = $7F70 / $7F71 (the area block maps $7C00..$7FFF as words; cok-save.md)
            fight.Memory.Write(Fight.CotabMonsterThac0Cell, (ushort)c.GetProperty("w0").GetInt32());
            fight.Memory.Write(Fight.CotabPartyThac0Cell, (ushort)c.GetProperty("w2").GetInt32());
            Assert.Equal(DifficultyLevel.Veteran, fight.State.Difficulty); // CoK's program has no level term
            bool hit = fight.AttackRollCotab(a, d, (byte)c.GetProperty("defense").GetInt32());
            var want = c.GetProperty("log").EnumerateArray().Select(Line).ToList();
            if ((hit ? 1 : 0) != c.GetProperty("al").GetInt32() || (byte)fight.State.AttackRoll != c.GetProperty("roll").GetInt32() ||
                rng.Seed != (uint)c.GetProperty("seedAfter").GetInt64() || !want.SequenceEqual(lines))
                bad.Add($"case {n}: hit {hit} roll {(byte)fight.State.AttackRoll} seed {rng.Seed} [{string.Join("; ", lines)}] " +
                        $"want {c.GetProperty("al")} {c.GetProperty("roll")} {c.GetProperty("seedAfter")} [{string.Join("; ", want)}]");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }
}

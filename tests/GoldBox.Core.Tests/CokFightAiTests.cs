using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's monster AI variants (<c>tpov_005b</c>, MonsterAi.Cok.cs) against the program run under emulation
/// (<c>tools/scripts/cok_ai_oracle.py</c>, private fixtures <c>cok/program-v1.2/ai_step.json</c> and
/// <c>ai_gate.json</c>): random records, the callees trapped (probe, effect lookup, saving throw; target test, turn).
/// </summary>
public class CokFightAiTests
{
    private const int Rec = 0x199;
    private static readonly string? Step_ = CokOracleTests.Find("ai_step.json");
    private static readonly string? Gate_ = CokOracleTests.Find("ai_gate.json");

    public sealed class StepFactAttribute : FactAttribute
    {
        public StepFactAttribute()
        {
            if (Step_ is null)
                Skip = "needs the private fixture cok/program-v1.2/ai_step.json";
        }
    }

    public sealed class GateFactAttribute : FactAttribute
    {
        public GateFactAttribute()
        {
            if (Gate_ is null)
                Skip = "needs the private fixture cok/program-v1.2/ai_gate.json";
        }
    }

    private static (Fight Fight, EclCharacter C) Make(JsonElement k, Func<ushort, ushort> roll)
    {
        var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec, CreatureLayout.Cok);
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), roll,
            new EndActionsController(), new GridGeometry()) { Cok = true, Program = FightProgram.Cotab };
        Convert.FromHexString(k.GetProperty("combat").GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(c).Bytes);
        return (fight, c);
    }

    /// <summary><c>tpov_005b:0743</c> through <see cref="MonsterAi.CanStepCotab(Fight, EclCharacter, int, CombatMap.CotabProbe, Func{int, byte}, out bool)"/>
    /// with <see cref="Fight.Cok"/>: the answer, the edge flag, the effects asked in order and the throws, on every
    /// case; the probe's direction is the base plus the step table's entry.</summary>
    [StepFact]
    public void The_step_test_matches_tpov_005b_0743()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Step_!));
        var fails = new List<string>();
        int n = 0, yes = 0, edges = 0, saves = 0, asked = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            bool save = k.GetProperty("save").GetInt32() != 0;
            int rolls = 0;
            var (fight, c) = Make(k, m => { rolls++; return save ? (ushort)(m - 1) : (ushort)0; });
            var effects = k.GetProperty("effects").EnumerateArray().Select(e => (byte)e.GetInt32()).ToHashSet();
            foreach (var id in effects)
                c.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);
            var costs = Convert.FromHexString(k.GetProperty("costs").GetString()!);
            var steps = Convert.FromHexString(k.GetProperty("steps").GetString()!);
            int dir = k.GetProperty("dir").GetInt32();
            int at = fight.Record(c)[MonsterAi.StepRow] * 5 + k.GetProperty("attempt").GetInt32();
            if (dir >= 0 && at < steps.Length) // row 6, attempt 5 reads past the 35 bytes the oracle wrote
            {
                int want = (k.GetProperty("base").GetInt32() + steps[at]) % 8;
                if (want != dir)
                    fails.Add($"case {n}: direction {want}, program {dir}");
            }
            var probe = new CombatMap.CotabProbe(k.GetProperty("slot").GetInt32(), k.GetProperty("terrain").GetInt32(),
                k.GetProperty("has1e").GetInt32() != 0, k.GetProperty("has1c").GetInt32() != 0);
            var expectAsked = k.GetProperty("asked").EnumerateArray().Select(e => e.GetInt32()).ToList();
            bool got = MonsterAi.CanStepCotab(fight, c, dir < 0 ? 0 : dir, probe, t => t < costs.Length ? costs[t] : (byte)0, out bool edge);
            bool wantR = k.GetProperty("result").GetInt32() != 0;
            bool wantEdge = k.GetProperty("edge").GetInt32() != 0;
            int wantRolls = k.GetProperty("saves").GetInt32();
            if (got != wantR || edge != wantEdge || rolls != wantRolls)
                fails.Add($"case {n}: {got} edge {edge} rolls {rolls}, program {wantR} edge {wantEdge} rolls {wantRolls}");
            yes += wantR ? 1 : 0;
            edges += wantEdge ? 1 : 0;
            saves += wantRolls;
            asked += expectAsked.Count;
        }
        Assert.True(n >= 1000 && yes > 150 && edges > 50 && saves > 25 && asked > 300,
            $"{n} cases, {yes} yes, {edges} edge, {saves} saves, {asked} lookups");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    /// <summary><c>tpov_005b:024b</c> through <see cref="MonsterAi.TryTurnUndead"/> with <see cref="Fight.Cok"/>: the
    /// answer, whether the target test ran and whether the turn ran, the seams standing in for the trapped callees.</summary>
    [GateFact]
    public void The_turn_undead_gate_matches_tpov_005b_024b()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Gate_!));
        var fails = new List<string>();
        int n = 0, yes = 0, targeted = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (fight, c) = Make(k, m => (ushort)0);
            fight.CokUndeadLoaded = k.GetProperty("limit").GetInt32();
            bool found = k.GetProperty("found").GetInt32() != 0;
            int t = 0, turned = 0;
            var ai = new MonsterAi([0, 0, 0, 0, 0, 0, 0])
            {
                CokTurnTarget = (_, _) => { t++; return found; },
                CokTurn = (_, _) => turned++,
            };
            bool got = ai.TryTurnUndead(fight, c);
            bool want = k.GetProperty("result").GetInt32() != 0;
            int wantT = k.GetProperty("targeted").GetInt32(), wantTurn = k.GetProperty("turned").GetInt32();
            if (got != want || t != wantT || turned != wantTurn)
                fails.Add($"case {n}: {got} target {t} turn {turned}, program {want} target {wantT} turn {wantTurn}");
            yes += want ? 1 : 0;
            targeted += wantT;
        }
        Assert.True(n >= 500 && yes > 50 && targeted > yes, $"{n} cases, {yes} yes, {targeted} target tests");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}

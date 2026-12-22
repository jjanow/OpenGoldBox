using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's fight loop <c>tpov_005f:010e</c> (<see cref="Fight.Run"/> on a PoD fight, docs/re/pod-combat.md section 5)
/// against the program run under emulation (<c>tools/scripts/pod_fightloop_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/fightloop.json</c>): with the round start (PoD tpov_00a1:0000) and the turn (PoD tpov_005f:086f)
/// trapped on both sides, the order of class 0x18, the round starts, the turns (turn order PoD tpov_005f:0707), the
/// mid-round stop and its once-per-fight latch, the end of round (PoD tpov_005f:0fdc) and its question, the global byte
/// 0x2D, the counter and the teams.
/// </summary>
public class PodFightLoopProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "fightloop.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class LoopFactAttribute : FactAttribute
    {
        public LoopFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/fightloop.json";
        }
    }

    private sealed class Logger(List<string> log, Queue<int> answers) : IFightEffects, IFightController
    {
        public List<EclCharacter> All = [];
        public void Trigger(int trigger, EclCharacter c, FightState fight) => log.Add($"trig {trigger} {All.IndexOf(c)}");
        public void Removed(EclCharacter c, byte[] effect) { }
        public void Terrain(EclCharacter c, FightState fight) => log.Add($"terrain {All.IndexOf(c)}");
        public void Act(Fight fight, EclCharacter creature, bool auto) => fight.EndActions(creature);
        public bool ContinueBattle()
        {
            log.Add("ask");
            return (answers.Count > 0 ? answers.Dequeue() : 0x4E) == 0x59;
        }
    }

    [LoopFact]
    public void The_fight_loop_matches_PoD_tpov_005f_010e()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, stops = 0, asked = 0, rounds = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var log = new List<string> { "pre", "start" }; // PoD tpov_00a1:4943 and the fight start tpov_0065:1c1e: the host's
            var logger = new Logger(log, new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(v => v.GetInt32())));
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            memory.PodGlobals[PodRoundStart.SurpriseByte] = 3;
            var all = new List<EclCharacter>();
            var inits = new List<int>();
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                var f = r.EnumerateArray().Select(v => v.GetInt32()).ToArray();
                var b = new byte[Rec];
                (b[0x1ED], b[0x1EE], b[0x1EF]) = ((byte)f[0], (byte)f[1], (byte)f[2]);
                b[0xB2] = b[0x1FC] = 10;
                var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
                all.Add(c);
                inits.Add(f[3]);
                memory.Party.Members.Add(c);
            }
            logger.All = all;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next, logger,
                new GridGeometry(), logger) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            for (int i = 0; i < all.Count; i++)
            {
                var raw = new byte[PodCombatRecord.Size];
                raw[3] = (byte)inits[i];
                raw[0x12] = 1;
                PodCombatRecord.Load(fight.Record(all[i]), raw);
            }
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fight.State.RoundLimit = (byte)k.GetProperty("limit").GetInt32();
            fight.State.RoundLimitWraps = true; // the program's byte; ours: DkkFightHpTests.The_idle_limit_does_not_wrap
            fight.NoContinueQuestion = k.GetProperty("demo").GetInt32() != 0;
            fight.MinutePassed = () => log.Add("clock");
            fight.PodRoundCloudTick = () => log.Add("cloud");
            fight.PartyMemberDying = () => log.Add("print");
            fight.RoundViewRedrawn = () => log.Add("view");
            fight.PodRoundStartSeam = c => log.Add($"rs {all.IndexOf(c)}");
            int turns = 0;
            var kills = k.GetProperty("kills");
            fight.PodTurnSeam = c =>
            {
                log.Add($"turn {all.IndexOf(c)}");
                if (kills.TryGetProperty($"{turns++}", out var who))
                    all[who.GetInt32()].Record[0x1EE] = 0;
            };
            fight.Run(50);

            // The ageing (PoD tpov_005f:03e1, DS:9CFE set) and the clean-up (tpov_005f:0000) are the host's here.
            var want = k.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : $"{v.GetInt32()}")))
                .Where(s => s is not ("age" or "clean")).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}:\n  engine  [{string.Join(", ", log)}]\n  program [{string.Join(", ", want)}]");
            if (fight.State.RoundCounter != k.GetProperty("round_after").GetInt32())
                fails.Add($"case {n}: round {fight.State.RoundCounter} != {k.GetProperty("round_after").GetInt32()}");
            if (memory.PodGlobals[PodRoundStart.SurpriseByte] != k.GetProperty("g2d").GetInt32())
                fails.Add($"case {n}: global byte 0x2D");
            var teams = k.GetProperty("teams").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams {fight.State.TeamCount[0]} {fight.State.TeamCount[1]} != {teams[0]} {teams[1]}");
            int clocks = want.Count(s => s == "clock");
            rounds += clocks;
            asked += want.Contains("ask") ? 1 : 0;
            // a mid-round stop: a round whose turns did not all run (fewer turns than the round's starts)
            stops += clocks > 0 && want.Count(s => s.StartsWith("turn")) < want.Count(s => s.StartsWith("rs ")) ? 1 : 0;
            if (fails.Count > 10)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails));
        Assert.True(n >= 600 && rounds > 800 && asked > 25 && stops > 50, $"{n} cases, {rounds} rounds, {asked} asked, {stops} stopped");
    }
}

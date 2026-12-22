using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's end of round <c>tpov_005f:0fdc</c> (<see cref="Fight.EndOfRoundPod"/>, docs/re/pod-combat.md section 5) against
/// the program run under emulation with its callees trapped and logged (<c>tools/scripts/pod_endround_oracle.py</c>,
/// private fixture <c>pod/program-v1.10/endround.json</c>): the order of the clock, the cloud call
/// <c>tpov_00e2:237b</c>(0), the class 0x13 effects and the terrain check <c>tpov_00e2:0caf</c> (always given 1, 0),
/// the dying line, the view and the continue question; the statuses, combat records, counter, HP percentage, teams
/// and the done flag.
/// </summary>
public class PodEndOfRoundProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "endround.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class EndFactAttribute : FactAttribute
    {
        public EndFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/endround.json";
        }
    }

    private sealed class Logger(List<string> log, JsonElement k) : IFightEffects, IFightController
    {
        public Fight? Fight;
        public List<EclCharacter> All = [];

        private void Apply(JsonElement writes, EclCharacter c)
        {
            foreach (var w in writes.EnumerateArray())
            {
                int off = w[1].GetInt32();
                byte v = (byte)w[2].GetInt32();
                if (w[0].GetString() == "c")
                    Fight!.Record(c)[PodCombatRecord.ToModel(off)] = v;
                else
                    c.Record[off] = v;
            }
        }

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int i = All.IndexOf(c);
            log.Add($"trig {trigger} {i}");
            if (k.GetProperty("trig").TryGetProperty($"{trigger}:{i}", out var w))
                Apply(w, c);
        }

        public void Removed(EclCharacter c, byte[] effect) { }

        public void Terrain(EclCharacter c, FightState fight)
        {
            int i = All.IndexOf(c);
            log.Add($"terrain 1 0 {i}"); // PoD tpov_00e2:0caf(1, 0, creature) at the end of round
            if (k.GetProperty("terr").TryGetProperty($"{i}", out var w))
                Apply(w, c);
        }

        public void Act(Fight fight, EclCharacter creature, bool auto) => fight.EndActions(creature);

        public bool ContinueBattle()
        {
            log.Add("ask");
            return k.GetProperty("answer").GetInt32() == k.GetProperty("yes_key").GetInt32();
        }
    }

    [EndFact]
    public void The_end_of_round_matches_PoD_tpov_005f_0fdc()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, done = 0, asked = 0, printed = 0, died = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var log = new List<string>();
            var logger = new Logger(log, k);
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                var f = r.EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                var b = new byte[Rec];
                (b[0x1ED], b[0x1EE], b[0x1EF], b[0x1FC], b[0xB2]) = (f[0], f[1], f[2], f[3], f[4]);
                var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
                all.Add(c);
                memory.Party.Members.Add(c);
            }
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next, logger,
                new GridGeometry(), logger) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            logger.Fight = fight;
            logger.All = all;
            var combats = k.GetProperty("combat").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
                PodCombatRecord.Load(fight.Record(all[i]), Convert.FromHexString(combats[i].GetString()!));
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fight.State.RoundLimit = (byte)k.GetProperty("limit").GetInt32();
            fight.State.RoundLimitWraps = true; // the program's byte; ours: DkkFightHpTests.The_idle_limit_does_not_wrap
            fight.State.HostileHpPercent = 0xEE;
            fight.NoContinueQuestion = k.GetProperty("demo").GetInt32() != 0;
            fight.MinutePassed = () => log.Add("clock 1 1");
            fight.PodRoundCloudTick = () => log.Add("cloud 0");
            fight.PartyMemberDying = () => log.Add("print");
            fight.RoundViewRedrawn = () => log.Add("view");
            fight.EndOfRoundPod(out bool isDone);

            var want = k.GetProperty("log").EnumerateArray().Select(e => e[0].GetString() switch
            {
                "trig" => $"trig {e[1].GetInt32()} {e[2].GetInt32()}",
                "terrain" => $"terrain {e[1].GetInt32()} {e[2].GetInt32()} {e[3].GetInt32()}",
                "clock" => $"clock {e[1].GetInt32()} {e[2].GetInt32()}",
                "cloud" => $"cloud {e[1].GetInt32()}",
                var s => s!,
            }).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            // The done flag: the program writes 1 when the fight is over and 0 after a yes, else it leaves what it was
            // given (the cases give 0 or 7; the fight loop gives 0): over is exactly a 1 left.
            int doneIn = k.GetProperty("done_in").GetInt32(), wantDone = k.GetProperty("done").GetInt32();
            if (isDone != (wantDone == 1))
                fails.Add($"case {n}: done {isDone} != {wantDone} (given {doneIn})");
            if (fight.State.RoundCounter != k.GetProperty("round_after").GetInt32())
                fails.Add($"case {n}: round");
            if (fight.State.HostileHpPercent != k.GetProperty("hp_percent").GetInt32())
                fails.Add($"case {n}: HP percentage {fight.State.HostileHpPercent} != {k.GetProperty("hp_percent").GetInt32()}");
            var teams = k.GetProperty("teams").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams");
            var status = k.GetProperty("status_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var after = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()).ToList();
            var before = k.GetProperty("records").EnumerateArray().Select(r => r[0].GetInt32()).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Record[0x1ED] != status[i])
                    fails.Add($"case {n}: creature {i} status {all[i].Record[0x1ED]} != {status[i]}");
                if (Convert.ToHexString(PodCombatRecord.Raw(fight.Record(all[i]))).ToLowerInvariant() != after[i])
                    fails.Add($"case {n}: creature {i} combat record");
                if (status[i] == 6 && before[i] == 5)
                    died++;
            }
            done += wantDone == 1 ? 1 : 0;
            asked += want.Contains("ask") ? 1 : 0;
            printed += want.Contains("print") ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 700 && done > 200 && n - done > 100 && asked > 80 && printed > 100 && died > 30,
            $"{n} cases, {done} done, {asked} asked, {printed} printed, {died} died");
    }
}

using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's AI step <c>tpov_0090:08ce</c> (<see cref="MonsterAi.MoveStep"/> on the SotSB path, the step's tail in
/// <see cref="FightMoves.StepCotab"/> with <see cref="Fight.SotsbAiStepping"/>) against the program run whole under
/// emulation on a real map (<c>sotsb_round_oracle.py --aistep</c>, private fixture <c>round-aistep.json</c>): the
/// finish, the direction, the step test, the flee, the target search, the facing, the free attacks, the move with its
/// guards and the helpless test run as they are; the attack and the terrain check <c>tpov_0145:0c52</c> trapped and
/// logged with the mover's initiative, movement and in-play byte at the call, so the order of the end of actions and
/// the terrain shows.
/// </summary>
public partial class SotsbMovesProgramTests
{
    private static readonly string? AiStep_ = Find("round-aistep.json");

    public sealed class AiStepFactAttribute : FactAttribute
    {
        public AiStepFactAttribute()
        {
            if (AiStep_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-aistep.json";
        }
    }

    [AiStepFact]
    public void The_AI_step_matches_tpov_0090_08ce()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(AiStep_!));
        var fails = new List<string>();
        int n = 0, terrains = 0, endedFirst = 0, outBefore = 0, terrOut = 0, moved = 0, attacks = 0, fled = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var all = rig.All;
            var me = all[0];
            var f = rig.Fight;
            f.Memory.Position.Facing = (byte)k.GetProperty("facing").GetInt32();
            f.State.Morale = (byte)k.GetProperty("morale").GetInt32();
            f.State.HostileHpPercent = (byte)k.GetProperty("hp_pct").GetInt32();
            f.State.Current = me;
            f.Guarded = _ => rig.Log.Add("print"); // tpov_0151:2e3b's message (tpov_0151:16e3)
            var o = k.GetProperty("other");
            f.Record(me).Other = o.ValueKind == JsonValueKind.Number ? all[o.GetInt32()] : null;
            bool terrOutCase = k.GetProperty("terr_out").GetInt32() != 0;
            rig.Terrain = (c, flag) =>
            {
                var r = f.Record(c);
                rig.Log.Add($"terrain {(flag ? 1 : 0)} {all.IndexOf(c)} {r.InitiativeValue & 0xFF} {r[CombatRecord.Movement]} {c[FightRules.InPlay]}");
                if (terrOutCase)
                    c[FightRules.InPlay] = 0;
            };
            var ai = new MonsterAi(Convert.FromHexString(k.GetProperty("steps").GetString()!))
            {
                StepCounters = ((byte)k.GetProperty("last").GetInt32(), (byte)k.GetProperty("blocks").GetInt32()),
            };
            ai.MoveStep(f, me);
            var want = ProgramLog(k);
            if (!want.SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", want)}]");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            var (last, blocks) = ai.StepCounters;
            if (last != k.GetProperty("last_after").GetInt32() || blocks != k.GetProperty("blocks_after").GetInt32())
                fails.Add($"case {n}: counters {last}/{blocks} != {k.GetProperty("last_after").GetInt32()}/{k.GetProperty("blocks_after").GetInt32()}");
            var oa = k.GetProperty("other_after");
            int wantOther = oa.ValueKind == JsonValueKind.Number ? oa.GetInt32() : -1;
            int gotOther = f.Record(me).Other is { } t ? all.IndexOf(t) : -1;
            if (gotOther != wantOther)
                fails.Add($"case {n}: target {gotOther} != {wantOther}");
            var cafter = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()).ToList();
            var after = k.GetProperty("records_after").EnumerateArray().ToList();
            var slots = k.GetProperty("slots_after").EnumerateArray().ToList();
            var status = k.GetProperty("status_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                // +0x0A..+0x0D: the target pointer, compared above for the mover (the trapped attack writes the others')
                string got = Mask(Convert.ToHexString(f.Record(c).Bytes.AsSpan(0, 22)).ToLowerInvariant());
                if (got != Mask(cafter[i]!))
                    fails.Add($"case {n}: creature {i} combat {got} != {cafter[i]}");
                foreach (var fo in new[] { 0x1A7, 0x1AD, 0x1AE })
                    if (c.Record[fo] != after[i].GetProperty(fo.ToString("X")).GetInt32())
                        fails.Add($"case {n}: creature {i} record {fo:X} {c.Record[fo]}");
                if (c.Record[0x1A6] != status[i])
                    fails.Add($"case {n}: creature {i} status {c.Record[0x1A6]} != {status[i]}");
                var (x, y) = rig.Fight.Geometry is CombatMap m ? m.SlotPosition(i + 1) : (0, 0);
                if (x != slots[i][0].GetInt32() || y != slots[i][1].GetInt32())
                    fails.Add($"case {n}: creature {i} at {x},{y} != {slots[i][0].GetInt32()},{slots[i][1].GetInt32()}");
            }
            var terrain = want.FirstOrDefault(l => l.StartsWith("terrain"))?.Split(' ');
            terrains += terrain is not null ? 1 : 0;
            endedFirst += terrain is not null && terrain[3] == "0" && terrain[5] == "1" ? 1 : 0;
            outBefore += terrain is not null && terrain[5] == "0" ? 1 : 0;
            terrOut += terrain is not null && terrOutCase && terrain[5] == "1" ? 1 : 0;
            moved += slots[0][0].GetInt32() != k.GetProperty("creatures")[0].GetProperty("at")[0].GetInt32()
                || slots[0][1].GetInt32() != k.GetProperty("creatures")[0].GetProperty("at")[1].GetInt32() ? 1 : 0;
            attacks += want.Any(l => l.StartsWith("attack")) ? 1 : 0;
            fled += status[0] == 3 ? 1 : 0;
        }
        Assert.True(n >= 1000 && terrains > 200 && endedFirst > 30 && outBefore > 5 && terrOut > 30 && moved > 100 && attacks > 30 && fled > 20,
            $"{n} cases: terrain {terrains}, ended before it {endedFirst}, out of play at it {outBefore}, taken out by it {terrOut}, moved {moved}, attacks {attacks}, fled {fled}");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}

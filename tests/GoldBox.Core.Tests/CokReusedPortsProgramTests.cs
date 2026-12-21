using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Five <c>tpov_0088</c> routines whose code is Curse's with CoK's offsets, run by Curse's ports on CoK records
/// (<see cref="CreatureLayout.Cok"/>) against the program itself: the private fixture
/// <c>cok/program-v1.2/reused.json</c> (tools/scripts/cok_reuse_oracle.py, 600 cases on random records). The movement
/// <c>:014d</c> (<see cref="FightRules.CreatureMovement"/>), the attacks from a rate <c>:0f9e</c>
/// (<see cref="FightRules.AttacksFromRate"/>), the direction note <c>:19b6</c>
/// (<see cref="Fight.NoteAttackDirectionCotab"/>), the highest enemy movement <c>:2e82</c>
/// (<see cref="FightMoves.HighestEnemyMovement"/> and <see cref="MonsterAi.HighestEnemyMovement"/>) and may-target
/// <c>:11d4</c> (<see cref="FightMoves.CanTarget"/> and <see cref="MonsterAi.CanTarget"/>). Triggers and the direction
/// are answered by the case and logged.
/// </summary>
public class CokReusedPortsProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "reused.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/reused.json";
        }
    }

    private sealed class Answers(EclCharacter first, int dir, int dir2) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => ReferenceEquals(from, first) ? dir : dir2;
        public int Distance(EclCharacter a, EclCharacter b) => 1;
    }

    private sealed class Log(List<EclCharacter> recs, Func<EclCharacter, EclCharacter?> other, int bump, int[] block,
        List<string> lines) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int w = recs.FindIndex(x => ReferenceEquals(x, c));
            if (trigger == FightRules.TriggerRate)
            {
                lines.Add($"trig {w} {trigger} {(fight.CalculatingMovement ? 1 : 0)}");
                fight.RateX2 = (byte)(fight.RateX2 + bump);
            }
            else if (trigger is 0 or 1)
            {
                var o = other(c);
                lines.Add(trigger == 0 ? $"trig {w} 0 {(o is null ? -1 : recs.FindIndex(x => ReferenceEquals(x, o)))}" : $"trig {w} 1");
                fight.TargetBlocked = (byte)block[trigger];
            }
            else
                lines.Add($"trig {w} {trigger}");
        }

        public void Removed(EclCharacter c, byte[] effect) { }
    }

    [OracleFact]
    public void Reused_ports_match_the_program_on_cok_records()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        var kinds = new Dictionary<string, int>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string kind = c.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            var recs = c.GetProperty("recs").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToList();
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(recs);
            memory.Write(FightRules.CotabPartyMoveCell, (ushort)c.GetProperty("party").GetInt32());
            var lines = new List<string>();
            var block = c.GetProperty("block").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Fight? fight = null;
            var log = new Log(recs, x => fight!.Record(x).Other, c.GetProperty("bump").GetInt32(), block, lines);
            fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), _ => 0,
                new EndActionsController(),
                new Answers(recs[0], c.GetProperty("dir").GetInt32(), c.GetProperty("dir2").GetInt32()), log)
            { Program = FightProgram.Cotab, Cok = true };
            var combat = c.GetProperty("combat").EnumerateArray().Select(x => x.GetString()!).ToList();
            for (int i = 0; i < recs.Count; i++)
                Convert.FromHexString(combat[i]).CopyTo(fight.Record(recs[i]).Bytes, 0);
            var cells = c.GetProperty("cells");
            byte Cell(JsonElement e, string k) => (byte)e.GetProperty(k).GetInt32();
            var s = fight.State;
            s.RateX2 = Cell(cells, "6B32");
            s.CalculatingMovement = Cell(cells, "6B36") != 0;
            s.TargetBlocked = Cell(cells, "6B37");
            s.RoundCounter = Cell(cells, "714B");
            ushort party = memory.Read(FightRules.CotabPartyMoveCell);

            var got = new List<int>();
            switch (kind)
            {
                case "move":
                    got.Add(FightRules.CreatureMovement(recs[0], party, s, log));
                    break;
                case "rate":
                    got.Add(FightRules.AttacksFromRate((byte)c.GetProperty("arg").GetInt32(), s.RoundCounter));
                    break;
                case "note":
                    fight.NoteAttackDirectionCotab(recs[0], recs[1]);
                    break;
                case "enemy":
                    got.Add(FightMoves.HighestEnemyMovement(fight, recs[0]));
                    int lines1 = lines.Count;
                    var saveRate = s.RateX2;
                    s.RateX2 = Cell(cells, "6B32");
                    s.CalculatingMovement = Cell(cells, "6B36") != 0;
                    int ai = MonsterAi.HighestEnemyMovement(fight, recs[0]);
                    if (ai != got[0] || s.RateX2 != saveRate || !lines.Skip(lines1).SequenceEqual(lines.Take(lines1)))
                        bad.Add($"case {n}: MonsterAi.HighestEnemyMovement {ai} vs FightMoves {got[0]}");
                    lines.RemoveRange(lines1, lines.Count - lines1);
                    break;
                default:
                    string arg = c.GetProperty("arg").GetString()!;
                    var target = arg switch { "other" => recs[1], "self" => recs[0], _ => null };
                    got.Add(FightMoves.CanTarget(fight, recs[0], target) ? 1 : 0);
                    break;
            }
            if (kind == "target")
            {
                // MonsterAi.CanTarget is the AI's copy: same answer, same calls.
                int lines1 = lines.Count;
                string arg = c.GetProperty("arg").GetString()!;
                var target = arg switch { "other" => recs[1], "self" => recs[0], _ => null };
                var blocked = s.TargetBlocked;
                s.TargetBlocked = Cell(cells, "6B37");
                int ai = MonsterAi.CanTarget(fight, recs[0], target) ? 1 : 0;
                if (ai != got[0] || s.TargetBlocked != blocked || !lines.Skip(lines1).SequenceEqual(lines.Take(lines1)))
                    bad.Add($"case {n}: MonsterAi.CanTarget {ai} vs FightMoves {got[0]}");
                lines.RemoveRange(lines1, lines.Count - lines1);
            }

            var want = c.GetProperty("log").EnumerateArray().Select(l => string.Join(' ', l.EnumerateArray().Select(x => x.ToString()))).ToList();
            var fails = new List<string>();
            if (kind != "note" && got[0] != c.GetProperty("al").GetInt32())
                fails.Add($"al {got[0]} want {c.GetProperty("al").GetInt32()}");
            if (!want.SequenceEqual(lines))
                fails.Add($"log [{string.Join(", ", lines)}] want [{string.Join(", ", want)}]");
            var recsAfter = c.GetProperty("recsAfter").EnumerateArray().Select(x => x.GetString()!).ToList();
            var combatAfter = c.GetProperty("combatAfter").EnumerateArray().Select(x => x.GetString()!).ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                if (Convert.ToHexString(recs[i].Record.AsSpan(0, 0x199)) != recsAfter[i].ToUpperInvariant())
                    fails.Add($"record {i}");
                if (Convert.ToHexString(fight.Record(recs[i]).Bytes.AsSpan(0, 0x16)) != combatAfter[i].ToUpperInvariant())
                    fails.Add($"combat {i}: {Convert.ToHexString(fight.Record(recs[i]).Bytes.AsSpan(0, 0x16))} want {combatAfter[i]}");
            }
            var after = c.GetProperty("cellsAfter");
            if (s.RateX2 != Cell(after, "6B32"))
                fails.Add($"6B32 {s.RateX2} want {Cell(after, "6B32")}");
            if (kind == "move" && (s.CalculatingMovement ? 1 : 0) != Cell(after, "6B36"))
                fails.Add("6B36");
            if (kind == "target" && s.TargetBlocked != Cell(after, "6B37"))
                fails.Add($"6B37 {s.TargetBlocked} want {Cell(after, "6B37")}");
            if (fails.Count > 0)
                bad.Add($"case {n} ({kind}): {string.Join("; ", fails)}");
        }
        Assert.True(n >= 600 && kinds.Values.All(v => v >= 100), $"{n} cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n{string.Join("\n", bad.Take(12))}");
    }
}

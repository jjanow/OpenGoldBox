using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Aim <c>tpov_00c9:37db</c> with its cursor walk <c>:302d</c> (<see cref="FightMenu"/>'s SotsbAim / SotsbWalk)
/// against <c>sotsb_round_oracle.py --aim</c> (private fixture <c>round-aim.json</c>), on SotsbMovesProgramTests' map rig.
/// </summary>
public partial class SotsbMovesProgramTests
{
    public sealed class AimFactAttribute : FactAttribute
    {
        public AimFactAttribute()
        {
            if (Find("round-aim.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-aim.json";
        }
    }

    /// <summary>The oracle's key script read as the menu routine would (sotsb_round_oracle.py aim_answer): keys it
    /// would not return are skipped; past the script Escape. The walk's one word takes Return as its hotkey.</summary>
    private sealed class AimScript(List<string> keys, List<string> log, List<EclCharacter> all) : IFightMenuChooser
    {
        private int _k;
        public int Menus;

        private string Next(bool walk, bool offered, bool none = false)
        {
            if (++Menus > 201)
                return "Esc";
            while (_k < keys.Count)
            {
                string k = keys[_k++];
                if (k == "Ret")
                {
                    if (walk)
                        return offered ? "T" : "E";
                    continue;
                }
                if (k == "Down" && !walk && none)
                    continue; // the oracle sends no extended key on a menu with no creature (a nil square read)
                if (k == "T" && !offered)
                    continue;
                if (walk && k == "E" && offered)
                    continue;
                if (walk && k is "N" or "P" or "M" or "C")
                    continue;
                return k;
            }
            return "Esc";
        }

        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            if (view.Attack)
                log.Add($"range {view.Distance}");
            if (view.Candidate is { } cand)
                log.Add($"panel {all.IndexOf(cand)}");
            log.Add($"aim {(view.TargetOffered ? 1 : 0)}");
            return Next(false, view.TargetOffered, view.Candidate is null) switch
            {
                "N" => AimKey.Next,
                "P" => AimKey.Prev,
                "M" => AimKey.Manual,
                "T" => AimKey.Target,
                "C" => AimKey.Center,
                "E" or "Esc" => AimKey.Exit,
                _ => AimKey.Other, // an extended key (DS:8A62 set) or space: nothing
            };
        }

        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            if (view.Attack && view.LineReached)
                log.Add($"range {view.Distance}");
            if (view.Creature is { } who)
                log.Add($"panel {all.IndexOf(who)}");
            log.Add($"walk {(view.TargetOffered ? 1 : 0)} {view.X} {view.Y}");
            return Next(true, view.TargetOffered) switch
            {
                "Up" => new ManualInput(0),
                "PgUp" => new ManualInput(1),
                "Right" => new ManualInput(2),
                "PgDn" => new ManualInput(3),
                "Down" => new ManualInput(4),
                "End" => new ManualInput(5),
                "Left" => new ManualInput(6),
                "Home" => new ManualInput(7),
                "T" => ManualInput.Target,
                "E" or "Esc" => ManualInput.Exit,
                _ => ManualInput.Center,
            };
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }

    /// <summary>Compared: the menus in order (Target shown or not; the walk's cursor), the "Range = n" lines, the panels,
    /// the cursor's flights, the attacks and their targets, the target test's triggers (in their own order: the program
    /// draws the panel before its test), done and the result. Cases where the program offers no creature where squares
    /// are not allowed (the original bug fixed, docs/re/original-bugs.md) are compared up to that menu.</summary>
    [AimFact]
    public void Aim_and_its_walk_match_tpov_00c9_37db()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-aim.json")!));
        var fails = new List<string>();
        int n = 0, walks = 0, walkTargets = 0, returns = 0, attacks = 0, bugs = 0, bodies = 0, bodyShown = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, _) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            var log = rig.Log;
            var map = (CombatMap)fight.Geometry;
            foreach (var b in k.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(all[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), 0));
            fight.State.TeamCount[0] = fight.State.TeamCount[1] = 5;
            fight.State.Flight = _ => log.Add("fly");
            var keys = k.GetProperty("keys").EnumerateArray().Select(v => v.GetString()!).ToList();
            var menu = new FightMenu(fight, all[0], new AimScript(keys, log, all));
            bool attackDone = k.GetProperty("attack_done").GetInt32() != 0;
            menu.SotsbAimAttackSeam = t =>
            {
                log.Add($"attack {(t is null ? -1 : all.IndexOf(t))}");
                return attackDone;
            };
            bool squares = k.GetProperty("squares").GetInt32() != 0;
            bool done = menu.CotabAim(k.GetProperty("range").GetInt32(), k.GetProperty("attack").GetInt32() != 0,
                squares, k.GetProperty("takes").GetInt32() != 0, out var result, out var square);
            var want = ProgramLog(k);
            static List<string> Trigs(List<string> l) => l.Where(e => e.StartsWith("trig")).ToList();
            static List<string> Rest(List<string> l) => l.Where(e => !e.StartsWith("trig")).ToList();
            var w = Rest(want);
            // the bug: an aim menu offering Target with no panel before it (no creature) where squares are not allowed
            int bugAt = -1;
            for (int i = 0; i < w.Count && !squares; i++)
                if (w[i] == "aim 1" && (i == 0 || !w[i - 1].StartsWith("panel")))
                {
                    bugAt = i;
                    break;
                }
            if (bugAt >= 0)
            {
                bugs++;
                if (!Rest(log).Take(bugAt).SequenceEqual(w.Take(bugAt)) || Rest(log).ElementAtOrDefault(bugAt) != "aim 0")
                    fails.Add($"case {n} (bug at {bugAt}): log [{string.Join(", ", Rest(log))}] != [{string.Join(", ", w)}]");
                continue;
            }
            if (!w.SequenceEqual(Rest(log)))
                fails.Add($"case {n}: log [{string.Join(", ", Rest(log))}] != [{string.Join(", ", w)}]");
            else if (!Trigs(want).SequenceEqual(Trigs(log)))
                fails.Add($"case {n}: triggers [{string.Join(", ", Trigs(log))}] != [{string.Join(", ", Trigs(want))}]");
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done {done}");
            if (done)
            {
                var r = k.GetProperty("result");
                int? who = r[0].ValueKind == JsonValueKind.Null ? null : r[0].GetInt32();
                int? got = result is null ? null : all.IndexOf(result);
                if (got != who || square != (r[1].GetInt32(), r[2].GetInt32()))
                    fails.Add($"case {n}: result {got} {square} != {who} ({r[1]}, {r[2]})");
            }
            walks += want.Any(e => e.StartsWith("walk")) ? 1 : 0;
            walkTargets += want.Any(e => e.StartsWith("walk 1")) && done ? 1 : 0;
            returns += keys.Contains("Ret") ? 1 : 0;
            attacks += want.Any(e => e.StartsWith("attack")) ? 1 : 0;
            bodies += k.GetProperty("bodies").GetArrayLength() > 0 ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 1000 && walks > 300 && walkTargets > 30 && returns > 100 && attacks > 150 && bodies > 100,
            $"{n} cases, {walks} walks, {walkTargets} taken by the walk, {returns} with Return, {attacks} attacks, {bugs} bug cases, {bodies} with bodies");
    }

    public sealed class AcquireFactAttribute : FactAttribute
    {
        public AcquireFactAttribute()
        {
            if (Find("round-acquire.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-acquire.json";
        }
    }

    /// <summary>The AI's target search <c>tpov_00c9:3bf1</c> (<see cref="MonsterAi.AcquireTarget"/> on SotSB: the target
    /// test <c>:1144</c>, the lure) against <c>sotsb_round_oracle.py --acquire</c>: found, the remembered target after,
    /// the triggers in order, the generator, the arena's +6.</summary>
    [AcquireFact]
    public void The_ais_target_search_matches_tpov_00c9_3bf1()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-acquire.json")!));
        var fails = new List<string>();
        int n = 0, found = 0, lured = 0, second = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            int? Who(string name) => k.GetProperty(name).ValueKind == JsonValueKind.Null ? null : k.GetProperty(name).GetInt32();
            fight.Record(all[0]).Other = Who("other") is { } o ? all[o] : null;
            fight.State.SotsbLure = Who("lure") is { } l ? all[l] : null;
            bool got = MonsterAi.AcquireTarget(fight, all[0], k.GetProperty("range").GetInt32(),
                k.GetProperty("relaxed").GetInt32() != 0, k.GetProperty("force").GetInt32() != 0);
            var want = ProgramLog(k);
            if (!want.SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", want)}]");
            if ((got ? 1 : 0) != k.GetProperty("found").GetInt32())
                fails.Add($"case {n}: found {got}");
            var after = fight.Record(all[0]).Other;
            if ((after is null ? (int?)null : all.IndexOf(after)) != Who("other_after"))
                fails.Add($"case {n}: target {(after is null ? -1 : all.IndexOf(after))} != {Who("other_after")}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            if (((CombatMap)fight.Geometry).Arena.LineMode != k.GetProperty("line_mode").GetInt32())
                fails.Add($"case {n}: arena +6");
            found += got ? 1 : 0;
            lured += Who("lure") is { } lu && got && all.IndexOf(after!) == lu && all[0].HasEffect(0x5B) ? 1 : 0;
            second += want.Count(e => e.StartsWith("trig")) > 0 && !got ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 1000 && found > 500 && lured > 30, $"{n} cases, {found} found, {lured} lured, {second} not found after tests");
    }
}

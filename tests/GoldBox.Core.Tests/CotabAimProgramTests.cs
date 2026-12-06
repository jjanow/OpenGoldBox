using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse of the Azure Bonds v1.3's Aim against the program itself (tools/scripts/cotab_aim_oracle.py: Target
/// <c>tpov_008d:31d8</c>, the cursor walk <c>:3395</c> and the whole Aim <c>:3b25</c> run under unicorn on made-up
/// records and combat maps, the attack run whole as in <see cref="CotabAttackProgramTests"/>; docs/re/cotab-fight.md
/// "Aim"). Each case is replayed with the keys the oracle fed its menus: every menu the program showed (the candidate
/// or the cursor's square, the creature on the panel, the range printed, Target on the line) must be the one Core
/// shows, in the same order with the same triggers between them, and the outcome and the world after must be equal.
/// </summary>
public class CotabAimProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "aim-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_) || !File.Exists(File_[..^5] + "-extra.json"))
                Skip = "needs the private fixtures cotab/aim-oracle.json and aim-oracle-extra.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    /// <summary>The cases of aim-oracle.json, then those of aim-oracle-extra.json (creatures off screen, the scripted
    /// knock-out of the aimer and revival of creature 1; they carry "offscreen").</summary>
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        var all = new List<JsonElement>();
        foreach (string f in new[] { File_!, File_![..^5] + "-extra.json" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            all.AddRange(doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()));
        }
        return all;
    });

    private static bool Extra(JsonElement c) => c.TryGetProperty("offscreen", out _);

    private static IEnumerable<JsonElement> Of(string kind) => Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind);

    /// <summary>Answers the menus from the oracle's log ([aim, creature, range printed, Target offered, key, extended],
    /// [walk, x, y, creature, range printed, Target offered, key, extended], [ask, Y / N]) and checks each view.</summary>
    private sealed class Replay(JsonElement c, CotabAttackProgramTests.Case k, List<string> fails, int n) : IFightMenuChooser
    {
        private readonly List<JsonElement> _menus = c.GetProperty("log").EnumerateArray()
            .Where(e => e[0].GetString() is "aim" or "walk" or "ask").ToList();
        private int _at;
        public int Menus, Offered, Asked;

        public bool AtEnd => _at == _menus.Count;

        private JsonElement? Next(string kind, string got)
        {
            if (_at < _menus.Count && _menus[_at][0].GetString() == kind)
                return _menus[_at++];
            fails.Add($"case {n} menu {_at}: Core shows {got}, the program " + (_at < _menus.Count ? _menus[_at].ToString() : "nothing more"));
            _at = int.MaxValue;
            return null;
        }

        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            string got = $"aim {k.All.IndexOf(view.Candidate)} {(view.Attack ? view.Distance : -1)} {(view.TargetOffered ? 1 : 0)}";
            if (Next("aim", got) is not { } e)
                return AimKey.Exit;
            Menus++;
            Offered += view.TargetOffered ? 1 : 0;
            string want = $"aim {e[1]} {e[2]} {e[3]}";
            if (got != want)
                fails.Add($"case {n} menu {_at - 1}: {got} vs {want}");
            return FightMenu.CotabAimKey((byte)e[4].GetInt32(), e[5].GetInt32() != 0) switch
            {
                CotabAimCommand.Next => AimKey.Next,
                CotabAimCommand.Prev => AimKey.Prev,
                CotabAimCommand.Manual => AimKey.Manual,
                CotabAimCommand.Target => AimKey.Target,
                CotabAimCommand.Exit => AimKey.Exit,
                CotabAimCommand.Center => AimKey.Center,
                _ => AimKey.Other,
            };
        }

        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            int who = view.Creature is { } w ? k.All.IndexOf(w) : -1;
            int range = view.Attack && view.LineReached ? view.Distance : -1;
            string got = $"walk {view.X} {view.Y} {who} {range} {(view.TargetOffered ? 1 : 0)}";
            if (Next("walk", got) is not { } e)
                return ManualInput.Exit;
            Menus++;
            Offered += view.TargetOffered ? 1 : 0;
            string want = $"walk {e[1]} {e[2]} {e[3]} {e[4]} {e[5]}";
            if (got != want)
                fails.Add($"case {n} menu {_at - 1}: {got} vs {want}");
            // tpov_008d:3395 reads the key's value alone (not the extended flag): the eight cursor scan codes step,
            // Return and 0x54 take the square, 0 and 0x45 leave; anything else stays (0x43 centres the view)
            return e[6].GetInt32() switch
            {
                0x48 => new ManualInput(0), 0x49 => new ManualInput(1), 0x4D => new ManualInput(2), 0x51 => new ManualInput(3),
                0x50 => new ManualInput(4), 0x4F => new ManualInput(5), 0x4B => new ManualInput(6), 0x47 => new ManualInput(7),
                0x0D or 0x54 => ManualInput.Target,
                0 or 0x45 => ManualInput.Exit,
                _ => ManualInput.Center,
            };
        }

        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            Asked++;
            return Next("ask", "the ally question") is { } e && e[1].GetString() == "Y";
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }

    [ThreadStatic] private static int OffScreenTurns;

    /// <summary>The extra cases must reach what they are for: defenders turned off screen, the aimer knocked out by a
    /// hit's trigger ([out, 0]) and creature 1 put back in play by trigger 0x0D ([in, 1]).</summary>
    private static void ExtrasReached(string kind, int turns, int outs, int ins)
    {
        var extra = Of(kind).Where(Extra).ToList();
        int Logged(string what) => extra.Count(c => c.GetProperty("log").EnumerateArray().Any(e => e[0].GetString() == what));
        Assert.True(extra.Count >= 300 && OffScreenTurns >= turns && Logged("out") >= outs && Logged("in") >= ins,
            $"extra cases too narrow: {extra.Count} cases, {OffScreenTurns} turns off screen, {Logged("out")} knocked out, {Logged("in")} revived");
    }

    private static (CotabAttackProgramTests.Case K, Replay R, FightMenu Menu) Start(JsonElement c, List<string> fails, int n)
    {
        var k = CotabAttackProgramTests.Build(c);
        foreach (var b in c.GetProperty("bodies").EnumerateArray())
            k.Map.Bodies.Add(new CombatMap.Body(k.All[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32()));
        // the cursor box's flight between two different squares is logged as the oracle logs tpov_00ed:1aa4
        k.Fight.State.Flight = f => k.Log.Add(f.Frames.Count == 1 && f.Frames[0].Block == FlightAnimation.CursorBlock && f.DelayMs == 0
            ? (f.FromX, f.FromY) == (f.ToX, f.ToY) ? "" : $"fly {f.FromX} {f.FromY} {f.ToX} {f.ToY}"
            : "flight");
        // A defender off screen: the program leaves it facing away from its attacker (the turn stores the opposite
        // direction and the drawing that stores the right one is skipped), an original bug Core has fixed
        // (docs/re/original-bugs.md). The cases with creatures off screen put the program's facing back here, so that
        // everything after it (the notes, the backstab test, the next turn) is compared as the program ran it.
        if (c.TryGetProperty("offscreen", out var off))
        {
            var away = off.EnumerateArray().Select(x => k.All[x.GetInt32()]).ToHashSet();
            k.Fight.DefenderTurned = (d, _) =>
            {
                if (away.Contains(d))
                {
                    var rec = k.Fight.Record(d);
                    rec[CombatRecord.Facing] = (byte)((rec[CombatRecord.Facing] + 4) % 8);
                    OffScreenTurns++;
                }
            };
        }
        var r = new Replay(c, k, fails, n);
        // The oracle's stack is zero where Aim's step byte lies (in the game it holds 0x73 at a turn's first Aim)
        return (k, r, new FightMenu(k.Fight, k.All[0], r) { AimStepMenu = 0, AimStepCast = 0 });
    }

    private static void Compare(List<string> fails, int n, JsonElement c, CotabAttackProgramTests.Case k, Replay r, bool done,
        EclCharacter? result, (int X, int Y)? square, bool withResult)
    {
        if (!r.AtEnd)
            fails.Add($"case {n}: Core ended before the program's last menu");
        CotabAttackProgramTests.Check(fails, n, "done", done ? 1 : 0, c.GetProperty("done").GetInt32());
        // attack mode's Target that leaves the actions not done keeps the result it stored (the turn menu does not read
        // it); Core has none then
        if (withResult && (done || c.GetProperty("attack").GetInt32() == 0 || c.GetProperty("kind").GetString() == "walk"))
        {
            var w = c.GetProperty("result");
            string want = done ? $"{w[0]} {w[1]} {w[2]}" : "-1 0 0";
            CotabAttackProgramTests.Check(fails, n, "result",
                $"{(result is null ? -1 : k.All.IndexOf(result))} {square?.X ?? 0} {square?.Y ?? 0}", want);
            CotabAttackProgramTests.Check(fails, n, "result cleared", $"{w[0]} {w[1]} {w[2]}", want);
        }
        CotabAttackProgramTests.CompareState(fails, n, c, k);
        CotabAttackProgramTests.CompareWorld(fails, n, c, k);
        CotabAttackProgramTests.Check(fails, n, "seed", k.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
        CotabAttackProgramTests.Check(fails, n, "log", string.Join("; ", k.Log.Where(x => x.Length > 0)),
            string.Join("; ", CotabAttackProgramTests.OracleLog(c, fly: true)));
        CotabAttackProgramTests.Check(fails, n, "attacked allies", (int)k.Fight.Memory.Read(FightMenu.CotabAttackedAlliesCell),
            c.GetProperty("attackedAllies").GetInt32());
    }

    /// <summary><c>tpov_008d:31d8</c> in attack mode (<see cref="FightMenu.TargetAttack"/>): the ally question
    /// <c>:2f1f</c>, the sweep, the note, the ammunition and the attack, on any other creature.</summary>
    [OracleFact]
    public void Target_matches_the_program()
    {
        OffScreenTurns = 0;
        var fails = new List<string>();
        int n = 0, asked = 0, done = 0;
        foreach (var c in Of("target"))
        {
            n++;
            var (k, r, menu) = Start(c, fails, n);
            bool d = menu.TargetAttack(k.All[c.GetProperty("target").GetInt32()]);
            Compare(fails, n, c, k, r, d, null, null, false);
            asked += r.Asked;
            done += d ? 1 : 0;
        }
        CotabAttackProgramTests.Done(fails, n, 700);
        ExtrasReached("target", 60, 15, 30);
        Assert.True(asked > 20 && done > 50 && done < n, $"cases too narrow: {asked} {done}");
    }

    /// <summary><c>tpov_008d:3395</c>, the cursor walk (<see cref="FightMenu.Manual"/>): every square it stops on, in
    /// attack and spell mode, with and without square mode and the creature-target byte.</summary>
    [OracleFact]
    public void Walk_matches_the_program()
    {
        OffScreenTurns = 0;
        var fails = new List<string>();
        int n = 0, menus = 0, offered = 0, done = 0;
        foreach (var c in Of("walk"))
        {
            n++;
            var (k, r, menu) = Start(c, fails, n);
            bool d = menu.CotabManual(k.All[c.GetProperty("start").GetInt32()], c.GetProperty("range").GetInt32(),
                c.GetProperty("attack").GetInt32() != 0, c.GetProperty("square").GetInt32() != 0,
                c.GetProperty("takes").GetInt32() != 0, out var result, out var square);
            Compare(fails, n, c, k, r, d, result, square, true);
            menus += r.Menus;
            offered += r.Offered;
            done += d ? 1 : 0;
        }
        CotabAttackProgramTests.Done(fails, n, 700);
        ExtrasReached("walk", 8, 3, 6);
        Assert.True(menus > 1500 && offered > 300 && done > 50, $"cases too narrow: {menus} {offered} {done}");
    }

    /// <summary><c>tpov_008d:3b25</c> whole: the candidate list, Next / Prev, the Aim menu <c>:3027</c>, Target and the
    /// walk.</summary>
    [OracleFact]
    public void Aim_matches_the_program()
    {
        OffScreenTurns = 0;
        var fails = new List<string>();
        int n = 0, menus = 0, offered = 0, done = 0;
        foreach (var c in Of("aim"))
        {
            n++;
            var (k, r, menu) = Start(c, fails, n);
            bool d = menu.CotabAim(c.GetProperty("range").GetInt32(), c.GetProperty("attack").GetInt32() != 0,
                c.GetProperty("square").GetInt32() != 0, c.GetProperty("takes").GetInt32() != 0, out var result, out var square);
            Compare(fails, n, c, k, r, d, result, square, true);
            menus += r.Menus;
            offered += r.Offered;
            done += d ? 1 : 0;
        }
        CotabAttackProgramTests.Done(fails, n, 700);
        ExtrasReached("aim", 12, 6, 12);
        Assert.True(menus > 2000 && offered > 400 && done > 50, $"cases too narrow: {menus} {offered} {done}");
    }
}

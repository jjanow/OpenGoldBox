using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;
using Xunit.Abstractions;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's stitched automap against DOSBox-X walks (docs/automap.md "Stitched areas", s170): the test saves of
/// tests/fixtures-private/sotsb/dosbox-v1.3/saves-stitch run the same keys on the host as in the traced program, whose
/// trace (ECLTRACE.COM's "P:" square and "Q:" pair lines) gives the square, facing and big-map pair after each change.
/// After each command the host's square, facing and pair must be the next of the program's states, the automap's party
/// must stand on the pair, and every big-map square stood on must keep the faces it was first given.
/// </summary>
public class SotsbStitchedWalkTests(ITestOutputHelper output)
{
    private static string? Fixtures => SotsbTraceReplayTests.Fixtures;

    public sealed class StitchFactAttribute : FactAttribute
    {
        public StitchFactAttribute()
        {
            if (!SotsbData.Present || Fixtures is null)
                Skip = SotsbData.SkipReason + " and tests/fixtures-private/sotsb/dosbox-v1.3";
        }
    }

    public sealed class StitchTheoryAttribute : TheoryAttribute
    {
        public StitchTheoryAttribute()
        {
            if (!SotsbData.Present || Fixtures is null)
                Skip = SotsbData.SkipReason + " and tests/fixtures-private/sotsb/dosbox-v1.3";
        }
    }

    private sealed class NoUi : IAreaUi
    {
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier,
            IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    /// <summary>The program's states in trace order: (x, y, facing, pair x, pair y) after each P: or Q: line.</summary>
    private static List<(int X, int Y, int F, int Bx, int By)> States(string trace)
    {
        var list = new List<(int, int, int, int, int)>();
        int x = -1, y = -1, f = -1, bx = -1, by = -1;
        foreach (var line in File.ReadLines(trace))
        {
            if (line.StartsWith("P:", StringComparison.Ordinal))
            {
                x = Convert.ToInt32(line[2..4], 16);
                y = Convert.ToInt32(line[4..6], 16);
                f = Convert.ToInt32(line[6..8], 16);
            }
            else if (line.StartsWith("Q:", StringComparison.Ordinal))
            {
                bx = Convert.ToInt32(line[2..4], 16);
                by = Convert.ToInt32(line[4..6], 16);
            }
            else
                continue;
            if (x >= 0 && bx >= 0 && (list.Count == 0 || list[^1] != (x, y, f, bx, by)))
                list.Add((x, y, f, bx, by));
        }
        return list;
    }

    private (PorGame Game, AutomapTracker Tracker) Start(char slot, Action<ScriptedEclHost>? answers = null,
        Action<PorGame>? beforeBegin = null, string saves = "saves-stitch")
    {
        var content = new SotsbContent(SotsbData.Dir!);
        var art = PorViewArt.Load(content);
        var host = new ScriptedEclHost { RandomOverride = r => (ushort)Math.Max(0, r - 1) }; // no encounter rolls
        answers?.Invoke(host);
        var player = new PorPlayer(host, new ScriptedEncounterUi(), new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadSotsbSave(content, art, Path.Combine(Fixtures!, saves, $"SAVGAM{slot}.DAT"), player, 1);
        var tracker = new AutomapTracker(new AutomapState(), () => true);
        tracker.Attach(g.Loop);
        beforeBegin?.Invoke(g);
        g.RunSotsbBegin();
        return (g, tracker);
    }

    /// <summary>Runs <paramref name="commands"/>, checking each state against the trace's, and returns the area seen.</summary>
    private AutomapStitchedRecord Walk(PorGame g, AutomapTracker tracker, string trace, int area, params AreaCommand[] commands)
    {
        var states = States(Path.Combine(Fixtures!, trace, "trace.txt"));
        var faces = new Dictionary<(int, int), int[]>();
        int at = 0;
        foreach (var c in commands)
        {
            g.Loop.Execute(c);
            var m = g.Memory;
            var p = m.Position;
            var now = (p.X, p.Y, p.Facing, m.Read(0x4CFD) & 0xFF, m.Read(0x4CFE) & 0xFF);
            output.WriteLine($"{c}: {now}");
            if (c != AreaCommand.Forward)
                continue; // a turn runs no script, so the trace has no line for it (P: comes before an instruction)
            int k = states.IndexOf(now, at);
            Assert.True(k >= 0, $"{c}: host state {now} is not among the program's next states " +
                                $"({string.Join(" ", states.Skip(at).Take(6))})");
            at = k;
            tracker.RecordNow();
            Assert.Equal((area, now.Item4, now.Item5, p.Facing), tracker.StitchedParty);
            var r = tracker.State.Stitched(area)!;
            for (int by = 0; by < AutomapStitchedRecord.Size; by++)
                for (int bx = 0; bx < AutomapStitchedRecord.Size; bx++)
                {
                    if (!r.Visited(bx, by))
                        continue;
                    int[] f = [.. new[] { 0, 2, 4, 6 }.Select(d => (int)r.Face(bx, by, d))];
                    if (faces.TryGetValue((bx, by), out var was))
                        Assert.True(was.SequenceEqual(f), $"big square {bx},{by} changed its faces after {c}");
                    else
                        faces[(bx, by)] = f;
                }
        }
        Assert.Equal(states[^1], states[at]); // the walk reached the program's last state
        return tracker.State.Stitched(area)!;
    }

    [StitchFact]
    public void Block_80_from_block_81_through_two_table_moves()
    {
        // Save C (wall slot 0 = set 13, so the Load reads map 81): block 81 at 0,8 W, pair 49,87, $4C71 = 129. Up: the edge, NEWECL 80 (L8234: 3,5 W, pair 48,87, the
        // guard $4C01 = 1 until vector 1 clears it at the arrival), Up × 2 (47 and 46,87), Up: wall 5 at 1,5 W, the table
        // move to 12,6 with the pair stepped first (45,87), Left × 2, Up: back to 1,5 (46,87).
        var (g, t) = Start('C');
        var r = Walk(g, t, "trace_stitch_80", 80, AreaCommand.Forward, AreaCommand.Forward, AreaCommand.Forward,
            AreaCommand.Forward, AreaCommand.TurnLeft, AreaCommand.TurnLeft, AreaCommand.Forward);
        // The table move's face is drawn as walked through (wall 5, barrier 0): 1,5's west face on the big map 46,87.
        Assert.Equal(FaceCode.Passable, r.Face(46, 87, Facing.West));
        Assert.True(r.Visited(45, 87) && r.Visited(48, 87));
    }

    [StitchFact]
    public void Block_82_walk_and_a_table_move()
    {
        // Save G: block 82 at 1,11 E, pair 65,85 (its entry from block 81, L8087). Up × 2, Left, Up, Right, Up, Left, Up,
        // Right, Up (5,9 E, pair 69,83), Up: wall 5, the table move to 1,7 (70,83).
        var (g, t) = Start('G');
        Walk(g, t, "trace_stitch_82", 82, AreaCommand.Forward, AreaCommand.Forward, AreaCommand.TurnLeft, AreaCommand.Forward,
            AreaCommand.TurnRight, AreaCommand.Forward, AreaCommand.TurnLeft, AreaCommand.Forward, AreaCommand.TurnRight,
            AreaCommand.Forward, AreaCommand.Forward);
    }

    [StitchFact]
    public void Mine_level_2_from_the_wheel_lift()
    {
        // Save F: block 48 at the lift (3,3 E, $4C6A = 1): "MOVE TO WHICH LEVEL?" 2 (HMENU index 3), NEWECL 49 ($4C69 = 2,
        // map 48). In the program one step command before the walk did not move (vector 0 counted 51,50, the lift's
        // vector 1 put 50,50 back). Up × 2 (4,3 and 5,3: 51 and 52,50), Up: wall 1, the table move to 5,12 (53,50),
        // Left × 2, Up: back to 5,3 (52,50), Right × 2, Up: 5,12 again.
        var (g, t) = Start('F', h => h.MenuChoices.Enqueue(3));
        Assert.Equal(49, g.Vm.CurrentScript);
        Walk(g, t, "trace_stitch_mines", 49002, AreaCommand.Forward, AreaCommand.Forward, AreaCommand.Forward,
            AreaCommand.TurnLeft, AreaCommand.TurnLeft, AreaCommand.Forward, AreaCommand.TurnRight, AreaCommand.TurnRight,
            AreaCommand.Forward);
    }

    [StitchFact]
    public void The_switch_pass_after_block_49s_init_counts_a_step_and_puts_the_lift_pair_back()
    {
        // DOSBox-X (trace_stitch_mines, before any key): after block 49's init EXIT ($8054) the script switch runs
        // vector 0 ($80A0: the step routine L9846 counts 51,50 for the wall ahead, Q:3332) and then vector 1 ($8260):
        // the lift square's event 61 (L8412) writes 50,50 back (Q:3232). The host's switch runs the same pass.
        var xs = new List<int>();
        var (g, t) = Start('F', h => h.MenuChoices.Enqueue(3),
            game => game.Memory.Written += w => { if (w.Address == 0x4CFD) xs.Add(w.New & 0xFF); });
        Assert.Equal(49, g.Vm.CurrentScript);
        Assert.True(xs.Count >= 2, string.Join(" ", xs));
        Assert.Equal([51, 50], xs.TakeLast(2));
        Assert.Equal(50, g.Memory.Read(0x4CFE) & 0xFF);
        t.RecordNow();
        Assert.Equal((49002, 50, 50), (t.StitchedParty!.Value.Area, t.StitchedParty.Value.X, t.StitchedParty.Value.Y));
    }

    [StitchFact]
    public void Mine_level_5_from_the_wheel_lift()
    {
        // Save D (save F's cells with $4C70 = 1): the lift's 5 (HMENU index 6), NEWECL 50 ($4C69 = 5, $4C05 = 0, map 48).
        // Up × 2 (4,3 and 5,3), Up: wall 1, block 50's table move to 2,15 (53,50), Left × 2, Up: back to 5,3 (52,50),
        // Right × 2, Up: 2,15 again.
        var (g, t) = Start('D', h => h.MenuChoices.Enqueue(6));
        Assert.Equal(50, g.Vm.CurrentScript);
        Walk(g, t, "trace_stitch_mines5", 50005, AreaCommand.Forward, AreaCommand.Forward, AreaCommand.Forward,
            AreaCommand.TurnLeft, AreaCommand.TurnLeft, AreaCommand.Forward, AreaCommand.TurnRight, AreaCommand.TurnRight,
            AreaCommand.Forward);
    }

    [StitchFact]
    public void Mine_level_9_from_the_wheel_lift()
    {
        // Save E (as D): the lift's 9 (index 10) with $4C70 = 1, NEWECL 51 ($4C69 = 9, $4C05 = 0, map 49). Up × 3 (4,3, 5,3,
        // 6,3: 51–53,50), Up: wall 1, block 51's table move to 7,6 (54,50).
        var (g, t) = Start('E', h => h.MenuChoices.Enqueue(10));
        Assert.Equal(51, g.Vm.CurrentScript);
        Walk(g, t, "trace_stitch_mines9", 51009, AreaCommand.Forward, AreaCommand.Forward, AreaCommand.Forward,
            AreaCommand.Forward);
    }

    /// <summary>The other mine levels from the lift (DOSBox-X s171, save F, or D for level 10; HMENU index = level + 1):
    /// each walk goes through one table move and on to squares past it, by the shortest route
    /// (`sotsb_stitch_check.py route … 1 4`).</summary>
    [StitchTheory]
    [InlineData('F', 1, 49, "trace_stitch_mines1", "LUUUUUUU")]   // north, the table move at 3,1 N → 0,10 (50,47); ends 0,6 (50,43)
    [InlineData('F', 3, 49, "trace_stitch_mines3", "UUUUURUU")]   // the table move at 5,3 → 8,11 (53,50); ends 10,13 S (55,52)
    [InlineData('F', 4, 49, "trace_stitch_mines4", "UUUUUUU")]    // the table move at 5,3 → 5,1 ($4C6B 1, 53,50); ends 9,1 (57,50)
    [InlineData('F', 6, 50, "trace_stitch_mines6", "LUUUUUUU")]   // north, the table move at 3,1 N → 0,15 (50,47); ends 0,11 (50,43)
    [InlineData('F', 7, 50, "trace_stitch_mines7", "UUUUUUU")]    // the table move at 5,3 → 5,0 ($4C6B 1, 53,50); ends 9,0 (57,50)
    [InlineData('F', 8, 50, "trace_stitch_mines8", "UUUUURULU")]  // the table move at 5,3 → 11,9 (53,50); ends 14,10 E (56,51)
    [InlineData('D', 10, 51, "trace_stitch_mines10", "UUUU")]     // block 51 level 10 ($4C05 1): 6,3 → 11,0 (54,50); later keys lost at a text
    public void Mine_level_from_the_wheel_lift(char slot, int level, int script, string trace, string keys)
    {
        var (g, t) = Start(slot, h => h.MenuChoices.Enqueue((ushort)(level + 1)));
        Assert.Equal(script, g.Vm.CurrentScript);
        Assert.Equal(level, g.Memory.Read(0x4C69) & 0xFF);
        Walk(g, t, trace, script * 1000 + level, Keys(keys));
    }

    [StitchFact]
    public void The_temple_level_from_the_wheel_lift()
    {
        // Save F, the lift's TEMPLE (HMENU index 1): NEWECL 51 with $4C69 = 0, $4C05 = 2 (block 51 L80A8). Left, Up × 7:
        // 3,2 to 3,0 N (50,49 to 50,47), then event 2's dead end (block 51 L84EA compares the event less 1).
        var (g, t) = Start('F', h => h.MenuChoices.Enqueue(1));
        Assert.Equal(51, g.Vm.CurrentScript);
        Assert.Equal(2, g.Memory.Read(0x4C05) & 0xFF);
        Walk(g, t, "trace_stitch_temple", 51000, Keys("LUUUUUUU"));
    }

    [StitchFact]
    public void Block_80_across_the_0_99_wrap()
    {
        // saves-stitch2 E (sotsb_test_save.py from B: --script 80 --disk 3 --map 80 --pos 13,14,6 --no-walls --cell 4CFD=0
        // --cell 4CFE=79 --cell 4CFF=0 --cell 4BFB=1 --cell 4C05=0 --cell 4C6B=1 --cell 4C01=0 --cell 4C71=129 --cell
        // 4BE9=1 --cell 4CA7=4, wall slot 0 = set 3; $4CA7 bit 2 marks 13,14's frost giant ambush done): 13,14 W at 0,79.
        // DOSBox-X s171: Up 12,14 (99,79), Up 11,14 (98,79), Left × 2, Up, Up: back to 13,14 at 0,79, Up: 14,14 (1,79)
        // (block 80's step routine L85DA wraps x 0 - 1 to 99 and 99 + 1 to 0).
        var (g, t) = Start('E', saves: "saves-stitch2");
        Assert.Equal(80, g.Vm.CurrentScript);
        var r = Walk(g, t, "trace_stitch_80wrap", 80, Keys("UULLUUU"));
        Assert.True(r.Visited(0, 79) && r.Visited(99, 79) && r.Visited(98, 79) && r.Visited(1, 79));
    }

    [StitchFact]
    public void The_temple_levels_link_from_the_lift_toward_the_doors()
    {
        // Save F, the lift's TEMPLE. Right, Up × 4: 3,4 to 3,6 S (50,51 to 50,53), then the wall-1 face at 3,6 S, event 27:
        // the link to table entry 49, 5,12 (50,54), on the way to the temple doors (5,15 at 50,57 from both sides by
        // script; DOSBox-X s171, later keys lost at a text).
        var (g, t) = Start('F', h => h.MenuChoices.Enqueue(1));
        var r = Walk(g, t, "trace_stitch_templelink", 51000, Keys("RUUUU"));
        Assert.Equal((5, 12), (g.Memory.Position.X, g.Memory.Position.Y));
        Assert.Equal(FaceCode.Passable, r.Face(50, 53, Facing.South)); // the link's face drawn as walked through
    }

    [StitchFact]
    public void The_temple_level_from_block_52s_doors()
    {
        // saves-stitch2 C (from B: --script 52 --disk 2 --map 50 --pos 7,0,0 --no-walls --cell 4BFB=0 --cell 4BE9=0 --cell
        // 4CFD=255 --cell 4C6A=0, wall slot 0 = set 6): the temple's north door. Up: block 52's edge step, NEWECL 51,
        // whose init (L80D0, $4BF2 = 52) writes the square 7 - 3, 15 and the pair 45 + 4, 57 (DOSBox-X s171: 4,15 N,
        // 49,57), then Up Up (4,13, 49,55), Right, Up (5,13), Right, Up Up (5,15 S, 50,57).
        var (g, t) = Start('C', saves: "saves-stitch2");
        Assert.Equal(52, g.Vm.CurrentScript);
        Walk(g, t, "trace_stitch_temple52", 51000, Keys("UUURURUU"));
        Assert.Equal(51, g.Vm.CurrentScript);
    }

    [StitchFact]
    public void Mine_level_10_from_block_64s_hole()
    {
        // saves-stitch2 D (from B: --script 64 --disk 2 --pos 0,12,6 --no-walls --cell 4BFB=1 --cell 4BE9=0 --cell
        // 4CFD=255, wall slot 0 = set 15): block 64's hole at 0,12 W. Up: $4C88 = 12 - 11, NEWECL 51, whose init (L8122,
        // $4BF2 = 64) writes 15, $4C88 + 10 and the pair 97, 71 (DOSBox-X s171: 15,11 W, 97,71; level 10, $4C05 1).
        // Left, Up × 4 (15,15 S, 97,75), Right, Up × 2 (13,15 W, 95,75; later keys lost at a text). By script the
        // lift's level 10 reaches the same squares with the same pairs (sotsb_stitch_check.py cover, both entries).
        var (g, t) = Start('D', saves: "saves-stitch2");
        Assert.Equal(64, g.Vm.CurrentScript);
        Walk(g, t, "trace_stitch_mines10hole", 51010, Keys("ULUUUURUU"));
        Assert.Equal(51, g.Vm.CurrentScript);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The scripts' pair slips (s190, docs/automap.md "Pair slips"): the program's pair is kept (the position line shows
    // it), the automap places the party by the anchors (EclAreaLoopRules.StitchedAnchors).
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>After <paramref name="c"/>: the host's square, facing and pair are a state of the program's trace (from
    /// <paramref name="at"/> on), and the automap's party stands on (<paramref name="ax"/>, <paramref name="ay"/>).</summary>
    private int Step(PorGame g, AutomapTracker t, List<(int X, int Y, int F, int Bx, int By)> states, int at, AreaCommand? c,
        int area, int ax, int ay)
    {
        if (c is { } cmd)
            g.Loop.Execute(cmd);
        var m = g.Memory;
        var p = m.Position;
        var now = (p.X, p.Y, p.Facing, m.Read(0x4CFD) & 0xFF, m.Read(0x4CFE) & 0xFF);
        output.WriteLine($"{c}: {now}");
        int k = states.IndexOf(now, at);
        Assert.True(k >= 0, $"{c}: host state {now} is not among the program's next states ({string.Join(" ", states.Skip(at).Take(6))})");
        t.RecordNow();
        Assert.Equal(g.Vm.CurrentScript, area);
        Assert.Equal((area, ax, ay), (t.StitchedParty!.Value.Area, t.StitchedParty.Value.X, t.StitchedParty.Value.Y));
        return k;
    }

    [StitchFact]
    public void Block_80s_remorhaz_push_back_keeps_the_program_pair_and_the_automap_square()
    {
        // saves-stitch3 G (from saves-stitch2 E: --pos 6,3,6 --cell 4CFD=33 --cell 4CFE=77 --cell 4CFF=0 --cell 4BFB=1
        // --cell 4C05=0 --cell 4C6B=0 --cell 4C01=0 --cell 4CA5=0). DOSBox-X s190 (trace_stitch_80remorhaz): Up counts
        // 32,77 and steps onto 5,3, L8D09 puts the party back on 6,3 without the pair, the fight (won, $4CA5 | 8);
        // the line reads 32,77 on 6,3. Up: 5,3 at 31,77; Left Left Up: 6,3 at 32,77. The automap keeps 6,3 at 33,77.
        var (g, t) = Start('G', saves: "saves-stitch3");
        var states = States(Path.Combine(Fixtures!, "trace_stitch_80remorhaz", "trace.txt"));
        int at = Step(g, t, states, 0, null, 80, 33, 77);
        at = Step(g, t, states, at, AreaCommand.Forward, 80, 33, 77);
        Assert.Equal((6, 3, 32), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Read(0x4CFD) & 0xFF));
        Assert.Equal(8, g.Memory.Read(0x4CA5) & 8);
        Assert.Equal((1, 0), t.PairFix);
        at = Step(g, t, states, at, AreaCommand.Forward, 80, 32, 77);
        g.Loop.Execute(AreaCommand.TurnLeft);
        g.Loop.Execute(AreaCommand.TurnLeft);
        at = Step(g, t, states, at, AreaCommand.Forward, 80, 33, 77);
        Assert.Equal(states[^1], states[at]);
        // A Load keeps the correction: the section carries it.
        var copy = new AutomapState();
        copy.Load(t.State.ToJson());
        Assert.Equal((80, 1, 0), copy.PairFix);
    }

    [StitchFact]
    public void A_DOS_save_made_after_the_remorhaz_slip_is_moved_onto_the_anchor()
    {
        // A DOS save carries no correction (s191). saves-stitch3 G with the state the s190 walk reached after the fight:
        // 5,3 at 31,77 ($4CA5 | 8), here facing E. The load draws 5,3 at the program's 31,77; Up: 6,3 at 32,77 is the
        // anchor (33,77), so the correction becomes (1, 0) and what was drawn since the load moves a square east.
        var (g, t) = Start('G', beforeBegin: g =>
        {
            var m = g.Memory;
            m.Position.X = 5;
            m.Position.Y = 3;
            m.Position.Facing = 2;
            m.Write(0x4CFD, 31);
            m.Write(0x4CFE, 77);
            m.Write(0x4CA5, (ushort)((m.Read(0x4CA5) & 0xFF) | 8));
        }, saves: "saves-stitch3");
        t.RecordNow();
        Assert.Equal((80, 31, 77), (t.StitchedParty!.Value.Area, t.StitchedParty.Value.X, t.StitchedParty.Value.Y));
        Assert.Contains("31,77", Visited(t.State.Stitched(80)!));
        g.Loop.Execute(AreaCommand.Forward);
        t.RecordNow();
        Assert.Equal((6, 3, 32), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Read(0x4CFD) & 0xFF));
        Assert.Equal((1, 0), t.PairFix);
        Assert.Equal((80, 33, 77), (t.StitchedParty!.Value.Area, t.StitchedParty.Value.X, t.StitchedParty.Value.Y));
        var visited = Visited(t.State.Stitched(80)!);
        Assert.Equal(["32,77", "33,77"], visited.Where(v => v.EndsWith(",77", StringComparison.Ordinal)).ToList());
    }

    [StitchFact]
    public void Block_32_entered_from_block_80_the_switch_pass_counts_a_step()
    {
        // saves-stitch3 H (from saves-stitch2 E: --pos 1,11,6 --cell 4CFD=50 --cell 4CFE=50 --cell 4CFF=0 --cell 4BFB=1
        // --cell 4C05=1 --cell 4C6B=0 --cell 4C01=0). DOSBox-X s190 (trace_stitch_32from80; Left Right first there, the
        // save's wall byte was stale): Up, wall 10: NEWECL 32, entry 12 writes 5,1 W at 83,9 (the line shows it), then the
        // switch pass's vector 0 counts the wall ahead: 82,9. Up: 4,1 at 81,9; Up: 3,1 at 80,9 (line "80,9 W"). Entry 0's
        // network has 5,1 (room 4) at 83,9: the automap keeps it, a square east of the program's pair.
        var (g, t) = Start('H', saves: "saves-stitch3");
        var states = States(Path.Combine(Fixtures!, "trace_stitch_32from80", "trace.txt"));
        int at = Step(g, t, states, 0, null, 80, 50, 50);
        at = Step(g, t, states, at, AreaCommand.Forward, 32, 83, 9);
        Assert.Equal((5, 1, 82), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Read(0x4CFD) & 0xFF));
        at = Step(g, t, states, at, AreaCommand.Forward, 32, 82, 9);
        at = Step(g, t, states, at, AreaCommand.Forward, 32, 81, 9);
        Assert.Equal(states[^1], states[at]);
    }

    [StitchTheory]
    [InlineData('I', "trace_stitch_32mines", 48, 39)]
    [InlineData('J', "trace_stitch_32mines4", 47, 38)]
    public void Block_32_entered_from_the_mines_lands_on_entry_0s_network(char slot, string trace, int bx, int by)
    {
        // saves-stitch3 I / J (from saves-stitch F: the lift, --cell 4CFF=0 --cell 4C4D=128 --cell 4C4F=1 --cell 4C1A=25
        // --cell 4C09=3 / 4, the guards beaten). DOSBox-X s190: SURFACE (NEWECL 32, entry 9: 4,13 E at 47,38, two squares
        // east of entry 0's network), the switch pass counts E (48,38), vector 1 on the shaft (event 59, room 8) puts the
        // party on $4C09,$4C08 (the lift's menu left $4C08 = 0) and asks about the mine; No: L8983 moves the pair a square
        // toward $4BF0/$4BF1 = 3,14 and puts the party there: 48,39 (I) or 47,38 (J). Entry 0's network has 3,14 (room 8)
        // at 44,39; I then walks west: 2,14 at 47,39 (network 43,39).
        var (g, t) = Start(slot, h => { h.MenuChoices.Enqueue(0); h.MenuChoices.Enqueue(1); }, saves: "saves-stitch3");
        var states = States(Path.Combine(Fixtures!, trace, "trace.txt"));
        int at = Step(g, t, states, 0, null, 32, 44, 39);
        var visited = Visited(t.State.Stitched(32)!);
        output.WriteLine("visited: " + string.Join(" ", visited));
        Assert.Equal(["45,38", "44,39"], visited); // the shaft square and 3,14: nothing where the party waited on x,0
        Assert.Equal((3, 14, bx, by), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Read(0x4CFD) & 0xFF, g.Memory.Read(0x4CFE) & 0xFF));
        if (slot != 'I')
            return;
        g.Loop.Execute(AreaCommand.TurnLeft);
        g.Loop.Execute(AreaCommand.TurnLeft);
        at = Step(g, t, states, at, AreaCommand.Forward, 32, 43, 39);
        Assert.Equal(states[^1], states[at]);
        Assert.Equal(["45,38", "43,39", "44,39"], Visited(t.State.Stitched(32)!));
    }

    /// <summary>The big squares stood on, row by row.</summary>
    private static List<string> Visited(AutomapStitchedRecord r)
    {
        var list = new List<string>();
        for (int by = 0; by < AutomapStitchedRecord.Size; by++)
            for (int bx = 0; bx < AutomapStitchedRecord.Size; bx++)
                if (r.Visited(bx, by))
                    list.Add($"{bx},{by}");
        return list;
    }

    private static AreaCommand[] Keys(string keys) => [.. keys.Select(k => k switch
    {
        'U' => AreaCommand.Forward, 'L' => AreaCommand.TurnLeft, 'R' => AreaCommand.TurnRight,
        _ => throw new ArgumentException(keys),
    })];

    [Fact]
    public void A_step_cancelled_by_vector_0_is_marked_skipped()
    {
        // Block 32's door move writes the square and $7EC9 = 255 in vector 0: no step, so no step redraw, and the
        // position line stays as last drawn (AreaLoop.StepSkipped; DOSBox-X s169: "1,13 N" after the door move).
        foreach (var cancel in new[] { true, false })
        {
            var a = new EclAsm(0x8000).Vector(4, "x").Vector(0, "v0").Vector(1, "x").Label("x").Op(EclOpcodes.Exit).Label("v0");
            if (cancel)
                a.Op(EclOpcodes.Save, Imm8(255), Mem(0x7EC9));
            a.Op(EclOpcodes.Exit);
            var vm = new EclVm(new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13), new ScriptedEclHost());
            vm.LoadScriptBlock(a.Build(), 32, 1);
            var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NoUi());
            loop.SetMap(new AreaMap(new byte[AreaMap.PlanesLength], 32));
            vm.Memory.GameMode = 4;
            vm.Memory.Write(vm.Profile.Cells.ViewFlag, 1);
            vm.Memory.Position.X = 5;
            vm.Memory.Position.Y = 5;
            vm.Memory.Position.Facing = Facing.North;
            loop.Execute(AreaCommand.Forward);
            Assert.Equal(cancel, loop.StepSkipped);
            Assert.Equal(cancel ? 5 : 4, vm.Memory.Position.Y);
            loop.Execute(AreaCommand.TurnLeft);
            Assert.False(loop.StepSkipped); // the next command clears it
        }
    }
}

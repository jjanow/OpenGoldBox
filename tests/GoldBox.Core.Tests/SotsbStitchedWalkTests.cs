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

    private (PorGame Game, AutomapTracker Tracker) Start(char slot, Action<ScriptedEclHost>? answers = null)
    {
        var content = new SotsbContent(SotsbData.Dir!);
        var art = PorViewArt.Load(content);
        var host = new ScriptedEclHost { RandomOverride = r => (ushort)Math.Max(0, r - 1) }; // no encounter rolls
        answers?.Invoke(host);
        var player = new PorPlayer(host, new ScriptedEncounterUi(), new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadSotsbSave(content, art, Path.Combine(Fixtures!, "saves-stitch", $"SAVGAM{slot}.DAT"), player, 1);
        var tracker = new AutomapTracker(new AutomapState(), () => true);
        tracker.Attach(g.Loop);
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

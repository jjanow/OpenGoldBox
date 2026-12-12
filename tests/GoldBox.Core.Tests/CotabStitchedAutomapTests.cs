using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's stitched areas (docs/automap.md "Stitched areas", s170): ECL3 block 21, ECL6 block 69 and ECL5 block 53's part 2
/// (one map per level, s173) keep a big-map pair $4C04 (x) / $4C03 (y) that vector 1 counts after the step. The walks are DOSBox-X's (traced copy, test saves in
/// tests/fixtures-private/cotab/stitched/README.md): the program's own end state is asserted, then each record's
/// placement is checked against the pair and the 16 × 16 map's faces.
/// </summary>
public class CotabStitchedAutomapTests
{
    private sealed class Ui : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static string Fixture(string name) => Path.Combine(CotabData.Fixtures!, "stitched", name);

    private static (PorGame Game, AutomapTracker Tracker) Load(string save)
    {
        var program = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new Ui(),
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true));
        var content = new CotabGameDirectory(CotabData.Dir!);
        var g = PorGame.FromCotabSave(content, PorViewArt.Load(content), Fixture(save), player, 1);
        var tracker = new AutomapTracker(new AutomapState(), () => true);
        tracker.Attach(g.Loop);
        return (g, tracker);
    }

    private static (int X, int Y) Pair(PorGame g) => (g.Memory.Read(0x4C04), g.Memory.Read(0x4C03));

    /// <summary>Runs the keys; after each one the party's big-map square is the pair. At the end every square stood on
    /// has, on the big map under its pair, the 16 × 16 square's four faces (no record was placed a square off).</summary>
    private static void Walk(PorGame g, AutomapTracker t, int area, string keys) => Walk(g, t, _ => area, keys);

    /// <summary>As above, with the area found after each key (block 53 part 2: its level $4C07 changes on the stairs).</summary>
    private static void Walk(PorGame g, AutomapTracker t, Func<PorGame, int> areaOf, string keys)
    {
        var stood = new List<(int Area, int Bx, int By, int X, int Y)>();
        foreach (var k in keys.Split(' '))
        {
            g.Loop.Execute(k switch { "Up" => AreaCommand.Forward, "Left" => AreaCommand.TurnLeft, _ => AreaCommand.TurnRight });
            var p = g.Memory.Position;
            var (bx, by) = Pair(g);
            int area = areaOf(g);
            Assert.Equal((area, bx, by, (int)p.Facing), t.StitchedParty);
            stood.Add((area, bx, by, p.X, p.Y));
        }
        foreach (var (area, bx, by, x, y) in stood)
        {
            var record = t.State.Stitched(area)!;
            Assert.True(record.Visited(bx, by));
            for (int f = 0; f < 8; f += 2)
                Assert.Equal(StitchPlacement.CodeOf(g.Loop.Map!, x, y, f), record.Face(bx, by, f));
        }
    }

    [CotabFact]
    public void Block_21_is_stitched_from_its_pair_as_dosbox_walks_it()
    {
        // Save B: block 21's first entry (8,12 E, pair 1,20, part $4C08 = 0, $4C06 = 9: no encounter). DOSBox-X walked
        // these keys (26 steps, four door moves) and saved 11,2 S with the pair 8,39; its trace counted each step and
        // each door move in vector 1 ($830B / $8325 after $81F3).
        var (g, t) = Load("SAVGAMB.DAT");
        Assert.Null(t.StitchedParty); // the load's redraw ran before the tracker followed the loop
        t.RecordNow();                 // as the automap screen does when it opens
        Assert.Equal((21000, 1, 20, (int)Facing.East), t.StitchedParty);
        Walk(g, t, 21000, "Up Up Up Up Right Up Up Up Up Left Up Right Up Up Up Left Up Up Right Up Up Up Up Up Up Up Up Up Up Up Up");
        Assert.Equal((11, 2, Facing.South), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        Assert.Equal((8, 39), Pair(g));
        // Every square stood on is on the big map once: 27 pairs, nothing a square off (the step's redraw, before
        // vector 1 counts the step, records nothing), and nothing on the 16 × 16 map's own record.
        Assert.Equal(27, Enumerable.Range(0, AutomapStitchedRecord.Squares).Count(i => t.State.Stitched(21000)!.Visited(i % 100, i / 100)));
        Assert.Null(t.State.Map(g.Loop.Map!.Id));
        Assert.Equal([21000], t.State.StitchedIds);
        Assert.Equal("AREA 21 PART 1", AutomapTracker.AreaName(21000, g.Vm.Profile.AreaLoop));
    }

    [CotabTheory]
    [InlineData("SAVGAMG.DAT", 69000, "Left Up Up Up Up Right Up Up Up Left Up Up Up Up Up Up Up Right Up", 6, 14, 2, 6, 3)]
    [InlineData("SAVGAMD.DAT", 21001, "Right Up Up Up Left Up Right Up Left Up Right Up Left Up Up Right Up Up Left Up Right Up Up Up Up", 9, 9, 0, 12, 4)]
    [InlineData("SAVGAMK.DAT", 69001, "Left Up Right Up Up Up Left Up Up Up Up Up Up Right Up", 6, 5, 2, 7, 2)]
    public void The_other_parts_are_stitched_as_dosbox_walks_them(string save, int area, string keys, int x, int y, int facing, int bx, int by)
    {
        // From each part's entry (block 69 parts 1 and 2, block 21 part 2), three door moves or more; the program's save
        // after the keys gave these squares and pairs (README).
        var (g, t) = Load(save);
        Walk(g, t, area, keys);
        Assert.Equal((x, y, facing), (g.Memory.Position.X, g.Memory.Position.Y, (int)g.Memory.Position.Facing));
        Assert.Equal((bx, by), Pair(g));
    }

    [CotabFact]
    public void Block_69s_door_to_square_0_and_its_loop_follow_the_pair()
    {
        // Save F: block 69 part 1 at 8,2 W, pair 11,10. DOSBox-X: the door at 8,2 W leads to 4,2, the one at 4,2 W to 0,0
        // (destination 0: the part's table gives 0 for doors it does not use), each counted; 0,0's north door leads
        // back to 0,0 and vector 1 counts nothing (the square did not change). Saved: 0,0 N, pair 9,10.
        var (g, t) = Load("SAVGAMF.DAT");
        Walk(g, t, 69000, "Up Up Right Up");
        Assert.Equal((0, 0, Facing.North), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        Assert.Equal((9, 10), Pair(g));
    }

    [CotabFact]
    public void Block_53s_part_2_is_stitched_per_level_as_dosbox_walks_it_down_the_stairs_and_back()
    {
        // Save N: block 53 part 2's entry ("A DARK PIT": $4C08 = 1, 2,4 N, pair 3,10, $4C05 = 10, level $4C07 = 0; vector
        // 1's event chances patched to 0). The keys (cotab_block53_check.py route): four door moves to 2,5, its north
        // stairs down to level 1 (2,4, pair 2,10), two door moves to 1,9 N (pair 1,7), back through 2,4's south stairs
        // to level 0 (2,5, pair 10,3, the pair it left), three door moves; DOSBox-X saved 2,6 W with the pair 2,8 on
        // level 0 (README, save N → O). Each level is its own big map: AREA 53 PART 2 LEVEL 1 and LEVEL 2.
        var (g, t) = Load("SAVGAMN.DAT");
        t.RecordNow();
        Assert.Equal((53010, 3, 10, (int)Facing.North), t.StitchedParty);
        int levels = 0;
        Walk(g, t, g2 => { levels |= 1 << g2.Memory.Read(0x4C07); return 53010 + g2.Memory.Read(0x4C07); },
            "Up Up Up Up Right Up Up Right Up Left Up Left Up Up Right Up Left Up Up Right Up Up Up Left Up Up Up Left Up Right Up "
            + "Left Left Up Left Up Right Up Up Up Right Up Up Up Left Up Up Up Right Up Left Up Right Up Up Right Up Left Up Left Up Up Right Up");
        Assert.Equal(3, levels);
        Assert.Equal((2, 6, Facing.West), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        Assert.Equal((2, 8), Pair(g));
        Assert.Equal(0, g.Memory.Read(0x4C07));
        Assert.Equal([53010, 53011], t.State.StitchedIds.Order());
        Assert.Null(t.State.Map(g.Loop.Map!.Id));
        Assert.Equal("AREA 53 PART 2 LEVEL 1", AutomapTracker.AreaName(53010, g.Vm.Profile.AreaLoop));
        Assert.Equal("AREA 53 PART 2 LEVEL 2", AutomapTracker.AreaName(53011, g.Vm.Profile.AreaLoop));
        // The program's own save after these keys (save O) holds the same square, facing, pair and level.
        var (o, _) = Load("SAVGAMO.DAT");
        Assert.Equal((2, 6, Facing.West), (o.Memory.Position.X, o.Memory.Position.Y, o.Memory.Position.Facing));
        Assert.Equal((2, 8), Pair(o));
        Assert.Equal((0, 1, 10), (o.Memory.Read(0x4C07), o.Memory.Read(0x4C08), o.Memory.Read(0x4C05)));
        // Save P: the program's save after the first 31 keys, on level 1 past the stairs down: 1,9 N, pair 1,7.
        var (lp, _) = Load("SAVGAMP.DAT");
        Assert.Equal((1, 9, Facing.North), (lp.Memory.Position.X, lp.Memory.Position.Y, lp.Memory.Position.Facing));
        Assert.Equal((1, 7), Pair(lp));
        Assert.Equal((1, 1, 10), (lp.Memory.Read(0x4C07), lp.Memory.Read(0x4C08), lp.Memory.Read(0x4C05)));
    }

    [CotabFact]
    public void Block_53s_part_3_keeps_its_16_by_16_record()
    {
        // The part filter: save N with $4C08 = 2 (part 3) is not stitched; a step records the 16 × 16 map.
        var (g, t) = Load("SAVGAMN.DAT");
        g.Memory.Write(0x4C08, 2);
        t.RecordNow();
        Assert.Null(t.StitchedParty);
        Assert.Empty(t.State.StitchedIds);
        Assert.True(t.State.Map(g.Loop.Map!.Id)!.Visited(2, 4));
    }

    [CotabFact]
    public void Block_53s_part_1_is_not_a_map_so_it_is_not_stitched()
    {
        // Save I: block 53's first entry, 2,8 W with the pair 13,15 (vector 1's event chances patched to 0). DOSBox-X: a
        // 22-step loop (three door moves) comes back to 2,8 with the pair 5,17, and 1,5 is reached with 6,15 one way and
        // 1,12 another. Walked again, the loop lays its rooms 8 squares over: the pair does not lay the caves out, so
        // block 53's part 1 ($4C08 = 0) keeps its 16 × 16 record (the profile stitches part 2 only).
        foreach (var (keys, square, pair) in new[]
                 {
                     ("Up Right Up Up Up Left Up Up Up Up Up Up Up Up Up Up Left Up Up Up Up Left Up Right Up Left Up Up", (2, 8), (5, 17)),
                     ("Up Right Up Up Up Left Up Up Up Up Up Up Up Left Up Left Up Right Up Up", (1, 5), (6, 15)),
                     ("Up Right Up Up Up Left Up Up Up Up Up Up Up Up Up Up Up", (1, 5), (1, 12)),
                 })
        {
            var (g, t) = Load("SAVGAMI.DAT");
            foreach (var k in keys.Split(' '))
                g.Loop.Execute(k switch { "Up" => AreaCommand.Forward, "Left" => AreaCommand.TurnLeft, _ => AreaCommand.TurnRight });
            Assert.Equal(square, (g.Memory.Position.X, g.Memory.Position.Y));
            Assert.Equal(pair, Pair(g));
            Assert.Null(t.StitchedParty);
            Assert.Empty(t.State.StitchedIds);
            Assert.True(t.State.Map(g.Loop.Map!.Id)!.Visited(square.Item1, square.Item2));
        }
    }
}

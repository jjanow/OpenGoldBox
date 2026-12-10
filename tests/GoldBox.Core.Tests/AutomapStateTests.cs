using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The automap's state (docs/automap.md): what a position records, the save section's round trip, notes, the tracker on
/// the area loop's events. Synthetic maps, no game files.
/// </summary>
public class AutomapStateTests
{
    /// <summary>A 16 × 16 map with no walls except a wall on the north face of (5, 2) and the east face of (5, 4).</summary>
    private static AreaMap Corridor(int id = 20)
    {
        var planes = new byte[AreaMap.PlanesLength];
        planes[2 * 16 + 5] = 0x10;            // (5, 2): N wall type 1
        planes[4 * 16 + 5] |= 0x01;           // (5, 4): E wall type 1
        return new AreaMap(planes, id);
    }

    [Fact]
    public void A_position_records_its_square_the_line_ahead_and_open_sides()
    {
        var s = new AutomapState();
        s.Record(Corridor(), 5, 5, Facing.North, areaMapAllowed: true);
        var r = s.Map(20)!;
        Assert.True(r.Visited(5, 5));
        Assert.False(r.Visited(5, 4));
        // ahead: 5,4 then 5,3 then 5,2 (whose N face has a wall: the line stops there)
        Assert.True(r.Seen(5, 4) && r.Seen(5, 3) && r.Seen(5, 2));
        Assert.False(r.Seen(5, 1));
        // the sides of each line square, except through (5, 4)'s east wall
        Assert.True(r.Seen(4, 4) && r.Seen(6, 3));
        Assert.False(r.Seen(6, 4));
        Assert.True(r.AreaMapAllowed);
    }

    [Fact]
    public void The_line_stops_at_three_squares_and_at_the_map_edge()
    {
        var s = new AutomapState();
        s.Record(new AreaMap(new byte[AreaMap.PlanesLength], 3), 0, 15, Facing.North, areaMapAllowed: false);
        var r = s.Map(3)!;
        Assert.True(r.Seen(0, 12));
        Assert.False(r.Seen(0, 11));
        Assert.False(r.AreaMapAllowed);
        s.Record(new AreaMap(new byte[AreaMap.PlanesLength], 4), 0, 1, Facing.North, areaMapAllowed: false);
        Assert.True(s.Map(4)!.Seen(0, 0));
        Assert.False(s.Map(4)!.Seen(0, 15)); // no wrap
    }

    [Fact]
    public void Section_round_trips_squares_and_notes_and_an_empty_state_writes_none()
    {
        var s = new AutomapState();
        Assert.Null(s.ToJson());
        s.Record(Corridor(), 5, 5, Facing.North, true);
        s.SetNote(20, 3, 4, "inn", "the inn, rooms 10 gp");
        s.SetNote(7, 0, 0, "", "a note alone");
        var json = s.ToJson()!.ToJsonString();
        var t = new AutomapState();
        t.Load(System.Text.Json.Nodes.JsonNode.Parse(json));
        Assert.Equal(json, t.ToJson()!.ToJsonString());
        Assert.Equal(new AutomapNote("INN", "THE INN, ROOMS 10 GP"), t.Map(20)!.Note(3, 4));
        Assert.Equal([7, 20], t.MapIds);
        Assert.True(t.Map(20)!.Visited(5, 5));
        // A save with no section (an older one) empties the state.
        t.Load(null);
        Assert.True(t.IsEmpty);
        // An empty ID and text removes the note.
        s.SetNote(20, 3, 4, "", "");
        Assert.Null(s.Map(20)!.Note(3, 4));
    }

    [Fact]
    public void Notes_are_clipped_to_their_lengths()
    {
        var s = new AutomapState();
        s.SetNote(1, 2, 2, "ABCDE", new string('X', 80));
        var n = s.Map(1)!.Note(2, 2)!;
        Assert.Equal("ABC", n.Id);
        Assert.Equal(AutomapState.TextLength, n.Text.Length);
    }

    [Fact]
    public void A_broken_section_is_read_as_far_as_it_goes()
    {
        var t = new AutomapState();
        t.Load(System.Text.Json.Nodes.JsonNode.Parse("""{"version":1,"maps":{"x":{},"4":{"seen":"zz8","notes":[{"x":99,"y":0,"id":"A"},{"x":1,"y":1,"id":"B"}]}}}"""));
        Assert.Equal([4], t.MapIds);
        Assert.True(t.Map(4)!.Seen(8, 0));
        Assert.False(t.Map(4)!.Seen(0, 0));
        Assert.Equal("B", t.Map(4)!.Note(1, 1)!.Id);
    }

    [Fact]
    public void Tracker_records_on_the_loops_redraws_only_while_enabled_and_in_the_3d_view()
    {
        var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 20, 2);
        var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
        loop.SetMap(Corridor());
        var state = new AutomapState();
        bool on = false;
        var tracker = new AutomapTracker(state, () => on);
        tracker.Attach(loop);
        vm.Memory.Position.X = 5;
        vm.Memory.Position.Y = 5;
        loop.Redraw();
        Assert.True(state.IsEmpty);                      // off: nothing recorded
        on = true;
        loop.Redraw();
        Assert.True(state.Map(20)!.Visited(5, 5));
        loop.Execute(AreaCommand.TurnRight);             // a turn's view draw
        Assert.True(state.Map(20)!.Seen(6, 5));
        vm.Memory.ViewMode = 0;                          // no 3D view: nothing
        vm.Memory.Write(AreaLoop.View3DCell, 0);
        vm.Memory.Position.X = 9;
        loop.Redraw();
        Assert.False(state.Map(20)!.Visited(9, 5));
        tracker.Detach();
        vm.Memory.ViewMode = 1;
        loop.Redraw();
        Assert.False(state.Map(20)!.Visited(9, 5));
    }

    /// <summary>
    /// SotSB: the redraw keeps the area map only while $4BFB = 0 and $4CFD = 255; in the stitched areas $4CFD holds the
    /// big map's x (docs/automap.md "Stitched areas"), so the automap records the square as not allowed there.
    /// </summary>
    [Fact]
    public void Tracker_on_sotsb_follows_the_4cfd_cell_as_the_redraw_does()
    {
        var vm = new EclVm(new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13), new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 20, 2);
        var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
        loop.SetMap(Corridor());
        var state = new AutomapState();
        var tracker = new AutomapTracker(state, () => true);
        tracker.Attach(loop);
        vm.Memory.Position.X = 5;
        vm.Memory.Position.Y = 5;
        vm.Memory.Write(vm.Profile.Cells.ViewFlag, 1);    // the 3D view is up
        vm.Memory.Write(0x4BFB, 0);
        vm.Memory.Write(0x4CFD, 50);                     // the mines' big-map x
        loop.Redraw();
        Assert.False(loop.AreaMapKept);
        Assert.True(loop.AreaMapAllowed);                // A's own test reads $4BFB only
        Assert.False(state.Map(20)!.AreaMapAllowed);
        vm.Memory.Write(0x4CFD, 255);
        loop.Redraw();
        Assert.True(loop.AreaMapKept);
        Assert.True(state.Map(20)!.AreaMapAllowed);
    }

    private sealed class NullUi : IAreaUi
    {
        public void Message(AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }
}

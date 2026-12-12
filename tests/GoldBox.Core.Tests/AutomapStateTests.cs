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

    // -----------------------------------------------------------------------------------------------------------------
    // Stitched areas (docs/automap.md "Stitched areas")
    // -----------------------------------------------------------------------------------------------------------------

    /// <summary>A 4 × 3 room at (4..7, 4..6) closed by walls on its own squares; the rest open.</summary>
    private static AreaMap Room(int id = 32)
    {
        var planes = new byte[AreaMap.PlanesLength];
        void Wall(int x, int y, int face, int type)
        {
            // plane 0: N (high nibble) and E (low nibble); plane 1: S and W (geo-format.md)
            int plane = face is Facing.North or Facing.East ? 0 : 1;
            int shift = face is Facing.North or Facing.South ? 4 : 0;
            planes[plane * AreaMap.PlaneSize + y * 16 + x] |= (byte)(type << shift);
        }
        for (int x = 4; x <= 7; x++)
        {
            Wall(x, 4, Facing.North, 1);
            Wall(x, 6, Facing.South, 1);
        }
        for (int y = 4; y <= 6; y++)
        {
            Wall(4, y, Facing.West, 1);
            Wall(7, y, Facing.East, 1);
        }
        return new AreaMap(planes, id);
    }

    [Theory]
    [InlineData(0, 0, -1)]
    [InlineData(1, 1, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(3, -1, 0)]
    public void A_turned_room_moves_the_big_map_by_facing_plus_the_turn(int rot, int dx, int dy)
    {
        // The step vector adds facing + $4CFF: the square north of the party lies (dx, dy) from the pair.
        var place = StitchPlacement.Through(5, 5, 40, 30, rot);
        Assert.Equal((40, 30), place.Big(5, 5));
        Assert.Equal((40 + dx, 30 + dy), place.Big(5, 4));
        Assert.Equal(rot * 2, place.BigFacing(Facing.North));
        Assert.Equal((rot + 1) % 4 * 2, place.BigFacing(Facing.East));
    }

    [Fact]
    public void The_big_map_wraps_at_100_as_block_80s_step_does()
    {
        var place = StitchPlacement.Through(5, 5, 0, 99, 0);
        Assert.Equal((99, 99), place.Big(4, 5));
        Assert.Equal((0, 0), place.Big(5, 6));
    }

    [Fact]
    public void A_stitched_record_copies_seen_squares_faces_and_the_room_turned_onto_the_big_map()
    {
        var s = new AutomapState();
        // Party at (5, 5) facing east in a room turned once (east on the small map is south on the big map), pair (50, 20).
        s.RecordStitched(32, Room(), 5, 5, Facing.East, StitchPlacement.Through(5, 5, 50, 20, 1));
        var r = s.Stitched(32)!;
        Assert.Null(s.Map(32));                               // nothing on the 16 × 16 record
        Assert.True(r.Visited(50, 20));
        Assert.True(r.Seen(50, 21) && r.Seen(50, 22));      // (6, 5) and (7, 5): south on the big map
        Assert.False(r.Seen(50, 23));                         // (8, 5) lies past the east wall
        Assert.Equal(FaceCode.Wall, r.Face(50, 22, Facing.South)); // (7, 5)'s east wall, turned
        Assert.Equal(FaceCode.None, r.Face(50, 21, Facing.South));
        // The room: all 12 squares, the corner (4, 4) at big (50 + 1, 20 − 1) with its north (→ east) and west (→ north) walls.
        Assert.True(r.InRoom(51, 19));
        Assert.Equal(FaceCode.Wall, r.Face(51, 19, Facing.East));
        Assert.Equal(FaceCode.Wall, r.Face(51, 19, Facing.North));
        Assert.Equal(12, Enumerable.Range(0, 100 * 100).Count(k => r.InRoom(k % 100, k / 100)));
    }

    private static (EclVm Vm, AreaLoop Loop, AutomapState State, AutomapTracker Tracker) SotsbRig(int script, AreaMap map)
    {
        var vm = new EclVm(new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13), new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), script, 3);
        var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
        loop.SetMap(map);
        var state = new AutomapState();
        var tracker = new AutomapTracker(state, () => true);
        tracker.Attach(loop);
        vm.Memory.Write(vm.Profile.Cells.ViewFlag, 1);
        vm.Memory.Write(0x4BFB, 1);
        return (vm, loop, state, tracker);
    }

    [Fact]
    public void Tracker_in_a_stitched_area_records_on_the_scripts_pair()
    {
        var (vm, loop, state, tracker) = SotsbRig(80, Room(80));
        vm.Memory.Position.X = 5;
        vm.Memory.Position.Y = 5;
        vm.Memory.Position.Facing = Facing.East;
        vm.Memory.Write(0x4CFD, 60);
        vm.Memory.Write(0x4CFE, 70);
        vm.Memory.Write(0x4CFF, 2);                          // block 80 does not turn: $4CFF ignored
        loop.Redraw();
        var r = state.Stitched(80)!;
        Assert.True(r.Visited(60, 70) && r.Seen(62, 70));
        Assert.Equal((80, 60, 70, Facing.East), tracker.StitchedParty);
        // A step east: pair and square both move one.
        vm.Memory.Write(0x4CFD, 61);
        vm.Memory.Position.X = 6;
        loop.Redraw();
        Assert.True(r.Visited(61, 70));
        Assert.Equal((80, 61, 70, Facing.East), tracker.StitchedParty);
        // A silent move: the party lands elsewhere on the small map with a new pair.
        vm.Memory.Position.X = 1;
        vm.Memory.Position.Y = 1;
        vm.Memory.Write(0x4CFD, 10);
        vm.Memory.Write(0x4CFE, 90);
        loop.Redraw();
        Assert.True(r.Visited(10, 90));
        // Pair 255: outside the big map, the 16 × 16 record as before.
        vm.Memory.Write(0x4CFD, 255);
        loop.Redraw();
        Assert.Null(tracker.StitchedParty);
        Assert.True(state.Map(80)!.Visited(1, 1));
    }

    [Fact]
    public void Block_81_lies_at_its_maps_own_place_whatever_an_escort_writes()
    {
        // Block 81's map sits once on the big map at offset 49, 79 (entries, block 82's pair, every counted step; s170);
        // its escorts write pairs a row lower (2,15 -> 51,95): the automap keeps the village where it is.
        var (vm, loop, state, tracker) = SotsbRig(81, Room(81));
        vm.Memory.Position.X = 5;
        vm.Memory.Position.Y = 5;
        vm.Memory.Position.Facing = Facing.East;
        vm.Memory.Write(0x4CFD, 54);
        vm.Memory.Write(0x4CFE, 85);                     // 54,85 = 5,5 + (49, 80): an escort's pair
        loop.Redraw();
        Assert.True(state.Stitched(81)!.Visited(54, 84));
        Assert.Equal((81, 54, 84, Facing.East), tracker.StitchedParty);
    }

    [Fact]
    public void A_table_move_face_is_drawn_as_walked_through()
    {
        // The mines' step vector turns wall 1 into a table move (block 49 L80FF; s170): the room's wall-1 faces are walked
        // through on the big map, so they are copied as passable; block 32 has no such wall and keeps them as walls.
        var (vm, loop, state, _) = SotsbRig(49, Room(49));
        vm.Memory.Position.X = 6;
        vm.Memory.Position.Y = 5;
        vm.Memory.Position.Facing = Facing.East;
        vm.Memory.Write(0x4CFD, 50);
        vm.Memory.Write(0x4CFE, 50);
        vm.Memory.Write(0x4C69, 2);
        loop.Redraw();
        Assert.Equal(FaceCode.Passable, state.Stitched(49002)!.Face(51, 50, Facing.East)); // 7,5's east face
        var (vm32, loop32, state32, _) = SotsbRig(32, Room(32));
        vm32.Memory.Position.X = 6;
        vm32.Memory.Position.Y = 5;
        vm32.Memory.Position.Facing = Facing.East;
        vm32.Memory.Write(0x4CFD, 50);
        vm32.Memory.Write(0x4CFE, 50);
        vm32.Memory.Write(0x4CFF, 0);
        loop32.Redraw();
        Assert.Equal(FaceCode.Wall, state32.Stitched(32)!.Face(51, 50, Facing.East));
    }

    [Fact]
    public void The_mines_are_stitched_per_level_and_a_script_without_a_pair_records_the_16_by_16_map()
    {
        var (vm, loop, state, tracker) = SotsbRig(49, Room(49));
        vm.Memory.Position.X = 5;
        vm.Memory.Position.Y = 5;
        vm.Memory.Write(0x4CFD, 50);                     // every level starts at 50, 50 off the lift
        vm.Memory.Write(0x4CFE, 50);
        vm.Memory.Write(0x4C69, 3);                      // level 3 (block 48's lift)
        loop.Redraw();
        vm.Memory.Write(0x4C69, 4);
        vm.Memory.Position.X = 6;
        loop.Redraw();
        Assert.Equal([49003, 49004], state.StitchedIds);
        Assert.True(state.Stitched(49003)!.Visited(50, 50));
        Assert.True(state.Stitched(49004)!.Visited(50, 50));
        Assert.False(state.Stitched(49003)!.Visited(51, 50));
        Assert.Equal("AREA 49 LEVEL 4", AutomapTracker.AreaName(49004));
        Assert.Equal((49004, 50, 50, Facing.North), tracker.StitchedParty);

        var (vm2, loop2, state2, _) = SotsbRig(64, Room(64)); // moves silently but keeps no pair
        vm2.Memory.Position.X = 5;
        vm2.Memory.Position.Y = 5;
        vm2.Memory.Write(0x4CFD, 50);
        vm2.Memory.Write(0x4CFE, 50);
        loop2.Redraw();
        Assert.Empty(state2.StitchedIds);
        Assert.True(state2.Map(64)!.Visited(5, 5));
    }

    [Fact]
    public void A_version_1_section_loads_with_no_stitched_areas_and_a_stitched_one_round_trips()
    {
        // A section written before stitched areas existed (version 1, maps only).
        var old = """{"version":1,"maps":{"20":{"seen":"8000000000000000000000000000000000000000000000000000000000000000","visited":"8000000000000000000000000000000000000000000000000000000000000000","areaMap":true,"notes":[{"x":3,"y":4,"id":"INN","text":"THE INN"}]}}}""";
        var t = new AutomapState();
        t.Load(System.Text.Json.Nodes.JsonNode.Parse(old));
        Assert.Empty(t.StitchedIds);
        Assert.True(t.Map(20)!.Visited(0, 0));
        Assert.Equal("INN", t.Map(20)!.Note(3, 4)!.Id);
        Assert.Null(t.ToJson()!["areas"]);

        // A stitched area alone still writes a section, and it round-trips (squares, faces, room, notes).
        var s = new AutomapState();
        s.RecordStitched(32, Room(), 5, 5, Facing.East, StitchPlacement.Through(5, 5, 98, 20, 1));
        s.SetStitchedNote(32, 98, 21, "dr", "a door");
        var json = s.ToJson()!.ToJsonString();
        Assert.Contains("\"areas\"", json);
        var u = new AutomapState();
        u.Load(System.Text.Json.Nodes.JsonNode.Parse(json));
        Assert.Equal(json, u.ToJson()!.ToJsonString());
        Assert.Equal([32], u.StitchedIds);
        var r = u.Stitched(32)!;
        Assert.True(r.Visited(98, 20) && r.InRoom(99, 19));
        Assert.Equal(FaceCode.Wall, r.Face(98, 22, Facing.South));
        Assert.Equal(new AutomapNote("DR", "A DOOR"), r.Note(98, 21));
        Assert.False(u.IsEmpty);
        u.Clear();
        Assert.True(u.IsEmpty);
        Assert.Null(u.ToJson());
    }

    private sealed class NullUi : IAreaUi
    {
        public void Message(AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The debug tools' game side (docs/debug-tools.md): teleport, set event, enemies to 1 HP, the events overlay's text,
/// the typed numbers, and the ECL monitor's formatting and listing. Synthetic maps and scripts, no game files.
/// </summary>
public class DebugToolsTests
{
    /// <summary>A map with a wall type 3 on the north face of (5, 2) and event bytes at (5, 2) and (6, 2).</summary>
    private static AreaMap Map()
    {
        var planes = new byte[AreaMap.PlanesLength];
        planes[2 * 16 + 5] = 0x30;
        planes[2 * AreaMap.PlaneSize + 2 * 16 + 5] = 0x83;
        planes[2 * AreaMap.PlaneSize + 2 * 16 + 6] = 0x80;
        return new AreaMap(planes, 20);
    }

    private static AreaLoop Loop()
    {
        var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 20, 2);
        var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
        loop.SetMap(Map());
        vm.Memory.ViewMode = 1;
        return loop;
    }

    [Fact]
    public void Teleport_moves_the_party_reads_the_square_again_and_redraws_with_no_vector_and_no_time()
    {
        var loop = Loop();
        var m = loop.Memory;
        m.Position.X = 9;
        m.Position.Y = 9;
        m.Position.Facing = Facing.South;
        loop.DoorFlags.Bash = false;
        long minutes = GameClock.TotalMinutes(m);
        int redraws = 0;
        loop.Redrawn += () => redraws++;
        Assert.Null(DebugTools.Teleport(loop, 5, 2, Facing.North));
        Assert.Equal((5, 2, Facing.North), (m.Position.X, m.Position.Y, (int)m.Position.Facing));
        Assert.Equal(3, m.Position.WallAhead);
        Assert.Equal(0x83, m.Position.EventByte);
        Assert.True(loop.DoorFlags.Bash);
        Assert.Equal(1, redraws);
        Assert.Equal(minutes, GameClock.TotalMinutes(m));
        Assert.Empty(loop.Runs); // no vector ran
        Assert.Equal(0, m.Read(AreaLoop.PreviousX)); // the square before the last step is left alone
    }

    [Fact]
    public void Teleport_refuses_off_the_map_a_diagonal_and_outside_the_3d_view()
    {
        var loop = Loop();
        Assert.Equal(DebugTools.Refusal.OffMap, DebugTools.Teleport(loop, 16, 2, Facing.North));
        Assert.Equal(DebugTools.Refusal.NotCardinal, DebugTools.Teleport(loop, 1, 2, 1));
        loop.Memory.ViewMode = 0;
        loop.Memory.Write(AreaLoop.View3DCell, 0);
        Assert.Equal(DebugTools.Refusal.NotIn3D, DebugTools.Teleport(loop, 1, 2, Facing.North));
        Assert.Equal((0, 0), (loop.Memory.Position.X, loop.Memory.Position.Y));
    }

    [Fact]
    public void Set_event_writes_plane_2_and_the_partys_own_square_is_read_again()
    {
        var loop = Loop();
        Assert.True(DebugTools.SetEvent(loop, 3, 4, 0x42));
        Assert.Equal(0x42, loop.Map!.Event(3, 4));
        Assert.Equal(0, loop.Memory.Position.EventByte); // not the party's square
        loop.Memory.Position.X = 5;
        loop.Memory.Position.Y = 2;
        Assert.True(DebugTools.SetEvent(loop, 5, 2, 0x07));
        Assert.Equal(0x07, loop.Memory.Position.EventByte);
        Assert.False(DebugTools.SetEvent(loop, -1, 2, 1));
    }

    [Fact]
    public void Enemies_in_play_drop_to_1_hp_and_nothing_else_changes()
    {
        EclCharacter C(byte hostile, byte inPlay, byte hp)
        {
            var c = new EclCharacter();
            c[FightRules.Hostile] = hostile;
            c[FightRules.InPlay] = inPlay;
            c[FightRules.Hp] = hp;
            return c;
        }
        var list = new[] { C(1, 1, 9), C(1, 1, 1), C(1, 0, 9), C(0, 1, 9), C(1, 1, 0), C(1, 1, 30) };
        Assert.Equal(2, DebugTools.EnemiesToOneHp(list));
        Assert.Equal([1, 1, 9, 9, 0, 1], list.Select(c => (int)c[FightRules.Hp]));
    }

    [Fact]
    public void The_events_overlay_shows_the_byte_in_hex_but_not_zero_or_the_sky_bit_alone()
    {
        var map = Map();
        Assert.Equal("83", DebugTools.EventLabel(map, 5, 2));
        Assert.Null(DebugTools.EventLabel(map, 6, 2));
        Assert.Null(DebugTools.EventLabel(map, 0, 0));
    }

    [Theory]
    [InlineData("12", 255, 12)]
    [InlineData("$1F", 255, 31)]
    [InlineData("0x1f", 255, 31)]
    [InlineData("256", 255, null)]
    [InlineData("$", 255, null)]
    [InlineData("1A", 255, null)]
    public void Typed_numbers_are_decimal_or_hex_after_a_dollar(string text, int max, int? value) =>
        Assert.Equal(value, DebugTools.ParseNumber(text, max));

    // -----------------------------------------------------------------------------------------------------------------
    // The ECL monitor
    // -----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Instructions_are_formatted_as_ecl_py_writes_them()
    {
        // COMPARE [$4ABB], #254 ; GOTO $9A2F ; SAVE #$0010.w, [$4A00].w ; an unhandled opcode
        byte[] block = [0x13, 0x88, 0x03, 0x01, 0xBB, 0x4A, 0x00, 0xFE, 0x01, 0x02, 0x2F, 0x9A, 0x09, 0x02, 0x10, 0x00, 0x03, 0x00, 0x4A];
        var cmp = EclDecoder.DecodeInstruction(block, 2);
        Assert.Equal("COMPARE    [$4ABB], #254", EclMonitor.Format(cmp));
        var go = EclDecoder.DecodeInstruction(block, 2 + cmp.Size);
        Assert.Equal("GOTO       L9A2F", EclMonitor.Format(go));
        var save = EclDecoder.DecodeInstruction(block, 2 + cmp.Size + go.Size);
        Assert.Equal("SAVE       #$0010.w, [$4A00].w", EclMonitor.Format(save));
    }

    [Fact]
    public void The_listing_marks_the_pc_decodes_from_the_live_area_and_writes_nothing()
    {
        var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
        var asm = new EclAsm();
        asm.Op(EclOpcodes.Exit).Op(EclOpcodes.Exit).Op(EclOpcodes.Exit);
        vm.LoadScriptBlock(asm.Build(), 20, 2);
        var before = vm.Memory.ScriptArea.ToArray();
        int diags = vm.Diagnostics.Count;
        vm.Pc = vm.Vectors[0];
        var monitor = new EclMonitor();
        var lines = monitor.Listing(vm, vm.Pc, 2, 3);
        Assert.Contains(lines, l => l.AtPc && l.Address == vm.Pc && l.Text == "EXIT");
        Assert.Equal(before, vm.Memory.ScriptArea.ToArray());
        Assert.Equal(diags, vm.Diagnostics.Count);
        Assert.Equal(vm.Pc, monitor.Previous(vm, monitor.Next(vm, vm.Pc)));
    }

    [Fact]
    public void Watched_cells_read_with_no_diagnostic_and_unlisted_specials_read_nothing()
    {
        var m = new EclMemory();
        m.Write(0x49FB, 1);
        m.Position.X = 7;
        Assert.Equal((ushort)1, EclMonitor.Watch(m, 0x49FB));
        Assert.Equal((ushort)7, EclMonitor.Watch(m, 0xC04B));
        Assert.Null(EclMonitor.Watch(m, 0x0123));
    }

    private sealed class NullUi : IAreaUi
    {
        public void Message(AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }
}

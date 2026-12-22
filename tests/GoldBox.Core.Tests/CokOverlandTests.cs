using GoldBox.Core.Doors;
using GoldBox.Core.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using System.Linq;
using Xunit;

namespace GoldBox.Core.Tests;

public class CokOverlandTests
{
    private static EclMemory NewMemory()
    {
        return new EclMemory(profile: EclProfiles.Cok12);
    }

    [Theory]
    [InlineData(0, 0, -1)]
    [InlineData(1, 1, -1)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 0, 1)]
    [InlineData(5, -1, 1)]
    [InlineData(6, -1, 0)]
    [InlineData(7, -1, -1)]
    public void Step_Moves_From_10_7_By_Facing_And_Saves_From_Cells(int facing, int dx, int dy)
    {
        var m = NewMemory();
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)10);
        m.StoreRaw(0x4BC4, (ushort)7);
        var host = new ScriptedEclHost();

        CokOverland.Step(m, facing, host);

        int expectedX = 10 + dx;
        int expectedY = 7 + dy;

        Assert.Equal((ushort)expectedX, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)expectedY, m.Cell(0x4BC4) ?? 0);
        Assert.Equal((ushort)10, m.Cell(0x4BF0) ?? 0);
        Assert.Equal((ushort)7, m.Cell(0x4BF1) ?? 0);
    }

    [Fact]
    public void Step_Clamps_At_Map_Edges()
    {
        var m = NewMemory();
        m.GameMode = 3;
        var host = new ScriptedEclHost();

        m.StoreRaw(0x4BC3, (ushort)0);
        m.StoreRaw(0x4BC4, (ushort)0);
        CokOverland.Step(m, 7, host);
        Assert.Equal((ushort)0, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)0, m.Cell(0x4BC4) ?? 0);

        m.StoreRaw(0x4BC3, (ushort)37);
        m.StoreRaw(0x4BC4, (ushort)14);
        CokOverland.Step(m, 3, host);
        Assert.Equal((ushort)37, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)14, m.Cell(0x4BC4) ?? 0);
    }

    [Fact]
    public void Step_Facing_8_Does_Not_Move()
    {
        var m = NewMemory();
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)12);
        m.StoreRaw(0x4BC4, (ushort)5);
        var host = new ScriptedEclHost();

        CokOverland.Step(m, 8, host);

        Assert.Equal((ushort)12, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)5, m.Cell(0x4BC4) ?? 0);
        Assert.Equal((ushort)12, m.Cell(0x4BF0) ?? 0);
        Assert.Equal((ushort)5, m.Cell(0x4BF1) ?? 0);
    }

    [Fact]
    public void Step_Advances_Clock_Once()
    {
        var m = NewMemory();
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)10);
        m.StoreRaw(0x4BC4, (ushort)7);
        var host = new ScriptedEclHost();

        CokOverland.Step(m, 2, host);

        Assert.Contains("AdvanceClock 12 3", host.Calls);
        Assert.Single(host.Calls.Where(c => c == "AdvanceClock 12 3"));
    }

    [Fact]
    public void TryStep_Returns_False_For_Wrong_GameMode_And_Does_Not_Change_State()
    {
        var m = NewMemory();
        m.GameMode = 4;
        m.StoreRaw(0x4BC3, (ushort)10);
        m.StoreRaw(0x4BC4, (ushort)7);
        m.StoreRaw(0x7EC9, (ushort)0);
        m.Position.Facing = 2;
        var host = new ScriptedEclHost();

        bool ran = CokOverland.TryStep(m, host);

        Assert.False(ran);
        Assert.Equal((ushort)10, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)7, m.Cell(0x4BC4) ?? 0);
        Assert.DoesNotContain("AdvanceClock 12 3", host.Calls);
    }

    [Fact]
    public void TryStep_Returns_False_When_CancelCell_Is_FF_And_Leaves_Cell_Unchanged()
    {
        var m = NewMemory();
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)10);
        m.StoreRaw(0x4BC4, (ushort)7);
        m.StoreRaw(0x7EC9, (ushort)0xFF);
        m.Position.Facing = 2;
        var host = new ScriptedEclHost();

        bool ran = CokOverland.TryStep(m, host);

        Assert.False(ran);
        Assert.Equal((ushort)0xFF, m.Cell(0x7EC9) ?? 0);
        Assert.Equal((ushort)10, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)7, m.Cell(0x4BC4) ?? 0);
        Assert.DoesNotContain("AdvanceClock 12 3", host.Calls);
    }

    [Fact]
    public void TryStep_Returns_True_And_Moves_When_GameMode_3_And_CancelCell_Clear()
    {
        var m = NewMemory();
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)10);
        m.StoreRaw(0x4BC4, (ushort)7);
        m.StoreRaw(0x7EC9, (ushort)0);
        m.Position.Facing = 2;
        var host = new ScriptedEclHost();

        bool ran = CokOverland.TryStep(m, host);

        Assert.True(ran);
        // facing 2 => dx=1, dy=0
        Assert.Equal((ushort)11, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)7, m.Cell(0x4BC4) ?? 0);
        Assert.Equal((ushort)10, m.Cell(0x4BF0) ?? 0);
        Assert.Equal((ushort)7, m.Cell(0x4BF1) ?? 0);
        Assert.Contains("AdvanceClock 12 3", host.Calls);
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    /// <summary>
    /// The game host's step (AreaLoop.Execute → Vm.RunStepAfterRead → VmStep, the live path PorGame runs for CoK) takes
    /// tpov_0092:0e77's overland branch in game mode 3: the Down arrow sets facing 4 (tpov_0092:09ec), the square moves,
    /// the from-cells are written and 12 hours pass on CoK's clock words (hours $4BC9), as the DOSBox-X trace
    /// overland_walk's first step (1, 3) south to (1, 4).
    /// </summary>
    [Fact]
    public void The_area_loop_down_key_takes_the_overland_step_in_game_mode_3()
    {
        var m = NewMemory();
        var vm = new EclVm(m, new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 1, 1);
        m.GameMode = 3;
        m.StoreRaw(0x4BC3, (ushort)1);
        m.StoreRaw(0x4BC4, (ushort)3);
        m.StoreRaw(0x4CF7, (ushort)1);
        m.StoreRaw(0x7EC9, (ushort)0xFF); // the read clears it
        m.Position.Facing = 0;
        var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NoUi());
        int effectTimeouts = 0;
        loop.EffectTimeout = (count, unit) => effectTimeouts += count == 12 && unit == 3 ? 1 : 100;
        Assert.True(loop.CokOverlandMode);
        Assert.False(loop.ReadsNoKey);
        Assert.True(loop.EndsRead(AreaCommand.TurnAround));

        loop.Execute(AreaCommand.TurnAround);

        Assert.Equal((byte)4, m.Position.Facing);
        Assert.Equal((ushort)1, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)4, m.Cell(0x4BC4) ?? 0);
        Assert.Equal((ushort)1, m.Cell(0x4BF0) ?? 0);
        Assert.Equal((ushort)3, m.Cell(0x4BF1) ?? 0);
        Assert.Equal((ushort)12, m.Cell(0x4BC9) ?? 0);
        Assert.Equal(1, effectTimeouts);

        loop.Execute(AreaCommand.TravelNorthEast); // PgUp: facing 1, dx +1, dy -1
        Assert.Equal((byte)1, m.Position.Facing);
        Assert.Equal((ushort)2, m.Cell(0x4BC3) ?? 0);
        Assert.Equal((ushort)3, m.Cell(0x4BC4) ?? 0);

        loop.Execute(AreaCommand.AreaMap); // not on the mode-3 line: nothing
        Assert.Equal((ushort)2, m.Cell(0x4BC3) ?? 0);

        m.StoreRaw(0x4CF7, (ushort)0); // $4CF7 = 0: the mode-3 read takes no key
        Assert.True(loop.ReadsNoKey);
    }

    /// <summary>
    /// tpov_0092:0e77 after the vector-0 run: mode 3 with $7EC9 = 255 (the overland script's move vector cancels)
    /// takes no step and keeps the cell; mode 4 with 255 clears it; other modes clear it and take no step.
    /// </summary>
    [Theory]
    [InlineData(3, 0xFF, false, 0xFF)]
    [InlineData(3, 0, true, 0)]
    [InlineData(4, 0xFF, false, 0)]
    [InlineData(4, 0, true, 0)]
    [InlineData(2, 0xFF, false, 0)]
    [InlineData(0, 7, false, 0)]
    public void The_step_after_the_read_follows_the_game_mode_and_the_cancel_cell(int mode, int cancel, bool steps, int after)
    {
        var m = NewMemory();
        var vm = new EclVm(m, new ScriptedEclHost());
        vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 1, 1);
        m.GameMode = (byte)mode;
        m.StoreRaw(0x7EC9, (ushort)cancel);
        bool stepped = false;
        vm.RunStepAfterRead(_ => stepped = true);
        Assert.Equal(steps, stepped);
        Assert.Equal((ushort)after, m.Cell(0x7EC9) ?? 0);
    }

    /// <summary>tpov_0096:0005: the marker's cell is the party's square + 1, on the overland's big picture only.</summary>
    [Fact]
    public void The_marker_stands_one_cell_in_from_the_square_on_picture_79()
    {
        var m = new EclMemory(profile: EclProfiles.Cok12);
        m.StoreRaw(CokOverland.CellX, 37);
        m.StoreRaw(CokOverland.CellY, 14);
        Assert.Equal((38, 15), CokOverland.MarkerCell(m, 0x79));
        Assert.Null(CokOverland.MarkerCell(m, 0x78));
        Assert.Null(CokOverland.MarkerCell(m, 0xFF));
        Assert.Null(CokOverland.MarkerCell(new EclMemory(profile: EclProfiles.Sotsb13), 0x79));
    }
}

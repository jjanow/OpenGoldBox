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
}

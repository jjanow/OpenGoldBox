using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

public class CotabBackdropTests
{
    private static readonly byte[] Sky = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    [Fact]
    public void CurseSkyIndexComesFromItsOwnCells()
    {
        // tpov_010d:00ba: DS:7224 = sky list[$4BFD], or [$4BFE] on an event byte >= 0x80 (PoR: $49FD / $49FE).
        var m = new EclMemory(profile: EclProfiles.Cotab13);
        Assert.Equal(0x4BFD, m.SkyCell);
        m.Write(0x4BFD, 11);
        m.Write(0x4BFE, 9);
        Assert.Equal(11, BackdropRule.For(m, Sky, 0).Sky);
        Assert.Equal(9, BackdropRule.For(m, Sky, 0x80).Sky);
        Assert.Equal(0x49FD, new EclMemory().SkyCell);
    }

    [Fact]
    public void CurseSkyIsLatchedAtTheRedrawAndKeptUntilTheNext()
    {
        // tpov_010d:00ba stores DS:7224; the draw tpov_0116:0184 reads DS:7224, so a store into the cells between two
        // redraws shows only at the second (DOSBox-X s122, script 67 entered from script 1).
        var m = new EclMemory(profile: EclProfiles.Cotab13);
        m.Write(0x4BFD, 11);
        m.Write(0x4BFE, 9);
        Assert.Null(m.SkyLatched);                               // before any redraw: the cells
        // The redraw's 3D test is Curse's own cell $4BE6 (area word 0x1CC), no view mode and not PoR's $49E6.
        m.ViewMode = 1;
        Assert.False(AreaLoop.Draws3D(m));
        CotabBackdrop.LatchSky(m);
        Assert.Null(m.SkyLatched);
        m.Write(0x4BE6, 1);
        Assert.True(AreaLoop.Draws3D(m));
        m.Position.EventByte = 0x80;
        CotabBackdrop.LatchSky(m);
        Assert.Equal((byte)9, m.SkyLatched);
        m.Write(0x4BFE, 13);
        m.Write(0x4BFD, 8);
        Assert.Equal(9, BackdropRule.For(m, Sky, 0x80).Sky);
        Assert.Equal(9, BackdropRule.For(m, Sky, 0).Sky);        // the event byte chose the cell at the redraw
        CotabBackdrop.LatchSky(m);
        Assert.Equal(13, BackdropRule.For(m, Sky, 0x80).Sky);
        m.Position.EventByte = 0;
        CotabBackdrop.LatchSky(m);
        Assert.Equal(8, BackdropRule.For(m, Sky, 0x80).Sky);

        // PoR's draw reads the cells: no latch.
        var por = new EclMemory();
        por.Write(0x49FD, 11);
        CotabBackdrop.LatchSky(por);
        Assert.Null(por.SkyLatched);
        por.Write(0x49FD, 12);
        Assert.Equal(12, BackdropRule.For(por, Sky, 0).Sky);
    }

    [Fact]
    public void TheRedrawDoesNothingWhileTheLeaveAreaFlagIsSet()
    {
        // tpov_010d:00ba: DS:4FE0 ≠ 0 skips the whole body: no event byte, no sky store, no area-map switch-off, no
        // view (AreaLoop.Redraw raises nothing). PoR's 0x2DCF4 has no such test.
        static (AreaLoop Loop, List<string> Seen) Loop(EclProfile profile, ushort viewFlag, ushort sky)
        {
            var vm = new EclVm(new EclMemory(profile: profile), new ScriptedEclHost());
            vm.LoadScriptBlock(new EclAsm().Op(EclOpcodes.Exit).Build(), 20, 2);
            var loop = new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
            var planes = new byte[AreaMap.PlanesLength];
            planes[2 * AreaMap.PlaneSize + 2 * 16 + 5] = 0x83;
            loop.SetMap(new AreaMap(planes, 20));
            vm.Memory.Write(viewFlag, 1);
            vm.Memory.Write(sky, 11);
            vm.Memory.Write((ushort)(sky + 1), 9);
            vm.Memory.Position.X = 5;
            vm.Memory.Position.Y = 2;
            var seen = new List<string>();
            loop.Redrawn += () => seen.Add("redrawn");
            return (loop, seen);
        }
        var (curse, seen) = Loop(EclProfiles.Cotab13, 0x4BE6, 0x4BFD);
        curse.Vm.LeaveArea = true;
        curse.Redraw();
        Assert.Empty(seen);
        Assert.Equal(0, curse.Memory.Position.EventByte);
        Assert.Null(curse.Memory.SkyLatched);
        curse.Vm.LeaveArea = false;
        curse.Redraw();
        Assert.Single(seen);
        Assert.Equal(0x83, curse.Memory.Position.EventByte);
        Assert.Equal((byte)9, curse.Memory.SkyLatched);          // event byte ≥ 0x80: the cell $4BFE
        curse.Memory.Write(0x4BFE, 13);
        curse.Vm.LeaveArea = true;
        curse.Redraw();
        Assert.Equal((byte)9, curse.Memory.SkyLatched);          // the sky of the last redraw that ran
        // Outdoors ($4BE6 = 0) the redraw reads no event byte and stores no sky, whatever the view mode byte holds.
        curse.Vm.LeaveArea = false;
        curse.Memory.Write(0x4BE6, 0);
        curse.Memory.Position.EventByte = 0;
        curse.Redraw();
        Assert.Equal(0, curse.Memory.Position.EventByte);
        Assert.Equal((byte)9, curse.Memory.SkyLatched);
        Assert.False(curse.InView3D);

        var (por, porSeen) = Loop(EclProfiles.Por13, 0x49E6, 0x49FD);
        por.Vm.LeaveArea = true;
        por.Redraw();
        Assert.Single(porSeen);
        Assert.Equal(0x83, por.Memory.Position.EventByte);
        por.Memory.Write(0x49E6, 0);
        por.Memory.ViewMode = 1;
        Assert.True(AreaLoop.Draws3D(por.Memory));               // PoR: the view mode 1 draws 3D whatever $49E6 holds
        por.Memory.ViewMode = 0;
        Assert.False(AreaLoop.Draws3D(por.Memory));
    }

    [Fact]
    public void EgaPicturesFollowFacingAndHour()
    {
        // tpov_0116:0184, DS:5000 != 0: the ground picture always at row 7, column 2; the north picture and the sun only
        // under sky colour 11 on a square whose event byte is below 0x80.
        Assert.Equal([new(CotabBackdrop.SkyPicture.North, 2, 2), new(CotabBackdrop.SkyPicture.Ground, 7, 2)],
            CotabBackdrop.Pictures(11, 0, 0, 10));
        Assert.Equal([new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Ground, 7, 2)], CotabBackdrop.Pictures(9, 0, 0, 10));
        Assert.Equal([new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Ground, 7, 2)], CotabBackdrop.Pictures(11, 0x80, 0, 10));
        Assert.Equal(new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Sun, 4, 9), CotabBackdrop.Pictures(11, 0, 2, 3)[0]);
        Assert.Equal(new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Sun, 3, 3), CotabBackdrop.Pictures(11, 0, 4, 4)[0]);
        Assert.Single(CotabBackdrop.Pictures(11, 0, 4, 2));
        Assert.Equal(new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Sun, 6, 2), CotabBackdrop.Pictures(11, 0, 6, 17)[0]);
        Assert.Equal(new CotabBackdrop.Placement(CotabBackdrop.SkyPicture.Sun, 3, 8), CotabBackdrop.Pictures(11, 0, 4, 14)[0]);
        Assert.Single(CotabBackdrop.Pictures(11, 0, 4, 16));
        Assert.Single(CotabBackdrop.Pictures(11, 0, 6, 0));
    }

    private sealed class NullUi : IAreaUi
    {
        public void Message(AreaMessage message) { }
        public void Bump() { }
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public bool Camp() => false;
    }
}

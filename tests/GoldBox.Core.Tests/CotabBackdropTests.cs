using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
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
}

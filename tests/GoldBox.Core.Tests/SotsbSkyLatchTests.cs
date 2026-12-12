using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's view redraw <c>tpov_0174:0034</c> stores the sky DS:89D2 (read s173, sotsb13), which the backdrop
/// <c>tpov_017e:017b</c> fills from: a store into $4BFD / $4BFE between two redraws shows only at the second.</summary>
public class SotsbSkyLatchTests
{
    [Fact]
    public void Sotsbs_sky_is_latched_at_the_redraw_with_the_3d_view_up()
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        m.Write(0x4BFD, 11);
        m.Write(0x4BFE, 9);
        SotsbPictures.LatchSky(m);
        Assert.Null(m.SkyLatched);                   // $4BE6 = $4C38 = 0: the outdoor branch stores no sky
        m.Write(0x4BE6, 1);
        SotsbPictures.LatchSky(m);
        Assert.Equal((byte)11, m.SkyLatched);
        m.Write(0x4BFD, 13);                         // a script's store after the redraw
        byte[] list = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];
        Assert.Equal(11, BackdropRule.For(m, list, 0).Sky); // the draw keeps the redraw's sky
        m.Position.EventByte = 0x80;
        SotsbPictures.LatchSky(m);
        Assert.Equal((byte)9, m.SkyLatched);
    }

    [Fact]
    public void Curse_profile_is_not_touched()
    {
        var m = new EclMemory(profile: EclProfiles.Cotab13);
        m.Write(0x4BE6, 1);
        SotsbPictures.LatchSky(m);
        Assert.Null(m.SkyLatched);
    }
}

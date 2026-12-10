using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's view redraw <c>tpov_0174:0034</c> draws the 3D view when area word 0x1CC ($4BE6) or 0x270 ($4C38) is not 0
/// (docs/re/sotsb-view3d.md §5); Curse's tests $4BE6 alone. The pixels of the view were checked against DOSBox-X for
/// wall sets 7 and 13 (s156).
/// </summary>
public class SotsbViewRedrawTests
{
    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, 1, true)]
    [InlineData(0, 0x8000, true)]
    [InlineData(2, 3, true)]
    public void Draws_the_view_on_4BE6_or_4C38(int viewFlag, int second, bool draws)
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13);
        m.Write(0x4BE6, (ushort)viewFlag);
        m.Write(0x4C38, (ushort)second);
        Assert.Equal(draws, AreaLoop.Draws3D(m));
    }

    [Fact]
    public void Curse_tests_4BE6_alone()
    {
        var m = new EclMemory(profile: EclProfiles.Cotab13);
        m.Write(0x4C38, 1);
        Assert.False(AreaLoop.Draws3D(m));
    }
}

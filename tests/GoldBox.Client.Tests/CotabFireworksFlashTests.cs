using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>The fireworks' palette flash <c>tpov_00ac:0068</c> on the Client's surface: register 9 shows colour 15 for
/// one drawn frame (a picture shorter than a frame lasts one Client update).</summary>
public class CotabFireworksFlashTests
{
    [Fact]
    public void The_flash_shows_register_nine_as_white_for_one_frame()
    {
        var surface = new CotabFireworksSurface(_ => false);
        var f = new IndexedFrame(320, 200);
        f[5, 5] = 9;
        f[6, 5] = 3;
        surface.Capture(f);
        CotabFireworks.Flash(surface, 1); // EGA: register 9 := 23, Delay(1), register 9 := 17
        Assert.True(surface.FlashPending);
        surface.Overlay(f);
        Assert.Equal(15, f[5, 5]);
        Assert.Equal(3, f[6, 5]);
        Assert.False(surface.FlashPending);
        f[5, 5] = 9;
        surface.Overlay(f);
        Assert.Equal(9, f[5, 5]); // the next frame is the picture again
    }

    [Fact]
    public void Cga_has_no_flash()
    {
        var surface = new CotabFireworksSurface(_ => false);
        CotabFireworks.Flash(surface, 0);
        Assert.False(surface.FlashPending);
    }
}

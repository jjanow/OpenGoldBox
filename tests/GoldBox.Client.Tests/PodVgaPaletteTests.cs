using GoldBox.Client;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>The Client's VGA palette (docs/re/pod-art.md section 7): the 256 colours follow the DAC.</summary>
public sealed class PodVgaPaletteTests
{
    [Fact]
    public void A_vga_screen_palette_shows_the_dac()
    {
        var dac = VgaPalette.WithEga();
        var p = ScreenPalette.ForVga(dac);
        Assert.Equal(FrameTexture.Ega[6], p.Colours[6]); // the EGA brown in 0..15
        Assert.Equal(FrameTexture.Ega[13], p.Colours[13]);
        dac.Load(144, [63, 0, 0, 0, 63, 0]);
        Assert.Equal(new Microsoft.Xna.Framework.Color(0, 0, 0), p.Colours[144]);
        p.SyncVga();
        Assert.Equal(new Microsoft.Xna.Framework.Color(255, 0, 0), p.Colours[144]);
        Assert.Equal(new Microsoft.Xna.Framework.Color(0, 255, 0), p.Colours[145]);
    }
}

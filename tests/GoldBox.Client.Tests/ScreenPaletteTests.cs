using GoldBox.Client;

namespace GoldBox.Client.Tests;

/// <summary>
/// <see cref="ScreenPalette"/>'s runs: past 14 distinct palettes every further one shares the last run, rewritten at
/// each call (SotSB's Amiga pictures bring some 40 palettes; docs/re/sotsb-amiga-art.md §2).
/// </summary>
public class ScreenPaletteTests
{
    private static byte[] Palette(int k) => [.. Enumerable.Range(0, 48).Select(i => (byte)(i * 5 + k))];

    [Fact]
    public void Palettes_past_the_fourteenth_share_the_last_run_with_their_own_colours()
    {
        var p = new ScreenPalette();
        var bases = Enumerable.Range(1, 14).Select(k => p.Base(Palette(k))).ToList();
        Assert.Equal(Enumerable.Range(1, 14).Select(k => k * 16), bases);
        Assert.Equal(32, p.Base(Palette(2))); // a known palette keeps its run
        Assert.Equal(ScreenPalette.OverflowRun, p.Base(Palette(20)));
        Assert.Equal(Palette(20)[3], p.Colours[ScreenPalette.OverflowRun + 1].R);
        Assert.Equal(ScreenPalette.OverflowRun, p.Base(Palette(21)));
        Assert.Equal(Palette(21)[3], p.Colours[ScreenPalette.OverflowRun + 1].R);
        Assert.Equal(ScreenPalette.OverflowRun, p.Base(Palette(20)));
        Assert.Equal(Palette(20)[3], p.Colours[ScreenPalette.OverflowRun + 1].R);
        Assert.Throws<InvalidOperationException>(() => p.Reserve("late"));
    }
}

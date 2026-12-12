using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// Curse's and SotSB's Amiga title pages against FS-UAE frames (s170): <c>page1.png</c> … <c>page5.png</c> under
/// <c>tests/fixtures-private/GAME/…</c>, 320×200 RGB, FS-UAE 3.2.35's own screenshot (F12+S) halved, A500 PAL,
/// Kickstart 1.3, both disks, no input. Each page is composed from the module's TITLE blocks (Amiga variant) as the
/// Client draws them: block 1; block 2; block 3 at its cell over block 2; block 4 at its cell over block 2; block 5.
/// A frame pixel counts as the module palette's nearest colour (fixtures are indexed PNGs holding the frame's own
/// colours).
/// </summary>
public static class AmigaTitleFrames
{
    private static string? Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private") is var p && Directory.Exists(p))
                return p;
        return null;
    }

    /// <param name="fixture">The frames' folder under <c>tests/fixtures-private</c>.</param>
    /// <param name="cell3">Block 3's text cell (column, row).</param>
    /// <param name="cell4">Block 4's text cell.</param>
    /// <param name="page5">The part of page 5 compared (x, y, width, height); null: the whole screen.</param>
    /// <param name="exactColours">Every frame colour must equal its palette colour exactly (Curse); else the nearest
    /// colour counts (SotSB, whose fades can stop one step short: sotsb-amiga-art.md section 5a).</param>
    public static void AssertPages(GameModule module, string fixture, (int Column, int Row) cell3, (int Column, int Row) cell4,
        (int X, int Y, int W, int H)? page5 = null, bool exactColours = false)
    {
        // Without the private fixtures (the public tree) there is nothing to compare, as the real-data tests skip.
        if (Root() is not { } root || !Directory.Exists(Path.Combine(root, fixture)))
            return;
        var blocks = Enumerable.Range(1, 5).Select(b => module.Art("TITLE", b, PorArtChoice.Amiga)).ToArray();
        Assert.All(blocks, b => Assert.Equal("amiga", b?.Variant));
        var palette = blocks[1]!.PaletteRgb;
        byte[] Page(params (PorArtImage Art, int Column, int Row)[] parts)
        {
            var s = new byte[320 * 200];
            foreach (var (art, col, row) in parts)
            {
                var f = art.Frames[0];
                for (int y = 0; y < f.Height; y++)
                    for (int x = 0; x < f.Width; x++)
                        s[(8 * row + y) * 320 + 8 * col + x] = f.Items[0][y * f.Width + x];
            }
            return s;
        }
        var pages = new[]
        {
            Page((blocks[0]!, 0, 0)),
            Page((blocks[1]!, 0, 0)),
            Page((blocks[1]!, 0, 0), (blocks[2]!, cell3.Column, cell3.Row)),
            Page((blocks[1]!, 0, 0), (blocks[3]!, cell4.Column, cell4.Row)),
            Page((blocks[4]!, 0, 0)),
        };
        for (int k = 0; k < 5; k++)
        {
            var bytes = File.ReadAllBytes(Path.Combine(root, fixture, $"page{k + 1}.png"));
            var (w, h, px) = IndexedPng.Decode(bytes);
            var framePal = IndexedPng.Palette(bytes)!;
            Assert.Equal((320, 200), (w, h));
            // Each frame colour as the module palette's nearest colour (exact on Curse; SotSB's fade-in can end one of its
            // 72 steps short and leave two pens one OCS level low: sotsb-amiga-art.md section 5a).
            int Dist(int fc, int c) => Enumerable.Range(0, 3).Sum(j => (framePal[3 * fc + j] - palette[3 * c + j]) * (framePal[3 * fc + j] - palette[3 * c + j]));
            int Nearest(int fc) => Enumerable.Range(0, 16).MinBy(c => Dist(fc, c));
            var map = Enumerable.Range(0, framePal.Length / 3).Select(Nearest).ToArray();
            if (exactColours)
                Assert.All(Enumerable.Range(0, map.Length), fc => Assert.Equal(0, Dist(fc, map[fc])));
            var (x0, y0, ww, hh) = k == 4 && page5 is { } r ? r : (0, 0, 320, 200);
            int compared = 0, differ = 0;
            for (int y = y0; y < y0 + hh; y++)
                for (int x = x0; x < x0 + ww; x++)
                {
                    compared++;
                    if (map[px[y * 320 + x]] != pages[k][y * 320 + x])
                        differ++;
                }
            Assert.True(differ == 0, $"{fixture} page {k + 1}: {differ} of {compared} pixels differ");
        }
    }
}

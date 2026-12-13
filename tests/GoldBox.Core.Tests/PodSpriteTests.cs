using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's encounter sprites (docs/re/pod-art.md section 9) against DOSBox-X: frame <c>dragons_sprite</c> of
/// <c>pod/dosbox-v1.10/view/</c> (the <c>dragons</c> save: script 16's init shows the dragons at Kuto's gate).
/// </summary>
public sealed class PodSpriteTests
{
    private static (int[] Px, byte[] Rgb) Frame(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", name + ".png");
            if (File.Exists(p))
            {
                var bytes = File.ReadAllBytes(p);
                var (w, h, px) = IndexedPng.Decode(bytes);
                Assert.Equal((320, 200), (w, h));
                return ([.. px], IndexedPng.Palette(bytes)!);
            }
        }
        throw new FileNotFoundException(name);
    }

    /// <summary>
    /// SPRIT 27's first frame (PoD <c>tpov_0111:0a91(1)</c>), composed, prepared by the colour swap PoD
    /// <c>tpov_0111:07fa</c> (0 ↔ 13) and drawn masked at (24, 24): its 3,184 drawn pixels all equal DOSBox-X through
    /// the block's colours; without the swap, the block's colour-0 pixels would be drawn black where DOSBox-X shows the
    /// backdrop (more than 1,000 differ).
    /// </summary>
    [PodFact]
    public void The_dragon_sprite_matches_dosbox()
    {
        var a = PodAnimation.TryDecode(PodArtFiles.Open(PodData.Dir!, "SPRIT1")!.Block(27)!)!;
        Assert.Equal((88, 88, 3), (a.Width, a.Height, a.Frames.Count));
        var dac = VgaPalette.WithEga();
        dac.Load(a.Colours.First, a.Colours.Rgb6);
        var shot = Frame("dragons_sprite");
        (int Drawn, int Diff) Check(IReadOnlyList<byte[]> frames)
        {
            var lo = new IndexedFrame(320, 200);
            var hi = new IndexedFrame(320, 200);
            hi.Clear(0xFF);
            PodSprite.Draw(lo, 24, 24, frames, 1);
            PodSprite.Draw(hi, 24, 24, frames, 1);
            int drawn = 0, diff = 0;
            for (int y = 24; y < 112; y++)
                for (int x = 24; x < 112; x++)
                {
                    if (lo[x, y] != hi[x, y])
                        continue; // see-through: the backdrop shows
                    drawn++;
                    int k = shot.Px[y * 320 + x];
                    if (dac.Colour(lo[x, y]) != (shot.Rgb[3 * k], shot.Rgb[3 * k + 1], shot.Rgb[3 * k + 2]))
                        diff++;
                }
            return (drawn, diff);
        }
        var prepared = Enumerable.Range(0, 3).Select(k => PodSprite.Prepare(a.Compose(k))).ToList();
        Assert.Equal((3184, 0), Check(prepared));
        var raw = Enumerable.Range(0, 3).Select(k => a.Compose(k)).ToList();
        Assert.True(Check(raw).Diff > 1000);
    }
}

using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's EGA mode (docs/re/pod-art.md section 4) against DOSBox-X (<c>MACHINE=ega</c>, POOL4.CFG letter E): frame
/// <c>ega_welcome</c> of <c>pod/dosbox-v1.10/view/</c>, slot A's welcome.
/// </summary>
public sealed class PodEgaTests
{
    /// <summary>
    /// PIC 148's base frame mapped through its <c>egaFallback</c> nibbles (DS:D81E) equals DOSBox-X's EGA screen: 0 of
    /// 7,744 pixels differ; the same picture through the VGA colours differs in most.
    /// </summary>
    [PodFact]
    public void The_ega_picture_is_the_remap()
    {
        string? path = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", "ega_welcome.png");
            if (File.Exists(p))
                path = p;
        }
        Assert.NotNull(path);
        var bytes = File.ReadAllBytes(path);
        var (w, h, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        Assert.Equal((320, 200), (w, h));
        var a = PodAnimation.TryDecode(PodArtFiles.Open(PodData.Dir!, "PIC1")!.Block(148)!)!;
        var f = new IndexedFrame(320, 200);
        VgaDraw.Picture(f, 24, 24, a.Width, a.Height, a.Compose(a.BaseFrame));
        var table = new PodEgaTable();
        table.Load(a.Colours.First, a.Colours.EgaFallback());
        var ega = table.ToEga(f);
        var egaDac = VgaPalette.WithEga();
        var vga = VgaPalette.WithEga();
        vga.Load(a.Colours.First, a.Colours.Rgb6);
        int Diff(IndexedFrame g, VgaPalette dac)
        {
            int diff = 0;
            for (int y = 24; y < 112; y++)
                for (int x = 24; x < 112; x++)
                {
                    int k = px[y * 320 + x];
                    if (dac.Colour(g[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
            return diff;
        }
        Assert.Equal(0, Diff(ega, egaDac));
        Assert.True(Diff(f, vga) > 4000);
    }
    /// <summary>
    /// The 3D screen's window frame (layout PoD <c>root:153b</c>, BORDERS 0) in EGA: its pieces through BORDERS'
    /// <c>egaFallback</c> (DS:D81E) equal DOSBox-X's EGA frame cells (<c>ega_welcome</c>), every pixel.
    /// </summary>
    [PodFact]
    public void The_ega_frame_is_the_remap()
    {
        string? path = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", "ega_welcome.png");
            if (File.Exists(p))
                path = p;
        }
        var bytes = File.ReadAllBytes(path!);
        var (_, _, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        var art = PodViewArt.FromGameDirectory(PodData.Dir!);
        art.LoadBorders(0);
        var b = art.Blocks[2]!;
        var table = new PodEgaTable();
        table.Load(b.Colours.First, b.Colours.EgaFallback());
        var f = new IndexedFrame(320, 200);
        var pieces = PodFrames.Layouts(PodProgram.Open(PodData.Dir!)!)!["view"].Pieces;
        foreach (var p in pieces)
            VgaDraw.Picture(f, 8 * p.Column, 8 * p.Row, 8, 8, b.Items[p.Piece]);
        var ega = table.ToEga(f);
        var dac = VgaPalette.WithEga();
        int diff = 0, cells = 0;
        foreach (var (c, r) in pieces.Select(p => (p.Column, p.Row)).Distinct())
        {
            cells++;
            for (int y = 8 * r; y < 8 * r + 8; y++)
                for (int x = 8 * c; x < 8 * c + 8; x++)
                {
                    int k = px[y * 320 + x];
                    if (dac.Colour(ega[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                        diff++;
                }
        }
        Assert.True(cells > 150);
        Assert.Equal(0, diff);
    }
}

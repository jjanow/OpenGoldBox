using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's encounter pictures in VGA (docs/re/pod-view3d.md section 7) against DOSBox-X: the shipped slot A's welcome
/// picture (frames <c>welcome_*</c> in <c>pod/dosbox-v1.10/view/</c>), and the 3D view after it closes.
/// </summary>
public sealed class PodPictureTests
{
    private static (int[] Px, byte[] Rgb) Frame(string name)
    {
        string? path = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "view", name + ".png");
            if (File.Exists(p))
                path = p;
        }
        Assert.NotNull(path);
        var bytes = File.ReadAllBytes(path);
        var (w, h, px) = IndexedPng.Decode(bytes);
        Assert.Equal((320, 200), (w, h));
        return ([.. px], IndexedPng.Palette(bytes)!);
    }

    private static int Diff((int[] Px, byte[] Rgb) frame, IndexedFrame f, VgaPalette dac, int x0, int y0, int w, int h)
    {
        int diff = 0;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                var c = dac.Colour(f[x, y]);
                int k = frame.Px[y * 320 + x];
                if (c != (frame.Rgb[3 * k], frame.Rgb[3 * k + 1], frame.Rgb[3 * k + 2]))
                    diff++;
            }
        return diff;
    }

    /// <summary>
    /// Slot A's welcome (script 16's PICTURE): PIC 148's base frame, 88 × 88 at (24, 24), drawn as it is through a DAC with
    /// the block's colours 32..255 (the loader's DS:CC1E, PoD <c>tpov_0111:0276</c>) and EGA 0..15: 0 pixels differ
    /// from DOSBox-X in each of three frames 0.7 s apart (PIC 148 has one frame).
    /// </summary>
    [PodFact]
    public void The_welcome_picture_is_pic_148_as_drawn()
    {
        var a = PodAnimation.TryDecode(PodArtFiles.Open(PodData.Dir!, "PIC1")!.Block(148)!)!;
        Assert.Equal((88, 88, 32, 224), (a.Width, a.Height, a.Colours.First, a.Colours.Count));
        Assert.Single(a.Frames); // a still picture: one frame, so the three DOSBox-X frames being equal says nothing about playback
        var dac = VgaPalette.WithEga();
        dac.Load(a.Colours.First, a.Colours.Rgb6);
        var f = new IndexedFrame(320, 200);
        VgaDraw.Picture(f, 24, 24, a.Width, a.Height, a.Compose(a.BaseFrame));
        foreach (var name in new[] { "welcome_a", "welcome_b", "welcome_c" })
            Assert.Equal(0, Diff(Frame(name), f, dac, 24, 24, 88, 88));
        // and not the view's colours: through the 3D screen's DAC the picture is wrong
        Assert.True(Diff(Frame("welcome_a"), f, VgaPalette.WithEga(), 24, 24, 88, 88) > 5000);
    }

    /// <summary>
    /// One sequence on one screen, as the program runs it: wall set 1 loaded and the view drawn (the redraw PoD
    /// <c>tpov_010e:0000</c>); the welcome PIC 148 shown (its colours 32..255 into the DAC, DS:D91E := 1) equals DOSBox-X's
    /// <c>welcome_a</c>; after Return the redraw at (11, 2) facing S on map 16 puts the 3D screen's colours 32..179 back
    /// (PoD <c>tpov_010e:007d</c> from DS:D21E) and equals <c>welcome_after</c>. Without that step the view would show
    /// the picture's colours (many pixels differ).
    /// </summary>
    [PodFact]
    public void The_view_after_the_picture_gets_its_colours_back()
    {
        var dir = PodData.Dir!;
        var tables = PodView.Tables(PodProgram.Open(dir)!)!;
        var map = new AreaMap(PodArtFiles.Open(dir, "GEO1")!.Block(16)!.AsSpan(2), 16);
        var screen = new PodViewScreen(PodViewArt.FromGameDirectory(dir), tables);
        Assert.True(screen.LoadWallSet(1));
        var f = new IndexedFrame(320, 200);
        screen.Redraw(f, 24, 24, map, 11, 2, 0, false, map.Event(11, 2), 0, 0, 0);
        var a = PodAnimation.TryDecode(PodArtFiles.Open(dir, "PIC1")!.Block(148)!)!;
        screen.ShowPictureColours(a.Colours.First, a.Colours.Rgb6);
        VgaDraw.Picture(f, 24, 24, a.Width, a.Height, a.Compose(a.BaseFrame));
        Assert.Equal(0, Diff(Frame("welcome_a"), f, screen.Palette, 24, 24, 88, 88));
        var stale = screen.Palette.Clone();
        screen.Redraw(f, 24, 24, map, 11, 2, 4, false, map.Event(11, 2), 0, 0, 0);
        Assert.False(screen.ViewColoursDue);
        Assert.Equal(0, Diff(Frame("welcome_after"), f, screen.Palette, 24, 24, 88, 88));
        Assert.True(Diff(Frame("welcome_after"), f, stale, 24, 24, 88, 88) > 1000);
    }

    /// <summary>PoD <c>tpov_0108:1229</c>..<c>:12f9</c>, the wait loop's turn test (<see cref="PodColourCycling.Due"/>):
    /// strictly more than the rate, × 5 while DS:92C0 = 2 (the music driver's 4 × fast clock), never with rate 0.</summary>
    [Fact]
    public void The_cycling_turn_test_is_the_wait_loops()
    {
        var c = new VgaColourCycle(32, 8, 7);
        Assert.False(PodColourCycling.Due(c, 7, false));
        Assert.True(PodColourCycling.Due(c, 8, false));
        Assert.False(PodColourCycling.Due(c, 35, true));
        Assert.True(PodColourCycling.Due(c, 36, true));
        Assert.False(PodColourCycling.Due(c with { Rate = 0 }, 1000, false));
        Assert.False(PodColourCycling.Due(c with { Rate = 0 }, 1000, true));
    }

    /// <summary>
    /// The colour cycling against the program (fixture <c>pod/program-v1.10/colour_cycle.json</c>,
    /// <c>tools/scripts/pod_colour_cycle_oracle.py</c>): PoD <c>tpov_0111:0000</c> for every id 0..255 (which ids cycle, and the
    /// 12 bytes it copies are the program's table DS:0CB0 + 12k at <see cref="PodColourCycling.TableIndex"/>), and PoD
    /// PoD <c>tpov_0111:0bd8</c> on 200 random palettes and ranges (the picture's colours after, the DAC load of the range), and the sprite draw PoD <c>tpov_0111:0a91</c> for n = 1..3.
    /// </summary>
    [PodFact]
    public void The_colour_cycling_is_the_programs()
    {
        string? path = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "colour_cycle.json");
            if (File.Exists(p))
                path = p;
        }
        Assert.NotNull(path);
        var root = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        var ds = PodProgram.Open(PodData.Dir!)!.Program.Ds.ToArray();
        int cycling = 0;
        foreach (var c in root.GetProperty("select").EnumerateArray())
        {
            int id = c.GetProperty("id").GetInt32();
            var k = PodColourCycling.TableIndex(id);
            Assert.Equal(k is not null, c.GetProperty("cycles").GetInt32() == 1);
            if (k is { } kk)
            {
                Assert.Equal(Convert.ToHexString(ds, PodPictures.ColourCycleTable + 12 * kk, 12), c.GetProperty("entries").GetString()!.ToUpperInvariant());
                cycling++;
            }
        }
        Assert.Equal(15, cycling);
        foreach (var c in root.GetProperty("rotate").EnumerateArray())
        {
            var pic = new VgaPalette();
            pic.Load(0, Convert.FromHexString(c.GetProperty("picture").GetString()!));
            var range = new VgaColourCycle(c.GetProperty("first").GetInt32(), c.GetProperty("count").GetInt32(), 1);
            PodColourCycling.Rotate(pic, range);
            var after = Convert.FromHexString(c.GetProperty("pictureAfter").GetString()!);
            Assert.Equal(after, pic.Rgb6.ToArray());
            var dac = Assert.Single(c.GetProperty("dac").EnumerateArray()).EnumerateArray().Select(v => v.GetInt32()).ToArray();
            Assert.Equal([range.First, range.Count, 0xCC1E], dac);
        }
        Assert.Equal(4, PodColourCycling.Ranges(ds.AsSpan(PodPictures.ColourCycleTable + 12 * 2, 12)).Count);
        // PoD tpov_0111:0a91(n), n = 1..3: sprite frame n − 1 (the pointer DS:AA5D + 4(n − 1)) masked (flags 1) at cell (2, 2), then the flush
        foreach (var c in root.GetProperty("sprite").EnumerateArray())
        {
            int n = c.GetProperty("n").GetInt32();
            var log = c.GetProperty("log").EnumerateArray().Select(e => e.EnumerateArray().ToArray()).ToList();
            Assert.Equal(2, log.Count);
            Assert.Equal([0x1230 + n - 1, 0x40 + n - 1, 0, 1, 2, 2], log[0].Skip(1).Select(v => v.GetInt32()));
            Assert.Equal("flush", log[1][0].GetString());
        }
    }

    /// <summary>
    /// PoD <c>tpov_0111:07fa</c> on every SPRIT block's composed frames: 0 and 13 swap (so 13 is the see-through key of the
    /// masked sprite draw), the rest stays; a second pass gives the frame back.
    /// </summary>
    [PodFact]
    public void Sprites_swap_black_and_the_see_through_colour()
    {
        var dax = PodArtFiles.Open(PodData.Dir!, "SPRIT1")!;
        int frames = 0;
        foreach (var e in dax.Entries)
        {
            var a = PodAnimation.TryDecode(dax.Block(e.Id)!)!;
            for (int i = 0; i < a.Frames.Count; i++)
            {
                var c = a.Compose(i);
                var p = PodSprite.Prepare(c);
                Assert.Equal(c.Count(v => v == 0), p.Count(v => v == PodSprite.SeeThrough));
                Assert.Equal(c.Count(v => v == PodSprite.SeeThrough), p.Count(v => v == 0));
                Assert.Equal(c, PodSprite.Prepare(p));
                frames++;
            }
        }
        Assert.True(frames >= 29 * 3);
        var f = new IndexedFrame(88, 88);
        f.Clear(7);
        var one = PodSprite.Prepare(PodAnimation.TryDecode(dax.Block(dax.Entries[0].Id)!)!.Compose(0));
        PodSprite.Draw(f, 0, 0, [one, one, one], 1);
        Assert.All(Enumerable.Range(0, one.Length).Where(k => one[k] == PodSprite.SeeThrough), k => Assert.Equal(7, f.Pixels[k]));
    }
}

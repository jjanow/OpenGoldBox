using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's picture animation (docs/re/pod-art.md section 9): the frames as the program composes them and the clock of the
/// menu's key wait (PoD <c>tpov_0108:1009</c>), against DOSBox-X (frames <c>anim7_*</c> in <c>pod/dosbox-v1.10/view/</c>:
/// slot A's welcome with PIC1.DAX's index entry 148 pointing at block 7, an animated picture of three frames).
/// </summary>
public sealed class PodAnimationTests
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

    private static int Diff((int[] Px, byte[] Rgb) frame, IndexedFrame f, VgaPalette dac)
    {
        int diff = 0;
        for (int y = 24; y < 112; y++)
            for (int x = 24; x < 112; x++)
            {
                var c = dac.Colour(f[x, y]);
                int k = frame.Px[y * 320 + x];
                if (c != (frame.Rgb[3 * k], frame.Rgb[3 * k + 1], frame.Rgb[3 * k + 2]))
                    diff++;
            }
        return diff;
    }

    /// <summary>
    /// PIC 7's three frames composed (frame i = its delta XOR the base frame 1; <c>tpov_0111:00a8</c> → PoD <c>root:11ce</c>)
    /// and drawn at (24, 24) through the block's colours equal DOSBox-X's three distinct pictures, each 0 of 7,744
    /// pixels, and each differs from the other two.
    /// </summary>
    [PodFact]
    public void The_animation_frames_match_dosbox()
    {
        var a = PodAnimation.TryDecode(PodArtFiles.Open(PodData.Dir!, "PIC1")!.Block(7)!)!;
        Assert.Equal((3, 1, 0), (a.Frames.Count, a.BaseFrame, a.LoopFrame));
        Assert.Equal([10, 3, 3], a.Frames.Select(f => f.Delay));
        var dac = VgaPalette.WithEga();
        dac.Load(a.Colours.First, a.Colours.Rgb6);
        for (int k = 0; k < 3; k++)
        {
            var f = new IndexedFrame(320, 200);
            VgaDraw.Picture(f, 24, 24, a.Width, a.Height, a.Compose(k));
            for (int j = 0; j < 3; j++)
            {
                int d = Diff(Frame($"anim7_f{j}"), f, dac);
                if (j == k)
                    Assert.Equal(0, d);
                else
                    Assert.True(d > 20, $"frame {k} against shot {j}: {d}");
            }
        }
    }

    /// <summary>
    /// The clock: 30 DOSBox-X screenshots of the picture 0.21 s apart (seconds from the first, and the frame each showed;
    /// −1 a shot taken while the picture was being drawn) fit the program's rule (delays 10, 3, 3 tenths, the loop to
    /// frame 0) on DOS's 18.2 Hz clock at one phase, every shot but one at most (the shot times jitter); a clock in hundredths × 1 (no × 10) or the loop to the base frame does not fit.
    /// </summary>
    [Fact]
    public void The_animation_clock_matches_dosbox()
    {
        double[] t = [0, 0.25, 0.49, 0.74, 0.95, 1.16, 1.36, 1.57, 1.78, 1.99, 2.2, 2.41, 2.62, 2.83, 3.04, 3.25, 3.48, 3.71,
            3.92, 4.13, 4.34, 4.55, 4.76, 4.97, 5.18, 5.39, 5.6, 5.81, 6.06, 6.31];
        int[] seen = [0, 1, 2, 2, 0, 0, 0, 0, 1, 1, 2, 2, 0, 0, 0, 0, -1, 1, 2, 0, 0, 0, 0, 0, 1, 1, 2, 2, 0, 0];
        static int[] Timeline(int scale, int loop)
        {
            var a = new PodPictureAnimation([10 * scale / 10, 3 * scale / 10, 3 * scale / 10], 2, loop);
            var line = new int[1000];
            a.Enter(0, true);
            for (int now = 0; now < line.Length; now++)
            {
                // DOS's clock steps with the BIOS tick (18.2 Hz): GetTime's hundredths move about 5.5 at a time.
                a.Tick((long)(Math.Floor(now / (100 / 18.2065)) * (100 / 18.2065)));
                line[now] = a.Frame;
            }
            return line;
        }
        int Best(int[] line)
        {
            int best = 0;
            for (int phase = 0; phase < 300; phase++)
            {
                int ok = 0;
                for (int k = 0; k < t.Length; k++)
                    if (seen[k] < 0 || line[phase + (int)Math.Round(t[k] * 100)] == seen[k])
                        ok++;
                best = Math.Max(best, ok);
            }
            return best;
        }
        // The shot times are taken after each screenshot (about 0.05 s of jitter): one shot may fall across a change.
        Assert.True(Best(Timeline(10, 0)) >= t.Length - 1);
        Assert.True(Best(Timeline(1, 0)) < t.Length - 4);
        Assert.True(Best(Timeline(10, 1)) < t.Length - 4);
    }

    /// <summary>The menu's start and the stop byte (PoD <c>tpov_0108:1156</c>–<c>:1211</c>).</summary>
    [Fact]
    public void The_clock_starts_and_stops_as_the_program()
    {
        // A sprite never animates; frame 0 is not drawn again.
        Assert.Null(new PodPictureAnimation([1, 1, 1], 2, 0, sprite: true).Enter(0, true));
        var a = new PodPictureAnimation([1, 1, 1], 2, 0);
        Assert.Null(a.Enter(0, true));
        Assert.True(a.Running);
        Assert.Null(a.Tick(9));
        Assert.Equal(1, a.Tick(10));
        // Re-entering at frame 1 draws it again.
        Assert.Equal(1, a.Enter(50, true));
        // Two frames (last frame 1): from frame 0 it animates, from frame 1 it stops at the start.
        var two = new PodPictureAnimation([1, 1], 1, 0);
        two.Enter(0, true);
        Assert.Equal(1, two.Tick(10));
        Assert.Equal(1, two.Enter(20, true));
        Assert.False(two.Running);
        // A delay of 99 stops it after that frame is drawn.
        var stop = new PodPictureAnimation([1, 99, 1], 2, 0);
        stop.Enter(0, true);
        Assert.Equal(1, stop.Tick(10));
        Assert.False(stop.Running);
        Assert.Null(stop.Tick(5000));
    }
}

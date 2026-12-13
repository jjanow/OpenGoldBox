using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness's introduction and ending (VACE.EXE with VGA.DRV; docs/re/pod-vace.md): the ACF commands, the BMA
/// frames against the driver's own decoder (PoD vgadrv:6733, run under unicorn by <c>tools/scripts/pod_vace_oracle.py</c>,
/// fixture <c>pod/program-v1.10/vace_frames.json</c>) and the timing against DOSBox-X captures (fixture
/// <c>vace_dosbox.json</c>: when each frame's picture and each fade first showed, 70 captured frames a second).
/// </summary>
public class PodVaceTests
{
    private static JsonElement Fixture(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", name);
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        throw new InvalidOperationException($"pod/program-v1.10/{name} not found");
    }

    private static byte[] Game(string file) =>
        File.ReadAllBytes(Directory.EnumerateFiles(PodData.Dir!).First(f => Path.GetFileName(f).Equals(file, StringComparison.OrdinalIgnoreCase)));

    private static PodVacePlayer Player(string name, bool sound, double phase = 0) =>
        new(PodVaceScript.Parse(Game(name + ".ACF")).Commands, new PodVaceBitmaps(Game(name + ".BMA")), sound, phase);

    [PodFact]
    public void Every_frame_decodes_as_the_VGA_driver_draws_it() // PoD vgadrv:6733 (VGA.DRV entry 53), 191 frames
    {
        var hashes = Fixture("vace_frames.json");
        foreach (var name in new[] { "INTRO", "FINAL" })
        {
            var bma = new PodVaceBitmaps(Game(name + ".BMA"));
            var want = hashes.GetProperty(name).EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Equal(want.Count, bma.FrameCount);
            var screen = new byte[64000];
            for (int f = 0; f < bma.FrameCount; f++)
            {
                bma.Draw(f, screen);
                Assert.True(want[f] == Convert.ToHexStringLower(SHA256.HashData(screen)), $"{name} frame {f}");
            }
        }
    }

    [PodFact]
    public void The_scripts_name_their_songs_sequences_and_key_rules() // PoD vace:1d60 pre-pass, vace:1fec, vace:277f
    {
        var intro = PodVaceScript.Parse(Game("INTRO.ACF"));
        var final = PodVaceScript.Parse(Game("FINAL.ACF"));
        Assert.Equal(("P1", 1), intro.Song());
        Assert.Equal(("P3", 1), final.Song());
        Assert.Equal(14, intro.Sequences().Count);
        Assert.Equal(133, intro.Sequences().Sum(s => s.Frames));
        Assert.Equal(58, final.Sequences().Sum(s => s.Frames));
        var bma = new PodVaceBitmaps(Game("INTRO.BMA"));
        Assert.Equal(intro.Sequences().Select(s => s.Bytes), bma.Sequences.Select(s => s.Size));
        Assert.Contains(intro.Commands, c => c.Kind == PodVaceOp.KeysEnd);
        Assert.DoesNotContain(final.Commands, c => c.Kind == PodVaceOp.KeysEnd);
        Assert.Equal(133, intro.Commands.Count(c => c.Kind == PodVaceOp.Frame));
    }

    [Theory] // PoD vace:225a
    [InlineData(1, false, 62)]
    [InlineData(16, false, 3)]
    [InlineData(18, false, 3)]
    [InlineData(1, true, 261)]
    [InlineData(16, true, 16)]
    [InlineData(18, true, 14)]
    public void The_frame_delay_is_3Eh_or_105h_ticks_over_the_rate(int rate, bool sound, int ticks) =>
        Assert.Equal(ticks, PodVacePlayer.DelayTicks(rate, sound));

    [PodFact]
    public void Frames_and_fades_come_when_DOSBox_X_shows_them() // PoD vace:23c8, vace:26ea, vgadrv:4944; INT 8 counter vace:30a1
    {
        foreach (var run in Fixture("vace_dosbox.json").GetProperty("runs").EnumerateArray())
        {
            var name = run.GetProperty("name").GetString()!;
            bool sound = run.GetProperty("sound").GetInt32() == 1;
            // The tick counter's phase against VACE's first frame is the machine's (VACE installs it before reading the
            // files): the best of 56 phases is taken; the capture starts before VACE: its offset is the median of
            // (capture − model) over the frames after the first.
            var pairs = run.GetProperty("frames").EnumerateObject()
                .Select(p => (Frame: int.Parse(p.Name), Seen: p.Value.GetDouble()))
                .Where(p => p.Frame > 0).ToList();
            PodVacePlayer? player = null;
            double offset = 0, worst = double.MaxValue;
            for (int i = 0; i < 56; i++)
            {
                var candidate = Player(name, sound, i / 56.0 / PodVacePlayer.TickHz(sound));
                var at = candidate.Events.Where(e => e.Kind == PodVaceEventKind.Frame).ToDictionary(e => e.Value, e => e.Time);
                var diffs = pairs.Select(p => p.Seen - at[p.Frame]).Order().ToList();
                double off = diffs[diffs.Count / 2], max = pairs.Max(p => Math.Abs(p.Seen - off - at[p.Frame]));
                if (max < worst)
                    (player, offset, worst) = (candidate, off, max);
            }
            Assert.True(worst <= 0.025, $"{name} sound {sound}: a frame {worst * 1000:F0} ms from the model");
            // Each fade: 63 steps, the first and the last within a captured frame or so of the model.
            var steps = player!.Events.Where(e => e.Kind == PodVaceEventKind.FadeStep).ToList();
            var fades = new List<(double First, double Last, int Count)>();
            for (int i = 0; i < steps.Count; i++)
                if (i == 0 || steps[i].Time - steps[i - 1].Time > 0.05)
                    fades.Add((steps[i].Time, steps[i].Time, 1));
                else
                    fades[^1] = (fades[^1].First, steps[i].Time, fades[^1].Count + 1);
            int k = 0;
            foreach (var f in run.GetProperty("fades").EnumerateArray())
            {
                var (first, last, count) = fades[k++];
                Assert.Equal(f[2].GetInt32(), count);
                Assert.True(Math.Abs(f[0].GetDouble() - offset - first) <= 0.025, $"{name} fade {k} starts at {f[0].GetDouble() - offset:F3}, modelled {first:F3}");
                Assert.True(Math.Abs(f[1].GetDouble() - offset - last) <= 0.025, $"{name} fade {k} ends at {f[1].GetDouble() - offset:F3}, modelled {last:F3}");
            }
        }
    }

    [PodFact]
    public void The_ending_ignores_keys_and_the_intro_takes_a_key_only_after_the_logo() // PoD vace:2829, ops 13 / 14
    {
        var ending = Player("FINAL", false);
        ending.Advance(5);
        ending.Key();
        ending.Advance(1);
        Assert.False(ending.Done);
        ending.Advance(100);
        Assert.True(ending.Done);
        Assert.InRange(ending.Length, 33, 35);

        var intro = Player("INTRO", false);
        intro.Advance(1);
        intro.Key(); // during the logo: kept in the BIOS buffer
        Assert.False(intro.Done);
        intro.Advance(6); // the logo's fade, then op 13: the buffered key ends it
        Assert.True(intro.Done);

        var intro2 = Player("INTRO", true);
        intro2.Advance(10);
        Assert.True(intro2.KeysEnd);
        Assert.Equal(1, intro2.SongPlaying);
        intro2.Key();
        Assert.True(intro2.Done);
        Assert.Null(intro2.SongPlaying);
    }

    [PodFact]
    public void The_fade_ends_on_colour_0s_value_and_the_clear_follows() // PoD vgadrv:4944, vgadrv:41af
    {
        var p = Player("INTRO", false);
        var steps = p.Events.TakeWhile(e => e.Kind != PodVaceEventKind.Clear).Where(e => e.Kind == PodVaceEventKind.FadeStep).ToList();
        Assert.Equal(63, steps.Count);
        var last = steps[^1];
        p.Advance(steps[0].Time - 1e-3);
        var black = p.Palette[..3];
        for (int k = 0; k < last.Indices!.Length; k++)
            Assert.Equal(black, last.Rgb![(3 * k)..(3 * k + 3)]);
        var clear = p.Events.First(e => e.Kind == PodVaceEventKind.Clear);
        Assert.Equal(last.Time, clear.Time);
        // Each step one retrace apart (70.09 Hz).
        for (int i = 1; i < steps.Count; i++)
            Assert.Equal(1 / PodVacePlayer.RetraceHz, steps[i].Time - steps[i - 1].Time, 6);
    }

    [PodFact]
    public void Import_copies_both_animations_and_names_their_songs()
    {
        var dir = TestTemp.Create("test-");
        {
            var result = PodProgramImport.Import(PodData.Dir!, dir);
            var doc = GoldBox.Data.Module.ModuleJson.Read<PodVaceDocument>(Path.Combine(dir, PodVaceDocument.RelativePath));
            Assert.Equal(["intro", "ending"], doc.Animations.Select(a => a.Id));
            Assert.Equal([1, 3], doc.Animations.Select(a => a.MusicBlock ?? -1));
            Assert.Equal([true, false], doc.Animations.Select(a => a.Skippable));
            Assert.Equal([133, 58], doc.Animations.Select(a => a.Frames));
            Assert.Equal(Game("INTRO.BMA"), File.ReadAllBytes(Path.Combine(dir, "art/dos/vace/intro.bma")));
            Assert.Contains("FINAL.ACF", result.Read);
            Assert.Contains("P3.SMS", result.Read);
        }
    }
}

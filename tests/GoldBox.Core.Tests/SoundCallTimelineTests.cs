using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="SoundCallTimeline"/>: sound calls keep their time gaps in an output rendered ahead in 60 Hz buffers
/// (docs/re/sound.md §6.3, Curse's broken step pulse).
/// </summary>
public class SoundCallTimelineTests
{
    private const int Rate = 44100, Chunk = Rate / 60;

    private static void Fill(SoundCallTimeline t, int chunks)
    {
        var buf = new float[Chunk];
        for (int i = 0; i < chunks; i++)
            t.Render(buf, _ => { });
    }

    [Fact]
    public void A_call_keeps_its_gap_to_the_last_one_however_far_the_cursor_is()
    {
        var t = new SoundCallTimeline(Rate, 3 * Chunk);
        var applied = new List<long>();
        t.Applied = (s, _) => applied.Add(s);
        Fill(t, 3);
        t.Add(10.000, () => { }); // the first call: at the cursor
        Fill(t, 1);
        t.Add(10.033, () => { }); // the output rendered only one buffer since: 33 ms later, not 16.7
        Fill(t, 2);
        t.Add(10.045, () => { }); // two buffers rendered in 12 ms (a queue refill): already behind, at the cursor
        Fill(t, 1);
        t.Add(10.078, () => { }); // 33 ms after the last call's time, from the sample it was applied at
        Fill(t, 4);
        Assert.Equal([3 * Chunk, 3 * Chunk + 1455, 6 * Chunk, 6 * Chunk + 1455], applied);
    }

    [Fact]
    public void A_call_after_a_pause_goes_at_the_cursor_and_no_call_waits_past_the_lead()
    {
        var t = new SoundCallTimeline(Rate, 3 * Chunk);
        var applied = new List<long>();
        t.Applied = (s, _) => applied.Add(s);
        t.Add(1.0, () => { });
        Fill(t, 1);
        t.Add(1.0 + SoundCallTimeline.Fresh, () => { }); // a pause: no gap kept, no wait
        Fill(t, 1);
        t.Add(1.0 + SoundCallTimeline.Fresh + 0.2, () => { }); // 200 ms, but the output is only one buffer ahead
        Fill(t, 5);
        Assert.Equal([0, Chunk, 2 * Chunk + 3 * Chunk], applied);
    }

    [Fact]
    public void Calls_stay_in_order_and_flush_applies_them_at_once()
    {
        var t = new SoundCallTimeline(Rate, 3 * Chunk);
        var log = new List<string>();
        t.Add(0.000, () => log.Add("step"));
        Fill(t, 1);
        t.Add(0.040, () => log.Add("step"));
        t.Add(0.041, () => log.Add("cut"));
        Assert.Equal(2, t.Pending);
        t.Flush();
        Assert.Equal(["step", "step", "cut"], log);
        Assert.Equal(0, t.Pending);
    }

    /// <summary>
    /// Curse's step (tune 9, one 27.46 ms high half of a count-0 wave) called again 33 ms later with only one buffer
    /// rendered between: applied at the render cursor it lands 16.7 ms after the first, inside the first tune with the
    /// speaker's gate still on, and sounds as fragments (5.1 ms high, 5.2 low, 6.7 high); placed by its time gap it
    /// lands 33 ms after (whole at this tick phase; at others 33 ms can break too, see the next test).
    /// </summary>
    [CotabFact]
    public void Curses_step_called_33_ms_later_is_placed_by_its_time_gap_not_at_the_cursor()
    {
        var exe = new CotabGameDirectory(CotabData.Dir!).Find("START.EXE")!;
        var sound = CotabSound.FromProgram(File.ReadAllBytes(exe))!.Value.Sound;
        foreach (bool timed in new[] { false, true })
        {
            var player = sound.Player(PcSoundDevice.Speaker);
            player.StartUp();
            var t = new SoundCallTimeline(Rate, 3 * Chunk);
            var out_ = new float[10 * Chunk];
            int pos = 0;
            void Buffer()
            {
                var span = out_.AsSpan(pos, Chunk);
                if (timed)
                    t.Render(span, s => player.Render(s));
                else
                    player.Render(span);
                pos += Chunk;
            }
            void Step(double at)
            {
                if (timed)
                    t.Add(at, () => player.Cue(SoundCue.Step));
                else
                    player.Cue(SoundCue.Step);
            }
            Step(5.000);
            Buffer();
            Step(5.033); // one buffer rendered in between
            while (pos < out_.Length)
                Buffer();
            var highs = HighRuns(out_);
            if (timed)
                Assert.Equal([27.5, 27.5], highs);
            else
                Assert.Equal([27.5, 5.1, 6.7], highs); // the fragments seen in the Client's capture (s151)
        }
    }

    /// <summary>
    /// The step tune turns the speaker's gate off on its 8th tick (33.8 ms): a restart before that tick leaves the gate
    /// on and the new pulse comes out in fragments, so whether a restart 33.3 ms (two 60 Hz frames) later is whole
    /// depends on the tick's phase; 40 ms later (the Client's step pace, the sound placed at its due time) it always
    /// is, as DOSBox-X's 34–42 ms restarts are.
    /// </summary>
    [CotabFact]
    public void Curses_step_restarted_40_ms_later_is_whole_at_every_tick_phase()
    {
        var exe = new CotabGameDirectory(CotabData.Dir!).Find("START.EXE")!;
        var sound = CotabSound.FromProgram(File.ReadAllBytes(exe))!.Value.Sound;
        int Broken(int gap)
        {
            int broken = 0;
            for (int phase = 0; phase < 187; phase += 11) // one driver tick: 186.6 samples
            {
                var player = sound.Player(PcSoundDevice.Speaker);
                player.StartUp();
                var out_ = new float[phase + gap + 4 * Chunk];
                player.Render(out_.AsSpan(0, phase));
                player.Cue(SoundCue.Step);
                player.Render(out_.AsSpan(phase, gap));
                player.Cue(SoundCue.Step);
                player.Render(out_.AsSpan(phase + gap));
                if (HighRuns(out_) is not [27.5, 27.5])
                    broken++;
            }
            return broken;
        }
        Assert.True(Broken(1470) > 0); // 33.3 ms
        Assert.Equal(0, Broken(1764)); // 40 ms
        Assert.Equal(0, Broken(1508)); // 34.2 ms, DOSBox-X's shortest
    }

    private static List<double> HighRuns(float[] samples)
    {
        var runs = new List<double>();
        int start = -1;
        for (int i = 0; i <= samples.Length; i++)
        {
            bool high = i < samples.Length && samples[i] > 0.15f;
            if (high && start < 0)
                start = i;
            else if (!high && start >= 0)
            {
                runs.Add(Math.Round((i - start) * 1000.0 / Rate, 1));
                start = -1;
            }
        }
        return runs;
    }
}

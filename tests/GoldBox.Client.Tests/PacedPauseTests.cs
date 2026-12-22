using GoldBox.Client.Play;

namespace GoldBox.Client.Tests;

public class PacedPauseTests
{
    [Fact]
    public void A_pause_that_returns_at_once_counts_as_the_time_asked()
    {
        var p = new PacedPause();
        var asked = new List<TimeSpan>();
        for (int i = 0; i < 5; i++)
            p.Wait(TimeSpan.FromMilliseconds(12), asked.Add);
        Assert.Equal(Enumerable.Repeat(TimeSpan.FromMilliseconds(12), 5), asked);
    }

    /// <summary>Curse's 12 ms typing delay on a 60 Hz screen: every pause ends on a frame, 16.7 ms apart, and the run
    /// still takes 12 ms a character (DOSBox-X s125: 11.9–12.0 ms on the end game's pages).</summary>
    [Fact]
    public void A_run_of_delays_shorter_than_a_frame_keeps_its_pace()
    {
        double clock = 0; // milliseconds; simulated, so a busy machine cannot stretch the run
        var p = new PacedPause { Clock = () => TimeSpan.FromMilliseconds(clock) };
        int pauses = 0;
        const int Characters = 60;
        for (int i = 0; i < Characters; i++)
            p.Wait(TimeSpan.FromMilliseconds(12), t =>
            {
                pauses++;
                // the screen answers on its next frame after the pause's end
                clock = Math.Ceiling((clock + t.TotalMilliseconds) / 16.667) * 16.667;
            });
        Assert.InRange(clock, Characters * 12 - 17, Characters * 12 + 17); // 720 ms; a frame each would be 1000 ms
        Assert.True(pauses < Characters);                                    // some characters share a frame
    }

    [Fact]
    public void Nothing_is_carried_across_a_gap()
    {
        var clock = TimeSpan.Zero;
        var p = new PacedPause { Clock = () => clock };
        var asked = new List<TimeSpan>();
        p.Wait(TimeSpan.FromMilliseconds(12), t => { asked.Add(t); clock += TimeSpan.FromMilliseconds(40); }); // 28 ms over
        p.Wait(TimeSpan.FromMilliseconds(12), asked.Add);                                // covered by the overrun
        Assert.Single(asked);
        clock += PacedPause.Gap + TimeSpan.FromMilliseconds(30);
        p.Wait(TimeSpan.FromMilliseconds(12), asked.Add);
        Assert.Equal([TimeSpan.FromMilliseconds(12), TimeSpan.FromMilliseconds(12)], asked);
    }
}

using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The SN76489's period-0 rule (docs/re/sound.md section 3): 0 written to a tone register sounds as 1024 (MAME's and
/// DOSBox-X's SN76496 / NCR8496 models: "all the TI-made PSG chips act as if the frequency was set to 0x400 if 0 is
/// written"). <see cref="Sn76489Synth"/> plays it so (s173; before, period 0 or 1 gave a constant level).
/// </summary>
public class TandyPeriodTests
{
    [Fact]
    public void Period_0_sounds_as_1024()
    {
        static double Rms(int low, int high)
        {
            var s = new Sn76489Synth(44100);
            s.Out(0x9F); s.Out(0xBF); s.Out(0xDF); s.Out(0xFF); // all off
            s.Out((byte)(0x80 | low));
            s.Out((byte)high);
            s.Out(0x90); // channel 0 loudest
            var b = new float[44100];
            s.Render(b, b.Length);
            double mean = b.Average(x => (double)x);
            return Math.Sqrt(b.Average(x => (x - mean) * (x - mean)));
        }
        double zero = Rms(0, 0), max = Rms(0x0F, 0x3F);
        Assert.True(zero > 0.5 * max, $"period 0: {zero}, period 1023: {max}");
    }

    /// <summary>The driver does sound these periods: single ticks of 9 tunes (PoR's data; Curse's is the same) hold a tone
    /// channel at period 0 (16 ticks: the rule above is heard, a 109 Hz half-cycle, not a DC step) or 1 (10 ticks, in
    /// tune 7: a 112 kHz square, averaged out here; DOSBox-X's point sampling aliases it, rule (b)) with its attenuation
    /// below 15.</summary>
    [PorFact]
    public void Por_tunes_hold_period_0_on_single_ticks()
    {
        var b = AudibleAtPeriod01(PorData.Open().Sound()!.Driver);
        Assert.Equal(26, b.Count);
        Assert.Equal(9, b.Select(x => x.Split(" tick ")[0]).Distinct().Count());
        Assert.Equal(16, b.Count(x => x.Contains(" period 0 ", StringComparison.Ordinal)));
        Assert.Equal(10, b.Count(x => x.Contains(" period 1 ", StringComparison.Ordinal)));
    }

    // Every tune on the Tandy until the driver is idle (cap 5000 ticks): the moments a tone channel with attenuation
    // below 15 holds period 0 or 1.
    private static List<string> AudibleAtPeriod01(PcSoundDriverImage image)
    {
        var bad = new List<string>();
        for (int tune = 0; tune < image.TuneCount; tune++)
        {
            var ports = new Latch();
            var drv = new PcSoundDriver(image, ports);
            drv.Program(PcSoundDevice.Tandy, tune);
            for (int t = 0; t < 5000 && drv.Busy(PcSoundDevice.Tandy); t++)
            {
                drv.Tick();
                for (int ch = 0; ch < 3; ch++)
                    if (ports.Att[ch] < 15 && ports.Period[ch] <= 1)
                        bad.Add($"tune {tune} tick {t} channel {ch} period {ports.Period[ch]} att {ports.Att[ch]}");
            }
        }
        return bad;
    }

    private sealed class Latch : ISoundPorts
    {
        public readonly int[] Period = new int[3];
        public readonly int[] Att = [15, 15, 15, 15];
        private int _reg;
        public void Out(int port, byte v)
        {
            if (port != 0xC0)
                return;
            if ((v & 0x80) != 0)
            {
                _reg = (v >> 4) & 7;
                int ch = _reg >> 1;
                if ((_reg & 1) != 0)
                    Att[ch] = v & 0x0F;
                else if (ch < 3)
                    Period[ch] = (Period[ch] & 0x3F0) | (v & 0x0F);
            }
            else if ((_reg & 1) == 0 && (_reg >> 1) < 3)
                Period[_reg >> 1] = (Period[_reg >> 1] & 0x0F) | (v & 0x3F) << 4;
        }
    }
}

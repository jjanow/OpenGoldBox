using GoldBox.Core.Sound;

namespace GoldBox.Core.Tests;

/// <summary>
/// The title music's card cores (docs/re/sound.md section 9.6, "Card synthesis"): the SID's filter cutoff follows the
/// curve measured on DOSBox-X's reSID (s171; the reference emulator's curve, decided s173), not the data sheet's line.
/// </summary>
public class CardSynthTests
{
    [Theory]
    [InlineData(0x000, 211)]
    [InlineData(0x200, 398)]
    [InlineData(0x400, 3703)]
    [InlineData(0x440, 4711)]    // halfway between 400h and 480h
    [InlineData(0x5FF, 12914)]   // the one value SotSB's title song sets
    [InlineData(0x7FF, 14800)]
    public void The_SID_cutoff_is_the_measured_curve(int register, double hz) =>
        Assert.Equal(hz, Sid6581Chip.CutoffHz(register), 0);

    /// <summary>Voice 3's noise (frequency F000h, as the s171 capture) low-passed at 5FFh against the same noise
    /// unfiltered (the chip runs the same from reset, so both runs carry the same noise): the power ratio by band is
    /// about −3 dB at the measured 12.9 kHz and flat well below it (the data sheet's line put −3 dB at 9.0 kHz).</summary>
    [Theory]
    [InlineData(3000, -0.5, 0.5)]
    [InlineData(6000, -1.5, 0.0)]
    [InlineData(12914, -4.0, -2.0)]
    public void The_SID_filter_at_5FFh_passes_up_to_about_13_kHz(double hz, double minDb, double maxDb)
    {
        double ratio = 10 * Math.Log10(Power(Noise(filtered: true), hz) / Power(Noise(filtered: false), hz));
        Assert.InRange(ratio, minDb, maxDb);
    }

    private static double[] Noise(bool filtered)
    {
        var chip = new Sid6581Chip(SidSynth.Clock);
        chip.Write(0x15, 0x07);
        chip.Write(0x16, 0xBF);                        // 5FFh
        chip.Write(0x17, (byte)(filtered ? 0x04 : 0)); // voice 3 through the filter, resonance 0
        chip.Write(0x18, 0x1F);                        // low pass, volume 15
        chip.Write(14, 0x00);
        chip.Write(15, 0xF0);
        chip.Write(19, 0x00);
        chip.Write(20, 0xF0);                          // sustain 15
        chip.Write(18, 0x81);                          // noise, gate
        for (int i = 0; i < 20000; i++)
            chip.Generate();
        var s = new double[1 << 18];
        for (int i = 0; i < s.Length; i++)
            s[i] = chip.Generate();
        return s;
    }

    // The mean power at hz over 1024-sample blocks (Goertzel, Hann window).
    private static double Power(double[] s, double hz)
    {
        const int n = 1024;
        double rate = SidSynth.Clock / Sid6581Chip.Step;
        double w = 2 * Math.PI * hz / rate, c = 2 * Math.Cos(w), sum = 0;
        for (int b = 0; b + n <= s.Length; b += n)
        {
            double q1 = 0, q2 = 0;
            for (int i = 0; i < n; i++)
            {
                double x = s[b + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)));
                double q0 = c * q1 - q2 + x;
                q2 = q1;
                q1 = q0;
            }
            sum += q1 * q1 + q2 * q2 - c * q1 * q2;
        }
        return sum;
    }
}

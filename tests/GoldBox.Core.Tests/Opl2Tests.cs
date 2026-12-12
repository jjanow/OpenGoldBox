using System.Security.Cryptography;
using GoldBox.Core.Sound;

namespace GoldBox.Core.Tests;

/// <summary>
/// The OPL2 core (<see cref="Opl2Chip"/>, a port of ymfm's YM3812) against ymfm itself: a register script touching
/// every voice path (both algorithms, feedback, the four waveforms, KSL / KSR, the AM and PM LFOs at both depths,
/// note select, and the rhythm mode's five drums) must give ymfm's samples. The hash is of ymfm's own output for the
/// script (built from ymfm's sources with a ten-line harness feeding write_address / write_data / generate: s169).
/// </summary>
public class Opl2Tests
{
    private const string Script =
        "w 01 20;w bd c0;w 20 e1;w 23 c2;w 40 80;w 43 40;w 60 f3;w 63 8a;w 80 25;w 83 47;w e0 00;w e3 01;" +
        "w c0 00;w a0 41;w b0 31;w 21 e2;w 24 bf;w 41 85;w 44 41;w 61 f2;w 64 8b;w 81 35;w 84 47;w e1 01;" +
        "w e4 02;w c1 03;w a1 58;w b1 35;w 22 e3;w 25 bc;w 42 8a;w 45 42;w 62 f1;w 65 8c;w 82 45;w 85 47;" +
        "w e2 02;w e5 03;w c2 04;w a2 6f;w b2 39;w 28 e4;w 2b b9;w 48 8f;w 4b 43;w 68 f0;w 6b 8d;w 88 55;" +
        "w 8b 47;w e8 03;w eb 00;w c3 07;w a3 86;w b3 3d;w 29 e5;w 2c b6;w 49 94;w 4c 44;w 69 ef;w 6c 8e;" +
        "w 89 65;w 8c 47;w e9 00;w ec 01;w c4 08;w a4 9d;w b4 41;w 2a e6;w 2d b3;w 4a 99;w 4d 45;w 6a ee;" +
        "w 6d 8f;w 8a 75;w 8d 47;w ea 01;w ed 02;w c5 0b;w a5 b4;w b5 45;g 3000;w 30 01;w 50 10;w 70 f6;" +
        "w 90 57;w 31 01;w 51 10;w 71 f6;w 91 57;w 32 01;w 52 10;w 72 f6;w 92 57;w 33 01;w 53 10;w 73 f6;" +
        "w 93 57;w 34 01;w 54 10;w 74 f6;w 94 57;w 35 01;w 55 10;w 75 f6;w 95 57;w c6 0e;w a6 57;w b6 09;" +
        "w a7 03;w b7 0a;w a8 c0;w b8 05;w bd ff;g 4000;w bd e0;g 2000;w b0 11;w b3 00;g 4000;w bd f5;" +
        "w 08 40;g 3000;w bd 20;w 01 00;g 6000;";

    private static short[] Run(string script)
    {
        var chip = new Opl2Chip();
        var samples = new List<short>();
        foreach (var step in script.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = step.Split(' ');
            if (p[0] == "w")
                chip.Write(Convert.ToInt32(p[1], 16), Convert.ToByte(p[2], 16));
            else
                for (int k = int.Parse(p[1]); k > 0; k--)
                    samples.Add(chip.Generate());
        }
        return [.. samples];
    }

    [Fact]
    public void The_core_renders_ymfms_samples_for_a_register_script()
    {
        var s = Run(Script);
        Assert.Equal(22000, s.Length);
        Assert.Equal(1240, s[2999]);
        Assert.Equal(-2064, s[5000]);
        Assert.Equal(-980, s[21999]);
        var bytes = new byte[s.Length * 2];
        Buffer.BlockCopy(s, 0, bytes, 0, bytes.Length);
        Assert.Equal("04ea261e4f298102", Convert.ToHexStringLower(SHA256.HashData(bytes))[..16]);
    }

    [Fact]
    public void The_core_is_deterministic_and_silent_without_a_key()
    {
        Assert.Equal(Run(Script), Run(Script));
        var chip = new Opl2Chip();
        for (int i = 0; i < 1000; i++)
            Assert.Equal(0, chip.Generate());
    }

    [Fact]
    public void The_synth_resamples_the_chip_to_the_output_rate()
    {
        var synth = new Opl2Synth(44100);
        foreach (var (port, value) in new (int, byte)[] { (0x388, 0x20), (0x389, 0x01), (0x388, 0x23), (0x389, 0x01),
                     (0x388, 0x43), (0x389, 0x00), (0x388, 0x63), (0x389, 0xF0), (0x388, 0xA0), (0x389, 0x44),
                     (0x388, 0xB0), (0x389, 0x32) })
            synth.Out(port, value);
        var buf = new float[44100];
        synth.Render(buf, buf.Length);
        Assert.Contains(buf, v => Math.Abs(v) > 0.05f);
        // about 440 Hz (F-number 244h at block 4): count rising zero crossings over the second
        int crossings = 0;
        for (int i = 1; i < buf.Length; i++)
            if (buf[i - 1] < 0 && buf[i] >= 0)
                crossings++;
        Assert.InRange(crossings, 420, 460);
    }
}

using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's title music (docs/re/sound.md section 9.5) against its own driver: <c>tools/scripts/sotsb_music_oracle.py</c> runs
/// <c>SOUND.DAX</c>'s driver under unicorn with its song (private fixture <c>sotsb/program-v1.30/title_music.json</c>).
/// <see cref="SotsbMusicDriver"/>, on the data <see cref="SotsbSound.MusicFrom"/> reads, must write what the driver
/// writes on the speaker and the Tandy, interrupt for interrupt, until the song ends.
/// </summary>
public class SotsbMusicTests
{
    private static readonly Lazy<SotsbMusicImage> Image = new(() =>
    {
        var dax = DaxFile.Open(SotsbData.Open().Find("SOUND.DAX")!);
        return SotsbSound.MusicFrom(dax.Block(1)!, dax.Block(2)!) ?? throw new InvalidOperationException("not read");
    });

    private static JsonElement Fixture(string file = "title_music.json")
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", file);
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        throw new InvalidOperationException("tests/fixtures-private/sotsb/program-v1.30/title_music.json not found");
    }

    private sealed class Log : ISoundPorts
    {
        public List<string> Writes { get; } = [];
        public void Out(int port, byte value) => Writes.Add($"{port:x}:{value:x2}");

        public string Take()
        {
            var s = string.Join(' ', Writes);
            Writes.Clear();
            return s;
        }
    }

    // The probes of the driver's detection write to the other cards' ports (and the CMS probe to the CMS's base+6); the
    // output's own init writes these.
    private static readonly HashSet<string> OutputPorts = ["40", "42", "43", "61", "c0", "388", "389"];

    private static bool OwnPort(SotsbMusicDevice device, int port) => port is 0x40 or 0x42 or 0x43 or 0x61 || device switch
    {
        SotsbMusicDevice.Cms => port is >= 0x220 and <= 0x223,
        SotsbMusicDevice.Innovation => port is >= 0x280 and <= 0x29F,
        SotsbMusicDevice.Covox => port is 0x220 or 0x221,
        _ => OutputPorts.Contains($"{port:x}"),
    };

    private static string OutputOnly(string writes, SotsbMusicDevice device = SotsbMusicDevice.Speaker) =>
        string.Join(' ', writes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => OwnPort(device, Convert.ToInt32(w.Split(':')[0], 16))));

    [SotsbFact]
    public void The_driver_data_is_found_by_its_code()
    {
        var m = Image.Value;
        Assert.Equal(0x1B2, m.SongLibrary);
        Assert.Equal(0x6900, m.WholeNote);
        Assert.Equal(0x76, m.TempoDivisor);
        Assert.Equal(0x4000, m.TimerDivisor);
        Assert.Equal(72.8, m.TickHz, 1);
        Assert.Equal(1, m.SongCount);
        Assert.Equal(2684, m.Song.Length);
        var doc = MusicDocument.From(m).ToImage();
        Assert.Equal(m.SpeakerPitches, doc.SpeakerPitches);
        Assert.Equal(m.TandyPitches, doc.TandyPitches);
        var a = m.AdLib!;
        Assert.Equal(0x157, a.Fnums[0]);
        Assert.Equal(0x28A, a.Fnums[11]);
        Assert.Equal([1, 2, 3, 7, 8, 9, 13, 14, 15, 1, 2, 3, 7, 8, 9, 13, 17, 15], a.Slots.Select(b => (int)b));
        Assert.Equal(0x15, a.Operators[17]);
        Assert.False(a.Melodic);
        Assert.Equal(a.Fnums, doc.AdLib!.Fnums);
        Assert.Equal(a.Slots, doc.AdLib.Slots);
        // s170: the CMS's, the Innovation's and the Covox's tables (DS:01EC / 0204, DS:019C, DS:0083)
        Assert.Equal(3, m.Cms!.Freqs[0]);
        Assert.Equal(242, m.Cms.Freqs[11]);
        Assert.Equal([3, 3, 3, 3, 2, 2, 3, 1, 1, 1, 1, 1], m.Cms.Steps);
        Assert.Equal(274, m.Sid!.Freqs[0]);
        Assert.Equal(518, m.Sid.Freqs[11]);
        Assert.Equal(6832, m.Covox!.Periods[0]);
        Assert.Equal(3616, m.Covox.Periods[11]);
        Assert.Equal(m.Cms.Steps, doc.Cms!.Steps);
        Assert.Equal(m.Sid.Freqs, doc.Sid!.Freqs);
        Assert.Equal(m.Covox.Periods, doc.Covox!.Periods);
        Assert.All(Enum.GetValues<SotsbMusicDevice>(), d => Assert.True(m.Has(d)));
    }

    /// <summary>s173: the Covox's period table (DS:0083, shifted right by the octave − 2) plays the notes the speaker's
    /// (PIT counts, shifted by the octave − 5), the CMS's (SAA1099 octave and frequency of note + 3) and the AdLib's
    /// (F-number, block the octave − 1) tables play, at <see cref="CovoxSynth.Clock"/> = 3.579545 MHz (within a
    /// quarter semitone, octaves 3..7); at 1.789773 MHz it would be the lone output an octave below.</summary>
    [SotsbFact]
    public void The_Covox_clock_plays_the_other_outputs_pitches()
    {
        var m = Image.Value;
        for (int note = 36; note < 96; note++)
        {
            int o = note / 12 - 5;
            int count = o < 0 ? m.SpeakerPitches[note % 12] << -o : m.SpeakerPitches[note % 12] >> o;
            double speaker = 1193182.0 / count;
            int n2 = note + 3;
            int octave = Math.Clamp(n2 / 12 - 2, 1, 7);
            double cms = CmsSynth.Clock / 512 * (1 << octave) / (511 - m.Cms!.Freqs[n2 % 12]);
            double adlib = m.AdLib!.Fnums[note % 12] * 49716.0 / (1 << (20 - Math.Clamp(note / 12 - 1, 0, 7)));
            double covox = CovoxSynth.Clock / (16.0 * (m.Covox!.Periods[note % 12] >> (note / 12 - 2)));
            foreach (double other in new[] { speaker, cms, adlib })
                Assert.InRange(12 * Math.Log2(covox / other), -0.25, 0.25);
        }
    }

    [SotsbTheory]
    [InlineData("psnd", SotsbMusicDevice.Speaker)]
    [InlineData("tsnd", SotsbMusicDevice.Tandy)]
    [InlineData("adlib", SotsbMusicDevice.AdLib)]
    [InlineData("cms", SotsbMusicDevice.Cms)]
    [InlineData("innov", SotsbMusicDevice.Innovation)]
    [InlineData("covox", SotsbMusicDevice.Covox)]
    public void The_song_writes_what_sotsbs_driver_writes(string name, SotsbMusicDevice device)
    {
        var root = Fixture();
        int block = root.GetProperty("block").GetInt32();
        var run = root.GetProperty("runs").EnumerateArray().Single(r => r.GetProperty("device").GetString() == name);
        var log = new Log();
        var d = new SotsbMusicDriver(Image.Value, device, log, partsAsOracle: true);
        d.Init();
        Assert.Equal(OutputOnly(run.GetProperty("init_writes").GetString()!, device), log.Take());
        d.Play(0);
        Assert.Equal(run.GetProperty("play_writes").GetString(), log.Take());
        Assert.Equal(1u, d.Counter);
        var ticks = new List<string>();
        int max = run.GetProperty("interrupts").GetInt32() + 10;
        while (ticks.Count < max)
        {
            d.Interrupt();
            ticks.Add(log.Take());
            if (d.Counter % 2 == 0 && !d.Busy)
                break;
        }
        Assert.Equal(run.GetProperty("interrupts").GetInt32(), ticks.Count);
        SoundDriverProgramTests.Check(name, ticks, run.GetProperty("hashes"), block);
    }

    /// <summary>The AdLib, CMS, Innovation and Covox outputs tick by tick against the full fixture
    /// (<c>title_music_full.json</c>), naming the first interrupt that differs.</summary>
    [SotsbTheory]
    [InlineData("adlib", SotsbMusicDevice.AdLib)]
    [InlineData("cms", SotsbMusicDevice.Cms)]
    [InlineData("innov", SotsbMusicDevice.Innovation)]
    [InlineData("covox", SotsbMusicDevice.Covox)]
    public void The_card_writes_every_interrupt_as_the_driver_does(string name, SotsbMusicDevice device)
    {
        var run = Fixture("title_music_full.json").GetProperty("runs").EnumerateArray()
            .Single(r => r.GetProperty("device").GetString() == name);
        var log = new Log();
        var d = new SotsbMusicDriver(Image.Value, device, log, partsAsOracle: true);
        d.Init();
        Assert.Equal(OutputOnly(run.GetProperty("init_writes").GetString()!, device), log.Take());
        d.Play(0);
        log.Take();
        int i = 0;
        foreach (var tick in run.GetProperty("ticks").EnumerateArray())
        {
            d.Interrupt();
            Assert.Equal($"{i}: {tick.GetString()}", $"{i}: {log.Take()}");
            i++;
        }
        Assert.False(d.Busy);
    }

    /// <summary>Played (the part reader's bug fixed), the AdLib, CMS and Innovation instruments against the driver with
    /// its part reader patched to read the sizes through SS (<c>title_music_parts_fixed.json</c>, the oracle on a test-rig
    /// copy of <c>SOUND.DAX</c>), every interrupt.</summary>
    [SotsbTheory]
    [InlineData("adlib", SotsbMusicDevice.AdLib)]
    [InlineData("cms", SotsbMusicDevice.Cms)]
    [InlineData("innov", SotsbMusicDevice.Innovation)]
    public void The_cards_play_their_own_parts_as_the_fixed_reader_reads_them(string name, SotsbMusicDevice device)
    {
        var run = Fixture("title_music_parts_fixed.json").GetProperty("runs").EnumerateArray()
            .Single(r => r.GetProperty("device").GetString() == name);
        var log = new Log();
        var d = new SotsbMusicDriver(Image.Value, device, log);
        d.Init();
        Assert.Equal(OutputOnly(run.GetProperty("init_writes").GetString()!, device), log.Take());
        d.Play(0);
        log.Take();
        int i = 0;
        foreach (var tick in run.GetProperty("ticks").EnumerateArray())
        {
            d.Interrupt();
            Assert.Equal($"{i}: {tick.GetString()}", $"{i}: {log.Take()}");
            i++;
        }
        Assert.False(d.Busy);
    }

    /// <summary>Played (the part reader's bug fixed), voice 2 takes GLBR part 2, not part 0 as under the oracle.</summary>
    [SotsbFact]
    public void The_adlib_instruments_are_their_own_parts_when_played()
    {
        var log = new Log();
        var d = new SotsbMusicDriver(Image.Value, SotsbMusicDevice.AdLib, log);
        d.Init();
        d.Play(0);
        log.Take();
        d.Interrupt();
        d.Interrupt();
        var w = log.Take();
        Assert.Contains("388:40 389:5b", w);  // voice 0: part 0's modulator level
        Assert.Contains("388:42 389:c5", w);  // voice 2: part 2's
        Assert.DoesNotContain("388:42 389:5b", w);
    }

    /// <summary>Function 3 (the title's end) mid-song and after the song, as the driver writes it.</summary>
    [SotsbTheory]
    [InlineData("psnd", SotsbMusicDevice.Speaker)]
    [InlineData("tsnd", SotsbMusicDevice.Tandy)]
    [InlineData("adlib", SotsbMusicDevice.AdLib)]
    [InlineData("cms", SotsbMusicDevice.Cms)]
    [InlineData("innov", SotsbMusicDevice.Innovation)]
    [InlineData("covox", SotsbMusicDevice.Covox)]
    public void Stopping_writes_what_sotsbs_driver_writes(string name, SotsbMusicDevice device)
    {
        var run = Fixture().GetProperty("runs").EnumerateArray().Single(r => r.GetProperty("device").GetString() == name);
        foreach (var stop in run.GetProperty("stops").EnumerateArray())
        {
            var log = new Log();
            var d = new SotsbMusicDriver(Image.Value, device, log, partsAsOracle: true);
            d.Init();
            d.Play(0);
            for (int i = stop.GetProperty("after").GetInt32(); i > 0; i--)
                d.Interrupt();
            log.Take();
            d.Stop();
            Assert.Equal(stop.GetProperty("writes").GetString(), log.Take());
            Assert.Equal(stop.GetProperty("hooked").GetBoolean(), d.Installed);
        }
    }

    /// <summary>
    /// The played (fixed) parts on the Innovation set at most one waveform bit in every SID control write, so the
    /// SID core's combined-waveform simplification (Sid6581.cs) is never heard in play.
    /// </summary>
    [SotsbFact]
    public void The_innovation_parts_play_one_waveform_at_a_time()
    {
        var log = new Log();
        var d = new SotsbMusicDriver(Image.Value, SotsbMusicDevice.Innovation, log);
        d.Init();
        d.Play(0);
        for (int n = 0; n < 20_000 && !(d.Counter % 2 == 0 && !d.Busy && n > 0); n++)
            d.Interrupt();
        int controls = 0;
        foreach (var w in log.Writes)
        {
            var parts = w.Split(':');
            int reg = Convert.ToInt32(parts[0], 16) - 0x280, value = Convert.ToInt32(parts[1], 16);
            if (reg is 4 or 11 or 18)
            {
                controls++;
                Assert.True(System.Numerics.BitOperations.PopCount((uint)value >> 4) <= 1, w);
            }
        }
        Assert.True(controls > 100);
    }

    /// <summary>
    /// The branches settled by rule (b) as unreachable (sound.md section 9.5 / 9.6: tables read past their end, a
    /// missing part, a card's fourth voice or channel, a negative Covox octave) are never run by the title song, on any
    /// output, with the parts read as the program reads them or as the fixed reader reads them.
    /// </summary>
    [SotsbTheory]
    [InlineData(SotsbMusicDevice.Speaker)]
    [InlineData(SotsbMusicDevice.Tandy)]
    [InlineData(SotsbMusicDevice.AdLib)]
    [InlineData(SotsbMusicDevice.Cms)]
    [InlineData(SotsbMusicDevice.Innovation)]
    [InlineData(SotsbMusicDevice.Covox)]
    public void The_song_never_runs_the_unreachable_branches(SotsbMusicDevice device)
    {
        foreach (bool asOracle in new[] { true, false })
        {
            var d = new SotsbMusicDriver(Image.Value, device, new Log(), partsAsOracle: asOracle);
            d.Init();
            d.Play(0);
            int n = 0;
            while (n++ < 20_000)
            {
                d.Interrupt();
                if (d.Counter % 2 == 0 && !d.Busy)
                    break;
            }
            Assert.InRange(n, 1000, 19_999); // the song ran and ended
            d.Stop();
            Assert.Equal(0, d.UnreachedBranches);
        }
    }

    [SotsbTheory]
    [InlineData(SotsbMusicDevice.Speaker)]
    [InlineData(SotsbMusicDevice.Tandy)]
    [InlineData(SotsbMusicDevice.AdLib)]
    [InlineData(SotsbMusicDevice.Cms)]
    [InlineData(SotsbMusicDevice.Innovation)]
    [InlineData(SotsbMusicDevice.Covox)]
    public void The_player_renders_the_song_and_stops(SotsbMusicDevice device)
    {
        var p = new SotsbMusicPlayer(Image.Value, device);
        p.Start();
        Assert.True(p.Playing);
        var buf = new float[44100 * 3];
        p.Render(buf);
        Assert.Contains(buf, s => s != 0);
        Assert.All(buf, s => Assert.InRange(s, -1f, 1f));
        double rms = Math.Sqrt(buf.Average(s => (double)s * s));
        Assert.InRange(rms, 0.01, 0.5); // near the other devices' loudness
        p.Stop();
        Assert.False(p.Playing);
        Assert.False(p.Driver.Installed);
    }

    /// <summary>
    /// The CMS in stereo (s171): the driver puts each channel on one side through its amplitude nibbles (low = left, as
    /// DOSBox-X's Game Blaster plays them), so the two sides differ; their mean is the mono render scaled by the
    /// stereo gain. The other devices are mono: the same on both sides, equal to the mono render.
    /// </summary>
    [SotsbTheory]
    [InlineData(SotsbMusicDevice.Cms)]
    [InlineData(SotsbMusicDevice.Innovation)]
    public void The_stereo_render_is_the_mono_render_split_by_side(SotsbMusicDevice device)
    {
        var mono = new SotsbMusicPlayer(Image.Value, device);
        var stereo = new SotsbMusicPlayer(Image.Value, device);
        mono.Start();
        stereo.Start();
        int n = 44100 * 4;
        var m = new float[n];
        var l = new float[n];
        var r = new float[n];
        mono.Render(m);
        stereo.Render(l, r);
        float scale = device == SotsbMusicDevice.Cms ? SotsbMusicPlayer.CmsGain / SotsbMusicPlayer.CmsStereoGain : 1;
        for (int i = 0; i < n; i++)
            Assert.True(Math.Abs((l[i] + r[i]) / 2 * scale - m[i]) < 1e-4, $"sample {i}");
        double diff = Math.Sqrt(Enumerable.Range(0, n).Average(i => (double)(l[i] - r[i]) * (l[i] - r[i])));
        if (device == SotsbMusicDevice.Cms)
            Assert.True(diff > 0.05, $"sides differ by {diff}");
        else
            Assert.Equal(0, diff);
    }
}

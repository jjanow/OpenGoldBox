using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB Amiga v1.0's sound (docs/re/sound.md section 10). The MX player against the program itself:
/// <c>tools/scripts/sotsb_amiga_music_oracle.py</c> runs v1.0's own player under emulation and keeps, per 25 vertical
/// blanks, a hash of every audio.device request (private fixture <c>sotsb/amiga-v1.0/mx_player.json</c>);
/// <see cref="SotsbMxPlayer"/>, fed what <see cref="SotsbAmigaSoundImport"/> reads, must ask the same.
/// </summary>
public class SotsbAmigaSoundTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "amiga-v1.0", "mx_player.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly Lazy<(CotabAmigaSoundImage Samples, SotsbMxImage Music)> Images =
        new(() => SotsbAmigaSoundImport.Read(SotsbAmigaData.Dir!));

    /// <summary>Formats requests as the oracle does.</summary>
    private sealed class Recorder : ISotsbMxAudio
    {
        public readonly List<string> Items = [];

        public void Write(int channel, bool perVol, int slot, int block, int offset, int length, int period, int volume, int cycles)
        {
            string pv = perVol ? $"{period:x}/{volume:x}" : "-/-";
            string data = block == 0 ? $"i{slot}+{offset:x}" : $"i{slot}b{block}+{offset:x}";
            Items.Add($"3/{1 << channel:x}/{(perVol ? 0x11 : 1):x}/{data}/{length:x}/{pv}/{cycles:x}");
        }

        public void PerVol(int channel, int period, int volume) => Items.Add($"c/{1 << channel:x}/1/{period:x}/{volume:x}");

        public void Flush(int channel)
        {
            Items.Add($"8/{1 << channel:x}/1");
            Items.Add($"w{0xA6 + 16 * channel:x}:10000");
        }

        public void Led(bool on) => Items.Add(on ? "led:1" : "led:0");

        public string Take()
        {
            var s = string.Join(' ', Items);
            Items.Clear();
            return s;
        }
    }

    private static List<string> Trace(int track, int ticks)
    {
        var rec = new Recorder();
        var p = new SotsbMxPlayer(Images.Value.Music, rec);
        Assert.True(p.Select(track));
        p.Start();
        var lines = new List<string> { rec.Take() };
        for (int t = 0; t < ticks; t++)
        {
            p.Tick();
            lines.Add(rec.Take());
        }
        return lines;
    }

    private static List<string> Blocks(List<string> trace, int block)
    {
        var r = new List<string>();
        for (int i = 0; i < trace.Count; i += block)
        {
            var text = string.Join('\n', trace.Skip(i).Take(block));
            r.Add(Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(text)))[..16]);
        }
        return r;
    }

    public sealed class MxOracleFactAttribute : FactAttribute
    {
        public MxOracleFactAttribute()
        {
            if (SotsbAmigaData.Dir is null)
                Skip = SotsbAmigaData.SkipReason;
            else if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/sotsb/amiga-v1.0/mx_player.json";
        }
    }

    [MxOracleFact]
    public void Every_track_asks_audio_device_what_the_program_asks()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        int ticks = root.GetProperty("ticks").GetInt32(), block = root.GetProperty("block").GetInt32();
        var tracks = root.GetProperty("tracks");
        Assert.Equal(7, tracks.EnumerateObject().Count());
        foreach (var t in tracks.EnumerateObject())
        {
            var want = t.Value.EnumerateArray().Select(e => e.GetString()!).ToList();
            var trace = Trace(int.Parse(t.Name), ticks);
            var got = Blocks(trace, block);
            int bad = Enumerable.Range(0, want.Count).FirstOrDefault(i => i >= got.Count || got[i] != want[i], -1);
            Assert.True(bad < 0, $"track {t.Name}: block {bad} (ticks {bad * block}–{bad * block + block - 1}) differs: "
                + string.Join(" | ", trace.Skip(Math.Max(0, bad) * block).Take(3)));
        }
    }

    [SotsbAmigaFact]
    public void The_disks_read_as_seven_tracks_and_five_instruments_with_curses_samples()
    {
        var (samples, music) = Images.Value;
        Assert.Equal(11, samples.Samples.Count);
        Assert.Equal(1, samples.SongCount);
        Assert.Equal(0x56, music.Tempo);
        Assert.Equal(0, music.Flags);
        Assert.Equal([691 * 6, 52 * 6, 29 * 6, 38 * 6, 84 * 6, 51 * 6, 41 * 6], music.Tracks.Select(t => t.Length));
        Assert.Equal([0, 1, 2, 3, 4], music.Instruments.Select(i => i.Slot));
        Assert.All(music.Instruments, i => Assert.Single(i.Blocks));
        Assert.Equal(0, music.ExpTable[0]);
        // the module document round-trips
        var (s2, m2) = SotsbAmigaSoundDocument.From(samples, music).ToImages();
        Assert.Equal(samples.Samples[3].Data, s2.Samples[3].Data);
        Assert.Equal(music.Tracks[0], m2.Tracks[0]);
        Assert.Equal(music.Instruments[3].Blocks[0].Data, m2.Instruments[3].Blocks[0].Data);
    }

    [SotsbAmigaFact]
    public void Ctrl_T_requests_the_master_volume_and_the_next_tick_resends_every_voice()
    {
        // h0:31e56 / h0:4b3b4 (s169): $60678 := 0 or 0x40 with its flag; the tick takes it and marks each voice's
        // channel changed, so the update sends ADCMD_PERVOL with the new volume (0 when off).
        var rec = new Recorder();
        var p = new SotsbMxPlayer(Images.Value.Music, rec);
        Assert.True(p.Select(0));
        p.Start();
        for (int t = 0; t < 400; t++)
            p.Tick();
        rec.Take();
        p.RequestMaster(0);
        Assert.Equal(0x40, p.MasterVolume); // not before the tick
        p.Tick();
        Assert.Equal(0, p.MasterVolume);
        var off = rec.Take().Split(' ').Where(i => i.StartsWith("c/", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(off);
        Assert.All(off, i => Assert.EndsWith("/0", i));
        p.RequestMaster(0x40);
        p.Tick();
        Assert.Equal(0x40, p.MasterVolume);
        // the dispatcher's flag flips and asks the player
        var s = new SotsbAmigaSound(Images.Value.Samples, Images.Value.Music, 22050);
        Assert.True(s.MusicOn);
        s.ToggleMusic();
        Assert.False(s.MusicOn);
        s.ToggleMusic();
        Assert.True(s.MusicOn);
    }

    [SotsbAmigaFact]
    public void The_key_beep_is_curses_on_channel_2()
    {
        // h0:3de30 (s169) = Curse's h0:39d72: channel 2, period 0x12D, for 5 ticks of the 72 Hz clock.
        var s = new SotsbAmigaSound(Images.Value.Samples, Images.Value.Music, 22050);
        var l = new float[22050 / 20];
        var r = new float[l.Length];
        s.Beep();
        s.Render(l, r);
        Assert.True(r.Max(Math.Abs) > 0.01); // channel 2 is on the right
        Assert.Equal(0, l.Max(Math.Abs));
    }

    [SotsbAmigaFact]
    public void Word_2_waits_for_the_fight_track_and_a_sample_word_stops_a_track()
    {
        var (samples, music) = Images.Value;
        var s = new SotsbAmigaSound(samples, music, 22050);
        var l = new float[22050 / 10];
        var r = new float[l.Length];
        s.Command(255);
        s.Command(15); // the fight track: 213 ticks
        s.Command(2);
        Assert.True(s.TrackPlaying);
        Assert.False(s.SoundOn); // the sample player's flag off while a track plays (h0:46df8(0))
        double peak = 0;
        int chunks = 0;
        while (s.TrackPlaying && chunks < 100)
        {
            Array.Clear(l);
            Array.Clear(r);
            s.Render(l, r);
            peak = Math.Max(peak, l.Concat(r).Max(Math.Abs));
            chunks++;
        }
        Assert.InRange(chunks, 34, 38); // the end event after 1152 ticks at the track's tempo: about 3.6 s
        Assert.True(peak > 0.05);
        Assert.True(s.SoundOn); // put back by the stop
        s.Command(16); // the loot track
        Assert.True(s.TrackPlaying);
        s.Command(11); // the step's sample: the track stopped first
        Assert.False(s.TrackPlaying);
        Assert.True(s.SoundOn);
        // the DOS cues' words: the DOS sample words + 1 (cast 3, Lightning Bolt 9, the step 11, Fireball 12), Stop 255;
        // none for the gate words and the DOS tunes 13 / 14
        Assert.Equal(3, s.CueWord(SoundCue.Cast));
        Assert.Equal(9, s.CueWord(SoundCue.LightningBolt));
        Assert.Equal(11, s.CueWord(SoundCue.Step));
        Assert.Equal(12, s.CueWord(SoundCue.Fireball));
        Assert.Equal(13, s.CueWord(SoundCue.MissileIn));
        Assert.Equal(255, s.CueWord(SoundCue.Stop));
        Assert.Null(s.CueWord(SoundCue.GateOff));
        Assert.Null(s.CueWord(SoundCue.Title));
        Assert.Equal(20.0, s.WaitSeconds(2));
    }
}

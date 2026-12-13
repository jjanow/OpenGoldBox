using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness Amiga v1.0's sound (docs/re/sound.md section 12): <c>pod.mx</c> on SotSB's MX player, checked
/// request for request against PoD's own player (PoD h0:4b12a … h0:4d2d6) run under unicorn by
/// <c>tools/scripts/pod_amiga_music_oracle.py</c> (private fixture <c>pod/amiga-v1.0/mx_player.json</c>), and the
/// dispatcher PoD h0:2faf0 (SotSB's, words 14–21 for the eight tracks).
/// </summary>
public sealed class PodAmigaSoundTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "amiga-v1.0", "mx_player.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly Lazy<(CotabAmigaSoundImage Samples, SotsbMxImage Music)> Images =
        new(() => PodAmigaSoundImport.Read(PodAmigaData.Dir!));

    /// <summary>Formats requests as the oracle does (SotsbAmigaSoundTests' recorder).</summary>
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

    public sealed class PodMxOracleFactAttribute : FactAttribute
    {
        public PodMxOracleFactAttribute()
        {
            if (PodAmigaData.Dir is null)
                Skip = PodAmigaData.SkipReason;
            else if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/amiga-v1.0/mx_player.json";
        }
    }

    [PodMxOracleFact]
    public void Every_PoD_track_asks_audio_device_what_the_PoD_program_h0_4c2ea_asks()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        int ticks = root.GetProperty("ticks").GetInt32(), block = root.GetProperty("block").GetInt32();
        var tracks = root.GetProperty("tracks");
        Assert.Equal(8, tracks.EnumerateObject().Count());
        foreach (var t in tracks.EnumerateObject())
        {
            var want = t.Value.EnumerateArray().Select(e => e.GetString()!).ToList();
            var rec = new Recorder();
            var p = new SotsbMxPlayer(Images.Value.Music, rec);
            Assert.True(p.Select(int.Parse(t.Name)));
            p.Start();
            var trace = new List<string> { rec.Take() };
            for (int k = 0; k < ticks; k++)
            {
                p.Tick();
                trace.Add(rec.Take());
            }
            var got = new List<string>();
            for (int i = 0; i < trace.Count; i += block)
                got.Add(Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(string.Join('\n', trace.Skip(i).Take(block)))))[..16]);
            int bad = Enumerable.Range(0, want.Count).FirstOrDefault(i => i >= got.Count || got[i] != want[i], -1);
            Assert.True(bad < 0, $"track {t.Name}: block {bad} (ticks {bad * block}–{bad * block + block - 1}) differs: "
                + string.Join(" | ", trace.Skip(Math.Max(0, bad) * block).Take(3)));
        }
    }

    [PodAmigaFact]
    public void The_disks_read_as_eight_tracks_nine_instruments_and_eleven_samples()
    {
        var (samples, music) = Images.Value;
        Assert.Equal(8, music.Tracks.Length);
        Assert.Equal(0x82, music.Tempo);
        Assert.Equal(0, music.Flags);
        Assert.Equal(9, music.Instruments.Count);
        Assert.Equal(2, music.Instruments.Single(i => i.Slot == 3).Blocks.Length); // walked down an octave
        Assert.Equal(11, samples.Samples.Count);
        Assert.Equal(0, samples.SongCount);
        // Controller 7 (the channel volume, PoD h0:4b6f6) opens every track; the only controller in pod.mx.
        foreach (var t in music.Tracks)
            Assert.Contains(Enumerable.Range(0, t.Length / 6), i => t[6 * i] == 0xB0 && t[6 * i + 4] == 7);
    }

    [PodAmigaFact]
    public void Words_14_to_21_start_the_eight_tracks_and_22_is_refused()
    {
        var (samples, music) = Images.Value;
        var s = new SotsbAmigaSound(samples, music, 22050);
        s.Command(21); // track 7 (PoD h0:2faf0: words below 0x16)
        Assert.True(s.TrackPlaying);
        s.Command(3); // a sample word stops the track first
        Assert.False(s.TrackPlaying);
        s.Command(22);
        Assert.False(s.TrackPlaying);
        s.Command(14);
        Assert.True(s.TrackPlaying);
    }
}

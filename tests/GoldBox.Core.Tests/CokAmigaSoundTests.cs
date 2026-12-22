using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>
/// Champions of Krynn Amiga v1.0's sound (docs/re/sound.md section 14): the port of the program's sound words and
/// interrupt player, checked request for request against the program's own code run under unicorn by
/// <c>tools/scripts/cok_amiga_sound_oracle.py</c> (private fixture <c>cok/amiga-v1.0/sound-player.json</c>); the import,
/// the document and the words' map. The disks: <c>GOLDBOX_COK_AMIGA_DIR</c>.
/// </summary>
public sealed class CokAmigaSoundTests
{
    private static readonly string? Disks = Environment.GetEnvironmentVariable("GOLDBOX_COK_AMIGA_DIR") is { Length: > 0 } d
        && CotabAmigaSoundImport.Find(d, "game") is not null && CotabAmigaSoundImport.Find(d, "soundData") is not null ? d : null;

    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "amiga-v1.0", "sound-player.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly Lazy<CokAmigaSoundImage> Image = new(() => CokAmigaSoundImport.Read(Disks!));

    public sealed class DisksFactAttribute : FactAttribute
    {
        public DisksFactAttribute(bool oracle = false)
        {
            if (Disks is null)
                Skip = "needs the player's Champions of Krynn Amiga v1.0 disks, unpacked: set GOLDBOX_COK_AMIGA_DIR";
            else if (oracle && FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/cok/amiga-v1.0/sound-player.json";
        }
    }

    /// <summary>Formats requests as the oracle does.</summary>
    private sealed class Recorder(CokAmigaSoundImage image) : ICokAmigaAudio
    {
        public readonly List<string> Items = [];

        public void Write(int channel, int sample, int offset, int length, int period, int volume, int cycles) =>
            Items.Add($"3/{1 << channel:x}/10/{image.Samples[sample].Name.ToUpperInvariant()}+{offset:x}/{length:x}/{period:x}/{volume:x}/{cycles:x}");

        public void PerVol(int channel, int period, int volume) => Items.Add($"c/{1 << channel:x}/10/{period:x}/{volume:x}");

        public void Finish(int channel) => Items.Add($"b/{1 << channel:x}/0");

        public string Take()
        {
            var s = string.Join(' ', Items);
            Items.Clear();
            return s;
        }
    }

    [DisksFact(oracle: true)]
    public void The_song_and_every_effect_ask_audio_device_what_the_program_h94_16_asks()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        int block = root.GetProperty("block").GetInt32();
        var runs = root.GetProperty("runs").EnumerateArray().ToList();
        Assert.Equal(33, runs.Count);
        var bad = new List<string>();
        foreach (var run in runs)
        {
            var words = run.GetProperty("words").EnumerateObject()
                .ToDictionary(p => int.Parse(p.Name), p => p.Value.EnumerateArray().Select(w => w.GetInt32()).ToArray());
            var rec = new Recorder(Image.Value);
            var player = new CokAmigaPlayer(Image.Value, rec);
            var trace = new List<string>();
            int requests = 0;
            for (int t = 0; t < run.GetProperty("ticks").GetInt32(); t++)
            {
                foreach (int w in words.GetValueOrDefault(t, []))
                    player.Command(w);
                player.Tick();
                requests += rec.Items.Count;
                trace.Add(rec.Take());
            }
            var name = run.GetProperty("name").GetString();
            if (run.TryGetProperty("lines", out var lines)) // a file made with --full names the tick
            {
                var full = lines.EnumerateArray().Select(l => l.GetString()!).ToList();
                Assert.Equal(full.Count, trace.Count);
                int at = Enumerable.Range(0, full.Count).FirstOrDefault(i => trace[i] != full[i], -1);
                if (at >= 0)
                    bad.Add($"{name} tick {at}: want [{full[at]}] got [{trace[at]}]");
                continue;
            }
            var want = run.GetProperty("blocks").EnumerateArray().Select(e => e.GetString()!).ToList();
            var got = trace.Chunk(block).Select(c =>
                Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(string.Join('\n', c))))[..16]).ToList();
            Assert.Equal(want.Count, got.Count);
            int first = Enumerable.Range(0, want.Count).FirstOrDefault(i => got[i] != want[i], -1);
            if (first >= 0 || requests != run.GetProperty("requests").GetInt32())
                bad.Add($"{name}: ticks {first * block}–{first * block + block - 1} differ: "
                    + string.Join(" | ", trace.Skip(Math.Max(0, first) * block).Take(2)));
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    [DisksFact]
    public void The_disks_read_as_one_song_and_the_22_effects()
    {
        var image = Image.Value;
        Assert.Equal(225, image.Song.Tempo);
        Assert.Equal(4, image.Song.Tracks.Length);
        Assert.Equal(7, image.Song.Instruments.Length);
        Assert.Equal(CokAmigaSoundImage.SongName, image.Words[CokAmigaSound.SongWord]);
        Assert.All(image.Words.Skip(2), w => Assert.NotEqual("", w));
        // The library's instruments win over the loose files of the same names (section 14.2).
        Assert.Equal("cast3Per", image.Envelopes[image.Instruments.Single(i => i.Name == "cast3").Period].Name);
        Assert.DoesNotContain(image.Samples, s => s.Name.Equals("cast3Samp", StringComparison.OrdinalIgnoreCase));
    }

    [DisksFact]
    public void The_document_gives_the_image_back_and_the_module_reads_it()
    {
        var dir = Directory.CreateTempSubdirectory("gb-cok-amiga-sound-");
        try
        {
            Assert.Equal(CokAmigaSoundDocument.RelativePath, CokAmigaSoundImport.Import(Disks!, dir.FullName));
            var file = Path.Combine(dir.FullName, "audio", "amiga", "cok-sound.json");
            var doc = JsonSerializer.Deserialize<CokAmigaSoundDocument>(File.ReadAllText(file), ModuleSchemas.Strict)!;
            var back = doc.ToImage();
            Assert.Equal(Image.Value.Periods, back.Periods);
            Assert.Equal(Image.Value.Durations, back.Durations);
            Assert.Equal(Image.Value.Instruments, back.Instruments);
            Assert.Equal(Image.Value.Words, back.Words);
            Assert.Equal(Image.Value.Song.Tracks, back.Song.Tracks);
            Assert.Equal(Image.Value.Samples.Select(s => Convert.ToHexString((byte[])(Array)s.Data)),
                back.Samples.Select(s => Convert.ToHexString((byte[])(Array)s.Data)));
            Assert.Null(CokAmigaSoundImport.AddToCache("/nowhere", dir.FullName)); // there already: nothing is read
            Assert.Throws<FormatException>(() => (doc with { Driver = "other" }).ToImage());
            Assert.Throws<FormatException>(() => (doc with { Words = [.. doc.Words.Select(w => w == "hit" ? "none" : w)] }).ToImage());
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [DisksFact]
    public void The_song_and_an_effect_are_heard_and_stop_silences_them()
    {
        var s = new CokAmigaSound(Image.Value, 22050);
        float[] l = new float[22050], r = new float[22050];
        float Peak()
        {
            Array.Clear(l);
            Array.Clear(r);
            s.Render(l, r); // adds
            return Math.Max(l.Skip(2205).Max(Math.Abs), r.Skip(2205).Max(Math.Abs)); // past the filter's tail
        }
        Assert.Equal(0, Peak());
        s.Command(CokAmigaSound.SongWord);
        Assert.True(Peak() > 0.05);
        Assert.True(s.SongPlaying);
        s.StopAll();
        Peak();
        Assert.False(s.SongPlaying);
        Assert.False(s.Busy);
        Assert.True(Peak() < 0.001);
        // Stopped inside the one-shot part: the repeat part queued behind it must not start (original-bugs.md).
        for (int word = 2; word <= CokAmigaSound.SongWord; word++)
            for (int ticks = 1; ticks <= 6; ticks++)
            {
                s.Command(word);
                s.Render(l.AsSpan(0, 442 * ticks), r.AsSpan(0, 442 * ticks));
                s.StopAll();
                Peak();
                Assert.False(s.Busy);
                Assert.True(Peak() < 0.001, $"word {word} after {ticks} ticks");
            }
        s.Command(0);
        s.Command(14);
        Assert.True(Peak() < 0.001);
        Assert.False(s.SoundOn);
        s.Command(1);
        s.Command(14);
        Assert.True(s.SoundOn);
        Assert.True(Peak() >= 0 && l.Take(2205).Max(Math.Abs) + r.Take(2205).Max(Math.Abs) > 0.05);
    }

    [Fact]
    public void A_missing_folder_a_missing_file_and_another_program_fail_with_a_message()
    {
        var none = Path.Combine(Path.GetTempPath(), "gb-cok-amiga-none-" + Guid.NewGuid().ToString("N"));
        Assert.Contains("game", Assert.Throws<FileNotFoundException>(() => CokAmigaSoundImport.Read(none)).Message);
        Assert.ThrowsAny<Exception>(() => CokAmigaSoundImport.FromFiles(n => n == "game" ? [0, 0, 3, 0xF3, 0, 0, 0, 0] : null));
        Assert.Contains("game", CokAmigaSoundImport.AddToCache(none, none));
        Assert.False(Directory.Exists(none));
        if (Disks is null)
            return;
        byte[]? Disk(string n) => CotabAmigaSoundImport.Find(Disks, n) is { } p ? File.ReadAllBytes(p) : null;
        Assert.Contains("soundData", Assert.Throws<FileNotFoundException>(() => CokAmigaSoundImport.FromFiles(n => n == "soundData" ? null : Disk(n))).Message);
        Assert.Contains("swish", Assert.Throws<FileNotFoundException>(() => CokAmigaSoundImport.FromFiles(n => n == "swish" ? null : Disk(n))).Message);
        Assert.Throws<FormatException>(() => CokAmigaSoundImport.FromFiles(n => n == "krynn" ? Disk(n)![..100] : Disk(n)));
        Assert.ThrowsAny<Exception>(() => CokAmigaSoundImport.WordNames(Disk("game")!.Select((b, i) => b == 0xE8 ? (byte)0 : b).ToArray()));
    }

    /// <summary>The two programs' callers side by side (docs/re/sound.md section 14.5).</summary>
    [Fact]
    public void Dos_commands_and_cues_map_to_the_Amiga_callers_words()
    {
        int?[] want = [null, null, 2, 19, 7, 10, 13, 14, 15, 16, 17, 19, 20];
        Assert.Equal(want, Enumerable.Range(0, 13).Select(CokAmigaSound.DosWord));
        Assert.Equal(255, CokAmigaSound.DosWord(255));
        Assert.Null(CokAmigaSound.DosWord(13));
        Assert.Equal((17, 18, 18), (CokAmigaSound.MoveWord(1), CokAmigaSound.MoveWord(2), CokAmigaSound.MoveWord(4)));
        Assert.Equal((3, 3, 3, 19), (CokAmigaSound.MessageWord(0x42, 0), CokAmigaSound.MessageWord(0x55, 0),
            CokAmigaSound.MessageWord(0, 0x33), CokAmigaSound.MessageWord(0x33, 0x42)));
        Assert.Equal([10, 8, 9, 11, 11, 12, null], new int?[]
        {
            CokAmigaSound.DownedWord(1, 1, 0), CokAmigaSound.DownedWord(1, 0, 2), CokAmigaSound.DownedWord(1, 0, 3),
            CokAmigaSound.DownedWord(2, 1, 0), CokAmigaSound.DownedWord(3, 0, 0), CokAmigaSound.DownedWord(4, 0, 0),
            CokAmigaSound.DownedWord(5, 0, 0),
        });
    }

    [Fact]
    public void A_damaged_envelope_is_refused_before_the_player_can_run_off_it()
    {
        static CokAmigaSoundImage With(byte[] volume, byte[] period) => new(new uint[128], new ushort[64],
            [new CokAmigaSample("s", 2, 0, 0, 1000, 1, 0x10000, new sbyte[2])],
            [new CokAmigaEnvelope("v", volume), new CokAmigaEnvelope("p", period)],
            [new CokAmigaInstrument("i", 1, 0, 0)], new CokAmigaSong(1, [0], [[0xFF, 0]]),
            [.. Enumerable.Repeat("", 23), CokAmigaSoundImage.SongName]);
        Assert.Throws<FormatException>(() => (With([0xFF, 0], [0xFF, 0]) with
            { Samples = [new CokAmigaSample("s", 2, 0, 0, 0, 1, 0x10000, new sbyte[2])] }).Validate()); // a rate of 0
        With([4, 0x40, 0xFE, 1], [1, 1, 0xFF, 1]).Validate();                                           // round for ever
        Assert.Throws<FormatException>(() => With([4, 0x40], [1, 1, 0xFF, 1]).Validate());              // no end
        Assert.Throws<FormatException>(() => With([0, 0x40, 0xFE, 1], [1, 1, 0xFF, 1]).Validate());     // no tick passes
        Assert.Throws<FormatException>(() => With([0xFF, 0], [0xFE, 9]).Validate());                    // before its start
        Assert.Throws<FormatException>(() => With([0xFF, 0], [0xFF, 2, 1, 0]).Validate());              // no end after the set
    }
}

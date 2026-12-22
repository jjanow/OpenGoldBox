using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's title music drivers (docs/re/sound.md section 13.3) against their own code: <c>tools/scripts/cok_music_oracle.py</c>
/// runs MIDI.DAX's five blocks under unicorn with SOUND.DAX's song, whole, and six random songs that use what the title
/// song doesn't (rhythm voices, pitch bends, running programs, the loop mark), one call per timer tick (private fixture
/// <c>cok/program-v1.2/music.json</c>, or COK_MUSIC_FIXTURE for a --full run). <see cref="CokMusicDriver"/> must write the same
/// ports with the same bytes in the same order on every tick.
/// </summary>
public sealed class CokMusicTests
{
    private static readonly Lazy<JsonElement> Fixture = new(() =>
    {
        var file = Environment.GetEnvironmentVariable("COK_MUSIC_FIXTURE");
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); file is null && d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "music.json");
            if (File.Exists(p))
                file = p;
        }
        return JsonDocument.Parse(File.ReadAllText(file ?? throw new InvalidOperationException("cok/program-v1.2/music.json not found"))).RootElement;
    });

    internal static readonly Lazy<CokMusicImage> Image = new(() =>
        new CokGameDirectory(CokData.Dir!).CokMusic() ?? throw new InvalidOperationException("CoK's music not read"));

    private sealed class Log : ISoundPorts
    {
        private readonly List<string> _writes = [];
        private byte _port61;

        public void Out(int port, byte value)
        {
            if (port == 0x61)
                _port61 = value;
            _writes.Add($"{port:x}:{value:x}");
        }

        public byte In(int port) => port == 0x61 ? _port61 : (byte)0xFF;

        public string Take()
        {
            var s = string.Join(' ', _writes);
            _writes.Clear();
            return s;
        }
    }

    private static string Digest(IEnumerable<string> lines) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(string.Join('\n', lines))))[..16];

    public static TheoryData<string, CokMusicDevice> Runs()
    {
        var data = new TheoryData<string, CokMusicDevice>();
        foreach (var song in (string[])["title", "random0", "random1", "random2", "random3", "random4", "random5"])
            foreach (var device in Enum.GetValues<CokMusicDevice>())
                data.Add(song, device);
        return data;
    }

    [CokTheory]
    [MemberData(nameof(Runs))]
    public void Every_tick_writes_what_the_driver_writes(string song, CokMusicDevice device)
    {
        var root = Fixture.Value;
        var run = root.GetProperty("runs").EnumerateArray().Single(r => r.GetProperty("song").GetString() == song
            && r.GetProperty("device").GetString() == device.ToString().ToLowerInvariant());
        var image = song == "title" ? Image.Value
            : Image.Value with { Song = Convert.FromHexString(root.GetProperty("songs").GetProperty(song).GetString()!) };
        bool full = !root.TryGetProperty("block", out var b) || run.GetProperty("ticks").GetArrayLength() == run.GetProperty("count").GetInt32();
        int block = full ? 1 : b.GetInt32(), count = run.GetProperty("count").GetInt32();
        string Form(string line) => full ? line : Digest([line]);

        var log = new Log();
        var d = CokMusicDriver.Create(image, device, log);
        d.SongSegment = 0x2000; // where the oracle puts the song
        d.Start();
        Assert.Equal(run.GetProperty("start").GetString(), Form(log.Take()));
        var ticks = new List<string>();
        for (int i = 0; i < count; i++)
        {
            d.Tick();
            ticks.Add(log.Take());
        }
        int k = 0;
        foreach (var want in run.GetProperty("ticks").EnumerateArray())
        {
            var got = full ? ticks[k] : Digest(ticks.Skip(k * block).Take(block));
            Assert.True(want.GetString() == got, $"{song} {device}: ticks {k * block}..: {(full ? FirstDifference(want.GetString()!, got) : "differ")}");
            k++;
        }
        Assert.Equal((count + block - 1) / block, k);
        Assert.Equal(run.GetProperty("writes").GetInt32(), ticks.Sum(t => t.Length == 0 ? 0 : t.Split(' ').Length));
        if (song == "title")
            Assert.False(d.Playing);

        var s = CokMusicDriver.Create(image, device, log);
        s.Start();
        for (int i = 0; i < 60; i++)
            s.Tick();
        log.Take();
        s.Stop();
        Assert.Equal(run.GetProperty("stop60").GetString(), Form(log.Take()));
        s.Tick();
        Assert.Equal("", log.Take());
    }

    private static string FirstDifference(string want, string got)
    {
        string[] a = want.Split(' '), b = got.Split(' ');
        int k = 0;
        while (k < a.Length && k < b.Length && a[k] == b[k])
            k++;
        return $"write {k}: want '{string.Join(' ', a.Skip(Math.Max(0, k - 6)).Take(16))}', got '{string.Join(' ', b.Skip(Math.Max(0, k - 6)).Take(16))}'";
    }

    [CokTheory]
    [InlineData(CokMusicDevice.Cms)]
    [InlineData(CokMusicDevice.AdLib)]
    [InlineData(CokMusicDevice.Tandy)]
    [InlineData(CokMusicDevice.Speaker)]
    public void The_song_sounds_on_every_device_with_a_synth_and_ends(CokMusicDevice device)
    {
        var p = new CokMusicPlayer(Image.Value, device);
        p.Start();
        float[] left = new float[44100], right = new float[44100];
        float peak = 0;
        for (int s = 0; s < 10; s++)
        {
            p.Render(left, right);
            peak = Math.Max(peak, left.Concat(right).Max(Math.Abs));
        }
        Assert.InRange(peak, 0.02f, 1.5f);
        int seconds = 10;
        while (p.Playing && seconds++ < 200)
            p.Render(left, right);
        Assert.InRange(seconds, 140, 147); // 7,860 ticks at 54.6 a second
    }

    [CokFact]
    public void A_block_that_is_not_v12s_or_is_missing_is_refused()
    {
        var image = Image.Value;
        Assert.All(Enum.GetValues<CokMusicDevice>(), d => Assert.True(image.Has(d)));
        var cut = image with { Drivers = new Dictionary<CokMusicDevice, byte[]> { [CokMusicDevice.AdLib] = image.Drivers[CokMusicDevice.AdLib][..^1] } };
        Assert.False(cut.Has(CokMusicDevice.AdLib));
        Assert.False(cut.Has(CokMusicDevice.Tandy));
        Assert.Throws<ArgumentException>(() => CokMusicDriver.Create(cut, CokMusicDevice.Tandy, new Log()));
    }
}

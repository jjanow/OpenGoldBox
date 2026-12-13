using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness's music (docs/re/sound.md section 11.2) against its own driver: <c>tools/scripts/pod_music_oracle.py</c>
/// runs MUSIC.DAX block 0 (PoD's build of SotSB's driver) under unicorn with each song, blocks 1..8 (private fixture
/// <c>pod/program-v1.10/music.json</c>). <see cref="SotsbMusicDriver"/> on the data <see cref="PodMusic.MusicFrom"/>
/// reads (with <see cref="PodMusicCode"/>) must write what PoD's driver writes, interrupt for interrupt, until the
/// song ends.
/// </summary>
public class PodMusicTests
{
    private static readonly Dictionary<int, SotsbMusicImage> Images = [];

    private static SotsbMusicImage Image(int song)
    {
        lock (Images)
        {
            if (!Images.TryGetValue(song, out var image))
                Images[song] = image = PodMusic.FromGame(PodData.Dir!, song) ?? throw new InvalidOperationException("not read");
            return image;
        }
    }

    private static readonly Lazy<JsonElement> Fixture = new(() =>
    {
        var file = Environment.GetEnvironmentVariable("POD_MUSIC_FIXTURE"); // a --full run, while porting
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); file is null && d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "music.json");
            if (File.Exists(p))
                file = p;
        }
        return file is null ? throw new InvalidOperationException("pod/program-v1.10/music.json not found")
            : JsonDocument.Parse(File.ReadAllText(file)).RootElement;
    });

    private static JsonElement Run(int song, string device) => Fixture.Value.GetProperty("runs").EnumerateArray()
        .Single(r => r.GetProperty("song").GetInt32() == song && r.GetProperty("device").GetString() == device);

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

    // The detection's probes write to the other cards' ports; the output's own init writes these.
    private static bool OwnPort(SotsbMusicDevice device, int port) => port is 0x40 or 0x42 or 0x43 or 0x61 || device switch
    {
        SotsbMusicDevice.Tandy => port == 0xC0,
        SotsbMusicDevice.AdLib => port is 0x388 or 0x389,
        SotsbMusicDevice.Cms => port is >= 0x220 and <= 0x223,
        SotsbMusicDevice.Innovation => port is >= 0x280 and <= 0x29F,
        SotsbMusicDevice.Covox => port is 0x220 or 0x221,
        _ => false,
    };

    private static string OutputOnly(string writes, SotsbMusicDevice device) =>
        string.Join(' ', writes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => OwnPort(device, Convert.ToInt32(w.Split(':')[0], 16))));

    public static TheoryData<int, string, SotsbMusicDevice> Songs()
    {
        var data = new TheoryData<int, string, SotsbMusicDevice>();
        foreach (var (name, device) in Devices)
            for (int song = 1; song <= 8; song++)
                data.Add(song, name, device);
        return data;
    }

    private static readonly (string, SotsbMusicDevice)[] Devices =
    [
        ("psnd", SotsbMusicDevice.Speaker), ("tsnd", SotsbMusicDevice.Tandy), ("adlib", SotsbMusicDevice.AdLib),
        ("cms", SotsbMusicDevice.Cms), ("innov", SotsbMusicDevice.Innovation), ("covox", SotsbMusicDevice.Covox),
    ];

    [PodFact]
    public void The_driver_data_is_found_by_its_code()
    {
        var image = Image(1);
        Assert.Equal(0x1BC, image.SongLibrary);
        Assert.Equal(0x6900, image.WholeNote);
        Assert.Equal(0x4000, image.TimerDivisor);
        Assert.Equal(new PodMusicCode(0x1110, 0x34), image.Pod);
        Assert.Equal(4561, image.SpeakerPitches[0]);
        Assert.Equal(427, image.TandyPitches[0]);
        Assert.Equal(0x4100 / 84, image.Pod!.Divisor(0x4100)); // PoD CS:0649, song 1's tempo word
    }

    /// <summary>PoD's function 0, 1 and the INT 1Ch handler (CS:2BA9, the sequencer CS:09BD) song by song.</summary>
    [PodTheory]
    [MemberData(nameof(Songs))]
    public void The_song_writes_what_pods_driver_writes(int song, string name, SotsbMusicDevice device)
    {
        var run = Run(song, name);
        var log = new Log();
        var d = new SotsbMusicDriver(Image(song), device, log, partsAsOracle: true);
        d.Init();
        Assert.Equal(OutputOnly(run.GetProperty("init_writes").GetString()!, device), log.Take());
        d.Play(0);
        Assert.Equal(run.GetProperty("play_writes").GetString(), log.Take());
        var ticks = new List<string>();
        int max = run.GetProperty("interrupts").GetInt32() + 10;
        while (ticks.Count < max)
        {
            d.Interrupt();
            ticks.Add(log.Take());
            if (d.Counter % 2 == 0 && !d.Busy)
                break;
        }
        if (run.TryGetProperty("ticks", out var full))
        {
            var want = full.EnumerateArray().Select(e => e.GetString()).ToList();
            for (int i = 0; i < Math.Min(want.Count, ticks.Count); i++)
                Assert.True(want[i] == ticks[i], $"song {song} {name}: interrupt {i}: {FirstDifference(want[i]!, ticks[i])}");
        }
        Assert.Equal(run.GetProperty("interrupts").GetInt32(), ticks.Count);
        if (!run.TryGetProperty("ticks", out _))
            SoundDriverProgramTests.Check($"song {song} {name}", ticks, run.GetProperty("hashes"), Fixture.Value.GetProperty("block").GetInt32());
    }

    private static string FirstDifference(string want, string got)
    {
        var a = want.Split(' ');
        var b = got.Split(' ');
        int k = 0;
        while (k < a.Length && k < b.Length && a[k] == b[k])
            k++;
        return $"write {k}: want '{string.Join(' ', a.Skip(Math.Max(0, k - 6)).Take(14))}', got '{string.Join(' ', b.Skip(Math.Max(0, k - 6)).Take(14))}'";
    }

    /// <summary>
    /// The program's restart (root:5a31 with the song already playing calls function 1 alone): PoD function 1 again
    /// after 777 interrupts stops every voice and starts the song over at the running counter (CS:0979, CS:076B).
    /// </summary>
    [PodTheory]
    [MemberData(nameof(Songs))]
    public void Playing_again_starts_the_song_over_as_pods_driver_does(int song, string name, SotsbMusicDevice device)
    {
        var restart = Run(song, name).GetProperty("restart");
        var log = new Log();
        var d = new SotsbMusicDriver(Image(song), device, log);
        d.Init();
        d.Play(0);
        for (int i = restart.GetProperty("after").GetInt32(); i > 0; i--)
            d.Interrupt();
        log.Take();
        d.Play(0);
        Assert.Equal(restart.GetProperty("play_writes").GetString(), log.Take());
        int k = 0;
        foreach (var want in restart.GetProperty("ticks").EnumerateArray())
        {
            d.Interrupt();
            Assert.True(want.GetString() == log.Take(), $"song {song} {name}: interrupt {k} after the restart");
            k++;
        }
    }

    /// <summary>PoD's function 3 (CS:031D, CS:0599) after 1, 20 and 777 interrupts.</summary>
    [PodTheory]
    [MemberData(nameof(Songs))]
    public void Stopping_writes_what_pods_driver_writes(int song, string name, SotsbMusicDevice device)
    {
        foreach (var stop in Run(song, name).GetProperty("stops").EnumerateArray())
        {
            var log = new Log();
            var d = new SotsbMusicDriver(Image(song), device, log, partsAsOracle: true);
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
}

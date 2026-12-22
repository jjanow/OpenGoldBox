using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights of Krynn's sound (docs/re/sound.md section 15) against the programs' own code. DOS v1.10 (private fixtures
/// <c>dkk/program-v1.10</c>): the effect driver and its commands (<c>por_sound_oracle.py</c>), the songs
/// (<c>pod_music_oracle.py</c>) and the unit that gives the timer to one or the other (<c>dkk_sound_oracle.py</c>). Amiga
/// v1.0 (<c>dkk/amiga-v1.0</c>): the sound words and the interrupt player (<c>dkk_amiga_sound_oracle.py</c>). The game:
/// <c>GOLDBOX_DKK_DIR</c>, <c>GOLDBOX_DKK_AMIGA_DIR</c>.
/// </summary>
public sealed class DkkSoundTests
{
    private static string? Folder(string variable, string file) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } d && Directory.Exists(d)
        && Directory.EnumerateFiles(d, file, new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive }).Any()
            ? d : null;

    private static readonly string? Dos = Folder("GOLDBOX_DKK_DIR", "MUSIC.DAX"), Disks = Folder("GOLDBOX_DKK_AMIGA_DIR", "krynn.smu");

    private static string? FixturePath(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "dkk", .. name.Split('/')]);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static JsonElement Fixture(string name) => JsonDocument.Parse(File.ReadAllText(FixturePath(name)!)).RootElement;

    private static string? Missing(bool dos, bool amiga, string? fixture) =>
        dos && Dos is null ? "needs the player's Death Knights of Krynn v1.10 files: set GOLDBOX_DKK_DIR"
        : amiga && Disks is null ? "needs the player's Death Knights of Krynn Amiga v1.0 disks, unpacked: set GOLDBOX_DKK_AMIGA_DIR"
        : fixture is not null && FixturePath(fixture) is null ? $"needs the private fixture tests/fixtures-private/dkk/{fixture}" : null;

    private sealed class NeedsAttribute : FactAttribute
    {
        public NeedsAttribute(bool dos = false, bool amiga = false, string? fixture = null) => Skip = Missing(dos, amiga, fixture);
    }

    private sealed class NeedsTheoryAttribute : TheoryAttribute
    {
        public NeedsTheoryAttribute(bool dos, string fixture) => Skip = Missing(dos, false, fixture);
    }

    private static readonly Lazy<PorSound> Effects = new(() => DkkSound.EffectsFrom(Dos!)
        ?? throw new InvalidOperationException("the effect driver was not found"));

    private static string Hash(List<string> w, string separator = " ") =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(string.Join(separator, w))))[..16];

    private sealed class Ports(string format) : ISoundPorts
    {
        public readonly List<string> Writes = [];
        public void Out(int port, byte value) => Writes.Add(string.Format(format, port, value));

        public string Take()
        {
            var s = string.Join(' ', Writes);
            Writes.Clear();
            return s;
        }
    }

    // --- DOS: the effect driver ---

    [Needs(dos: true, fixture: "program-v1.10/sound_driver.json")]
    public void Every_tune_writes_what_the_program_writes()
    {
        Assert.Equal([255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14], Effects.Value.CueWords);
        var root = Fixture("program-v1.10/sound_driver.json");
        var image = Effects.Value.Driver;
        Assert.Equal(root.GetProperty("driver").GetProperty("divisor").GetInt32(), image.TimerDivisor);
        int block = root.GetProperty("block").GetInt32(), ticks = root.GetProperty("ticks").GetInt32(), n = 0;
        foreach (var t in root.GetProperty("tunes").EnumerateObject().Concat(root.GetProperty("cases").EnumerateObject()))
        {
            if (t.Name == "tandy/18") // past the tunes: the driver's own code (SoundDriverProgramTests); no call asks for it
                continue;
            var parts = t.Name.Split('/', '+');
            var dev = parts[0] == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy;
            (int, int)? second = parts.Length > 2 ? (int.Parse(parts[2]), int.Parse(parts[3])) : null;
            SoundDriverProgramTests.Check(t.Name, SoundDriverProgramTests.Run(image, dev, int.Parse(parts[1]), ticks, second), t.Value, block);
            n++;
        }
        Assert.Equal(2 * 21 - 1 + 3, n);
    }

    /// <summary>The effect driver's commands root:70d0 and its install root:7179 on every mode, timer ticks between them.</summary>
    [Needs(dos: true, fixture: "program-v1.10/sound_commands.json")]
    public void The_effect_commands_write_what_the_program_writes()
    {
        var image = Effects.Value.Driver;
        int cases = 0, ops = 0;
        foreach (var c in Fixture("program-v1.10/sound_commands.json").GetProperty("commands").EnumerateArray())
        {
            string device = c.GetProperty("device").GetString()!;
            var rec = new Ports("{0:X2}:{1:X2}");
            var player = device == "off" ? null
                : new PcSoundPlayer(image, [], device == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy,
                    unit: PcSoundCommandUnit.Cotab13) { Tap = rec };
            var output = new Driver(player);
            var unit = new DkkSoundUnit(output);
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                string op = o.GetProperty("op").GetString()!;
                int arg = o.GetProperty("arg").GetInt32();
                string where = $"case {cases} op {op} {arg}";
                rec.Writes.Clear();
                switch (op)
                {
                    case "startup" or "suspend":
                        unit.StartUp();
                        break;
                    case "cmd":
                        // The fixture calls the driver's command itself: without the unit's install when the timer is out.
                        if (unit.State == 1 || arg is not 255)
                            unit.Command(arg);
                        break;
                    case "reload":
                        unit.Command(255);
                        unit.StartUp();
                        break;
                    case "ticks":
                        player?.Advance(arg);
                        break;
                    default:
                        throw new InvalidDataException(op);
                }
                Assert.True(o.GetProperty("writes").GetInt32() == rec.Writes.Count,
                    $"{where}: {rec.Writes.Count} port writes, the program {o.GetProperty("writes").GetInt32()}");
                Assert.True(o.GetProperty("ports").GetString() == Hash(rec.Writes), $"{where}: port writes differ");
                Assert.True(o.GetProperty("flag").GetInt32() == unit.State, $"{where}: state");
                if (player is not null)
                {
                    Assert.True(o.GetProperty("installed").GetInt32() == 1 == player.Installed, $"{where}: timer");
                    Assert.True(o.GetProperty("gate").GetInt32() != 0 == player.Driver.OutputOn, $"{where}: gate");
                }
                ops++;
            }
            cases++;
        }
        Assert.True(cases >= 300 && ops > 2000, $"{cases} cases, {ops} operations");
    }

    // The unit's calls on a player, as the Client's DkkClientSound maps them.
    private sealed class Driver(PcSoundPlayer? player) : IDkkSoundOutput
    {
        public bool Silent => player is null;
        public void LoadSong(int song) { }
        public void StartSong() { }
        public void StopSong() { }
        public void InstallEffects() => player!.Suspend();
        public void Effect(int number) => player!.Command(number switch { 0 => 1, 1 => 0, _ => number });
    }

    // --- DOS: the unit ---

    private sealed class Calls(bool tandy) : IDkkSoundOutput
    {
        public readonly List<string> Log = [];
        public bool Silent { get; set; }
        public void LoadSong(int song) => Log.AddRange([$"load {song}", "music 0"]);
        public void StartSong() => Log.Add("music 1");
        public void StopSong() => Log.Add("music 3");
        public void InstallEffects() => Log.AddRange(["in", "speaker 0", "tandy 0"]);
        public void Effect(int number) => Log.AddRange(number switch
        {
            0 => ["gate 1"],
            1 => ["tandy 0", "speaker 0"],
            255 => ["tandy 0", "speaker 0", "out"],
            _ => [$"{(tandy ? "tandy" : "speaker")} {number - 1}"],
        });
    }

    [Needs(fixture: "program-v1.10/sound_unit.json")]
    public void Songs_and_effects_take_turns_as_in_the_program()
    {
        int n = 0;
        foreach (var c in Fixture("program-v1.10/sound_unit.json").GetProperty("cases").EnumerateArray())
        {
            var output = new Calls(c.GetProperty("mode").GetInt32() == 3) { Silent = c.GetProperty("silent").GetBoolean() };
            var unit = new DkkSoundUnit(output);
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                int arg = o.GetProperty("arg").GetInt32();
                output.Log.Clear();
                switch (o.GetProperty("op").GetString())
                {
                    case "startup": unit.StartUp(); break;
                    case "song": unit.PlaySong(arg); break;
                    case "effect": unit.PlayEffect(arg); break;
                    case "sound": unit.Script((byte)arg); break;
                    case "stop": unit.StopSong(); break;
                    case "silent":
                        unit.StopSong();
                        output.Silent = arg != 0;
                        break;
                    default: throw new InvalidDataException();
                }
                var where = $"operation {n++}: {o.GetRawText()}";
                Assert.True(o.GetProperty("log").EnumerateArray().Select(e => e.GetString()).SequenceEqual(output.Log),
                    $"{where}: got {string.Join(", ", output.Log)}");
                Assert.True(o.GetProperty("state").GetInt32() == unit.State && o.GetProperty("song").GetInt32() == unit.Song, where);
            }
        }
        Assert.True(n > 2000);
    }

    // --- DOS: the songs ---

    private static readonly (string Name, SotsbMusicDevice Device, Func<int, bool> Own)[] Devices =
    [
        ("psnd", SotsbMusicDevice.Speaker, _ => false), ("tsnd", SotsbMusicDevice.Tandy, p => p == 0xC0),
        ("adlib", SotsbMusicDevice.AdLib, p => p is 0x388 or 0x389), ("cms", SotsbMusicDevice.Cms, p => p is >= 0x220 and <= 0x223),
        ("innov", SotsbMusicDevice.Innovation, p => p is >= 0x280 and <= 0x29F), ("covox", SotsbMusicDevice.Covox, p => p is 0x220 or 0x221),
    ];

    private static readonly Lazy<JsonElement> Music = new(() => Fixture("program-v1.10/music.json"));

    /// <summary>MUSIC.DAX's driver and songs on Pools of Darkness's port, interrupt for interrupt to the song's end.</summary>
    [NeedsTheory(true, "program-v1.10/music.json")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void A_song_writes_what_the_games_driver_writes(int song)
    {
        var image = DkkSound.Song(Dos!, song)!;
        foreach (var (name, device, own) in Devices)
        {
            var run = Music.Value.GetProperty("runs").EnumerateArray()
                .Single(r => r.GetProperty("song").GetInt32() == song && r.GetProperty("device").GetString() == name);
            var log = new Ports("{0:x}:{1:x2}");
            var d = new SotsbMusicDriver(image, device, log, partsAsOracle: true);
            d.Init();
            // the program's search for the cards writes to the others' ports too
            Assert.Equal(string.Join(' ', run.GetProperty("init_writes").GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => Convert.ToInt32(w.Split(':')[0], 16) is var p && (p is 0x40 or 0x42 or 0x43 or 0x61 || own(p)))), log.Take());
            d.Play(0);
            Assert.Equal(run.GetProperty("play_writes").GetString(), log.Take());
            var ticks = new List<string>();
            int count = run.GetProperty("interrupts").GetInt32();
            while (ticks.Count < count + 10)
            {
                d.Interrupt();
                ticks.Add(log.Take());
                if (d.Counter % 2 == 0 && !d.Busy)
                    break;
            }
            Assert.Equal((name, count), (name, ticks.Count));
            SoundDriverProgramTests.Check($"song {song} {name}", ticks, run.GetProperty("hashes"), Music.Value.GetProperty("block").GetInt32());
        }
    }

    [Needs(dos: true)]
    public void The_import_gives_the_module_the_songs_and_the_effects()
    {
        var dir = Directory.CreateTempSubdirectory("gb-dkk-sound-");
        try
        {
            Assert.Empty(DkkSound.Write(Dos!, dir.FullName));
            for (int song = 1; song <= DkkSoundUnit.SongCount; song++)
            {
                Assert.NotNull(PodMusic.FromModule(dir.FullName, song));
                Assert.Equal(PodMusic.FromGame(Dos!, song)!.Song, DkkSound.Song(dir.FullName, song)!.Song);
            }
            Assert.Null(DkkSound.Song(dir.FullName, 0));
            Assert.Null(DkkSound.Song(dir.FullName, 8));
            var doc = ModuleJson.Read<PcSoundDocument>(Path.Combine(dir.FullName, "audio", "dos", "pcsound.json"));
            Assert.Equal(PcSoundCommandUnit.Cotab13, doc.CommandUnit());
            Assert.Equal(Effects.Value.CueWords, doc.CueWords!);
        }
        finally
        {
            dir.Delete(true);
        }
    }

    [Fact]
    public void The_scripts_sounds_and_the_cues_are_the_programs_numbers()
    {
        Assert.Equal([null, 12, 9, 4, 7, 10, 11, null], Enumerable.Range(0, 8).Select(DkkSoundUnit.ScriptEffect));
        Assert.Equal([255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12], Enum.GetValues<SoundCue>().Take(14).Select(DkkSoundUnit.Number));
        Assert.Equal([null, 1, 2, 3, 4, 10, 6], Enumerable.Range(0, 7).Select(v => DkkAmigaSound.ScriptWord((byte)v)));
        Assert.Equal([null, null, 0x81, 0x87, null, null], new byte[] { 13, 0x80, 0x81, 0x87, 0x88, 255 }.Select(DkkAmigaSound.ScriptWord));
        Assert.Equal((255, 9, 12, 11, 2), (DkkAmigaSound.Word(SoundCue.Stop), DkkAmigaSound.Word(SoundCue.Miss),
            DkkAmigaSound.Word(SoundCue.MissileIn), DkkAmigaSound.MessageWord(false), DkkAmigaSound.MessageWord(true)));
        Assert.Equal((16, 22), (DkkAmigaSound.PlayerWord(0x81, true), DkkAmigaSound.PlayerWord(0x87, true)));
    }

    // --- Amiga ---

    private static readonly Lazy<CokAmigaSoundImage> Amiga = new(() => DkkAmigaSoundImport.Read(Disks!));

    /// <summary>Formats requests as the oracle does.</summary>
    private sealed class Requests(CokAmigaSoundImage image) : ICokAmigaAudio
    {
        public readonly List<string> Items = [];

        public void Write(int channel, int sample, int offset, int length, int period, int volume, int cycles) =>
            Items.Add($"3/{1 << channel:x}/10/{image.Samples[sample].Name.ToUpperInvariant()}+{offset:x}/{length:x}/{period:x}/{volume:x}/{cycles:x}");

        public void PerVol(int channel, int period, int volume) => Items.Add($"c/{1 << channel:x}/10/{period:x}/{volume:x}");

        public void Finish(int channel) => Items.Add($"b/{1 << channel:x}/0");
    }

    [Needs(amiga: true, fixture: "amiga-v1.0/sound-player.json")]
    public void The_songs_and_effects_ask_audio_device_what_the_program_asks()
    {
        var root = Fixture("amiga-v1.0/sound-player.json");
        int block = root.GetProperty("block").GetInt32();
        var bad = new List<string>();
        int runs = 0;
        // Where at most one song is loaded the program's clock is that song's own: the way the game plays must match too.
        foreach (var (run, atLoad) in root.GetProperty("runs").EnumerateArray().SelectMany(r =>
                     r.GetProperty("name").GetString() is var n && (n == "title" || n!.StartsWith("cold", StringComparison.Ordinal))
                         ? new[] { (r, true), (r, false) } : [(r, true)]))
        {
            var words = run.GetProperty("words").EnumerateObject()
                .ToDictionary(p => int.Parse(p.Name), p => p.Value.EnumerateArray().Select(w => w.GetInt32()).ToArray());
            var rec = new Requests(Amiga.Value);
            var player = new CokAmigaPlayer(Amiga.Value, rec, atLoad);
            var trace = new List<string>();
            int requests = 0;
            for (int t = 0; t < run.GetProperty("ticks").GetInt32(); t++)
            {
                foreach (int w in words.GetValueOrDefault(t, []))
                    player.Command(DkkAmigaSound.PlayerWord(w, player.SoundOn));
                rec.Items.Clear();
                player.Tick();
                requests += rec.Items.Count;
                trace.Add(string.Join(' ', rec.Items));
            }
            var want = run.GetProperty("blocks").EnumerateArray().Select(e => e.GetString()!).ToList();
            var got = trace.Chunk(block).Select(c => Hash([.. c], "\n")).ToList();
            int first = Enumerable.Range(0, want.Count).FirstOrDefault(i => i >= got.Count || got[i] != want[i], -1);
            if (first >= 0 || requests != run.GetProperty("requests").GetInt32())
                bad.Add($"{run.GetProperty("name").GetString()} ({atLoad}): from tick {first * block}; {requests} requests, the program "
                    + run.GetProperty("requests").GetInt32());
            runs++;
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.Equal(43 + 19, runs);
    }

    /// <summary>The program sets the clock as a song is loaded, so in play every song ran at the last one's step
    /// (docs/re/original-bugs.md): the port starts each at its own.</summary>
    [Needs(amiga: true)]
    public void Each_song_plays_at_its_own_tempo()
    {
        Assert.Equal([278, 244, 169, 180, 178, 144, 201], Amiga.Value.Songs.Select(s => s.Song.Tempo));
        int Ticks(int song, bool asProgram)
        {
            var p = new CokAmigaPlayer(Amiga.Value, new Requests(Amiga.Value), asProgram);
            p.Command(253);
            p.Command(DkkAmigaSound.FirstSongWord + song - 1);
            int n = 0;
            do
            {
                p.Tick();
                n++;
            }
            while (p.SongPlaying && n < 20000);
            return n;
        }
        for (int song = 1; song <= 7; song++)
        {
            int tempo = Amiga.Value.Songs.ElementAt(song - 1).Song.Tempo;
            Assert.InRange(Ticks(song, false) * tempo / (201.0 * Ticks(song, true)), 0.98, 1.02);
        }
    }

    [Needs(amiga: true)]
    public void The_amiga_document_gives_the_image_back()
    {
        var dir = Directory.CreateTempSubdirectory("gb-dkk-amiga-sound-");
        try
        {
            Assert.Null(DkkAmigaSoundImport.FromModule(dir.FullName));
            Assert.Null(DkkAmigaSoundImport.AddToCache(Disks!, dir.FullName));
            var back = DkkAmigaSoundImport.FromModule(dir.FullName)!;
            Assert.Equal(Amiga.Value.Words, back.Words);
            Assert.Equal(Amiga.Value.Instruments, back.Instruments);
            Assert.Equal(Amiga.Value.Songs.Select(s => s.Name), back.Songs.Select(s => s.Name));
            Assert.Equal(Amiga.Value.Songs.SelectMany(s => s.Song.Tracks), back.Songs.SelectMany(s => s.Song.Tracks));
            Assert.Null(DkkAmigaSoundImport.AddToCache("/nowhere", dir.FullName)); // there already: nothing is read

            var s = new DkkAmigaSound(back, 22050);
            float[] l = new float[22050], r = new float[22050];
            s.StartSong(3);
            s.Render(l, r);
            Assert.True(s.SongPlaying && l.Max(Math.Abs) + r.Max(Math.Abs) > 0.02);
            s.Command(7);
            s.Render(l, r);
            Assert.True(s.SongPlaying); // an effect plays over the song
            s.StopSong();
            s.Render(l, r);
            Assert.False(s.Busy);
        }
        finally
        {
            dir.Delete(true);
        }
        Assert.NotNull(DkkAmigaSoundImport.AddToCache("/nowhere", "/nowhere"));
    }
}

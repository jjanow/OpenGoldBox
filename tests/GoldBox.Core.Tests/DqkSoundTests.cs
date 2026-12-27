using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen of Krynn's sound (docs/re/sound.md section 16): the four music drivers against the same drivers under an 8086 emulator
/// (<c>dqk_music_oracle.py</c>, private fixture <c>dqk/program-v1.1/music.json</c>: every port write of every song), the effects' file and
/// the sound words.
/// </summary>
public sealed class DqkSoundTests
{
    private static string? FixturePath()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "music.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class MusicFactAttribute : FactAttribute
    {
        public MusicFactAttribute() => Skip = DqkData.Dir is null ? DqkData.SkipReason
            : FixturePath() is null ? "needs the private fixture tests/fixtures-private/dqk/program-v1.1/music.json" : null;
    }

    private sealed class Imported : IDisposable
    {
        public string Dir { get; } = Directory.CreateTempSubdirectory("goldbox-dqk-sound-").FullName;
        public PorImportReport Report { get; } = new();

        public Imported() => DqkSound.Write(DqkData.Open(), Report, Out);

        public string Out(string rel)
        {
            var path = Path.Combine(Dir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }

        public void Dispose() => Directory.Delete(Dir, recursive: true);
    }

    /// <summary>The oracle's machine: what each port reads.</summary>
    private sealed class Machine : ISoundPorts
    {
        private readonly List<string> _writes = [];
        private byte _port61, _status = 0x80;
        private bool _flip;
        public int Count { get; private set; }

        public void Out(int port, byte value)
        {
            if (port == 0x61)
                _port61 = value;
            _writes.Add($"{port:x}:{value:x}");
            Count++;
        }

        public byte In(int port)
        {
            switch (port)
            {
                case 0x61: return _port61;
                case 0x388: return 0;
                case 0x331:
                    _flip = !_flip;
                    return _flip ? _status : (byte)0;
                default: return 0xFF;
            }
        }

        public string Take()
        {
            var s = string.Join(' ', _writes);
            _writes.Clear();
            return s;
        }
    }

    private static string Hash(string s) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(s)))[..16];

    [MusicFact]
    public void Every_song_on_every_device_writes_what_the_drivers_write()
    {
        using var module = new Imported();
        var runs = JsonDocument.Parse(File.ReadAllText(FixturePath()!)).RootElement.GetProperty("runs").EnumerateArray().ToList();
        Assert.Equal(24, runs.Count);
        var songs = DqkSound.Document(module.Dir)!.Songs;
        var wrong = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(runs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, run =>
        {
            var device = Enum.Parse<AilMusicDevice>(run.GetProperty("device").GetString()!, ignoreCase: true);
            int number = run.GetProperty("song").GetInt32();
            var song = songs[number];
            var ports = new Machine();
            var music = new AilMusic(DqkSound.Music(module.Dir, device)!, ports);
            void Same<T>(string what, T expected, T got)
            {
                if (!EqualityComparer<T>.Default.Equals(expected, got))
                    wrong.Add($"{device} song {number}: {what} {got}, not {expected} {music.Failed}");
            }
            Same("rate", run.GetProperty("rate").GetInt32(), music.TickHz);
            Same("plays", true, music.Play(song.File, song.Sequence));
            Same("set-up", run.GetProperty("set").GetString(), Hash(Hash40(ports.Take())));
            var hashes = run.GetProperty("hashes").EnumerateArray().Select(h => h.GetString()!).ToList();
            int ticks = run.GetProperty("ticks").GetInt32(), before = ports.Count, done = 0;
            var lines = new List<string>();
            for (int block = 0; block < hashes.Count; block++)
            {
                lines.Clear();
                for (; lines.Count < 25 && done < ticks; done++)
                {
                    if (!music.Playing)
                        break;
                    music.Tick();
                    lines.Add(ports.Take());
                }
                if (Hash(string.Join('\n', lines)) != hashes[block])
                {
                    wrong.Add($"{device} song {number}: ticks {block * 25}-{block * 25 + 24} differ {music.Failed}");
                    return;
                }
            }
            Same("writes", run.GetProperty("writes").GetInt32(), ports.Count - before);
            Same("ended", run.GetProperty("ended").GetBoolean(), !music.Playing);
            music.Stop();
            Same("stop", run.GetProperty("stop").GetString(), ports.Take());
            var driver = DqkSound.Music(module.Dir, device)!.Driver.Length;
            Same("memory", run.GetProperty("memory").GetString(),
                Convert.ToHexStringLower(SHA1.HashData(music.Cpu.Memory.AsSpan(AilMusic.DriverAddress, driver)))[..16]);
        });
        Assert.True(wrong.IsEmpty, string.Join("\n", wrong.Order()));

        static string Hash40(string s) => s;
    }

    [DqkFact]
    public void The_player_renders_a_song_changes_it_and_goes_silent()
    {
        using var module = new Imported();
        foreach (var device in (AilMusicDevice[])[AilMusicDevice.Speaker, AilMusicDevice.Tandy, AilMusicDevice.AdLib])
        {
            var player = new AilMusicPlayer(DqkSound.Music(module.Dir, device)!, device);
            float Loud(int seconds)
            {
                var buffer = new float[44100 * seconds];
                player.Render(buffer);
                return buffer.Max() - buffer.Min();
            }
            Assert.True(player.Play(0, 0), $"{device}");
            Assert.True(Loud(4) > 0.01f, $"{device} is silent");
            Assert.True(player.Play(1, 2), $"{device}: another file while the first plays");
            Assert.True(player.Playing);
            Assert.True(Loud(4) > 0.01f, $"{device} is silent after the change");
            Assert.False(player.Play(0, 5)); // file 1 has one sequence
            Assert.Null(player.Failed);
            player.Stop();
            Assert.False(player.Playing);
        }
    }

    [DqkFact]
    public void The_import_keeps_the_games_files_and_finds_the_song_tables()
    {
        using var module = new Imported();
        Assert.Empty(module.Report.Notes);
        Assert.True(module.Report.Sound);
        var d = DqkSound.Document(module.Dir)!;
        Assert.Equal(4, d.Devices.Count);
        Assert.Equal([(0, 0), (1, 0), (1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (2, 0)], d.Songs.Select(s => (s.File, s.Sequence)));
        Assert.Equal(Enumerable.Range(32, 8), d.Songs.Select(s => s.Word));
        var files = DqkData.Open();
        foreach (var path in d.Devices.SelectMany(v => new[] { v.Driver, v.Instruments }.Concat(v.Files)).Append(d.Effects).Append(d.SpeakerEffects).OfType<string>())
            Assert.Equal(files.Read(Path.GetFileName(path)), File.ReadAllBytes(Path.Combine(module.Dir, path)));
    }

    [DqkFact]
    public void The_effects_decode_to_sounds_that_end_at_rest()
    {
        using var module = new Imported();
        var effects = DqkSound.Effects(module.Dir);
        Assert.Equal(Enumerable.Range(DqkSoundUnit.FirstEffect, DqkSoundUnit.Effects), effects.Keys.Order());
        Assert.All(effects, e =>
        {
            Assert.Contains(e.Value.Rate, new[] { 5555, 7407, 11111 });
            Assert.True(e.Value.Samples.Length > 100);
            Assert.InRange(e.Value.Samples[^1], 100, 156);
        });
    }

    [Fact]
    public void Adpcm_steps_grow_and_fall_and_clamp()
    {
        Assert.Empty(VocEffects.Adpcm4([]));
        Assert.Equal([128], VocEffects.Adpcm4([128]));
        // 7 at step 0: +7, then step 1: +7*2+1; then 0 at step 2: +2, step 1; 0 at step 1: +1.
        Assert.Equal([128, 135, 150, 152, 153], VocEffects.Adpcm4([128, 0x77, 0x00]));
        Assert.Equal([250, 255, 255], VocEffects.Adpcm4([250, 0x77]));
        Assert.Equal([3, 0, 0], VocEffects.Adpcm4([3, 0xFF]));
        Assert.Empty(VocEffects.Read([1, 2, 3]));
    }

    private sealed class Output : IDqkSoundOutput
    {
        public List<string> Log { get; } = [];
        public bool Silent { get; init; }
        public bool SpeakerMusic { get; init; }
        public bool SharedDevice { get; init; }
        public bool StartSong(int song, int volume) { Log.Add($"song {song} {volume}"); return true; }
        public void StopSong() => Log.Add("stop");
        public void MusicVolume(int percent) => Log.Add($"volume {percent}");
        public void WaitForEffect() => Log.Add("wait effect");
        public void WaitForSong() => Log.Add("wait song");
        public void PlayEffect(int effect) => Log.Add($"effect {effect}");
    }

    private static string Sent(Output output, params int[] words)
    {
        var unit = new DqkSoundUnit(output);
        foreach (int w in words)
            unit.Play(w);
        return string.Join(", ", output.Log);
    }

    [Fact]
    public void The_sound_words_drive_music_and_effects_as_the_program_does()
    {
        Assert.Equal("song 0 100, effect 0, wait effect, effect 10, stop, wait effect, song 7 100", Sent(new Output(), 32, 3, 13, 39));
        Assert.Equal("song 0 100, stop, effect 0", Sent(new Output { SharedDevice = true }, 32, 3));
        Assert.Equal("song 0 100, volume 0, volume 100", Sent(new Output(), 32, 41, 40));
        Assert.Equal("song 1 0", Sent(new Output(), 41, 33));
        Assert.Equal("song 0 100, volume 0, stop", Sent(new Output { SpeakerMusic = true }, 32, 41, 33));
        Assert.Equal("effect 1", Sent(new Output(), 0, 3, 1, 4));
        Assert.Equal("song 2 100, wait song", Sent(new Output(), 34, 2, 2));
        Assert.Equal("song 2 100, effect 6, stop, wait effect", Sent(new Output(), 34, 9, 255));
        Assert.Equal("", Sent(new Output { Silent = true }, 3, 32));
        Assert.Equal("", Sent(new Output(), 16, 31, 42, 200));
        var output = new Output { SharedDevice = true };
        var unit = new DqkSoundUnit(output);
        foreach (int ground in (int[])[0, 3, 6])
            unit.Play(DqkSoundUnit.Step, ground);
        Assert.Equal("effect 8, effect 11, effect 12", string.Join(", ", output.Log));
        // The six words absent from the dragon fight, checked at the original driver's request.
        foreach (var (word, marker) in ((int, int)[])[(3, 0), (5, 2), (10, 7), (12, 9), (14, 11), (15, 12)])
            Assert.Equal($"effect {marker}", Sent(new Output(), word));
    }
}

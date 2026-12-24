using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Sound;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;

namespace GoldBox.Client.Tests;

/// <summary>Dark Queen's way out for sounds (docs/re/sound.md section 16) and her titles and ending (docs/re/dqk-art.md section 5).</summary>
public sealed class DqkClientSoundTests(Xunit.Abstractions.ITestOutputHelper log)
{
    private static string Module() => TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;

    [DqkFact]
    public void Songs_and_effects_reach_the_device()
    {
        var sent = new List<string>();
        var sound = new DqkClientSound(null, Module(), ClientSoundDevice.AdLib) { Sent = sent.Add };
        sound.Play(32);
        Assert.Contains(sent, s => s.StartsWith("song ") && s.EndsWith("AdLib"));
        sent.Clear();
        sound.Play(255);
        Assert.Contains("stop", sent);
        sent.Clear();
        sound.Play(9);
        Assert.Contains(sent, s => s.StartsWith("effect "));
    }

    [DqkFact]
    public void Without_a_device_nothing_plays()
    {
        var sent = new List<string>();
        var sound = new DqkClientSound(null, Module()) { Sent = sent.Add };
        sound.Play(32);
        sound.Play(9);
        Assert.DoesNotContain(sent, s => s.StartsWith("song ") || s.StartsWith("effect "));
    }

    /// <summary>Pools' numbers and Amiga words on the hooks become her words; a step (0x10236) is 14 where the script's cell 0x3A is 3
    /// and 15 where it is 6. An effect is its word less 3.</summary>
    [DqkFact]
    public void Every_word_of_the_fight_and_the_step_reaches_its_effect()
    {
        var sent = new List<string>();
        int ground = 0;
        var sound = new DqkClientSound(null, Module(), ClientSoundDevice.AdLib) { Sent = sent.Add, Ground = () => ground };
        var hooks = new GoldBox.Data.Pod.PodHooks();
        sound.Attach(hooks);
        string Of(Action play)
        {
            sent.Clear();
            play();
            return string.Join(", ", sent);
        }
        Assert.Equal("effect 0", Of(() => hooks.Sound!(false, PodSoundWords.Cast)));
        Assert.Equal("effect 7", Of(() => hooks.Sound!(false, PodSoundWords.Thrown)));
        Assert.Equal("effect 9", Of(() => hooks.Sound!(false, PodSoundWords.Burst)));
        Assert.Equal("effect 2", Of(() => hooks.EffectOrAmiga!(6, 5)));
        foreach (var (cell, effect) in ((int, int)[])[(0, 8), (3, 11), (6, 12), (1, 8)])
        {
            ground = cell;
            Assert.Equal($"effect {effect}", Of(() => hooks.Sound!(false, PodSoundWords.Step)));
        }
    }

    /// <summary>Every sound setting a player can choose plays all eight songs: the word reaches a driver and its first ten seconds are
    /// heard on the chip. The Roland's form of the songs is run but has no synthesizer and no setting.</summary>
    [DqkFact]
    public void All_eight_songs_sound_on_every_device()
    {
        string module = Module();
        var songs = DqkSound.Document(module)!.Songs;
        Assert.Equal(DqkSoundUnit.Songs, songs.Count);
        foreach (var device in Enum.GetValues<ClientSoundDevice>())
        {
            var sent = new List<string>();
            var sound = new DqkClientSound(null, module, device) { Sent = sent.Add };
            foreach (var song in songs)
            {
                sent.Clear();
                sound.Play(song.Word);
                Assert.Contains($"song {song.Word - DqkSoundUnit.FirstSong} {ClientAudio.DqkMusicDevice(device)}", sent);
            }
        }
        // The devices that share a driver and a chip share the sound.
        var chips = new[] { ClientSoundDevice.Speaker, ClientSoundDevice.Tandy, ClientSoundDevice.TandyEarly, ClientSoundDevice.AdLib };
        var heard = new System.Collections.Concurrent.ConcurrentDictionary<(ClientSoundDevice Device, int Word), double>();
        Parallel.ForEach(chips.SelectMany(d => songs.Select(s => (d, s))), new() { MaxDegreeOfParallelism = 4 }, x =>
        {
            var driver = ClientAudio.DqkMusicDevice(x.d)!.Value;
            var player = new AilMusicPlayer(DqkSound.Music(module, driver)!, driver, 44100,
                x.d == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496);
            Assert.True(player.Play(x.s.File, x.s.Sequence), $"{x.d} {x.s.Word}");
            var buffer = new float[4410];
            int loud = 0;
            for (int i = 0; i < 100; i++)
            {
                player.Render(buffer);
                loud += buffer.Max() - buffer.Min() > 0.01f ? 1 : 0;
            }
            Assert.Null(player.Failed);
            heard[(x.d, x.s.Word)] = loud / 100.0;
        });
        foreach (var d in chips)
            log.WriteLine($"{d}: {string.Join(" ", songs.Select(s => $"{s.Word}={heard[(d, s.Word)]:P0}"))}");
        Assert.All(heard, h => Assert.True(h.Value > 0.5, $"{h.Key}: heard in {h.Value:P0} of ten seconds"));
    }

    [Theory]
    [InlineData(ClientSoundDevice.Speaker, AilMusicDevice.Speaker)]
    [InlineData(ClientSoundDevice.TandyEarly, AilMusicDevice.Tandy)]
    [InlineData(ClientSoundDevice.AdLib, AilMusicDevice.AdLib)]
    public void Each_sound_setting_has_its_music_driver(ClientSoundDevice device, AilMusicDevice driver) =>
        Assert.Equal(driver, ClientAudio.DqkMusicDevice(device));

    [DqkFact]
    public void The_titles_are_eight_screens_and_any_key_ends_them()
    {
        var module = (GameModule)GameModule.OpenContent(Module());
        var film = new DqkTitleMovie(module, null, () => { });
        var seen = new HashSet<string>();
        for (int i = 0; i < DqkTitleMovie.Screens; i++, film.Advance(DqkTitleMovie.Length))
        {
            Assert.False(film.Done);
            seen.Add(Hash(film));
        }
        Assert.True(film.Done);
        Assert.Equal(DqkTitleMovie.Screens, seen.Count);
        var other = new DqkTitleMovie(module, null, () => { });
        other.Key();
        Assert.True(other.Done);
    }

    [DqkFact]
    public void The_ending_draws_every_step_and_no_key_ends_it()
    {
        var film = DqkEndingMovie.Open((GameModule)GameModule.OpenContent(Module()), null, () => { }, null)!;
        var seen = new HashSet<string>();
        film.Key();
        foreach (var step in DqkEndingMovie.Steps)
        {
            Assert.False(film.Done);
            seen.Add(Hash(film));
            film.Advance(step.Units * DqkEndingMovie.Unit);
        }
        Assert.True(film.Done);
        Assert.True(seen.Count > 30, $"{seen.Count} different pictures");
    }

    private static string Hash(IMovie film)
    {
        var f = new IndexedFrame(320, 200);
        film.Draw(f);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f.Pixels));
    }
}

using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Sound;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;

namespace GoldBox.Client.Tests;

/// <summary>Dark Queen's way out for sounds (docs/re/sound.md section 16) and her titles and ending (docs/re/dqk-art.md section 5).</summary>
public sealed class DqkClientSoundTests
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

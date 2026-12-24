using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Gtsf;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's sound (docs/re/sound.md section 17): the effects' numbers and rates, the title song, the module's copy.</summary>
public class GtsfSoundTests
{
    private sealed class Log(bool silent = false) : IGtsfSoundOutput
    {
        public List<string> Calls { get; } = [];
        public bool Silent => silent;
        public void StartSong(int song) => Calls.Add($"song {song}");
        public void StopSong() => Calls.Add("stop");
        public void PlaySample(int block) => Calls.Add($"{block}");
    }

    [Fact]
    public void Cues_play_the_programs_blocks()
    {
        var log = new Log();
        var unit = new GtsfSoundUnit(log);
        foreach (var cue in Enum.GetValues<SoundCue>())
            unit.Cue(cue);
        // cast 2, damage 9, effect 4, body 5, missile out 9, hit 7, lightning 8, miss 9, step 10, fireball 11, missile in 12
        Assert.Equal(["2", "9", "4", "5", "9", "7", "8", "9", "10", "11", "12"], log.Calls);
    }

    [Fact]
    public void Silent_plays_nothing()
    {
        var log = new Log(true);
        var unit = new GtsfSoundUnit(log);
        unit.Cue(SoundCue.Step);
        unit.PlaySong(1);
        Assert.Empty(log.Calls);
    }

    [GtsfFact]
    public void The_module_has_the_song_and_every_sample_with_its_rate()
    {
        var game = GtsfData.Open();
        var dir = TestImportCache.Import("gtsf-module", game.Root, importer: (g, o) => GtsfImporter.Import(g, o)).Dir;
        Assert.NotNull(GtsfSound.Song(dir, GtsfSoundUnit.TitleSong));
        Assert.Null(GtsfSound.Song(dir, 2));
        var rates = Enumerable.Range(0, 14).Select(b => GtsfSound.Sample(dir, b) is { } s && s.Samples.Length > 100 ? s.Rate : 0);
        Assert.Equal([0, 0, 4000, 0, 7075, 9000, 0, 8200, 8000, 8101, 8107, 7546, 7075, 0], rates);
    }
}

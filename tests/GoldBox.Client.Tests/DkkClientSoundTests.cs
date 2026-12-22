using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Sound;

namespace GoldBox.Client.Tests;

/// <summary>Death Knights of Krynn's way out for sounds (<see cref="DkkClientSound"/>, docs/re/sound.md section 15).</summary>
public class DkkClientSoundTests
{
    private static (DkkClientSound Sound, List<string> Sent) On(ClientSoundDevice? device)
    {
        var sent = new List<string>();
        return (new DkkClientSound(null, testDevice: device) { Sent = sent.Add }, sent);
    }

    [Fact]
    public void The_title_song_plays_on_until_an_effect_ends_it()
    {
        var (sound, sent) = On(ClientSoundDevice.AdLib);
        ITitleSound title = sound;
        Assert.True(title.StartTitle());
        title.StopTitle();
        Assert.Equal(["effect 255", "load 1", "start"], sent);
        sent.Clear();
        sound.Cue(SoundCue.Step);
        sound.Cue(SoundCue.Damage, 19); // this program's message plays the miss
        Assert.Equal(["stop", "install", "effect 10", "effect 9"], sent);
    }

    [Fact]
    public void The_amiga_device_plays_its_programs_words()
    {
        var (sound, sent) = On(ClientSoundDevice.Amiga);
        ISoundSink sink = sound;
        sound.StartTitle();
        sound.StopTitle();
        sink.Cue(SoundCue.Step, 18);       // Champions' heavy step: one step here
        sink.Cue(SoundCue.MissileIn, null); // a missile leaves: silent
        sink.Cue(SoundCue.Damage, 19);
        sink.Cue(SoundCue.Damage, 3);
        sink.Cue(SoundCue.Body, null);      // no word for that size in Champions: always one here
        sink.AmigaWord(CokAmigaSound.TurnWord); // no such word here
        sink.Cue(SoundCue.Impact);
        sound.Script(5);
        Assert.Equal(["amiga 129", "amiga 254", "amiga 253", "amiga 10", "amiga 11", "amiga 2", "amiga 5", "amiga 7", "amiga 10"], sent);
    }

    [Fact]
    public void Without_a_device_nothing_is_sent()
    {
        var (sound, sent) = On(null);
        Assert.False(sound.StartTitle());
        sound.Cue(SoundCue.Step);
        sound.Script(0x82);
        Assert.Empty(sent);
    }

    /// <summary>The script's SOUND reaches the output through the player the VM calls.</summary>
    [Fact]
    public void The_scripts_sound_reaches_the_output_through_the_player()
    {
        var (sound, sent) = On(ClientSoundDevice.Speaker);
        IEclHost player = new ClientPlayer(new ScriptRunner(), () => new EclMemory()) { Sound = sound };
        player.Sound(true, 3);
        player.Sound(false, 2);
        player.Sound(false, 7);
        Assert.Equal(["effect 255", "load 3", "start", "stop", "install", "effect 9"], sent);
    }
}

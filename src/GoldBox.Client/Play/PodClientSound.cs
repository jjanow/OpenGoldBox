using GoldBox.Client.Audio;
using GoldBox.Core.Sound;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The Client's <see cref="IPodSoundOutput"/> (docs/re/sound.md section 11, wired s176): the song images from the module
/// (<see cref="PodMusic.FromModule"/>) on <see cref="ClientAudio.StartPodSong"/>, the effects
/// (<see cref="PodMusic.EffectFromModule"/>) on <see cref="ClientAudio.PlayPodEffect"/>. DigPak counts as resident when
/// the sound setting is not silent. The sound mode DS:92A8's mapping from POOL4.CFG is not read (sound set-up: presentation, not chased: s193): the unit starts in
/// mode 3 (one of the two Ctrl-S can turn back on), or 5 when silent.
/// On the Amiga device with PoD Amiga's sound in the module (<see cref="ClientAudio.PodAmiga"/>) the same calls go to
/// the Amiga program's dispatcher as its words (docs/re/sound.md section 12): a song started as track song − 1, a
/// stop as word 255, an effect as its sample (the Amiga program does not wait for the previous sample).
/// </summary>
public sealed class PodClientSound(ClientAudio? audio, string moduleDir) : IPodSoundOutput
{
    private SotsbMusicImage? _song;
    private int _block;

    public void LoadSong(int block)
    {
        _block = block;
        _song = PodMusic.FromModule(moduleDir, block);
    }

    public void MusicCall(int function)
    {
        if (audio is null)
            return;
        if (audio.PodAmiga)
        {
            if (function == 1)
                audio.PodAmigaCommand(ClientAudio.PodAmigaSongWord(_block));
            else if (function == 3)
                audio.PodAmigaCommand(255); // h0:3efdc: the track stopped (every word but 2 stops it first)
            return;
        }
        if (function == 1)
            audio.StartPodSong(_song);
        else if (function == 3)
            audio.StopPodSong();
    }

    public bool DigPakPresent => audio?.PodDevice is not null;

    /// <summary>PoD Amiga's sound selected: the Amiga program's own words where it differs from DOS (s215).</summary>
    public bool AmigaWords => audio is { PodAmiga: true };

    public void AmigaWord(int word) => audio?.PodAmigaCommand(word);

    /// <summary>PoD root:6c90: waits while the previous effect plays (DigPak 689h), then plays ZOUNDS block <paramref name="block"/>.</summary>
    public void PlaySample(int block)
    {
        if (audio is { PodAmiga: true })
        {
            audio.PodAmigaCommand(ClientAudio.PodAmigaEffectWord(block + 1));
            return;
        }
        if (audio is null || PodMusic.EffectFromModule(moduleDir, block + 1) is not { } e)
            return;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (audio.PodEffectPlaying && DateTime.UtcNow < until)
            Thread.Sleep(5);
        audio.PlayPodEffect(e);
    }

    /// <summary>The sound unit on this output, in mode 3 (sound on) or 5 (silent) (our setting stands in: presentation, s193).</summary>
    public PodSoundUnit Unit() => new(this) { Mode = audio?.PodDevice is null ? (byte)5 : (byte)3 };
}

using GoldBox.Client.Audio;
using GoldBox.Core.Sound;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The Client's <see cref="IPodSoundOutput"/> (docs/re/sound.md section 11, wired s176): the song images from the module
/// (<see cref="PodMusic.FromModule"/>) on <see cref="ClientAudio.StartPodSong"/>, the effects
/// (<see cref="PodMusic.EffectFromModule"/>) on <see cref="ClientAudio.PlayPodEffect"/>. DigPak counts as resident when
/// the sound setting is not silent. The sound mode DS:92A8's mapping from POOL4.CFG is not read [?]: the unit starts in
/// mode 3 (one of the two Ctrl-S can turn back on), or 5 when silent.
/// </summary>
public sealed class PodClientSound(ClientAudio? audio, string moduleDir) : IPodSoundOutput
{
    private SotsbMusicImage? _song;

    public void LoadSong(int block) => _song = PodMusic.FromModule(moduleDir, block);

    public void MusicCall(int function)
    {
        if (audio is null)
            return;
        if (function == 1)
            audio.StartPodSong(_song);
        else if (function == 3)
            audio.StopPodSong();
    }

    public bool DigPakPresent => audio?.PodDevice is not null;

    /// <summary>PoD root:6c90: waits while the previous effect plays (DigPak 689h), then plays ZOUNDS block <paramref name="block"/>.</summary>
    public void PlaySample(int block)
    {
        if (audio is null || PodMusic.EffectFromModule(moduleDir, block + 1) is not { } e)
            return;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (audio.PodEffectPlaying && DateTime.UtcNow < until)
            Thread.Sleep(5);
        audio.PlayPodEffect(e);
    }

    /// <summary>The sound unit on this output, in mode 3 (sound on) or 5 (silent) [?].</summary>
    public PodSoundUnit Unit() => new(this) { Mode = audio?.PodDevice is null ? (byte)5 : (byte)3 };
}

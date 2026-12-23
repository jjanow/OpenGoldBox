using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// The Dark Queen of Krynn's sound in the Client (docs/re/sound.md section 16.3): the songs on her own drivers
/// (<see cref="AilMusicPlayer"/>), the digitized effects at their own rates, on the output and setting of Pools of Darkness's
/// (<see cref="OpenPod"/>).
/// </summary>
public sealed partial class ClientAudio
{
    private AilMusicPlayer? _dqkSong;
    private float[] _dqkSide = new float[Chunk];

    /// <summary>The music driver for a sound setting: the PC speaker's and the Tandy's for theirs, the AdLib's for every other device
    /// (the Roland's has no synthesizer here); null when silent.</summary>
    public static AilMusicDevice? DqkMusicDevice(ClientSoundDevice? device) => device switch
    {
        null => null,
        ClientSoundDevice.Speaker => AilMusicDevice.Speaker,
        ClientSoundDevice.Tandy or ClientSoundDevice.TandyEarly => AilMusicDevice.Tandy,
        _ => AilMusicDevice.AdLib,
    };

    /// <summary>A song that has been started, in the place of the one before.</summary>
    public void PlayDqkSong(AilMusicPlayer song)
    {
        lock (_lock)
            _dqkSong = _podDevice is null ? null : song;
        Log("dqk song");
    }

    public void StopDqkSong()
    {
        lock (_lock)
        {
            _dqkSong?.Stop();
            _dqkSong = null;
        }
    }

    public void DqkSongVolume(int percent)
    {
        lock (_lock)
            _dqkSong?.Volume(percent);
    }

    public bool DqkSongPlaying
    {
        get
        {
            lock (_lock)
                return _dqkSong?.Playing == true;
        }
    }

    public void PlayDqkEffect(DigitizedEffect effect)
    {
        PlayDigitized(effect.ToFloat(), effect.Rate);
        Log("dqk effect");
    }

    /// <summary>Adds the song to the two sides; called under the lock.</summary>
    private void RenderDqkSong(Span<float> left, Span<float> right)
    {
        if (_dqkSong is not { } song)
            return;
        if (!song.Playing)
        {
            _dqkSong = null;
            return;
        }
        if (_dqkSide.Length < left.Length)
            _dqkSide = new float[left.Length];
        var side = _dqkSide.AsSpan(0, left.Length);
        song.Render(side);
        for (int i = 0; i < side.Length; i++)
        {
            left[i] += side[i];
            right[i] += side[i];
        }
    }
}

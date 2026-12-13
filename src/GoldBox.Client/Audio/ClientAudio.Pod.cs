using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// Pools of Darkness's sound in the Client (docs/re/sound.md section 11, wired s176): the songs through SotSB's title-music
/// driver (<see cref="SotsbMusicPlayer"/> on PoD's images, functions 0 / 1 / 3 = load / start / stop) on the setting's
/// DOS device, and the digitized effects (ZOUNDS.DAX at <see cref="PodEffect.Rate"/> Hz, played clean: rule (b), no
/// DigPak card emulation). PoD has no PoR-style effect table, so the output opens without one (<see cref="OpenPod"/>) and
/// keeps its own device (the setting's; the shared <c>_device</c> stays null without that table).
/// </summary>
public sealed partial class ClientAudio
{
    private ClientSoundDevice? _podDevice;
    private SotsbMusicPlayer? _podSong;
    private float[]? _podEffect;
    private double _podEffectAt;
    private float[] _podLeft = new float[Chunk], _podRight = new float[Chunk];

    /// <summary>The audio output for PoD (no PoR sound table), or null when audio is unavailable.</summary>
    public static ClientAudio? OpenPod(ClientSoundDevice? device)
    {
        Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstance? output = null;
        try
        {
            output = new Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstance(SampleRate, Microsoft.Xna.Framework.Audio.AudioChannels.Stereo);
            var a = new ClientAudio(null, device, null, output, Environment.CurrentManagedThreadId);
            a.SetPodDevice(device);
            return a;
        }
        catch (Exception e) when (e is Microsoft.Xna.Framework.Audio.NoAudioHardwareException or InvalidOperationException
                                       or TypeInitializationException or DllNotFoundException)
        {
            output?.Dispose();
            Console.Error.WriteLine($"sound off: no audio output ({e.Message})");
            return null;
        }
    }

    /// <summary>The sound setting for PoD (null = silent: no song, no effect).</summary>
    public void SetPodDevice(ClientSoundDevice? device)
    {
        lock (_lock)
        {
            _podDevice = device;
            if (device is null)
            {
                _podSong = null;
                _podEffect = null;
            }
        }
    }

    /// <summary>The PoD sound setting now.</summary>
    public ClientSoundDevice? PodDevice
    {
        get
        {
            lock (_lock)
                return _podDevice;
        }
    }

    /// <summary>A PoD song started from its beginning (driver functions 0 and 1) on the setting's device; false when none plays.</summary>
    public bool StartPodSong(SotsbMusicImage? image)
    {
        lock (_lock)
        {
            _podSong = null;
            if (image is null || TitleMusicDevice(_podDevice) is not { } dev)
                return false;
            if (!image.Has(dev))
                dev = SotsbMusicDevice.Speaker;
            var chip = _podDevice == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496;
            var p = new SotsbMusicPlayer(image, dev, SampleRate, chip);
            p.Start();
            _podSong = p;
            Log($"pod song on {dev}");
            return true;
        }
    }

    /// <summary>The PoD song stopped (driver function 3).</summary>
    public void StopPodSong()
    {
        lock (_lock)
        {
            _podSong?.Stop();
            _podSong = null;
        }
    }

    /// <summary>A PoD effect started (DigPlay); the previous one is replaced.</summary>
    public void PlayPodEffect(PodEffect effect)
    {
        lock (_lock)
        {
            if (_podDevice is null)
                return;
            _podEffect = effect.ToFloat();
            _podEffectAt = 0;
        }
    }

    /// <summary>An effect is still playing (DigPak's function 689h).</summary>
    public bool PodEffectPlaying
    {
        get
        {
            lock (_lock)
                return _podEffect is not null;
        }
    }

    /// <summary>Adds the PoD song and effect to the two sides; called under the lock.</summary>
    private void RenderPod(Span<float> left, Span<float> right)
    {
        if (_podDevice is null)
            return;
        if (_podSong is { } s)
        {
            if (_podLeft.Length < left.Length)
            {
                _podLeft = new float[left.Length];
                _podRight = new float[left.Length];
            }
            var l = _podLeft.AsSpan(0, left.Length);
            var r = _podRight.AsSpan(0, left.Length);
            l.Clear();
            r.Clear();
            s.Render(l, r);
            for (int i = 0; i < l.Length; i++)
            {
                left[i] += l[i];
                right[i] += r[i];
            }
        }
        if (_podEffect is { } e)
        {
            const double step = (double)PodEffect.Rate / SampleRate;
            for (int i = 0; i < left.Length; i++)
            {
                int k = (int)_podEffectAt;
                if (k >= e.Length)
                {
                    _podEffect = null;
                    break;
                }
                left[i] += e[k];
                right[i] += e[k];
                _podEffectAt += step;
            }
        }
    }
}

using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// Pools of Darkness's sound in the Client (docs/re/sound.md section 11, wired s176): the songs through SotSB's title-music
/// driver (<see cref="SotsbMusicPlayer"/> on PoD's images, functions 0 / 1 / 3 = load / start / stop) on the setting's
/// DOS device, and the digitized effects (ZOUNDS.DAX at <see cref="PodEffect.Rate"/> Hz, played clean: rule (b), no
/// DigPak card emulation). PoD has no PoR-style effect table, so the output opens without one (<see cref="OpenPod"/>) and
/// keeps its own device (the setting's; the shared <c>_device</c> stays null without that table).
/// With PoD Amiga v1.0's sound in the module (docs/re/sound.md section 12) the Amiga device plays it through SotSB's
/// dispatcher (<see cref="SotsbAmigaSound"/>, PoD's <c>h0:2faf0</c>: words 0–21): the song and effect calls the
/// program's sound unit makes go to it as the Amiga program's words (<see cref="PodAmigaSongWord"/>,
/// <see cref="PodAmigaEffectWord"/>); without it, or on any other device, the DOS sound above.
/// </summary>
public sealed partial class ClientAudio
{
    private ClientSoundDevice? _podDevice;
    private SotsbMusicPlayer? _podSong;
    private float[]? _podEffect;
    private double _podEffectAt;
    private int _podEffectRate = PodEffect.Rate;
    private float[] _podLeft = new float[Chunk], _podRight = new float[Chunk];

    /// <summary>The audio output for PoD (no PoR sound table), or null when audio is unavailable.</summary>
    /// <param name="amiga">PoD Amiga's samples and <c>pod.mx</c> (<c>audio/amiga/pod-sound.json</c>): the Amiga device plays them.</param>
    /// <param name="curse">Gateway Amiga's samples and songs: its dispatcher <c>h0:2b82e</c> is Curse's (sound.md section 17).</param>
    public static ClientAudio? OpenPod(ClientSoundDevice? device, (CotabAmigaSoundImage Samples, SotsbMxImage Music)? amiga = null,
        CotabAmigaSoundImage? curse = null)
    {
        Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstance? output = null;
        try
        {
            IAmigaGameSound? cotab = amiga is { } pa ? new SotsbAmigaSound(pa.Samples, pa.Music, SampleRate)
                : curse is not null ? new CotabAmigaSound(curse, SampleRate) : null;
            output = new Microsoft.Xna.Framework.Audio.DynamicSoundEffectInstance(SampleRate, Microsoft.Xna.Framework.Audio.AudioChannels.Stereo);
            var a = new ClientAudio(null, device, null, output, Environment.CurrentManagedThreadId, cotab);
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
            if (device == ClientSoundDevice.Amiga && _cotab is not null)
            {
                // the Amiga program's players instead of the DOS ones (the shared device plays and renders them)
                _podSong = null;
                _podEffect = null;
            }
            _podDevice = device;
            if (device is null)
            {
                _dqkSong = null;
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

    /// <summary>The Amiga device plays PoD Amiga's sound (the module has it): the unit's calls go to <see cref="PodAmigaCommand"/>.</summary>
    public bool PodAmiga
    {
        get
        {
            lock (_lock)
                return _cotab is not null && _podDevice == ClientSoundDevice.Amiga && _device == ClientSoundDevice.Amiga;
        }
    }

    /// <summary>
    /// PoD Amiga's dispatcher word for MUSIC.DAX song <paramref name="song"/> (1–8): the ECL sound handler
    /// <c>h0:20640</c> pushes (operand &amp; 0x7F) + 13 where DOS plays song operand &amp; 0x7F, so song k is track k − 1
    /// (docs/re/sound.md section 12).
    /// </summary>
    public static int PodAmigaSongWord(int song) => song + 13;

    /// <summary>
    /// PoD Amiga's dispatcher word for DOS effect <paramref name="effect"/> (2–12, ZOUNDS.DAX block effect − 1): the
    /// handler <c>h0:20640</c> pushes operand + 1 for 2 ≤ operand ≤ 14 (<c>h0:2066c</c>: <c>addq.w #1</c>; read s214),
    /// the dispatcher plays sample word − 3. The program's own sample calls are taken to be the DOS words + 1 as well
    /// (SotSB's rule, section 10.1); PoD's 18 call sites not compared one by one (sound: presentation, not chased: s193).
    /// </summary>
    public static int PodAmigaEffectWord(int effect) => effect + 1;

    /// <summary>A word to PoD Amiga's dispatcher (<see cref="CotabCommand"/>: only on the Amiga device with the data).</summary>
    public void PodAmigaCommand(int word) => CotabCommand(word);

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

    /// <summary>Whether the song started last still plays (false when it has ended, was stopped or never started).</summary>
    public bool PodSongPlaying
    {
        get
        {
            lock (_lock)
                return _podSong is { Playing: true };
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
    public void PlayPodEffect(PodEffect effect) => PlayDigitized(effect.ToFloat(), PodEffect.Rate);

    /// <summary>Gateway's effect at its own rate.</summary>
    public void PlaySample(float[] samples, int rate) => PlayDigitized(samples, rate);

    /// <summary>Digitized samples at <paramref name="rate"/> Hz, in the place of the effect before.</summary>
    private void PlayDigitized(float[] samples, int rate)
    {
        lock (_lock)
        {
            if (_podDevice is null)
                return;
            _podEffect = samples;
            _podEffectRate = rate;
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
        RenderDqkSong(left, right);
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
            double step = (double)_podEffectRate / SampleRate;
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

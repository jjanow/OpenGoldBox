using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// Secret of the Silver Blades' title music (docs/re/sound.md section 9.5): the title <c>tpov_0047:0571</c> starts song 0 of
/// <c>SOUND.DAX</c>'s driver (function 0, then 1) unless the sound mode is 5 (none), and its end <c>tpov_0047:006f</c>
/// stops it (function 3). On the speaker setting the speaker part, on the Tandy settings the Tandy parts, on the AdLib
/// setting the AdLib parts on the OPL2; CMS, Innovation and Covox are not ported `[?]`, and the Amiga setting has no
/// SotSB DOS music (the Amiga title plays its own).
/// </summary>
public sealed partial class ClientAudio
{
    private SotsbMusicPlayer? _title;
    private float[] _titleBuffer = new float[Chunk];

    /// <summary>The title music's device for a sound setting, or null when the setting plays none.</summary>
    public static SotsbMusicDevice? TitleMusicDevice(ClientSoundDevice? device) => device switch
    {
        ClientSoundDevice.Speaker => SotsbMusicDevice.Speaker,
        ClientSoundDevice.Tandy or ClientSoundDevice.TandyEarly => SotsbMusicDevice.Tandy,
        ClientSoundDevice.AdLib => SotsbMusicDevice.AdLib,
        _ => null,
    };

    /// <summary>Starts song 0 from <paramref name="image"/> on the setting's device (none: nothing). True when it plays.</summary>
    public bool StartTitleMusic(SotsbMusicImage? image)
    {
        lock (_lock)
        {
            _title = null;
            // The Amiga port's title (h0:21c18) sends word 14: track 0 of SECRET.MX, which the next sound word stops, not
            // the title's end (docs/re/sound.md section 10.1). False: the title's waits keep their own clock.
            if (_device == ClientSoundDevice.Amiga && _cotab is SotsbAmigaSound amiga)
            {
                Log("amiga sotsb 14");
                amiga.Command(14);
                return false;
            }
            if (image is null || TitleMusicDevice(_device) is not { } dev)
                return false;
            if (dev == SotsbMusicDevice.AdLib && image.AdLib is null)
                dev = SotsbMusicDevice.Speaker; // a module imported before the AdLib tables were read
            var chip = _device == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496;
            var p = new SotsbMusicPlayer(image, dev, SampleRate, chip);
            p.Start();
            _title = p;
            Log($"title music on {dev}");
            return true;
        }
    }

    /// <summary>The title's end (function 3): the song stops where it is.</summary>
    public void StopTitleMusic()
    {
        lock (_lock)
        {
            _title?.Stop();
            _title = null;
        }
    }

    /// <summary>Whether the title song is still playing (function 2).</summary>
    public bool TitleMusicPlaying
    {
        get
        {
            lock (_lock)
                return _title?.Playing == true;
        }
    }

    /// <summary>Adds the title song to both sides (the DOS devices are mono); called under the lock.</summary>
    private void RenderTitleMusic(Span<float> left, Span<float> right)
    {
        if (_title is not { } t || _device is null)
            return;
        if (_titleBuffer.Length < left.Length)
            _titleBuffer = new float[left.Length];
        var buf = _titleBuffer.AsSpan(0, left.Length);
        t.Render(buf);
        for (int i = 0; i < buf.Length; i++)
        {
            left[i] += buf[i];
            right[i] += buf[i];
        }
        if (!t.Playing)
            _title = null;
    }
}

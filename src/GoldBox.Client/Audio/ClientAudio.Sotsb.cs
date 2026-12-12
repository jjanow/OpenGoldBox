using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// Secret of the Silver Blades' title music (docs/re/sound.md section 9.5): the title <c>tpov_0047:0571</c> starts song 0 of
/// <c>SOUND.DAX</c>'s driver (function 0, then 1) unless the sound mode is 5 (none), and its end <c>tpov_0047:006f</c>
/// stops it (function 3). On the speaker setting the speaker part, on the Tandy settings the Tandy parts, on the AdLib
/// setting the AdLib parts on the OPL2, on the CMS, Innovation and Covox settings those cards' parts (s170); the Amiga
/// setting has no SotSB DOS music (the Amiga title plays its own). The CMS plays in stereo (s171).
/// </summary>
public sealed partial class ClientAudio
{
    private SotsbMusicPlayer? _title;
    private float[] _titleBuffer = new float[Chunk], _titleRight = new float[Chunk];

    /// <summary>The title music's device for a sound setting, or null when the setting plays none.</summary>
    public static SotsbMusicDevice? TitleMusicDevice(ClientSoundDevice? device) => device switch
    {
        ClientSoundDevice.Speaker => SotsbMusicDevice.Speaker,
        ClientSoundDevice.Tandy or ClientSoundDevice.TandyEarly => SotsbMusicDevice.Tandy,
        ClientSoundDevice.AdLib => SotsbMusicDevice.AdLib,
        ClientSoundDevice.Cms => SotsbMusicDevice.Cms,
        ClientSoundDevice.Innovation => SotsbMusicDevice.Innovation,
        ClientSoundDevice.Covox => SotsbMusicDevice.Covox,
        _ => null,
    };

    /// <summary>Starts song 0 from <paramref name="image"/> on the setting's device (none: nothing). True when it plays.</summary>
    public bool StartTitleMusic(SotsbMusicImage? image)
    {
        lock (_lock)
        {
            _title = null;
            // The Amiga port's title (h0:21c18) sends word 14: track 0 of SECRET.MX, stopped (255) when the title screen
            // is left for the game (h0:176a6; docs/re/sound.md section 10.1, read s173): StopTitleMusic. False: the
            // title's waits keep their own clock.
            if (_device == ClientSoundDevice.Amiga && _cotab is SotsbAmigaSound amiga)
            {
                Log("amiga sotsb 14");
                amiga.Command(14);
                return false;
            }
            if (image is null || TitleMusicDevice(_device) is not { } dev)
                return false;
            if (!image.Has(dev))
                dev = SotsbMusicDevice.Speaker; // a module imported before the card's tables were read (s169 / s170)
            var chip = _device == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496;
            var p = new SotsbMusicPlayer(image, dev, SampleRate, chip);
            p.Start();
            _title = p;
            Log($"title music on {dev}");
            return true;
        }
    }

    /// <summary>The title's end (function 3): the song stops where it is. On the Amiga port, word 255 as the title screen
    /// is left for the game (h0:176a6; after the demo h0:17746): track 0 stops.</summary>
    public void StopTitleMusic()
    {
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga && _cotab is SotsbAmigaSound amiga)
            {
                Log("amiga sotsb 255");
                amiga.Command(255);
            }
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

    /// <summary>Adds the title song to the two sides (the CMS in stereo as the driver places its channels, the other
    /// DOS devices mono, the same on both sides); called under the lock.</summary>
    private void RenderTitleMusic(Span<float> left, Span<float> right)
    {
        if (_title is not { } t || _device is null)
            return;
        if (_titleBuffer.Length < left.Length)
        {
            _titleBuffer = new float[left.Length];
            _titleRight = new float[left.Length];
        }
        var l = _titleBuffer.AsSpan(0, left.Length);
        var r = _titleRight.AsSpan(0, left.Length);
        t.Render(l, r);
        for (int i = 0; i < l.Length; i++)
        {
            left[i] += l[i];
            right[i] += r[i];
        }
        if (!t.Playing)
            _title = null;
    }
}

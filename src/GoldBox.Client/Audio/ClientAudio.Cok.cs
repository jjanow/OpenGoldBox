using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>
/// Champions of Krynn's title song (docs/re/sound.md section 13): the title <c>tpov_003b:0641</c> plays it through the
/// MIDI.DAX driver of the set-up's device. The sound setting picks the driver: speaker, Tandy, AdLib and CMS as named;
/// Innovation and Covox, which CoK does not know, the speaker's. The Roland has no setting (nothing here plays an MT-32).
/// </summary>
public sealed partial class ClientAudio
{
    private CokMusicPlayer? _cokSong;

    /// <summary>The MIDI.DAX driver for a sound setting, or null when the setting plays none.</summary>
    public static CokMusicDevice? CokSongDevice(ClientSoundDevice? device) => device switch
    {
        ClientSoundDevice.Speaker or ClientSoundDevice.Innovation or ClientSoundDevice.Covox => CokMusicDevice.Speaker,
        ClientSoundDevice.Tandy or ClientSoundDevice.TandyEarly => CokMusicDevice.Tandy,
        ClientSoundDevice.AdLib => CokMusicDevice.AdLib,
        ClientSoundDevice.Cms => CokMusicDevice.Cms,
        _ => null,
    };

    /// <summary>Starts the song (<paramref name="number"/>: SOUND.DAX's block). True when it plays.</summary>
    public bool StartCokSong(CokMusicImage? image, int number)
    {
        lock (_lock)
        {
            _cokSong = null;
            if (_device == ClientSoundDevice.Amiga)
            {
                Log($"amiga cok song {number}");
                _cotab?.StartSong(number);
                return _cotab is not null;
            }
            if (image is null || CokSongDevice(_device) is not { } dev)
                return false;
            if (!image.Has(dev))
                dev = CokMusicDevice.Speaker;
            if (!image.Has(dev))
                return false;
            var p = new CokMusicPlayer(image, dev, SampleRate,
                _device == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496);
            p.Start();
            _cokSong = p;
            Log($"cok song {number} on {dev}");
            return true;
        }
    }

    /// <summary>The title's end: the song stops where it is.</summary>
    public void StopCokSong()
    {
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga)
            {
                Log("amiga cok song stopped");
                _cotab?.StopSong();
            }
            if (_cokSong is not null)
                Log("cok song stopped");
            _cokSong = null;
        }
    }

    public bool CokSongPlaying
    {
        get
        {
            lock (_lock)
                return _cokSong?.Playing == true;
        }
    }

    private void RenderCokSong(Span<float> left, Span<float> right)
    {
        if (_cokSong is not { } song || _device is null)
            return;
        if (_titleBuffer.Length < left.Length)
        {
            _titleBuffer = new float[left.Length];
            _titleRight = new float[left.Length];
        }
        var l = _titleBuffer.AsSpan(0, left.Length);
        var r = _titleRight.AsSpan(0, left.Length);
        song.Render(l, r);
        for (int i = 0; i < l.Length; i++)
        {
            left[i] += l[i];
            right[i] += r[i];
        }
        if (!song.Playing)
            _cokSong = null;
    }
}

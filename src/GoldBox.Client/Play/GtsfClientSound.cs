using GoldBox.Client.Audio;
using GoldBox.Core.Sound;
using GoldBox.Data.Module.Gtsf;

namespace GoldBox.Client.Play;

/// <summary>
/// Gateway's sound in the Client (docs/re/sound.md section 17): <see cref="GtsfSoundUnit"/> on the outputs of Pools of
/// Darkness's, the song through the music driver on the setting's device, the samples played clean on every device. On the Amiga
/// device, with the Amiga program's sounds in the module, every call goes to its dispatcher <c>h0:2b82e</c> as Curse's words.
/// </summary>
public sealed class GtsfClientSound : ISoundSink, ITitleSound, IGtsfSoundOutput
{
    private readonly ClientAudio? _audio;
    private readonly string _module;
    private readonly GtsfSoundUnit _unit;
    private readonly Dictionary<int, (float[] Samples, int Rate)?> _samples = [];
    private readonly bool _always; // [Test seam] plays without an output

    /// <summary>The Amiga program's word for the title song (<c>h0:1ed66</c>).</summary>
    public const int AmigaTitleWord = 13;
    private const int AmigaStopWord = 255;

    private readonly Action<int>? _amigaSeam;

    /// <summary>Where the Amiga's words go now, or null when the DOS sounds play.</summary>
    private Action<int>? Amiga => _amigaSeam ?? (_audio?.PodAmiga == true ? _audio.CotabCommand : null);

    /// <summary>Sends <paramref name="word"/> to the Amiga's dispatcher; false when the DOS sounds play.</summary>
    private bool ToAmiga(int? word)
    {
        if (Amiga is not { } send)
            return false;
        if (word is { } w)
            send(w);
        return true;
    }

    public GtsfClientSound(ClientAudio? audio, string moduleDir, bool withoutOutput = false, Action<int>? amigaSeam = null)
    {
        _audio = audio;
        _module = moduleDir;
        _always = withoutOutput;
        _amigaSeam = amigaSeam;
        _unit = new GtsfSoundUnit(this);
    }

    /// <summary>Sees every call, as "song N", "stop" or "sample N" (tests).</summary>
    internal Action<string>? Sent { get; set; }

    public bool StartTitle()
    {
        if (ToAmiga(AmigaTitleWord))
            return true;
        _unit.PlaySong(GtsfSoundUnit.TitleSong);
        return !((IGtsfSoundOutput)this).Silent;
    }

    /// <summary>Whether a song still sounds (the title's last picture waits for its end).</summary>
    public bool SongPlaying => _audio is { } a && (a.PodSongPlaying || a.CotabSongPlaying);

    public void StopTitle()
    {
        if (!ToAmiga(AmigaStopWord))
            _unit.StopSong();
    }

    /// <summary>The script's CALL $B200: a song from 0x80 (<paramref name="music"/>), else an effect.</summary>
    public void Script(bool music, byte number)
    {
        if (ToAmiga(music ? AmigaTitleWord : number))
            return;
        if (music)
            _unit.PlaySong(number);
        else
            _unit.Effect(number);
    }

    public void Cue(SoundCue cue)
    {
        if (!ToAmiga(CotabAmigaSound.Word(cue)))
            _unit.Cue(cue);
    }

    public void EmptyResident(SoundCue cue) => Cue(cue);
    public void BeginResident() { }
    public void EndResident() { }

    bool IGtsfSoundOutput.Silent => !_always && _audio?.PodDevice is null;

    void IGtsfSoundOutput.StartSong(int song)
    {
        Sent?.Invoke($"song {song}");
        _audio?.StartPodSong(GtsfSound.Song(_module, song));
    }

    void IGtsfSoundOutput.StopSong()
    {
        Sent?.Invoke("stop");
        _audio?.StopPodSong();
    }

    void IGtsfSoundOutput.PlaySample(int block)
    {
        Sent?.Invoke($"sample {block}");
        if (_audio is null)
            return;
        (float[] Samples, int Rate)? sample;
        lock (_samples)
            if (!_samples.TryGetValue(block, out sample))
                _samples[block] = sample = GtsfSound.Sample(_module, block);
        if (sample is not { } s)
            return;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (_audio.PodEffectPlaying && DateTime.UtcNow < until)
            Thread.Sleep(5);
        _audio.PlaySample(s.Samples, s.Rate);
    }
}

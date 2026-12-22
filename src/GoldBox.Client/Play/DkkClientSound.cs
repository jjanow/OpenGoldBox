using GoldBox.Client.Audio;
using GoldBox.Core.Sound;

namespace GoldBox.Client.Play;

/// <summary>A sound front end with a title song of its own (Champions, Death Knights): the title's start and end.</summary>
public interface ITitleSound
{
    /// <summary>The title begins; true when its song plays.</summary>
    bool StartTitle();

    /// <summary>The title ends.</summary>
    void StopTitle();
}

/// <summary>
/// Death Knights of Krynn's sound in the Client (docs/re/sound.md section 15). The DOS devices follow the program's sound unit
/// (<see cref="DkkSoundUnit"/>): the engine's cues as its effect numbers on the speaker / Tandy driver, the songs of MUSIC.DAX
/// (title, script) on Pools of Darkness's music driver, one ending the other. The Amiga device plays the Amiga program's
/// words (<see cref="DkkAmigaSound"/>), song and effects together. The fight code passes Champions' Amiga words where that
/// program looks further than the DOS cue; <see cref="Cue(SoundCue, int?)"/> turns them into this game's.
/// </summary>
public sealed class DkkClientSound : ISoundSink, ITitleSound, IDkkSoundOutput
{
    private readonly ClientAudio? _audio;
    private readonly Func<int, SotsbMusicImage?>? _songs;
    private readonly DkkSoundUnit _unit;
    private readonly object _lock = new(); // the title runs on the UI thread, the game on its own
    private SotsbMusicImage? _song;

    public DkkClientSound(ClientAudio? audio, Func<int, SotsbMusicImage?>? songs = null, ClientSoundDevice? testDevice = null)
    {
        _audio = audio;
        _songs = songs;
        _testDevice = testDevice;
        _unit = new DkkSoundUnit(this);
        if (!OnAmiga)
            _unit.StartUp();
    }

    // [Test seam] Stands in for the output's device.
    private readonly ClientSoundDevice? _testDevice;

    /// <summary>Sees every call to the drivers, as "load N", "start", "stop", "install", "effect N" or "amiga W" (tests).</summary>
    internal Action<string>? Sent { get; set; }

    private ClientSoundDevice? Device => _audio is null ? _testDevice : _audio.Device;

    private bool OnAmiga => Device == ClientSoundDevice.Amiga;

    /// <summary>The song's state on the DOS devices.</summary>
    public DkkSoundUnit Unit => _unit;

    // The title tpov_002c:0542 plays song 1 and does not stop it: it goes on until an effect or another song. The Amiga
    // program (h9:ade, h9:c10) stops it at the title's end.
    public bool StartTitle()
    {
        PlaySong(DkkSoundUnit.TitleSong);
        return Device is not null;
    }

    public void StopTitle()
    {
        if (!OnAmiga)
            return;
        Word(254);
        Word(253);
    }

    /// <summary>Song 1-7 from its beginning.</summary>
    public void PlaySong(int song)
    {
        if (OnAmiga)
            Word(0x80 + song);
        else
            lock (_lock)
                _unit.PlaySong(song);
    }

    /// <summary>The script's SOUND (opcode 2C) with its operand: from 0x80 a song, else a sound.</summary>
    public void Script(byte value)
    {
        if (OnAmiga)
        {
            if (DkkAmigaSound.ScriptWord(value) is { } word)
                Word(word);
        }
        else
            lock (_lock)
                _unit.Script(value);
    }

    public void Cue(SoundCue cue)
    {
        if (OnAmiga)
        {
            if (DkkAmigaSound.Word(cue) is { } word)
                Word(word);
        }
        else
            lock (_lock)
                _unit.PlayEffect(DkkSoundUnit.Number(cue));
    }

    /// <summary>
    /// A site that names Champions' Amiga word. The damage cue there is the fight message with its flag clear: here the miss on
    /// DOS, and on the Amiga word 2 where Champions' is 3 (the same condition), else 11. A missile leaving (null) is silent on
    /// this game's Amiga too. Every other cue plays its own word: the steps and the downed have one for all sizes
    /// (<c>h103:b40</c>, h51), also where Champions has none.
    /// </summary>
    public void Cue(SoundCue cue, int? amigaWord)
    {
        if (cue == SoundCue.Damage)
        {
            if (OnAmiga)
                Word(DkkAmigaSound.MessageWord(amigaWord == 3));
            else
                Cue(DkkSoundUnit.MessageCue);
        }
        else if (!OnAmiga || amigaWord is not null || cue == SoundCue.Body)
            Cue(cue);
    }

    public void EmptyResident(SoundCue cue) => Cue(cue);

    // The unit has no auto-stop, COMBAT no brackets around its units (docs/re/sound.md section 15), and the Amiga program no
    // word for a creature turned or gated in (ISoundSink.AmigaWord).
    public void BeginResident() { }
    public void EndResident() { }

    private void Word(int word)
    {
        Sent?.Invoke($"amiga {word}");
        _audio?.CotabCommand(word);
    }

    bool IDkkSoundOutput.Silent => Device is null;

    void IDkkSoundOutput.LoadSong(int song)
    {
        Sent?.Invoke($"load {song}");
        _song = _songs?.Invoke(song);
    }

    void IDkkSoundOutput.StartSong()
    {
        Sent?.Invoke("start");
        _audio?.StartDkkSong(_song);
    }

    void IDkkSoundOutput.StopSong()
    {
        Sent?.Invoke("stop");
        _audio?.StopPodSong();
    }

    void IDkkSoundOutput.InstallEffects()
    {
        Sent?.Invoke("install");
        _audio?.OverlayLoadEnd();
    }

    // The driver player's command numbers are Champions': 0 the silence and 1 the gate, the other way round here.
    void IDkkSoundOutput.Effect(int number)
    {
        Sent?.Invoke($"effect {number}");
        _audio?.Cue(number switch
        {
            255 => SoundCue.Stop,
            0 => SoundCue.GateOn,
            1 => SoundCue.GateOff,
            _ => (SoundCue)(number + 1),
        });
    }
}

using GoldBox.Client.Audio;
using GoldBox.Core.Sound;

namespace GoldBox.Client.Play;

/// <summary>
/// Champions of Krynn's sound in the Client (docs/re/sound.md section 13.7): the one place all of CoK's sound calls go
/// through, as the command numbers its sound unit <c>root:7EA0</c> takes (<see cref="Number"/>: 0 silence, 1 gate on, 2..12
/// a tune, 255 stop) and as song starts (the title song, <see cref="StartTitle"/>). The engine's cues
/// (<see cref="ISoundSink"/>) name the program's cue words DS:1E46..1E64, whose values are those numbers.
/// <list type="bullet">
/// <item>DOS devices: the effects on CoK's speaker / Tandy driver (Curse's sound unit: no wait, no auto-stop), the song on
/// the MIDI.DAX driver of the setting's device (<see cref="CokMusicPlayer"/>).</item>
/// <item>The Amiga device: the <see cref="IAmigaGameSound"/> given to <see cref="ClientAudio.Open"/> as
/// <c>cokAmiga</c>. An effect reaches it as <see cref="IAmigaGameSound.CueWord"/> and then
/// <see cref="IAmigaGameSound.Command"/>, the song as <see cref="IAmigaGameSound.StartSong"/> /
/// <see cref="IAmigaGameSound.StopSong"/>.</item>
/// </list>
/// Without an audio output, or with a module that has no sound files, every call does nothing.
/// </summary>
public sealed class CokClientSound(ClientAudio? audio, Func<CokMusicImage?>? song = null) : ISoundSink, ITitleSound
{
    /// <summary>The title's song: SOUND.DAX block 1 (<c>tpov_003b:0671</c>).</summary>
    public const int TitleSong = 1;

    /// <summary>The sounds are held while the title runs (DS:5780: <c>root:7EA0</c> returns at once).</summary>
    public bool InTitle { get; private set; }

    /// <summary>Sees every command number that is sent (tests, the log).</summary>
    public Action<int>? Sent { get; set; }

    /// <summary>Sees every Amiga word sent in place of a cue or on its own (tests).</summary>
    public Action<int>? SentWord { get; set; }

    /// <summary>[Test seam] Stands in for the output's device.</summary>
    internal bool? AmigaDevice { get; init; }

    /// <summary>The Amiga device plays now (Ctrl-S and the SOUND setting change it).</summary>
    private bool OnAmiga => AmigaDevice ?? audio?.Device == ClientSoundDevice.Amiga;

    /// <summary>The command number of a cue: the value of its cue word (DS:1E46 + 2 × the cue's index).</summary>
    public static int Number(SoundCue cue) => cue == SoundCue.Stop ? 255 : (int)cue - 1;

    /// <summary>The cue of a command number, or null for one <c>root:7EA0</c> plays nothing for (13, 14) or refuses.</summary>
    public static SoundCue? CueOf(int number) => number switch
    {
        255 => SoundCue.Stop,
        >= 0 and <= 12 => (SoundCue)(number + 1),
        _ => null,
    };

    /// <summary><c>root:7EA0</c>(<paramref name="number"/>).</summary>
    public void Command(int number)
    {
        if (InTitle || CueOf(number) is not { } cue)
            return;
        Sent?.Invoke(number);
        audio?.Cue(cue);
    }

    /// <summary>The title <c>tpov_003b:0641</c>: DS:5780 = 1, the song started unless sound is off. True when it plays.</summary>
    public bool StartTitle()
    {
        InTitle = true;
        return audio?.StartCokSong(song?.Invoke(), TitleSong) == true;
    }

    /// <summary>The title's end <c>tpov_003b:006d</c>: the song stopped, DS:5780 = 0.</summary>
    public void StopTitle()
    {
        audio?.StopCokSong();
        InTitle = false;
    }

    public void Cue(SoundCue cue) => Command(Number(cue));

    /// <summary>The Amiga device plays the word its program sends at this site (null: nothing), the DOS devices the cue.</summary>
    public void Cue(SoundCue cue, int? amigaWord)
    {
        if (!OnAmiga)
            Cue(cue);
        else if (!InTitle && amigaWord is { } word)
            AmigaWord(word);
    }

    // CoK's unit has no auto-stop brackets (Curse's: section 6.2); the Amiga device ignores them.
    public void BeginResident() { }
    public void EndResident() { }

    public void EmptyResident(SoundCue cue)
    {
        if (InTitle || CueOf(Number(cue)) is null)
            return;
        Sent?.Invoke(Number(cue));
        audio?.EmptyResident(cue);
    }

    // The unit-load brackets of COMBAT (tpov_003e:191c, section 13.5).
    public void OverlayLoadBegin() => audio?.OverlayLoadBegin();
    public void OverlayLoadEnd() => audio?.OverlayLoadEnd();

    /// <summary>A word of the Amiga program's own, where DOS has no call; only the Amiga device plays it.</summary>
    public void AmigaWord(int word)
    {
        if (!OnAmiga)
            return;
        SentWord?.Invoke(word);
        audio?.AmigaWord(word);
    }
}

namespace GoldBox.Core.Sound;

/// <summary>
/// Death Knights of Krynn Amiga v1.0's sound (docs/re/sound.md section 15): Champions' player (<see cref="CokAmigaPlayer"/>;
/// the interrupt player hunk 99 is Champions' hunk 94 byte for byte) under this program's sound words <c>h50:18c2</c>:
/// 2-12 the effects, by the DOS program's effect numbers, 16-22 the songs 1-7, a word above 0x80 song word - 0x80, 0 off,
/// 1 on, 252 on or off in turn, 253 / 254 load and forget, 255 stop. Not thread-safe.
/// </summary>
public sealed class DkkAmigaSound(CokAmigaSoundImage image, int sampleRate) : IAmigaGameSound
{
    /// <summary>The names <c>h50:16b0</c> gives sound words 2-22 (table <c>h50:1876</c>); it leaves the last name for 13-15,
    /// which no call sends: "".</summary>
    public static IReadOnlyList<string> WordNames { get; } =
    [
        "", "", "cast", "swish", "spell", "dead", "whisl", "hit", "light", "swish", "pad", "fireb", "arrow", "", "", "",
        "krynn.smu", "action.smu", "undead.smu", "horror.smu", "lordsoth.smu", "sorrow.smu", "victory.smu",
    ];

    /// <summary>The word of song 1 (the title's, <c>h9:ade</c>).</summary>
    public const int FirstSongWord = 16;

    private readonly CokAmigaSound _sound = new(image, sampleRate);

    /// <summary>The script's SOUND (<c>h15:1f24</c>) sends its value as it is, 5 as 10; null: a value no script may send to
    /// the player (0 and 252-255 would switch or stop the sound, 13-22 are the songs' own words). The scripts send only 2, 4, 5 and 130-135.</summary>
    public static int? ScriptWord(byte value) => value switch
    {
        5 => 10,
        >= 1 and <= 12 or > 0x80 and <= 0x80 + DkkSoundUnit.SongCount => value,
        _ => null,
    };

    /// <summary>
    /// The word where the DOS program plays the engine's cue: the same number.
    /// </summary>
    public static int? Word(SoundCue cue) =>
        cue is SoundCue.GateOff or SoundCue.GateOn or SoundCue.Title ? null : DkkSoundUnit.Number(cue);

    /// <summary>A fight message with its flag clear (<c>h18:2ad4</c>): 11, or 2 while effect 0x42 or 0x55 is being added or
    /// spell 0x33 cast.</summary>
    public static int MessageWord(bool special) => special ? 2 : 11;

    public int? CueWord(SoundCue cue) => Word(cue);

    public void Command(int word) => _sound.Command(PlayerWord(word, _sound.SoundOn));

    /// <summary>What this program's dispatcher <c>h50:18c2</c> adds to Champions': 252 switches the sound off or on (off
    /// without the stop of word 0), a word above 0x80 is a song (word - 0x71).</summary>
    internal static int PlayerWord(int word, bool soundOn) => word switch
    {
        252 => soundOn ? CokAmigaPlayer.Mute : 1,
        > 0x80 and < 252 => word - (0x80 + 1 - FirstSongWord),
        _ => word,
    };

    public void StartSong(int song) => Command(0x80 + song);

    /// <summary>The title's end (<c>h9:c10</c>, <c>:c1a</c>): words 254 and 253.</summary>
    public void StopSong() => _sound.StopSong();

    public double WaitSeconds(int word) => 0;
    public bool Waiting(int word) => false;
    public bool SongPlaying => _sound.SongPlaying;
    public bool Busy => _sound.Busy;
    public void StopAll() => _sound.StopAll();
    public void Render(Span<float> left, Span<float> right) => _sound.Render(left, right);
}

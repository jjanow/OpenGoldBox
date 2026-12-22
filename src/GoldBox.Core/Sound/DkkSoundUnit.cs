namespace GoldBox.Core.Sound;

/// <summary>What <see cref="DkkSoundUnit"/> drives: the music driver (MUSIC.DAX block 0) and the speaker / Tandy effect
/// driver (segment 070D), as the program calls them.</summary>
public interface IDkkSoundOutput
{
    /// <summary>The sound is off: the sound mode DS:987E = 5.</summary>
    bool Silent { get; }

    /// <summary><c>root:5f5a</c> and the driver's function 0 (<c>root:6fdf</c>): MUSIC.DAX block <paramref name="song"/>.</summary>
    void LoadSong(int song);

    /// <summary>The driver's function 1: the loaded song from its beginning.</summary>
    void StartSong();

    /// <summary>The driver's function 3.</summary>
    void StopSong();

    /// <summary><c>root:7179</c>: the effect driver's timer in, tune 0 on the speaker then the Tandy.</summary>
    void InstallEffects();

    /// <summary><c>root:70d0</c>: 0 gate open, 1 silence, 2-14 tune number - 1, 255 silence and the timer out.</summary>
    void Effect(int number);
}

/// <summary>
/// Death Knights of Krynn DOS v1.10's sound unit (docs/re/sound.md section 15): Pools of Darkness's music driver and
/// Champions' effect driver take turns at the timer, so a song ends when an effect plays and an effect when a song starts.
/// Checked call for call against the program by <c>tools/scripts/dkk_sound_oracle.py</c> (DkkSoundTests).
/// </summary>
public sealed class DkkSoundUnit(IDkkSoundOutput output)
{
    /// <summary>The title's song (<c>tpov_002c:0542</c>). The title's end leaves it playing.</summary>
    public const int TitleSong = 1;

    /// <summary>MUSIC.DAX's songs, blocks 1-7.</summary>
    public const int SongCount = 7;

    /// <summary>DS:9896: 0 neither driver, 1 the effect driver's timer is in, 2 a song is loaded (also after its end).</summary>
    public byte State { get; private set; }

    /// <summary>DS:98A0: the song loaded last.</summary>
    public byte Song { get; private set; } = 0xFF;

    /// <summary>The program's start-up <c>root:0212</c> (<c>root:5de7</c>): a song out, the effect driver in.</summary>
    public void StartUp()
    {
        StopSong();
        Install();
    }

    /// <summary><c>root:5dfd</c>: the song from its beginning, also when it is the one playing.</summary>
    public void PlaySong(int song)
    {
        if (output.Silent)
            return;
        if (State == 1)
            Command(255);
        if (Song != song)
            StopSong();
        if (State == 0)
        {
            Song = (byte)song;
            output.LoadSong(Song);
            State = 2;
        }
        output.StartSong();
    }

    /// <summary><c>root:5dc0</c>: a song is stopped, the effect driver put in when it is not, then the effect.</summary>
    public void PlayEffect(int number)
    {
        StopSong();
        if (State == 0)
            Install();
        Command(number);
    }

    /// <summary><c>root:70a2</c>, also <c>root:5e64</c> and Ctrl-S.</summary>
    public void StopSong()
    {
        if (State != 2)
            return;
        State = 0;
        output.StopSong();
    }

    /// <summary>The script's SOUND (opcode 2C, <c>tpov_002f:2878</c>): from 0x80 song value - 0x80; 1-6 the effect of the
    /// table DS:0002; anything else nothing.</summary>
    public void Script(byte value)
    {
        if (value >= 0x80)
            PlaySong(value & 0x7F);
        else if (ScriptEffect(value) is { } effect)
            PlayEffect(effect);
    }

    /// <summary>The bytes DS:0002-0007: a script's sound 1-6 as an effect number; null outside them.</summary>
    public static int? ScriptEffect(int value) => value switch
    {
        1 => 12,
        2 => 9,
        3 => 4,
        4 => 7,
        5 => 10,
        6 => 11,
        _ => null,
    };

    /// <summary>
    /// The effect number of an engine cue: the cue words DS:42FE hold 255, 0, 1, 2 ... in <see cref="SoundCue"/>'s order. No
    /// call of this program uses the damage word (DS:4306): see <see cref="MessageCue"/>.
    /// </summary>
    public static int Number(SoundCue cue) => cue == SoundCue.Stop ? 255 : (int)cue - 1;

    /// <summary>What a fight message with its flag clear plays (<c>tpov_00cf:2546</c>, DS:4312), Champions' damage message.</summary>
    public const SoundCue MessageCue = SoundCue.Miss;

    private void Install()
    {
        if (output.Silent)
            return; // root:7182: DS:9896 stays 0
        State = 1;
        output.InstallEffects();
    }

    /// <summary><c>root:70d0</c>, the effect driver's command alone.</summary>
    internal void Command(int number)
    {
        if (output.Silent || number is not (>= 0 and <= 14 or 255))
            return;
        if (number == 255)
        {
            if (State != 1)
                return;
            State = 0;
        }
        output.Effect(number);
    }
}

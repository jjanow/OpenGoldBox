namespace GoldBox.Core.Sound;

/// <summary>What <see cref="DqkSoundUnit"/> drives: the music driver and the digitized effects.</summary>
public interface IDqkSoundOutput
{
    /// <summary>The set-up's "no sound" (DS:ACD8 = 6).</summary>
    bool Silent { get; }

    /// <summary>The music is the speaker driver's (DS:1EFF = 3): with the music off it is stopped, not turned down.</summary>
    bool SpeakerMusic { get; }

    /// <summary>One sample machine for music and effects: no Sound Blaster (DS:1F01 = 1), so an effect ends the song.</summary>
    bool SharedDevice { get; }

    /// <summary>Song <paramref name="song"/> (0-7) from its beginning at <paramref name="volume"/> percent; false when it does not play.</summary>
    bool StartSong(int song, int volume);

    void StopSong();
    void MusicVolume(int percent);

    /// <summary>Waits until the effect before has ended.</summary>
    void WaitForEffect();

    /// <summary>Waits until the song has ended.</summary>
    void WaitForSong();

    /// <summary>Effect <paramref name="effect"/> (0-12: marker of SFXDQ.VOC, entry of SOUNDS.GLB).</summary>
    void PlayEffect(int effect);
}

/// <summary>
/// The Dark Queen of Krynn's sound words (DOS v1.1, docs/re/sound.md section 16): the dispatcher 0x10236 and the unit 0xFEA6 behind
/// it (addresses of the flat program, dqk-ecl.md). The script's SOUND passes its operand as the word. 0 and 1 switch the sound off and
/// on, 2 waits for the song's end, 3-15 are effects, 32-39 songs, 40 and 41 the music on and off, 255 silence.
/// </summary>
public sealed class DqkSoundUnit(IDqkSoundOutput output)
{
    /// <summary>The program's own words, by the routine that sends each.</summary>
    public const int Cast = 3, Damage = 4, Effect = 5, Downed = 6, Hit = 8, Bolt = 9, Miss = 10, Step = 11, Fireball = 12, Missile = 13,
        StepWater = 14, StepOther = 15, TitleSong = 32, EndSong = 39, MusicOn = 40, MusicOff = 41, Silence = 255;

    public const int FirstEffect = 3, Effects = 13, FirstSong = 32, Songs = 8;

    /// <summary>The cell that picks the step's sound (0x1025C): 3 is word 14, 6 word 15.</summary>
    public const int StepCell = 0x003A;

    private bool _song, _effect;

    /// <summary>The sound is on (0x161B7).</summary>
    public bool On { get; private set; } = true;

    /// <summary>The effects are on (DS:24AF).</summary>
    public bool EffectsOn { get; private set; } = true;

    /// <summary>The music is on (DS:24B0).</summary>
    public bool Music { get; private set; } = true;

    /// <summary>The dispatcher 0x10236; <paramref name="ground"/> is the cell <see cref="StepCell"/>.</summary>
    public void Play(int word, int ground = 0)
    {
        if (word == Step)
            word = ground switch { 3 => StepWater, 6 => StepOther, _ => word };
        switch (word)
        {
            case 0 when On:
            case 1 when !On:
                On = !On;
                EffectsOn = On;
                break;
            case 2 or MusicOn or MusicOff or Silence:
                Unit(word);
                break;
            case >= FirstEffect and < FirstEffect + Effects or >= FirstSong and < FirstSong + Songs when !output.Silent:
                Unit(word);
                break;
        }
    }

    /// <summary>The key that turns the music off and on (0x104A2).</summary>
    public void ToggleMusic() => Unit(Music ? MusicOff : MusicOn);

    private void Unit(int word)
    {
        switch (word)
        {
            case 2:
                if (_song)
                    output.WaitForSong();
                _song = false;
                break;
            case MusicOff:
                Music = false;
                if (!_song)
                    break;
                output.MusicVolume(0);
                if (output.SpeakerMusic)
                    StopSong();
                break;
            case MusicOn:
                Music = true;
                if (_song)
                    output.MusicVolume(100);
                break;
            case Silence:
                StopSong();
                EndEffect();
                break;
            case < FirstSong:
                PlayEffect(word - FirstEffect);
                break;
            default:
                StopSong();
                EndEffect();
                if (Music || !output.SpeakerMusic)
                    _song = output.StartSong(word - FirstSong, Music ? 100 : 0);
                break;
        }
    }

    private void PlayEffect(int effect)
    {
        if (output.SharedDevice)
        {
            StopSong();
            if (On) // the sample player asks for itself (0x18FDF)
                output.PlayEffect(effect);
            return;
        }
        if (!EffectsOn)
            return;
        EndEffect();
        output.PlayEffect(effect);
        _effect = true;
    }

    private void StopSong()
    {
        if (_song)
            output.StopSong();
        _song = false;
    }

    private void EndEffect()
    {
        if (_effect)
            output.WaitForEffect();
        _effect = false;
    }
}

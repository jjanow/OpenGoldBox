namespace GoldBox.Core.Sound;

/// <summary>What Gateway's sound unit asks of the machine: the music driver (MUSIC.DAX block 0) and DigPak (INT 66h).</summary>
public interface IGtsfSoundOutput
{
    /// <summary>The sound is off: the sound mode DS:6B4A = 3.</summary>
    bool Silent { get; }

    /// <summary><c>tpov_0160:0027</c>: MUSIC.DAX block <paramref name="song"/> loaded and started from its beginning.</summary>
    void StartSong(int song);

    /// <summary><c>tpov_0160:01a9</c>.</summary>
    void StopSong();

    /// <summary>ZOUNDS.DAX block <paramref name="block"/> after the effect playing now (the program waits for it).</summary>
    void PlaySample(int block);
}

/// <summary>
/// Gateway to the Savage Frontier DOS v1.2's sound (docs/re/sound.md section 17): effects <c>tpov_017b:0000</c>, digitized
/// samples through DigPak, and one song <c>tpov_0160:0027</c>. The two go side by side: an effect does not end the song.
/// </summary>
public sealed class GtsfSoundUnit(IGtsfSoundOutput output)
{
    /// <summary>The title's song (<c>tpov_003d</c>), the only one.</summary>
    public const int TitleSong = 1;

    /// <summary>Effect <paramref name="number"/> as the program plays it: 3 and 6 have no sample of their own and play 9's; null
    /// outside 2-12 (255, 0 and 1, the old driver's stop and gate, do nothing).</summary>
    public static int? Block(int number) => number switch
    {
        3 or 6 => 9,
        >= 2 and <= 12 => number,
        _ => null,
    };

    /// <summary>An engine cue's number: Curse's numbers, unchanged (255, 0, 1, 2 ... in <see cref="SoundCue"/>'s order).</summary>
    public static int Number(SoundCue cue) => cue == SoundCue.Stop ? 255 : (int)cue - 1;

    public void Cue(SoundCue cue) => Effect(Number(cue));

    public void Effect(int number)
    {
        if (!output.Silent && Block(number) is { } block)
            output.PlaySample(block);
    }

    public void PlaySong(int song)
    {
        if (!output.Silent)
            output.StartSong(song);
    }

    public void StopSong() => output.StopSong();
}

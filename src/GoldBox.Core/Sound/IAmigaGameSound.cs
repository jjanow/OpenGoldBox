namespace GoldBox.Core.Sound;

/// <summary>
/// An Amiga port's own sound dispatcher, by its program's sound words (Curse's <see cref="CotabAmigaSound"/>, docs/re/sound.md
/// section 8; SotSB's <see cref="SotsbAmigaSound"/>, section 10): what the Client's Amiga device plays for the DOS cues and the
/// Amiga-only calls. Not thread-safe.
/// </summary>
public interface IAmigaGameSound
{
    /// <summary>The dispatcher on <paramref name="word"/>.</summary>
    void Command(int word);

    /// <summary>The word the Amiga program sends where the DOS program sends <paramref name="cue"/>; null: none.</summary>
    int? CueWord(SoundCue cue);

    /// <summary>How long at most the program waits after <paramref name="word"/> (0: it does not wait).</summary>
    double WaitSeconds(int word);

    /// <summary>The wait after <paramref name="word"/> still holds.</summary>
    bool Waiting(int word);

    /// <summary>
    /// The title song started (<paramref name="song"/>: the DOS program's song number, 1 for Champions of Krynn's only one,
    /// docs/re/sound.md section 13.7). A device whose title song is one of its words does nothing here.
    /// </summary>
    void StartSong(int song) { }

    /// <summary>The song of <see cref="StartSong"/> stopped (the title left).</summary>
    void StopSong() { }

    /// <summary>Everything stopped (leaving the Amiga device).</summary>
    void StopAll();

    /// <summary>Adds the output to the buffers.</summary>
    void Render(Span<float> left, Span<float> right);
}

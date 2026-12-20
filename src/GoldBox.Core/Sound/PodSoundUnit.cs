namespace GoldBox.Core.Sound;

/// <summary>
/// What Pools of Darkness's sound unit (GAME.EXE root segments 05A0, 06B9, 06C9; docs/re/sound.md section 11.3) asks of
/// the machine: the music driver (MUSIC.DAX block 0, played by <see cref="SotsbMusicDriver"/> with
/// <see cref="PodMusicCode"/>) and DigPak (<c>SND.COM</c>, INT 66h) for the digitized effects. A front end implements it.
/// </summary>
/// <remarks>
/// The glue the output stands for:
/// PoD root:5acc (start-up: MUSIC.DAX block 0, the driver, read into a paragraph-aligned buffer; the module's
/// <c>audio/dos/music/driver0.com</c>, read by <c>PodMusic.MusicFrom</c>);
/// PoD root:6b6e (the buffer's GetMem) and PoD root:5c00 (the old song's buffer freed);
/// PoD root:6b90 (the far call into the driver at segment:0100h);
/// PoD root:6d8f (the DigPak check's far wrapper of root:6d97);
/// PoD root:6c88, PoD root:6d5c, PoD root:6d61 (empty routines of the unit).
/// </remarks>
public interface IPodSoundOutput
{
    /// <summary>PoD root:5b8f then root:6baf: MUSIC.DAX block <paramref name="block"/> read into the song buffer and the
    /// driver's function 0 called with it (the init; the old song's buffer freed, root:5c00).</summary>
    void LoadSong(int block);

    /// <summary>PoD root:6c46 (function 1, song 0 of the buffer, from the start) or root:6c66 (function 3, stop).</summary>
    void MusicCall(int function);

    /// <summary>PoD root:6d97: DigPak is resident (the INT 66h handler is preceded by "KERN"). Without it no effect
    /// plays (START.BAT loads <c>SND.COM</c> only when the set-up chose a digitized-sound device).</summary>
    bool DigPakPresent { get; }

    /// <summary>
    /// PoD root:6c90: waits while DigPak plays (INT 66h function 689h, root:6d85), then DigPlay (688h, root:6d66) of
    /// ZOUNDS.DAX block <paramref name="block"/> at <see cref="PodEffect.Rate"/> Hz (<see cref="PodEffect.Samples"/>).
    /// </summary>
    void PlaySample(int block);

    /// <summary>The device plays PoD Amiga's own sound words (h0:2faf0; docs/re/sound.md section 12): the Amiga program's
    /// sound sites are followed where they differ from DOS's (s215).</summary>
    bool AmigaWords => false;

    /// <summary>PoD Amiga h0:2faf0 with word <paramref name="word"/> (3–13 sample word − 3, 14–21 track word − 14, 255 the
    /// track stopped; every word but 2 stops the track first, h0:3efdc).</summary>
    void AmigaWord(int word) { }
}

/// <summary>
/// PoD's sound unit (GAME.EXE root): the song and effect calls of the program with their state, as the program keeps
/// it. Sound words: ECL PARLEY 2Ch (<c>tpov_0040:24cd</c>) v ≥ 80h plays song v &amp; 7Fh (<see cref="PlaySong"/>), 2 ≤
/// v ≤ 14 effect v (<see cref="PlayEffect"/>); the program's own calls pass words of the table DS:3DE8 (word k = k − 1,
/// the first 255): docs/re/sound.md section 11.3.
/// </summary>
public sealed class PodSoundUnit(IPodSoundOutput output)
{
    /// <summary>The sound mode, PoD DS:92A8 (5 = off: no music; the effects still play when DigPak is resident).</summary>
    public byte Mode { get; set; }

    /// <summary>PoD DS:92A9: the mode before Ctrl-S turned the sound off.</summary>
    public byte SavedMode { get; private set; }

    /// <summary>PoD DS:92C0: 0 no song loaded, 2 a song loaded and started (it stays 2 when the song has ended: the
    /// program never asks the driver's function 2). 1 is tested but never set by the program (dead value).</summary>
    public byte MusicState { get; private set; }

    /// <summary>PoD DS:92CA: the song (MUSIC.DAX block) loaded.</summary>
    public byte Song { get; private set; }

    /// <summary>
    /// PoD root:5a31 (PoD music, ECL PARLEY v ≥ 80h, the title's song 1 <c>tpov_003d:00fc</c>): unless the mode is 5,
    /// a different song loaded is stopped (function 3) and the new one loaded (block <paramref name="song"/>, function
    /// 0); then function 1 starts it from the beginning: the same song asked again starts over.
    /// </summary>
    public void PlaySong(int song)
    {
        if (Mode == 5)
            return;
        // root:5a3d: state 1 would stop an effect with word DS:3DE8 (255: root:6c90 plays only 2..12, so nothing)
        if (Song != (song & 0xFF) && MusicState == 2)
            StopMusic();
        if (MusicState == 0)
        {
            Song = (byte)song;
            output.LoadSong(Song);   // root:5b8f
            MusicState = 2;          // root:6baf
        }
        output.MusicCall(1);         // root:6c46(0)
    }

    /// <summary>PoD root:6c66: a loaded song stopped (function 3) and the state cleared.</summary>
    public void StopMusic()
    {
        if (MusicState != 2)
            return;
        MusicState = 0;
        output.MusicCall(3);
    }

    /// <summary>
    /// PoD root:5a00 (ECL PARLEY 2 ≤ v ≤ 14, combat hits, spells, doors): any song is stopped, then the effect plays
    /// (root:6c90: effects 2..12 only, ZOUNDS.DAX block effect − 1, and only with DigPak resident; 13 and 14 just stop
    /// the music). The mode is not looked at: with the sound off (Ctrl-S, mode 5) the effects still play.
    /// </summary>
    public void PlayEffect(int effect)
    {
        StopMusic();
        // PoD Amiga's ECL handler (h0:20640, h0:2066c) passes v + 1 for 2 <= v <= 14: words 3..13 the samples as on DOS,
        // 14 / 15 tracks 0 / 1 (DOS plays nothing for 13 / 14). Amiga sound follows the Amiga program (s215).
        if (output.AmigaWords && effect is >= 13 and <= 14)
        {
            output.AmigaWord(effect + 1);
            return;
        }
        Effect(effect);
    }

    /// <summary>
    /// A program sound site where PoD Amiga plays another word than DOS's (docs/re/sound.md section 12): DOS effect
    /// <paramref name="effect"/> (root:5a00), or on the Amiga device the Amiga word <paramref name="amigaWord"/>.
    /// </summary>
    public void PlayEffect(int effect, int amigaWord)
    {
        if (!output.AmigaWords)
        {
            PlayEffect(effect);
            return;
        }
        StopMusic();
        output.AmigaWord(amigaWord);
    }

    /// <summary>A sound only PoD Amiga's program plays (DOS has no call there): the Amiga word on the Amiga device, else
    /// nothing (docs/re/sound.md section 12).</summary>
    public void AmigaOnly(int word)
    {
        if (!output.AmigaWords)
            return;
        StopMusic();
        output.AmigaWord(word);
    }

    /// <summary>PoD root:5a1b: a song stopped, then root:6d5c (empty).</summary>
    public void Silence() => StopMusic();

    // root:6c90
    private void Effect(int effect)
    {
        if (effect is < 2 or > 12 || !output.DigPakPresent)
            return;
        output.PlaySample(effect - 1);
    }

    /// <summary>
    /// PoD root:6887, key 13h (Ctrl-S): sound off (the mode saved in DS:92A9, then 5; effect word DS:3DEA = 0
    /// "played", which is nothing), or, with the sound off, back on only when the saved mode is 3 or 4 (PoD root:6918:
    /// the set test root:8f74 against the set {3, 4} at 0670:0167; DS:3DEC = 1, nothing); any other saved mode stays
    /// off. A song already playing goes on (the toggle does not stop it; the next <see cref="PlaySong"/> is refused
    /// while off). Which set-up answer gives modes 3 and 4 is not read (sound set-up: presentation, not chased: s193).
    /// </summary>
    public void ToggleSound()
    {
        if (Mode != 5)
        {
            SavedMode = Mode;
            Mode = 5;
        }
        else if (SavedMode is 3 or 4)
            Mode = SavedMode;
    }

    /// <summary>PoD root:5a98 (start-up): a loaded song stopped.</summary>
    public void StopAtStart() => StopMusic();

    private byte _savedState;

    /// <summary>PoD root:5c30: the music state saved in DS:92BF (state 1 would stop an effect: never set, nothing),
    /// PoD root:5c50: put back (no caller found by Ghidra: sound, presentation, not chased: s193).</summary>
    public void SaveState() => _savedState = MusicState;

    /// <inheritdoc cref="SaveState"/>
    public void RestoreState() => MusicState = _savedState;

    /// <summary>PoD root:6700 (quit, the ending's exit 17h): the song stopped before the program ends.</summary>
    public void Shutdown() => StopMusic();
}

/// <summary>
/// A PoD digitized effect (ZOUNDS.DAX blocks 1..11; docs/re/sound.md section 11.3): every stored byte is the file's
/// signed sample + 80h, unsigned 8-bit PCM as DigPak plays it. The program (root:6c90) plays the whole block at 9000 Hz
/// whatever the 8SVX header's rate says, the 104-byte <c>FORM</c> / <c>VHDR</c> / <c>NAME</c> / <c>ANNO</c> header
/// included (heard as a click): an original bug (docs/re/original-bugs.md), fixed here: only the <c>BODY</c> plays.
/// </summary>
public sealed record PodEffect(byte[] Samples)
{
    /// <summary>PoD root:6ce0: the DigPak sound structure's frequency word, 2328h for every effect.</summary>
    public const int Rate = 9000;

    /// <summary>The effect of a ZOUNDS.DAX block as stored (unsigned PCM, an 8SVX file + 80h, or bare samples).</summary>
    public static PodEffect From(byte[] block)
    {
        // The stored bytes XOR 80h give the 8SVX file; its chunks are walked to BODY.
        static byte U(byte b) => (byte)(b ^ 0x80);
        if (block.Length >= 12 && U(block[0]) == 'F' && U(block[1]) == 'O' && U(block[2]) == 'R' && U(block[3]) == 'M'
            && U(block[8]) == '8' && U(block[9]) == 'S' && U(block[10]) == 'V' && U(block[11]) == 'X')
        {
            int at = 12;
            while (at + 8 <= block.Length)
            {
                int size = U(block[at + 4]) << 24 | U(block[at + 5]) << 16 | U(block[at + 6]) << 8 | U(block[at + 7]);
                if (U(block[at]) == 'B' && U(block[at + 1]) == 'O' && U(block[at + 2]) == 'D' && U(block[at + 3]) == 'Y')
                    return new PodEffect(block.AsSpan(at + 8, Math.Clamp(size, 0, block.Length - at - 8)).ToArray());
                at += 8 + size + (size & 1);
            }
        }
        return new PodEffect([.. block]);
    }

    /// <summary>The samples as floats in −1..1 (80h = 0).</summary>
    public float[] ToFloat() => [.. Samples.Select(b => (b - 128) / 128f)];
}

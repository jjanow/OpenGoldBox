namespace GoldBox.Core.Sound;

/// <summary>
/// Where the game logic sends the program's sound calls (docs/re/sound.md section 2.4): a cue (sound command with a cue
/// table word) and the resident brackets (set auto-stop 0 … 10) the program puts around its fight animations. The
/// logic calls it at the same points as the program; what it sounds like is the front end's business.
/// </summary>
public interface ISoundSink
{
    void Cue(SoundCue cue);

    /// <summary>
    /// A site where Champions of Krynn's Amiga program looks further than the DOS cue (docs/re/sound.md section 14.5):
    /// it plays <paramref name="amigaWord"/> there (<see cref="CokAmigaSound"/>'s words; null: nothing). Every other
    /// device, and every other game, plays <paramref name="cue"/>.
    /// </summary>
    void Cue(SoundCue cue, int? amigaWord) => Cue(cue);

    /// <summary>Set auto-stop(0): what follows plays until <see cref="EndResident"/> (or its own end).</summary>
    void BeginResident();

    /// <summary>Set auto-stop(10): uninstalls the timer, which silences what still sounds.</summary>
    void EndResident();

    /// <summary>
    /// A resident bracket with <paramref name="cue"/> and nothing drawn or waited between set auto-stop(0) and (10): a
    /// spell's flight whose path has under two entries (aimed at the caster's own square; the moving icon START 0x2688
    /// returns at once). The timer is uninstalled long before its first tick (the new rate only reaches PIT channel 0
    /// when the running BIOS period ends), so the cue sounds nothing there and whatever still sounded is cut; the tune
    /// is started in the driver all the same and ticks in the next bracket until that bracket's cue (DOSBox-X s43: a
    /// self-aimed cast is silent, an aimed one plays its tune through the flight; docs/re/sound.md section 2.4). A front end
    /// must not render the tune between the three calls.
    /// </summary>
    void EmptyResident(SoundCue cue)
    {
        BeginResident();
        Cue(cue);
        EndResident();
    }
    /// <summary>
    /// Curse's overlay-load bracket around the unit loads of COMBAT (<c>tpov_003c:17e4</c>): command 255, the units
    /// read from GAME.OVR, then the install CS:00D4, which programs tune 0 on both devices: what still sounds is cut
    /// (docs/re/sound.md section 6.2). PoR has none.
    /// </summary>
    void OverlayLoad()
    {
        OverlayLoadBegin();
        OverlayLoadEnd();
    }

    /// <summary>The bracket's command 255: the timer out (what is cued until <see cref="OverlayLoadEnd"/> never ticks).</summary>
    void OverlayLoadBegin() { }

    /// <summary>The bracket's install CS:00D4: the timer in, tune 0 on the speaker then the Tandy.</summary>
    void OverlayLoadEnd() { }

    /// <summary>
    /// An Amiga port's own sound word where its DOS program has no call (SotSB's big pictures 117 / 118, words 19 / 20,
    /// docs/re/sound.md section 10.1; Champions' turned and gated-in creatures, section 14.5); only the Amiga device plays it.
    /// </summary>
    void AmigaWord(int word) { }

    /// <summary>
    /// Pools of Darkness: root:5a00 with effect <paramref name="effect"/> (<see cref="PodSoundWords"/>; DigPak plays
    /// ZOUNDS.DAX block effect − 1). PoD has no cue table, so its fight passes the program's effect numbers here.
    /// </summary>
    void PodEffect(int effect) { }

    /// <summary>
    /// Pools of Darkness: a site where PoD Amiga's program plays another word (<paramref name="amigaWord"/>) than DOS's
    /// effect <paramref name="effect"/> (docs/re/sound.md section 12); DOS sound plays the effect.
    /// </summary>
    void PodEffect(int effect, int amigaWord) => PodEffect(effect);
}

/// <summary>No sound (headless runs, tests).</summary>
public sealed class NoSound : ISoundSink
{
    public static readonly NoSound Instance = new();
    public void Cue(SoundCue cue) { }
    public void BeginResident() { }
    public void EndResident() { }
}

/// <summary>Records the calls (tests).</summary>
public sealed class SoundLog : ISoundSink
{
    public List<string> Calls { get; } = [];
    /// <summary>What Champions' Amiga device plays instead of a cue, or on its own (null: silent there).</summary>
    public List<int?> AmigaWords { get; } = [];
    public void Cue(SoundCue cue) => Calls.Add(cue.ToString());
    public void Cue(SoundCue cue, int? amigaWord)
    {
        Cue(cue);
        AmigaWords.Add(amigaWord);
    }
    public void BeginResident() => Calls.Add("(");
    public void EndResident() => Calls.Add(")");
    public void OverlayLoadBegin() => Calls.Add("load(");
    public void OverlayLoadEnd() => Calls.Add("load)");
    public void PodEffect(int effect) => Calls.Add($"pod{effect}");
    public void PodEffect(int effect, int amigaWord) => Calls.Add($"pod{effect}/a{amigaWord}");
    public void AmigaWord(int word)
    {
        Calls.Add($"amiga{word}");
        AmigaWords.Add(word);
    }
}

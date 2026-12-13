using GoldBox.Core.Sound;

namespace GoldBox.Data.Module;

/// <summary>
/// <c>audio/dos/pcsound.json</c> (docs/module-format.md section 10a, docs/re/sound.md section 4): the data of the program's
/// PC-speaker / Tandy sound driver, read from the player's START.EXE. <see cref="Data"/> (base64) is the driver's data
/// as it sits in its code segment from <see cref="Origin"/>; the other numbers are segment offsets the driver's code
/// uses, and its timer settings. <see cref="CueTable"/> is the data-segment offset of the cue table in
/// <c>rules/program.json</c> (the 16 command words the program's sound calls push).
/// </summary>
public sealed record PcSoundDocument
{
    public const string RelativePath = "audio/dos/pcsound.json";

    /// <summary>The driver dialect the engine runs (<c>por-1.3</c>: PoR v1.3's sequencer, docs/re/sound.md section 2).</summary>
    public required string Driver { get; init; }
    public int Origin { get; init; }
    public required byte[] Data { get; init; }
    public int SpeakerSongs { get; init; }
    public int TandySongs { get; init; }
    public int SpeakerNotes { get; init; }
    public int TandyNotes { get; init; }
    public int SpeakerVoices { get; init; }
    public int TandyVoices { get; init; }
    public int VoiceSize { get; init; }
    public int TuneCount { get; init; }
    public int TimerDivisor { get; init; }
    public int BiosChainTicks { get; init; }
    public int? CueTable { get; init; }

    /// <summary>
    /// The cue table's 16 command words themselves, when the module has no <c>rules/program.json</c> to read them from
    /// (Curse, docs/re/sound.md section 6). Preferred over <see cref="CueTable"/> when present.
    /// </summary>
    public int[]? CueWords { get; init; }

    /// <summary>
    /// The game's sound unit around the driver (<see cref="PcSoundCommandUnit"/>): <c>por-1.3</c> (default when
    /// absent) or <c>cotab-1.3</c> (Curse: timer resident, no auto-stop; docs/re/sound.md section 6.2).
    /// </summary>
    public string? Commands { get; init; }
    public SourceRef? Source { get; init; }

    public const string DriverPor13 = "por-1.3";
    public const string CommandsCotab13 = "cotab-1.3";

    /// <summary>The sound unit named by <see cref="Commands"/>; an unknown name fails.</summary>
    public PcSoundCommandUnit CommandUnit() => Commands switch
    {
        null or DriverPor13 => PcSoundCommandUnit.Por13,
        CommandsCotab13 => PcSoundCommandUnit.Cotab13,
        _ => throw new FormatException($"{RelativePath}: unknown sound command unit '{Commands}'"),
    };

    public static PcSoundDocument From(PcSoundDriverImage d, int? cueTable, IReadOnlyList<int>? cueWords = null,
        PcSoundCommandUnit unit = PcSoundCommandUnit.Por13) => new()
    {
        CueWords = cueWords?.ToArray(),
        Commands = unit == PcSoundCommandUnit.Cotab13 ? CommandsCotab13 : null,
        Driver = DriverPor13,
        Origin = d.Origin, Data = d.Bytes,
        SpeakerSongs = d.SpeakerSongs, TandySongs = d.TandySongs,
        SpeakerNotes = d.SpeakerNotes, TandyNotes = d.TandyNotes,
        SpeakerVoices = d.SpeakerVoices, TandyVoices = d.TandyVoices,
        VoiceSize = d.VoiceSize, TuneCount = d.TuneCount,
        TimerDivisor = d.TimerDivisor, BiosChainTicks = d.BiosChainTicks,
        CueTable = cueTable,
        Source = new SourceRef { Container = "START.EXE" },
    };

    /// <summary>The driver image; an unknown dialect or a table outside the data fails.</summary>
    public PcSoundDriverImage ToImage()
    {
        if (Driver != DriverPor13)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        var d = new PcSoundDriverImage(Origin, Data, SpeakerSongs, TandySongs, SpeakerNotes, TandyNotes, SpeakerVoices,
            TandyVoices, VoiceSize, TuneCount, TimerDivisor, BiosChainTicks);
        d.Validate();
        return d;
    }
}

/// <summary>
/// <c>audio/amiga/sound.json</c> (docs/module-format.md section 10a, docs/re/sound.md section 5): the data of the Amiga version's
/// music and effect players, read from the player's <c>program</c> by the Amiga overlay import. Bytes are base64 and
/// unrelocated; <see cref="MusicRelocs"/> and <see cref="EffectRelocs"/> list the longs that are pointers.
/// </summary>
public sealed record AmigaSoundDocument
{
    public const string RelativePath = "audio/amiga/sound.json";

    /// <summary>The player dialect the engine runs (<c>amiga-por-1.0</c>: PoR Amiga v1.0's players, docs/re/sound.md section 5).</summary>
    public required string Driver { get; init; }

    /// <summary>The music player's data hunk (hunk 28): tables, state, songs, patterns and samples.</summary>
    public required byte[] Music { get; init; }

    /// <summary>Offsets in <see cref="Music"/> of the longs that point into it.</summary>
    public required int[] MusicRelocs { get; init; }

    /// <summary>The effect player's tables (hunk 33 from <see cref="EffectsOrigin"/>).</summary>
    public required byte[] Effects { get; init; }

    public int EffectsOrigin { get; init; }

    /// <summary>Hunk 33 offsets of the longs that point into <see cref="EffectSamples"/>.</summary>
    public required int[] EffectRelocs { get; init; }

    /// <summary>The effects' samples (hunk 29).</summary>
    public required byte[] EffectSamples { get; init; }

    /// <summary>The 13 cue words at hunk 31 +0x18A8 (the effect each sound call plays; the last: the battle song).</summary>
    public required int[] Cues { get; init; }

    public SourceRef? Source { get; init; }

    public const string DriverPor10 = "amiga-por-1.0";

    public static AmigaSoundDocument From(AmigaSoundImage d) => new()
    {
        Driver = DriverPor10,
        Music = d.Music, MusicRelocs = d.MusicRelocs,
        Effects = d.Effects, EffectsOrigin = d.EffectsOrigin, EffectRelocs = d.EffectRelocs,
        EffectSamples = d.EffectSamples, Cues = d.Cues,
        Source = new SourceRef { Container = "program" },
    };

    /// <summary>The players' data; an unknown dialect or a table outside the data fails.</summary>
    public AmigaSoundImage ToImage()
    {
        if (Driver != DriverPor10)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        var d = new AmigaSoundImage(Music, MusicRelocs, Effects, EffectsOrigin, EffectRelocs, EffectSamples, Cues);
        d.Validate();
        return d;
    }
}

/// <summary>
/// <c>audio/amiga/cotab-sound.json</c> (docs/module-format.md section 10a, docs/re/sound.md section 8): Curse of the Azure Bonds Amiga
/// v1.0's sound data, read from the player's disks by <c>goldbox-import cotab … --amiga DIR</c>: the eleven samples
/// of <c>SOUNDS.GLB</c>, the song library <c>CURSE.SLB</c> from its offset table, and the program's three waveforms and
/// period table. Bytes are base64.
/// </summary>
public sealed record CotabAmigaSoundDocument
{
    public const string RelativePath = "audio/amiga/cotab-sound.json";

    /// <summary>The player the engine runs (<c>amiga-cotab-1.0</c>: <see cref="CotabAmigaSound"/>).</summary>
    public required string Driver { get; init; }

    public required CotabAmigaSampleDocument[] Samples { get; init; }

    /// <summary>The library's song count.</summary>
    public int SongCount { get; init; }

    /// <summary>The library from its offset table (<see cref="CotabAmigaSoundImage.Songs"/>).</summary>
    public required byte[] Songs { get; init; }

    /// <summary>The waveforms A, B and C (18, 54, 108 signed bytes).</summary>
    public required byte[][] Waves { get; init; }

    /// <summary>The note periods (12).</summary>
    public required int[] Periods { get; init; }

    public SourceRef? Source { get; init; }

    public const string DriverCotab10 = "amiga-cotab-1.0";

    public static CotabAmigaSoundDocument From(CotabAmigaSoundImage d) => new()
    {
        Driver = DriverCotab10,
        Samples = [.. d.Samples.Select(s => new CotabAmigaSampleDocument { Rate = s.Rate, Data = (byte[])(Array)s.Data.Clone() })],
        SongCount = d.SongCount,
        Songs = d.Songs,
        Waves = [.. d.Waves.Select(w => (byte[])(Array)w.Clone())],
        Periods = [.. d.Periods.Select(p => (int)p)],
        Source = new SourceRef { Container = "SOUNDS.GLB, CURSE.SLB, Curse" },
    };

    public CotabAmigaSoundImage ToImage()
    {
        if (Driver != DriverCotab10)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        var d = new CotabAmigaSoundImage(
            [.. Samples.Select(s => new CotabAmigaSample(s.Rate, (sbyte[])(Array)s.Data.Clone()))], SongCount, Songs,
            [.. Waves.Select(w => (sbyte[])(Array)w.Clone())], [.. Periods.Select(p => (ushort)p)]);
        d.Validate();
        return d;
    }
}

/// <summary>One <c>SOUNDS.GLB</c> entry: the rate word and the signed samples (base64).</summary>
public sealed record CotabAmigaSampleDocument
{
    public int Rate { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>
/// <c>audio/amiga/sotsb-sound.json</c> (docs/module-format.md section 10a, docs/re/sound.md section 10): Secret of the Silver Blades
/// Amiga v1.0's sound data, read from the player's disks by <c>goldbox-import sotsb … --amiga DIR</c>: Curse's player's
/// data as SotSB carries it (<see cref="Samples"/>: <c>sounds.glb</c>, <c>SECRET.SLB</c>, the program's note tables) and
/// the MX player's (<c>SECRET.MX</c>'s header, tracks and instruments; the program's pitch table). Bytes are base64.
/// </summary>
public sealed record SotsbAmigaSoundDocument
{
    public const string RelativePath = "audio/amiga/sotsb-sound.json";
    public const string DriverSotsb10 = "amiga-sotsb-1.0";
    /// <summary>PoD Amiga v1.0's sound in the same shape (<c>audio/amiga/pod-sound.json</c>, sound.md section 12): the
    /// same players, eight tracks.</summary>
    public const string DriverPod10 = "amiga-pod-1.0";
    public const string PodRelativePath = "audio/amiga/pod-sound.json";

    /// <summary>The player the engine runs (<c>amiga-sotsb-1.0</c>: <see cref="SotsbAmigaSound"/>).</summary>
    public required string Driver { get; init; }

    /// <summary>The samples, the song library and the note tables (Curse's player, <see cref="CotabAmigaSound"/>).</summary>
    public required CotabAmigaSoundDocument Samples { get; init; }

    /// <summary><c>SECRET.MX</c>'s tempo word.</summary>
    public int Tempo { get; init; }

    /// <summary><c>SECRET.MX</c>'s flags word (bit 0 the filter during a track, bit 1 velocity).</summary>
    public int Flags { get; init; }

    /// <summary>The tracks' 6-byte events.</summary>
    public required byte[][] Tracks { get; init; }

    public required SotsbMxInstrumentDocument[] Instruments { get; init; }

    /// <summary>The pitch routine's 257 words (<c>h0:4aa08</c>).</summary>
    public required int[] ExpTable { get; init; }

    public SourceRef? Source { get; init; }

    public static SotsbAmigaSoundDocument From(CotabAmigaSoundImage samples, SotsbMxImage music) => new()
    {
        Driver = DriverSotsb10,
        Samples = CotabAmigaSoundDocument.From(samples) with { Source = null },
        Tempo = music.Tempo,
        Flags = music.Flags,
        Tracks = music.Tracks,
        Instruments = [.. music.Instruments.Select(i => new SotsbMxInstrumentDocument
        {
            Slot = i.Slot,
            Fine = i.Fine,
            Level = i.Level,
            Attack = [.. i.Attack.Select(w => (int)w)],
            Release = [.. i.Release.Select(w => (int)w)],
            Blocks = [.. i.Blocks.Select(b => new SotsbMxBlockDocument
            {
                LengthA = b.LengthA,
                LengthB = b.LengthB,
                Data = (byte[])(Array)b.Data.Clone(),
            })],
        })],
        ExpTable = [.. music.ExpTable.Select(w => (int)w)],
        Source = new SourceRef { Container = "sounds.glb, SECRET.SLB, SECRET.MX, Secret" },
    };

    public (CotabAmigaSoundImage Samples, SotsbMxImage Music) ToImages()
    {
        if (Driver != DriverSotsb10 && Driver != DriverPod10)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        var music = new SotsbMxImage(Tempo, Flags, Tracks,
            [.. Instruments.Select(i => new SotsbMxInstrument(i.Slot, (short)i.Fine, (ushort)i.Level,
                [.. i.Attack.Select(w => (ushort)w)], [.. i.Release.Select(w => (ushort)w)],
                [.. i.Blocks.Select(b => new SotsbMxBlock(b.LengthA, b.LengthB, (sbyte[])(Array)b.Data.Clone()))]))],
            [.. ExpTable.Select(w => (ushort)w)]);
        music.Validate();
        return (Samples.ToImage(), music);
    }
}

/// <summary>One <c>SECRET.MX</c> instrument: slot, fine tune, level, the envelopes (time, level pairs), the blocks.</summary>
public sealed record SotsbMxInstrumentDocument
{
    public int Slot { get; init; }
    public int Fine { get; init; }
    public int Level { get; init; }
    public required int[] Attack { get; init; }
    public required int[] Release { get; init; }
    public required SotsbMxBlockDocument[] Blocks { get; init; }
}

/// <summary>One instrument block: the once-part and loop lengths and the signed samples (base64).</summary>
public sealed record SotsbMxBlockDocument
{
    public int LengthA { get; init; }
    public int LengthB { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>The title-music driver's AdLib tables (<see cref="SotsbAdLibTables"/>).</summary>
public sealed record MusicAdLibDocument
{
    public required int[] Fnums { get; init; }
    public required int[] FnumSteps { get; init; }
    public required int[] Slots { get; init; }
    public required int[] Operators { get; init; }
    public bool Melodic { get; init; }
}

/// <summary>The title-music driver's CMS, Innovation (SID) and Covox tables (<see cref="SotsbCmsTables"/>,
/// <see cref="SotsbSidTables"/>, <see cref="SotsbCovoxTables"/>; s170).</summary>
public sealed record MusicCardsDocument
{
    public int[]? CmsFreqs { get; init; }
    public int[]? CmsSteps { get; init; }
    public int[]? SidFreqs { get; init; }
    public int[]? CovoxPeriods { get; init; }
}

/// <summary>
/// <c>audio/dos/music.json</c> (docs/module-format.md section 10a, docs/re/sound.md section 9.5): Secret of the Silver Blades' title
/// music, read from <c>SOUND.DAX</c>: the song file (block 2, base64) and the numbers of the music driver's code
/// (block 1) the engine's port of it reads (<see cref="SotsbMusicImage"/>).
/// </summary>
public sealed record MusicDocument
{
    public const string RelativePath = "audio/dos/music.json";

    /// <summary>The driver the engine runs (<c>sotsb-1.3</c>: <see cref="SotsbMusicDriver"/>).</summary>
    public required string Driver { get; init; }
    public required byte[] Song { get; init; }
    public int SongLibrary { get; init; }
    public required int[] SpeakerPitches { get; init; }
    public required int[] TandyPitches { get; init; }
    public int WholeNote { get; init; }
    public int TempoDivisor { get; init; }
    public int TimerDivisor { get; init; }
    /// <summary>The AdLib output's tables (absent in a module imported before s169: no AdLib then).</summary>
    public MusicAdLibDocument? AdLib { get; init; }
    /// <summary>The CMS, Innovation and Covox outputs' tables (absent in a module imported before s170: those outputs
    /// play the speaker then).</summary>
    public MusicCardsDocument? Cards { get; init; }
    public SourceRef? Source { get; init; }

    public const string DriverSotsb13 = "sotsb-1.3";

    public static MusicDocument From(SotsbMusicImage d) => new()
    {
        Driver = DriverSotsb13,
        Song = d.Song,
        SongLibrary = d.SongLibrary,
        SpeakerPitches = d.SpeakerPitches,
        TandyPitches = d.TandyPitches,
        WholeNote = d.WholeNote,
        TempoDivisor = d.TempoDivisor,
        TimerDivisor = d.TimerDivisor,
        AdLib = d.AdLib is { } a
            ? new MusicAdLibDocument { Fnums = a.Fnums, FnumSteps = a.FnumSteps, Slots = [.. a.Slots.Select(b => (int)b)],
                Operators = a.Operators, Melodic = a.Melodic }
            : null,
        Cards = d.Cms is null && d.Sid is null && d.Covox is null
            ? null
            : new MusicCardsDocument { CmsFreqs = d.Cms?.Freqs, CmsSteps = d.Cms?.Steps, SidFreqs = d.Sid?.Freqs,
                CovoxPeriods = d.Covox?.Periods },
        Source = new SourceRef { Container = "SOUND.DAX" },
    };

    /// <summary>The driver's data; an unknown driver or a song outside the file fails.</summary>
    public SotsbMusicImage ToImage()
    {
        if (Driver != DriverSotsb13)
            throw new FormatException($"{RelativePath}: unknown music driver '{Driver}'");
        var adlib = AdLib is { } a
            ? new SotsbAdLibTables(a.Fnums, a.FnumSteps, [.. a.Slots.Select(b => (byte)b)], a.Operators, a.Melodic)
            : null;
        var c = Cards;
        var d = new SotsbMusicImage(Song, SongLibrary, SpeakerPitches, TandyPitches, WholeNote, TempoDivisor, TimerDivisor,
            adlib, c is { CmsFreqs: { } cf, CmsSteps: { } cs } ? new SotsbCmsTables(cf, cs) : null,
            c?.SidFreqs is { } sf ? new SotsbSidTables(sf) : null,
            c?.CovoxPeriods is { } cp ? new SotsbCovoxTables(cp) : null);
        d.Validate();
        return d;
    }
}

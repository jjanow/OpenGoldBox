using GoldBox.Core.Sound;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// <c>audio/amiga/cok-sound.json</c>: Champions of Krynn Amiga v1.0's sound (docs/re/sound.md section 14;
/// <see cref="CokAmigaSoundImport"/>), played by <see cref="CokAmigaSound"/>. Samples, envelopes and tracks are base64.
/// </summary>
public sealed record CokAmigaSoundDocument
{
    public const string RelativePath = "audio/amiga/cok-sound.json";
    public const string DriverCok10 = "amiga-cok-1.0";

    /// <summary>The player the engine runs (<c>amiga-cok-1.0</c>).</summary>
    public required string Driver { get; init; }

    /// <summary>128 longs: a note's period times the samples per cycle.</summary>
    public required long[] Periods { get; init; }

    /// <summary>64 words: a duration code's length on the song's clock.</summary>
    public required int[] Durations { get; init; }

    public required CokAmigaSampleDocument[] Samples { get; init; }
    public required CokAmigaEnvelopeDocument[] Envelopes { get; init; }
    public required CokAmigaInstrumentDocument[] Instruments { get; init; }

    /// <summary>The song's clock step per vertical blank.</summary>
    public int Tempo { get; init; }

    /// <summary>The song's instrument register, by instrument name.</summary>
    public required string[] SongInstruments { get; init; }

    /// <summary>The song's tracks: two-byte events.</summary>
    public required byte[][] Tracks { get; init; }

    /// <summary>What sound words 0–23 play, by name ("" none).</summary>
    public required string[] Words { get; init; }

    public SourceRef? Source { get; init; }

    public static CokAmigaSoundDocument From(CokAmigaSoundImage image) => new()
    {
        Driver = DriverCok10,
        Periods = [.. image.Periods.Select(p => (long)p)],
        Durations = [.. image.Durations.Select(d => (int)d)],
        Samples = [.. image.Samples.Select(s => new CokAmigaSampleDocument
        {
            Name = s.Name,
            OneShot = s.OneShot,
            Repeat = s.Repeat,
            PerCycle = s.PerCycle,
            Rate = s.Rate,
            Octaves = s.Octaves,
            Volume = s.Volume,
            Data = (byte[])(Array)s.Data.Clone(),
        })],
        Envelopes = [.. image.Envelopes.Select(e => new CokAmigaEnvelopeDocument { Name = e.Name, Data = e.Data })],
        Instruments = [.. image.Instruments.Select(i => new CokAmigaInstrumentDocument
        {
            Name = i.Name,
            Period = i.Period < 0 ? null : image.Envelopes[i.Period].Name,
            Volume = i.Volume < 0 ? null : image.Envelopes[i.Volume].Name,
            Sample = image.Samples[i.Sample].Name,
        })],
        Tempo = image.Song.Tempo,
        SongInstruments = [.. image.Song.Instruments.Select(i => image.Instruments[i].Name)],
        Tracks = image.Song.Tracks,
        Words = [.. image.Words],
        Source = new SourceRef { Container = "game, Sound" },
    };

    public CokAmigaSoundImage ToImage()
    {
        if (Driver != DriverCok10)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        return Image(RelativePath, Periods, Durations, Samples, Envelopes, Instruments, Words, [(CokAmigaSoundImage.SongName,
            new CokAmigaSong(Tempo, [.. SongInstruments.Select(n => Index(RelativePath, Instruments, i => i.Name, n))], Tracks))]);
    }

    private static int Index<T>(string file, T[] items, Func<T, string> name, string wanted) =>
        Array.FindIndex(items, i => name(i) == wanted) is var at and >= 0 ? at
            : throw new FormatException($"{file}: nothing named '{wanted}'");

    /// <summary>The image of a document's parts, checked (Death Knights' document has the same ones, with more songs).</summary>
    internal static CokAmigaSoundImage Image(string file, long[] periods, int[] durations, CokAmigaSampleDocument[] samples,
        CokAmigaEnvelopeDocument[] envelopes, CokAmigaInstrumentDocument[] instruments, string[] words,
        IReadOnlyList<(string Name, CokAmigaSong Song)> songs)
    {
        int Envelope(string? name) => name is null ? -1 : Index(file, envelopes, e => e.Name, name);
        var image = new CokAmigaSoundImage([.. periods.Select(p => checked((uint)p))], [.. durations.Select(d => checked((ushort)d))],
            [.. samples.Select(s => new CokAmigaSample(s.Name, s.OneShot, s.Repeat, s.PerCycle, s.Rate, s.Octaves, s.Volume,
                (sbyte[])(Array)s.Data.Clone()))],
            [.. envelopes.Select(e => new CokAmigaEnvelope(e.Name, e.Data))],
            [.. instruments.Select(i => new CokAmigaInstrument(i.Name, Envelope(i.Period), Envelope(i.Volume),
                Index(file, samples, s => s.Name, i.Sample)))],
            songs[0].Song, words)
        { FirstSong = songs[0].Name, MoreSongs = [.. songs.Skip(1)], Count = words.Length };
        image.Validate();
        return image;
    }
}

/// <summary>A sample: its 8SVX header (lengths of the highest octave, samples per cycle, rate, octaves, 16.16 volume)
/// and its signed bytes, the highest octave first.</summary>
public sealed record CokAmigaSampleDocument
{
    public required string Name { get; init; }
    public int OneShot { get; init; }
    public int Repeat { get; init; }
    public int PerCycle { get; init; }
    public int Rate { get; init; }
    public int Octaves { get; init; }
    public int Volume { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>An envelope's bytes (docs/re/sound.md section 14.4).</summary>
public sealed record CokAmigaEnvelopeDocument
{
    public required string Name { get; init; }
    public required byte[] Data { get; init; }
}

/// <summary>An instrument: its sample and envelopes by name (null: none).</summary>
public sealed record CokAmigaInstrumentDocument
{
    public required string Name { get; init; }
    public string? Period { get; init; }
    public string? Volume { get; init; }
    public required string Sample { get; init; }
}

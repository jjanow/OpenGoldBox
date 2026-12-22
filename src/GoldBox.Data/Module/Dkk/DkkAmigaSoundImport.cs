using GoldBox.Core.Sound;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cok;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// <c>audio/amiga/dkk-sound.json</c>: Death Knights of Krynn Amiga v1.0's sound (docs/re/sound.md section 15;
/// <see cref="DkkAmigaSoundImport"/>), played by <see cref="DkkAmigaSound"/>: Champions' document with seven songs.
/// </summary>
public sealed record DkkAmigaSoundDocument
{
    public const string RelativePath = "audio/amiga/dkk-sound.json";
    public const string DriverDkk10 = "amiga-dkk-1.0";

    /// <summary>The player the engine runs (<c>amiga-dkk-1.0</c>).</summary>
    public required string Driver { get; init; }

    /// <summary>128 longs: a note's period times the samples per cycle.</summary>
    public required long[] Periods { get; init; }

    /// <summary>64 words: a duration code's length on the song's clock.</summary>
    public required int[] Durations { get; init; }

    public required CokAmigaSampleDocument[] Samples { get; init; }
    public required CokAmigaEnvelopeDocument[] Envelopes { get; init; }
    public required CokAmigaInstrumentDocument[] Instruments { get; init; }

    /// <summary>The songs 1-7, in order.</summary>
    public required DkkAmigaSongDocument[] Songs { get; init; }

    /// <summary>What the sound words 0-22 play, by name ("" none).</summary>
    public required string[] Words { get; init; }

    public SourceRef? Source { get; init; }

    public static DkkAmigaSoundDocument From(CokAmigaSoundImage image)
    {
        var c = CokAmigaSoundDocument.From(image);
        return new()
        {
            Driver = DriverDkk10,
            Periods = c.Periods,
            Durations = c.Durations,
            Samples = c.Samples,
            Envelopes = c.Envelopes,
            Instruments = c.Instruments,
            Songs = [.. image.Songs.Select(s => new DkkAmigaSongDocument
            {
                Name = s.Name,
                Tempo = s.Song.Tempo,
                Instruments = [.. s.Song.Instruments.Select(i => image.Instruments[i].Name)],
                Tracks = s.Song.Tracks,
            })],
            Words = c.Words,
            Source = new SourceRef { Container = "sound" },
        };
    }

    public CokAmigaSoundImage ToImage()
    {
        if (Driver != DriverDkk10)
            throw new FormatException($"{RelativePath}: unknown sound driver '{Driver}'");
        if (Songs.Length == 0)
            throw new FormatException($"{RelativePath}: no songs");
        int Instrument(string name) => Array.FindIndex(Instruments, i => i.Name == name) is var at and >= 0 ? at
            : throw new FormatException($"{RelativePath}: nothing named '{name}'");
        var songs = Songs.Select(s => (s.Name, Song: new CokAmigaSong(s.Tempo, [.. s.Instruments.Select(Instrument)], s.Tracks))).ToList();
        return CokAmigaSoundDocument.Image(RelativePath, Periods, Durations, Samples, Envelopes, Instruments, Words, songs);
    }
}

/// <summary>A song: its clock step per vertical blank, its instrument register by name and its tracks' two-byte events.</summary>
public sealed record DkkAmigaSongDocument
{
    public required string Name { get; init; }
    public int Tempo { get; init; }
    public required string[] Instruments { get; init; }
    public required byte[][] Tracks { get; init; }
}

/// <summary>
/// Reads Death Knights of Krynn Amiga v1.0's sound from the player's unpacked disks (docs/re/sound.md section 15): the
/// <c>sound</c> drawer, Champions' files with seven songs (<c>*.smu</c>; <c>krynn.smu</c> and <c>pad2</c> on disk A only). The
/// program itself is packed, so the words' names are <see cref="DkkAmigaSound.WordNames"/>, read from it once.
/// </summary>
public static class DkkAmigaSoundImport
{
    /// <summary>The image from <paramref name="amigaDir"/> (the disks as subfolders, or their files in one folder).</summary>
    public static CokAmigaSoundImage Read(string amigaDir) => FromFiles(CokAmigaSoundImport.Files(amigaDir));

    /// <summary>The image from the files by name (null: not there).</summary>
    public static CokAmigaSoundImage FromFiles(Func<string, byte[]?> file) =>
        CokAmigaSoundImport.Build(file, [.. DkkAmigaSound.WordNames], [.. DkkAmigaSound.WordNames.Skip(DkkAmigaSound.FirstSongWord)]);

    /// <summary>Writes <c>audio/amiga/dkk-sound.json</c> into <paramref name="moduleRoot"/>.</summary>
    public static string Import(string amigaDir, string moduleRoot)
    {
        var doc = DkkAmigaSoundDocument.From(Read(amigaDir));
        var path = PathIn(moduleRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, doc);
        return DkkAmigaSoundDocument.RelativePath;
    }

    /// <summary><see cref="Import"/> into the Client's cached module when it has no Amiga sound yet; null when done or there
    /// already, else why not (the module then plays the DOS sound).</summary>
    public static string? AddToCache(string amigaDir, string moduleRoot)
    {
        if (File.Exists(PathIn(moduleRoot)))
            return null;
        try
        {
            Import(amigaDir, moduleRoot);
            return null;
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or DaxFormatException)
        {
            return e.Message;
        }
    }

    /// <summary>The module's Amiga sound; null without it or when it is damaged.</summary>
    public static CokAmigaSoundImage? FromModule(string moduleRoot)
    {
        try
        {
            return File.Exists(PathIn(moduleRoot)) ? ModuleJson.Read<DkkAmigaSoundDocument>(PathIn(moduleRoot)).ToImage() : null;
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static string PathIn(string moduleRoot) =>
        Path.Combine(moduleRoot, DkkAmigaSoundDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
}

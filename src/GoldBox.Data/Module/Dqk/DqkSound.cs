using GoldBox.Core.Sound;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dqk;

/// <summary>
/// <c>audio/dos/dqkSound.json</c>: The Dark Queen of Krynn DOS's sound (docs/re/sound.md section 16). The game's files stay as they are:
/// its four music drivers with their songs, which <see cref="AilMusic"/> runs, and its digitized effects.
/// </summary>
public sealed record DqkSoundDocument
{
    public const string RelativePath = "audio/dos/dqkSound.json";
    /// <summary>The music devices the game ships a driver for.</summary>
    public List<DqkMusicDevice> Devices { get; init; } = [];
    /// <summary>The songs, by sound word.</summary>
    public List<DqkSong> Songs { get; init; } = [];
    /// <summary>The effects for a Sound Blaster (VOC file; the marker is the sound word − <see cref="DqkSoundUnit.FirstEffect"/>), or null.</summary>
    public string? Effects { get; init; }
    /// <summary>PC speaker and Tandy effects, or null. The speaker reads each byte low nibble first
    /// (DQK.EXE file 0x0424F). The module keeps the packed bytes and plays the Sound Blaster set.</summary>
    public string? SpeakerEffects { get; init; }
}

/// <summary>One music device: the module files of its driver, its instruments (null: it has none) and its three song files.</summary>
public sealed record DqkMusicDevice
{
    public required AilMusicDevice Device { get; init; }
    public required string Driver { get; init; }
    public string? Instruments { get; init; }
    public required List<string> Files { get; init; }
}

/// <summary>What a sound word plays: a sequence of one of the device's song files (both from 0).</summary>
public sealed record DqkSong
{
    public required int Word { get; init; }
    public required int File { get; init; }
    public required int Sequence { get; init; }
}

/// <summary>The Dark Queen's sound, from the game folder into a module and back out of it.</summary>
public static class DqkSound
{
    private const string Folder = "audio/dos/ail/";

    // The driver of each device and the letters its song files start with (DS:1F61, DS:2461).
    private static readonly (AilMusicDevice Device, string Driver, string Letters, string? Instruments)[] Shipped =
    [
        (AilMusicDevice.Speaker, "PCSPKR.ADV", "PC", null), (AilMusicDevice.Tandy, "TANDY.ADV", "TY", null),
        (AilMusicDevice.AdLib, "ADLIB.ADV", "AD", "INSTR.AD"), (AilMusicDevice.Roland, "MT32MPU.ADV", "RO", null),
    ];

    /// <summary>The importer's step.</summary>
    public static void Write(DqkFiles files, PorImportReport report, Func<string, string> output)
    {
        string? Copy(string name)
        {
            if (files.Read(name) is not { } data)
                return null;
            var path = output(Folder + name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
            return Folder + name;
        }
        var songs = Songs(files.Read(DqkFiles.Program) ?? []);
        if (songs.Count == 0)
            report.Notes.Add("the program's song tables were not found: no music");
        var devices = new List<DqkMusicDevice>();
        foreach (var (device, driver, letters, instruments) in Shipped)
        {
            string[] needed = [driver, .. Enumerable.Range(1, 3).Select(i => $"{letters}DQ{i}.XMI"), .. instruments is null ? [] : new[] { instruments }];
            if (needed.Where(n => files.Read(n) is null).ToList() is { Count: > 0 } missing)
            {
                report.Notes.Add($"no {device} music: {string.Join(", ", missing)} missing");
                continue;
            }
            devices.Add(new DqkMusicDevice
            {
                Device = device,
                Driver = Copy(driver)!,
                Instruments = instruments is null ? null : Copy(instruments),
                Files = [.. needed[1..4].Select(n => Copy(n)!)],
            });
        }
        var document = new DqkSoundDocument { Devices = devices, Songs = songs, Effects = Copy("SFXDQ.VOC"), SpeakerEffects = Copy("SOUNDS.GLB") };
        if (document.Effects is null)
            report.Notes.Add("no SFXDQ.VOC: no sound effects");
        ModuleJson.Write(output(DqkSoundDocument.RelativePath), document);
        report.Sound = devices.Count > 0 && songs.Count > 0 || document.Effects is not null;
    }

    /// <summary>
    /// The program's song tables: eight words of file numbers (from 1) and eight of sequences, 40h and 30h bytes before the first driver's
    /// name (DS:1F21, DS:1F31 of v1.1). Empty when they are not there.
    /// </summary>
    public static List<DqkSong> Songs(byte[] program)
    {
        int at = program.AsSpan().IndexOf("PCSPKR.ADV"u8);
        if (at < 0x40)
            return [];
        int Word(int p) => program[p] | program[p + 1] << 8;
        var songs = new List<DqkSong>();
        for (int i = 0; i < DqkSoundUnit.Songs; i++)
        {
            int file = Word(at - 0x40 + 2 * i), sequence = Word(at - 0x30 + 2 * i);
            if (file is < 1 or > 3 || sequence >= AilMusic.MaxSequences)
                return [];
            songs.Add(new DqkSong { Word = DqkSoundUnit.FirstSong + i, File = file - 1, Sequence = sequence });
        }
        return songs;
    }

    /// <summary>A module's sound description; null without one.</summary>
    public static DqkSoundDocument? Document(string moduleDir) =>
        Under(moduleDir, DqkSoundDocument.RelativePath) is { } p && File.Exists(p) ? ModuleJson.Read<DqkSoundDocument>(p) : null;

    /// <summary>A device's music for <see cref="AilMusic"/>; null when the module lacks it.</summary>
    public static AilMusicImage? Music(string moduleDir, AilMusicDevice device) =>
        Document(moduleDir)?.Devices.FirstOrDefault(d => d.Device == device) is { } d
            ? new AilMusicImage(Bytes(moduleDir, d.Driver), d.Instruments is { } i ? Bytes(moduleDir, i) : null, [.. d.Files.Select(f => Bytes(moduleDir, f))])
            : null;

    /// <summary>The digitized effects by sound word; empty when the module has none.</summary>
    public static IReadOnlyDictionary<int, DigitizedEffect> Effects(string moduleDir) =>
        Document(moduleDir)?.Effects is { } file
            ? VocEffects.Read(Bytes(moduleDir, file)).ToDictionary(e => e.Key + DqkSoundUnit.FirstEffect, e => e.Value) : [];

    private static byte[] Bytes(string moduleDir, string relative) =>
        File.ReadAllBytes(Under(moduleDir, relative) ?? throw new FormatException($"{relative} is outside the module"));

    private static string? Under(string moduleDir, string relative)
    {
        var root = Path.GetFullPath(moduleDir);
        var path = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? path : null;
    }
}

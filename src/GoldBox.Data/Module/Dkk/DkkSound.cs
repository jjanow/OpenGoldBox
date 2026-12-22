using GoldBox.Core.Sound;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights of Krynn DOS v1.10's sound in a module (docs/re/sound.md section 15): MUSIC.DAX (block 0 Pools of
/// Darkness's music driver, blocks 1-7 the songs) as <c>audio/dos/podSound.json</c> with its files, and START.EXE's speaker
/// / Tandy effect driver with its cue words (Champions' driver) as <c>audio/dos/pcsound.json</c>.
/// </summary>
public static class DkkSound
{
    /// <summary>The importer's step.</summary>
    internal static void Write(DaxImport im)
    {
        foreach (var name in (string[])["MUSIC.DAX", "START.EXE"])
            if (im.Game.Find(name) is not null)
                im.Read.Add(name);
        im.Report.Notes.AddRange(Write(im.Game.Root, im.OutDir));
        im.Report.Sound = File.Exists(Path.Combine(im.OutDir, "audio", "dos", "pcsound.json"));
    }

    /// <summary>Writes both parts under <paramref name="moduleDir"/>; returns what is missing, for the import report.</summary>
    public static IReadOnlyList<string> Write(string gameDir, string moduleDir)
    {
        string Output(string rel)
        {
            var path = Path.Combine(moduleDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }
        var result = new PodProgramImportResult();
        PodSound.Import(gameDir, moduleDir, result, Output);
        var notes = result.Notes.Where(n => !n.Contains("ZOUNDS.DAX")).ToList(); // Pools' digitised effects: not in this game
        if (SotsbSound.Write(gameDir, moduleDir) is { } note)
            notes.Add(note);
        return notes;
    }

    /// <summary>The effect driver and cue words of the game folder's START.EXE; null without them.</summary>
    public static PorSound? EffectsFrom(string gameDir) =>
        Directory.EnumerateFiles(gameDir).FirstOrDefault(f => Path.GetFileName(f).Equals("START.EXE", StringComparison.OrdinalIgnoreCase))
            is { } exe ? SotsbSound.FromProgram(File.ReadAllBytes(exe))?.Sound : null;

    /// <summary>Song <paramref name="song"/> (1-7) of an imported module, or of a game folder; null without it.</summary>
    public static SotsbMusicImage? Song(string dir, int song)
    {
        if (song is < 1 or > DkkSoundUnit.SongCount)
            return null;
        try
        {
            return PodMusic.FromModule(dir, song) ?? PodMusic.FromGame(dir, song);
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or Dax.DaxFormatException
                                      or System.Text.Json.JsonException)
        {
            return null; // a damaged file: no music
        }
    }
}

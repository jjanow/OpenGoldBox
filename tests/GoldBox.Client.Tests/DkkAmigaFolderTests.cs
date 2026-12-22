using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>The AMIGA FOLDER check and ADD A GAME's scan on Death Knights of Krynn's real Amiga disks (docs/re/dkk-amiga-art.md).</summary>
public sealed class DkkAmigaFolderTests
{
    [DkkAmigaFact]
    public void The_amiga_folder_is_recognised_and_scanned_as_one_set()
    {
        var dir = DkkAmigaData.Dir!;
        Assert.Null(SettingToggle.LooksLikeDkkAmiga(dir));
        Assert.Null(SettingToggle.LooksLikeAmiga(dir));
        Assert.NotNull(SettingToggle.LooksLikeCokAmiga(dir));
        Assert.NotNull(SettingToggle.LooksLikeSotsbAmiga(dir));
        Assert.Equal(GameProfiles.Dkk.Id, GameLibraryScan.AmigaGame(dir));
        var scan = GameLibraryScan.Scan(dir);
        TheSet(scan, Path.GetFullPath(dir));
    }

    /// <summary>The set stands beside other folders: the scan of the folder above names the set's own folder, not a disk of it.</summary>
    [DkkAmigaFact]
    public void The_set_is_found_from_the_folder_above()
    {
        var above = Directory.CreateTempSubdirectory("gb-dkk-amiga-folder-").FullName;
        try
        {
            string set = Path.Combine(above, "Death Knights");
            foreach (var file in Directory.EnumerateFiles(DkkAmigaData.Dir!, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(set, Path.GetRelativePath(DkkAmigaData.Dir!, file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to);
            }
            Directory.CreateDirectory(Path.Combine(above, "other"));
            var scan = GameLibraryScan.Scan(above);
            TheSet(scan, set);
        }
        finally
        {
            Directory.Delete(above, true);
        }
    }

    /// <summary>One set in <paramref name="folder"/> and nothing else: found, as the game is playable (s232).</summary>
    private static void TheSet(LibraryScanResult scan, string folder)
    {
        Assert.Equal(new FoundGame(GameProfiles.Dkk.Id, GameProfiles.Dkk.Title, folder, Amiga: true), Assert.Single(scan.Found));
        Assert.Empty(scan.NotMatched);
    }

    [CokAmigaFact]
    public void Champions_disks_are_not_taken_for_death_knights() => Assert.NotNull(SettingToggle.LooksLikeDkkAmiga(CokAmigaData.Dir!));
}

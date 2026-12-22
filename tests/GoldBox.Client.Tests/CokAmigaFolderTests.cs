namespace GoldBox.Client.Tests;

/// <summary>The AMIGA FOLDER check for Champions of Krynn's disks (docs/re/sound.md section 14, docs/re/cok-amiga-art.md).</summary>
public sealed class CokAmigaFolderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("gb-cok-amiga-folder-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Theory]
    [InlineData("Disk One")] // the disks as subfolders
    [InlineData("")]         // or merged in one folder
    public void AmigaFolder_TakesChampionsOfKrynnDisks(string disk)
    {
        Assert.Equal("NO CHAMPIONS OF KRYNN HERE", SettingToggle.LooksLikeCokAmiga(Path.Combine(_dir, "none")));
        var one = Path.Combine(_dir, disk);
        Directory.CreateDirectory(Path.Combine(one, "Sound"));
        Assert.Equal("NO GAME HERE", SettingToggle.LooksLikeCokAmiga(_dir));
        File.WriteAllText(Path.Combine(one, "game"), "");
        Assert.Equal("NO SOUNDDATA HERE", SettingToggle.LooksLikeCokAmiga(_dir));
        File.WriteAllText(Path.Combine(one, "Sound", "soundData"), "");
        Assert.NotNull(SettingToggle.LooksLikeAmiga(_dir));
        File.WriteAllText(Path.Combine(one, "Sound", "krynn"), "");
        Assert.Equal("NO 8X8D1.DAA HERE", SettingToggle.LooksLikeCokAmiga(_dir));
        foreach (var picture in GoldBox.Data.Module.Cok.CokAmigaArtImport.Missing(_dir))
            File.WriteAllText(Path.Combine(one, picture), "");
        Assert.Null(SettingToggle.LooksLikeCokAmiga(_dir));
        Assert.Null(SettingToggle.LooksLikeAmiga(_dir));
        Assert.Equal(GoldBox.Data.Games.GameProfiles.Cok.Id, GameLibraryScan.AmigaGame(_dir));
    }
}

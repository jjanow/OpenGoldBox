using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="TestImportCache.Prune"/> knows every name the tests make under the test root (s210: PoD's import cache and
/// the PoD / menu tests' own folders were missing, and 822 old folders, 4.2 GB, piled up in /tmp). Made-up folders only.
/// </summary>
public class TestFolderPruneTests
{
    [Theory]
    [InlineData("pod-module-0123456789abcdef-0123456789ab-{0}")]
    [InlineData("pod-amiga-art-sound-0123456789abcdef-0123456789ab-{0}")]
    [InlineData("sotsb-amiga-art-0123456789abcdef-0123456789ab-{0}")]
    [InlineData("cok-module-0123456789abcdef-0123456789ab-{0}")]       // s227: not on the list, 670 MB piled up
    [InlineData("some-later-game-0123456789abcdef-0123456789ab-{0}")] // any Import() name, by its shape
    [InlineData("pod-save-{0}")]
    [InlineData("pod-camp-load-{0}")]
    [InlineData("pod-chars-{0}")]
    [InlineData("pod-roster-{0}")]
    [InlineData("pod-create-{0}")]
    [InlineData("podprog-{0}")]
    [InlineData("podsnd-{0}")]
    [InlineData("podfileops-{0}")]
    [InlineData("mainmenu-{0}")]
    [InlineData("pod-secret-erase-roster-{0}")]
    [InlineData("podend-wipe-{0}")]
    [InlineData("podw2-slotz-{0}")]
    public void An_unused_test_folder_is_pruned(string pattern)
    {
        // a build key of 12 hex digits that is not this build's, so the folder is never "this build's own"
        var key = Guid.NewGuid().ToString("N")[..12];
        var dir = TestTemp.Track(Path.Combine(TestImportCache.Root, string.Format(pattern, key)));
        Directory.CreateDirectory(dir);
        Directory.SetLastWriteTimeUtc(dir, DateTime.UtcNow - TestImportCache.KeepFor - TimeSpan.FromHours(1));

        TestImportCache.Prune();

        Assert.False(Directory.Exists(dir), $"{Path.GetFileName(dir)} was kept");
    }

    /// <summary>A failed import and the loser of a race between two test processes leave no .import- folder (s227:
    /// 1.4 GB of them in one afternoon).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_import_leaves_no_work_folder(bool fails)
    {
        var game = TestTemp.Create("test-");
        string? work = null, final = null;
        Exception? thrown = Record.Exception(() => final = TestImportCache.Import("prune-test", game, importer: (_, to) =>
        {
            work = to;
            Directory.CreateDirectory(to);
            File.WriteAllText(Path.Combine(to, "x"), "x");
            if (fails)
                throw new InvalidOperationException("import failed");
            // the other process gets there first
            string dir = TestTemp.Track(Path.Combine(TestImportCache.Root,
                $"prune-test-{GoldBox.Data.Module.Por.PorModuleCache.Key(game, null)}-{TestImportCache.BuildKey}"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, GoldBox.Data.Module.ModuleManifest.FileName), "{}");
            return new GoldBox.Data.Module.Por.PorImportReport();
        }).Dir);
        if (final is not null)
            File.Delete(final + ".report.json");
        Assert.Equal(fails, thrown is not null);
        Assert.NotNull(work);
        Assert.False(Directory.Exists(work));
        Assert.Equal(!fails, final is not null && Directory.Exists(final));
    }

    [Fact]
    public void A_folder_in_use_is_kept()
    {
        var dir = TestTemp.Create("pod-save-");
        TestImportCache.Prune();
        Assert.True(Directory.Exists(dir));
    }
}

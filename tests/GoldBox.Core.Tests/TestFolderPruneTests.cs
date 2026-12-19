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

    [Fact]
    public void A_folder_in_use_is_kept()
    {
        var dir = TestTemp.Create("pod-save-");
        TestImportCache.Prune();
        Assert.True(Directory.Exists(dir));
    }
}

namespace GoldBox.Core.Tests;

/// <summary>Finds a private PoD fixture (tests/fixtures-private/pod/DIR/FILE) above the test binaries; null when absent.</summary>
public static class PodFixture
{
    public static string? Find(string dir, string file)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", dir, file);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
}

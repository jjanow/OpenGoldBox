namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Curse of the Azure Bonds (DOS v1.3) folder, from the environment variable <c>GOLDBOX_COTAB_DIR</c>
/// (installed, or <c>DISK1.ARJ</c> and <c>SAVE.ARJ</c> of the WizardWorks image unpacked into one folder). Tests that
/// read it carry <see cref="CotabFactAttribute"/> and are skipped without it.
/// </summary>
public static class CotabData
{
    public const string EnvVar = "GOLDBOX_COTAB_DIR";

    public static string? Dir { get; } = Resolve();

    public static bool Present => Dir is not null && Fixtures is not null;

    public const string SkipReason = "needs the player's Curse of the Azure Bonds v1.3 files: set " + EnvVar +
                                     " (and the private fixtures tests/fixtures-private/cotab)";

    /// <summary>tests/fixtures-private/cotab (DOSBox-X runs of s74), or null.</summary>
    public static string? Fixtures { get; } = FindFixtures();

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d))
            return null;
        return Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("START.EXE", StringComparison.OrdinalIgnoreCase))
            && Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("ECL1.DAX", StringComparison.OrdinalIgnoreCase))
            ? d
            : null;
    }

    private static string? FindFixtures()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }
}

/// <summary>A fact that needs the Curse files and fixtures (<see cref="CotabData"/>); skipped without them.</summary>
public sealed class CotabFactAttribute : FactAttribute
{
    public CotabFactAttribute()
    {
        if (!CotabData.Present)
            Skip = CotabData.SkipReason;
    }
}

/// <summary>A theory that needs the Curse files and fixtures (<see cref="CotabData"/>); skipped without them.</summary>
public sealed class CotabTheoryAttribute : TheoryAttribute
{
    public CotabTheoryAttribute()
    {
        if (!CotabData.Present)
            Skip = CotabData.SkipReason;
    }
}

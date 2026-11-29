namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Hillsfar (DOS v1.2) folder, from the environment variable <c>GOLDBOX_HILLSFAR_DIR</c> (the
/// <c>HILLSFAR</c> folder of the Forgotten Realms Archives CD, disc 1; recipe in src/GoldBox.Core/README.md "Tools and
/// tests"). Tests that read it carry <see cref="HillsfarFactAttribute"/> and are skipped without it.
/// </summary>
public static class HillsfarData
{
    public const string EnvVar = "GOLDBOX_HILLSFAR_DIR";

    public static string? Dir { get; } = Resolve();

    public const string SkipReason = "needs the player's Hillsfar v1.2 files: set " + EnvVar;

    /// <summary>tests/fixtures-private/hillsfar (the DOSBox-X runs of s80), or null.</summary>
    public static string? Fixtures { get; } = CotabData.Fixtures is { } c
        ? Path.Combine(Path.GetDirectoryName(c)!, "hillsfar") is var h && Directory.Exists(h) ? h : null
        : null;

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d))
            return null;
        return Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("MAIN.EXE", StringComparison.OrdinalIgnoreCase))
            && Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("THIEF.PRE", StringComparison.OrdinalIgnoreCase))
            ? d
            : null;
    }
}

/// <summary>A fact that needs the Hillsfar files (<see cref="HillsfarData"/>); skipped without them.</summary>
public sealed class HillsfarFactAttribute : FactAttribute
{
    public HillsfarFactAttribute()
    {
        if (HillsfarData.Dir is null)
            Skip = HillsfarData.SkipReason;
    }
}

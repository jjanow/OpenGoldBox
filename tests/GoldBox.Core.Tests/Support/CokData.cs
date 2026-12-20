using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Champions of Krynn (DOS v1.2) folder, installed (the files
/// <c>tools/scripts/test_data.sh</c> lays out), from the environment variable <c>GOLDBOX_COK_DIR</c>. Tests that read it carry
/// <see cref="CokFactAttribute"/> and are skipped without it.
/// </summary>
public static class CokData
{
    public const string EnvVar = "GOLDBOX_COK_DIR";

    public static string? Dir { get; } = Resolve();

    public static bool Present => Dir is not null;

    public const string SkipReason = "needs the player's Champions of Krynn v1.2 files: set " + EnvVar;

    /// <summary>The folder; its <c>ECL1–3.DAX</c> are found the same way as PoR's.</summary>
    public static PorGameDirectory Open() => new(Dir ?? throw new InvalidOperationException(SkipReason));

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d))
            return null;
        return Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("ECL1.DAX", StringComparison.OrdinalIgnoreCase))
            ? d
            : null;
    }
}

/// <summary>A fact that needs the CoK files (<see cref="CokData"/>); skipped without them.</summary>
public sealed class CokFactAttribute : FactAttribute
{
    public CokFactAttribute()
    {
        if (!CokData.Present)
            Skip = CokData.SkipReason;
    }
}

/// <summary>A theory that needs the CoK files (<see cref="CokData"/>); skipped without them.</summary>
public sealed class CokTheoryAttribute : TheoryAttribute
{
    public CokTheoryAttribute()
    {
        if (!CokData.Present)
            Skip = CokData.SkipReason;
    }
}

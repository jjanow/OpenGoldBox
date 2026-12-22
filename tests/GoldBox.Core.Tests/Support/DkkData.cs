using GoldBox.Data.Games;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Death Knights of Krynn (DOS v1.10) folder, installed (the files
/// <c>tools/scripts/test_data.sh</c> lays out), from the environment variable <c>GOLDBOX_DKK_DIR</c>. Tests that read it carry
/// <see cref="DkkFactAttribute"/> and are skipped without it.
/// </summary>
public static class DkkData
{
    public const string EnvVar = "GOLDBOX_DKK_DIR";

    public static string? Dir { get; } = Resolve();

    public static bool Present => Dir is not null;

    public const string SkipReason = "needs the player's Death Knights of Krynn v1.10 files: set " + EnvVar;

    /// <summary>The folder; read as the importer reads it.</summary>
    public static DkkGameDirectory Open() => new(Dir ?? throw new InvalidOperationException(SkipReason));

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

/// <summary>A fact that needs the Death Knights files (<see cref="DkkData"/>); skipped without them.</summary>
public sealed class DkkFactAttribute : FactAttribute
{
    public DkkFactAttribute()
    {
        if (!DkkData.Present)
            Skip = DkkData.SkipReason;
    }
}

/// <summary>A theory that needs the Death Knights files (<see cref="DkkData"/>); skipped without them.</summary>
public sealed class DkkTheoryAttribute : TheoryAttribute
{
    public DkkTheoryAttribute()
    {
        if (!DkkData.Present)
            Skip = DkkData.SkipReason;
    }
}

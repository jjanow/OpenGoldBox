using GoldBox.Data.Games;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Gateway to the Savage Frontier (DOS v1.2) folder, installed (the files
/// <c>tools/scripts/test_data.sh</c> lays out), from the environment variable <c>GOLDBOX_GTSF_DIR</c>. Tests that read it carry
/// <see cref="GtsfFactAttribute"/> and are skipped without it.
/// </summary>
public static class GtsfData
{
    public const string EnvVar = "GOLDBOX_GTSF_DIR";

    public static string? Dir { get; } = Resolve();

    public static bool Present => Dir is not null;

    public const string SkipReason = "needs the player's Gateway to the Savage Frontier v1.2 files: set " + EnvVar;

    /// <summary>The folder; read as the importer reads it.</summary>
    public static GtsfGameDirectory Open() => new(Dir ?? throw new InvalidOperationException(SkipReason));

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d))
            return null;
        return Directory.EnumerateFiles(d).Any(f => Path.GetFileName(f).Equals("ECL2.DAX", StringComparison.OrdinalIgnoreCase))
            ? d
            : null;
    }
}

/// <summary>A fact that needs the Gateway files (<see cref="GtsfData"/>); skipped without them.</summary>
public sealed class GtsfFactAttribute : FactAttribute
{
    public GtsfFactAttribute()
    {
        if (!GtsfData.Present)
            Skip = GtsfData.SkipReason;
    }
}

/// <summary>A theory that needs the Gateway files (<see cref="GtsfData"/>); skipped without them.</summary>
public sealed class GtsfTheoryAttribute : TheoryAttribute
{
    public GtsfTheoryAttribute()
    {
        if (!GtsfData.Present)
            Skip = GtsfData.SkipReason;
    }
}

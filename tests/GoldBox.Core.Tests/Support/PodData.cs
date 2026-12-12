using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Pools of Darkness (DOS v1.00 / v1.10) folder, installed or unpacked from <c>POD1.EXE</c>–<c>POD4.EXE</c>
/// and <c>PODSAVE.EXE</c>, from the environment variable <c>GOLDBOX_POD_DIR</c> (tools/scripts/test_data.sh builds it).
/// Tests that read it carry <see cref="PodFactAttribute"/> and are skipped without it.
/// </summary>
public static class PodData
{
    public const string EnvVar = "GOLDBOX_POD_DIR";

    public static string? Dir { get; } = Resolve();

    public static bool Present => Dir is not null;

    public const string SkipReason = "needs the player's Pools of Darkness files: set " + EnvVar;

    /// <summary>The folder; its one <c>ECL1.DAX</c> is found the same way as PoR's.</summary>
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

/// <summary>A fact that needs the PoD files (<see cref="PodData"/>); skipped without them.</summary>
public sealed class PodFactAttribute : FactAttribute
{
    public PodFactAttribute()
    {
        if (!PodData.Present)
            Skip = PodData.SkipReason;
    }
}

/// <summary>A theory that needs the PoD files (<see cref="PodData"/>); skipped without them.</summary>
public sealed class PodTheoryAttribute : TheoryAttribute
{
    public PodTheoryAttribute()
    {
        if (!PodData.Present)
            Skip = PodData.SkipReason;
    }
}

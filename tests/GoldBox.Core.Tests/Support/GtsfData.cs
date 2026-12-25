using GoldBox.Data.Games;
using GoldBox.Data.Module.Gtsf;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Gateway to the Savage Frontier (DOS v1.2) folder, installed (the files
/// <c>tools/scripts/test_data.sh</c> lays out), from the environment variable <c>GOLDBOX_GTSF_DIR</c>. Tests that read it carry
/// <see cref="GtsfFactAttribute"/> and are skipped without it.
/// </summary>
public static class GtsfData
{
    public const string EnvVar = "GOLDBOX_GTSF_DIR";

    /// <summary>The variable of the v1.00 folder.</summary>
    public const string EnvVar10 = "GOLDBOX_GTSF10_DIR";

    public static string? Dir { get; } = Resolve(EnvVar);

    public static string? Dir10 { get; } = Resolve(EnvVar10);

    public static bool Present => Dir is not null;

    public const string SkipReason = "needs the player's Gateway to the Savage Frontier v1.2 files: set " + EnvVar;

    /// <summary>The folder; read as the importer reads it.</summary>
    public static GtsfGameDirectory Open() => new(Dir ?? throw new InvalidOperationException(SkipReason));

    private static string? Resolve(string variable)
    {
        var d = Environment.GetEnvironmentVariable(variable);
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

/// <summary>A fact that needs both DOS releases, v1.2 (<see cref="GtsfData"/>) and v1.00 (<c>GOLDBOX_GTSF10_DIR</c>).</summary>
public sealed class Gtsf10FactAttribute : FactAttribute
{
    public Gtsf10FactAttribute()
    {
        if (GtsfData.Dir10 is null)
            Skip = "needs the player's Gateway to the Savage Frontier v1.00 files: set " + GtsfData.EnvVar10;
        else if (!GtsfData.Present)
            Skip = GtsfData.SkipReason;
    }
}

/// <summary>The player's Gateway Amiga v1.00 disks, unpacked (<c>GOLDBOX_GTSF_AMIGA_DIR</c>; <c>tools/scripts/test_data.sh</c>).</summary>
public static class GtsfAmigaData
{
    public const string EnvVar = "GOLDBOX_GTSF_AMIGA_DIR";

    public const string SkipReason = "needs the player's Gateway to the Savage Frontier Amiga v1.00 disks, unpacked: set " + EnvVar;

    /// <summary>The folder when it holds every library the import reads, else null.</summary>
    public static string? Dir { get; } =
        Environment.GetEnvironmentVariable(EnvVar) is { Length: > 0 } d && Directory.Exists(d) && GtsfAmigaArtImport.Missing(d).Count == 0 ? d : null;
}

/// <summary>A fact that needs Gateway's DOS files and its Amiga disks (<see cref="GtsfAmigaData"/>).</summary>
public sealed class GtsfAmigaFactAttribute : FactAttribute
{
    public GtsfAmigaFactAttribute()
    {
        if (GtsfAmigaData.Dir is null)
            Skip = GtsfAmigaData.SkipReason;
        else if (!GtsfData.Present)
            Skip = GtsfData.SkipReason;
    }
}

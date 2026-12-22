using GoldBox.Data.Module.Cok;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Champions of Krynn Amiga v1.0 disks 1–3, unpacked (<c>Disk One</c>, <c>Disk Two</c>, <c>Disk Three</c>), from
/// <c>GOLDBOX_COK_AMIGA_DIR</c> (tools/scripts/test_data.sh builds it). Tests that read them carry
/// <see cref="CokAmigaFactAttribute"/> and are skipped without them.
/// </summary>
public static class CokAmigaData
{
    public const string EnvVar = "GOLDBOX_COK_AMIGA_DIR";

    public const string SkipReason = "needs the player's Champions of Krynn Amiga v1.0 disks 1–3, unpacked: set "
        + EnvVar + " (tools/scripts/test_data.sh)";

    /// <summary>The folder when it holds every picture file the import reads, else null.</summary>
    public static string? Dir { get; } =
        Environment.GetEnvironmentVariable(EnvVar) is { Length: > 0 } d && CokAmigaArtImport.Missing(d).Count == 0 ? d : null;
}

/// <summary>A fact that needs CoK's Amiga disks (<see cref="CokAmigaData"/>); with <paramref name="dos"/> CoK DOS's folder too.</summary>
public sealed class CokAmigaFactAttribute : FactAttribute
{
    public CokAmigaFactAttribute(bool dos = false)
    {
        if (CokAmigaData.Dir is null)
            Skip = CokAmigaData.SkipReason;
        else if (dos && !CokData.Present)
            Skip = CokData.SkipReason;
    }
}

using GoldBox.Data.Module.Dkk;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Death Knights of Krynn Amiga v1.0 disks, unpacked, from <c>GOLDBOX_DKK_AMIGA_DIR</c>
/// (tools/scripts/test_data.sh builds it), and the DOS folder the art is paired with (<c>GOLDBOX_DKK_DIR</c>). Tests that
/// read them carry <see cref="DkkAmigaFactAttribute"/> and are skipped without them.
/// </summary>
public static class DkkAmigaData
{
    public const string EnvVar = "GOLDBOX_DKK_AMIGA_DIR", DosEnvVar = "GOLDBOX_DKK_DIR";

    public const string SkipReason = "needs the player's Death Knights of Krynn Amiga v1.0 disks, unpacked: set " + EnvVar + " (tools/scripts/test_data.sh)";

    public const string DosSkipReason = "needs the player's Death Knights of Krynn v1.10 files: set " + DosEnvVar;

    /// <summary>The folder when it holds every file the import reads, else null.</summary>
    public static string? Dir { get; } =
        Environment.GetEnvironmentVariable(EnvVar) is { Length: > 0 } d && DkkAmigaArtImport.Missing(d).Count == 0 ? d : null;

    public static string? DosDir { get; } =
        Environment.GetEnvironmentVariable(DosEnvVar) is { Length: > 0 } d && File.Exists(Path.Combine(d, "PIC1.DAX")) ? d : null;
}

/// <summary>A fact that needs the Death Knights Amiga disks (<see cref="DkkAmigaData"/>); with <paramref name="dos"/> the DOS folder too.</summary>
public sealed class DkkAmigaFactAttribute : FactAttribute
{
    public DkkAmigaFactAttribute(bool dos = false)
    {
        if (DkkAmigaData.Dir is null)
            Skip = DkkAmigaData.SkipReason;
        else if (dos && DkkAmigaData.DosDir is null)
            Skip = DkkAmigaData.DosSkipReason;
    }
}

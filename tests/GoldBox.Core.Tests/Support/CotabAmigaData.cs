namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Curse of the Azure Bonds Amiga v1.0 disk 1, unpacked (the program <c>Curse</c> and <c>DISKA</c> with
/// <c>SOUNDS.GLB</c> and <c>CURSE.SLB</c>), from <c>GOLDBOX_COTAB_AMIGA_DIR</c> (tools/scripts/test_data.sh builds it).
/// Tests that read it carry <see cref="CotabAmigaFactAttribute"/> and are skipped without it.
/// </summary>
public static class CotabAmigaData
{
    public const string EnvVar = "GOLDBOX_COTAB_AMIGA_DIR";

    public static string? Dir { get; } = Resolve();

    public const string SkipReason = "needs the player's Curse of the Azure Bonds Amiga v1.0 disk 1, unpacked: set " + EnvVar;

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d)
            || GoldBox.Data.Module.Cotab.CotabAmigaSoundImport.Find(d, "SOUNDS.GLB") is null ? null : d;
    }
}

/// <summary>A fact that needs Curse's Amiga disk (<see cref="CotabAmigaData"/>); skipped without it.</summary>
public sealed class CotabAmigaFactAttribute : FactAttribute
{
    public CotabAmigaFactAttribute()
    {
        if (CotabAmigaData.Dir is null)
            Skip = CotabAmigaData.SkipReason;
    }
}

/// <summary>
/// A fact that needs both of Curse's Amiga disks unpacked under <see cref="CotabAmigaData.EnvVar"/> (disk 2's
/// <c>PIC.TLB</c> found there, as tools/scripts/test_data.sh unpacks them); skipped without them, and, with
/// <paramref name="dos"/>, without Curse DOS's folder too.
/// </summary>
public sealed class CotabAmigaArtFactAttribute : FactAttribute
{
    public const string SkipReason = "needs the player's Curse of the Azure Bonds Amiga v1.0 disks 1 and 2, unpacked: set "
        + CotabAmigaData.EnvVar + " (tools/scripts/test_data.sh)";

    public static string? Dir { get; } =
        CotabAmigaData.Dir is { } d && GoldBox.Data.Module.Cotab.CotabAmigaSoundImport.Find(d, "PIC.TLB") is not null ? d : null;

    public CotabAmigaArtFactAttribute(bool dos = false)
    {
        if (Dir is null)
            Skip = SkipReason;
        else if (dos && DosDir is null)
            Skip = "needs the player's Curse of the Azure Bonds v1.3 files as well: set " + CotabData.EnvVar;
    }

    /// <summary>The Curse DOS folder (its DAX files), or null.</summary>
    public static string? DosDir { get; } =
        Environment.GetEnvironmentVariable(CotabData.EnvVar) is { Length: > 0 } p && File.Exists(Path.Combine(p, "CBODY.DAX")) ? p : null;
}

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Secret of the Silver Blades Amiga v1.0 disks 1 and 2, unpacked (the program <c>Secret</c>, <c>DISK1</c>
/// and <c>DISK2</c>), from <c>GOLDBOX_SOTSB_AMIGA_DIR</c> (tools/scripts/test_data.sh builds it). Tests that read
/// them carry <see cref="SotsbAmigaFactAttribute"/> and are skipped without them.
/// </summary>
public static class SotsbAmigaData
{
    public const string EnvVar = "GOLDBOX_SOTSB_AMIGA_DIR";

    public const string SkipReason = "needs the player's Secret of the Silver Blades Amiga v1.0 disks 1 and 2, unpacked: set "
        + EnvVar + " (tools/scripts/test_data.sh)";

    /// <summary>The folder when it holds both disks (disk 1's <c>SECRET.SLB</c>, disk 2's <c>PIC.TLB</c>), else null.</summary>
    public static string? Dir { get; } = Resolve();

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) || !GoldBox.Data.Dax.CotabAmigaArt.IsSotsb(d))
            return null;
        return GoldBox.Data.Dax.CotabAmigaArt.Files(d).Any(p => Path.GetFileName(p).Equals("PIC.TLB", StringComparison.OrdinalIgnoreCase)) ? d : null;
    }
}

/// <summary>
/// A fact that needs SotSB's Amiga disks (<see cref="SotsbAmigaData"/>); skipped without them and, with
/// <paramref name="dos"/>, without SotSB DOS's folder too.
/// </summary>
public sealed class SotsbAmigaFactAttribute : FactAttribute
{
    public SotsbAmigaFactAttribute(bool dos = false)
    {
        if (SotsbAmigaData.Dir is null)
            Skip = SotsbAmigaData.SkipReason;
        else if (dos && !SotsbData.Present)
            Skip = SotsbData.SkipReason;
    }
}

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's Pools of Darkness Amiga v1.0 disks 1–3, unpacked (the program <c>Pools of Darkness</c>, <c>DISK1</c>,
/// <c>Disk2</c> and <c>Disk3</c>), from <c>GOLDBOX_POD_AMIGA_DIR</c> (tools/scripts/test_data.sh builds it). Tests that
/// read them carry <see cref="PodAmigaFactAttribute"/> and are skipped without them.
/// </summary>
public static class PodAmigaData
{
    public const string EnvVar = "GOLDBOX_POD_AMIGA_DIR";

    public const string SkipReason = "needs the player's Pools of Darkness Amiga v1.0 disks 1–3, unpacked: set "
        + EnvVar + " (tools/scripts/test_data.sh)";

    /// <summary>The folder when it holds the three disks (disk 1's <c>pod.mx</c>, disk 2's <c>PIC.TLB</c>, disk 3's <c>CBODY.TLB</c>), else null.</summary>
    public static string? Dir { get; } = Resolve();

    private static string? Resolve()
    {
        var d = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) || !GoldBox.Data.Dax.PodAmigaArt.IsPod(d))
            return null;
        var names = GoldBox.Data.Dax.CotabAmigaArt.Files(d).Select(p => Path.GetFileName(p).ToUpperInvariant()).ToHashSet();
        return names.Contains("PIC.TLB") && names.Contains("CBODY.TLB") ? d : null;
    }
}

/// <summary>
/// A fact that needs PoD's Amiga disks (<see cref="PodAmigaData"/>); skipped without them and, with
/// <paramref name="dos"/>, without PoD DOS's folder too.
/// </summary>
public sealed class PodAmigaFactAttribute : FactAttribute
{
    public PodAmigaFactAttribute(bool dos = false)
    {
        if (PodAmigaData.Dir is null)
            Skip = PodAmigaData.SkipReason;
        else if (dos && !PodData.Present)
            Skip = PodData.SkipReason;
    }
}

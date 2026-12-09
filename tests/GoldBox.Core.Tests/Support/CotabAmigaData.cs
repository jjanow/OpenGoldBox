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

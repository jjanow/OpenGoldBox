namespace GoldBox.Core.Tests.Support;

/// <summary>
/// A fact that reads only the Amiga program and disk files (<see cref="PorAmigaData"/>'s folder, no DOS files); skipped
/// with a reason naming <c>GOLDBOX_POR_AMIGA_DIR</c> without them.
/// </summary>
public sealed class PorAmigaProgramFactAttribute : FactAttribute
{
    public PorAmigaProgramFactAttribute()
    {
        if (!PorAmigaData.Usable)
            Skip = PorAmigaData.Dir is not null && PorAmigaData.Missing is not null
                ? PorAmigaData.Missing
                : "needs the player's Pool of Radiance Amiga v1.0 files: set " + PorAmigaData.EnvVar;
    }
}

using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's SotSB folder read as SotSB content (<see cref="GameProfiles.Sotsb"/>, VM <c>ecl-sotsb-1.3</c>) for the
/// host tests, until the importer's module exists: no program tables, the no-wrap scripts {0, 80} (survey-sotsb.md §9.5).
/// </summary>
public sealed class SotsbContent(string root) : DaxGameDirectory(root, GameProfiles.Sotsb), IGameContent
{
    public override PorProgramData? Program() => null;

    public override bool NoWrapOffMap(int script) => script is 0 or 80;
}

/// <summary>
/// A SotSB host test: needs the SotSB folder and PoR's, whose view art stands in for SotSB's (its 3D view tables and
/// wall tiles are not read yet; PoR's structure search finds no view table in SotSB's expanded START.EXE and its
/// 8X8D1 has no block 1). Display only: nothing the VM reads.
/// </summary>
public sealed class SotsbHostFactAttribute : FactAttribute
{
    public SotsbHostFactAttribute()
    {
        if (!SotsbData.Present)
            Skip = SotsbData.SkipReason;
        else if (PorData.Dir is null)
            Skip = "needs the player's Pool of Radiance files for the stand-in 3D view tables: set GOLDBOX_POR_DIR";
    }
}

using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The player's SotSB folder read as SotSB content (<see cref="GameProfiles.Sotsb"/>, VM <c>ecl-sotsb-1.3</c>) for the
/// host tests, until the importer's module exists: no program tables but the 3D view's (sotsb-view3d.md), the no-wrap
/// scripts {0, 80} (survey-sotsb.md §9.5).
/// </summary>
public sealed class SotsbContent(string root) : DaxGameDirectory(root, GameProfiles.Sotsb), IGameContent
{
    private readonly Lazy<PorViewTables?> _view = new(() => new SotsbGameDirectory(root).ViewTables());

    public override PorProgramData? Program() => null;

    public PorViewTables? ViewTables() => _view.Value;

    public override bool NoWrapOffMap(int script) => script is 0 or 80;
}

/// <summary>
/// A SotSB host test: needs the SotSB folder (its own 3D view tables and wall tiles since s155, sotsb-view3d.md).
/// </summary>
public sealed class SotsbHostFactAttribute : FactAttribute
{
    public SotsbHostFactAttribute()
    {
        if (!SotsbData.Present)
            Skip = SotsbData.SkipReason;
    }
}

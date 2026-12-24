using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Gateway to the Savage Frontier (DOS) folder (docs/re/survey-gtsf.md): disks 2-6 through the shared DAX access, scripts under
/// <c>ecl-gtsf-1.2</c>. Its program is GAME.EXE with GAME.OVR (no START.EXE) and its item table is <c>ITEMS.1</c>.
/// </summary>
public sealed class GtsfGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Gtsf), IGameContent
{
    public override PorProgramData? Program() => null;

    /// <summary>No script has the off-map set (<c>[?]</c>, taken from Curse).</summary>
    public override bool NoWrapOffMap(int script) => false;
}

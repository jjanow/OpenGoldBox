using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Curse of the Azure Bonds (DOS) folder (docs/re/survey-cotab.md): disks 1–6 through the shared DAX
/// access, scripts under <c>ecl-cotab-1.3</c> (docs/re/cotab-ecl.md). The program's tables, texts and sound are not
/// located yet (survey §8.10 `[?]`), so <see cref="Program"/> answers null, and with it the overland and the sound.
/// </summary>
public sealed class CotabGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Cotab)
{
    public override PorProgramData? Program() => null;

    /// <summary>[?] Curse's no-wrap script set is not read (survey-cotab.md §2; PoR's is 0 and 10, SotSB's 0 and 80): every script wraps.</summary>
    public override bool NoWrapOffMap(int script) => false;
}

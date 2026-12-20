using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Champions of Krynn (DOS) folder (docs/re/survey-cok.md): disks 1–3 through the shared DAX access, scripts
/// under <c>ecl-cok-1.2</c>, the wallsets, monsters, item, treasure and effect lists banked by disk (the VM profile's
/// <c>BankedKinds</c>; docs/re/cok-ecl.md section 5). The program's tables, texts and sound are not read yet (step 4
/// G5), so <see cref="Program"/> answers null.
/// </summary>
public sealed class CokGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Cok), IGameContent
{
    public override PorProgramData? Program() => null;

    /// <summary>
    /// <c>[?]</c> Which scripts read off-map squares as 0 instead of wrapping is not read from CoK's map accessors yet: none
    /// (Curse's and PoD's answer) until G5 reads them (<see cref="Module.Cok.CokImporter.NoWrapScripts"/>).
    /// </summary>
    public override bool NoWrapOffMap(int script) => Module.Cok.CokImporter.NoWrapScripts.Contains(script);
}

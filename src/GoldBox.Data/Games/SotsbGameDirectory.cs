using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Secret of the Silver Blades (DOS) folder (docs/re/survey-sotsb.md): disks 1–3 through the shared DAX
/// access, scripts under <c>ecl-sotsb-1.3</c>, monsters always from <c>MON1</c> (the VM profile does not bank them). The
/// program's tables, texts and sound are not read here yet, so <see cref="Program"/> answers null.
/// </summary>
public sealed class SotsbGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Sotsb), IGameContent
{
    public override PorProgramData? Program() => null;

    // ItemClassBits: left to IGameContent's null, as GameModule.ItemClassBits answers null for SotSB's seven classes
    // (it wants eight). The module's records/itemTypes.json carries the seven (Module.Sotsb.SotsbItemClassBits) [?]
    // until the engine takes a seven-class list.

    /// <summary>
    /// Off-map squares read 0 instead of wrapping only while the running script is 0 or 80 (survey-sotsb.md §9 item 5;
    /// PoR's set is 0 and 10).
    /// </summary>
    public override bool NoWrapOffMap(int script) => Module.Sotsb.SotsbImporter.NoWrapScripts.Contains(script);
}

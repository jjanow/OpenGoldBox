namespace GoldBox.Client;

/// <summary>
/// The 1992 shell's standard rules the Client turns on for every game it runs (s193; backlog step 18b): a module may
/// forbid one through the manifest's features block (step 18c). Core keeps each program's own rule as its default,
/// for the oracles.
/// </summary>
internal static class ShellStandards
{
    /// <summary>
    /// Rest re-memorising (merge step 2, s196): whether the cast's slot removal (START 0x202B, Core's
    /// <see cref="GoldBox.Core.Game.FightSpells.RemoveSpell(GoldBox.Core.Ecl.EclCharacter, int, bool?)"/>, fights and
    /// camp alike) keeps a cast spell pending for the next rest, as Pools of Darkness's <c>tpov_00ec:186d</c> does. The
    /// Client sets it on each game's state (<see cref="GoldBox.Core.Ecl.EclMemory.KeepCastSpells"/>, per session):
    /// <c>features.restMemorizes</c> false empties the slot on every game, PoD included; none: the standard, yes.
    /// </summary>
    internal static bool KeepCast(GoldBox.Data.Module.ModuleFeatures? features) => features?.RestMemorizes ?? true;
}

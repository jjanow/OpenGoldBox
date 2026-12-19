using System.Runtime.CompilerServices;
using GoldBox.Core.Game;

namespace GoldBox.Client;

/// <summary>
/// The 1992 shell's standard rules the Client turns on for every game as soon as it loads (s193; backlog step 18b): a
/// module may forbid one once the manifest's features block exists (step 18c). Core keeps each program's own rule as
/// its default, for the oracles.
/// </summary>
internal static class ShellStandards
{
    /// <summary>
    /// Rest re-memorising (merge step 2, s196): the cast's slot removal (START 0x202B, Core's
    /// <see cref="FightSpells.RemoveSpell"/>, fights and camp alike) keeps a cast spell pending for the next rest, as Pools
    /// of Darkness's <c>tpov_00ec:186d</c> does.
    /// </summary>
    [ModuleInitializer]
    internal static void Apply() => FightSpells.KeepCastSpells = () => KeepCast(Features());

    /// <summary>Whether a cast spell stays pending under <paramref name="features"/> (none: the standard, yes).</summary>
    internal static bool KeepCast(GoldBox.Data.Module.ModuleFeatures? features) => features?.RestMemorizes ?? true;

    /// <summary>
    /// The running module's features (step 18c; the Client sets it to its player's): <c>features.restMemorizes</c> false
    /// empties a cast spell's slot as PoR, Curse and SotSB do. Null: none running, the standard rule. <see cref="FightSpells.KeepCastSpells"/>
    /// is one static for the process, so it follows whichever game runs (one at a time in the Client).
    /// </summary>
    internal static Func<GoldBox.Data.Module.ModuleFeatures?> Features { get; set; } = static () => null;
}

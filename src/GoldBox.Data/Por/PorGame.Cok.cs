using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Por;

/// <summary>
/// Champions of Krynn v1.2 on the game host (s220 lane X): what the encounter host and the VM need from the game. The
/// encounter opcodes pick CoK's bodies by themselves (<see cref="EncounterHost.LoadMonster"/> → <see cref="CokEclMonsters"/>,
/// <see cref="EncounterHost.Treasure"/> → <see cref="CokEclTreasure"/>, CoK's monster loader <c>tpov_009e:161b</c>);
/// wired here: the level word and the program's stat recalculation.
/// </summary>
public sealed partial class PorGame
{
    /// <summary>CoK's level word $4CF4 (globals +0x3E8; <c>tpov_009a:2272</c>'s menu writes 1–5), read by LOADMON.</summary>
    public const ushort CokDifficultyCell = 0x4CF4;

    /// <summary>
    /// CoK's host parts, the one entry point (s220 lanes X and W, joined by Z1): the level word LOADMON reads; LoadChar's /
    /// ADDNPC's recalculations <c>tpov_00e6:0d20</c> / <c>tpov_00f7:0433</c> (<see cref="CokRecalc.Attach"/>, a game
    /// folder's data segment; a module's rules files do not carry their tables [?]: the records stay as stored, with a
    /// diagnostic), the outside engine's recalculation, and the item handler <c>tpov_00a8:1d96</c> that ROB's and
    /// DESTROY ITEMS' unready runs (<see cref="EclVm.CokItemHandler"/>, <see cref="CokItems.Handler"/>).
    /// </summary>
    private void WireCok(FightKit? kit)
    {
        // tpov_003e:0465: a hostile record's HP and maximum scaled for the word 1-5 (CokEclMonsters.Level); a module
        // that forbids the level choice plays at its default. Anything else scales nothing, as the program.
        var features = Module.ModuleFeatures.Of(Content);
        Encounter.Difficulty = () => features.Level(CokEclMonsters.Level(Memory.Read(CokDifficultyCell)));
        if (kit?.CokRecalc is { } recalc)
        {
            recalc.Attach(Vm);
            OutsideEffects.Recalculate = c => Vm.CokStatRecalc?.Invoke(c);
        }
        Vm.CokItemHandler = (c, readied, item) => CokItems.Handler(c, readied, item,
            new CokItemCalls(OutsideEffects, m => Vm.Diagnostics.Add("(b) " + m)));
    }
}

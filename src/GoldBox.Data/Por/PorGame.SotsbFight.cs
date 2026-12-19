using GoldBox.Core.Game;

namespace GoldBox.Data.Por;

/// <summary>
/// Secret of the Silver Blades' encounter wiring on the host (docs/re/sotsb-party.md §4c): LOADMON's difficulty scaling
/// (<c>tpov_0050:040e</c>, the level $4CF4, always on in SotSB; the loader itself is <c>SotsbNpcLoader</c>).
/// </summary>
public sealed partial class PorGame
{
    /// <summary>VM $4CF4: SotSB's difficulty level (globals word 500; 0–4, docs/re/sotsb-difficulty.md).</summary>
    public const ushort SotsbDifficultyCell = 0x4CF4;

    private void WireSotsbEncounter()
    {
        // tpov_0050:040e: a hostile record's HP and maximum scaled when the level is below 5 (DifficultyRules: the
        // program's rule, the wrap above 255 fixed). The player's DIFFICULTY option (a PoR option) is not read here.
        // A module that forbids the level choice (features.difficulty, step 18c) plays at its default.
        var features = Module.ModuleFeatures.Of(Content);
        // A word above 4 (never written by the menu) passes through: ScaleMonster scales nothing for it, as the program.
        Encounter.Difficulty = () => features.Level((DifficultyLevel)Memory.Read(SotsbDifficultyCell));
    }
}

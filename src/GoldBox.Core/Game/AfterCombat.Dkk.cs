using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Game;

// Death Knights of Krynn's after-combat step (unit tpov_003b): Champions' (AfterCombat.Cok.cs) with the differences below.
// Oracle: tools/scripts/dkk_town_oracle.py.
public sealed partial class AfterCombat
{
    /// <summary>The effects the results <c>tpov_003b:0506</c> end on every member (DS:455D, nineteen).</summary>
    public static readonly byte[] DkkEndedEffects =
        [0x03, 0x06, 0x0B, 0x0D, 0x15, 0x17, 0x1B, 0x1E, 0x23, 0x28, 0x34, 0x35, 0x39, 0x1F, 0x4D, 0x6B, 0x6C, 0x6F, 0x76];

    /// <summary>Tested before <see cref="IsCok"/>, which it implies. The step <c>:1318</c> hands no held item back, takes no
    /// share for hired members and knows no bank fee.</summary>
    private bool IsDkk => _memory.Profile.Handlers == EclHandlerSet.Dkk;

    /// <summary><c>tpov_00cf:38c7</c> into rec 0xC6, which the award <c>:02fa</c> writes for each member it pays
    /// (<see cref="DkkTempleSpells.SetCanTrain"/>). Null: the byte keeps its value.</summary>
    public Action<EclCharacter>? CanTrain { get; init; }

    /// <summary>
    /// The summary <c>tpov_003b:09b7</c>: Curse's lines and state (<see cref="CotabSummary"/>); the experience lines only
    /// while $4CF5 = 0; row 10 always says whether there is treasure (<see cref="AfterCombatOutcome.TreasureLine"/>).
    /// </summary>
    public AfterCombatOutcome DkkSummary(AfterCombatOutcome outcome) => CotabSummary(outcome) with
    {
        ExperienceShown = _memory.ReadByteAt(SotsbNoExperienceCell) == 0,
        TreasureLine = true,
    };
}

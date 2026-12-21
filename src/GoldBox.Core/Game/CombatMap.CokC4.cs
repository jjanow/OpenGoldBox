using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's enemy count (s221 lane C4).</summary>
public sealed partial class CombatMap
{
    /// <summary>DS:71A7, the kender who yelled this fight (<see cref="Fight.CokYeller"/> sets it).</summary>
    public EclCharacter? CokYeller { get; set; }

    /// <summary>
    /// The tail of CoK's enemy count <c>tpov_00e6:26e2</c> (Curse's <c>tpov_00ed:25e0</c> plus this step): when the
    /// counting creature carries effect 0x5B (<see cref="Fight.CokYellEffect"/>, a kender's yell, through the search
    /// <c>tpov_00e6:2447</c>), the first enemy in the list DS:714C + k whose record pointer is the yeller DS:71A7 trades
    /// places with the first entry, so the yeller is the first candidate of the guards, the free attacks and the AI.
    /// Checked by <c>cok_c4_moves_oracle.py</c> "count" (CokMovesProgramTests).
    /// </summary>
    private void CokYellerFirst(EclCharacter c)
    {
        if (!c.HasEffect(Fight.CokYellEffect))
            return;
        for (int k = 0; k < PotentialTargets.Count; k++)
        {
            if (!ReferenceEquals(SlotCreature(PotentialTargets[k]), CokYeller))
                continue;
            (PotentialTargets[k], PotentialTargets[0]) = (PotentialTargets[0], PotentialTargets[k]);
            return;
        }
    }
}

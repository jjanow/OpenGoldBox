namespace GoldBox.Core.Game;

public sealed partial class FightSpells
{
    /// <summary>DKoK's target pick for the computer, <c>tpov_0089:1ff7</c>(var found, 1, spell): PoD's
    /// <see cref="PodAim.Pick"/> with DKoK's worths; its list, square and several-targets flag become this unit's.</summary>
    private bool PickAutoDkk(PodAim aim, int spell)
    {
        bool found = aim.Pick(spell, ai: true);
        Targets.Clear();
        Targets.AddRange(aim.Targets.OfType<Ecl.EclCharacter>());
        Effects.Cells.MultiTarget = aim.MultiTarget;
        AimedSquare = aim.AimSquare;
        CotabPickOverBudget = aim.OverBudget; // the hold loop spares the last target of an exceeded budget only
        return found;
    }
}

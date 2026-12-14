using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the pick the spell unit's effect handlers call in a fight (DS:AB3E entry 0, which the fight
// start tpov_005f:010e sets to tpov_00a1:0057 = PoD tpov_00a1:1f46; s176 lane E3, docs/re/pod-spells.md section 8).
public sealed partial class EffectHandlers
{
    /// <summary>[Test seam] The fight pick (spells, spell) → found; the oracle answers it from the case.</summary>
    internal Func<FightSpells, int, bool>? PodSpellPickSeam { get; set; }

    /// <summary>
    /// PoD DS:AB3E entry 0 in a fight, PoD <c>tpov_00a1:1f46</c>(var found, ai 1, spell) (<see cref="PodAim.Pick"/>,
    /// oracle-confirmed): its targets become the spells' list (DS:AD3A / AD3B), its square the aim (DS:AE5B / AE5C) and
    /// DS:A7DC its multi-target flag.
    /// </summary>
    internal bool PodFightPick(Fight f, FightSpells s, int spell)
    {
        if (PodSpellPickSeam is { } seam)
            return seam(s, spell);
        var aim = new PodAim(f, s.Table) { RangeSeam = s.Range }; // PoD tpov_00bb:0d5b (FightSpells.PodRange)
        bool found = aim.Pick(spell, ai: true);
        s.Targets.Clear();
        s.Targets.AddRange(aim.Targets);
        s.Aim = aim.AimSquare;
        Cells.MultiTarget = aim.MultiTarget;
        return found;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Gateway to the Savage Frontier v1.2's cast (tpov_0097:2a54, tpov_00d3:1356; docs/re/gtsf-fight.md "Casting") where it is
// not Curse's: the computer aims first and keeps a spell it can aim at nobody.
public sealed partial class FightSpells
{
    /// <summary>The healing spells (the set at <c>tpov_0097:2027</c>): the computer aims them at who needs them.</summary>
    public static bool GtsfHeals(int spell) => spell is 3 or 0x3A or 0x47;

    /// <summary>Effects taken off under the lock (DS:825C set before each): every record of each goes.</summary>
    private void GtsfTakeOff(EclCharacter c, params byte[] ids)
    {
        foreach (var id in ids)
        {
            Effects.Cells.Lock = 1;
            Effects.RemoveEffect(c, id);
        }
        Effects.Cells.Lock = 0;
    }

    /// <summary>The cast running is the computer's: nobody to aim at leaves the spell as it was.</summary>
    private bool _gtsfAuto;

    private bool CastNowGtsf(Fight fight, EclCharacter caster, int spell)
    {
        _gtsfAuto = true;
        _gtsfNoTarget = false;
        try
        {
            CastNow(fight, caster, spell, () =>
            {
                bool picked = PickAuto(fight, caster, spell);
                _gtsfAuto = !picked;
                _gtsfNoTarget = !picked;
                return picked;
            });
            return !_gtsfNoTarget;
        }
        finally
        {
            _gtsfAuto = false;
        }
    }

    /// <summary>The last computer's cast found nobody to aim at.</summary>
    private bool _gtsfNoTarget;

    /// <summary>
    /// <c>tpov_0097:2a54</c> for the computer. A spell without delay is cast at once and the turn is over, <b>but not the
    /// creature's actions</b>: with the initiative it had it is picked again, so a monster may cast such a spell several
    /// times in a round. A spell with a delay is begun only when it
    /// has somebody to aim at now. False: nothing cast, the turn goes on.
    /// </summary>
    private bool CastAutoGtsf(Fight fight, EclCharacter caster, int spell)
    {
        Bind(fight);
        if (spell <= 0 || !UsableInCombat(spell))
            return false;
        var rec = fight.Record(caster);
        if (CastingTime(spell) == 0)
        {
            sbyte initiative = rec.InitiativeValue;
            if (!CastNowGtsf(fight, caster, spell))
                return false;
            if (rec.InitiativeValue != initiative || caster[FightRules.InPlay] == 0)
                FightRules.EndActions(rec);
            else
                fight.Postpone(caster, initiative);
            return true;
        }
        return PickAuto(fight, caster, spell) && Begin(fight, caster, spell, () => true);
    }
}

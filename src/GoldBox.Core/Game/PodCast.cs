using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's fight Cast (<see cref="PodCast.Cast"/>) asks of the host: the spell menu, the messages and the
/// casting of other units. docs/re/pod-combat-ai.md section 11.</summary>
public interface IPodCastHost
{
    /// <summary>PoD <c>tpov_00aa:30f3</c>(var, var, 1, 0): the player's spell menu; the spell chosen, 0 for none.</summary>
    byte ChooseSpell();
    /// <summary>PoD <c>tpov_00ec:1aac</c> with the text at CS:24AE: the spell cannot be cast in a fight.</summary>
    void CannotCastHere();
    /// <summary>PoD <c>tpov_00ec:324c</c>, DS:AEF0 := 1, DS:AEEF := 1, the caster's panel (<c>tpov_0135:141f</c>(c, 3,
    /// 1)) and the caster shown (<c>tpov_00ec:0c95</c>): the player's cast screen.</summary>
    void PlayerCastScreen(EclCharacter caster);
    /// <summary>Dark Queen: fire, lightning and gas are of no use under water.</summary>
    void FailsUnderWater() => CannotCastHere();
    /// <summary>PoD <c>tpov_00bb:121c</c>(var done, 1, flag, spell): the spell cast now.</summary>
    void CastNow(int spell, byte flag);
    /// <summary>PoD <c>tpov_00ec:2cf6</c>(caster): done after casting.</summary>
    bool AfterCast(EclCharacter caster);
    /// <summary>PoD <c>tpov_00ec:1b08</c>(1, 0x0A) with the caster's name and the text at CS:24BE: the spell begins.</summary>
    void Begins(EclCharacter caster);
    /// <summary>PoD <c>tpov_00e2:1374</c>(1, 2): 1d2.</summary>
    int RollD2();
}

/// <summary>
/// PoD's fight Cast, unit <c>tpov_00a1</c> (docs/re/pod-combat-ai.md section 11): PoD <c>tpov_00a1:24cd</c> (Curse
/// <c>tpov_008d:276d</c>, SotSB <c>tpov_00c9:2558</c>) on the turn order DS:AEED + 4k (index DS:B011).
/// </summary>
public static class PodCast
{
    /// <summary>
    /// PoD <c>tpov_00a1:24cd</c>(spell, flag, var done): the current creature casts. Spell 0: the player's spell menu.
    /// A spell whose table byte 0x0B is 0 cannot be cast in a fight (the message; none). Flag 0 (the player): the cast
    /// screen. Then with a spell: its casting time t = table byte 0x0C div 3; t = 0: cast now (PoD
    /// <c>tpov_00bb:121c</c>) and done := PoD <c>tpov_00ec:2cf6</c>; else done, the message, the combat record's spell
    /// (+0) := spell, the initiative (+3, signed) − t when above t, else 1, and the caster moves down the turn order from
    /// its slot k = DS:B011: while slot k + 1 holds a creature whose initiative is above the caster's, or equal and 1d2
    /// comes up 1, that creature moves up into slot k and k + 1; the caster goes into slot k and DS:B011 − 1 (so slot k
    /// runs again). SotSB's casting time (<c>Fight.PostponeSotsb</c>) with PoD's turn order; the order's end is its
    /// first nil. Returns done; <paramref name="order"/> is the turn order (index 0 = slot 1) and <paramref name="at"/>
    /// DS:B011 (1-based).
    /// </summary>
    public static bool Cast(IPodCastHost host, Fight fight, SpellTable spells, int spell, byte flag,
        IList<EclCharacter?> order, ref int at)
    {
        var caster = fight.State.Current ?? throw new InvalidOperationException("no current creature");
        bool done = false;
        if (spell == 0)
            spell = host.ChooseSpell();
        if (spell > 0 && spells[spell].WhenCast == 0)
        {
            host.CannotCastHere();
            spell = 0;
        }
        if (fight.DqkUnderWater && Fight.DqkNotUnderWater.Contains((byte)spell)) // 0x272A3
        {
            host.FailsUnderWater();
            spell = 0;
        }
        if (flag == 0)
            host.PlayerCastScreen(caster);
        if (spell <= 0)
            return done;
        byte t = (byte)(spells[spell].CastTime / 3);
        if (t == 0)
        {
            host.CastNow(spell, flag);
            return host.AfterCast(caster);
        }
        host.Begins(caster);
        var rec = fight.Record(caster);
        rec[CombatRecord.SpellCast] = (byte)spell;
        if (rec.InitiativeValue > t)
            rec.InitiativeValue = (sbyte)(rec.InitiativeValue - t);
        else
            rec.InitiativeValue = 1;
        int k = at;
        while (k < order.Count && order[k] is { } next)
        {
            sbyte theirs = fight.Record(next).InitiativeValue;
            if (theirs < rec.InitiativeValue)
                break;
            if (theirs == rec.InitiativeValue && host.RollD2() != 1)
                break;
            order[k - 1] = next;
            k++;
        }
        order[k - 1] = caster;
        at--;
        return true;
    }
}

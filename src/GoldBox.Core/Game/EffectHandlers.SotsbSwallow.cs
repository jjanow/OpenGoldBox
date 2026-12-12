using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>
    /// SotSB's effect 0x42 (trigger class 4, after the carrier's attack hits), handler <c>tpov_00a4:1c26</c>, the
    /// swallow: not for a removal, and only when the attack roll DS:87DF (signed; a natural 20 is stored as 100) is above
    /// 0x4A. The carrier's target (combat +0x0A) is swallowed: its line (<see cref="EffectTexts.SotsbSwallowed"/>) (<c>tpov_0151:173f(1, 10)</c>),
    /// status 6 (dead), out of play, HP 0, the drop list (<c>tpov_0145:13e9</c>, <see cref="Fight.SotsbDropEffects"/>);
    /// then the body cue DS:19D0 (tune 4, <c>:1d49</c>) and (display) its icon taken off with an eight-step picture, its death line (<see cref="EffectTexts.CotabRayKilled"/>, row 10, no pause); a party
    /// member (combat +0x13 = 0) leaves a body entry on the <b>carrier's</b> square (its terrain kept), the square
    /// typed as a body unless a Stinking Cloud (0x1D); 1d100 below 51 → the carrier's line (<see cref="EffectTexts.SotsbBelches"/>),
    /// else the victim's (<see cref="EffectTexts.SotsbDigested"/>); the victim's slot gets icon size 0 and, a party member's, the
    /// carrier's square (another stays where it was), the
    /// grid is rebuilt, and its combat initiative, movement, spell and guard are 0.
    /// The program first looks for a body entry of the victim among 8 entries but reads the same entry each time (its
    /// index variable is a stack byte the loop never sets) and goes on only when that one is not the victim: the
    /// engine looks at every entry (rule (b) stack residue: a living victim has none either way). The body type is tested on the
    /// carrier's status (7 → 0x1C, else 0x1E) where the body placement tests the body's: the engine takes the
    /// victim's (<see cref="CombatMap.SotsbBodyType"/>; the carrier is acting, so never petrified: the same square).
    /// </summary>
    private void SotsbSwallow(EclCharacter carrier)
    {
        if (F.AttackRoll <= 0x4A)
            return;
        if (_attached is not { } fight || fight.Record(carrier).Other is not { } victim)
        {
            Diag("(b) degenerate: SotSB swallow (0x42) with no target or no fight; nothing done");
            return;
        }
        CotabLine(victim, EffectTexts.SotsbSwallowed, 10, true);
        victim[FightRules.Status] = (byte)CreatureStatus.Dead;
        victim[FightRules.InPlay] = 0;
        victim[FightRules.Hp] = 0;
        Fight.SotsbDropEffects(victim, this);
        var map = fight.Geometry as CombatMap;
        if (map is not null && map.Bodies.Any(b => b is not null && ReferenceEquals(b.Creature, victim)))
            return;
        F.Sound.Cue(Sound.SoundCue.Body); // :1d49, cue DS:19D0 (tune 4) before the eight-step picture
        CotabLine(victim, EffectTexts.CotabRayKilled, 10, false);
        if (map is null)
        {
            Diag("(b) a host without that part (play wires it): SotSB swallow needs the combat map; skipped");
            return;
        }
        // The square: the victim's own, read before its icon went; a party member's is then the carrier's (the
        // program reads both into the same two bytes)
        var (x, y) = map.Position(victim);
        if (fight.Record(victim)[CombatRecord.NotParty] == 0)
        {
            (x, y) = map.Position(carrier);
            byte under = CombatArena.InArena(x, y) ? map.Arena[x, y] : (byte)0;
            map.Bodies.Add(new CombatMap.Body(victim, x, y, under));
            if (CombatArena.InArena(x, y) && under != CombatMap.SotsbStinkingCloud)
                map.Arena[x, y] = CombatMap.SotsbBodyType(victim);
        }
        if (Dice(1, 100) < 0x33)
            CotabLine(carrier, EffectTexts.SotsbBelches, 10, true);
        else
            CotabLine(victim, EffectTexts.SotsbDigested, 10, true);
        int slot = map.Slot(victim);
        map.SetSlotSize(slot, 0);
        map.SetSlotPosition(slot, x, y);
        map.Rebuild();
        var rec = fight.Record(victim);
        rec.InitiativeValue = 0;
        rec[CombatRecord.Movement] = 0;
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.Guarding] = 0;
    }
}

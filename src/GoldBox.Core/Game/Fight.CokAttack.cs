using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's attack routines where they are not Curse's (lane F1, s221).</summary>
public sealed partial class Fight
{
    /// <summary>CoK's backstab weapon types (<c>tpov_0088:2af0</c>; Curse's 0x61, 7, 8, 0x23–0x25 in CoK's item
    /// numbering).</summary>
    public static bool CokBackstabWeaponType(byte type) => type is 0x43 or 3 or 4 or (> 0x10 and < 0x14);

    /// <summary>
    /// <c>tpov_0088:2af0</c> (Curse <c>tpov_008d:28d7</c>, <see cref="IsBackstabCotab"/>): thief levels (+0xFF &gt; 0,
    /// or the old thief level +0x107 &gt; 0 with the second class active, <c>tpov_00f7:0efb</c>; signed); no weapon, or
    /// one of <see cref="CokBackstabWeaponType"/>; the defender attacked more than once this turn, <b>within 1 square of
    /// the attacker</b> (<c>tpov_00e6:2888</c>(attacker, defender) &lt; 2, CoK's extra condition), of size
    /// (+0xCF AND 0x7F) under 2, and facing the attacker's direction toward it (<c>tpov_00e6:34e9</c>).
    /// CokBackstabProgramTests (cok_backstab_oracle.py).
    /// </summary>
    public bool IsBackstabCok(EclCharacter attacker, EclCharacter defender)
    {
        bool thief = (sbyte)attacker[FightRules.ThiefLevel] > 0 ||
                     (!Dkk && (sbyte)attacker[CreatureField.LevelsOld + 6] > 0 && EclMemory.CokSecondClassActive(attacker) != 0);
        if (!thief)
            return false;
        if (FightRules.Equipment(attacker, Items)[FightRules.SlotWeapon] is { } w && !CokBackstabWeaponType(w[0x2E]))
            return false;
        var dRec = Record(defender);
        return dRec[CombatRecord.FlankCount] > 1 && Geometry.Distance(attacker, defender) < 2 &&
               (defender[FightRules.Size] & 0x7F) < 2 && CotabDirection(attacker, defender) == dRec[CombatRecord.Facing];
    }

    /// <summary>
    /// <c>tpov_0088:01ba</c> (Curse <c>tpov_008d:0192</c>, <see cref="WeaponDamageCotab"/>): the phase's dice
    /// (<c>tpov_00db:1261</c>) plus its bonus into DS:6B30, then <b>triggers 4 (attacker) and 5 (defender) before the
    /// backstab</b> (Curse: after), then the backstab (<see cref="IsBackstabCok"/>) multiplies by ((thief level + old
    /// thief level × second class active − 1), as an unsigned word, shr 2, low byte) + 2, and DS:6B31 = 0 <b>after</b>
    /// the triggers (a trigger's damage flags do not survive). The program writes no dice cell here (Curse's DS:6FB2).
    /// CokBackstabProgramTests (cok_backstab_oracle.py).
    /// </summary>
    internal byte WeaponDamageCok(EclCharacter attacker, EclCharacter defender, int phase)
    {
        byte roll = FightRules.Dice(Random, attacker[FightRules.DamageDice + phase], attacker[FightRules.DamageSides + phase]);
        State.PendingDamage = (byte)(roll + attacker[FightRules.DamageBonus + phase]);
        Effects.Trigger(FightRules.TriggerDamageAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerDamageDefender, defender, State);
        if (IsBackstabCok(attacker, defender))
        {
            int levels = (sbyte)attacker[FightRules.ThiefLevel] +
                         (Dkk ? 0 : (sbyte)attacker[CreatureField.LevelsOld + 6] * EclMemory.CokSecondClassActive(attacker));
            byte times = Dkk ? DkkBackstabTimes(attacker) : (byte)((byte)((ushort)(levels - 1) >> 2) + 2);
            State.PendingDamage = (byte)(State.PendingDamage * times);
        }
        State.DamageFlags = 0;
        return State.PendingDamage;
    }

    /// <summary>[Test seam] CoK only: replaces the attack roll <c>tpov_00db:1062</c>(attacker, defender, defense) in
    /// <see cref="RollAttacksCok"/>, as cok_attacks_oracle.py traps it.</summary>
    internal Func<EclCharacter, EclCharacter, byte, bool>? CokAttackRollSeam { get; set; }

    /// <summary>[Test seam] CoK only: replaces the hit <c>tpov_0088:033e</c>(attacker, defender, manner, damage, shown,
    /// hit) in <see cref="RollAttacksCok"/>, as cok_attacks_oracle.py traps it.</summary>
    internal Action<EclCharacter, EclCharacter, bool, int, byte, byte>? CokHitSeam { get; set; }

    /// <summary>[Test seam] CoK only: replaces the death throes <c>tpov_00db:2375</c> in <see cref="RollAttacksCok"/>.</summary>
    internal Action? CokDeathThroesSeam { get; set; }

    /// <summary>
    /// <c>tpov_0088:1579</c> (Curse <c>tpov_008d:14eb</c>, <see cref="RollAttacksCotab"/>): the attacks. The defense part
    /// is Curse's (large-size dice DS:5886, the defender's recalculation <c>tpov_00e6:0d20</c>, trigger 0x0B, the backstab
    /// <see cref="IsBackstabCok"/> against the rear AC - 4, the flank, <see cref="FightRules.RangePenalty"/>
    /// <c>tpov_0088:1ddc</c>). Where CoK differs:
    /// <list type="bullet">
    /// <item>after the damage <c>tpov_0088:01ba</c>, the hit <c>tpov_0088:033e</c> runs only while the defender is in play
    /// (+0x189), and trigger phase + 1 (attacker) only while it is still in play <b>and</b> the damage DS:6B30 is not 0;</item>
    /// <item>the death throes <c>tpov_00db:2375</c> (<see cref="RunCokDeathThroes"/>) run after every attack roll, hit or
    /// miss;</item>
    /// <item>no ammunition clause (Curse's count-0 type-0x64 item taking both phases' attacks): the routine takes the
    /// item pointer and never reads it;</item>
    /// <item>the helpless defender (<c>tpov_00e6:0cdb</c>): the phase steps down while that phase has no attacks left
    /// (no bound at 0 in the program: at phase 0 it reads the attacker's rear AC byte +0x18E, never 0 for a real
    /// creature; kept bounded as Curse's port), DS:7194 + phase + 1, the hit with HP + 5 shown 1 manner 3,
    /// <c>tpov_00db:1408</c>(attacker) (every effect 0x19 removed: <see cref="FightRules.RemoveInvisibility"/>), both
    /// phases 0;</item>
    /// <item>at the end a done attacker (no attacks left, or out of play) runs <c>tpov_00e6:2964</c>(attacker): combat
    /// record +3, +0, +7, +6 = 0 and it returns 1 (<see cref="FightRules.EndActions"/>, so done stays done).</item>
    /// </list>
    /// CokAttacksProgramTests (cok_attacks_oracle.py).
    /// </summary>
    internal FightRules.AttackOutcome RollAttacksCok(EclCharacter att, EclCharacter def, bool fromBehind)
    {
        var aRec = Record(att);
        var dRec = Record(def);
        State.HitsMade[1] = State.HitsMade[2] = 0;
        State.AttacksMade[1] = State.AttacksMade[2] = 0;
        bool anyHit = false, down = false, done;
        int hits = 0, attacks = 0;
        State.PendingDamage = 0;
        aRec[CombatRecord.MadeAttack] = 1;
        if (!FightRules.IsHelpless(def))
        {
            if (FightRules.Equipment(att, Items)[FightRules.SlotWeapon] is { } w &&
                (def[FightRules.Size] > 0x80 || (def[FightRules.Size] & 7) > 1))
            {
                int t = w[0x2E];
                att[CreatureField.Dice] = Items[t, BaseItemTable.LargeDice];
                att[CreatureField.Sides] = Items[t, BaseItemTable.LargeSides];
                att[CreatureField.DamageBonus] = (byte)(att[CreatureField.DamageBonus] - Items[t, BaseItemTable.SmallBonus] +
                                                        Items[t, BaseItemTable.LargeBonus]);
            }
            RecalculateStats(def); // tpov_00e6:0d20(defender)
            Effects.Trigger(FightRules.TriggerDefenderAc, def, State);
            bool behind = fromBehind;
            byte defense;
            if (IsBackstabCok(att, def))
                defense = (byte)(def[FightRules.AcRear] - 4);
            else
            {
                if (dRec[CombatRecord.FlankCount] > 1 && CotabDirection(att, def) == dRec[CombatRecord.Facing] &&
                    dRec[CombatRecord.FlankSpread] > 4)
                    behind = true;
                defense = def[behind ? FightRules.AcRear : FightRules.Ac];
            }
            defense = FightRules.RangePenalty(att, def, defense, Items, Geometry); // tpov_0088:1ddc
            int manner = IsBackstabCok(att, def) ? 2 : behind ? 1 : 0;
            for (int phase = aRec[CombatRecord.AttackPhase]; phase >= 1; phase--)
            {
                while (att[FightRules.AttacksLeft + phase] != 0 && !down)
                {
                    att[FightRules.AttacksLeft + phase]--;
                    aRec[CombatRecord.AttackPhase] = (byte)phase;
                    State.AttacksMade[phase]++;
                    attacks++;
                    bool rolled = CokAttackRollSeam is { } roll ? roll(att, def, defense) : AttackRollCotab(att, def, defense);
                    if (rolled || FightRules.IsHelpless(def))
                    {
                        State.HitsMade[phase]++;
                        State.Sound.Cue(Sound.SoundCue.Impact); // DS:1E56
                        anyHit = true;
                        hits++;
                        byte dmg = WeaponDamageCok(att, def, phase);
                        if (def[FightRules.InPlay] != 0)
                            HitCok(att, def, true, manner, dmg, dmg);
                        if (def[FightRules.InPlay] != 0 && State.PendingDamage != 0)
                            Effects.Trigger(phase + 1, att, State);
                        if (def[FightRules.InPlay] == 0)
                            down = true;
                        if (att[FightRules.InPlay] == 0)
                            att[FightRules.AttacksLeft + phase] = 0;
                    }
                    DeathThroesCok(); // tpov_00db:2375
                }
            }
            if (!anyHit)
            {
                State.Sound.Cue(Sound.SoundCue.Miss); // DS:1E5A
                HitCok(att, def, false, manner, 0, 0);
            }
            done = att[CreatureField.Attacks] == 0 && att[CreatureField.Attacks + 1] == 0;
            aRec[CombatRecord.SweepBudget] = 0;
        }
        else
        {
            State.Sound.Cue(Sound.SoundCue.Impact);
            while (aRec[CombatRecord.AttackPhase] > 0 && att[FightRules.AttacksLeft + aRec[CombatRecord.AttackPhase]] == 0)
                aRec[CombatRecord.AttackPhase]--;
            State.AttacksMade[aRec[CombatRecord.AttackPhase]]++;
            attacks++;
            hits++;
            // the program's byte wraps (the oracle's seam sees it), so the blow leaves such a creature standing; here it goes down
            if (CokHitSeam is null && def.Hp > 250)
                def.Hp = 250;
            HitCok(att, def, true, 3, (byte)(def.Hp + 5), 1);
            FightRules.RemoveInvisibility(att, Effects); // tpov_00db:1408
            att[CreatureField.Attacks] = 0;
            att[CreatureField.Attacks + 1] = 0;
            anyHit = true;
            done = true;
        }
        if (att[FightRules.InPlay] == 0)
            done = true;
        if (done)
            FightRules.EndActions(aRec); // tpov_00e6:2964, returns 1
        return new FightRules.AttackOutcome(anyHit, def[FightRules.InPlay] == 0, done, hits, attacks);
    }

    private void HitCok(EclCharacter att, EclCharacter def, bool hit, int manner, byte damage, byte shown)
    {
        if (CokHitSeam is { } seam)
            seam(att, def, hit, manner, damage, shown);
        else
            HitCotab(att, def, hit, manner, damage, shown); // tpov_0088:033e: Curse's :0318 port (its own row)
    }

    private void DeathThroesCok()
    {
        if (CokDeathThroesSeam is { } seam)
            seam();
        else if (!Dkk) // DKoK tpov_0089:148f has no such call
            RunCokDeathThroes();
    }
}

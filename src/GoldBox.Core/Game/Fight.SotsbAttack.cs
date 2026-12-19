using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades' attack <c>tpov_00c9:16c7</c> and its parts in unit <c>tpov_00c9</c> (docs/re/sotsb-party.md
/// section 4b "The attack"): the note <c>:1638</c>, the attacks <c>:11dd</c>, the damage <c>:014c</c>, the hit <c>:02d5</c>,
/// the backstab test <c>:2783</c>, the range penalty <c>:1a82</c> and the attack roll <c>tpov_0145:103a</c>. Curse's
/// <c>tpov_008d</c> routines with SotSB's ids and the differences named on each. Taken when <see cref="Sotsb"/> is set.
/// </summary>
public sealed partial class Fight
{
    /// <summary><c>tpov_00c9:1638</c>(defender, attacker): Curse's <c>tpov_008d:194d</c> (<see cref="NoteAttackDirection"/>)
    /// with SotSB's direction <c>tpov_0151:38c8</c>: +0x0F + 1, the angle from the defender's facing to the attacker
    /// folded to 0–4 added to +0x12 (mod 8). PoD tpov_00a1:182a is this same code (pod_attack_oracle.py note, 400 cases).</summary>
    private void NoteAttackDirectionSotsb(EclCharacter attacker, EclCharacter defender)
    {
        if (Pod) { NoteAttackPod(Record(defender), PodDirection(defender, attacker)); return; } // PoD tpov_00a1:182a
        var d = Record(defender);
        d[CombatRecord.FlankCount]++;
        int angle = (SotsbDirection(defender, attacker) - d[CombatRecord.Facing] + 8) % 8;
        if ((byte)angle > 4)
            angle = 8 - angle;
        d[CombatRecord.FlankSpread] = (byte)((d[CombatRecord.FlankSpread] + angle) % 8);
    }

    /// <summary>[Test seam] Replaces <see cref="Attack"/> (the note <c>:1638</c> and the attack <c>:16c7</c>, which the
    /// oracles trap) on a SotSB fight: attacker, defender, from behind, ammunition → the outcome.</summary>
    internal Func<EclCharacter, EclCharacter, bool, byte[]?, FightRules.AttackOutcome>? SotsbNoteAndAttackSeam { get; set; }

    /// <summary><c>tpov_0151:38c8(from, to)</c> (<see cref="CombatMap.DirectionTowardSotsb(EclCharacter, EclCharacter?)"/>).</summary>
    internal int SotsbDirection(EclCharacter from, EclCharacter to) =>
        Geometry is CombatMap m ? m.DirectionTowardSotsb(from, to) : Geometry.DirectionToward(from, to);

    /// <summary>
    /// <c>tpov_00c9:16c7</c>(var done, ammo, from behind, defender, attacker). DS:8E29 / DS:8E28 = 1 (display), the round
    /// limit DS:8DC8 = round + 15. A defender attacked fewer than 2 times this turn (+0x0F) and not from behind faces the
    /// attacker (<c>tpov_0151:38c8</c>; a defender in view is drawn so by <c>tpov_018b:0ab9</c>, which stores the same
    /// facing); otherwise its facing stays (the program turns one in view round, +4, and the drawing puts the old
    /// facing back). The attacker faces the defender and remembers it (+0x0A); Delay(100); the missile's flight with
    /// <paramref name="ammo"/>, and again with the readied weapon (+0x165, read with no nil test) of type 0x1C or 0x1D.
    /// With attacks left: the attacker becomes current (DS:7D38), the attacks (<see cref="RollAttacksSotsb"/>); the
    /// ammunition: its count +0x39, when not 0, drops by the phase-1 attacks made (DS:8E11); at 0, when the attacker's
    /// weapon is throwable (<see cref="FightMoves.SotsbRangedWeapon"/>) and the item's +0x3D is not 0x17, a copy
    /// (readied 0) joins the treasure list DS:87C8 after the last thrown one (DS:7D40) or at its end, and becomes the
    /// last thrown; the item leaves the attacker (<c>tpov_0151:151b</c>); the attacker's stat recalculation
    /// <c>tpov_0151:2141</c>. Done → the end of actions (<c>tpov_0151:2dec</c>).
    /// </summary>
    private FightRules.AttackOutcome MakeAttackSotsb(EclCharacter attacker, EclCharacter defender, bool fromBehind, byte[]? ammo)
    {
        if (Pod)
            return MakeAttackPod(attacker, defender, fromBehind, ammo); // PoD tpov_00a1:18b9 (Fight.PodAttack.cs)
        var dRec = Record(defender);
        var aRec = Record(attacker);
        State.RoundLimit = (byte)(State.RoundCounter + CotabIdleRounds);
        AttackStarting?.Invoke(attacker, defender);
        if (dRec[CombatRecord.FlankCount] < 2 && !fromBehind)
        {
            byte before = dRec[CombatRecord.Facing];
            dRec[CombatRecord.Facing] = (byte)SotsbDirection(defender, attacker);
            DefenderTurned?.Invoke(defender, before);
        }
        aRec[CombatRecord.Facing] = (byte)SotsbDirection(attacker, defender); // tpov_018b:0ab9(0, 1, dir, attacker)
        AttackPanel?.Invoke(attacker); // tpov_0151:0c8f
        AttackPosed?.Invoke(attacker);
        aRec.Other = defender;
        var outcome = new FightRules.AttackOutcome(false, defender[FightRules.InPlay] == 0, true, 0, 0);
        int hpBefore = defender[FightRules.Hp];
        if (ammo is not null)
            MissileFlight(attacker, defender, ammo);
        var weapon = SotsbWeapon(attacker);
        if (weapon is { Length: > 0x2E } && weapon[0x2E] is 0x1C or 0x1D)
            MissileFlight(attacker, defender, weapon);
        if (attacker[CreatureField.Attacks] != 0 || attacker[CreatureField.Attacks + 1] != 0)
        {
            var saved = State.Current;
            State.Current = attacker;
            outcome = RollAttacksSotsb(attacker, defender, fromBehind);
            if (ammo is not null)
                DropSpentWeaponSotsb(attacker, ammo);
            RecalculateStats(attacker); // tpov_0151:2141
            State.Current = saved;
        }
        if (outcome.ActionsDone)
            FightRules.EndActions(aRec);
        AttackMade?.Invoke(attacker, defender, outcome, hpBefore);
        return outcome;
    }

    /// <summary>The readied weapon <c>+0x165</c> (the equipment's weapon slot).</summary>
    private byte[]? SotsbWeapon(EclCharacter c) =>
        FightRules.Equipment(c, Items, SotsbRecalc.ArrowType, SotsbRecalc.BoltType)[FightRules.SlotWeapon];

    /// <summary><c>tpov_00c9:16c7</c>'s ammunition step (see <see cref="MakeAttackSotsb"/>).</summary>
    private void DropSpentWeaponSotsb(EclCharacter attacker, byte[] ammo)
    {
        if (ammo[0x39] != 0)
            ammo[0x39] = (byte)(ammo[0x39] - State.AttacksMade[1]);
        if (ammo[0x39] != 0)
            return;
        if (FightMoves.SotsbRangedWeapon(attacker, Items, out bool throwable) && throwable && ammo[0x3D] != 0x17)
        {
            var copy = (byte[])ammo.Clone();
            copy[CombatRules.ItemEquipped] = 0;
            var list = Encounter.TreasureItems;
            int at = Encounter.LastThrownItem is { } last && list.IndexOf(last) is >= 0 and var i ? i + 1 : list.Count;
            list.Insert(at, copy);
            attacker.Items.Remove(ammo);
            Encounter.LastThrownItem = copy;
        }
        else
            attacker.Items.Remove(ammo);
    }

    /// <summary>
    /// <c>tpov_00c9:11dd</c>, the attacks (Curse's <c>tpov_008d:14eb</c>, <see cref="RollAttacksCotab"/>). Done 0, the
    /// hits and attacks per phase (DS:87E0 / 87E1, DS:8E11 / 8E12) and the damage DS:87D4 cleared, +8 = 1. A defender not
    /// helpless (<c>tpov_0151:0e75</c>): a readied weapon against a large defender (+0xE7 above 0x80 or its low 3 bits
    /// above 1) takes its large dice, sides and bonus; the defender's recalculation <c>tpov_0151:2141</c>; trigger 0x0B;
    /// the defense: a backstab (<see cref="IsBackstabSotsb"/>) the rear AC − 4, else AC or rear AC (from behind, or the
    /// defender attacked more than once with the attacker's direction its facing and +0x12 above 4); the range penalty
    /// (<c>:1a82</c> = <see cref="FightRules.RangePenalty"/>); then from the phase +4 down to 1 while that phase has
    /// attacks and the defender is up: an attack (attacks − 1, +4 = phase, attacks made + 1), the roll
    /// (<see cref="AttackRollCotab"/> = <c>tpov_0145:103a</c>; a helpless defender is hit on a miss too): hits + 1, the
    /// hit sound, the damage (<see cref="WeaponDamageSotsb"/>); <b>only while the defender is still in play</b> the hit
    /// (<see cref="HitSotsb"/>), and then, <b>with damage not 0</b>, the attacker's trigger phase + 1; a defender out of
    /// play ends the loop and, <b>with the readied weapon of type 0x42</b>, takes that phase's attacks; an attacker out
    /// of play loses them. No hit: the miss sound and the hit routine for the miss. Done when both phases are 0; +5 = 0.
    /// A helpless defender: the hit sound, the phase steps down while it has no attacks, attacks made + 1, the hit with
    /// HP + 5 (manner 3, shown 1), the attacker's invisibility goes (<c>tpov_0145:13b1</c>), both phases 0, done. An
    /// attacker out of play is done; done → the end of actions. Curse's other rule (ammunition of type 0x64 at count 0
    /// takes both phases) is not in SotSB.
    /// </summary>
    private FightRules.AttackOutcome RollAttacksSotsb(EclCharacter att, EclCharacter def, bool fromBehind)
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
            if (SotsbWeapon(att) is { } w && (def[FightRules.Size] > 0x80 || (def[FightRules.Size] & 7) > 1))
            {
                int t = w[0x2E];
                att[CreatureField.Dice] = Items[t, BaseItemTable.LargeDice];
                att[CreatureField.Sides] = Items[t, BaseItemTable.LargeSides];
                att[CreatureField.DamageBonus] = (byte)(att[CreatureField.DamageBonus] - Items[t, BaseItemTable.SmallBonus] +
                                                        Items[t, BaseItemTable.LargeBonus]);
            }
            RecalculateStats(def); // tpov_0151:2141(defender)
            Effects.Trigger(FightRules.TriggerDefenderAc, def, State);
            bool behind = fromBehind;
            byte defense;
            bool backstab = IsBackstabSotsb(att, def);
            if (backstab)
                defense = (byte)(def[FightRules.AcRear] - 4);
            else
            {
                if (dRec[CombatRecord.FlankCount] > 1 && SotsbDirection(att, def) == dRec[CombatRecord.Facing] &&
                    dRec[CombatRecord.FlankSpread] > 4)
                    behind = true;
                defense = def[behind ? FightRules.AcRear : FightRules.Ac];
            }
            defense = FightRules.RangePenalty(att, def, defense, Items, Geometry); // tpov_00c9:1a82
            int manner = IsBackstabSotsb(att, def) ? 2 : behind ? 1 : 0;
            for (int phase = aRec[CombatRecord.AttackPhase]; phase >= 1; phase--)
            {
                while (att[FightRules.AttacksLeft + phase] != 0 && !down)
                {
                    att[FightRules.AttacksLeft + phase]--;
                    aRec[CombatRecord.AttackPhase] = (byte)phase;
                    State.AttacksMade[phase]++;
                    attacks++;
                    if (!AttackRollCotab(att, def, defense) && !FightRules.IsHelpless(def))
                        continue;
                    State.HitsMade[phase]++;
                    State.Sound.Cue(Sound.SoundCue.Impact); // DS:19D4
                    anyHit = true;
                    hits++;
                    WeaponDamageSotsb(att, def, phase);
                    if (def[FightRules.InPlay] != 0)
                        HitSotsb(att, def, true, manner, State.PendingDamage, State.PendingDamage);
                    if (def[FightRules.InPlay] != 0 && State.PendingDamage != 0)
                        Effects.Trigger(phase + 1, att, State);
                    if (def[FightRules.InPlay] == 0)
                    {
                        down = true;
                        if (SotsbWeapon(att) is { Length: > 0x2E } wpn && wpn[0x2E] == 0x42)
                            att[FightRules.AttacksLeft + phase] = 0;
                    }
                    if (att[FightRules.InPlay] == 0)
                        att[FightRules.AttacksLeft + phase] = 0;
                }
            }
            if (!anyHit)
            {
                State.Sound.Cue(Sound.SoundCue.Miss); // DS:19D8
                HitSotsb(att, def, false, manner, 0, 0);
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
            HitSotsb(att, def, true, 3, (byte)(def[FightRules.Hp] + 5), 1);
            FightRules.RemoveInvisibility(att, Effects); // tpov_0145:13b1
            att[CreatureField.Attacks] = 0;
            att[CreatureField.Attacks + 1] = 0;
            anyHit = true;
            done = true;
        }
        if (att[FightRules.InPlay] == 0)
            done = true;
        if (done)
            FightRules.EndActions(aRec);
        return new FightRules.AttackOutcome(anyHit, def[FightRules.InPlay] == 0, done, hits, attacks);
    }

    /// <summary>
    /// <c>tpov_00c9:2783</c>(defender, attacker): thief level +0x117 above 0, or the old one +0x11E above 0 with the
    /// second class active (<c>tpov_0164:0d6b</c>); no readied weapon, or one of type 3, 4, 0x11, 0x12 or 0x13; the
    /// defender attacked more than once this turn, <b>at distance below 2</b> (<c>tpov_0151:2d10</c>), of size (+0xE7
    /// AND 0x7F) below 2, facing the attacker's direction toward it. Curse's <c>tpov_008d:28d7</c> with SotSB's weapon
    /// types and the distance test.
    /// </summary>
    public bool IsBackstabSotsb(EclCharacter attacker, EclCharacter defender)
    {
        bool thief = (sbyte)attacker[FightRules.ThiefLevel] > 0 ||
                     ((sbyte)attacker[CreatureField.LevelsOld + 6] > 0 && EclMemory.SotsbSecondClassActive(attacker) != 0);
        if (!thief)
            return false;
        if (SotsbWeapon(attacker) is { } w && w[0x2E] is not (3 or 4 or 0x11 or 0x12 or 0x13))
            return false;
        var dRec = Record(defender);
        return dRec[CombatRecord.FlankCount] > 1 && Geometry.Distance(attacker, defender) < 2 &&
               (defender[FightRules.Size] & 0x7F) < 2 && SotsbDirection(attacker, defender) == dRec[CombatRecord.Facing];
    }

    /// <summary>
    /// <c>tpov_00c9:014c</c>(phase, defender, attacker): the dice of the phase (<c>tpov_0145:1211</c>, the count into
    /// DS:87D9) plus its bonus into DS:87D4; triggers 4 (attacker) and 5 (defender); <b>then</b> a backstab
    /// (<see cref="IsBackstabSotsb"/>) multiplies it by ((thief level + old thief level × second class active − 1) ÷ 4,
    /// signed) + 2, low byte; <b>then</b> DS:87D5 = 0. Curse multiplies first and clears DS:87D5 before the triggers.
    /// </summary>
    internal void WeaponDamageSotsb(EclCharacter attacker, EclCharacter defender, int phase)
    {
        if (Pod)
        {
            WeaponDamagePodInFight(attacker, defender, phase); // PoD tpov_00a1:019c (Fight.PodAttack.cs)
            return;
        }
        State.DamageDice = attacker[FightRules.DamageDice + phase];
        byte roll = FightRules.Dice(Random, attacker[FightRules.DamageDice + phase], attacker[FightRules.DamageSides + phase]);
        State.PendingDamage = (byte)(attacker[FightRules.DamageBonus + phase] + roll);
        Effects.Trigger(FightRules.TriggerDamageAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerDamageDefender, defender, State);
        if (IsBackstabSotsb(attacker, defender))
        {
            int levels = (sbyte)attacker[FightRules.ThiefLevel] +
                         (sbyte)attacker[CreatureField.LevelsOld + 6] * EclMemory.SotsbSecondClassActive(attacker);
            byte times = (byte)((sbyte)((levels - 1) / 4) + 2);
            State.PendingDamage = (byte)(State.PendingDamage * times);
        }
        State.DamageFlags = 0;
    }

    /// <summary>
    /// <c>tpov_00c9:02d5</c>(hit, shown, damage, manner, defender, attacker): the message; a hit inflicts
    /// <paramref name="damage"/> (<c>tpov_0151:2953</c>, <see cref="FightRules.InflictDamage"/>); damage not 0 clears
    /// the defender's cast allowed, and a spell it was casting is lost from its memorised spells
    /// (<c>tpov_0151:149f</c>, 75 slots) with a line and <b>its actions end</b> (<c>tpov_0151:2dec</c>; Curse only
    /// clears the spell). A defender out of play: the drop list (<c>tpov_0145:13e9</c>, <see cref="SotsbDropEffects"/>)
    /// and, while still out of play, the map removal (<c>tpov_018b:0deb</c>, <see cref="CombatMap.Downed"/>); <b>no
    /// trigger 0x0D</b> (Curse runs it here).
    /// </summary>
    private void HitSotsb(EclCharacter att, EclCharacter def, bool hit, int manner, byte damage, byte shown)
    {
        var rec = Record(def);
        bool wasInPlay = def[FightRules.InPlay] != 0;
        bool spellLost = damage > 0 && rec[CombatRecord.SpellCast] != 0;
        if (hit)
            FightRules.InflictDamage(def, damage, State);
        if (damage != 0)
        {
            rec[CombatRecord.CastAllowed] = 0;
            if (rec[CombatRecord.SpellCast] != 0)
            {
                FightSpells.RemoveSpell(def, rec[CombatRecord.SpellCast], Memory.KeepCastSpells); // tpov_0151:149f
                FightRules.EndActions(rec); // tpov_0151:2dec
            }
        }
        var message = new AttackMessage(att, def, manner, shown, hit, wasInPlay, spellLost);
        State.AttackMessage?.Invoke(message);
        bool downed = false;
        if (def[FightRules.InPlay] == 0)
        {
            downed = true;
            SotsbDropEffects(def, Effects);
            // tpov_018b:0deb runs for any creature not already among the bodies (its search reads one unset index eight
            // times: an original bug, original-bugs.md; every entry searched here), on the map or not (an icon of size 0 too): the record's +0, +3, +6, +7 are cleared either way.
            if (def[FightRules.InPlay] == 0 && Geometry is CombatMap map && map.Slot(def) > 0 &&
                !map.Bodies.Any(b => b is not null && ReferenceEquals(b.Creature, def)))
                map.Downed(def, State, sound: !State.FrontEndPlaysDowned);
        }
        State.AttackEnd?.Invoke(message, downed);
    }
}

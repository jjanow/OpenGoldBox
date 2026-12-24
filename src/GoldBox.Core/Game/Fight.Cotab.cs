using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's attack (unit <c>tpov_008d</c>, docs/re/cotab-fight.md "The attack"), taken when
/// <see cref="Program"/> is <see cref="FightProgram.Cotab"/>; PoR's path (<see cref="MakeAttack"/>,
/// <see cref="FightRules.RollAttacks"/>) is unchanged. Confirmed under emulation (<c>cotab_attack_oracle.py</c>,
/// <c>CotabAttackProgramTests</c>).
/// </summary>
public sealed partial class Fight
{
    /// <summary>Curse's effects removed when a creature drops (<c>tpov_00e3:15ab</c>, the 19 ids at DS:0A32; PoR's
    /// 0x2BEF4 has 16 at DS:0C14).</summary>
    public static readonly byte[] CotabDroppedEffects =
        [0x07, 0x0B, 0x0D, 0x15, 0x17, 0x1E, 0x1F, 0x20, 0x33, 0x34, 0x35, 0x3A, 0x3B, 0x5F, 0x62, 0x88, 0x89, 0x8B, 0x90];

    /// <summary><c>tpov_00e3:15ab</c>: a dropped creature with effect 0x4D whose NPC byte (+0xF7) is 0xB3 goes to the
    /// party side (+0x197 = 0): a party member turned by 0x4D (its handler <c>tpov_0064:17b3</c> gives an NPC byte below
    /// 0x80 the value 0xB3) who dropped while turned.</summary>
    public const byte CotabDropSideEffect = 0x4D, CotabDropSideNpc = 0xB3;

    /// <summary><c>tpov_00e3:15ab</c>: the first record of each of <see cref="CotabDroppedEffects"/> leaves the creature
    /// (<c>tpov_00e3:010a</c> with no node), then the 0x4D / 0xB3 side change.</summary>
    public static void CotabDropEffects(EclCharacter c, IFightEffects effects)
    {
        foreach (var id in effects is EffectHandlers { Gtsf: true } ? EffectHandlers.GtsfDroppedEffects : CotabDroppedEffects)
            FightRules.RemoveFirstEffect(c, id, effects);
        if (c.HasEffect(CotabDropSideEffect) && c[CreatureField.Npc] == CotabDropSideNpc)
            c[FightRules.Hostile] = 0;
    }

    /// <summary>CoK's drop (<c>tpov_00db:1440</c>): the first record of each of
    /// <see cref="EffectHandlers.CokDroppedEffects"/> leaves the creature, then the same 0x4D / 0xB3 side change
    /// (CokDropEffectsProgramTests, cok_drop_oracle.py).</summary>
    public static void CokDropEffects(EclCharacter c, IFightEffects effects)
    {
        foreach (var id in effects is EffectHandlers { Dkk: true } ? EffectHandlers.DkkDroppedEffects : EffectHandlers.CokDroppedEffects)
            FightRules.RemoveFirstEffect(c, id, effects);
        if (c.HasEffect(CotabDropSideEffect) && c[CreatureField.Npc] == CotabDropSideNpc)
            c[FightRules.Hostile] = 0;
    }

    /// <summary>The drop list of a creature leaving play outside the attack (flee, surrender: PoR's 0x2BDF0, Curse's
    /// <c>tpov_00e3:14a7</c>): PoR's 0x2BEF4 (<see cref="FightRules.DroppedEffects"/>, with the miscast 74), Curse's
    /// <c>tpov_00e3:15ab</c> (<see cref="CotabDropEffects"/>).</summary>
    public static void DropEffects(Fight f, EclCharacter c)
    {
        if (f.Pod)
            PodDropEffects(c, f.Effects); // PoD tpov_00e2:15a0, run by PoD's out-of-play tpov_00e2:149c (s186 lane S3)
        else if (f.Sotsb)
            SotsbDropEffects(c, f.Effects); // tpov_0145:13e9
        else if (f.Cok)
            CokDropEffects(c, f.Effects); // tpov_00db:1440
        else if (f.Program == FightProgram.Cotab)
            CotabDropEffects(c, f.Effects);
        else
            foreach (var id in FightRules.DroppedEffects)
                FightRules.RemoveFirstEffect(c, id, f.Effects);
    }

    /// <summary>Curse's VM cells of the THAC0 modifiers read by the attack roll <c>tpov_00e3:1245</c>: words
    /// [DS:4FB6]+0x6E2 (party side) and +0x6E0 (the rest), $7F71 / $7F70 (PoR $6E71 / $6E70), low byte, signed.</summary>
    public const ushort CotabPartyThac0Cell = 0x7F71, CotabMonsterThac0Cell = 0x7F70;

    /// <summary>Curse's direction from <paramref name="from"/> toward <paramref name="to"/>: <c>tpov_008d:29bc</c>
    /// (<see cref="CombatMap.DirectionTowardCotab(EclCharacter, EclCharacter?)"/>) on the combat map.</summary>
    private int CotabDirection(EclCharacter from, EclCharacter to) =>
        Geometry is CombatMap m ? m.DirectionTowardCotab(from, to) : Geometry.DirectionToward(from, to);

    /// <summary>
    /// <c>tpov_008d:194d</c> (PoR 0x13FF1): <see cref="NoteAttackDirection"/> with Curse's direction <c>29bc</c>.
    /// </summary>
    internal void NoteAttackDirectionCotab(EclCharacter attacker, EclCharacter defender)
    {
        var d = Record(defender);
        d[CombatRecord.FlankCount]++;
        int angle = (CotabDirection(defender, attacker) - d[CombatRecord.Facing] + 8) % 8;
        if ((byte)angle > 4)
            angle = 8 - angle;
        d[CombatRecord.FlankSpread] = (byte)((d[CombatRecord.FlankSpread] + angle) % 8);
    }

    /// <summary>
    /// The attack <c>tpov_008d:19db</c> (PoR MakeAttack 0x1407F). DS:7600 / DS:75FF = 1 (display), DS:75A8 = round +
    /// 15. A defender attacked fewer than 2 times this turn (+0x0F; PoR: 3) and not from behind faces the attacker
    /// (Curse's direction <c>29bc</c>); the attacker faces the defender and remembers it (+0x0A); Delay(100); the
    /// missile's flight (<c>2bf1</c>) with <paramref name="ammo"/>, and again with the weapon when its type is 0x2F
    /// <b>or 0x65</b>. With attacks left: the attacker becomes current, the attacks (<c>:14eb</c>,
    /// <see cref="RollAttacksCotab"/>), the spent ammunition (<see cref="FightRules.DropSpentWeapon"/>: count −=
    /// DS:75F1, at 0 unlinked, or a copy at the head of the treasure list DS:6FA6 and in DS:6528 when the weapon is
    /// throwable and +0x3E ≠ 0x89), the attacker's recalculation (<c>tpov_00ed:0c20</c>). Done → the end of actions.
    /// </summary>
    /// <remarks>Original bug fixed (docs/re/original-bugs.md): the program sets the defender's facing to the
    /// <i>opposite</i> direction first and lets the drawing routine <c>tpov_0121:0b3f</c> store the right one only when
    /// the defender is on screen (<c>tpov_0121:0761</c>), so a defender off screen kept facing away from its attacker.
    /// Here it always faces the attacker, as on screen. Off screen with +0x0F ≥ 2 the program changes nothing, as here.</remarks>
    private FightRules.AttackOutcome MakeAttackCotab(EclCharacter attacker, EclCharacter defender, bool fromBehind, byte[]? ammo)
    {
        var dRec = Record(defender);
        var aRec = Record(attacker);
        State.RoundLimit = (byte)(State.RoundCounter + CotabIdleRounds);
        State.CotabPanelPending = false; // :19e6 sets DS:75FF, the panel :1abd draws and clears it
        AttackStarting?.Invoke(attacker, defender);
        if (dRec[CombatRecord.FlankCount] < 2 && !fromBehind)
        {
            byte before = dRec[CombatRecord.Facing];
            dRec[CombatRecord.Facing] = (byte)CotabDirection(defender, attacker);
            DefenderTurned?.Invoke(defender, before);
        }
        AttackPanel?.Invoke(attacker); // tpov_00ed:0a2d
        aRec[CombatRecord.Facing] = (byte)CotabDirection(attacker, defender); // tpov_0121:0b3f(0, 1, dir, attacker)
        AttackPosed?.Invoke(attacker);
        aRec.Other = defender;
        var outcome = new FightRules.AttackOutcome(false, defender[FightRules.InPlay] == 0, true, 0, 0);
        int hpBefore = defender.Hp;
        if (ammo is not null)
            MissileFlight(attacker, defender, ammo);
        // The weapon's type through +0x151 with no nil test: with no weapon the program reads 0000:002E (see MakeAttack).
        if (FightRules.Equipment(attacker, Items)[FightRules.SlotWeapon] is { Length: > 0x2E } weapon && (Cok
                ? weapon[0x2E] is 0x1C or 0x1D // CoK tpov_0088:1a45
                : weapon[0x2E] is 0x2F or 0x65))
            MissileFlight(attacker, defender, weapon);
        if (attacker[CreatureField.Attacks] > 0 || attacker[CreatureField.Attacks + 1] > 0)
        {
            var saved = State.Current;
            State.Current = attacker;
            outcome = RollAttacksCotab(attacker, defender, fromBehind, ammo);
            if (ammo is not null)
                FightRules.DropSpentWeapon(attacker, ammo, State, Encounter, Items);
            RecalculateStats(attacker); // tpov_00ed:0c20
            State.Current = saved;
        }
        if (outcome.ActionsDone)
            FightRules.EndActions(aRec);
        AttackMade?.Invoke(attacker, defender, outcome, hpBefore);
        return outcome;
    }

    /// <summary>
    /// The attacks <c>tpov_008d:14eb</c> (PoR 0x13C01, <see cref="FightRules.RollAttacks"/>). As PoR's, with:
    /// <list type="bullet">
    /// <item>the defender's recalculation (<c>tpov_00ed:0c20</c>) before trigger 0x0B;</item>
    /// <item>the backstab (<see cref="IsBackstabCotab"/>) against the rear AC − <b>4</b> (PoR − 2); from behind by
    /// Curse's direction;</item>
    /// <item>after each hit, an attacker out of play (a handler of the hit) loses that phase's attacks; at the end an
    /// attacker out of play is done;</item>
    /// <item>an ammunition item of count 0 (+0x39) and type 0x64 takes both phases' attacks;</item>
    /// <item>the hit (<see cref="HitCotab"/>) removes the lost spell from the defender and takes the defender off the
    /// map itself.</item>
    /// </list>
    /// The helpless defender (<c>tpov_00ed:0bdb</c>: effects 0x33, 0x34, 0x35, 0x1F at DS:27CC): the phase steps down
    /// while that phase has no attacks left (at phase 0 the program reads the attacker's rear AC byte, +0x19B, never 0
    /// for a real creature, so it stops there too; a 0 would send it past the record), DS:75F0 + phase + 1, the hit with HP + 5, invisibility goes, both
    /// phases 0, done.
    /// </summary>
    private FightRules.AttackOutcome RollAttacksCotab(EclCharacter att, EclCharacter def, bool fromBehind, byte[]? ammo)
    {
        if (Cok)
            return RollAttacksCok(att, def, fromBehind);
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
            RecalculateStats(def); // tpov_00ed:0c20(defender)
            Effects.Trigger(FightRules.TriggerDefenderAc, def, State);
            bool behind = fromBehind;
            byte defense;
            if (IsBackstabCotab(att, def))
                defense = (byte)(def[FightRules.AcRear] - 4);
            else
            {
                if (dRec[CombatRecord.FlankCount] > 1 && CotabDirection(att, def) == dRec[CombatRecord.Facing] &&
                    dRec[CombatRecord.FlankSpread] > 4)
                    behind = true;
                defense = def[behind ? FightRules.AcRear : FightRules.Ac];
            }
            defense = FightRules.RangePenalty(att, def, defense, Items, Geometry); // tpov_008d:1ced
            bool backstab = IsBackstabCotab(att, def);
            int manner = backstab ? 2 : behind ? 1 : 0;
            int phase = aRec[CombatRecord.AttackPhase];
            for (; phase >= 1; phase--)
            {
                while (att[FightRules.AttacksLeft + phase] != 0 && !down)
                {
                    att[FightRules.AttacksLeft + phase]--;
                    aRec[CombatRecord.AttackPhase] = (byte)phase;
                    State.AttacksMade[phase]++;
                    attacks++;
                    if (AttackRollCotab(att, def, defense) || FightRules.IsHelpless(def))
                    {
                        State.HitsMade[phase]++;
                        State.Sound.Cue(Sound.SoundCue.Impact); // DS:25BC
                        anyHit = true;
                        hits++;
                        int dmg = WeaponDamageCotab(att, def, phase);
                        HitCotab(att, def, true, manner, dmg, dmg);
                        if (def[FightRules.InPlay] != 0)
                            Effects.Trigger(phase + 1, att, State);
                        if (def[FightRules.InPlay] == 0)
                            down = true;
                        if (att[FightRules.InPlay] == 0)
                            att[FightRules.AttacksLeft + phase] = 0;
                    }
                }
            }
            if (ammo is not null && ammo[0x39] == 0 && ammo[0x2E] == 0x64)
            {
                att[CreatureField.Attacks] = 0;
                att[CreatureField.Attacks + 1] = 0;
            }
            if (!anyHit)
            {
                State.Sound.Cue(Sound.SoundCue.Miss); // DS:25C0
                HitCotab(att, def, false, manner, 0, 0);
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
            HitCotab(att, def, true, 3, def.Hp + 5, 1);
            FightRules.RemoveInvisibility(att, Effects); // tpov_00e3:1573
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
    /// <c>tpov_008d:28d7</c> (PoR 0x14D6F, <see cref="FightRules.IsBackstab"/>): thief levels (+0x10F &gt; 0, or the old
    /// thief level +0x117 &gt; 0 with the second class active, <c>tpov_00fe:13d1</c>; signed); no weapon, or one of
    /// type 0x61, 7, 8, 0x23–0x25 (<b>no off-hand test</b>); the defender attacked more than once this turn, of size
    /// (+0xDE AND 0x7F) under 2, and facing the attacker's direction toward it (Curse's <c>29bc</c>).
    /// </summary>
    public bool IsBackstabCotab(EclCharacter attacker, EclCharacter defender)
    {
        if (Cok)
            return IsBackstabCok(attacker, defender);
        bool thief = (sbyte)attacker[FightRules.ThiefLevel] > 0 ||
                     ((sbyte)attacker[CreatureField.LevelsOld + 6] > 0 && EclMemory.CotabSecondClassActive(attacker) != 0);
        if (!thief)
            return false;
        if (FightRules.Equipment(attacker, Items)[FightRules.SlotWeapon] is { } w &&
            w[0x2E] is not (0x61 or 7 or 8 or 0x23 or 0x24 or 0x25))
            return false;
        var dRec = Record(defender);
        return dRec[CombatRecord.FlankCount] > 1 && (defender[FightRules.Size] & 0x7F) < 2 &&
               CotabDirection(attacker, defender) == dRec[CombatRecord.Facing];
    }

    /// <summary>
    /// <c>tpov_00e3:1245</c> (PoR 0x2BBA1, <see cref="FightRules.AttackRoll"/>) with Curse's modifier cells
    /// <see cref="CotabPartyThac0Cell"/> / <see cref="CotabMonsterThac0Cell"/>.
    /// </summary>
    internal bool AttackRollCotab(EclCharacter attacker, EclCharacter defender, byte defense)
    {
        FightRules.RemoveInvisibility(attacker, Effects);
        State.AttackRoll = (sbyte)FightRules.Dice(Random, 1, 20);
        if (State.AttackRoll <= 1)
            return false;
        if (State.AttackRoll == 20)
            State.AttackRoll = 100;
        Effects.Trigger(FightRules.TriggerAttackRollAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerAttackRollDefender, defender, State);
        // the attacker's side's byte; a party-side attacker also the LEVEL's term (Shell.Rules1992.DifficultyToHit)
        int mod = Shell.Rules1992.DifficultyToHit.Modifier(attacker[FightRules.Hostile] == 0,
            (byte)(Memory.Cell(CotabPartyThac0Cell) ?? 0), (byte)(Memory.Cell(CotabMonsterThac0Cell) ?? 0), State.Difficulty);
        return State.AttackRoll >= 0 && State.AttackRoll + attacker[FightRules.Thac0] + mod >= defense;
    }

    /// <summary>
    /// <c>tpov_008d:0192</c> (PoR 0x1298C, <see cref="FightRules.WeaponDamage"/>): the dice and bonus of the phase; a
    /// backstab (<see cref="IsBackstabCotab"/>) multiplies by ((thief level + old thief level × second class active −
    /// 1), as an unsigned word, shr 2, low byte) + 2: PoR's (level shr 2) + 2 with the old level counted and one less,
    /// so level 0 gives 0x3FFF → 0xFF + 2 = 1. DS:6FAF = 0, triggers 4 (attacker) and 5 (defender).
    /// </summary>
    internal int WeaponDamageCotab(EclCharacter attacker, EclCharacter defender, int phase)
    {
        if (Cok)
            return WeaponDamageCok(attacker, defender, phase);
        State.DamageDice = attacker[FightRules.DamageDice + phase];
        byte roll = FightRules.Dice(Random, attacker[FightRules.DamageDice + phase], attacker[FightRules.DamageSides + phase]);
        State.PendingDamage = (byte)(roll + attacker[FightRules.DamageBonus + phase]);
        if (IsBackstabCotab(attacker, defender))
        {
            int levels = (sbyte)attacker[FightRules.ThiefLevel] +
                         (sbyte)attacker[CreatureField.LevelsOld + 6] * EclMemory.CotabSecondClassActive(attacker);
            byte times = (byte)((byte)((ushort)(levels - 1) >> 2) + 2);
            State.PendingDamage = State.DamageCell(State.PendingDamage * times);
        }
        State.DamageFlags = 0;
        Effects.Trigger(FightRules.TriggerDamageAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerDamageDefender, defender, State);
        return State.PendingDamage;
    }

    /// <summary>
    /// <c>tpov_008d:0318</c> (PoR 0x12AF4): what a hit (or the miss) does. A hit inflicts <paramref name="damage"/>
    /// (<c>tpov_00ed:23d5</c>, <see cref="FightRules.InflictDamage"/>); damage &gt; 0 clears the defender's cast allowed
    /// and a spell it was casting is lost from <b>the defender's</b> memorised spells (<c>tpov_00ed:1520</c>, 84 slots;
    /// PoR removes it from the current creature, the attacker). The message (<see cref="FightState.AttackMessage"/>).
    /// A defender out of play: <c>tpov_00e3:15ab</c> (<see cref="CotabDroppedEffects"/>, then the 0x4D / 0xB3 side
    /// change), trigger 0x0D, and while still out of play the map removal (<c>tpov_0121:0e6f</c>,
    /// <see cref="CombatMap.Downed"/>); then <see cref="FightState.AttackEnd"/>.
    /// </summary>
    internal void HitCotab(EclCharacter att, EclCharacter def, bool hit, int manner, int damage, int shown)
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
                FightSpells.RemoveSpell(def, rec[CombatRecord.SpellCast], State.KeepCastSpells()); // tpov_00ed:1520 (84 slots)
                rec[CombatRecord.SpellCast] = 0;
                if (Cok)
                    FightRules.EndActions(rec); // CoK tpov_0088:033e: tpov_00e6:2964(defender), its turn is lost too
            }
        }
        var message = new AttackMessage(att, def, manner, shown, hit, wasInPlay, spellLost);
        State.AttackMessage?.Invoke(message);
        bool down = false;
        if (def[FightRules.InPlay] == 0)
        {
            down = true;
            if (Cok)
                CokDropEffects(def, Effects); // tpov_00db:1440
            else
                CotabDropEffects(def, Effects);
            Effects.Trigger(FightRules.TriggerHpZero, def, State);
            // CoK (tpov_0088:066a): a creature waiting for its death throes stays on its square
            if (EffectHandlers.LeavesMap(def, Cok) && Geometry is CombatMap map && map.OnMap(def))
                map.Downed(def, State, sound: !State.FrontEndPlaysDowned);
        }
        State.AttackEnd?.Invoke(message, down);
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Pools of Darkness's attack parts in unit <c>tpov_00a1</c> where they are not SotSB's (docs/re/pod-combat.md
/// section 6).</summary>
public sealed partial class Fight
{
    /// <summary>PoD's backstab multiplier: ((the thief level − 1, 16 bits) &gt;&gt; 2) + 2, low byte, at most 5 (PoD
    /// <c>tpov_00a1:019c</c>; SotSB has no cap).</summary>
    public static byte PodBackstabTimes(byte thiefLevel)
    {
        byte times = (byte)(((ushort)(thiefLevel - 1) >> 2) + 2);
        return times > 5 ? (byte)5 : times;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:019c</c>(phase, defender, attacker), the damage of a hit: DS:A7D6 = the phase's dice count, DS:A7D8
    /// (a word) = the dice (<c>tpov_00e2:13bf</c>) + the phase's signed bonus, below 0 → 0; classes 4 (attacker) and 5
    /// (defender); a backstab (<paramref name="backstab"/>, PoD <c>tpov_00a1:2720</c>) multiplies it by
    /// <see cref="PodBackstabTimes"/> of the thief level (<paramref name="thiefLevel"/>, PoD <c>tpov_0102:1276</c>(6)),
    /// 16 bits; DS:A7D2 = 0. Returns the word; <see cref="FightState.PendingDamage"/> holds its low byte (the engine's
    /// cell is a byte, open: pod-combat.md section 6).
    /// </summary>
    internal int WeaponDamagePod(EclCharacter attacker, EclCharacter defender, int phase, Func<bool> backstab,
        Func<EclCharacter, byte> thiefLevel)
    {
        State.DamageDice = attacker[FightRules.DamageDice + phase];
        byte roll = FightRules.Dice(Random, attacker[FightRules.DamageDice + phase], attacker[FightRules.DamageSides + phase]);
        int damage = roll + (sbyte)attacker[FightRules.DamageBonus + phase];
        if (damage < 0)
            damage = 0;
        State.PendingDamage = (byte)damage;
        Effects.Trigger(FightRules.TriggerDamageAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerDamageDefender, defender, State);
        if (State.PendingDamage != (byte)damage)
            damage = State.PendingDamage; // an effect changed it (the byte cell)
        if (backstab())
            damage = (ushort)(PodBackstabTimes(thiefLevel(attacker)) * damage);
        State.PendingDamage = (byte)damage;
        State.DamageFlags = 0;
        return damage;
    }

    internal int WeaponDamagePodInFightPublic(EclCharacter attacker, EclCharacter defender, int phase) =>
        WeaponDamagePodInFight(attacker, defender, phase);

    internal byte[]? SotsbWeaponPublic(EclCharacter c) => SotsbWeapon(c);

    /// <summary>The PoD path of <see cref="WeaponDamageSotsb"/>: PoD's backstab test (<see cref="IsBackstabPod"/>) with
    /// PoD's class level <see cref="PodRecalc.Level"/>. Returns the word (PoD DS:A7D8).</summary>
    private int WeaponDamagePodInFight(EclCharacter attacker, EclCharacter defender, int phase) =>
        WeaponDamagePod(attacker, defender, phase, () => PodCalls.Backstab(attacker, defender), Dqk ? DqkThiefLevel : PodThiefLevel);

    private static byte PodThiefLevel(EclCharacter c) => PodRecalc.Level(c.Record, 6);

    /// <summary>PoD <c>tpov_00a1:2720</c>(defender, attacker), the backstab test (<see cref="PodAimRules.IsBackstab"/>)
    /// with PoD's direction <c>tpov_00ec:36c5</c> (<see cref="PodDirection"/>) and distance <c>tpov_00ec:2c22</c>.</summary>
    internal bool IsBackstabPod(EclCharacter attacker, EclCharacter defender)
    {
        byte? weaponType = PodCalls.Weapon(attacker) is { Length: > 0x2E } w ? w[0x2E] : null;
        return PodAimRules.IsBackstab(attacker, defender, Record(defender), Dqk ? DqkThiefLevel : PodThiefLevel, weaponType,
            () => PodCalls.Distance(attacker, defender), () => (byte)PodDirection(attacker, defender));
    }

    /// <summary>PoD <c>tpov_00a1:182a</c>(attacker, defender), the note: the defender's flank count +0x0E + 1 and its spread
    /// +0x11 = (+0x11 + the angle from its facing +8 to the attacker, folded to 0..4) mod 8 (SotSB's <c>:1638</c>;
    /// <paramref name="directionToAttacker"/> = PoD <c>tpov_00ec:36c5</c>(defender, attacker)).</summary>
    internal static void NoteAttackPod(CombatRecord d, int directionToAttacker)
    {
        d[CombatRecord.FlankCount]++;
        int angle = (directionToAttacker - d[CombatRecord.Facing] + 8) % 8;
        if ((byte)angle > 4)
            angle = 8 - angle;
        d[CombatRecord.FlankSpread] = (byte)((d[CombatRecord.FlankSpread] + angle) % 8);
    }

    /// <summary>PoD <c>tpov_00ec:36c5</c>(from, to), the direction 0..7 from one creature's square to another's (squares
    /// <c>tpov_0135:0ca2</c> / <c>:0cca</c>): SotSB's <c>tpov_0151:38c8</c> test for test (<see cref="SotsbDirection"/>;
    /// <c>pod_attack_oracle.py direction</c>, 3750 pairs equal), so the PoD path runs SotSB's port.</summary>
    internal int PodDirection(EclCharacter from, EclCharacter to) => SotsbDirection(from, to);

    /// <summary>PoD's attack calls (the routines <c>tpov_00a1:1403</c> / <c>:0321</c> / <c>:1c3e</c> call), a seam the
    /// oracle tests replace; set to the fight's own routines.</summary>
    internal PodAttackCalls PodCalls
    {
        get => _podCalls ??= new PodAttackCalls(this);
        set => _podCalls = value;
    }
    private PodAttackCalls? _podCalls;

    /// <summary>PoD's target unit (lane D's <see cref="Game.PodAim"/>: the enemy count <c>tpov_00ec:2a6f</c>, the target
    /// test <c>tpov_00a1:0fae</c>), set by the PoD kit.</summary>
    public PodAim? PodAim { get; set; }

    /// <summary>PoD's turn-undead table from DS:09FB (<see cref="PodTurnUndead"/>), set by the PoD kit; null = none.</summary>
    public byte[]? PodTurnTable { get; set; }

    /// <summary>The calls PoD's turn undead makes (<see cref="PodTurnUndead.Run"/>); a seam for the oracle tests.</summary>
    public PodTurnCalls PodTurn
    {
        get => _podTurn ??= new PodTurnCalls(this, i => PodTurnTable is { } t && i >= 0 && i < t.Length
            ? (sbyte)t[i]
            : throw new InvalidOperationException($"(b) PoD's turn-undead table: entry {i} outside the bytes given"));
        set => _podTurn = value;
    }
    private PodTurnCalls? _podTurn;

    /// <summary>PoD DS:AE8C: set when the party attacked an ally (PoD <c>tpov_00a1:2a57</c>), no reader in the program (s215 xrefs: only this write).</summary>
    public bool PodAllyAttacked { get; set; }

    /// <summary>
    /// PoD <c>tpov_00a1:2a57</c>(attacker, defender), the move-attack's check (PoD <c>tpov_005f:1530</c>; lane D's
    /// <see cref="PodFightRules.AllyAttackOk"/>): yes sets DS:AE8C and the global byte 0x35. Dark Queen (0x2784F, called by 0x239A3) asks
    /// for the mover's own autocombat byte, not the target's: a comrade on Quick is not struck without the question.
    /// </summary>
    internal bool PodCanAttack(EclCharacter attacker, EclCharacter defender, Func<bool> ask) =>
        Dqk ? PodFightRules.AllyAttackOk(defender, attacker, ask, PodAllyAttack)
            : PodFightRules.AllyAttackOk(attacker, defender, ask, PodAllyAttack);

    /// <summary>The ally attack accepted (PoD <c>tpov_00a1:2a57</c>'s yes): DS:AE8C := 1 and the global byte 0x35 := 1.</summary>
    internal void PodAllyAttack()
    {
        PodAllyAttacked = true;
        if (Memory.PodGlobals is { Length: > 0x35 } g)
            g[0x35] = 1;
    }

    /// <summary>PoD DS:A7E9: the last attack roll was above 16 and hit (PoD <c>tpov_00e2:11c2</c>).</summary>
    public bool PodHighRoll { get; set; }

    /// <summary>
    /// PoD <c>tpov_00e2:11c2</c>(defense, defender, attacker), the attack roll: every invisibility leaves the attacker
    /// (<c>tpov_00e2:1568</c>); DS:A7DE = 1d20 (<c>tpov_00e2:1374</c>); 1 or less misses (DS:A7E9 untouched); DS:A7E9 = roll
    /// above 16; 20 → 100; class 10 on the attacker, 0x10 on the defender (they may change the roll); the modifier: on the
    /// party side (+0x1EF 0) the global byte +0x2E (signed) adjusted by the difficulty +0x26 (1: +2, 2: +1, 4: −1, 5: −2),
    /// else the global byte +0; a hit when the roll is not negative and the defense (unsigned) is at most roll + THAC0
    /// +0x1F1 (unsigned) + modifier (16-bit sums). DS:A7E9 stays set only on a hit. (The touch roll of PoD's spells is the
    /// same routine: <c>FightSpells.PodTouch</c>.)
    /// </summary>
    internal bool AttackRollPod(EclCharacter attacker, EclCharacter defender, byte defense)
    {
        PodCalls.RemoveInvisibility(attacker); // tpov_00e2:1568
        State.AttackRoll = (sbyte)FightRules.Dice(Random, 1, 20);
        if (State.AttackRoll <= 1)
            return false;
        PodHighRoll = State.AttackRoll > 16;
        if (State.AttackRoll == 20)
            State.AttackRoll = 100;
        Effects.Trigger(FightRules.TriggerAttackRollAttacker, attacker, State);
        Effects.Trigger(FightRules.TriggerAttackRollDefender, defender, State);
        var g = Memory.PodGlobals;
        byte g0 = g.Length > 0x2E ? g[0] : (byte)0, g26 = g.Length > 0x2E ? g[0x26] : (byte)0,
            g2E = g.Length > 0x2E ? g[0x2E] : (byte)0;
        int mod = attacker[FightRules.Hostile] == 0
            ? (sbyte)(byte)(g2E + g26 switch { 1 => 2, 2 => 1, 4 => -1, 5 => -2, _ => 0 })
            : (sbyte)g0;
        bool hit = State.AttackRoll >= 0 && defense <= State.AttackRoll + attacker[FightRules.Thac0] + mod;
        PodHighRoll = PodHighRoll && hit;
        return hit;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:1c3e</c>(var defense, defender, attacker), the range penalty: SotSB's <c>tpov_00c9:1a82</c>
    /// (<see cref="FightRules.RangePenalty"/>) with PoD's distance <c>tpov_00ec:2c22</c>(attacker, defender), ranged test
    /// <c>tpov_00ec:3280</c> and the readied weapon +0x1AB: d = the distance; band = (the weapon's range DS:94E2 + 16 ×
    /// type − 1) div 3 with a ranged weapon, else d; d − band above 0 (signed bytes): d −= band, defense + 2; again: + 3.
    /// </summary>
    internal byte RangePenaltyPod(EclCharacter attacker, EclCharacter defender, byte defense)
    {
        sbyte d = (sbyte)PodCalls.Distance(attacker, defender);
        sbyte band = PodCalls.Ranged(attacker) && PodCalls.Weapon(attacker) is { } w
            ? (sbyte)(byte)((Items[w[0x2E], BaseItemTable.Range] - 1) / 3)
            : d;
        if (d - band > 0)
        {
            d = (sbyte)(d - band);
            defense = (byte)(defense + 2);
        }
        if (d - band > 0)
            defense = (byte)(defense + 3);
        return defense;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:18b9</c>(var done, ammo, from behind, defender, attacker), the attack: SotSB's <c>tpov_00c9:16c7</c>
    /// (<see cref="MakeAttackSotsb"/>) step for step. DS:AEF0 / AEEF = 1 (display), the round limit DS:AE8E = round + 15. A
    /// defender attacked fewer than 2 times this turn (+0x0E) and not from behind faces the attacker (<see cref="PodDirection"/>).
    /// <b>Original bug, fixed:</b> the program stores the direction + 4 (mod 8) first and lets the redraw
    /// <c>tpov_0135:0baf</c> store the direction, which it runs only for a defender in view (<c>tpov_0135:0805</c>), so a
    /// defender out of view was left facing away from its attacker (and open to rear attacks and backstabs); here it
    /// faces the attacker in view or not (docs/re/original-bugs.md). Otherwise its facing stays (one in view is turned
    /// round and back by the drawing). The attacker faces the defender (<c>:0baf</c>) and remembers it (+9); the panel
    /// <c>tpov_00ec:0c95</c>; Delay(100); the missile's flight <c>:27fa</c> with <paramref name="ammo"/>, and again with the
    /// readied weapon (+0x1AB, read with no nil test) of type 0x1C or 0x1D. Done = 1; with attacks left (+0x1F4 or
    /// +0x1F5): the attacker becomes current (DS:9CEE), the attacks <c>:1403</c> (<see cref="RollAttacksPod"/>); the
    /// ammunition's count +0x39, when not 0, drops by the phase-1 attacks made (DS:AED7); at 0, a throwable weapon
    /// (<c>tpov_00ec:32c3</c>, no type 0x43 rule) and +0x3D not 0x17 → a copy (0x3F bytes, +0x34 = 0) joins the treasure
    /// list DS:A7CA after the last thrown one (DS:9CFA) or at its end and becomes the last thrown; the item leaves the
    /// attacker (<c>tpov_00ec:18ef</c>); the attacker's recalculation <c>tpov_00ec:0ebf</c>. Done → done =
    /// <c>tpov_00ec:2cf6</c>(attacker). An attacker in view is redrawn (display).
    /// </summary>
    internal FightRules.AttackOutcome MakeAttackPod(EclCharacter attacker, EclCharacter defender, bool fromBehind, byte[]? ammo)
    {
        var calls = PodCalls;
        var dRec = Record(defender);
        var aRec = Record(attacker);
        State.RoundLimit = (byte)(State.RoundCounter + CotabIdleRounds);
        AttackStarting?.Invoke(attacker, defender);
        if (dRec[CombatRecord.FlankCount] < 2 && !fromBehind)
        {
            byte before = dRec[CombatRecord.Facing];
            dRec[CombatRecord.Facing] = DqkFacing(defender, calls.Direction(defender, attacker));
            DefenderTurned?.Invoke(defender, before);
        }
        else if (DqkIsRooted(defender))
            dRec[CombatRecord.Facing] = DqkRootedFacing; // 0x2ACCB, which every attack runs on the defender
        aRec[CombatRecord.Facing] = DqkFacing(attacker, calls.Direction(attacker, defender)); // tpov_0135:0baf(0, 1, dir, attacker)
        calls.Panel(attacker); // tpov_00ec:0c95
        AttackPosed?.Invoke(attacker);
        aRec.Other = defender;
        var outcome = new FightRules.AttackOutcome(false, defender[FightRules.InPlay] == 0, true, 0, 0);
        int hpBefore = defender.Hp;
        if (ammo is not null)
            calls.Missile(attacker, defender, ammo); // tpov_00a1:27fa
        if (calls.Weapon(attacker) is { Length: > 0x2E } weapon && weapon[0x2E] is 0x1C or 0x1D)
            calls.Missile(attacker, defender, weapon);
        if (attacker[CreatureField.Attacks] != 0 || attacker[CreatureField.Attacks + 1] != 0)
        {
            var saved = State.Current;
            State.Current = attacker;
            outcome = calls.Attacks(attacker, defender, fromBehind, ammo); // tpov_00a1:1403
            if (ammo is not null && !(Dqk && calls.Weapon(attacker) is { Length: > 0x2E } kept && kept[0x2E] == 0x43)) // 0x0BD6E: not used up
                DropSpentWeaponPod(attacker, ammo);
            calls.Recalc(attacker); // tpov_00ec:0ebf
            State.Current = saved;
        }
        if (outcome.ActionsDone)
            outcome = outcome with { ActionsDone = calls.EndActions(attacker) }; // tpov_00ec:2cf6
        AttackMade?.Invoke(attacker, defender, outcome, hpBefore);
        return outcome;
    }

    /// <summary>PoD <c>tpov_00a1:18b9</c>'s ammunition step (see <see cref="MakeAttackPod"/>).</summary>
    private void DropSpentWeaponPod(EclCharacter attacker, byte[] ammo)
    {
        if (ammo[0x39] != 0)
            ammo[0x39] = (byte)(ammo[0x39] - State.AttacksMade[1]);
        if (ammo[0x39] != 0)
            return;
        if (PodCalls.Thrown(attacker) && ammo[0x3D] != 0x17)
        {
            var copy = (byte[])ammo.Clone();
            copy[CombatRules.ItemEquipped] = 0;
            var list = Encounter.TreasureItems;
            int at = Encounter.LastThrownItem is { } last && list.IndexOf(last) is >= 0 and var i ? i + 1 : list.Count;
            list.Insert(at, copy);
            PodCalls.FreeItem(attacker, ammo); // tpov_00ec:18ef
            Encounter.LastThrownItem = copy;
        }
        else
            PodCalls.FreeItem(attacker, ammo);
    }

    internal void MissileFlightPublic(EclCharacter attacker, EclCharacter defender, byte[] item) =>
        MissileFlight(attacker, defender, item);

    /// <summary>
    /// PoD <c>tpov_00a1:1403</c>(attacker, defender, from behind, var done, ammo), the attacks: SotSB's <c>tpov_00c9:11dd</c>
    /// (<see cref="RollAttacksSotsb"/>) with these differences: the miss sound only without ammunition; no rule for a
    /// readied weapon of type 0x42; the damage a word (DS:A7D8: <see cref="WeaponDamagePod"/>), the attacker's trigger
    /// phase + 1 when it is above 0 (signed); the roll <c>tpov_00e2:11c2</c> (<see cref="AttackRollPod"/>); the range
    /// penalty <c>:1c3e</c> (<see cref="RangePenaltyPod"/>); a helpless defender's damage HP + 5 a word (no byte wrap); no
    /// sweep budget to clear; done → <c>tpov_00ec:2cf6</c> (the end of actions, true). Read: the large weapon goes by the
    /// readied pointer +0x1AB (DS:94D6 + 16 × type: dice +2, sides +3, bonus − the small bonus +0xB + the large +4).
    /// </summary>
    internal FightRules.AttackOutcome RollAttacksPod(EclCharacter att, EclCharacter def, bool fromBehind, byte[]? ammo)
    {
        var calls = PodCalls;
        var aRec = Record(att);
        var dRec = Record(def);
        State.HitsMade[1] = State.HitsMade[2] = 0;
        State.AttacksMade[1] = State.AttacksMade[2] = 0;
        bool anyHit = false, down = false, done;
        int hits = 0, attacks = 0;
        State.PendingDamage = 0;
        aRec[CombatRecord.MadeAttack] = 1; // PoD raw +7
        if (!calls.Helpless(def)) // tpov_00ec:0e7a
        {
            if (calls.Weapon(att) is { } w && (def[FightRules.Size] > 0x80 || (def[FightRules.Size] & 7) > 1))
            {
                int t = w[0x2E];
                att[CreatureField.Dice] = Items[t, BaseItemTable.LargeDice];
                att[CreatureField.Sides] = Items[t, BaseItemTable.LargeSides];
                att[CreatureField.DamageBonus] = (byte)(att[CreatureField.DamageBonus] - Items[t, BaseItemTable.SmallBonus] +
                                                        Items[t, BaseItemTable.LargeBonus]);
            }
            calls.Recalc(def); // tpov_00ec:0ebf(defender)
            Effects.Trigger(FightRules.TriggerDefenderAc, def, State); // tpov_00e2:04dd(defender, 0x0B)
            bool behind = fromBehind;
            byte defense;
            if (calls.Backstab(att, def)) // tpov_00a1:2720
                defense = (byte)(def[FightRules.AcRear] - 4);
            else
            {
                if (dRec[CombatRecord.FlankCount] > 1 && calls.Direction(att, def) == dRec[CombatRecord.Facing] &&
                    dRec[CombatRecord.FlankSpread] > 4)
                    behind = true;
                defense = def[behind ? FightRules.AcRear : FightRules.Ac];
            }
            defense = RangePenaltyPod(att, def, defense); // tpov_00a1:1c3e
            int manner = behind ? 1 : 0;
            if (calls.Backstab(att, def))
                manner = 2;
            for (int phase = aRec[CombatRecord.AttackPhase]; phase >= 1; phase--)
            {
                while (att[FightRules.AttacksLeft + phase] != 0 && !down)
                {
                    att[FightRules.AttacksLeft + phase]--;
                    aRec[CombatRecord.AttackPhase] = (byte)phase;
                    State.AttacksMade[phase]++;
                    attacks++;
                    if (!calls.Roll(att, def, defense) && !calls.Helpless(def)) // tpov_00e2:11c2, tpov_00ec:0e7a
                        continue;
                    State.HitsMade[phase]++;
                    calls.Sound(Sound.SoundCue.Impact); // DS:3DF8
                    anyHit = true;
                    hits++;
                    int damage = calls.Damage(att, def, phase); // tpov_00a1:019c
                    if (def[FightRules.InPlay] != 0)
                        calls.Hit(att, def, true, manner, damage, damage); // tpov_00a1:0321
                    if (def[FightRules.InPlay] != 0 && ((short)damage > 0 || (Dqk && att.HasEffect(DqkEmptyBlow))))
                        Effects.Trigger(phase + 1, att, State); // tpov_00e2:04dd(attacker, phase + 1)
                    if (def[FightRules.InPlay] == 0)
                        down = true;
                    if (att[FightRules.InPlay] == 0)
                        att[FightRules.AttacksLeft + phase] = 0;
                }
                if (Dqk)
                    DqkBursts();
            }
            if (!anyHit)
            {
                if (ammo is null)
                    calls.Sound(Sound.SoundCue.Miss); // DS:3DFC
                calls.Hit(att, def, false, manner, 0, 0);
            }
            done = att[CreatureField.Attacks] == 0 && att[CreatureField.Attacks + 1] == 0;
        }
        else
        {
            calls.Sound(Sound.SoundCue.Impact);
            // the program steps down while the phase has no attacks, with no floor (phase 0 reads +0x1F3, the rear AC):
            // the attack calls this only with attacks left, so the floor here never acts
            while (aRec[CombatRecord.AttackPhase] > 0 && att[FightRules.AttacksLeft + aRec[CombatRecord.AttackPhase]] == 0)
                aRec[CombatRecord.AttackPhase]--;
            State.AttacksMade[aRec[CombatRecord.AttackPhase]]++;
            attacks++;
            hits++;
            calls.Hit(att, def, true, 3, def.Hp + 5, 1);
            calls.RemoveInvisibility(att); // tpov_00e2:1568
            att[CreatureField.Attacks] = 0;
            att[CreatureField.Attacks + 1] = 0;
            anyHit = true;
            done = true;
        }
        if (att[FightRules.InPlay] == 0)
            done = true;
        if (done)
            done = calls.EndActions(att); // tpov_00ec:2cf6
        return new FightRules.AttackOutcome(anyHit, def[FightRules.InPlay] == 0, done, hits, attacks);
    }

    /// <summary>
    /// PoD <c>tpov_00a1:0321</c>(attacker, defender, manner, damage, shown, hit), what a hit does: SotSB's
    /// <c>tpov_00c9:02d5</c> (<see cref="HitSotsb"/>) with the damage and the shown number words: a hit inflicts the word
    /// (<c>tpov_00ec:2851</c>, <see cref="InflictDamagePod"/>); damage above 0 (unsigned) clears the defender's cast
    /// allowed and a spell it was casting is lost (<c>tpov_00ec:186d</c>) with its actions ended (<c>tpov_00ec:2cf6</c>).
    /// A defender out of play: the drop list <c>tpov_00e2:15a0</c> (<see cref="PodDropEffects"/>), <b>then the class
    /// 0x0D effects on it</b> (<c>tpov_00e2:04dd</c>; SotSB runs none), then, while still out of play and of status other
    /// than 0x0A, the map removal <c>tpov_0135:0f14</c>. The kind byte +0x1A5 bit 8 skips two message lines (display only).
    /// </summary>
    internal void HitPod(EclCharacter att, EclCharacter def, bool hit, int manner, int damage, int shown)
    {
        var rec = Record(def);
        bool wasInPlay = def[FightRules.InPlay] != 0;
        bool spellLost = (ushort)damage > 0 && rec[CombatRecord.SpellCast] != 0;
        if (hit)
            InflictDamagePod(def, (ushort)damage, State);
        if ((ushort)damage > 0)
        {
            rec[CombatRecord.CastAllowed] = 0;
            if (rec[CombatRecord.SpellCast] != 0)
            {
                PodCalls.ForgetSpell(def, rec[CombatRecord.SpellCast]); // tpov_00ec:186d
                PodCalls.EndActions(def); // tpov_00ec:2cf6
            }
        }
        var message = new AttackMessage(att, def, manner, shown & 0xFFFF, hit, wasInPlay, spellLost);
        State.AttackMessage?.Invoke(message);
        bool downed = false;
        if (def[FightRules.InPlay] == 0)
        {
            downed = true;
            PodCalls.Drop(def); // tpov_00e2:15a0
            Effects.Trigger(FightRules.TriggerHpZero, def, State); // tpov_00e2:04dd(defender, 0x0D)
            if (def[FightRules.InPlay] == 0 && def[FightRules.Status] != PodStatusGone)
                PodCalls.RemoveFromMap(def); // tpov_0135:0f14
        }
        State.AttackEnd?.Invoke(message, downed);
    }

    /// <summary>The status PoD's hit leaves on the map (<c>tpov_00a1:0321</c> tests +0x1ED against 0x0A).</summary>
    public const byte PodStatusGone = 0x0A;

    /// <summary>
    /// PoD <c>tpov_00ec:2851</c>(creature, damage), the damage of a hit with a word: over = damage − HP, the rest HP −
    /// damage (byte); over above 9, or nothing left of an animated creature (status 1) → dead (6); over above 0 → dying
    /// (5) with over (low byte) in the combat record's dying count; nothing left → unconscious (4). A status other than
    /// 0 / 1 takes it out of play with HP 0, its side's count DS:A7CE down and its initiative 0 (in a fight); else HP =
    /// the rest. <see cref="FightRules.InflictDamage"/> with a word.
    /// </summary>
    public static void InflictDamagePod(EclCharacter c, ushort damage, FightState? fight)
    {
        int over = 0;
        int remain = 0;
        if (c.Hp >= damage)
            remain = c.Hp - damage;
        else
            over = (ushort)(damage - c.Hp);
        if (over > 9 || (remain == 0 && c[FightRules.Status] == (byte)CreatureStatus.Animated))
            c[FightRules.Status] = (byte)CreatureStatus.Dead;
        else if (over > 0)
        {
            c[FightRules.Status] = (byte)CreatureStatus.Dying;
            if (fight is not null)
                fight.Record(c)[CombatRecord.Dying] = (byte)over;
        }
        else if (remain == 0)
            c[FightRules.Status] = (byte)CreatureStatus.Unconscious;
        if (c[FightRules.Status] is not ((byte)CreatureStatus.Okay or (byte)CreatureStatus.Animated))
        {
            c[FightRules.InPlay] = 0;
            c.Hp = 0;
            if (fight is not null)
            {
                int side = (sbyte)c[FightRules.Hostile];
                if (side is 0 or 1)
                    fight.TeamCount[side]--;
                fight.Record(c).InitiativeValue = 0;
            }
        }
        else
            c.Hp = remain;
    }

    /// <summary>PoD <c>tpov_00e2:15a0</c>(creature): the first effect of each id of PoD's list DS:0C6E
    /// (<see cref="EffectHandlers.PodDroppedEffects"/>) leaves it, then effect 0x4D with NPC byte 0xB3 → the party side.</summary>
    public static void PodDropEffects(EclCharacter c, IFightEffects effects)
    {
        foreach (var id in effects is EffectHandlers { Dqk: true }
            ? EffectHandlers.DqkDroppedEffects : EffectHandlers.PodDroppedEffects)
            FightRules.RemoveFirstEffect(c, id, effects);
        if (c.HasEffect(CotabDropSideEffect) && c[CreatureField.Npc] == CotabDropSideNpc)
            c[FightRules.Hostile] = 0;
    }
}

/// <summary>The routines PoD's attacks call (<see cref="Fight.RollAttacksPod"/>, <see cref="Fight.HitPod"/>), each the
/// fight's own port; the oracle tests override them to give the program's answers.</summary>
internal class PodAttackCalls(Fight fight)
{
    /// <summary>PoD <c>tpov_00ec:0e7a</c>(creature): helpless.</summary>
    public virtual bool Helpless(EclCharacter c) => FightRules.IsHelpless(c);
    /// <summary>PoD <c>tpov_00a1:2720</c>(defender, attacker).</summary>
    public virtual bool Backstab(EclCharacter att, EclCharacter def) => fight.IsBackstabPod(att, def);
    /// <summary>PoD <c>tpov_00e2:11c2</c>(defense, defender, attacker).</summary>
    public virtual bool Roll(EclCharacter att, EclCharacter def, byte defense) => fight.AttackRollPod(att, def, defense);
    /// <summary>PoD <c>tpov_00a1:019c</c>(phase, defender, attacker): the word DS:A7D8.</summary>
    public virtual int Damage(EclCharacter att, EclCharacter def, int phase) => fight.WeaponDamagePodInFightPublic(att, def, phase);
    /// <summary>PoD <c>tpov_00a1:0321</c>.</summary>
    public virtual void Hit(EclCharacter att, EclCharacter def, bool hit, int manner, int damage, int shown) =>
        fight.HitPod(att, def, hit, manner, damage, shown);
    /// <summary>PoD <c>tpov_00ec:36c5</c>(from, to).</summary>
    public virtual int Direction(EclCharacter from, EclCharacter to) => fight.PodDirection(from, to);
    /// <summary>PoD <c>tpov_00ec:2c22</c>(attacker, defender), the distance in squares.</summary>
    public virtual byte Distance(EclCharacter att, EclCharacter def) => (byte)fight.Geometry.Distance(att, def);
    /// <summary>PoD <c>tpov_00ec:3280</c>(creature): a ranged weapon readied.</summary>
    public virtual bool Ranged(EclCharacter c) => FightRules.HasRangedWeapon(c, fight.Items);
    /// <summary>The readied weapon, PoD +0x1AB.</summary>
    public virtual byte[]? Weapon(EclCharacter c) => fight.SotsbWeaponPublic(c);
    /// <summary>PoD <c>tpov_00ec:0ebf</c>(creature), the stat recalculation.</summary>
    public virtual void Recalc(EclCharacter c) => fight.RecalculateStats(c);
    /// <summary>A sound (PoD root 05A0:0000 with DS:3DF8 / DS:3DFC): <see cref="Sound.SoundCue.Impact"/> the hit,
    /// anything else the miss.</summary>
    public virtual void Sound(Sound.SoundCue cue) =>
        fight.State.Sound.PodEffect(cue == GoldBox.Core.Sound.SoundCue.Impact ? GoldBox.Core.Sound.PodSoundWords.Hit : GoldBox.Core.Sound.PodSoundWords.Thrown);
    /// <summary>PoD <c>tpov_00e2:1568</c>(creature): every invisibility leaves.</summary>
    public virtual void RemoveInvisibility(EclCharacter c) => FightRules.RemoveInvisibility(c, fight.Effects);
    /// <summary>PoD <c>tpov_00a1:1403</c>, the attacks (<see cref="Fight.RollAttacksPod"/>).</summary>
    public virtual FightRules.AttackOutcome Attacks(EclCharacter att, EclCharacter def, bool fromBehind, byte[]? ammo) =>
        fight.RollAttacksPod(att, def, fromBehind, ammo);
    /// <summary>PoD <c>tpov_00a1:27fa</c>(item, defender, attacker), a missile's flight (display).</summary>
    public virtual void Missile(EclCharacter att, EclCharacter def, byte[] item) => fight.MissileFlightPublic(att, def, item);
    /// <summary>PoD <c>tpov_00ec:0c95</c>(creature), the panel (display).</summary>
    public virtual void Panel(EclCharacter c) => fight.AttackPanel?.Invoke(c);
    /// <summary>PoD <c>tpov_00ec:32c3</c>(creature): a throwable weapon readied (ranged, flags 0x14).</summary>
    public virtual bool Thrown(EclCharacter c) => FightRules.HasThrowableWeapon(c, fight.Items);
    /// <summary>PoD <c>tpov_00ec:18ef</c>(item, creature): the item leaves the creature.</summary>
    public virtual void FreeItem(EclCharacter c, byte[] item) => c.Items.Remove(item);
    /// <summary>PoD <c>tpov_00ec:186d</c>(creature, spell): the spell leaves the memorised ones.</summary>
    public virtual void ForgetSpell(EclCharacter c, byte spell) => FightSpells.RemoveSpell(c, spell, fight.Memory.KeepCastSpells);
    /// <summary>PoD <c>tpov_00e2:15a0</c>(creature), the drop list.</summary>
    public virtual void Drop(EclCharacter c) => Fight.PodDropEffects(c, fight.Effects);
    /// <summary>PoD <c>tpov_0135:0f14</c>(creature), the map removal (a body on its square; SotSB's
    /// <c>tpov_018b:0deb</c>, <see cref="CombatMap.Downed"/>, for a creature with a slot not already among the bodies).</summary>
    public virtual void RemoveFromMap(EclCharacter c)
    {
        if (fight.Geometry is CombatMap map && map.Slot(c) > 0 &&
            !map.Bodies.Any(b => b is not null && ReferenceEquals(b.Creature, c)))
            map.Downed(c, fight.State, sound: !fight.State.FrontEndPlaysDowned);
    }
    /// <summary>PoD <c>tpov_00ec:2cf6</c>(creature): the end of actions; true.</summary>
    public virtual bool EndActions(EclCharacter c)
    {
        FightRules.EndActions(fight.Record(c));
        return true;
    }
}

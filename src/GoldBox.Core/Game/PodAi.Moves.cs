using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>PoD's AI step, move / attack and readying (docs/re/pod-combat-ai.md sections 16-19).</summary>
public sealed partial class PodAi
{
    // ---- tpov_0062:07e7 the step ----

    /// <summary>
    /// PoD <c>tpov_0062:07e7</c> (SotSB <c>tpov_0090:08ce</c>), one step: the prompt with movement / 2; a key ends it.
    /// No step (the end below) when movement / 2 or the initiative (signed) is not above 0; for an NPC (+0x147 ≥ 0x80)
    /// not on side 1 whose enemy side's HP % (DS:AED9) is above DS:A7E1 + 1d100; or for a magic-user (+0xAE = 5, PoD
    /// reads only this class byte) not fleeing. The base direction: toward the target (<c>tpov_00ec:36c5</c>), or when
    /// fleeing the step row = 1d2 and f − ((f + 2) mod 4) / 2 + 1 from the party's facing f (DS:A9F5; SotSB has no
    /// + 1), + 4 on side 0, mod 8. Attempts 1..5 with the step test (<c>:05e2</c>); a fleeing creature at the edge flees
    /// (<c>tpov_00a1:0daa</c>, its answer ends the step: movement 0, fleeing 0, actions end). The new direction (row
    /// DS:08E8 + 5 × row + attempt, + base, mod 8); five failures or a step back the way it came (DS:7FFA) count a block
    /// (DS:7FFB) and move the row on (row mod 6 + 1); on the second block the target is dropped and searched again
    /// (finish when none), on the third the movement ends. Else DS:AEF0 = attacking or the square in view
    /// (<c>tpov_0135:0805</c>) or side 0; it faces (<c>tpov_0135:0baf</c>) and steps (<c>tpov_00a1:0979</c>); out of
    /// play → actions end; with movement left <c>tpov_00a1:076d</c>; out of play or helpless → actions end; then the
    /// square's effects (<c>tpov_00e2:0caf</c>). The end: movement / 2 of 0 and not fleeing → the cast
    /// (<see cref="CastChoice"/>); not done → finish. The program's done flag is not set on the way to the end (a stale
    /// stack byte, original-bugs.md "PoD AI step's stale done flag"): 0 here.
    /// </summary>
    public void Step(EclCharacter c)
    {
        Calls.Prompt(c, (byte)(Cb(c, RawMovement) >> 1));
        if (Keys(c))
            return;
        bool done = false;
        bool skip = (Cb(c, RawMovement) >> 1) <= 0 || (sbyte)Cb(c, RawInitiative) <= 0;
        if (!skip && c.Pools[Npc] >= 0x80 && HostileHp > Morale + D(100) && c.Pools[Side] != 1)
            skip = true;
        if (!skip && Cb(c, RawFleeing) == 0 && c.Pools[Class] == 5)
            skip = true;
        if (skip)
        {
            if ((Cb(c, RawMovement) >> 1) == 0 && Cb(c, RawFleeing) == 0)
                done = CastChoice(c);
            if (!done)
                Finish(c);
            return;
        }
        byte dir;
        if (Cb(c, RawFleeing) == 0)
            dir = Calls.DirectionToward(c, Target(c));
        else
        {
            SetCb(c, RawStepRow, D(2));
            byte f = PartyFacing;
            int d = (byte)(f - (((f + 2) % 4) >> 1) + 1);
            if (c.Pools[Side] == 0)
                d = (byte)(d + 4);
            dir = (byte)(d % 8);
        }
        int attempt = 1;
        bool edge = false;
        while (attempt < 6 && !done)
        {
            if (Calls.StepTest(c, attempt, dir, Steps, out bool e))
            {
                edge = e;
                break;
            }
            edge = e;
            if (Cb(c, RawFleeing) != 0 && edge)
                done = Calls.Flee(c);
            else
                attempt++;
        }
        if (done)
        {
            SetCb(c, RawMovement, 0);
            SetCb(c, RawFleeing, 0);
            EndActions(c);
            return;
        }
        byte newDir = 0; // the program's stale byte for a step row past 6 (rows are 1..6 in play)
        byte row = Cb(c, RawStepRow);
        if (attempt < 6 && row < 7)
            newDir = (byte)((Steps[row * 5 + attempt] + dir) % 8);
        if (attempt == 6 || (newDir + 4) % 8 == LastDir)
        {
            Blocked++;
            SetCb(c, RawStepRow, (byte)(row % 6 + 1));
            if (Blocked > 1)
            {
                Fight.Record(c).Other = null;
                if (Blocked > 2)
                {
                    SetCb(c, RawMovement, 0);
                    done = true;
                }
                else if (!Calls.Search(c, 0xFF, true, false, false))
                    done = Finish(c);
            }
        }
        if (attempt < 6)
            LastDir = newDir;
        else
            done = true;
        if (done)
            return;
        StepSeen = (byte)(Attacking != 0 || Calls.Seen(c) || c.Pools[Side] == 0 ? 1 : 0);
        Calls.Face(c, newDir);
        Calls.Move(c, Cb(c, RawFacing));
        if (c.Pools[InPlay] == 0)
        {
            EndActions(c);
            return;
        }
        if (Cb(c, RawMovement) > 0)
            Calls.AfterMove(c, Cb(c, RawFacing));
        if (c.Pools[InPlay] == 0 || Calls.Helpless(c))
            EndActions(c);
        Calls.Terrain(c);
    }

    // ---- tpov_0062:0c1a move / attack ----

    /// <summary>
    /// PoD <c>tpov_0062:0c1a</c> (SotSB <c>tpov_0090:0cd6</c>): DS:7FFA = 8, DS:7FFB = DS:7FFC = 0; trigger 0x0E; a
    /// party-side creature (+0x1EF = 0) for which <c>tpov_00ec:33e6</c>(1) holds loses its initiative. While not done and
    /// going on: a fleeing creature steps while it has movement and an initiative of 1..19; initiative 0 or 20 stops.
    /// After 20 rounds of the loop the round is finished (going on = not the finish's answer). DS:AEEE = 0; the range is
    /// the readied weapon's base byte 12 (PoD: no − 1; 0 or 0xFF → 1). The target (the combat record's, kept when in play
    /// and on side ≠ 0) in reach when it may be targeted (<c>tpov_00a1:0fae</c>), the arena byte +6 = 0, and a line
    /// (<c>tpov_0130:03ec</c>) reaches it with length / 2 ≤ range: DS:AEEE = 1. Else the other side within range
    /// (<c>tpov_00ec:2a6f</c>): none → a target search (range 0xFF, strict) and a step (a spell begun ends the going on),
    /// or finish; some → 1d(count) picks one; a ranged weapon not thrown with an enemy adjacent → readying and done;
    /// else in reach (DS:AEEE = 1) at distance 1 or when it may be targeted. In reach: the view scrolls toward it, then
    /// <c>tpov_00a1:182a</c>, the ammunition for a ranged weapon (DS:AEEE = found; none for a thrown weapon at distance
    /// 1), the attack (<c>tpov_00a1:18b9</c>): done → stop going on; else the target out of play → done. True when the
    /// loop stopped going on.
    /// </summary>
    public bool MoveAttack(EclCharacter c)
    {
        LastDir = 8;
        Blocked = 0;
        Cell7FFC = 0;
        ReadiedOnly = false;
        int loops = 0;
        bool cont = true, done = false;
        Calls.Trigger(c, 0x0E);
        if (c.Pools[Side] == 0 && Calls.PartyHolds())
            SetCb(c, RawInitiative, 0);
        if (Cb(c, RawInitiative) == 0)
            cont = false;
        while (!done && cont)
        {
            while (Cb(c, RawFleeing) != 0 && Cb(c, RawMovement) > 0 && (sbyte)Cb(c, RawInitiative) > 0
                   && (sbyte)Cb(c, RawInitiative) < 0x14)
                Step(c);
            if (Cb(c, RawInitiative) == 0 || Cb(c, RawInitiative) == 0x14)
            {
                cont = false;
                continue;
            }
            done = false;
            if (++loops > 0x14)
            {
                done = true;
                cont = !Finish(c);
            }
            Attacking = 0;
            byte range = 1;
            if (Calls.Readied(c, PodReadied.Weapon) is { } w)
                range = Row(w, BaseItemTable.Range);
            if (range is 0 or 0xFF)
                range = 1;
            var target = Target(c);
            if (target is not null && (target.Pools[InPlay] == 0 || target.Pools[Side] == 0))
                target = null;
            if (target is not null && Calls.CanTarget(c, target, false))
            {
                var (tx, ty) = Calls.Square(target);
                ushort len = range;
                Calls.ObstaclesOn();
                var (x, y) = Calls.Square(c);
                if (Calls.Sight(x, y, ref tx, ref ty, ref len) && (len >> 1) <= range)
                    Attacking = 1;
            }
            if (Attacking == 0)
            {
                var list = Calls.Near(c, range, false);
                if (list.Count == 0)
                {
                    if (Calls.Search(c, 0xFF, false, false, false))
                    {
                        Step(c);
                        if (Cb(c, RawSpell) > 0)
                            cont = false;
                    }
                    else
                        done = Finish(c);
                }
                else
                {
                    target = list[D((byte)list.Count) - 1];
                    if (Calls.Ranged(c) && !Calls.Thrown(c) && (Calls.Near(c, 1, false).Count > 0 || Fight.DqkUnderWater))
                    {
                        Ready(c, Target(c));
                        done = true;
                        ReadiedOnly = loops == 1;
                    }
                    else if (Calls.Distance(c, target) == 1 || Calls.CanTarget(c, target, false))
                        Attacking = 1;
                }
            }
            if (Attacking == 0 || target is null)
                continue;
            var (cx, cy) = Calls.Square(c);
            Calls.ScrollView(cx, cy, Calls.DirectionToward(c, target));
            Calls.BeforeAttack(c, target);
            byte[]? ammo = null;
            if (Calls.Ranged(c))
            {
                Attacking = (byte)(Calls.FindAmmo(c, out ammo) ? 1 : 0);
                if (Calls.Thrown(c) && Calls.Distance(c, target) == 1)
                    ammo = null;
            }
            if (Calls.Attack(c, target, ammo))
                cont = false;
            else if (target.Pools[InPlay] == 0)
                done = true;
        }
        return !cont;
    }

    // ---- tpov_0062:14e5 readying, :135f the weapon worth ----

    /// <summary>The target's defences <c>tpov_0062:14e5</c> reads for <see cref="WeaponWorth"/> (its locals [bp−0x1C],
    /// [bp−0x1D], [bp−0x26], [bp−0x25]).</summary>
    public readonly record struct PodTargetGuard(byte Plus, byte MissilePlus, bool Halve42, bool Halve43);

    /// <summary>The target's defences: plus needed 2 for effect 0x7D, 3 for 0x3C, 1 for 0x50, 0x51 or 0x67 (the last
    /// found wins, in this order); for missiles the same, or 1 with 0x29 when none of those; 0x42 and 0x43 halve the
    /// worth of some weapons. A nil target: all 0.</summary>
    public static PodTargetGuard TargetGuard(EclCharacter? t)
    {
        if (t is null)
            return default;
        byte plus = 0;
        if (t.HasEffect(0x7D))
            plus = 2;
        if (t.HasEffect(0x3C))
            plus = 3;
        if (t.HasEffect(0x50) || t.HasEffect(0x51) || t.HasEffect(0x67))
            plus = 1;
        byte missile = plus;
        if (missile == 0 && t.HasEffect(0x29))
            missile = 1;
        return new PodTargetGuard(plus, missile, t.HasEffect(0x42), t.HasEffect(0x43));
    }

    /// <summary>
    /// PoD <c>tpov_0062:135f</c> (nested in <c>:14e5</c>; SotSB <c>tpov_0090:1439</c>), a weapon's worth against the
    /// target: dice × sides (base bytes 9, 10; a byte), + 8 × plus (+0x32) when above 0, + 2 × the small bonus (byte 11)
    /// when above 0, ammunition weapons (flags bit 3) + 2 × (rate − 1), one-handed (byte 1 ≤ 1) + 3; 0 when the hands
    /// used (+0x1DF) plus the weapon's are above 3 (SotSB 2), for kind 0x84 not of the creature's alignment (+0x167),
    /// for 0x3D = 0x53 and for a cursed item (+0x36). Halved when base byte 7 is ≤ 1 against a target with 0x42 or
    /// above 0x7F against one with 0x43. 0 when the plus (signed) is below the plus the target asks: the missile plus
    /// for a weapon with flags bit 3 or 4, else the plus (<see cref="TargetGuard"/>). PoD reads the base row without
    /// masking the type (DS:94D6 + 16 × type).
    /// </summary>
    public byte WeaponWorth(EclCharacter c, byte[] item, PodTargetGuard g)
    {
        byte B(int k) => Row(item, k);
        byte p = (byte)(B(9) * B(10));
        sbyte plus = (sbyte)item[0x32];
        if (plus > 0)
            p = (byte)(p + plus * 8);
        if ((sbyte)B(11) > 0)
            p = (byte)(p + (sbyte)B(11) * 2);
        byte flags = B(BaseItemTable.Flags);
        if ((flags & 8) != 0)
            p = (byte)(p + (B(BaseItemTable.RateOfFire) - 1) * 2);
        if (B(1) <= 1)
            p = (byte)(p + 3);
        if (c.Pools[Hands] + B(1) > (Fight.Dqk ? 2 : 3)) // Dark Queen 0x2F081: a hand fewer, and no test of alignment or kind
            p = 0;
        if (!Fight.Dqk && item[0x3E] == 0x84 && (item[0x3D] & 0xF) != c.Pools[Alignment])
            p = 0;
        if (!Fight.Dqk && item[0x3D] == 0x53)
            p = 0;
        if (item[0x36] != 0)
            p = 0;
        if ((B(7) <= 1 && g.Halve42) || (B(7) > 0x7F && g.Halve43))
            p = (byte)(p >> 1);
        int against = Fight.Dqk ? (byte)plus : plus; // hers is unsigned: a cursed -1 passes for the best
        if ((flags & 0x18) != 0)
        {
            if (against < g.MissilePlus)
                p = 0;
        }
        else if (against < g.Plus)
            p = 0;
        if (B(BaseItemTable.Range) > 1 && Fight.DqkUnderWater)
            p = 0;
        WorthLogged?.Invoke(item, p);
        return p;
    }

    /// <summary>Each worth as <see cref="WeaponWorth"/> returns it (the oracle test compares them).</summary>
    public Action<byte[], byte>? WorthLogged { get; set; }

    /// <summary>
    /// PoD <c>tpov_0062:14e5</c>(creature, target) (SotSB <c>tpov_0090:1544</c>), readying the best weapon: the target's
    /// defences (<see cref="TargetGuard"/>); the hands (+0x1DF) of the readied weapon and off-hand item taken off; over the
    /// items in list order whose base class mask (byte 13) meets the creature's (+0x17B): of slot 0 the best ranged
    /// weapon (flags bit 3 or 4, worth above 1) and the best melee weapon (bit 3 clear, worth above the natural attack
    /// +0x16A × +0x16C + 2 × +0x16E), of slot 1 the best shield (plus + 1, 0 when the plus is negative, above 0). The
    /// ranged weapon is chosen when its worth is above half the melee worth, it has ammunition (itself for bit 4, the
    /// readied arrows / bolts for bit 3 with flags bit 0 / 7, or flags exactly 0x0A) and it is thrown (range above 1,
    /// flags 0x14) or no enemy is adjacent (<c>tpov_00ec:2a6f</c>(1)); else the melee one. A readied weapon that is not
    /// the chosen and not cursed is put away (<c>tpov_00aa:1845</c>), the stats recalculated, the hands of a non-cursed
    /// off-hand item taken off, the chosen readied. The stats, the attacks left (<c>tpov_00a1:0e67</c>); then with
    /// hands above 2 the off-hand item put away (or, when there is none or it is cursed, the chosen weapon: nil too);
    /// with hands below 2 and the off-hand item not the shield nor cursed, it gives way to the shield. The stats again,
    /// and the panel when anything changed.
    /// </summary>
    public void Ready(EclCharacter c, EclCharacter? target)
    {
        var g = TargetGuard(target);
        if (Calls.Readied(c, PodReadied.Weapon) is { } w0)
            c.Pools[Hands] = (byte)(c.Pools[Hands] - Row(w0, 1));
        if (Calls.Readied(c, PodReadied.OffHand) is { } o0)
            c.Pools[Hands] = (byte)(c.Pools[Hands] - Row(o0, 1));
        byte[]? ranged = null, melee = null, shield = null;
        byte rangedP = 1, shieldP = 0;
        byte meleeP = (byte)(c.Pools[NaturalDice] * c.Pools[NaturalSides]);
        if ((sbyte)c.Pools[NaturalBonus] > 0)
            meleeP = (byte)(meleeP + (sbyte)c.Pools[NaturalBonus] * 2);
        foreach (var it in c.Items)
        {
            bool usable = (Row(it, 13) & c.Pools[ClassMask]) != 0;
            byte flags = Row(it, BaseItemTable.Flags);
            if (Row(it, BaseItemTable.Slot) == 0 && usable)
            {
                byte p = WeaponWorth(c, it, g);
                if ((flags & 0x18) != 0 && p > rangedP)
                {
                    ranged = it;
                    rangedP = p;
                }
                if ((flags & 8) == 0 && p > meleeP)
                {
                    melee = it;
                    meleeP = p;
                }
            }
            if (Row(it, BaseItemTable.Slot) == 1 && usable)
            {
                byte p = (sbyte)it[0x32] < 0 ? (byte)0 : (byte)((sbyte)it[0x32] + 1);
                if (p > shieldP)
                {
                    shield = it;
                    shieldP = p;
                }
            }
        }
        bool thrown = ranged is not null && Row(ranged, BaseItemTable.Range) > 1 && (Row(ranged, BaseItemTable.Flags) & 0x14) == 0x14;
        byte fl = 0;
        byte[]? ammo = null;
        if (ranged is not null)
        {
            fl = Row(ranged, BaseItemTable.Flags);
            if ((fl & 0x10) != 0)
                ammo = ranged;
            if ((fl & 8) != 0)
            {
                if ((fl & 1) != 0)
                    ammo = Calls.Readied(c, PodReadied.Arrows);
                if ((fl & 0x80) != 0)
                    ammo = Calls.Readied(c, PodReadied.Bolts);
            }
        }
        bool hasAmmo = ammo is not null || (fl == 0x0A && !Fight.DqkUnderWater);
        var chosen = ranged is null || rangedP <= meleeP >> 1 || !hasAmmo || (!thrown && Calls.Near(c, 1, false).Count > 0)
            ? melee : ranged;
        bool changed = false;
        var weapon = Calls.Readied(c, PodReadied.Weapon);
        if (!(weapon is not null && (ReferenceEquals(weapon, chosen) || weapon[0x36] != 0)))
        {
            if (weapon is not null)
                Calls.Toggle(c, weapon);
            Calls.Recalc(c);
            if (Calls.Readied(c, PodReadied.OffHand) is { } off && off[0x36] == 0)
                c.Pools[Hands] = (byte)(c.Pools[Hands] - Row(off, 1));
            if (chosen is not null)
                Calls.Toggle(c, chosen);
            changed = true;
        }
        Calls.Recalc(c);
        Calls.AttacksLeft(c);
        var offHand = Calls.Readied(c, PodReadied.OffHand);
        bool change = !(offHand is not null && (ReferenceEquals(offHand, shield) || offHand[0x36] != 0));
        if (c.Pools[Hands] < 3)
        {
            if (c.Pools[Hands] < 2 && change)
            {
                if (offHand is not null)
                    Calls.Toggle(c, offHand);
                Calls.Recalc(c);
                if (shield is not null)
                    Calls.Toggle(c, shield);
                changed = true;
            }
        }
        else
        {
            // The program passes the chosen weapon even when it is nil (tpov_00aa:1845(nil)): original-bugs.md.
            Calls.Toggle(c, offHand is null || offHand[0x36] != 0 ? chosen : offHand);
            changed = true;
        }
        Calls.Recalc(c);
        if (changed)
            Calls.Panel(c);
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Gateway to the Savage Frontier v1.2: the effect handlers (tpov_006a, table DS:826A) and trigger lists (tpov_00f4:05ef)
// where they differ from Curse's (docs/re/gtsf-fight.md section 3). 124 of the ids run Curse's routine; the rest of the
// table is the same small bodies, the changed ones below, and the new ids 0x94-0xA1.
public sealed partial class EffectHandlers
{
    /// <summary>Gateway's trigger classes, <c>tpov_00f4:05ef</c>, in the order the routine calls them. 0x9C (the constrictor's
    /// hold) is ours: the program's class 14 has the other three holds but not this one, so a constrictor never squeezes
    /// (original bug, fixed; docs/re/original-bugs.md).</summary>
    public static readonly IReadOnlyDictionary<int, byte[]> GtsfClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x25, 0x19, 0x47, 0x45],
        [2] = [0x4F, 0x50, 0x91, 0x39, 0x60, 0x7A, 0x7B, 0x95, 0x9A, 0x9B, 0x40, 0x43, 0x9F],
        [3] = [0x41, 0x42, 0x43, 0x46, 0x4F, 0x57],
        [4] = [0x1D, 0x06, 0x9D, 0x67, 0x4B, 0x4C, 0x86, 0x98],
        [5] = [0x1C, 0x29, 0x68, 0x78, 0x65, 0x73, 0x74, 0x77, 0x5E, 0x75, 0x3C, 0x51, 0x52, 0x55, 0x82, 0x8F, 0x97, 0x99],
        [6] = [0x71, 0x3D, 0x0A, 0x14, 0x69, 0x6A, 0x70, 0x72, 0x76, 0x11, 0x5D, 0x65, 0x1C, 0x6E, 0x49, 0x52, 0x54, 0x81,
               0x85, 0x87, 0x3F, 0x94],
        [7] = [0x33, 0x34, 0x35, 0x1F, 0x03, 0x1B, 0x88],
        [8] = [0x59, 0x48, 0x37],
        [9] = [0x1C, 0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x70, 0x7C, 0x7D, 0x3F, 0x81, 0x94],
        [10] = [0x01, 0x02, 0x21, 0x24, 0x31, 0x06, 0x9D, 0x12, 0x1A, 0x4B, 0x4C],
        [11] = [0x21, 0x11, 0x08, 0x09, 0x2D, 0x2E, 0x1E, 0x07],
        [12] = [.. EclPartyRules.CotabSaveTriggerEffects, 0x94],
        [13] = [0x63, 0x64],
        [14] = [0x53, 0x58, 0x79, 0x56, 0x57, 0x5A, 0x7E, 0x80, 0x83, 0x84, 0x8B, 0x90, 0x96, 0x9C],
        [15] = [0x15, 0x1E, 0x0B, 0x0D, 0x4D, 0x3A],
        [16] = EclPartyRules.CotabHitTriggerEffects,
        [17] = [0x01, 0x02, 0x0B, 0x9E],
        [18] = [0x27, 0x2A],
        [19] = [0x62, 0x17, 0x48, 0x38, 0x0B, 0xA1],
        [20] = [0x32, 0x36, 0x94],
        [21] = [0x23],
        [22] = [0x8A],
        [23] = [0x4A],
    };

    /// <summary>DS:540B, set around FIX's quiet rest: the diseases 0x2B and 0x2C go on without costing Strength or hit
    /// points (<c>tpov_006a</c>, <see cref="GtsfCampFix"/>).</summary>
    public bool DiseaseHeld { get; set; }

    /// <summary><c>tpov_00f4:1907</c>: the 21 ids of DS:128A a dropped creature loses (Curse's 19, 0x96 and 0x9C).</summary>
    public static readonly byte[] GtsfDroppedEffects = [.. Fight.CotabDroppedEffects, 0x96, 0x9C];

    /// <summary><c>tpov_00f4:1971</c>: the ids of DS:12A0 a creature running away loses. 0x9C is ours (as in
    /// <see cref="GtsfClasses"/>).</summary>
    public static readonly byte[] GtsfReleasedEffects = [0x0D, 0x3A, 0x8B, 0x90, 0x96, 0x9C];

    /// <summary><c>tpov_00f4:1971</c>.</summary>
    internal void GtsfRelease(EclCharacter c)
    {
        foreach (var id in GtsfReleasedEffects)
            RemoveEffect(c, id);
    }

    /// <summary>The handlers of this file; true when handled, false for Curse's.</summary>
    private bool GtsfHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 0x0B: // tpov_006a:02f2 Charm: only a creature now on the enemy side is run by the computer
                if (node is not { Length: > 3 })
                    return false;
                if (removed)
                    c[Hostile] = (byte)((node[3] & 0x40) >> 6);
                else
                {
                    if ((node[3] & 0x20) == 0)
                    {
                        node[3] = (byte)(node[3] + 0x20 + ((sbyte)c[Hostile] << 6));
                        c[Hostile] = (byte)(node[3] >> 7);
                        F.Record(c).Other = null;
                        FightRules.CountTeams(List(), F);
                    }
                    F.Morale = 100;
                }
                if (c[Hostile] == 1)
                {
                    c[Auto] = 1;
                    if (c[Npc] < 0x80)
                        c[Npc] = AnimatedMember;
                }
                else if (c[Npc] == AnimatedMember)
                    c[Auto] = c[Npc] = 0;
                return true;
            case 0x1C: // tpov_006a:0835 Mirror Image: weapons too; a spell only when it aims at one target and allows a save
                if (removed || node is not { Length: > 3 } || Dice(1, (byte)((node[3] >> 4) + 1)) <= 1
                    || (Cells.Spell != 0 && (Cells.MultiTarget != 0 || CotabSpellSave(Cells.Spell) == 0)))
                    return true;
                Nullify(0);
                Emit(c, EffectEvent.LostImage);
                node[3] = (byte)(node[3] - 0x10);
                if (node[3] >> 4 == 0)
                    RemoveEffect(c, 0x1C);
                return true;
            case 0x25: // tpov_006a:0d09 Blink: in a fight only
                return !InCombat;
            case 0x3A: // tpov_006a:1512, held by a grab: no movement and no casting
                F.Record(c)[CombatRecord.Movement] = 0;
                F.Record(c)[CombatRecord.CastAllowed] = 0;
                return true;
            case 0x3C when Current is { } a && MissileOf(a) is { } w && w[0x2E] == 0x55: // tpov_006a:155f: that type hurts it whatever its plus
                return true;
            case 0x53: // tpov_006a:1d81, the stoning gaze at the creature it faces, not a pick of its own
                GtsfStoningGaze(c);
                return true;
            case 0x39: // tpov_0097:4485
                GtsfGrab(c, 0x8B, EffectTexts.CotabEngulfs, suffocates: true, Dice(1, 10) < 5, targetInPlay: true);
                return true;
            case 0x60: // tpov_0097:4f40
                Cells.Other = F.Record(c).Other;
                GtsfGrab(c, 0x90, EffectTexts.CotabHugs, suffocates: false, F.AttackRoll > 0x11, targetInPlay: false);
                return true;
            case 0x95: // tpov_0097:4e23
                GtsfGrab(c, 0x96, "Gtsf.0097.4e10", suffocates: false, Dice(1, 10) < 5, targetInPlay: true);
                return true;
            case 0x9B: // tpov_0097:45e2
                GtsfGrab(c, 0x9C, "Gtsf.0097.45d6", suffocates: false, Dice(1, 10) < 5 && c[InPlay] != 0, targetInPlay: true);
                return true;
            case 0x8B or 0x90 or 0x96 or 0x9C: // tpov_0097:4bae
                GtsfHold(c, node, removed, id);
                return true;
            case 0x8E when !removed: // tpov_006a:31c5
                GtsfRelease(c);
                return true;
            case 0x94: // tpov_006a:3394: fire hurts it more
                if ((F.DamageFlags & 1) != 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage + Dice(1, 6));
                return true;
            case 0x97 or 0x99: // tpov_006a:33ba, :348a: a weapon with this name word hurts it twice
                if (Current is { } a97 && MissileOf(a97) is { } w97 && GtsfNamed(w97, id == 0x97 ? (byte)0x90 : (byte)0xFA))
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return true;
            case 0x98: // tpov_006a:3410: armour with this name word on the one hit halves the damage
                Cells.Other = F.Record(c).Other;
                if (Cells.Other is { } o98 && Items is not null
                    && FightRules.Equipment(o98, Items)[FightRules.SlotBodyArmour] is { } armour && GtsfNamed(armour, 0x89))
                    F.PendingDamage >>= 1;
                return true;
            case 0x9A: // tpov_006a:34eb: the one hit is charmed
                Cells.Other = F.Record(c).Other;
                if (Cells.Other is { } o9a && FindEffect(o9a, 0x0B) is null && !SavingThrow(o9a, 4, 0))
                {
                    AddEffect(o9a, 0x0B, 0, (byte)(((sbyte)c[Hostile] << 7) + 3), true);
                    CotabLine(o9a, "Gtsf.006a.34e0", 10, true);
                    if (FindEffect(o9a, 0x0B) is { } charm)
                        CallHandler(0x0B, o9a, charm, false);
                    FightRules.EndActions(F.Record(o9a));
                }
                return true;
            case 0x9D: // tpov_006a:35e8: against creature type 3
                Cells.Other = F.Record(c).Other;
                if (Cells.Other is { } o9d && o9d[CreatureType] == 3)
                {
                    F.AttackRoll += 2;
                    F.PendingDamage = F.DamageCell(F.PendingDamage + 2);
                    F.DamageFlags = 9;
                }
                return true;
            case 0x9E: // tpov_006a:3658: the last of its side gives up below 20 hit points
                if (c[InPlay] != 0 && c.Hp < 20 && F.TeamCount[c[Hostile] & 1] < 2 && _attached is { } f9e)
                {
                    CotabLine(c, "Gtsf.006a.364d", 10, true);
                    f9e.OwnMoves?.PutOutOfPlay(f9e, c, CreatureStatus.Unconscious);
                    if (c[Hostile] == 1)
                        f9e.GtsfEnemyLeft();
                }
                return true;
            case 0x9F: // tpov_006a:36db: the one hit falls ill
                if (removed)
                    return true;
                Cells.Other = F.Record(c).Other;
                if (Cells.Other is { } o9f && !SavingThrow(o9f, 0, 0))
                {
                    CotabEffectMessage(o9f, "Gtsf.006a.36cf");
                    CallHandler(0x22, o9f, node, false);
                }
                return true;
            case 0xA0: // tpov_006a:3769: the hammer goes with it
                if (removed)
                    RemoveEffect(c, 0x17);
                return true;
            case 0xA1: // tpov_006a:379d
                if (c.Hp < c.HpMax)
                {
                    CotabLine(c, "Gtsf.006a.3791", 11, true);
                    c.Hp++;
                }
                return true;
            default:
                return false;
        }
    }

    /// <summary>A line of the program without a creature's name (<c>tpov_00fe:1bb1</c>).</summary>
    internal void GtsfPlainLine(EclCharacter c, string key, EffectEvent line = EffectEvent.PlainLine)
    {
        EffectText = key;
        try
        {
            Emit(c, line);
        }
        finally
        {
            EffectText = null;
        }
    }

    /// <summary><c>tpov_00d3:6792</c>: a scroll (base item class 11 to 13), whose power byte is a spell, not an effect.</summary>
    internal bool GtsfScroll(byte[] item) => Gtsf && Items is { } types && types[item[0x2E], 0] is >= 0x0B and <= 0x0D;

    /// <summary>One of an item's three name bytes (+0x2F to +0x31).</summary>
    private static bool GtsfNamed(byte[] item, byte word) => item[0x2F] == word || item[0x30] == word || item[0x31] == word;

    /// <summary>
    /// The four grabs: when <paramref name="when"/> held, the creature attacked is not held already (0x3A) and the attacker
    /// holds nobody the same way: the line with the victim's name, 0x3A on the victim (its slot as param, then the handler),
    /// for 0x39 suffocation 0x0D (2d4), and the hold on the attacker. Curse's <see cref="CotabGrab"/> asks for two hits
    /// (0x39) and has no test of the attacker's own hold.
    /// </summary>
    private void GtsfGrab(EclCharacter c, byte hold, string line, bool suffocates, bool when, bool targetInPlay)
    {
        if (!when || F.Record(c).Other is not { } o || (targetInPlay && o[InPlay] == 0) || FindEffect(o, 0x3A) is not null
            || (suffocates && FindEffect(o, 0x0D) is not null) || FindEffect(c, hold) is not null)
            return;
        GtsfNamedLine(c, line, o);
        byte slot = (byte)SlotOf(o);
        AddEffect(o, 0x3A, 0, slot, false);
        CallHandler(0x3A, o, null, false);
        if (suffocates)
            AddEffect(o, 0x0D, 0, Dice(2, 4), false);
        AddEffect(c, hold, 0, slot, true);
    }

    private void GtsfNamedLine(EclCharacter c, string line, EclCharacter o)
    {
        EffectSuffix = o.Name;
        try
        {
            CotabLine(c, line, 12, true);
        }
        finally
        {
            EffectSuffix = null;
        }
    }

    /// <summary><c>tpov_0097:4bae</c>, one routine for the four holds: two attacks on the victim (constrict 1d2, blood 1d4, swallow
    /// and hug 2d8), each with its line, then the turn is over; the victim freed when either is out of play.</summary>
    private void GtsfHold(EclCharacter c, byte[]? node, bool removed, byte id)
    {
        if (node is not { Length: > 4 } || SlotCreature(node[3]) is not { } o)
            return;
        Cells.Other = o;
        void Free()
        {
            RemoveEffect(o, 0x3A);
            if (id == 0x8B)
                RemoveEffect(o, 0x0D);
        }
        if (removed || c[InPlay] == 0 || o[InPlay] == 0)
        {
            Free();
            if (!removed)
            {
                node[4] = 0;
                RemoveEffect(c, id, node);
            }
            return;
        }
        (byte dice, byte sides, string line) = id switch
        {
            0x9C => ((byte)1, (byte)2, "Gtsf.0097.4b75"),
            0x96 => ((byte)1, (byte)4, "Gtsf.0097.4b81"),
            0x8B => ((byte)2, (byte)8, "Gtsf.0097.4b93"),
            _ => ((byte)2, (byte)8, "Gtsf.0097.4ba2"),
        };
        c[CreatureField.Attacks] = 2;
        c[CreatureField.Attacks + 1] = 0;
        c[CreatureField.Dice] = dice;
        c[CreatureField.Sides] = sides;
        GtsfNamedLine(c, line, o);
        MakeAttack(c, o, true);
        FightRules.EndActions(F.Record(c));
        if (o[InPlay] == 0)
        {
            RemoveEffect(c, id);
            Free();
        }
    }

    /// <summary><c>tpov_006a:1d81</c>: at the combat record's other creature, unless it cannot be seen (0x19, 0x47, or 0x45 with a gazer
    /// of type 0x13) or something stands in the line of 20 squares; then as Curse's (<see cref="CotabGazeAt"/>).</summary>
    private void GtsfStoningGaze(EclCharacter c)
    {
        var o = F.Record(c).Other;
        Cells.Other = o;
        if (o is null || FindEffect(o, 0x19) is not null || FindEffect(o, 0x47) is not null
            || (c[CreatureType] == 0x13 && FindEffect(o, 0x45) is not null))
            return;
        if (Map is { } m)
        {
            var (cx, cy) = m.Position(c);
            var (ox, oy) = m.Position(o);
            int distance = 0x14;
            if (!m.WalkLine(cx, cy, ref ox, ref oy, ref distance))
                return;
        }
        CotabGazeAt(c, o);
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse's effect handlers (table DS:6FC4, docs/re/cotab-spells.md section 10) new in Curse or not PoR's handler of the same
// number, read whole from tpov_0064 and matched under emulation (tools/scripts/cotab_handler_oracle.py,
// CotabHandlerTableTests). The calls out: tpov_00e3:010a RemoveEffect, :22e1 AddEffectWithMessage, :12f1 SavingThrow,
// :1fba NonWeaponDamage, :0014 the drop (InflictStatus), :0019 Nullify, :00c7 CallHandler, tpov_00ed:2708 the
// distance (IFightGeometry.Distance), tpov_00ed:218a + :186f the effect message, tpov_00ed:1788 the message line.
public sealed partial class EffectHandlers
{
    /// <summary>[Test seam] Handler 0x54 the program's way: HP + 8, a byte, no cap (the s108 fix off).</summary>
    internal bool CotabElectricityAsProgram { get; set; }

    /// <summary>The spell table (DS:37DC + 16·id; Curse's): Minor Globe reads a spell's level (+1).</summary>
    public SpellTable? SpellTable { get; set; }

    /// <summary><c>tpov_00ed:218a</c>(text, 1, creature) then <c>:186f</c>: the effect message with its frames, then
    /// the message area cleared (the front end's <see cref="EffectText"/> path).</summary>
    private void CotabEffectMessage(EclCharacter c, string key)
    {
        EffectText = key;
        try
        {
            Emit(c, EffectEvent.EffectGained);
        }
        finally
        {
            EffectText = null;
        }
    }

    /// <summary>
    /// PoD <c>tpov_00ec:2601</c>'s sound (bytes read s215): in a fight (DS:880C = 5), after the picture, flag ≠ 0 plays
    /// DS:3DF6 (effect 6), flag 0 DS:3DFC (effect 9) through root:5a00; PoD Amiga's h0:1a510 plays words 5 / 4 there
    /// (docs/re/sound.md section 12). Before s215 the engine played nothing here.
    /// </summary>
    internal void PodEffectMessageSound(byte flag)
    {
        if (!InCombat)
            return;
        if (flag != 0)
            _fight.Sound.PodEffect(6, 5);
        else
            _fight.Sound.PodEffect(Sound.PodSoundWords.Thrown, 4);
    }

    /// <summary>PoD <c>tpov_00ec:1b08</c>(creature, text, pause 1, row 10) from a spell routine: the message line, as
    /// Curse's <see cref="CotabLine"/>.</summary>
    internal void PodLine(EclCharacter c, string key) => CotabLine(c, key, 10, true);

    /// <summary><c>tpov_00ed:1788</c>(creature, text, row, pause): the message line (PoR's START 0x16EC).</summary>
    private void CotabLine(EclCharacter c, string key, int row, bool pause)
    {
        EffectText = key;
        EffectRow = row;
        EffectPause = pause;
        try
        {
            Emit(c, EffectEvent.HandlerLine);
        }
        finally
        {
            EffectText = null;
            EffectRow = 10;
            EffectPause = false;
        }
    }

    /// <summary>The handlers of this file; true when handled.</summary>
    private bool CotabTableHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 0x23: // tpov_0064:09d9 Confusion (class 21)
                CotabConfusion(c);
                return true;
            case 0x3F: // tpov_0064:13ca Minor Globe (classes 6 and 9): a spell of level below 4 does nothing
                if (Cells.Spell != 0 && CotabSpellLevel(Cells.Spell) < 4)
                    Nullify(0);
                return true;
            case 0x89: // tpov_0064:27e0 berserk (Confusion's 61–80)
                CotabBerserk(c, node, removed);
                return true;
            case 0x8F: // tpov_0064:2975 Fire Shield (class 5)
                CotabFireShield(c);
                return true;
            case 0x91: // tpov_0064:2a19 Dispel Evil (class 2, on the attacker)
                CotabDispelEvil(c);
                return true;
            case 0x0D: // tpov_0064:0379 (new): suffocating: param 0 → dies (status 6), else param − 1
                if (node is not { Length: > 3 })
                    Diag("(b) degenerate: handler 0x0D with a nil record reads 0000:0003; nothing done");
                else if (node[3] == 0)
                    CotabDies(c, 6, EffectTexts.CotabSuffocates);
                else
                    node[3]--;
                return true;
            case 0x12: // tpov_0064:044a (PoR 18 named a gnome list): the other creature's +0x14B bit 1 → attack + 1
                CotabOtherFlagAttack(c, 2);
                return true;
            case 0x1A: // tpov_0064:06fb (PoR 26: the dwarf list): +0x14B bit 2 → attack + 1
                CotabOtherFlagAttack(c, 4);
                return true;
            case 0x39: // tpov_008d:4032 (new; Core had run 0x3A's tpov_0064:129a): engulf
                CotabGrab(c, 0x8B, EffectTexts.CotabEngulfs, F.HitsMade[1] == 2, suffocates: true);
                return true;
            case 0x31: // tpov_0064:11c9 Prayer (PoR 49): the carrier's side (param bit 4) gets tpov_0064:0087 (save + 1,
                       // attack + 1; PoR's 35 routine, Curse's 0x23 is Confusion), the other side attack − 1, save − 1
                if (node is not { Length: > 3 })
                    Diag("(b) degenerate: handler 0x31 with a nil record reads 0000:0003; nothing done");
                else if (c[Hostile] == (node[3] & 0x10) >> 4)
                {
                    Cells.SaveRoll++;
                    F.AttackRoll++;
                }
                else
                {
                    F.AttackRoll--;
                    Cells.SaveRoll--;
                }
                return true;
            case 0x5F: // tpov_0064:1e06 (PoR 95): record byte 4 cleared; a creature in play falls dead (status 6)
                if (node is { Length: > 4 })
                    node[4] = 0;
                else
                    Diag("(b) degenerate: handler 0x5F with a nil record writes 0000:0004; that write skipped");
                if (c[InPlay] != 0)
                    InflictStatus(c, 6, EffectEvent.FallsDead); // text CS:1DFB
                return true;
            case 0x3C: // tpov_0064:12d8 (PoR's 123 routine): no weapon or plus 0 → no damage; plus below 3 → halved
            {
                var w = Current is { } a ? MissileOf(a) : null;
                if (w is null || w[0x32] == 0)
                    F.PendingDamage = 0;
                else if ((sbyte)w[0x32] < 3)
                    F.PendingDamage >>= 1;
                return true;
            }
            case 0x4A: // tpov_0064:170e (new): empty (enter and return)
                return true;
            case 0x4B: // tpov_0064:171a (new): against a creature of type 3: damage 3 × 1d12 + 4 + Strength bonus, attack + 2
                if (CotabOther(c) is { } o4b && o4b[CreatureType] == 3)
                {
                    sbyte bonus = StatRecalc.StrDamage(c);
                    F.PendingDamage = (byte)(Dice(1, 12) * 3 + 4 + bonus);
                    F.AttackRoll += 2;
                }
                return true;
            case 0x4C: // tpov_0064:1772 (PoR's 3 routine): against a creature of type 8: attack + 3, damage + 3
                if (CotabOther(c) is { } o4c && o4c[CreatureType] == 8)
                {
                    F.AttackRoll += 3;
                    F.PendingDamage = F.DamageCell(F.PendingDamage + 3);
                }
                return true;
            case 0x4D: // tpov_0064:17b3 (new): berserk
                CotabBerserkFight(c, removed);
                return true;
            case 0x51: // tpov_0064:197f (new): damage halved
                F.PendingDamage >>= 1;
                return true;
            case 0x52: // tpov_0064:1990 (new): fire or cold: a saving throw (type 4); saved against a spell with a save
                       // (+8) → nothing, else halved
                if ((F.DamageFlags & 3) != 0)
                {
                    bool saved = SavingThrow(c, 4, 0);
                    if (!saved || CotabSpellSave(Cells.Spell) == 0)
                        F.PendingDamage >>= 1;
                    else
                        F.PendingDamage = 0;
                }
                return true;
            case 0x54: // tpov_0064:19e1 (PoR's 86 routine): electricity: nothing of it and HP + 8 (a byte, no cap; the
                       // 1d8 it rolls is not used). Original bug, fixed (decided s108, original-bugs.md "Curse: the
                       // electricity heal"): HP + the 1d8, at most max HP; CotabElectricityAsProgram keeps the program's
                if ((F.DamageFlags & 4) != 0)
                {
                    Nullify(0);
                    byte heal = Dice(1, 8);
                    if (CotabElectricityAsProgram)
                        c.Hp = (byte)(c.Hp + 8);
                    else
                        c.Hp = Math.Min(c.Hp + heal, Math.Max(c.Hp, c.HpMax));
                }
                return true;
            case 0x55: // tpov_0064:1a14 (PoR's 96 routine): the attacker's weapon of base byte 7 = 1 → damage 1
                if (Current is { } a55 && MissileOf(a55) is { } w55 && Items is { } it55 && it55[w55[0x2E], 7] == 1)
                    F.PendingDamage = 1;
                return true;
            case 0x60: // tpov_008d:480c (PoR's 76 routine): hug, on an attack roll above 17
                CotabGrab(c, 0x90, EffectTexts.CotabHugs, F.AttackRoll > 0x11, suffocates: false);
                return true;
            case 0x67: // tpov_0064:205d (new): the other creature without 0x14, 0x36 and 0x3D: damage + 1d6
                if (CotabOther(c) is { } o67 && FindEffect(o67, 0x14) is null && FindEffect(o67, 0x36) is null &&
                    FindEffect(o67, 0x3D) is null)
                    F.PendingDamage = F.DamageCell(F.PendingDamage + Dice(1, 6));
                return true;
            case 0x7A: // tpov_0064:2523 (new): the other creature fails a saving throw (type 0) → paralysed (0x34)
                if (CotabOther(c) is { } o7a && !SavingThrow(o7a, 0, 0))
                {
                    AddEffect(o7a, 0x34, 0, 0xFF, false);
                    CotabLine(o7a, EffectTexts.CotabParalyzed, 10, true);
                }
                return true;
            case 0x7B: // tpov_0064:259d (PoR's 85 routine): 2d8 electricity (DS:6FAF = 10) to the other creature
            {
                F.DamageFlags = 10;
                var o7b = F.Record(c).Other;
                F.DamageDice = 2;
                byte d = Dice(2, 8);
                if (o7b is null)
                    Diag("(b) degenerate: handler 0x7B with no other creature reads 0000:xxxx; nothing done");
                else
                    NonWeaponDamage(o7b, d, 0, false);
                return true;
            }
            case 0x81: // tpov_0064:2623 (new): an effect being added or magic damage → nothing of it
                if (Cells.PendingEffect != 0 || (F.DamageFlags & 8) != 0)
                    Nullify(0);
                return true;
            case 0x82: // tpov_0064:2643 (new): the current character's ammunition of type 0x1C with +0x31 = 0x87 →
                       // gone (status 8; no message)
                if (Current is { } a82 && Items is { } it82 && FightRules.FindRangedAmmo(a82, it82, out var am) &&
                    am is not null && am[0x2E] == 0x1C && am[0x31] == 0x87)
                {
                    c[Status] = 8;
                    c[InPlay] = 0;
                    c.Hp = 0;
                    RemoveEffectsHp0(c);
                    Trigger(FightRules.TriggerHpZero, c, F);
                    if (c[InPlay] == 0)
                        LeaveMap?.Invoke(c);
                }
                return true;
            case 0x85: // tpov_0064:2750 (new): fear 0x8E, 0x1D and Feeblemind 0x44 do not take; nor damage of bit 0x40
                Nullify(0x8E);
                Nullify(0x1D);
                Nullify(0x44);
                if ((F.DamageFlags & 0x40) != 0)
                    Nullify(0);
                return true;
            case 0x86: // tpov_0064:277c (new): against a creature with +0x14B bit 3: damage + the signed byte +0x10D
                if (CotabOther(c) is { } o86 && (o86[CreatureField.CreatureTypeFlags] & 8) != 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage + (sbyte)c.Record[0x10D]);
                return true;
            case 0x87: // tpov_0064:27b5 (new): electricity → nothing of it
                if ((F.DamageFlags & 4) != 0)
                    Nullify(0);
                return true;
            case 0x8A: // tpov_0064:28d0 (PoR's 137 routine changed): Invisibility 0x19 (255 minutes, param 255, no
                       // removal call), whether removed or not
                AddEffect(c, 0x19, 0xFF, 0xFF, false);
                return true;
            case 0x8D: // tpov_0064:28ef (new): on removal +0x191 = (level +0x10C + old level +0x114 × second class
                       // active − 1) div 5 + 1, 16-bit. The program divides DX:AX unsigned after a sign extension: a
                       // sum below 0 (both levels 0) is a divide error, the game stops. Original bug, fixed: the
                       // signed quotient (0 for −1..−4), docs/re/original-bugs.md
                if (removed)
                {
                    short v = (short)((sbyte)c.Record[0x10C] + (short)((sbyte)c.Record[0x114] * EclMemory.CotabSecondClassActive(c)) - 1);
                    c.Record[0x191] = (byte)(v / 5 + 1);
                }
                return true;
            case 0x57: // tpov_008d:42f2 (new): up to four rays or casts at the other creature by its distance
                return CotabSpecial(id, c, node); // EffectHandlers.CotabSpecials.cs
            case 0x8B: // tpov_008d:45c6 (PoR's 75 routine changed): the engulf's hold, two 2d8 attacks
                CotabHoldAttack(c, node, removed, 0x8B, 2);
                return true;
            case 0x90: // tpov_008d:46fc (PoR's 74 routine changed): the hug's hold, one 2d8 attack
                CotabHoldAttack(c, node, removed, 0x90, 1);
                return true;
            case 0x93 when node is { Length: >= 0x3F }: // tpov_0064:26d3, an item's power (PoR's 128–139 routine)
            {
                byte e = node[0x3D];
                if (!removed)
                {
                    AddEffect(c, e, 0, 0xFF, true);
                    if (!InCombat)
                        CallHandler(e, c, null, false);
                }
                else
                    RemoveEffect(c, e);
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>DS:6FBD = the combat record's other creature (+0x0A), as the handlers read it; null: the program reads
    /// through a nil pointer (rule (b), degenerate); Core returns none and the caller does nothing.</summary>
    private EclCharacter? CotabOther(EclCharacter c)
    {
        Cells.Other = F.Record(c).Other;
        if (Cells.Other is null)
            Diag("(b) degenerate: a Curse handler with no other creature reads 0000:xxxx; none returned");
        return Cells.Other;
    }

    /// <summary><c>tpov_0064:044a</c> / <c>:06fb</c>: the other creature's +0x14B bit → attack + 1.</summary>
    private void CotabOtherFlagAttack(EclCharacter c, byte bit)
    {
        if (CotabOther(c) is { } o && (o[CreatureField.CreatureTypeFlags] & bit) != 0)
            F.AttackRoll++;
    }

    /// <summary>The save byte (+8) of a spell's entry (<c>tpov_0064:1990</c>, DS:37E4 + 16·id).</summary>
    private byte CotabSpellSave(int spell)
    {
        if (SpellTable is null)
        {
            Diag("(b) a host without that part (play wires it): handler 0x52 needs the spell table; skipped");
            return 0;
        }
        return SpellTable[spell].Save;
    }

    /// <summary><c>tpov_00e3:0014</c>(creature, status, text): the text (row 10, no pause), then the drop.</summary>
    private void CotabDies(EclCharacter c, byte status, string key)
    {
        CotabLine(c, key, 10, false);
        StatusAfterMessage(c, status);
    }

    /// <summary>
    /// Engulf <c>tpov_008d:4032</c> (0x39: both phase-1 attacks hit, DS:6FBA = 2) and hug <c>:480c</c> (0x60: an attack
    /// roll above 17): the other creature (+0x0A) in play, for 0x39 without 0x3A and 0x0D. The text with its name (row
    /// 12, pause); on it 0x3A (minutes 0, param its combat slot <c>tpov_0121:0caa</c>, no removal call) and 0x3A's
    /// handler with a nil record; for 0x39 suffocation 0x0D (param 2d4); on the carrier <paramref name="hold"/> (0x8B /
    /// 0x90; param the slot, removal call). 0x60 tests neither its being in play nor its effects.
    /// </summary>
    private void CotabGrab(EclCharacter c, byte hold, string key, bool when, bool suffocates)
    {
        if (!when)
            return;
        var o = F.Record(c).Other;
        if (suffocates)
        {
            if (o is null)
            {
                Diag("(b) degenerate: handler 0x39 with no other creature reads 0000:0196; nothing done");
                return;
            }
            if (o[InPlay] == 0 || FindEffect(o, 0x3A) is not null || FindEffect(o, 0x0D) is not null)
                return;
        }
        else
        {
            Cells.Other = o;
            if (o is null)
            {
                Diag("(b) degenerate: handler 0x60 with no other creature reads 0000:xxxx; nothing done");
                return;
            }
        }
        EffectSuffix = o.Name;
        try
        {
            CotabLine(c, key, 12, true);
        }
        finally
        {
            EffectSuffix = null;
        }
        byte slot = (byte)SlotOf(o);
        AddEffect(o, 0x3A, 0, slot, false);
        CallHandler(0x3A, o, null, false);
        if (suffocates)
            AddEffect(o, 0x0D, 0, Dice(2, 4), false);
        AddEffect(c, hold, 0, (byte)SlotOf(o), true);
    }

    /// <summary>
    /// <c>tpov_008d:45c6</c> (0x8B, engulf) and <c>:46fc</c> (0x90, hug): the victim is the creature of combat slot
    /// param (DS:6D4F + 4·param; DS:6FBD). Not removed, both in play: <paramref name="attacks"/> 2d8 attacks in phase 1
    /// (+0x19C, +0x19D = 0, dice +0x19E = 2, sides +0x1A0 = 8), the attack <c>tpov_008d:19db</c> without the defender
    /// turning, the actions end; a victim now out of play: the first record of this id leaves the carrier and the
    /// victim's 0x3A (and for 0x8B its suffocation 0x0D) leave. Otherwise the victim's 0x3A (and 0x0D) leave, and when
    /// not the removal call this record goes too (byte 4 cleared first). Dimension Door counts on the removal freeing
    /// the victim.
    /// </summary>
    private void CotabHoldAttack(EclCharacter c, byte[]? node, bool removed, byte id, byte attacks)
    {
        if (node is not { Length: > 4 })
        {
            Diag($"(b) degenerate: handler 0x{id:X2} with a nil record reads 0000:0003; nothing done");
            return;
        }
        var o = SlotCreature(node[3]);
        Cells.Other = o;
        if (o is null)
        {
            Diag($"(b) degenerate: handler 0x{id:X2}: no creature in slot {node[3]}; nothing done");
            return;
        }
        void Free()
        {
            RemoveEffect(o, 0x3A);
            if (id == 0x8B)
                RemoveEffect(o, 0x0D);
        }
        if (!removed && c[InPlay] != 0 && o[InPlay] != 0)
        {
            c[CreatureField.Attacks] = attacks;
            c[CreatureField.Attacks + 1] = 0;
            c[CreatureField.Dice] = 2;
            c[CreatureField.Sides] = 8;
            MakeAttack(c, o, true);
            FightRules.EndActions(F.Record(c));
            if (o[InPlay] == 0)
            {
                RemoveEffect(c, id);
                Free();
            }
            return;
        }
        Free();
        if (!removed)
        {
            node[4] = 0;
            RemoveEffect(c, id, node);
        }
    }

    /// <summary>A name the front end puts after <see cref="EffectText"/> (engulf and hug: the creature grabbed).</summary>
    public string? EffectSuffix { get; private set; }

    /// <summary>
    /// <c>tpov_0064:17b3</c> (0x4D), berserk in a fight. Not removed: AI +0x198 = 1, the NPC byte → 0xB3 (below 0x80 or
    /// 0xB3) or 0xB2; in a fight (DS:4FD3 = 5) the other creature = the second of the list around the creature
    /// (<see cref="CombatMap.SecondListed"/>), the record's cast allowed +1 = 0, hostile = that creature's XOR 1 and
    /// its text (CS:17A6) (row 10, pause). Removed: an NPC byte 0xB3 → 0, hostile 0.
    /// </summary>
    private void CotabBerserkFight(EclCharacter c, bool removed)
    {
        if (removed)
        {
            if (c[Npc] == 0xB3)
                c[Npc] = 0;
            c[Hostile] = 0;
            return;
        }
        c[CreatureField.AutoCombat] = 1;
        c[Npc] = c[Npc] < 0x80 || c[Npc] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        if (!InCombat)
            return;
        var rec = F.Record(c);
        rec.Other = null;
        if (Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): handler 0x4D needs the combat map (tpov_011c:08d8); skipped");
            return;
        }
        rec.Other = map.SecondListed(c);
        rec[CombatRecord.CastAllowed] = 0;
        if (rec.Other is { } o)
            c[Hostile] = (byte)(o[Hostile] ^ 1);
        CotabLine(c, EffectTexts.CotabGoesBerzerk, 10, true);
    }

    /// <summary>The level byte (+1) of a spell's entry, signed as the program compares it (<c>tpov_0064:13ca</c>).
    /// Ids past the table read other data in the program; here 0 (rule (b), a read past the table).</summary>
    private sbyte CotabSpellLevel(int spell)
    {
        if (SpellTable is null)
        {
            Diag("(b) a host without that part (play wires it): Minor Globe needs the spell table; skipped");
            return 0;
        }
        return (sbyte)SpellTable[spell].Level;
    }

    /// <summary>
    /// <c>tpov_0064:09d9</c>, Confusion, each turn its carrier has not cast (class 21): 1d100.
    /// 1–10: the first 0x23 leaves (<c>tpov_00e3:010a</c>, nil record); the combat record's turned byte +0x10 = 1, AI
    /// +0x198 = 1, an NPC byte below 0x80 → 0xB3, the other creature +0x0A = nil; Fear 0x8E for 10 minutes (param 0,
    /// removal call, a save negates, not saved) with its flee text (CS:09AB). 11–60: its text (CS:09B5) (effect message) and the actions
    /// end (<c>tpov_0064:0071</c>). 61–80: 0x89 for 1 minute with the hostile byte +0x197 as param (its text CS:09C1),
    /// then its handler with a nil record. 81–100: its text (CS:09CE). Last a saving throw (type 4, − 2): saved, the first
    /// 0x23 leaves.
    /// </summary>
    private void CotabConfusion(EclCharacter c)
    {
        byte r = Dice(1, 100);
        if (r is >= 1 and <= 10)
        {
            RemoveEffect(c, 0x23);
            var rec = F.Record(c);
            rec[CombatRecord.Turned] = 1;
            c[CreatureField.AutoCombat] = 1;
            if (c[Npc] < 0x80)
                c[Npc] = 0xB3;
            rec.Other = null;
            AddEffectWithMessage(c, 0x8E, 10, 0, true, 1, false, EffectEvent.EffectGained, EffectTexts.CotabRunsAway);
            if (Gtsf)
                GtsfRelease(c); // tpov_006a:0b48
        }
        else if (r is >= 11 and <= 60)
        {
            CotabEffectMessage(c, EffectTexts.CotabConfused);
            FightRules.EndActions(F.Record(c));
        }
        else if (r is >= 61 and <= 80)
        {
            AddEffectWithMessage(c, 0x89, 1, c[Hostile], true, 1, false, EffectEvent.EffectGained, EffectTexts.CotabBerserk);
            CallHandler(0x89, c, null, false);
        }
        else if (r is >= 81 and <= 100)
            CotabEffectMessage(c, EffectTexts.CotabEnraged);
        if (SavingThrow(c, 4, -2))
            RemoveEffect(c, 0x23);
    }

    /// <summary>
    /// <c>tpov_0064:27e0</c>, berserk. Not removed: AI +0x198 = 1; the NPC byte → 0xB3 when below 0x80 or 0xB3, else
    /// 0xB2; the other creature +0x0A = the second creature of the list <c>tpov_011c:08d8</c> around the carrier (range
    /// and cone 0xFF: the nearest, the carrier being first; DS:6EB4); the hostile byte +0x197 = that creature's XOR 1.
    /// Removed: an NPC byte 0xB3 → 0; the hostile byte = the record's param (the one it had).
    /// </summary>
    private void CotabBerserk(EclCharacter c, byte[]? node, bool removed)
    {
        if (removed)
        {
            if (c[Npc] == 0xB3)
                c[Npc] = 0;
            if (node is { Length: > 3 })
                c[Hostile] = node[3];
            else
                Diag("(b) degenerate: handler 0x89's removal with a nil record reads 0000:0003; nothing done");
            return;
        }
        c[CreatureField.AutoCombat] = 1;
        c[Npc] = c[Npc] < 0x80 || c[Npc] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        var rec = F.Record(c);
        rec.Other = null;
        if (Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): handler 0x89 needs the combat map (tpov_011c:08d8); skipped");
            return;
        }
        rec.Other = map.SecondListed(c);
        if (rec.Other is { } o)
            c[Hostile] = (byte)(o[Hostile] ^ 1);
        else
            Diag("(b) degenerate: handler 0x89: no creature in the list's second entry; nothing done");
    }

    /// <summary>
    /// <c>tpov_0064:2975</c>, Fire Shield, on its carrier hit (class 5): when the current character (the attacker)
    /// stands within 1 square of it (<c>tpov_00ed:2708</c>(current, carrier) &lt; 2), the attacker takes twice the
    /// damage pending (DS:6FAE × 2, a byte) as magic (DS:6FAF = 8): its text (CS:2969) (row 10, pause), then
    /// <c>tpov_00e3:1fba</c>(attacker, damage, no reduction, not saved); DS:6FAE and DS:6FAF are put back.
    /// </summary>
    private void CotabFireShield(EclCharacter c)
    {
        if (Current is not { } a)
            return;
        if (Geometry is null)
        {
            Diag("(b) a host without that part (play wires it): Fire Shield needs the distance (IFightGeometry); skipped");
            return;
        }
        if (Geometry.Distance(a, c) >= 2)
            return;
        int damage = F.PendingDamage;
        byte flags = F.DamageFlags;
        F.PendingDamage = F.DamageCell(damage << 1);
        F.DamageFlags = 8;
        CotabLine(a, EffectTexts.CotabZapped, 10, true);
        if (Cok)
            D4Damage(a, F.PendingDamage, false); // the same call, seen by the oracle tests
        else
            NonWeaponDamage(a, F.PendingDamage, 0, false);
        F.PendingDamage = damage;
        F.DamageFlags = flags;
    }

    /// <summary>
    /// <c>tpov_0064:2a19</c>, Dispel Evil, on its carrier's hit (class 2; the carrier is the attacker, DS:6520): DS:6FBD
    /// = the combat record's other creature (+0x0A, the one hit). When it has +0x14B bit 0 and fails a saving throw
    /// (type 4): its text (CS:29F8) and it is gone (<c>tpov_00e3:0014</c>, status 8); effects 4 and 0x91 leave the current
    /// character. Else its other text (CS:2A05) (row 10, pause).
    /// </summary>
    private void CotabDispelEvil(EclCharacter c)
    {
        var other = F.Record(c).Other;
        Cells.Other = other;
        if (other is null)
        {
            Diag("(b) degenerate: handler 0x91 with no other creature reads 0000:014B; nothing done");
            return;
        }
        if ((other[CreatureField.CreatureTypeFlags] & 1) != 0 && !SavingThrow(other, 4, 0))
        {
            CotabLine(other, EffectTexts.CotabDispelled, 10, false);
            StatusAfterMessage(other, 8);
            if (Current is { } cur)
            {
                RemoveEffect(cur, 4);
                RemoveEffect(cur, 0x91);
            }
            return;
        }
        CotabLine(other, EffectTexts.CotabResistsDispelEvil, 10, true);
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Secret of the Silver Blades v1.30: the effect handlers outside class 12 that touch only the DS cells, the creatures'
// records and their combat records (docs/re/sotsb-party.md section 6, read s156). Each is its tpov_00a4 routine read whole and
// matched under emulation (tools/scripts/sotsb_handler_oracle.py "more" cases, SotsbEffectHandlerTests). The cells are
// PoR's with DS:87D7 inserted after the rate: 87D2 save roll, 87D3 pending effect, 87D4 damage, 87D5 element mask, 87D6
// rate (attacks), 87D7 the movement in half squares (tpov_0151:25ea), 87D8 spell, 87D9
// damage dice, 87DB target blocked, 87DD several targets, 87DF attack roll, 87E0 / 87E1 hits in phase 1 / 2, 87E2
// morale, 87E3 the other creature, 87E7 save type, 87E8 the last save. Record bytes: 0x15D / 0x15E the creature-type
// flags (Curse's single byte 0x14B), 0x1A1 the combat record (+0x0A the creature attacked last).
public sealed partial class EffectHandlers
{
    /// <summary>SotSB DS:87D7: the movement in half squares, which <c>tpov_0151:25ea</c> computes (0x1B6 doubled) and
    /// the rate effects change (Haste <c>tpov_00a4:1002</c> doubles it, Slow <c>:1429</c> halves it; DS:87D6,
    /// <see cref="FightState.RateX2"/>, the attacks).</summary>
    public byte SotsbRate2 { get; set; }


    /// <summary>SotSB's spell table (DS:449D + 16·id, 16-byte entries; byte 1 the level), for handlers 0x39 and 0x3F.
    /// Null (a host that has not handed it the table; play does, ClientPlayer): those two read level 0 (rule (b)).</summary>
    public byte[]? SotsbSpellTable { get; set; }

    /// <summary>The ids <see cref="SotsbMoreHandler"/> ports.</summary>
    internal static readonly byte[] SotsbMoreHandlers =
    [
        0x01, 0x02, 0x04, 0x06, 0x07, 0x12, 0x19, 0x1A, 0x1B, 0x1D, 0x1F, 0x25, 0x2A, 0x2F, 0x30, 0x33, 0x34, 0x35, 0x39,
        0x3C, 0x3F, 0x45, 0x47, 0x49, 0x4A, 0x59, 0x5A, 0x5C, 0x5D, 0x5F, 0x60, 0x62, 0x63, 0x67, 0x6A,
        0x0B, 0x15, 0x27,
    ];

    /// <summary>SotSB DS:7D44: an age changed (Haste <c>tpov_00a4:1002</c> and the clock's year carry
    /// <c>tpov_010c:0240</c> set it): the fight's end <c>tpov_0089:011d</c> then runs <c>tpov_0089:0387</c> and clears
    /// it (<c>:0738</c>; start-up and the new game clear it too); <c>:0387</c> is <see cref="SotsbAging"/>. A program
    /// global: the fight's engine shares the game's cell (<see cref="SotsbAgeChanged"/>, set by
    /// <see cref="FightKit.Create"/> from <see cref="EclMemory.SotsbAgeChanged"/>), so a year carried before the fight
    /// counts at its end.</summary>
    public byte SotsbCell7D44
    {
        get => SotsbAgeChanged.Value;
        set => SotsbAgeChanged.Value = value;
    }

    /// <summary>The cell behind <see cref="SotsbCell7D44"/> (a fresh one unless the game's is handed in).</summary>
    public System.Runtime.CompilerServices.StrongBox<byte> SotsbAgeChanged { get; set; } = new();

    /// <summary>SotSB's handlers of this file; true when <paramref name="id"/> is one of them. All but the combat-record
    /// clear test "removed" first and do nothing for a removal.</summary>
    private bool SotsbMoreHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 0x1B or 0x1F or 0x33 or 0x34 or 0x35 or 0x6A:
                // tpov_00a4:0274 / :3619 → tpov_0151:2dec: the carrier's combat record +3 (initiative), +0 (spell being
                // cast), +7 (guarding), +6 (movement) := 0; removed or not
            {
                var r = F.Record(c);
                r[CombatRecord.Initiative] = 0;
                r[CombatRecord.SpellCast] = 0;
                r[7] = 0;
                r[6] = 0;
                return true;
            }
        }
        if (!SotsbMoreHandlers.Contains(id))
            return false;
        if (id == 0x0B) // tpov_00a4:04b8 Charm: PoR's 11 (0xF05B), its removal also clearing the auto byte
        {
            SotsbCharm(c, node, removed);
            return true;
        }
        if (removed)
            return true;
        switch (id)
        {
            case 0x01: // tpov_00a4:02a9 (PoR's 1, Bless): morale + 5, attack + 1
                F.Morale = (byte)(F.Morale + 5);
                F.AttackRoll++;
                return true;
            case 0x02: // tpov_00a4:02c1 (PoR's 2, Curse): morale − 5, not below 0; attack − 1
                F.Morale = F.Morale < 5 ? (byte)0 : (byte)(F.Morale - 5);
                F.AttackRoll--;
                return true;
            case 0x04: // tpov_00a4:0394: the current character's type flags bit 0 → attack − 7
                if (Current is { } a04 && (a04[SotsbTypeFlags] & 1) != 0)
                    F.AttackRoll -= 7;
                return true;
            case 0x06: // tpov_00a4:03b7: element bit 2 → nothing of it (tpov_00a4:007f(0))
                if ((F.DamageFlags & 4) != 0)
                    Nullify(0);
                return true;
            case 0x07: // tpov_00a4:03d6: the other creature's +0x15E bit 2 → attack + 1
                if (SotsbOther(c) is { } o07 && (o07[SotsbTypeFlags2] & 4) != 0)
                    F.AttackRoll++;
                return true;
            case 0x12: // tpov_00a4:069e: 1d100 below 31 → effects 0x0B and 0x35 do not take
                if (Dice(1, 100) < 0x1F)
                {
                    Nullify(0x0B);
                    Nullify(0x35);
                }
                return true;
            case 0x19: // tpov_00a4:0a03: the current character without effect 0x18 → target blocked, attack − 4
                if (Current is { } a19 && FindEffect(a19, 0x18) is null)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll -= 4;
                }
                return true;
            case 0x1A: // tpov_00a4:0a38: the other creature's type flags bit 7 → attack + 1
                if (SotsbOther(c) is { } o1a && (o1a[SotsbTypeFlags] & 0x80) != 0)
                    F.AttackRoll++;
                return true;
            case 0x1D: // tpov_00a4:0b5d: damage − damage div 4
                F.PendingDamage = F.DamageCell(F.PendingDamage - F.PendingDamage / 4);
                return true;
            case 0x25: // tpov_00a4:0fd2: the carrier's initiative (combat record +3) 0 → target blocked, attack 0xFF
                if (F.Record(c)[CombatRecord.Initiative] == 0)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll = -1;
                }
                return true;
            case 0x15: // tpov_00a4:06f5 Silence (PoR's 21): the message while item use is allowed (combat record +2),
                       // then item use and casting (+1) not allowed
            {
                var r = F.Record(c);
                if (r[CombatRecord.ItemUseAllowed] != 0)
                    Emit(c, EffectEvent.Silenced); // tpov_0151:173f(1, 10, name + DS:2545, c)
                r[CombatRecord.ItemUseAllowed] = 0;
                r[CombatRecord.CastAllowed] = 0;
                return true;
            }
            case 0x27: // tpov_00a4:1002 Haste (PoR's 39): the first time (param bit 4 clear) param + 0x10, the message,
                       // the age word 0x6E + 1 and DS:7D44 := 1; both rate bytes doubled
                if (node is not { Length: > 3 })
                    Diag("(b) degenerate: SotSB handler 0x27 with a nil record reads 0000:0003; nothing done");
                else if ((node[3] & 0x10) == 0)
                {
                    node[3] = (byte)(node[3] + 0x10);
                    Emit(c, EffectEvent.Ages); // tpov_0151:173f(1, 10, CS text, c)
                    c.SetWord(CreatureField.Age, (ushort)(c.Word(CreatureField.Age) + 1));
                    SotsbCell7D44 = 1;
                }
                SotsbRate2 <<= 1;
                F.RateX2 <<= 1;
                return true;
            case 0x2A: // tpov_00a4:1429 (Slow): both rate bytes halved
                SotsbRate2 >>= 1;
                F.RateX2 >>= 1;
                return true;
            case 0x2F: // tpov_00a4:159e: the current character's type flags bit 2 → attack − 4
                if (Current is { } a2f && (a2f[SotsbTypeFlags] & 4) != 0)
                    F.AttackRoll -= 4;
                return true;
            case 0x30: // tpov_00a4:15c3: bit 5
                if (Current is { } a30 && (a30[SotsbTypeFlags] & 0x20) != 0)
                    F.AttackRoll -= 4;
                return true;
            case 0x39: // tpov_00a4:1708: a spell of level below 5 does nothing
                if (Cells.Spell != 0 && SotsbSpellLevel(Cells.Spell) < 5)
                    Nullify(0);
                return true;
            case 0x3F: // tpov_00a4:1a2c (Curse's Minor Globe): below 4
                if (Cells.Spell != 0 && SotsbSpellLevel(Cells.Spell) < 4)
                    Nullify(0);
                return true;
            case 0x3C: // tpov_00a4:1930: the current character's missile or weapon (tpov_00a4:1381); none or plus below
                       // 3 → no damage (Curse's 0x3C halves below 3)
            {
                var w = Current is { } a ? MissileOf(a) : null;
                if (w is null || (sbyte)w[CombatRules.ItemPlus] < 3)
                    F.PendingDamage = 0;
                return true;
            }
            case 0x45: // tpov_00a4:2284: the carrier's type flags & 0x45 and no effect 0x18 → target blocked, attack − 4
                if ((c[SotsbTypeFlags] & 0x45) != 0 && FindEffect(c, 0x18) is null)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll -= 4;
                }
                return true;
            case 0x47: // tpov_00a4:240f: AC and rear AC − 2
                c[CreatureField.Ac] = (byte)(c[CreatureField.Ac] - 2);
                c[CreatureField.AcRear] = (byte)(c[CreatureField.AcRear] - 2);
                return true;
            case 0x4A: // tpov_00a4:2465: AC and rear AC + 2
                c[CreatureField.Ac] = (byte)(c[CreatureField.Ac] + 2);
                c[CreatureField.AcRear] = (byte)(c[CreatureField.AcRear] + 2);
                return true;
            case 0x49: // tpov_00a4:2444: element bit 5 → nothing of it
                if ((F.DamageFlags & 0x20) != 0)
                    Nullify(0);
                return true;
            case 0x59: // tpov_00a4:2b94: the round counter DS:8DC7 and the attack roll both 0 → param's high nibble cleared; else the first
                       // time (param bit 4 clear) attack 0xFF and param bit 4 set
                if (node is not { Length: > 3 })
                    Diag("(b) degenerate: SotSB handler 0x59 with a nil record reads 0000:0003; nothing done");
                else if (F.RoundCounter == 0 && F.AttackRoll == 0) // DS:8DC7, the round counter
                    node[3] &= 0x0F;
                else if ((node[3] & 0x10) == 0)
                {
                    F.AttackRoll = -1;
                    node[3] |= 0x10;
                }
                return true;
            case 0x5A: // tpov_00a4:2be7: the current character's missile or weapon with ITEMS byte 7 bit 7 (a blunt weapon) → no damage
                if (Current is { } a5a && MissileOf(a5a) is { } w5a && Items is { } it5a &&
                    (it5a[w5a[0x2E], 7] & 0x80) != 0)
                    F.PendingDamage = 0;
                return true;
            case 0x5C: // tpov_00a4:2eb6: effect 0x6F does not take
                Nullify(0x6F);
                return true;
            case 0x5D: // tpov_00a4:2ece: element bit 0 → nothing of it
                if ((F.DamageFlags & 1) != 0)
                    Nullify(0);
                return true;
            case 0x5F: // tpov_00a4:2f77: 1d100 below 91 → effects 0x0B and 0x35 do not take
                if (Dice(1, 100) < 0x5B)
                {
                    Nullify(0x0B);
                    Nullify(0x35);
                }
                return true;
            case 0x60: // tpov_00a4:2fa5: effects 0x0B and 0x35 do not take
                Nullify(0x0B);
                Nullify(0x35);
                return true;
            case 0x62: // tpov_00a4:3045: element bit 1 → nothing of it
                if ((F.DamageFlags & 2) != 0)
                    Nullify(0);
                return true;
            case 0x63: // tpov_00a4:3066: effects 0x37 and 0x34 do not take; save type 0 → save roll 100
                Nullify(0x37);
                Nullify(0x34);
                if (Cells.SaveType == 0)
                    Cells.SaveRoll = 100;
                return true;
            case 0x67: // tpov_00a4:3553: no missile or weapon, or one of plus 0, and the current character of race 1..6
                       // or highest level below 4 (signed bytes) → no damage
            {
                var a = Current;
                var w = a is null ? null : MissileOf(a);
                if (a is not null && (w is null || w[CombatRules.ItemPlus] == 0) &&
                    ((sbyte)a[CreatureField.Race] is > 0 and < 7 || (sbyte)a[CreatureField.LevelHighest] < 4))
                    F.PendingDamage = 0;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// <c>tpov_00a4:04b8</c>, Charm (PoR's 0xF05B with SotSB's offsets). Not removed: the first time (param bit 5
    /// clear) param + 0x20 + side × 0x40, side := param bit 7, auto 0x1A9 := 1, a member below 0x80 at 0xFF becomes
    /// 0xB3, the combat record's other creature cleared, the teams counted (<c>tpov_0151:2b1c</c>); morale 100 either
    /// way. Removed: side := param bit 6, and a creature at 0xB3 gets 0xFF and the auto byte 0 (PoR leaves auto set).
    /// </summary>
    private void SotsbCharm(EclCharacter c, byte[]? node, bool removed)
    {
        if (node is not { Length: > 3 })
        {
            Diag("(b) degenerate: SotSB handler 0x0B with a nil record reads 0000:0003; nothing done");
            return;
        }
        if (removed)
        {
            c[CreatureField.Hostile] = (byte)((node[3] & 0x40) >> 6);
            if (c[CreatureField.Npc] == AnimatedMember)
            {
                c[CreatureField.Npc] = 0;
                c[CreatureField.AutoCombat] = 0;
            }
            return;
        }
        if ((node[3] & 0x20) == 0)
        {
            node[3] = (byte)(node[3] + 0x20 + (c[CreatureField.Hostile] << 6));
            c[CreatureField.Hostile] = (byte)(node[3] >> 7);
            c[CreatureField.AutoCombat] = 1;
            if (c[CreatureField.Npc] < 0x80)
                c[CreatureField.Npc] = AnimatedMember;
            F.Record(c).Other = null;
            SotsbCalls.Teams(); // tpov_0151:2b1c
        }
        F.Morale = 100;
    }

    /// <summary>SotSB record 0x15D: the creature-type flags (Curse's 0x14B, <see cref="CreatureField.CreatureTypeFlags"/>).</summary>
    internal const int SotsbTypeFlags = 0x15D;
    /// <summary>SotSB record 0x15E: a second flag byte (bit 2: handler 0x07; bit 3: the cloud squares, see
    /// <see cref="SotsbTerrainFlags"/>).</summary>
    internal const int SotsbTypeFlags2 = 0x15E;

    /// <summary>The carrier's combat record +0x0A (the creature it attacked last) into DS:87E3, as the handlers load it.</summary>
    private EclCharacter? SotsbOther(EclCharacter c)
    {
        Cells.Other = F.Record(c).Other;
        if (Cells.Other is null)
            Diag("(b) degenerate: SotSB handler: no other creature (the program reads through a nil pointer); none returned");
        return Cells.Other;
    }

    /// <summary>SotSB DS:8D99: a spell cast from an item (the item use <c>tpov_0100:27b6</c> sets and clears it): then
    /// <see cref="SotsbCastingLevel"/> answers 6 for every spell class but 4.</summary>
    public byte SotsbCell8D99 { get; set; }

    /// <summary>
    /// <c>tpov_0145:01e1(creature)</c>, the magic resistance classes 6 and 9 run first: with record 0x1A5 (signed) not
    /// 0, an effect pending (DS:87D3) and no damage or element bit 3: 1d100 (after the casting level) at most
    /// 0x1A5 + (11 − <see cref="SotsbCastingLevel"/>(DS:87D8)) × 5, a byte sum compared unsigned, → damage 0 and,
    /// unless the effect is 0x5B or 0x52, the effect 0.
    /// </summary>
    private void SotsbMagicResistance(EclCharacter c)
    {
        sbyte mr = (sbyte)c.Record[0x1A5];
        if (mr == 0 || Cells.PendingEffect == 0 || !(F.PendingDamage == 0 || (F.DamageFlags & 8) != 0))
            return;
        if (SotsbCastingLevel(Cells.Spell) is not { } level)
            return;
        byte roll = Dice(1, 100);
        if (roll > (byte)(mr + (11 - level) * 5))
            return;
        F.PendingDamage = 0;
        if (Cells.PendingEffect is not (0x5B or 0x52))
            Cells.PendingEffect = 0;
    }

    /// <summary>
    /// <c>tpov_0151:2e86(spell)</c>: the current character's casting level for the spell's class byte (DS:449D +
    /// 16·spell; signed bytes, f = <see cref="EclMemory.SotsbSecondClassActive"/>): 6 when levels 0x111 and 0x116 are 0
    /// and 0x115 &lt; 8; else class 0 the larger of 0x111 + 0x118·f and 0x114 + 0x11B·f, 1 0x115 + 0x11C·f − 7 (below 1:
    /// 0), 3 the larger of 0x116 + 0x11D·f and 0x115 + 0x11C·f − 8, 4 12. Then DS:8D99 set and class not 4 → 6.
    /// Another class byte (only spells past 0x75 have one) leaves the result unset (rule (b) stack residue): null.
    /// </summary>
    internal sbyte? SotsbCastingLevel(byte spell)
    {
        var a = Current;
        if (a is null)
        {
            Diag("(b) degenerate: SotSB casting level with no current character (DS:7D38 nil); nothing done");
            return null;
        }
        var r = a.Record;
        byte cls = SotsbSpellTable is { } t && 16 * spell < t.Length ? t[16 * spell] : (byte)0;
        sbyte? level;
        if (r[0x111] == 0 && r[0x116] == 0 && (sbyte)r[0x115] < 8)
            level = 6;
        else
        {
            int f = EclMemory.SotsbSecondClassActive(a);
            sbyte L(int now, int old) => (sbyte)(r[now] + r[old] * f);
            switch (cls)
            {
                case 0:
                    level = Math.Max(L(0x111, 0x118), L(0x114, 0x11B));
                    break;
                case 1:
                {
                    sbyte v = (sbyte)(L(0x115, 0x11C) - 7);
                    level = v < 1 ? (sbyte)0 : v;
                    break;
                }
                case 3:
                    level = Math.Max(L(0x116, 0x11D), (sbyte)(L(0x115, 0x11C) - 8));
                    break;
                case 4:
                    level = 12;
                    break;
                default:
                    level = null;
                    break;
            }
        }
        if (SotsbCell8D99 != 0 && cls != 4)
            level = 6;
        if (level is null)
            Diag($"(b) stack residue: SotSB casting level of spell {spell} (class byte {cls}) is stack residue; null returned (no id 1..117 has such a class byte)");
        return level;
    }

    /// <summary>The spell's level (DS:449E + 16·spell, a signed byte), 0 without the table.</summary>
    private sbyte SotsbSpellLevel(byte spell) =>
        SotsbSpellTable is { } t && 16 * spell + 1 < t.Length ? (sbyte)t[16 * spell + 1] : (sbyte)0;
}

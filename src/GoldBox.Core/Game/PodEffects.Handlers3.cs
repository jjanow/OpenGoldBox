using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:1536..1c1f (docs/re/pod-effects.md section 2), matched under emulation like
// PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    /// <summary>PoD DS:94DD + 16·type: the item-type table (byte 0 read by handlers 0x42 and 0x43, a missile class
    /// the byte the program reads). Null: read 0.</summary>
    public byte[]? ItemTable { get; set; }

    private byte ItemTypeByte(int type) => ItemTable is { } t && type * 16 < t.Length ? t[type * 16] : (byte)0;

    private bool Run3(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "15aa": // PoD tpov_007c:15aa (0x3C), removed or not: tpov_007c:1536(3)
                MagicWeapon1536(3);
                return true;
            case "15b8": // PoD tpov_007c:15b8 (0x3D)
                if (!removed && (ElementMask & 1) != 0)
                {
                    byte n = Cell(0xA7D6);
                    for (int i = 1; n != 0; i++)
                    {
                        Damage = (short)(Damage - 2);
                        if (Damage < n)
                            Damage = n;
                        if (i == n)
                            break;
                    }
                    SaveRoll += 4;
                    if ((ElementMask & 8) == 0)
                        Nullify(0);
                }
                return true;
            case "161f": // PoD tpov_007c:161f (0x3E): effect 0x3E for 60 added → heal 1d1, its message when it healed
                if (!removed && AddUnlocked(0x3C, node[3], 0x3E, c) && Calls.Heal(c, 1, 1))
                    Calls.HealedMessage(c);
                return true;
            case "1672": // PoD tpov_007c:1672 (0x3F): a spell whose DS:651B + 16·spell byte is below 4 does nothing
                if (!removed && Spell != 0 && SpellByte2(Spell) < 4)
                    Nullify(0);
                return true;
            case "1760": // PoD tpov_007c:1760 (0x40): tpov_007c:16ab(0)
                if (!removed)
                    Poison16AB(c, 0);
                return true;
            case "178e": // PoD tpov_007c:178e (0x41): the other creature fails a saving throw (type 1) → its combat line
                if (!removed && TakeOther(c) is { } o41 && !Calls.Save(o41, 1, 0))
                    Calls.CombatLine(o41, 7, T("tpov_007c:177b"));
                return true;
            case "17f2": // PoD tpov_007c:17f2 (0x42), removed or not: the current character's missile of type-table byte below 2 → damage halved
                if (Missile0F85(Current!) is { } m42 && ItemTypeByte(m42[0x2E]) < 2)
                    Damage = (short)(Damage / 2);
                return true;
            case "1841": // PoD tpov_007c:1841 (0x43), removed or not: type-table byte above 0x7F → damage halved
                if (Missile0F85(Current!) is { } m43 && ItemTypeByte(m43[0x2E]) > 0x7F)
                    Damage = (short)(Damage / 2);
                return true;
            case "18ad": // PoD tpov_007c:18ad (0x44, Feeblemind)
                if (!removed)
                    Feeblemind18AD(c);
                return true;
            case "19aa": // PoD tpov_007c:19aa (0x45): carrier type flags 0x45 without effect 0x18 → attack − 4
                if (!removed && (c.Pools[0x1A4] & 0x45) != 0 && Calls.FindEffect(c, 0x18) is null)
                    AttackRoll -= 4;
                return true;
            case "1b4e": // PoD tpov_007c:1b4e (0x47): AC and rear AC − 2
                if (!removed)
                {
                    c.Pools[0x1F2] -= 2;
                    c.Pools[0x1F3] -= 2;
                }
                return true;
            case "1b81": // PoD tpov_007c:1b81 (0x49): element bit 5 → nothing of it
                if (!removed && (ElementMask & 0x20) != 0)
                    Nullify(0);
                return true;
            case "1ba0": // PoD tpov_007c:1ba0 (0x4A): doubles a local word only (no effect; the routine's dead code)
                return true;
            case "1bba": // PoD tpov_007c:1bba (0x4B): the other creature's 0x1A5 bit 0 → damage = Strength bonus + 6d6 (tpov_00e2:13bf), attack + 1
                if (!removed && TakeOther(c) is { } o4b && (o4b.Pools[0x1A5] & 1) != 0)
                {
                    int bonus = (sbyte)Calls.StrengthBonus(c);
                    int roll = Calls.Dice2(6, 6);
                    Damage = (short)(roll + bonus);
                    AttackRoll++;
                }
                return true;
            case "1c1f": // PoD tpov_007c:1c1f (0x4C): effect 0x22 does not take
                if (!removed)
                    Nullify(0x22);
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:1536(level), the magic-weapon test: the current character's missile (tpov_007c:0f85) with a
    /// bonus (+0x32, signed) below the level does no damage; without one, a monk-like class byte 6 (+0xAD) at a level
    /// (+0x138) of at least (level − 1)·2 + 5 still hits, anyone else does no damage.</summary>
    private void MagicWeapon1536(byte level) // hers 0x4EBC5
    {
        if (Missile0F85(Current!) is { } w)
        {
            if ((UnsignedPlus ? w[0x32] : (sbyte)w[0x32]) < level)
                Damage = 0;
        }
        else if (Current!.Pools.IsCreature)
        {
            if ((byte)((level - 1) * 2 + 5) > Current.Pools[0x138])
                Damage = 0;
        }
        else
            Damage = 0;
    }

    /// <summary>PoD tpov_007c:16ab(creature, modifier), the poison bite: the other creature (combat record +9, put in
    /// DS:A7E2) rolls a saving throw (type 0, the modifier); effect 0x37 is added to it with the result and its message,
    /// the delay, and when it has effect 0x37 its combat line.</summary>
    private void Poison16AB(EclCharacter c, byte modifier)
    {
        var o = TakeOther(c)!;
        byte saved = (byte)(Calls.Save(o, 0, modifier) ? 1 : 0);
        Calls.AddEffectText(o, 0x37, 0, 0xFF, 0, 1, saved, T("ds:4025+ds:488b"));
        Calls.Delay();
        if (Calls.FindEffect(o, 0x37) is not null)
            Calls.CombatLine(o, 6, T("tpov_007c:16a1"));
    }

    /// <summary>PoD tpov_007c:18ad (0x44, Feeblemind): Intelligence and Wisdom (0x13, 0x15) := 3 with the message; in a
    /// fight the spell being cast is dropped (combat record +1 := 0; a spell in +0 is forgotten with its message); every
    /// known-spell byte 0x1F..0xAA above 0x7F := 0.</summary>
    private void Feeblemind18AD(EclCharacter c)
    {
        c.Pools[0x13] = 3;
        c.Pools[0x15] = 3;
        Calls.Message(c, T("tpov_007c:1890"), 10, 1);
        if (InFight)
        {
            var r = Combat(c);
            r[1] = 0;
            if (r[0] > 0)
            {
                Calls.Message(c, T("tpov_007c:18a0"), 0x0C, 1);
                Calls.ForgetSpell(c, r[0]);
                r[0] = 0;
            }
        }
        for (int i = 1; i <= 0x8C; i++)
            if (c.Pools[0x1E + i] > 0x7F)
                c.Pools[0x1E + i] = 0;
    }
}

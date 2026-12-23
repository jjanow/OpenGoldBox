using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:1c42..2209 (docs/re/pod-effects.md section 2), matched under emulation like
// PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    /// <summary>PoD DS:AE8D, the fight's round counter (the host feeds <see cref="FightState.RoundCounter"/>): handler 0x59
    /// keeps its param's high bits only while it or the attack roll is set.</summary>
    public byte CellAE8D { get; set; }

    /// <summary>PoD DS:A6E8: an index into the combatant list DS:A583 (<see cref="Combatant"/>); handler 0x4D's new target.</summary>
    public byte CellA6E8 { get; set; }

    /// <summary>PoD DS:A583 + 4·i: the fight's combatant list (far pointers). The host's; the default has none.</summary>
    public Func<int, EclCharacter?> Combatant { get; set; } = _ => null;

    /// <summary>PoD DS:9CF2: the party list (linked by record +0x1E3), in order. The host's; the default is empty.</summary>
    public Func<IEnumerable<EclCharacter>> Party { get; set; } = () => [];

    private bool Run4(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "1c42": // PoD tpov_007c:1c42 (0x4D, berserk / turned against its side)
                Turned1C42(c, removed);
                return true;
            case "1da3": // PoD tpov_007c:1da3 (0x4E): save + 1
                if (!removed)
                    SaveRoll++;
                return true;
            case "1db6": // PoD tpov_007c:1db6 (0x4F), removed or not
                Absorb1DB6(c);
                return true;
            case "1ec3": // PoD tpov_007c:1ec3 (0x50), removed or not: a missile of bonus below 3 → damage halved
                if (Missile0F85(Current!) is { } m50 && (sbyte)m50[0x32] < 3)
                    Damage = (short)(Damage / 2);
                return true;
            case "1f06": // PoD tpov_007c:1f06 (0x51), removed or not: a missile of bonus below 4 → damage halved
                if (Missile0F85(Current!) is { } m51 && (sbyte)m51[0x32] < 4)
                    Damage = (short)(Damage / 2);
                return true;
            case "1f52": // PoD tpov_007c:1f52 (0x52), removed or not: a missile of item type 0x4A → the combat line
                if (Missile0F85(Current!) is { } m52 && m52[0x2E] == 0x4A)
                    Calls.CombatLine(c, 6, T("tpov_007c:1f49"));
                return true;
            case "1fa3": // PoD tpov_007c:1fa3 (0x56): tpov_007c:16ab(−2)
                if (!removed)
                    Poison16AB(c, 0xFE);
                return true;
            case "1fbe": // PoD tpov_007c:1fbe (0x58): the other creature within 1 → tpov_007c:0014
                if (!removed && Calls.Distance(c, Combat(c).Target!) < 2)
                    Paralyse0014(c);
                return true;
            case "2003": // PoD tpov_007c:2003 (0x59)
                if (!removed)
                {
                    if (CellAE8D == 0 && AttackRoll == 0)
                        node[3] &= 0x0F;
                    else if ((node[3] & 0x10) == 0)
                    {
                        AttackRoll = 0xFF;
                        node[3] |= 0x10;
                    }
                }
                return true;
            case "2054": // PoD tpov_007c:2054 (0x5C): effect 0x6F does not take
                if (!removed)
                    Nullify(0x6F);
                return true;
            case "206a": // PoD tpov_007c:206a (0x5D), removed or not: element bit 0 → nothing of it
                NullifyElement(1);
                return true;
            case "2078": // PoD tpov_007c:2078 (0x5E): save types 0, 2, 4 → the Constitution bonus
                if (!removed && SaveType is 4 or 2 or 0)
                    SaveRoll += ConBonus(c.Pools[0x19]);
                return true;
            case "2100": // PoD tpov_007c:2100 (0x5F): 1d100 below 91 → effects 0x0B and 0x35 do not take
                if (!removed && Calls.Dice(1, 100) < 0x5B)
                {
                    Nullify(0x0B);
                    Nullify(0x35);
                }
                return true;
            case "212c": // PoD tpov_007c:212c (0x61): save types 2, 4 → the Constitution bonus
                if (!removed && SaveType is 4 or 2)
                    SaveRoll += ConBonus(c.Pools[0x19]);
                return true;
            case "21ad": // PoD tpov_007c:21ad (0x62): element bit 1 → nothing of it
                if (!removed && (ElementMask & 2) != 0)
                    Nullify(0);
                return true;
            case "21cc": // PoD tpov_007c:21cc (0x63), removed or not: 1d4 = 1 → 0x1F5 := 8, else 4
                c.Pools[0x1F5] = Calls.Dice(1, 4) == 1 ? (byte)8 : (byte)4;
                return true;
            case "2209": // PoD tpov_007c:2209 (0x64), removed or not
                Fear2209(c);
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:2078 / :212c's Constitution bands: 4..6 → 1, 7..10 → 2, 11..13 → 3, 14..17 → 4,
    /// 18..20 → 5. Outside them the program adds an uninitialised stack byte (residue; rule (b): 0 here).</summary>
    internal static byte ConBonus(byte con) => con switch
    {
        >= 4 and <= 6 => 1,
        >= 7 and <= 10 => 2,
        >= 11 and <= 13 => 3,
        >= 14 and <= 17 => 4,
        >= 18 and <= 20 => 5,
        _ => 0,
    };

    /// <summary>PoD tpov_007c:1c42 (0x4D). Added: autocombat on; the control byte (0x147) below 0x80 or 0xB3 → 0xB3, else
    /// 0xB2; in a fight the combat target nil, the icon redrawn at its square (tpov_0135:0ca2 / :0cca / :0cf2,
    /// tpov_0130:08d7), the new target the combatant DS:A6E8, combat record +1 := 0, the side the target's flipped,
    /// and the message. Removed: a control byte 0xB3 → 0 with autocombat off; the side 0.</summary>
    private void Turned1C42(EclCharacter c, bool removed)
    {
        if (removed)
        {
            if (c.Pools[0x147] == 0xB3)
            {
                c.Pools[0x147] = 0;
                c.Pools[0x1F0] = 0;
            }
            c.Pools[0x1EF] = 0;
            return;
        }
        c.Pools[0x1F0] = 1;
        c.Pools[0x147] = c.Pools[0x147] < 0x80 || c.Pools[0x147] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        if (!InFight)
            return;
        var r = Combat(c);
        r.Target = null;
        byte x = Calls.MapX(c);
        byte y = Calls.MapY(c);
        byte z = Calls.MapIcon(c);
        Calls.DrawIcon(x, y, 0xFF, 0xFF, z);
        r.Target = Combatant(CellA6E8);
        r[1] = 0;
        c.Pools[0x1EF] = (byte)(r.Target!.Pools[0x1EF] ^ 1);
        Calls.Message(c, T("tpov_007c:1c35"), 10, 1);
    }

    /// <summary>PoD tpov_007c:1db6 (0x4F): element bits 0 and 3 → the message, HP (0x1FC) + damage capped at the
    /// maximum (0xB2); else element bit 2 → effect 0x2A for 3 and its message; either way nothing of the damage.</summary>
    private void Absorb1DB6(EclCharacter c)
    {
        if ((ElementMask & 1) != 0 && (ElementMask & 8) != 0)
        {
            Calls.Message(c, T("ds:4025+ds:403b"), 10, 1);
            int hp = c.Hp + (ushort)Damage; // the program's word sum, then its byte; int HP here (wide-hp.md section 3)
            c.Hp = c.HpMax < hp ? c.HpMax : hp;
        }
        else if ((ElementMask & 4) != 0)
        {
            Calls.AddEffect(c, 0x2A, 3, 0xFF, 0);
            Calls.Message(c, T("ds:4025+ds:469d"), 10, 1);
        }
        Nullify(0);
    }

    /// <summary>PoD tpov_007c:0014(creature): the other creature (combat record +9, DS:A7E2) rolls a saving throw (type
    /// 0) and gets effect 0x34 for 10 (param 0x0C) with the result and its message (tpov_007c:0000).</summary>
    private void Paralyse0014(EclCharacter c)
    {
        var o = TakeOther(c)!;
        byte saved = (byte)(Calls.Save(o, 0, 0) ? 1 : 0);
        Calls.AddEffectText(o, 0x34, 10, 0x0C, 0, 1, saved, T("tpov_007c:0000"));
    }

    /// <summary>PoD tpov_007c:2209 (0x64): with DS:A7DC set while it runs, each party member of the other side (0x1EF)
    /// with status 0 (0x1ED) that fails a saving throw (type 1, −4) and has no effect 0x78 gets it, with its message.</summary>
    private void Fear2209(EclCharacter c)
    {
        MultiTarget = 1;
        foreach (var m in Party())
        {
            if (m.Pools[0x1EF] != c.Pools[0x1EF] && m.Pools[0x1ED] == 0 && !Calls.Save(m, 1, 0xFC) && Calls.FindEffect(m, 0x78) is null)
                Calls.AddEffectText(m, 0x78, 0, 0, 1, 1, 0, T("tpov_007c:21fc"));
        }
        MultiTarget = 0;
    }
}

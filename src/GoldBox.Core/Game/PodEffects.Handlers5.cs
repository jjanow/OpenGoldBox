using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:2877..2c10 (docs/re/pod-effects.md section 2), matched under emulation like
// PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    private bool Run5(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "2877": // PoD tpov_007c:2877 (0x67), removed or not: tpov_007c:1536(1)
                MagicWeapon1536(1);
                return true;
            case "2885": // PoD tpov_007c:2885 (0x68), in a fight: the other creature takes 4d6 (tpov_00e2:13bf), half on a save
                if (InFight)
                    Burn(c, 4);
                return true;
            case "28ea": // PoD tpov_007c:28ea (0x69): the other creature within 1 with type flags bit 3 → damage + tpov_0102:1276(4)
                if (!removed)
                {
                    var o = TakeOther(c)!;
                    if (Calls.Distance(c, o) < 2 && (o.Pools[0x1A4] & 8) != 0)
                        Damage = (short)(Damage + Calls.Roll1276(c, 4));
                }
                return true;
            case "295c": // PoD tpov_007c:295c (0x6A), removed or not: the carrier's actions end
                Calls.EndActions(c);
                return true;
            case "297a": // PoD tpov_007c:297a (0x6B)
                Turned297A(c, node, removed);
                return true;
            case "2a92": // PoD tpov_007c:2a92 (0x6C), in a fight: the other creature takes 2d6, half on a save
                if (InFight)
                    Burn(c, 2);
                return true;
            case "2af7": // PoD tpov_007c:2af7 (0x6E), removed only: byte 0xAF := tpov_0102:1276(3) div 5 + 1
                if (removed)
                    c.Pools[0xAF] = (byte)(Calls.Roll1276(c, 3) / 5 + 1);
                return true;
            case "2b2a": // PoD tpov_007c:2b2a (0x6F), removed only: a control byte 0xB3 → 0 with autocombat off; combat record +0x0F := 0
                if (removed)
                {
                    if (c.Pools[0x147] == 0xB3)
                    {
                        c.Pools[0x147] = 0;
                        c.Pools[0x1F0] = 0;
                    }
                    Combat(c)[0x0F] = 0;
                }
                return true;
            case "2b79": // PoD tpov_007c:2b79 (0x70, Fire Shield)
                if (!removed && Calls.Distance(Current!, c) < 2)
                    FireShield2B79();
                return true;
            case "2c10": // PoD tpov_007c:2c10 (0x71): the message
                if (!removed)
                    Calls.Message(c, T("ds:407c+ds:5127"), 10, 1);
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:2885 / :2a92: with a target (combat record +9), element mask 9, the damage
    /// <paramref name="count"/>d6 (tpov_00e2:13bf), a saving throw (type 4) of the target, and non-weapon damage with
    /// reduction 2 (half on the save).</summary>
    private void Burn(EclCharacter c, byte count)
    {
        if (Combat(c).Target is not { } t)
            return;
        ElementMask = 9;
        byte dmg = Calls.Dice2(count, 6);
        byte saved = (byte)(Calls.Save(t, 4, 0) ? 1 : 0);
        Calls.Damage(t, dmg, 2, saved);
    }

    /// <summary>PoD tpov_007c:297a (0x6B). Added: as tpov_007c:1c42 in a fight but always, with no message and combat
    /// record +1 kept. Removed: a control byte 0xB3 → 0 (autocombat kept); the side := the node's param.</summary>
    private void Turned297A(EclCharacter c, byte[] node, bool removed)
    {
        if (removed)
        {
            if (c.Pools[0x147] == 0xB3)
                c.Pools[0x147] = 0;
            c.Pools[0x1EF] = node[3];
            return;
        }
        c.Pools[0x1F0] = 1;
        c.Pools[0x147] = c.Pools[0x147] < 0x80 || c.Pools[0x147] == 0xB3 ? (byte)0xB3 : (byte)0xB2;
        var r = Combat(c);
        r.Target = null;
        byte x = Calls.MapX(c);
        byte y = Calls.MapY(c);
        byte z = Calls.MapIcon(c);
        Calls.DrawIcon(x, y, 0xFF, 0xFF, z);
        r.Target = Combatant(CellA6E8);
        c.Pools[0x1EF] = (byte)(r.Target!.Pools[0x1EF] ^ 1);
    }

    /// <summary>PoD tpov_007c:2b79 (0x70, Fire Shield): the attacker (the current character) within 1: the damage doubled;
    /// when positive, the attacker takes it (element 8, the message), and the damage and element mask are put back.</summary>
    private void FireShield2B79()
    {
        short d = Damage;
        Damage = (short)(Damage << 1);
        if (Damage <= 0)
            return;
        byte m = ElementMask;
        ElementMask = 8;
        Calls.Message(Current!, T("tpov_007c:2b6d"), 10, 1);
        Calls.Damage(Current!, (ushort)Damage, 0, 0);
        Damage = d;
        ElementMask = m;
    }
}

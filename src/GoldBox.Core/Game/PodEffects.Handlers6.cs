using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:2e7e..3294 (docs/re/pod-effects.md section 2), matched under emulation like
// PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    /// <summary>PoD DS:AE80: the item-effect flag; handler 0x7F (tpov_007c:3294) clears it.</summary>
    public byte CellAE80 { get; set; }

    /// <summary>PoD DS:AED7: handler 0x74's damage kind (1..6): the phase-1 attacks made, wired at EffectHandlers.Pod.cs (CellAED7).</summary>
    public byte CellAED7 { get; set; }

    private bool Run6(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "2e7e": // PoD tpov_007c:2e7e (0x73): in a fight with DS:A7E9 set, a target without 0x1A5 bit 5 → its combat line
                if (InFight && !removed && Cell(0xA7E9) != 0 && Combat(c).Target is { } t73 && (t73.Pools[0x1A5] & 0x20) == 0)
                    Calls.CombatLine(t73, 6, T("tpov_007c:2e72"));
                return true;
            case "2ee2": // PoD tpov_007c:2ee2 (0x74), removed or not
                Strike2EE2(c);
                return true;
            case "30df": // PoD tpov_007c:30df (0x76), removed or not: AC and rear AC − 4
                c.Pools[0x1F2] -= 4;
                c.Pools[0x1F3] -= 4;
                return true;
            case "30fe": // PoD tpov_007c:30fe (0x77), removed or not
                Ward30FE(c, node);
                return true;
            case "319d": // PoD tpov_007c:319d (0x78), removed or not: damage − 2 (below 3: none), attack − 2
                Damage = Damage < 3 ? (short)0 : (short)(Damage - 2);
                AttackRoll -= 2;
                return true;
            case "31bc": // PoD tpov_007c:31bc (0x79), in a fight: the other creature takes 2d6, half on a save
                if (InFight)
                    Burn(c, 2);
                return true;
            case "3221": // PoD tpov_007c:3221 (0x7A), removed or not: AC and rear AC + 4
                c.Pools[0x1F2] += 4;
                c.Pools[0x1F3] += 4;
                return true;
            case "3240": // PoD tpov_007c:3240 (0x7B), removed or not: effects 0x0B, 0x23, 0x34, 0x44, 0x6F do not take
                Nullify(0x0B);
                Nullify(0x23);
                Nullify(0x34);
                Nullify(0x44);
                Nullify(0x6F);
                return true;
            case "326a": // PoD tpov_007c:326a (0x7D), removed or not: tpov_007c:1536(2)
                MagicWeapon1536(2);
                return true;
            case "3278": // PoD tpov_007c:3278 (0x7E), removed or not: element bit 4 → save roll 20
                if ((ElementMask & 0x10) != 0)
                    SaveRoll = 0x14;
                return true;
            case "3294": // PoD tpov_007c:3294 (0x7F), the item-effect routine: its node is the item; DS:AE80 := 0, then
                         // the item's effect (+0x3D) added (duration 0, param 0xFF, removal 1) or, removed, taken off
                CellAE80 = 0;
                if (!removed)
                    Calls.AddEffect(c, node[0x3D], 0, 0xFF, 1);
                else
                    Calls.RemoveEffect(c, node[0x3D], null);
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:2ee2 (0x74): the Strength bonus (tpov_00ec:1712, signed) + 4 + a die by DS:AED7 (1: 1d10,
    /// 2: 2d4, 3 and 4: 1d8, 5: 1d4, 6: 1d6) is the damage, with its text; then the text shown in the window
    /// (root 047f:0498(0x17, 7, 0x26, 9, 10, 0, 1)), empty for any other kind.</summary>
    private void Strike2EE2(EclCharacter c)
    {
        sbyte s = (sbyte)Calls.StrengthBonus(c);
        (byte count, byte sides, string text)? k = CellAED7 switch
        {
            1 => (1, 10, "ds:34e3+ds:3c99"),
            2 => (2, 4, "ds:348f+ds:3c99"),
            3 => (1, 8, "ds:34b9+ds:3c99"),
            4 => (1, 8, "ds:3450+ds:3c99"),
            5 => (1, 4, "ds:3393+ds:3c99"),
            6 => (1, 6, "ds:3465+ds:3c99"),
            _ => null,
        };
        string text = "";
        if (k is { } kk)
        {
            Damage = (short)(Calls.Dice(kk.count, kk.sides) + 4 + s);
            text = kk.text;
        }
        Calls.WindowText(0x17, 7, 0x26, 9, 10, 0, 1, T(text));
    }

    /// <summary>PoD tpov_007c:30fe (0x77): element bit 0: the ward holds param·12 points; damage that fits is taken
    /// off the ward and the effect leaves; else the ward's rest (param·12 − damage, a word) div 12 is the new param,
    /// the damage 0, and a param of 0 ends it.</summary>
    private void Ward30FE(EclCharacter c, byte[] node)
    {
        if ((ElementMask & 1) == 0)
            return;
        ushort v = (ushort)(node[3] * 12);
        if (Damage >= 0 && v <= (ushort)Damage)
        {
            Damage = (short)(Damage - v);
            Calls.RemoveEffect(c, 0x77, null);
        }
        else
        {
            ushort rest = (ushort)(v - (ushort)Damage);
            Damage = 0;
            node[3] = (byte)(rest / 12);
            if (node[3] == 0)
                Calls.RemoveEffect(c, 0x77, null);
        }
    }
}

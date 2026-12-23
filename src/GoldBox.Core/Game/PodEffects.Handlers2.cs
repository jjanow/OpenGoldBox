using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// PoD's effect handlers tpov_007c:0ed5 onwards (docs/re/pod-effects.md section 2), matched under emulation like
// PodEffects.Handlers1.cs.
public sealed partial class PodEffects
{
    private bool Run2(string routine, EclCharacter c, byte[] node, bool removed)
    {
        switch (routine)
        {
            case "0ed5": // PoD tpov_007c:0ed5 (0x28): a spell whose DS:651B + 16·spell byte is below 8 does nothing
                if (!removed && Spell != 0 && SpellByte2(Spell) < 8)
                    Nullify(0);
                return true;
            case "0fee": // PoD tpov_007c:0fee (0x29): the current character's missile (tpov_007c:0f85) without +0x32 → dodge 100
                if (!removed && Missile0F85(Current!) is not null && Missile0F85(Current!)![0x32] == 0)
                    Dodge0F0C(c, 100);
                return true;
            case "1030": // PoD tpov_007c:1030 (0x2A): DS:A7D4 and DS:A7D3 halved
                if (!removed)
                {
                    SetCell(0xA7D4, Cell(0xA7D4) >> 1);
                    SetCell(0xA7D3, Cell(0xA7D3) >> 1);
                }
                return true;
            case "105c": // PoD tpov_007c:105c (0x2B)
                if (!removed && AddUnlocked(0x3C, node[3], 0x2B, c))
                {
                    if (c.Pools[0x11] > 3)
                    {
                        Calls.Message(c, T("ds:4025+tpov_007c:1053"), 10, 1);
                        c.Pools[0x11]--;
                    }
                    else
                        Calls.AddEffect(c, 0x1F, 0, 0xFF, 0);
                }
                return true;
            case "10f1": // PoD tpov_007c:10f1 (0x2C)
                if (!removed && AddUnlocked(10, node[3], 0x2C, c))
                {
                    if (c.Pools[0x1FC] < 2)
                        Calls.AddEffect(c, 0x1F, 0, 0xFF, 0);
                    else
                    {
                        ElementMask = 0;
                        Calls.Damage(c, 1, 0, 0);
                        if (!InFight)
                            Calls.Status(c, (byte)(IsCurrent(c) ? 1 : 0));
                    }
                }
                return true;
            case "119e": // PoD tpov_007c:119e (0x2F): the current character's type flags bit 2 → attack − 4
                if (!removed && Current is { } a2f && (a2f.Pools[0x1A4] & 4) != 0)
                    AttackRoll -= 4;
                return true;
            case "11c1": // PoD tpov_007c:11c1 (0x30): type flags bit 5 → attack − 4
                if (!removed && Current is { } a30 && (a30.Pools[0x1A4] & 0x20) != 0)
                    AttackRoll -= 4;
                return true;
            case "11e4": // PoD tpov_007c:11e4 (0x31): the carrier's side (0x1EF) = the param's bit 7 → tpov_007c:0113
                if (!removed)
                {
                    if (c.Pools[0x1EF] == node[3] >> 7)
                    {
                        SaveRoll++; // tpov_007c:0113(removed 0): save + 1, attack + 1
                        AttackRoll++;
                    }
                    else
                    {
                        AttackRoll--;
                        SaveRoll--;
                    }
                }
                return true;
            case "1237": // PoD tpov_007c:1237 (0x32): element bit 1 → save + 2; else bit 0 with DS:A7E7 0 → damage doubled
                if (!removed)
                {
                    if ((ElementMask & 2) == 0)
                    {
                        if ((ElementMask & 1) != 0 && Cell(0xA7E7) == 0)
                            Damage = (short)(Damage << 1);
                    }
                    else
                        SaveRoll += 2;
                }
                return true;
            case "126e": // PoD tpov_007c:126e (0x36): element bit 0 → save + 2; else bit 1 with DS:94D5 0 → damage doubled
                if (!removed)
                {
                    if ((ElementMask & 1) == 0)
                    {
                        if ((ElementMask & 2) != 0 && Cell94D5 == 0)
                            Damage = (short)(Damage << 1);
                    }
                    else
                        SaveRoll += 2;
                }
                return true;
            case "12ac": // PoD tpov_007c:12ac (0x38): added → effect 0x19 for 1 (param 0x0C); removed in a fight → 0x19 leaves
                if (!removed)
                    Calls.AddEffect(c, 0x19, 1, 0x0C, 0);
                else if (InFight)
                    Calls.RemoveEffect(c, 0x19, null);
                return true;
            case "12f6": // PoD tpov_007c:12f6 (0x39): a spell whose DS:651B + 16·spell byte is below 5 does nothing
                if (!removed && Spell != 0 && SpellByte2(Spell) < 5)
                    Nullify(0);
                return true;
        }
        return false;
    }

    /// <summary>PoD tpov_007c:0f85(creature): the missile it shoots: with a readied weapon (+0x1AB), its ranged
    /// ammunition (tpov_00ec:330e) when found, else the weapon; nil without a weapon.</summary>
    private byte[]? Missile0F85(EclCharacter c)
    {
        var w = WeaponOf(c);
        if (w is null)
            return null;
        return Calls.FindAmmo(c) ?? w;
    }

    /// <summary>PoD tpov_007c:0f0c(creature, chance), the missile dodge: the current character with a readied weapon
    /// farther than 1 from the carrier and 1d100 not above the chance → the message, no damage, attack 0xFF and
    /// DS:A7DF − 1.</summary>
    private void Dodge0F0C(EclCharacter c, byte chance)
    {
        if (Current is not { } a || WeaponOf(a) is null)
            return;
        if (Calls.Distance(a, c) <= 1)
            return;
        if (Calls.Dice(1, 100) > chance)
            return;
        Calls.Message(c, T("tpov_007c:0f02"), 10, 1);
        Damage = 0;
        AttackRoll = 0xFF;
        SetCell(0xA7DF, Cell(0xA7DF) - 1);
    }
}

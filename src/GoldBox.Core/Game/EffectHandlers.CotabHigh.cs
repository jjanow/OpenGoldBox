using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse's effect handlers (table DS:6FC4, docs/re/cotab-spells.md §10) for the effects of the spell routines of ids 65
// and up, where Curse's routine differs from Core's PoR handler of the same number.
public sealed partial class EffectHandlers
{
    /// <summary>[Display hook] Sticks to Snakes' message (<c>tpov_0064:00dc</c> → <c>tpov_00ed:218a</c>) and
    /// Feeblemind's lost-spell message (<c>tpov_0064:1595</c>, row 12): the creature and the effect id.</summary>
    public Action<EclCharacter, byte>? CotabHandlerMessage { get; set; }

    /// <summary>The handlers of <see cref="CotabHandler"/> added for the spells of ids 65 and up; true when handled.</summary>
    private bool CotabHighHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (id)
        {
            case 0x03: // tpov_0064:00dc (new): Sticks to Snakes
                CotabSnakes(c, node);
                return true;
            case 0x1B: // tpov_0064:0071 (PoR's 0xFF9A, its 31 / 51–53, not its 27): Fumble: the actions end
                FightRules.EndActions(F.Record(c));
                return true;
            case 0x44: // tpov_0064:1595 (new): Feeblemind
                CotabFeebleminded(c);
                return true;
            case 0x07: // tpov_0064:01df (new): Faerie Fire: AC +0x19A and rear AC +0x19B each + 2, from 0x3A on 0x3C
                foreach (var f in new[] { CreatureField.Ac, CreatureField.AcRear })
                    c[f] = c[f] < 0x3A ? (byte)(c[f] + 2) : (byte)0x3C;
                return true;
            case 0x45: // tpov_0064:1636 (PoR's 68 routine, not its 69): Invisibility to Animals: the current character of
                       // type 0x13 without 0x18 has no target; type 0x13 attacks at − 4
                if (Current is { } c45 && c45[CreatureType] == 0x13)
                {
                    if (FindEffect(c45, 0x18) is null)
                        F.TargetBlocked = 1;
                    F.AttackRoll -= 4;
                }
                return true;
            case 0x49: // tpov_0064:16d2 (PoR's 91 routine, not its 73): item power 95: element bit 0x20 → nothing of it
                       // (DS:6FAD, DS:6FAE = 0) and the message
                if ((F.DamageFlags & 0x20) != 0)
                {
                    Nullify(0);
                    CotabHandlerMessage?.Invoke(c, 0x49);
                }
                return true;
            case 0x88: // tpov_0064:27cc (new): Entangle: the combat record's movement +6 = 0
                F.Record(c)[CombatRecord.Movement] = 0;
                return true;
            case 0x8E: // tpov_0064:2932 (new): Fear, on removal: an NPC byte 0xB3 → 0 with +0x198 = 0; turned +0x10 = 0
                if (removed)
                {
                    if (c[CreatureField.Npc] == 0xB3)
                    {
                        c[CreatureField.Npc] = 0;
                        c[CreatureField.AutoCombat] = 0;
                    }
                    F.Record(c)[CombatRecord.Turned] = 0;
                }
                return true;
            case 0x23 or 0x3F or 0x8F or 0x91:
                // tpov_0064:09d9 Confusion, :13ca Minor Globe, :2975 Fire Shield, :2a19 Dispel Evil: new in Curse (0x91:
                // PoR's 87 routine), not read: nothing runs [?] (PoR's handler of the same number would be wrong)
                Diag($"[?] Curse effect handler {id} not read");
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>tpov_0064:00dc</c>: n = the creature's attacks +0x19C + +0x19D (a byte); below the record's param +3 the param
    /// drops by n, else effect 3 leaves (<c>tpov_00e3:010a</c>, the first record); then the message
    /// (<c>tpov_00ed:218a</c>, <c>:186f</c>) and the creature's actions end (<c>tpov_00ed:27e4</c>).
    /// </summary>
    private void CotabSnakes(EclCharacter c, byte[]? node)
    {
        byte n = (byte)(c[CreatureField.Attacks] + c[CreatureField.Attacks + 1]);
        if (node is { Length: > 3 } && n < node[3])
            node[3] = (byte)(node[3] - n);
        else
            RemoveEffect(c, 3);
        CotabHandlerMessage?.Invoke(c, 3);
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// <c>tpov_0064:1595</c>: the current Intelligence +0x13 and Wisdom +0x15 become 7; the message. In a fight (DS:4FD3
    /// = 5) the combat record's cast allowed +1 = 0 and a spell being cast (+0) is lost: its message, the memorised copy
    /// removed (<c>tpov_00ed:1520</c>), +0 = 0.
    /// </summary>
    private void CotabFeebleminded(EclCharacter c)
    {
        c[CreatureField.Abilities + 1] = 7;
        c[CreatureField.Abilities + 2] = 7;
        CotabHandlerMessage?.Invoke(c, 0x44);
        if (!InCombat)
            return;
        var rec = F.Record(c);
        rec[CombatRecord.CastAllowed] = 0;
        if (rec[CombatRecord.SpellCast] == 0)
            return;
        CotabHandlerMessage?.Invoke(c, 0x44);
        FightSpells.RemoveSpell(c, rec[CombatRecord.SpellCast]);
        rec[CombatRecord.SpellCast] = 0;
    }
}

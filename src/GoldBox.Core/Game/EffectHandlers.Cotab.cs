using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the effect handlers where Curse's program differs from PoR's. Curse's handler table
// (built by tpov_0064:2ad8 at DS:6FC4, 4 bytes per id from id 1; 139 ids set of 1..147) gives each id the routine
// paired with PoR's handler of the same number (docs/re/cotab-routine-ledger.md), so the layout-only changes come
// through CreatureField. DS cells: 6FAC save roll, 6FAE damage, 6FAF element mask, 6FB5 no-target, 6FB9 attack roll,
// 6FBD/6FBF other creature, 6FC2 the last saving throw's result (as PoR's cells + 0x796; docs/re/cotab-ecl.md §5a).
public sealed partial class EffectHandlers
{
    /// <summary>Curse: run the Curse effect lists and handlers (<see cref="CotabClasses"/>, <see cref="CotabHandler"/>).</summary>
    public bool Cotab { get; init; }

    /// <summary>
    /// Curse's trigger classes as tpov_00e3:0414 runs them. Only the two DAMAGE uses were read (12: the saving throw,
    /// 16: to-hit); the other classes' lists are <c>[?]</c> and run nothing (with a diagnostic).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> CotabClasses = new Dictionary<int, byte[]>
    {
        [12] = EclPartyRules.CotabSaveTriggerEffects,
        [16] = EclPartyRules.CotabHitTriggerEffects,
    };

    /// <summary>
    /// The Curse handlers that differ from PoR's (tpov_0064 routines); true when the id was handled here. Every other id
    /// runs PoR's handler on the Curse record layout.
    /// </summary>
    private bool CotabHandler(byte id, EclCharacter c, bool removed)
    {
        switch (id)
        {
            case 4: // tpov_0064:015f (new): the current character's 0x14B bit 0 [?] → attack − 7
                if (Current is { } c4 && (c4[CreatureField.CreatureTypeFlags] & 1) != 0)
                    F.AttackRoll -= 7;
                return true;
            case 20: // tpov_0064:0480 Resist Fire: PoR's 0xF33F, only when not run for a removal
                if (!removed && (F.DamageFlags & 1) != 0)
                {
                    F.PendingDamage = (byte)(F.PendingDamage >> 1);
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 3);
                }
                return true;
            case 25: // tpov_0064:06c6 Invisibility: not for a removal; unless the current character sees invisible (0x18):
                     // no target and attack − 4 (PoR takes the 4 off always)
                if (!removed && (Current is null || FindEffect(Current, 0x18) is null))
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll -= 4;
                }
                return true;
            case 37: // tpov_0064:0b80 Blink: combat record +3 equal to 0 (PoR: above 0) → no target, attack roll 0xFF.
                     // [?] whether +3 is the initiative in Curse's combat record
                if (F.Record(c).InitiativeValue == 0)
                {
                    F.TargetBlocked = 1;
                    F.AttackRoll = -1;
                }
                return true;
            case 47: // tpov_0064:1153: other creature = combat record +0x0A; current character type 2 or 10 and size
                     // (AND 0x7F) 2 → attack − 4 (PoR: type 1 and a name list)
                Cells.Other = F.Record(c).Other;
                if (Current is { } c47 && c47[CreatureType] is 2 or 10 && (c47[Size] & 0x7F) == 2)
                    F.AttackRoll -= 4;
                return true;
            case 48: // tpov_0064:11a2: current character type 1 and size (AND 0x7F) 2 → attack − 4 (PoR: two names)
                if (Current is { } c48 && c48[CreatureType] == 1 && (c48[Size] & 0x7F) == 2)
                    F.AttackRoll -= 4;
                return true;
            case 50: // tpov_0064:1212 (new): element bit 1 → save + 2; else element bit 0 and the last save failed → damage × 2
                if ((F.DamageFlags & 2) != 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                else if ((F.DamageFlags & 1) != 0 && Cells.SaveSucceeded == 0)
                    F.PendingDamage = (byte)(F.PendingDamage << 1);
                return true;
            case 54: // tpov_0064:1243 (new): element bit 0 → save + 2; else element bit 1 and the last save failed →
                     // damage × 2. The program tests DS:5D0B (the game-saved flag) here instead of DS:6FC2, which 50
                     // uses: fixed (docs/re/original-bugs.md "Curse effect 54").
                if ((F.DamageFlags & 1) != 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                else if ((F.DamageFlags & 2) != 0 && Cells.SaveSucceeded == 0)
                    F.PendingDamage = (byte)(F.PendingDamage << 1);
                return true;
            default:
                return false;
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// CoK v1.2's effect handlers of group E3 (docs/re/cok-effects.md section 4, "E3"): tpov_0065 routines whose CoK code
// differs from the Curse port the table first mapped them to. Each is read from CoK's own routine (cok12 Ghidra
// project); cells as group D2's (DS:6B2E save roll … DS:6B44 save result). The oracle is
// tools/scripts/cok_effects_e3_oracle.py (CokEffectsE3Tests), which drives every tpov_0065 handler in its table.
public sealed partial class EffectHandlers
{
    /// <summary>
    /// Variant routines (the ledger's verdict, <see cref="CokEffectKind.Variant"/>) whose Curse port matched the program
    /// on every trial of tools/scripts/cok_effects_e3_oracle.py (CokEffectsE3Tests): Curse's port runs with no
    /// diagnostic. Ids 3, 11, 17, 21, 22, 27 (and 31, 51–53, the same routine), 30, 33, 37, 39, 40,
    /// 41, 43, 49, 56, 106.
    /// </summary>
    private static readonly HashSet<uint> CokVariantsAsCurse =
    [
        0x0065016A, 0x006503CD, 0x0065062C, 0x006506B2, 0x00650725, 0x006500F7, 0x00650AE0, 0x00650CF0, 0x00650F50,
        0x00650F78, 0x00650FF7, 0x00651412, 0x00651469, 0x006516EF, 0x006517A3, 0x006534DB,
    ];

    /// <summary>
    /// The E3 handlers, run by <see cref="CokDispatch"/> after group D2's: true when <paramref name="routine"/> was
    /// handled here.
    /// </summary>
    private bool CokE3(uint routine, EclCharacter c, byte[]? node, bool removed)
    {
        switch (routine)
        {
            case 0x006509E8: // tpov_0065:09e8 (id 26): DS:6B3F = the other creature (+0x0A); its +0x13F bit 0x80 → attack
                             // roll DS:6B3B + 1 (Curse's 26 compared names instead)
            {
                if (CotabOther(c) is { } o)
                {
                    if ((o[CreatureField.CreatureTypeFlags] & 0x80) != 0)
                        F.AttackRoll++;
                }
                return true;
            }
            case 0x00650A2F: // tpov_0065:0a2f (id 28, mirror image): 1d(node +3 high nibble + 1) above 1 and (no spell
                             // DS:6B33 or not several targets DS:6B39) → :009b(0), "lost image" (CS:0A21, row 10,
                             // pause), node +3 − 1, at 0 effect 0x1C removed
            {
                byte d = Dice(1, (byte)((node![3] >> 4) + 1));
                if (d > 1 && (Cells.Spell == 0 || Cells.MultiTarget == 0))
                {
                    Nullify(0);
                    Emit(c, EffectEvent.LostImage);
                    node[3]--;
                    if (node[3] == 0)
                        RemoveEffect(c, 0x1C);
                }
                return true;
            }
            case 0x006515A3: // tpov_0065:15a3 (id 47): the current creature's (DS:6096) +0x13F bit 4 → attack roll
                             // DS:6B3B − 4 (Curse's 47 compared names)
                if (Current is { } a47)
                {
                    if ((a47[CreatureField.CreatureTypeFlags] & 4) != 0)
                        F.AttackRoll -= 4;
                }
                else
                    Diag("(b) degenerate: CoK handler 47 with no current creature reads 0000:013F; nothing done");
                return true;
            case 0x006517C6: // tpov_0065:17c6 (id 57): attack roll DS:6B3B + 2, +0x18D and +0x18E + 2
                F.AttackRoll += 2;
                c[CreatureField.Ac] = (byte)(c[CreatureField.Ac] + 2);
                c[CreatureField.AcRear] = (byte)(c[CreatureField.AcRear] + 2);
                return true;
            case 0x00651891: // tpov_0065:1891 (id 59): :009b(0) (pending effect and damage 0), damage DS:6B30 = 0
                Nullify(0);
                F.PendingDamage = 0;
                return true;
            case 0x00651C21: // tpov_0065:1c21 (id 64): :1b55(c, 0)
                CokPoisonAttack(c, 0);
                return true;
            case 0x00651C34: // tpov_0065:1c34 (id 65): :1b55(c, 4)
                CokPoisonAttack(c, 4);
                return true;
            case 0x0065200B: // tpov_0065:200b (id 69): :000d(c, 100 minutes)
                ParalysingHit(c, 100);
                return true;
        }
        return false;
    }
}

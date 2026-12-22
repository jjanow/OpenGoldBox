using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Secret of the Silver Blades v1.30: the effect engine (docs/re/sotsb-party.md section 6). The handler table DS:87E6 + 4·id
// (built by tpov_00a4:3969; ids 0x53 and 0x68 by the spell-table builder tpov_0113:67a1; 1..113 and 120 set, the rest
// null), the class dispatcher tpov_0145:0466, the per-id trigger tpov_0145:0287 (PoR's 0x2B04A with the same aura set
// and ranges) and the caller tpov_0145:0423 (DS:89C6 = tpov_00a4:3908, the item-effect routine, while DS:8DB8 is set).
// Read under emulation: tools/scripts/sotsb_handler_oracle.py, SotsbEffectHandlerTests. The DS cells are PoR's with one
// byte inserted at DS:87D7 (the movement): 87D2 save roll, 87D3 pending effect, 87D4 damage, 87D5 element mask, 87D6 rate,
// 87D8 spell, 87D9 damage dice, 87DF attack roll, 87E2 morale, 87E7 save type, 87E8 the last save (1 saved).
// Every id of SotSB's table is ported or empty (sotsb-party.md section 6's table, s156); an id outside it is reported in
// Diagnostics and does nothing (unreachable with SotSB's table: G9 s160).
public sealed partial class EffectHandlers
{
    /// <summary>SotSB: run SotSB's effect lists and handlers (<see cref="SotsbClasses"/>, <see cref="SotsbHandler"/>);
    /// in SotSB's fight (<see cref="Fight.Sotsb"/>) also the cloud spells' square types and the terrain check
    /// <see cref="TerrainSotsb"/> in place of Curse's.</summary>
    public bool Sotsb { get; init; }

    /// <summary>SotSB's class table DS:4CA9 for its ability recalculation's Constitution branch
    /// (<see cref="SotsbAbilities"/>); null (a module imported without the
    /// table; SotSB's import carries it): that branch does nothing (rule (b)).</summary>
    public byte[]? SotsbClassLevels { get; set; }

    /// <summary>
    /// SotSB's trigger classes as <c>tpov_0145:0466</c> runs them (each id through <c>tpov_0145:0287</c>, in this order;
    /// classes 0, 0x0D, 0x10 and above 0x16 run nothing). Classes 6 and 9 first run the magic-resistance test
    /// <c>tpov_0145:01e1</c> (<see cref="SotsbResistClasses"/>). Matched under emulation, every class 0..255.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> SotsbClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x19, 0x25, 0x45],
        [2] = [0x41, 0x56, 0x58],
        [3] = [0x40, 0x41, 0x56, 0x58],
        [4] = [0x1D, 0x42, 0x4B, 0x69, 0x20],
        [5] = [0x1C, 0x29, 0x3C, 0x5A, 0x67, 0x70],
        [6] = [0x06, 0x0A, 0x11, 0x14, 0x1C, 0x3D, 0x3F, 0x39, 0x49, 0x4F, 0x5D, 0x62],
        [7] = [0x03, 0x1B, 0x1F, 0x33, 0x34, 0x35],
        [8] = [0x38, 0x52, 0x59, 0x6C],
        [9] = [0x12, 0x1C, 0x3F, 0x4C, 0x4F, 0x5C, 0x5F, 0x60, 0x63],
        [10] = [0x01, 0x02, 0x07, 0x1A, 0x21, 0x24, 0x31, 0x4B],
        [11] = [0x04, 0x08, 0x09, 0x0D, 0x11, 0x1E, 0x21, 0x2D, 0x2E, 0x2F, 0x30, 0x47, 0x4A],
        [12] = EclPartyRules.SotsbSaveTriggerEffects,
        [14] = [0x3A, 0x43, 0x46, 0x50, 0x51, 0x53, 0x68, 0x6B],
        [15] = [0x03, 0x05, 0x0B, 0x15, 0x1B, 0x1E, 0x4D, 0x6A, 0x19, 0x25, 0x2F, 0x30, 0x45, 0x59],
        [17] = [0x01, 0x02, 0x0B],
        [18] = [0x27, 0x2A],
        [19] = [0x0B, 0x17, 0x38, 0x64],
        [20] = [0x32, 0x36],
        [21] = [0x23],
        [22] = [0x27, 0x2A, 0x4A],
    };

    /// <summary>The classes whose list <c>tpov_0145:0466</c> starts with the magic-resistance test <c>tpov_0145:01e1</c>
    /// (record 0x1A5 against 1d100; <see cref="SotsbMagicResistance"/>, matched under emulation).</summary>
    public static readonly int[] SotsbResistClasses = [6, 9];

    /// <summary>The ids <c>tpov_0145:0287</c> also looks for on the other members (the Pascal set at
    /// <c>tpov_0145:0267</c>): PoR's <see cref="AuraEffects"/>, with the same ranges (6 for 0x31, else 1).</summary>
    public static readonly byte[] SotsbAuraEffects = [0x15, 0x2D, 0x2E, 0x31];

    /// <summary>The ids whose table entry is an empty routine (<c>push bp / mov bp,sp / mov sp,bp / pop bp / retf 0Ah</c>;
    /// <c>tpov_00a4:38ff</c>, <c>:05a3</c>, <c>:05cc</c>, <c>:065c</c>, <c>:16b3</c>, <c>:1927</c>, <c>:243b</c>,
    /// <c>:24f7</c>).</summary>
    public static readonly byte[] SotsbEmptyHandlers =
        [5, 12, 14, 16, 19, 24, 38, 55, 59, 72, 76, 84, 85, 87, 101, 102, 109];

    /// <summary>SotSB's handler of <paramref name="id"/> (the ported files below; an id none of them takes is reported).</summary>
    private void SotsbHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (SotsbEmptyHandlers.Contains(id))
            return;
        if (SotsbMoreHandler(id, c, node, removed)) // EffectHandlers.SotsbMore.cs
            return;
        if (SotsbCalloutHandler(id, c, node, removed)) // EffectHandlers.SotsbCallouts.cs
            return;
        if (SotsbLateHandler(id, c, node, removed)) // EffectHandlers.SotsbLate.cs
            return;
        if (id is 0x53 or 0x68) // tpov_0113:61ae: the monsters' breath, run removed or not (EffectHandlers.SotsbBreath.cs)
        {
            SotsbBreath(id, c, node);
            return;
        }
        if (id == 0x64) // tpov_00a4:30b1: Delayed Blast Fireball goes off (EffectHandlers.SotsbBlast.cs)
        {
            SotsbBlastGoesOff(c, node, removed);
            return;
        }
        if (id is 0x28 or 0x5B) // tpov_00a4:1096 / :2c4e: a cloud of DS:8D91 / DS:8D95 ends (EffectHandlers.Clouds.Cotab.cs)
        {
            CotabCloudGone(id == 0x28 ? CotabClouds : CotabClouds2, c, node);
            return;
        }
        if (removed)
        {
            // Every ported handler acts only when not run for a removal (its first test), so a removal runs nothing here.
            if (!SotsbClass12Handlers.Contains(id) && id != 0x42)
                Diag($"SotSB effect handler 0x{id:X2}: removal, nothing to run");
            return;
        }
        switch (id)
        {
            case 0x42: // tpov_00a4:1c26 the swallow (EffectHandlers.SotsbSwallow.cs)
                SotsbSwallow(c);
                return;
            case 8 or 45: // tpov_00a4:0413: the current character's alignment 2, 5 or 8 → save + 2, attack − 2
                if (Current is { } e && e[CreatureField.Alignment] is 2 or 5 or 8)
                {
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                    F.AttackRoll -= 2;
                }
                return;
            case 9 or 46: // tpov_00a4:0450: alignment 0, 3 or 6
                if (Current is { } g && g[CreatureField.Alignment] is 0 or 3 or 6)
                {
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                    F.AttackRoll -= 2;
                }
                return;
            case 10: // tpov_00a4:048d: element bit 1 → damage halved, save + 3
                if ((F.DamageFlags & 2) != 0)
                {
                    F.PendingDamage = F.DamageCell(F.PendingDamage >> 1);
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 3);
                }
                return;
            case 13: // tpov_00a4:05ac (new; Curse's 0x0D is suffocation): save + 1 unless element bit 3; attack − 1
                if ((F.DamageFlags & 8) == 0)
                    Cells.SaveRoll++;
                F.AttackRoll--;
                return;
            case 17: // tpov_00a4:0665 Shield: AC byte at least 0x39, save + 1, no damage from spell 0x0F
                if (c[CreatureField.Ac] < 0x39)
                    c[CreatureField.Ac] = 0x39;
                Cells.SaveRoll++;
                if (Cells.Spell == 0x0F)
                    F.PendingDamage = 0;
                return;
            case 20: // tpov_00a4:06ca: element bit 0 → damage halved, save + 3
                if ((F.DamageFlags & 1) != 0)
                {
                    F.PendingDamage = F.DamageCell(F.PendingDamage >> 1);
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 3);
                }
                return;
            case 33: // tpov_00a4:0d51 Blind: attack − 4, AC and rear AC − 4, save − 4
                F.AttackRoll -= 4;
                c[CreatureField.Ac] = (byte)(c[CreatureField.Ac] - 4);
                c[CreatureField.AcRear] = (byte)(c[CreatureField.AcRear] - 4);
                Cells.SaveRoll = (byte)(Cells.SaveRoll - 4);
                return;
            case 36: // tpov_00a4:0fb9: attack − 4, save − 4
                F.AttackRoll -= 4;
                Cells.SaveRoll = (byte)(Cells.SaveRoll - 4);
                return;
            case 49: // tpov_00a4:15e8 Prayer: the carrier's side (record param bit 4) gets :0292 (save + 1, attack + 1),
                     // the other side attack − 1, save − 1
                if (node is not { Length: > 3 })
                    Diag("(b) degenerate: SotSB handler 0x31 with a nil record reads 0000:0003; nothing done");
                else if (c[CreatureField.Hostile] == (node[3] & 0x10) >> 4)
                {
                    Cells.SaveRoll++;
                    F.AttackRoll++;
                }
                else
                {
                    F.AttackRoll--;
                    Cells.SaveRoll--;
                }
                return;
            case 50: // tpov_00a4:163d: element bit 1 → save + 2; else element bit 0 and the last save failed → damage × 2
                if ((F.DamageFlags & 2) != 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                else if ((F.DamageFlags & 1) != 0 && Cells.SaveSucceeded == 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return;
            case 54: // tpov_00a4:1678: element bit 0 → save + 2; else element bit 1 and the last save failed → damage × 2.
                     // The program tests DS:7523 (the game-saved flag) instead of DS:87E8, as Curse's 54 does: fixed
                     // the same way (docs/re/original-bugs.md "Curse effect 54").
                if ((F.DamageFlags & 1) != 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                else if ((F.DamageFlags & 2) != 0 && Cells.SaveSucceeded == 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return;
            case 61: // tpov_00a4:1974: element bit 0 → damage − 2 per die (not below the dice), save + 4, and without
                     // element bit 3 the effect is nullified (tpov_00a4:007f(0))
                if ((F.DamageFlags & 1) != 0)
                {
                    byte n = F.DamageDice;
                    for (int i = 1; i <= n; i++)
                    {
                        F.PendingDamage = F.DamageCell(F.PendingDamage - 2);
                        if (F.PendingDamage < F.DamageDice)
                            F.PendingDamage = F.DamageDice;
                    }
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 4);
                    if ((F.DamageFlags & 8) == 0)
                        Nullify(0);
                }
                return;
            case 78: // tpov_00a4:2674 (new): save + 1
                Cells.SaveRoll++;
                return;
            case 94: // tpov_00a4:2eef (new): save types 0, 2 and 4: save + 1..5 by the carrier's current Constitution
            {
                if (Cells.SaveType is not (4 or 2 or 0))
                    return;
                byte con = c[CreatureField.Abilities + 4];
                int b = con switch
                {
                    >= 4 and <= 6 => 1,
                    >= 7 and <= 10 => 2,
                    >= 11 and <= 13 => 3,
                    >= 14 and <= 17 => 4,
                    >= 18 and <= 20 => 5,
                    _ => -1,
                };
                if (b < 0)
                {
                    // (b) stack residue: Constitution below 4 or above 20, the program adds an unset local; Core adds nothing.
                    Diag($"(b) stack residue: SotSB handler 0x5E: Constitution {con} adds stack residue; nothing added");
                    return;
                }
                Cells.SaveRoll = (byte)(Cells.SaveRoll + b);
                return;
            }
            default:
                // An id with no case here: sotsb-party.md "Ported s156" counts every handler SotSB sets as ported (38
                // outside class 12), so none is expected.
                Diag($"SotSB effect handler 0x{id:X2}: no case here");
                return;
        }
    }

    /// <summary>The distinct handler ids of class 12 ported in <see cref="SotsbHandler"/> (every id of
    /// <see cref="EclPartyRules.SotsbSaveTriggerEffects"/> runs one of them through the table).</summary>
    internal static readonly byte[] SotsbClass12Handlers = [8, 9, 10, 13, 17, 20, 33, 36, 45, 46, 49, 50, 54, 61, 78, 94];
}

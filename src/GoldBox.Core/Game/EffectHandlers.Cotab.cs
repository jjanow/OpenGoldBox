using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the effect handlers where Curse's program differs from PoR's. Curse's handler table
// (built by tpov_0064:2ad8 at DS:6FC4, 4 bytes per id from id 1; 139 ids set of 1..147) gives each id the routine
// paired with PoR's handler of the same number (docs/re/cotab-routine-ledger.md), so the layout-only changes come
// through CreatureField. DS cells: 6FAC save roll, 6FAE damage, 6FAF element mask, 6FB5 no-target, 6FB9 attack roll,
// 6FBD/6FBF other creature, 6FC2 the last saving throw's result (as PoR's cells + 0x796; docs/re/cotab-ecl.md section 5a).
public sealed partial class EffectHandlers
{
    /// <summary>Curse: run the Curse effect lists and handlers (<see cref="CotabClasses"/>, <see cref="CotabHandler"/>).</summary>
    public bool Cotab { get; init; }

    /// <summary>Gateway to the Savage Frontier: Curse's routines (its flag is set too) with Gateway's differences.</summary>
    public bool Gtsf { get; init; }

    /// <summary>
    /// Curse's class table DS:3EBB (8 bytes, by class; <see cref="CotabAbilities.ClassLevelsDs"/>): the level from which
    /// a class gains no more Constitution hit points, read by <c>tpov_00e3:18d9</c>'s Constitution branch. On a CoK
    /// engine CoK's DS:3903 (<see cref="CokAbilities.ClassLevelsDs"/>, read by <c>tpov_00db:1743</c>). Null: not
    /// carried (a module imported without the table; Curse's own import always carries it), that branch does nothing
    /// (rule (b), module without the table).
    /// </summary>
    public byte[]? CotabClassLevels { get; set; }

    /// <summary>Curse's thief-skill recalculation <c>tpov_00fe:0aea</c> (GoldBox.Characters, reached through
    /// <see cref="Ecl.EclVm.CotabThiefSkills"/>), which the item handler's kinds 2 and 11 run; null = not carried (no Curse
    /// program attached; play attaches it), reported in <see cref="Diagnostics"/> and skipped (rule (b)).</summary>
    public Action<EclCharacter>? CotabThiefSkills { get; set; }

    /// <summary>Told of every <see cref="CotabRecalculate"/> call (ability, creature) before it runs; the oracle tests
    /// compare the calls with the program's (<c>CokS1OracleTests</c>). Null in play.</summary>
    public Action<int, EclCharacter>? RecalcObserver { get; set; }

    /// <summary>[Test seam] The recalculation is only told to <see cref="RecalcObserver"/>, not run (the oracle of
    /// <c>tpov_00db:01e9</c> traps <c>tpov_00db:1743</c>).</summary>
    internal bool CotabRecalcObservedOnly { get; set; }

    /// <summary><c>tpov_00e3:18d9(ability, c)</c> with this engine's class table and effect removal
    /// (<see cref="CotabAbilities.Recalculate"/>). A CoK engine (<see cref="Cok"/>) runs CoK's partner
    /// <c>tpov_00db:1743</c> (<see cref="CokAbilities.Recalculate"/>) with CoK's table DS:3903 in
    /// <see cref="CotabClassLevels"/>.</summary>
    public void CotabRecalculate(int ability, EclCharacter c)
    {
        RecalcObserver?.Invoke(ability, c);
        if (CotabRecalcObservedOnly)
            return;
        if (Cok)
            CokAbilities.Recalculate(ability, c, CotabClassLevels, this);
        else
            CotabAbilities.Recalculate(ability, c, CotabClassLevels, this);
    }

    /// <summary>
    /// Curse's trigger classes as <c>tpov_00e3:0414</c> runs them (each id through <c>tpov_00e3:027a</c>, in this order;
    /// classes 0 and above 0x17 run nothing). Read from the routine and confirmed under emulation (every class 0..255,
    /// <c>cotab_moves_oracle.py</c> "classes"). Unlike PoR's 0x2B1E4, the routine does not recalculate the creature for
    /// class 0x0B: Curse's attack calls the recalculation itself (<c>tpov_00ed:0c20</c>).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> CotabClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x25, 0x19, 0x47, 0x45],
        [2] = [0x4F, 0x50, 0x91, 0x39, 0x60, 0x7A, 0x7B],
        [3] = [0x40, 0x41, 0x42, 0x43, 0x46, 0x4F, 0x57],
        [4] = [0x1D, 0x06, 0x67, 0x4B, 0x4C, 0x86],
        [5] = [0x1C, 0x29, 0x68, 0x78, 0x65, 0x73, 0x74, 0x77, 0x5E, 0x75, 0x3C, 0x51, 0x52, 0x55, 0x82, 0x8F],
        [6] = [0x71, 0x3D, 0x0A, 0x14, 0x69, 0x6A, 0x70, 0x72, 0x76, 0x11, 0x5D, 0x65, 0x1C, 0x6E, 0x49, 0x52, 0x54, 0x81,
               0x85, 0x87, 0x3F],
        [7] = [0x33, 0x34, 0x35, 0x1F, 0x03, 0x1B, 0x88],
        [8] = [0x63, 0x52, 0x59, 0x48, 0x38],
        [9] = [0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x70, 0x7C, 0x7D, 0x3F, 0x81],
        [10] = [0x01, 0x02, 0x21, 0x24, 0x31, 0x06, 0x12, 0x1A, 0x4B, 0x4C],
        [11] = [0x21, 0x11, 0x08, 0x09, 0x2D, 0x2E, 0x1E, 0x07],
        [12] = EclPartyRules.CotabSaveTriggerEffects,
        [13] = [0x63, 0x64, 0x4B],
        [14] = [0x53, 0x58, 0x79, 0x56, 0x57, 0x5A, 0x7E, 0x80, 0x83, 0x84, 0x8B],
        [15] = [0x15, 0x1E, 0x0B, 0x0D, 0x4D],
        [16] = EclPartyRules.CotabHitTriggerEffects,
        [17] = [0x01, 0x02, 0x0B],
        [18] = [0x27, 0x2A, 0x3A],
        [19] = [0x62, 0x17, 0x48, 0x38, 0x0B],
        [20] = [0x32, 0x36],
        [21] = [0x23],
        [22] = [0x8A],
        [23] = [0x4A],
    };

    /// <summary>
    /// The Curse handlers that differ from PoR's (tpov_0064 routines); true when the id was handled here. Every other id
    /// runs PoR's handler on the Curse record layout.
    /// </summary>
    private bool CotabHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (Gtsf && GtsfHandler(id, c, node, removed)) // EffectHandlers.Gtsf.cs
            return true;
        if (CotabHighHandler(id, c, node, removed) || CotabTableHandler(id, c, node, removed))
            return true;
        switch (id)
        {
            // Empty in Curse (each entry is push bp / mov bp,sp / pop bp / retf 0Ah, read off DS:6FC4 after
            // tpov_0064:2ad8): Enlarge 0x0C, Friends 0x0E, Strength 0x26 and 0x92 change nothing themselves; the ability
            // they raise is recalculated by tpov_00e3:18d9 (the spells' routines and the effect removal call it,
            // docs/re/cotab-spells.md "Effect handlers"). PoR's 0xF115 / 0xF231 would rewrite Strength / Charisma here.
            case 0x05 or 0x0C or 0x0E or 0x10 or 0x13 or 0x18 or 0x26 or 0x37 or 0x5C or 0x7F or 0x8C or 0x92:
                return true;
            case 0x1C: // tpov_0064:073f Mirror Image (cotab-spells.md section 14)
                CotabMirrorImage(c, node);
                return true;
            case 0x20: // tpov_0064:089e Animated: PoR's 0xF776 with the old fighter level counted
            {
                byte param = node is { Length: > 3 } ? node[3] : (byte)0;
                if (node is { Length: > 4 })
                    node[4] = 0;
                if (Cells.Lock == 0)
                    InflictStatus(c, 6, EffectEvent.Collapses);
                c[Hostile] = (byte)(param >> 4);
                c[Auto] = 1;
                c[UndeadLevel] = 0;
                c[AttackLevel] = (byte)(c[FighterLevel] + c[CreatureField.LevelsOld + 2] * EclMemory.CotabSecondClassActive(c));
                c[MoveBase] = 0x0C;
                if (c[Npc] == AnimatedMember)
                    c[Npc] = 0;
                c[CreatureType] = 0;
                return true;
            }
            case 23: // tpov_0064:0583 Spiritual Hammer: PoR's 0xF43B with kind 0xA0 and Ready
                CotabSpiritualHammer(c, removed);
                return true;
            case 40: // tpov_0064:0c1d: the first cloud list's cloud ends (PoR's 0xF91E on Curse's nodes; Curse's cloud
                     // spells fill CotabClouds, FightSpells.CotabLow).
                return CotabCloudGone(CotabClouds, c, node);
            case 0x53 or 0x56 or 0x58 or 0x5A or 0x7E or 0x80 or 0x83 or 0x84:
                // the monsters' specials: DS:6FC4's entries set by tpov_00c2:658f (EffectHandlers.CotabSpecials.cs)
                return CotabSpecial(id, c, node);
            case >= 128 when node is not { Length: >= 0x3F }:
                // Curse's lists run ids 0x80–0x93 as effects (9-byte records); PoR's 128 and up are item handlers that
                // read the item's +0x3D: every one Curse sets is ported (EffectHandlers.CotabTable.cs)
                Diag($"Curse effect handler {id} (an effect, not an item): no such effect id"); // unreachable
                return true;
            case 91: // tpov_0064:1ab9 (PoR's 91 is Magic Missile's): the second cloud list's cloud ends
                CotabCloudGone(CotabClouds2, c, node);
                return true;
            case 4: // tpov_0064:015f (new): the current character's 0x14B bit 0 → attack − 7
                if (Current is { } c4 && (c4[CreatureField.CreatureTypeFlags] & 1) != 0)
                    F.AttackRoll -= 7;
                return true;
            case 20: // tpov_0064:0480 Resist Fire: PoR's 0xF33F, only when not run for a removal
                if (!removed && (F.DamageFlags & 1) != 0)
                {
                    F.PendingDamage = F.DamageCell(F.PendingDamage >> 1);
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
                     // +3 is the initiative in Curse too (tpov_00ed:27e4 zeroes it, tpov_008d:276d delays by it): a
                     // blinker is out of reach once its actions are over for the round.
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
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return true;
            case 54: // tpov_0064:1243 (new): element bit 0 → save + 2; else element bit 1 and the last save failed →
                     // damage × 2. The program tests DS:5D0B (the game-saved flag) here instead of DS:6FC2, which 50
                     // uses: fixed (docs/re/original-bugs.md "Curse effect 54").
                if ((F.DamageFlags & 1) != 0)
                    Cells.SaveRoll = (byte)(Cells.SaveRoll + 2);
                else if ((F.DamageFlags & 2) != 0 && Cells.SaveSucceeded == 0)
                    F.PendingDamage = F.DamageCell(F.PendingDamage << 1);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// <c>tpov_0064:0583</c>, Curse's Spiritual Hammer (PoR 0xF43B): the first item of type 0x14 with 0x31 = 0xF3 is
    /// looked for; removed → it leaves the list (<c>tpov_00ed:159c</c>). Not removed, none there and fewer than 16
    /// items (+0x14C): a new item (type 0x14, 0x30 = 0x14, 0x31 = 0xF3, 0x32 = 1, power 0x17, kind 0xA0; PoR 0x89) is
    /// appended (<c>:1690</c>) and Ready <c>tpov_00af:1ed6</c> runs, which tests the hands, slot and class of the
    /// current character (DS:6520, the caster; <see cref="ItemCommands.Ready"/>; kind 0x20 has no case in the item
    /// handler <c>tpov_00af:1b04</c>), then the message. Last the holder's stats are recalculated (<c>tpov_00ed:0c20</c>).
    /// <b>Original bug, fixed:</b> the program appends a copy of the new item and readies the original, which it then
    /// frees, so the hammer in the list is never readied (only Ready's refusal messages show). Here Ready works on the
    /// hammer in the list (<see cref="CotabHammerAsProgram"/> keeps the program's way for the oracle tests;
    /// docs/re/original-bugs.md).
    /// </summary>
    /// <summary>[Test seam] Ready readies a freed copy of the new hammer, as the program does (<see cref="CotabSpiritualHammer"/>).</summary>
    internal bool CotabHammerAsProgram { get; set; }

    private void CotabSpiritualHammer(EclCharacter c, bool removed)
    {
        var item = c.Items.FirstOrDefault(i => i[0x2E] == 0x14 && i[0x31] == 0xF3);
        if (removed && item is not null)
            c.Items.Remove(item);
        if (!removed && item is null && c[CreatureField.ItemCount] < 0x10)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = 0x14;
            it[0x30] = 0x14;
            it[0x31] = 0xF3;
            it[0x32] = 1;
            it[0x3D] = 0x17;
            it[0x3E] = 0xA0;
            c.Items.Add(it);
            if (Items is not null && (Current ?? c) is { } readier)
                ItemCommands.Ready(Items, readier, CotabHammerAsProgram ? (byte[])it.Clone() : it,
                    InCombat ? FightItemScreens.InFight : (byte)0, null);
            Emit(c, EffectEvent.GainsItem);
        }
        RecalculateStats(c);
    }

    /// <summary>[Test seam] PoR's and Curse's Mirror Image (handler 28) as the programs have it: no weapon hit is absorbed.</summary>
    public bool MirrorAsProgram { get; set; }

    /// <summary>[Test seam] Mirror Image's handler with the program's count (the original bug
    /// <see cref="CotabMirrorImage"/> fixes).</summary>
    public bool CotabMirrorAsProgram { get; set; }

    /// <summary>
    /// Handler 0x1C <c>tpov_0064:073f</c>, Mirror Image: Curse's spell (<c>tpov_00c2:2748</c>) packs the images in the
    /// param's high nibble and the casting level in the low one (for Dispel Magic). 1d(images + 1) above 1, without a
    /// spell (DS:6FB1 = 0) or with one aimed at one target (DS:6FB7 = 0): the attack is nullified, the image-lost message, and the
    /// param goes down by 1; at 0 the effect goes (<c>tpov_00e3:010a</c>). The program takes the 1 off the whole byte,
    /// so it eats the level nibble first and an image goes only every 16 hits or so: an original bug, fixed (an image
    /// is 16 off the param; the effect goes when no image is left; <see cref="CotabMirrorAsProgram"/>). The program also
    /// asks for a spell being cast, so a weapon always went through: fixed as in PoR, by Silver Blades' and Champions'
    /// test (<see cref="MirrorAsProgram"/>; docs/re/original-bugs.md).
    /// </summary>
    private void CotabMirrorImage(EclCharacter c, byte[]? node)
    {
        if (node is not { Length: > 3 })
            return;
        byte d = Dice(1, (byte)((node[3] >> 4) + 1));
        if (d <= 1 || (Cells.Spell == 0 ? MirrorAsProgram : Cells.MultiTarget != 0))
            return;
        Nullify(0);
        Emit(c, EffectEvent.LostImage);
        if (CotabMirrorAsProgram)
        {
            node[3]--;
            if (node[3] == 0)
                RemoveEffect(c, 0x1C);
        }
        else
        {
            node[3] = (byte)(node[3] - 0x10);
            if (node[3] >> 4 == 0)
                RemoveEffect(c, 0x1C);
        }
    }
}

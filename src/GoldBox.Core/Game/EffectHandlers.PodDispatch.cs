using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's effect class dispatch in tpov_00e2 (docs/re/pod-spells.md section 7): the class lists
// tpov_00e2:04dd, the per-id call :026d (Core's TriggerEffect: the effect on the creature, else an aura on a party
// member), the magic-resistance test :0406 and the immunity test :0487. The handler bodies (tpov_007c, the table
// DS:A7E6 + 4·id) are another lane's: they come in through PodHandler.
public sealed partial class EffectHandlers
{
    /// <summary>
    /// PoD: the effect handler call tpov_00e2:00bd(id, creature, node, removed) (PoD's handler table DS:A7E6 + 4·id, ids
    /// below 0x7F; DS:AE80 set routes it through [DS:A9E2] instead: DS:A7E6 + 4·0x7F, id 0x7F's slot, the item power
    /// handler, which Remove Curse tpov_00bb:3336 calls with the item as the record). The handler bodies are implemented by the
    /// PoD handler set (tpov_007c); null: no handler runs.
    /// </summary>
    public Action<byte, EclCharacter, byte[]?, bool>? PodHandler { get; set; }

    /// <summary>
    /// PoD tpov_00e2:04dd(class, var creature): the effect ids each class runs, in this order (each through
    /// <c>tpov_00e2:026d</c>, <see cref="TriggerEffect"/>); classes 0, 0x0D, 0x16, 0x17 and above 0x18 run nothing.
    /// Classes 6 and 9 first run the magic-resistance test (<see cref="PodMagicResistance"/>); class 6 last runs the
    /// immunity test <c>:0487</c> (<see cref="PodImmunity"/>). Confirmed under the oracle's trigger cases.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> PodClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x19, 0x45, 0x25],
        [2] = [0x56, 0x65, 0x66, 0x79, 0x41, 0x73, 0x20, 0x58],
        [3] = [0x40, 0x65, 0x66, 0x79, 0x41, 0x20, 0x68, 0x6C],
        [4] = [0x1D, 0x69, 0x78, 0x4B, 0x74],
        [5] = [0x1C, 0x29, 0x3C, 0x42, 0x43, 0x50, 0x51, 0x70, 0x52, 0x67, 0x7D],
        [6] = [0x0A, 0x11, 0x14, 0x1C, 0x3F, 0x39, 0x06, 0x28, 0x32, 0x36, 0x3D, 0x49, 0x4F, 0x5D, 0x62, 0x77],
        [7] = [0x03, 0x1B, 0x1F, 0x34, 0x35, 0x6A, 0x33],
        [8] = [0x38, 0x59, 0x64],
        [9] = [0x12, 0x1C, 0x28, 0x39, 0x3F, 0x4C, 0x4F, 0x5C, 0x5F, 0x7B],
        [10] = [0x01, 0x02, 0x1A, 0x21, 0x24, 0x31, 0x78],
        [11] = [0x04, 0x08, 0x09, 0x0D, 0x11, 0x1E, 0x21, 0x2D, 0x2E, 0x76, 0x47, 0x7A],
        [12] = [0x08, 0x09, 0x0A, 0x0D, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x32, 0x36, 0x3D, 0x5E, 0x61, 0x7E],
        [14] = [0x46, 0x53, 0x54, 0x55, 0x5A, 0x5B, 0x60, 0x3A, 0x75],
        [15] = [0x0B, 0x15, 0x1E, 0x44, 0x52],
        [16] = [0x19, 0x45, 0x25, 0x2F, 0x30, 0x59],
        [17] = [0x01, 0x0B],
        [18] = [0x4A, 0x27, 0x2A, 0x63],
        [19] = [0x0B, 0x17],
        [20] = [0x32, 0x36],
        [21] = [0x23],
        [24] = [0x64],
    };

    /// <summary>PoD: the class dispatch (tpov_00e2:04dd) in place of the other games' lists.</summary>
    private void PodTrigger(int trigger, EclCharacter c)
    {
        if (Dqk)
        {
            DqkTrigger(trigger, c); // 0x07202 (EffectHandlers.Dqk.cs)
            return;
        }
        if (trigger is 6 or 9)
            PodMagicResistance(c);
        if (PodClasses.TryGetValue(trigger, out var ids))
            foreach (var id in ids)
                TriggerEffect(c, id);
        if (trigger == 6)
            PodImmunity(c);
    }

    /// <summary>
    /// PoD tpov_00e2:0406(creature), the magic-resistance test: with record 0x1EB (unsigned) not 0 and an effect pending
    /// (DS:A7D1) or element bit 3 (DS:A7D2): 1d100 (after the casting level <c>tpov_00ec:2d90</c>(DS:A7D5, cap 0) of the
    /// current character) at most (11 − level) × 5 + 0x1EB (a signed word) → the damage DS:A7D8 = 0 and, unless the
    /// effect is 0x5B or 0x52, the effect DS:A7D1 = 0.
    /// </summary>
    private void PodMagicResistance(EclCharacter c)
    {
        int mr = c.Pools[0x1EB];
        if (mr == 0 || (Cells.PendingEffect == 0 && (F.DamageFlags & 8) == 0))
            return;
        byte level = CasterLevel?.Invoke(Cells.Spell) ?? 0;
        if (CasterLevel is null)
            Diag("PoD magic resistance without the casting level (FightSpells sets tpov_00ec:2d90): level 0");
        int chance = (short)((11 - level) * 5 + mr);
        if (Dice(1, 100) > chance)
            return;
        F.PendingDamage = 0;
        if (Cells.PendingEffect is not (0x5B or 0x52))
            Cells.PendingEffect = 0;
    }

    /// <summary>
    /// PoD tpov_00e2:0487(creature), class 6's last step: element bit 0x80 (DS:A7D2) with the record's bit 0x10 of 0x1A5,
    /// or element bit 0x40 with its bit 8 → the damage DS:A7D8 = 0 and the effect DS:A7D1 = 0. Bit 8 is immunity to death
    /// magic (element 0x40: Slay Living, Power Word Kill and the other death routines test it too); bit 0x10's element
    /// 0x80 is set by no spell routine but Cloudkill's terrain (DS:A7D2 := 0x88, pod-spells.md).
    /// </summary>
    private void PodImmunity(EclCharacter c)
    {
        byte flags = c.Pools[0x1A5];
        if (((F.DamageFlags & 0x80) != 0 && (flags & 0x10) != 0) || ((F.DamageFlags & 0x40) != 0 && (flags & 8) != 0))
        {
            F.PendingDamage = 0;
            Cells.PendingEffect = 0;
        }
    }
}

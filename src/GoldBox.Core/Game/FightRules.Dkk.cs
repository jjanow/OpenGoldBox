using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Death Knights of Krynn v1.10's fight rules on one creature where they are not Champions'.</summary>
public static partial class FightRules
{
    /// <summary>
    /// The movement <c>tpov_00cf:1241</c>, in half squares: the base (byte 0x2F), readied body armour by its weight
    /// (<c>:0246</c>), the load (<c>:03eb</c>: above 512 9, above 768 6, above 1024 3), effect 0x27 twice, 0x2A half, 9 twice;
    /// that is the record's movement; for the party's side the area's byte is added; the answer is twice that.
    /// </summary>
    public static byte DkkMovement(EclCharacter c, byte partyMove, BaseItemTable items) =>
        DkkMovement(c, partyMove, type => items[type, BaseItemTable.Slot]);

    /// <summary>The same routine for the recalculation (<see cref="CokRecalc"/>), which reads the slot of an item type from its
    /// own copy of the program's table.</summary>
    internal static byte DkkMovement(EclCharacter c, byte partyMove, Func<int, byte> slot)
    {
        c[Movement] = c[CreatureField.MovementBase];
        foreach (var it in c.Items)
        {
            if (it[CombatRules.ItemEquipped] == 0 || slot(it[0x2E]) != SlotBodyArmour)
                continue;
            int weight = it[0x37] | it[0x38] << 8;
            c[Movement] = weight < 0x97 ? c[CreatureField.MovementBase] : weight <= 399 ? (byte)9 : (byte)6;
            if (it[CombatRules.ItemPlus] != 0 && c[Movement] < 10)
                c[Movement] += 3;
        }
        StatRecalc.Encumbrance(c, c.Word(CreatureField.Encumbrance));
        if (c.HasEffect(0x27))
            c[Movement] = (byte)(c[Movement] << 1);
        if (c.HasEffect(0x2A))
            c[Movement] = (byte)(c[Movement] >> 1);
        if (c.HasEffect(9))
            c[Movement] = (byte)(c[Movement] << 1);
        return (byte)((c[Movement] + (c[Hostile] == 0 ? partyMove : 0)) << 1);
    }

    /// <summary>A Champions or a Death Knights record: the two programs' shared rules test the layout.</summary>
    internal static bool IsKrynnRecord(EclCharacter c) =>
        ReferenceEquals(c.Layout, CreatureLayout.Cok) || ReferenceEquals(c.Layout, CreatureLayout.Dkk);
}

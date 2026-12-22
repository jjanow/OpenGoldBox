using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Death Knights of Krynn v1.10's differences in the spell lists (tpov_00a3:0a4e and its helpers); the rest is CoK's by
// layout (74 memorised slots, book ids 1..0x72).
public static partial class CokSpellLists
{
    /// <summary>
    /// <c>tpov_00a3:0078</c>(id, record), levels signed, no second class. Classes 0 and 2: WIS at least 9 and cleric at least 1,
    /// knight at least 6 or paladin at least 9. 1: WIS at least 9 and ranger at least 8. 3: INT at least 9, and not a
    /// Kender (race 6) in armour in a fight with ranger below 9, and ranger at least 9 or magic-user at least 1. Others: false.
    /// </summary>
    private static bool DkkCanCast(byte castClass, KrynnRecord r, bool inFight)
    {
        int Level(int k) => S(r[CreatureField.Levels + k]);
        switch (castClass)
        {
            case 0 or 2:
                return r[CreatureField.Abilities + 2] >= 9 && (Level(0) >= 1 || Level(7) >= 6 || Level(3) >= 9);
            case 1:
                return r[CreatureField.Abilities + 2] >= 9 && Level(4) >= 8;
            case 3:
                if (r[CreatureField.Abilities + 1] < 9 || Level(4) < 9 && Level(5) < 1)
                    return false;
                bool armour = (r[CreatureField.ReadiedPointers + 8] | r[CreatureField.ReadiedPointers + 9]
                    | r[CreatureField.ReadiedPointers + 10] | r[CreatureField.ReadiedPointers + 11]) != 0;
                return !(r[CreatureField.Race] == 6 && armour && inFight && Level(4) < 9);
            default:
                return false;
        }
    }

    /// <summary><c>tpov_00a3:08a5</c>'s test: effect 0x10, or a cleric level above 0 with an item of class 12.</summary>
    private static bool DkkIdentifies(EclCharacter c, int itemClass) =>
        c.HasEffect(0x10) || S(c[CreatureField.Levels]) > 0 && itemClass == 12;
}

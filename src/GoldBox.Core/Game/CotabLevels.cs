using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Curse of the Azure Bonds v1.3's level rules on its 0x1A6-byte record (docs/re/cotab-spells.md §14).</summary>
public static class CotabLevels
{
    /// <summary>
    /// <c>tpov_00ed:3138</c>(creature, class): true when the race's level limit stops the class from rising. PoR's START
    /// 0x3AF7 (<see cref="LevelStats.RaceLimitStops"/>) on Curse's record: the level +0x109 + class (signed; 0 or below:
    /// no), the race +0x74, the current Strength +0x11. Dwarf (1), fighter (2): level 8 with Strength 17, or 7 below 17.
    /// Elf (2), fighter: 7; 6 with 17; 5 below 17. Gnome (3), fighter: 6; 5 below 18. Half-elf (4): cleric (0) 5;
    /// fighter 8; 7 with 17; 6 below 17. Halfling (5), fighter: 6; 5 with 17; 4 below 17. Every other race and class:
    /// no. The levels are tested for equality only, as read.
    /// </summary>
    public static bool RaceLimitStops(EclCharacter c, int cls)
    {
        var r = c.Record;
        int lvl = (sbyte)r[0x109 + cls];
        if (lvl <= 0)
            return false;
        byte str = r[0x11];
        return r[0x74] switch
        {
            1 => cls == 2 && ((lvl == 8 && str == 17) || (lvl == 7 && str < 17)),
            2 => cls == 2 && (lvl == 7 || (lvl == 6 && str == 17) || (lvl == 5 && str < 17)),
            3 => cls == 2 && (lvl == 6 || (lvl == 5 && str < 18)),
            4 => (cls == 0 && lvl == 5) || (cls == 2 && (lvl == 8 || (lvl == 7 && str == 17) || (lvl == 6 && str < 17))),
            5 => cls == 2 && (lvl == 6 || (lvl == 5 && str == 17) || (lvl == 4 && str < 17)),
            _ => false,
        };
    }
}

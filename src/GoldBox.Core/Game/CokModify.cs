using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's character-sheet rules where they differ from Curse's (<c>CotabModify</c>) and SotSB's
/// (<see cref="SotsbModify"/>). Only the Constitution HP adjustment is ported so far; Modify and Train themselves are
/// not (<c>tpov_00a4:4d9e</c>, docs/plan/lanes/s220-M.md).
/// </summary>
public static class CokModify
{
    /// <summary>
    /// <c>tpov_00a4:257c(class)</c> (effect handler 90): the Constitution HP adjustment by the current Con 0x19: 3 → −2;
    /// 4–6 → −1; 7–14 → 0; 15 → 1; 16 → 2; 17–19 → Con − 14 for a fighter, ranger or knight (<paramref name="cls"/> 2,
    /// 4, 7), else 2. Original bug (docs/re/original-bugs.md, CoK): Curse's <c>tpov_00a7:24ee</c> names the paladin (3)
    /// where CoK names the knight instead of adding it, so a CoK paladin with Con 17+ gets 2. We give classes 2, 3, 4
    /// and 7 Con − 14; <paramref name="faithfulConClasses"/> (FaithfulConClasses) keeps the program's 2, 4, 7.
    /// Death Knights (<c>tpov_00cf:3c02</c>) names all four. Other
    /// values leave the result unset: rule (b), 0 here. Oracle: <c>cok_map_oracle.py</c> "con", CokMapProgramTests.
    /// </summary>
    public static int ConAdjust(KrynnRecord r, int cls, bool faithfulConClasses = false) => r[F.Abilities + 4] switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        >= 7 and <= 14 => 0,
        15 => 1,
        16 => 2,
        >= 17 and <= 19 => cls is 2 or 4 or 7 || (cls == 3 && (!faithfulConClasses || r.Layout == CreatureLayout.Dkk)) ? r[F.Abilities + 4] - 14 : 2,
        _ => 0,
    };
}

using GoldBox.Core.Game;

namespace GoldBox.Client;

public sealed partial class SettingToggle
{
    /// <summary>The DIFFICULTY row's words: ORIGINAL (off) and SotSB's five levels, in the program's order.</summary>
    public static readonly string[] DifficultyWords = ["ORIGINAL", "NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION"];

    /// <summary>
    /// Option <see cref="ClientSettings.Difficulty"/> (docs/qol-plan.md lane G): ORIGINAL (off: PoR's own fights) or
    /// one of SotSB's levels, which scale a hostile monster's HP as it is loaded (NOVICE 1/2 … CHAMPION 3/2; VETERAN
    /// keeps it). Each change is saved; the next LOADMON reads it.
    /// </summary>
    public static SettingToggle Difficulty(ClientSettings settings, Action? saved = null) =>
        new("DIFFICULTY", DifficultyWords, () => settings.DifficultyChoice is { } l ? (int)l + 1 : 0, i =>
        {
            settings.DifficultyChoice = i == 0 ? null : (DifficultyLevel)(i - 1);
            (saved ?? settings.Save)();
        },
            ["SILVER BLADES' LEVELS: ENEMY HP X1/2,", "X3/4, X1, X5/4 OR X3/2 AS THEY LOAD"]);
}

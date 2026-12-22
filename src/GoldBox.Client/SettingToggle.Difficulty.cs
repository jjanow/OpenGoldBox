using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client;

public sealed partial class SettingToggle
{
    /// <summary>The DIFFICULTY row's words: the five levels, in the program's order (the old ORIGINAL word went in s207).</summary>
    public static readonly string[] DifficultyWords = ["NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION"];

    /// <summary>The running module's features (null: no game, the library): its <c>difficulty.default</c> is the row's
    /// level while none is chosen, and a module that forbids the level shows the row fixed. Set by the Client.</summary>
    public static Func<ModuleFeatures?> DifficultyModule { get; set; } = static () => null;

    /// <summary>The running game's own level where it has one (SotSB's and CoK's word $4CF4, PoD's global 0x26: the camp's Alter >
    /// LEVEL, <see cref="DifficultyRule"/>); null on PoR and Curse, whose level is the setting. Set by the Client.</summary>
    public static Func<DifficultyRule?> DifficultyGame { get; set; } = static () => null;

    /// <summary>
    /// The difficulty LEVEL (<see cref="ClientSettings.Difficulty"/>; the 1992 shell's Alter > LEVEL, standard): one of
    /// the five levels, which scale a hostile monster's HP as it is loaded (NOVICE 1/2 … CHAMPION 3/2; VETERAN keeps
    /// it) and give the party's to-hit a term (+2 … −2). Each change is saved; the next LOADMON reads it. With none
    /// chosen the row shows the module's default. Where the running module forbids the choice
    /// (<c>features.difficulty.allowed</c> false) the row shows its fixed level and does not step. The module is read
    /// each time the row is drawn or stepped (<see cref="DifficultyModule"/>), so a row built before a game is loaded
    /// follows the game: the words are the five levels, then the same five marked FIXED. On SotSB, CoK and PoD the row
    /// reads and sets the game's own level (<see cref="DifficultyGame"/>, the camp's Alter > LEVEL), so there is one
    /// value; the setting is left as it is there (those games start a new game at the module's <c>difficulty.default</c>
    /// and never read it).
    /// </summary>
    public static SettingToggle Difficulty(ClientSettings settings, Action? saved = null)
    {
        string[] words = [.. DifficultyWords, .. DifficultyWords.Select(w => $"{w} (FIXED)")];
        return new("DIFFICULTY", words, () =>
        {
            var features = DifficultyModule();
            if (features is { DifficultyAllowed: false })
                return DifficultyWords.Length + (int)features.DefaultLevel;
            if (DifficultyGame() is { } game)
                return (int)game.Get(); // SotSB / CoK / PoD: the game's own level, the one camp Alter > LEVEL shows
            return (int)(settings.DifficultyChoice ?? features?.DefaultLevel ?? DifficultyLevel.Veteran);
        }, i =>
        {
            if (DifficultyModule() is { DifficultyAllowed: false })
                return; // the module plays at one level: the row does not step
            if (DifficultyGame() is { } game)
            {
                // SotSB / CoK / PoD: the game's level (it goes with the save); the setting is not read by those games
                game.Set((DifficultyLevel)(i % DifficultyWords.Length));
                return;
            }
            settings.DifficultyChoice = (DifficultyLevel)(i % DifficultyWords.Length);
            (saved ?? settings.Save)();
        },
            ["ENEMY HP X1/2, X3/4, X1, X5/4 OR X3/2", "AS THEY LOAD; PARTY TO-HIT +2 TO -2"])
        {
            Explanation = "A HOSTILE MONSTER'S HP IS SCALED AS IT LOADS (NOVICE X1/2 ... CHAMPION X3/2) AND THE " +
                "PARTY'S TO-HIT GETS +2 ... -2. XP AND TREASURE STAY. VETERAN PLAYS AS POOL OF RADIANCE AND CURSE " +
                "DID. THE LEVEL GOES WITH THE SAVE; A NEW GAME STARTS AT THE MODULE'S DEFAULT. A MODULE MAY FIX IT " +
                "(MARKED FIXED).",
        };
    }
}

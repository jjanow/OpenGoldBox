using GoldBox.Core.Game;
using GoldBox.Data.Module;

namespace GoldBox.Client;

public sealed partial class ClientSettings
{
    /// <summary>
    /// The difficulty LEVEL (the 1992 shell's Alter > LEVEL, standard in every game, s193; docs/plan/options-survey.md
    /// section 2.3), key <c>"Difficulty"</c>: <c>"novice"</c>, <c>"squire"</c>, <c>"veteran"</c>, <c>"adept"</c> or
    /// <c>"champion"</c>; null (default) = the running module's <c>difficulty.default</c> (VETERAN unless the module
    /// says otherwise). PoR's and Curse's fights read it at each LOADMON (<see cref="EncounterHost.Difficulty"/>, through
    /// <see cref="DifficultyFor"/>); SotSB and PoD keep their own cells. It travels with the game: a Save writes the
    /// level into the engine save's <c>qol</c> section <c>difficulty</c>, a Load sets it from there (a save without the
    /// section, or with an unknown word, keeps the current setting: user, s77), a new game starts at the module's
    /// default. Changed on the OPTIONS page's DIFFICULTY row or camp Alter's LEVEL. The old word <c>"original"</c>
    /// (before s207) and any unknown word read as the module's default; the file is not rewritten for it.
    /// </summary>
    public string? Difficulty { get; set; }

    /// <summary>The chosen level; null = none chosen (the module's default; also <c>"original"</c> and unknown words).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DifficultyLevel? DifficultyChoice
    {
        get => ParseDifficulty(Difficulty);
        set => Difficulty = value is { } l ? DifficultyWord(l) : null;
    }

    /// <summary>The level play uses on a module with <paramref name="features"/>: the chosen one where the module allows a
    /// choice, else (or with none chosen) its <c>difficulty.default</c>. Never null.</summary>
    public DifficultyLevel DifficultyFor(ModuleFeatures features) =>
        features.Level(DifficultyChoice ?? features.DefaultLevel);

    /// <summary>The settings word of a level.</summary>
    public static string DifficultyWord(DifficultyLevel level) => level.ToString().ToLowerInvariant();

    /// <summary>The engine save's <c>qol</c> section key of the level.</summary>
    public const string DifficultySection = "difficulty";

    /// <summary>The section a Save writes: <c>{"level": "squire"}</c>, or null (no section) while no level is chosen
    /// (the module's default).</summary>
    public System.Text.Json.Nodes.JsonNode? WriteDifficulty() =>
        DifficultyChoice is { } l ? new System.Text.Json.Nodes.JsonObject { ["level"] = DifficultyWord(l) } : null;

    /// <summary>
    /// A Load: the save's level becomes the setting, saved. A save with no section (older, converted from an original
    /// file, or made at the module's default) or with no known word keeps the current setting (user, s77); the old
    /// word <c>"original"</c> (saves before s207) sets the module's default.
    /// </summary>
    public void ReadDifficulty(System.Text.Json.Nodes.JsonNode? section, Action? saved = null)
    {
        string? word = section is System.Text.Json.Nodes.JsonObject o && o["level"] is System.Text.Json.Nodes.JsonValue v
            && v.TryGetValue<string>(out var w) ? w : null;
        var level = ParseDifficulty(word);
        if (level is null && !string.Equals(word, "original", StringComparison.OrdinalIgnoreCase))
            return;
        if (level == DifficultyChoice)
            return;
        DifficultyChoice = level;
        (saved ?? Save)();
    }

    /// <summary>A new game (no save behind it): it starts at the module's <c>difficulty.default</c> (s207), so the
    /// chosen level is cleared (saved when it changes).</summary>
    public void ResetDifficulty(Action? saved = null)
    {
        if (DifficultyChoice is null)
            return;
        DifficultyChoice = null;
        (saved ?? Save)();
    }

    /// <summary>A level from its settings word (null for <c>"original"</c> or anything unknown, numbers included).</summary>
    public static DifficultyLevel? ParseDifficulty(string? word) =>
        word is not null && !word.Any(char.IsDigit) && Enum.TryParse<DifficultyLevel>(word, ignoreCase: true, out var l)
            && Enum.IsDefined(l) ? l : null;
}

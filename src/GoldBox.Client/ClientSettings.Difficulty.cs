using GoldBox.Core.Game;

namespace GoldBox.Client;

public sealed partial class ClientSettings
{
    /// <summary>
    /// Option, off = original (<c>"original"</c>, docs/qol-plan.md lane G): SotSB's difficulty level for PoR's fights,
    /// key <c>"Difficulty"</c>: <c>"original"</c> (PoR has no level), <c>"novice"</c>, <c>"squire"</c>,
    /// <c>"veteran"</c>, <c>"adept"</c> or <c>"champion"</c>. Read at each LOADMON (<see cref="EncounterHost.Difficulty"/>).
    /// It travels with the game, as SotSB keeps it in the save: a Save writes it into the engine save's <c>qol</c>
    /// section <c>difficulty</c>, a Load sets it from there (a save without the section, or with an unknown word, keeps
    /// the current setting: user, s77). Changed on the OPTIONS page's DIFFICULTY row or, while not original, camp
    /// Alter's LEVEL entry; an unknown word in the settings reads as original.
    /// </summary>
    public string Difficulty { get; set; } = "original";

    /// <summary>The difficulty as a level (null = original, also for an unknown word).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DifficultyLevel? DifficultyChoice
    {
        get => ParseDifficulty(Difficulty);
        set => Difficulty = DifficultyWord(value);
    }

    /// <summary>The settings word of a level (<c>"original"</c> for null).</summary>
    public static string DifficultyWord(DifficultyLevel? level) => level?.ToString().ToLowerInvariant() ?? "original";

    /// <summary>The engine save's <c>qol</c> section key of the level.</summary>
    public const string DifficultySection = "difficulty";

    /// <summary>The section a Save writes: <c>{"level": "squire"}</c>, or null (no section) when the option is off.</summary>
    public System.Text.Json.Nodes.JsonNode? WriteDifficulty() =>
        DifficultyChoice is { } l ? new System.Text.Json.Nodes.JsonObject { ["level"] = DifficultyWord(l) } : null;

    /// <summary>
    /// A Load: the save's level becomes the setting, saved. A save with no section (older, converted from an original
    /// file, or made with the option off) or with no known word keeps the current setting (user, s77);
    /// <c>"original"</c> in the section sets the option off.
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

    /// <summary>A level from its settings word (null for <c>"original"</c> or anything unknown, numbers included).</summary>
    public static DifficultyLevel? ParseDifficulty(string? word) =>
        word is not null && !word.Any(char.IsDigit) && Enum.TryParse<DifficultyLevel>(word, ignoreCase: true, out var l)
            && Enum.IsDefined(l) ? l : null;
}

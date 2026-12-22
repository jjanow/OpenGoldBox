namespace GoldBox.Characters;

/// <summary>
/// The canonical names of the enumerations a character uses (docs/character-format.md "Terms"). They are AD&amp;D and
/// Gold Box rules terms; each codec maps its game's codes onto them.
/// </summary>
public static class CharacterTerms
{
    /// <summary>Every race any Gold Box game has (PoR codes 0..7; later games add more).</summary>
    public static IReadOnlyList<string> Races { get; } =
        ["monster", "dwarf", "elf", "gnome", "half-elf", "halfling", "half-orc", "human",
         // Krynn
         "silvanesti-elf", "qualinesti-elf", "kagonesti-elf", "half-qualinesti-elf", "mountain-dwarf", "hill-dwarf",
         "kender",
         // Buck Rogers
         "terran", "martian", "venusian", "mercurian", "tinker", "desert-runner"];

    /// <summary>Base classes, in PoR's level-slot order (record 0x96..0x9D), then the later games' classes.</summary>
    public static IReadOnlyList<string> Classes { get; } =
        ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "monk",
         "knight",
         // Buck Rogers
         "rocketjock", "medic", "warrior", "engineer", "rogue"];

    public static IReadOnlyList<string> Alignments { get; } =
        ["lawful-good", "lawful-neutral", "lawful-evil", "neutral-good", "true-neutral", "neutral-evil",
         "chaotic-good", "chaotic-neutral", "chaotic-evil"];

    /// <summary>PoR's status codes 0..8 (record 0x10C) in order.</summary>
    public static IReadOnlyList<string> Statuses { get; } =
        ["okay", "animated", "removed", "fled", "unconscious", "dying", "dead", "petrified", "gone"];

    public static IReadOnlyList<string> Genders { get; } = ["male", "female"];

    /// <summary>Money kinds; PoR has the first seven.</summary>
    public static IReadOnlyList<string> Money { get; } =
        ["copper", "silver", "electrum", "gold", "platinum", "gems", "jewelry", "steel", "bronze", "credits"];

    /// <summary>The Knights of Solamnia's orders (Champions of Krynn codes 1..3).</summary>
    public static IReadOnlyList<string> KnightOrders { get; } = ["crown", "sword", "rose"];

    /// <summary>The gods a Krynn cleric serves (Champions of Krynn codes 1..7).</summary>
    public static IReadOnlyList<string> Deities { get; } =
        ["paladine", "majere", "kiri-jolith", "mishakal", "sirrion", "reorx", "shinare"];

    /// <summary>The robes of the Krynn magic-users' orders (Champions of Krynn codes 1..3).</summary>
    public static IReadOnlyList<string> Robes { get; } = ["white", "red", "black"];

    public static string Name(IReadOnlyList<string> terms, int code) =>
        code >= 0 && code < terms.Count ? terms[code] : $"code-{code}";

    /// <summary>The code of <paramref name="name"/> in <paramref name="terms"/> (or a <c>code-N</c> name); -1 when
    /// unknown.</summary>
    public static int Code(IReadOnlyList<string> terms, string? name)
    {
        if (name is null)
            return -1;
        for (int i = 0; i < terms.Count; i++)
            if (terms[i] == name)
                return i;
        return name.StartsWith("code-", StringComparison.Ordinal) && int.TryParse(name.AsSpan(5), out int n) ? n : -1;
    }
}

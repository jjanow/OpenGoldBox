using GoldBox.Core.Ecl;

namespace GoldBox.Core.Shell;

/// <summary>What creation takes from a game: its lists (the names are content), its dice and its roster.</summary>
public sealed record CreateRules
{
    public required IReadOnlyList<string> Races { get; init; }
    public required Action<int> PickRace { get; init; }
    public required IReadOnlyList<string> Genders { get; init; }
    public required Action<int> PickGender { get; init; }

    /// <summary>The classes the race may take, then the pick's index in them.</summary>
    public required Func<IReadOnlyList<string>> Classes { get; init; }
    public required Action<int> PickClass { get; init; }

    /// <summary>The deities the class may serve (CoK's cleric, between class and alignment), then the pick's index in
    /// them; null or an empty list: not asked.</summary>
    public Func<IReadOnlyList<string>>? Deities { get; init; }
    public Action<int>? PickDeity { get; init; }

    /// <summary>The deity is asked after the alignment, which decides the choice (Dark Queen); false: before it (CoK).</summary>
    public bool DeityAfterAlignment { get; init; }

    /// <summary>The alignments the class may have, then the pick's index in them.</summary>
    public required Func<IReadOnlyList<string>> Alignments { get; init; }
    public required Action<int> PickAlignment { get; init; }

    public required Action Roll { get; init; }

    /// <summary>The character as rolled so far.</summary>
    public required Func<EclCharacter> Character { get; init; }
    public required Func<EclCharacter, ShellSheet> Sheet { get; init; }

    /// <summary>The game's own check of a typed name (asked again when it fails), or null: any name.</summary>
    public Func<string, bool>? NameAccepted { get; init; }
    public required Action<string> SetName { get; init; }

    /// <summary>The game's portrait pick, between the name and the icon (PoR), or null.</summary>
    public Action<EclCharacter>? Portrait { get; init; }

    /// <summary>The game's own icon pick in place of the shell's editor (Dark Queen's icons are whole pictures, one number), or null: <see cref="ShellIcon"/>.</summary>
    public Action<EclCharacter>? Icon { get; init; }

    /// <summary>The icon is chosen (on the record <see cref="Character"/> gave).</summary>
    public Action<EclCharacter>? IconDone { get; init; }

    /// <summary>Writes the character to the game's roster.</summary>
    public required Action Save { get; init; }
}

/// <summary>
/// The shell's character creation (backlog step 18b; <c>docs/reference-experience.md</c> "Town"): race, gender, class, the
/// deity where the game asks one (CoK) and alignment, each a page of its own; the roll on the character page until it is taken; the name; the portrait where the
/// game has one; the icon (<see cref="ShellIcon"/>); SAVE. EXIT on a list leaves without a character. The new character
/// goes to the roster, never straight into the party.
/// </summary>
public static class ShellCreate
{
    public const string PickRace = "PICK RACE", PickGender = "PICK GENDER", PickClass = "PICK CLASS",
        PickAlignment = "PICK ALIGNMENT", PickDeity = "PICK DEITY", RollAgain = "ROLL AGAIN? ";

    /// <summary>The last question.</summary>
    public static string SaveQuestion(string name) => "SAVE " + name.ToUpperInvariant() + "? ";

    /// <summary>True when a character was written.</summary>
    public static bool Run(IShellUi ui, CreateRules rules)
    {
        if (ui.PickPage(PickRace, rules.Races) is not { } race)
            return false;
        rules.PickRace(race);
        if (ui.PickPage(PickGender, rules.Genders) is not { } gender)
            return false;
        rules.PickGender(gender);
        if (ui.PickPage(PickClass, rules.Classes()) is not { } cls)
            return false;
        rules.PickClass(cls);
        if (!rules.DeityAfterAlignment && !Deity())
            return false;
        if (ui.PickPage(PickAlignment, rules.Alignments()) is not { } alignment)
            return false;
        rules.PickAlignment(alignment);
        if (rules.DeityAfterAlignment && !Deity())
            return false;
        EclCharacter c;
        do
        {
            rules.Roll();
            c = rules.Character();
        }
        while (ui.SheetQuestion(c, rules.Sheet(c), RollAgain));
        string name;
        do
            name = ui.InputText(ShellModify.NamePrompt, EclCharacter.MaxNameLength);
        while (name.Trim().Length == 0 || rules.NameAccepted?.Invoke(name) == false);
        rules.SetName(name);
        c = rules.Character();
        rules.Portrait?.Invoke(c);
        if (rules.Icon is { } icon)
            icon(c);
        else
            ShellIcon.Run(ui, c);
        rules.IconDone?.Invoke(c);
        c = rules.Character();
        if (!ui.SheetQuestion(c, rules.Sheet(c), SaveQuestion(c.Name)))
            return false;
        rules.Save();
        return true;

        bool Deity()
        {
            if (rules.Deities?.Invoke() is not { Count: > 0 } deities)
                return true;
            if (ui.PickPage(PickDeity, deities) is not { } deity)
                return false;
            rules.PickDeity?.Invoke(deity);
            return true;
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Shell;

/// <summary>What renaming needs from the game (<see cref="ShellRename"/>).</summary>
public sealed class RenameRules
{
    /// <summary>The character renamed.</summary>
    public required EclCharacter Who { get; init; }
    public required IEnumerable<EclCharacter> Party { get; init; }

    /// <summary>The file name the game's roster gives a name (no extension). Names that give the same one share a file, so two
    /// members never get one.</summary>
    public required Func<string, string> Stem { get; init; }

    /// <summary>Whether the roster holds a character under this name's file, asked only when that is not the old name's own.</summary>
    public required Func<string, bool> InRoster { get; init; }

    /// <summary>The game's own test of a new character's name; null: none.</summary>
    public Func<string, bool>? Accepts { get; init; }

    /// <summary>The new name is on the record: what the front end keeps by name follows (old, new).</summary>
    public Action<string, string>? Renamed { get; init; }
}

/// <summary>
/// NEW NAME FOR CHARACTER (ours, user reports ALL-Q8; no 1992 hall has it for a character that has played): the current
/// member's name, typed as creation's is (<see cref="EclCharacter.MaxNameLength"/> letters, in capitals). A name another member
/// has, or whose roster file holds another character, is refused, so a later REMOVE writes over nobody. The file the character
/// may have in the roster under the old name stays: the roster loses no one. Saved games hold the party by slot, not by name.
/// </summary>
public static class ShellRename
{
    public const string Prompt = "NEW NAME: ";

    /// <summary>Asks for the name and gives it; the line to show, or null when nothing was typed (or the same name).</summary>
    public static string? Run(IShellUi ui, RenameRules r)
    {
        string name = ui.InputText(Prompt, EclCharacter.MaxNameLength).Trim().ToUpperInvariant();
        string old = r.Who.Name;
        if (name.Length == 0 || name == old)
            return null;
        if (Refusal(r, name) is { } no)
            return no;
        r.Who.Name = name;
        r.Renamed?.Invoke(old, name);
        return $"{old.Trim()} IS NOW {name}.";
    }

    /// <summary>Why <paramref name="name"/> can't be taken, or null.</summary>
    public static string? Refusal(RenameRules r, string name)
    {
        string stem = r.Stem(name);
        if (stem.Length == 0 || r.Accepts?.Invoke(name) == false)
            return "THAT NAME CAN'T BE USED.";
        foreach (var m in r.Party)
            if (!ReferenceEquals(m, r.Who) && (m.Name.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)
                || r.Stem(m.Name).Equals(stem, StringComparison.OrdinalIgnoreCase)))
                return $"TOO CLOSE TO {m.Name.Trim()}'S NAME.";
        return !stem.Equals(r.Stem(r.Who.Name), StringComparison.OrdinalIgnoreCase) && r.InRoster(name)
            ? "THE ROSTER HAS SOMEONE OF THAT NAME." : null;
    }
}

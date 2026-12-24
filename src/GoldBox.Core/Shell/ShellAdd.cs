using GoldBox.Core.Ecl;

namespace GoldBox.Core.Shell;

/// <summary>One character Add can take: its name, a note beside it (a saved game's letter, the game it comes from; empty:
/// none) and its load by the game's own routine (null: the file is gone; an <see cref="AddRefusedException"/> says why it
/// cannot be read). <paramref name="Imported"/>: a character manager row brought from another game (the game before it), not
/// this game's own.</summary>
public sealed record AddRow(string Name, string Note, Func<EclCharacter?> Load, bool Imported = false)
{
    /// <summary>The row as shown: the name, then the note from the seventeenth cell, 38 cells at most.</summary>
    public string Shown
    {
        get
        {
            var s = Note.Length == 0 ? Name : (Name.Length > 15 ? Name[..15] : Name).PadRight(16) + Note;
            return s.Length > 38 ? s[..38] : s;
        }
    }
}

/// <summary>One answer of ADD FROM WHERE: its name on the page and the characters it has now.</summary>
public sealed record AddSource(string Name, Func<IReadOnlyList<AddRow>> Rows);

/// <summary>What a game's join test made of a picked character: whether it joined, the refusal's words (null: none), and
/// whether the party takes nobody more (the list ends).</summary>
public readonly record struct AddOutcome(bool Joined, string? Refusal, bool Full);

/// <summary>A picked character cannot be read: the message says why, Add goes on.</summary>
public sealed class AddRefusedException(string message) : Exception(message);

/// <summary>What a game brings to the shell's Add.</summary>
public sealed class AddRules
{
    /// <summary>The sources in the page's order: this game's roster first, the character manager last.</summary>
    public required IReadOnlyList<AddSource> Sources { get; init; }

    /// <summary>The game's join test and, when it passes, its join.</summary>
    public required Func<EclCharacter, AddOutcome> Join { get; init; }

    /// <summary>A message to the player (a refusal, an empty source).</summary>
    public required Action<string> Say { get; init; }
}

/// <summary>
/// The shell's ADD CHARACTER (backlog step 18b; docs/reference-experience.md "Training hall"): ADD FROM WHERE?, a page of the
/// sources the game takes characters from (a single source is not asked for), then that source's list until EXIT or a full party. A character that joined is
/// marked "* " and not taken twice; one refused stays on the list. The characters stay where they came from.
/// </summary>
public static class ShellAdd
{
    /// <summary>
    /// The sources a module allows (backlog step 18c, the manifest's <c>features.characterImport</c>): all of them, or with
    /// <paramref name="characterImport"/> false the first, the game's own roster, and the character manager with only this
    /// game's characters (no other game's roster, no imported row; user, s206). With no manager ADD FROM WHERE is not asked.
    /// </summary>
    public static IReadOnlyList<AddSource> Allowed(IReadOnlyList<AddSource> sources, bool characterImport)
    {
        if (characterImport || sources.Count <= 1)
            return sources;
        List<AddSource> kept = [sources[0]];
        if (sources.Skip(1).FirstOrDefault(x => x.Name == Manager) is { } manager)
            kept.Add(manager with { Rows = () => [.. manager.Rows().Where(r => !r.Imported)] });
        return kept;
    }

    public const string Question = "ADD FROM WHERE?", Prompt = "ADD A CHARACTER: ", AddWord = "ADD", ExitWord = "EXIT", Mark = "* ";

    /// <summary>The sources' names: the games', Hillsfar's and the character manager's.</summary>
    public const string Pool = "POOL OF RADIANCE", Curse = "CURSE OF THE AZURE BONDS", Gateway = "GATEWAY TO THE SAVAGE FRONTIER", Secret = "SECRET OF THE SILVER BLADES",
        Pools = "POOLS OF DARKNESS", Krynn = "CHAMPIONS OF KRYNN", DeathKnights = "DEATH KNIGHTS OF KRYNN", Hillsfar = "HILLSFAR", Manager = "CHARACTER MANAGER";

    public const string Nobody = "NO CHARACTERS THERE";

    /// <summary>Ours: the programs refuse a pick into a full party without a word (cotab-start-menu.md section 4, "none
    /// for a full party") and end the list; the shell says why (s211 Curse check F4).</summary>
    public const string PartyFull = "THE PARTY IS FULL";

    public static void Run(IShellUi ui, AddRules rules)
    {
        int s = 0;
        if (rules.Sources.Count > 1)
        {
            if (ui.PickPage(Question, [.. rules.Sources.Select(x => x.Name)]) is not int picked)
                return;
            s = picked;
        }
        var rows = rules.Sources[s].Rows();
        if (rows.Count == 0)
        {
            rules.Say(Nobody);
            return;
        }
        var joined = new bool[rows.Count];
        int row = 0;
        while (ui.RosterPage(new ShellListPage(Prompt, [.. rows.Select((r, i) => joined[i] ? Mark + r.Shown : r.Shown)], [AddWord]) { Row = row })
               is { Word: 0, Row: int lit })
        {
            row = lit;
            if (joined[row])
                continue;
            EclCharacter? c;
            try
            {
                c = rows[row].Load();
            }
            catch (AddRefusedException e)
            {
                rules.Say(e.Message);
                continue;
            }
            if (c is null)
                continue;
            var outcome = rules.Join(c);
            joined[row] = outcome.Joined;
            if (outcome.Refusal is { Length: > 0 } why)
                rules.Say(why);
            else if (!outcome.Joined && outcome.Full)
                rules.Say(PartyFull);
            if (outcome.Full)
                return;
        }
    }
}

namespace GoldBox.Core.Shell;

/// <summary>The shell's training hall entries, in the hall's order (<see cref="ShellHall.Words"/>).</summary>
public enum HallEntry { Create, Add, Remove, Modify, Rename, Train, ChangeClass, View, Delete, Load, Save, Begin, Exit }

/// <summary>How the hall ended: the party set out (BEGIN, or a load that starts the game) or the player quit.</summary>
public enum HallEnd { Begun, Quit }

/// <summary>
/// What the shell's training hall works on (backlog step 18b, merge step 11; docs/plan/one-engine-survey.md section
/// 2.12): which entries the game offers now and each entry's routine. The routines are each game's rules (creation,
/// training, the class change, the roster's add and remove, the saves); the hall asks only for the entry.
/// </summary>
public sealed class HallRules
{
    /// <summary>Whether the game offers <paramref name="entry"/> now (its enabled rule: a current member, the hall's
    /// training flag); asked before each menu.</summary>
    public required Func<HallEntry, bool> Offered { get; init; }

    /// <summary>Before each menu: the game's own work on each pass (its enabled bytes written).</summary>
    public Action? Before { get; init; }

    /// <summary>After every answer, before its routine: the entry picked, or null for an answer that is none (Escape, a key
    /// no entry has; not the hidden key). The games' saved flag clears here (every answer but SAVE and EXIT).</summary>
    public Action<HallEntry?>? Picked { get; init; }

    public Action? Create { get; init; }
    /// <summary>ADD: from this module or another game ("add from where"; the game's roster and the character manager's
    /// importers).</summary>
    public Action? Add { get; init; }
    public Action? Remove { get; init; }
    public Action? Modify { get; init; }
    /// <summary>NEW NAME (ours, <see cref="ShellRename"/>): offered by <see cref="CanRename"/>, never asked of
    /// <see cref="Offered"/> (the programs have no such command).</summary>
    public Action? Rename { get; init; }
    /// <summary>Whether there is a current member to rename, one of the player's own (an NPC keeps its name).</summary>
    public Func<bool>? CanRename { get; init; }
    public Action? Train { get; init; }
    /// <summary>HUMAN CHANGE CLASS (the 1992 halls'; null where the rules have none).</summary>
    public Action? ChangeClass { get; init; }
    public Action? View { get; init; }
    /// <summary>DELETE: the current member leaves the party for good. The roster keeps every character (s193): the
    /// programs' roster-file erase is not followed.</summary>
    public Action? Delete { get; init; }
    public Action? Load { get; init; }
    public Action? Save { get; init; }

    /// <summary>BEGIN: true when the party sets out (the game's own test: a party, the end-game flag ...).</summary>
    public Func<bool>? Begin { get; init; }

    /// <summary>EXIT: true when the player quits (the game's questions: quit, quit unsaved, save first).</summary>
    public Func<bool>? Exit { get; init; }

    /// <summary>After each routine: the hall's end when the routine ended it (a load that starts the loaded game), else
    /// null.</summary>
    public Func<HallEnd?>? Ended { get; init; }

    /// <summary>A member key's answer on the hall's list (<see cref="ShellMenuKeys.Members"/>): the front end's own code,
    /// which it applies to its party.</summary>
    public Action<int>? MemberKey { get; init; }

    /// <summary>The front end's hidden key (the programs' J: free training with the program's word); null: none. It is no
    /// entry: <see cref="Picked"/> is not called, the routine clears the game's saved flag itself where the game does
    /// (PoR's and Curse's DOS J do, the Amiga's J does not).</summary>
    public Action? HiddenKey { get; init; }

    /// <summary>The prompt over the list, asked before each menu (a notice an entry left, else the hall's prompt).</summary>
    public Func<string?>? Prompt { get; init; }
}

/// <summary>
/// The shell's training hall and party creation menu (backlog step 18b, merge step 11; docs/plan/one-engine-survey.md
/// section 2.12; <c>docs/reference-experience.md</c> "Training hall / party creation"): the 1992 games' hall CREATE ADD
/// REMOVE MODIFY TRAIN (HUMAN CHANGE CLASS) VIEW DELETE LOAD SAVE BEGIN EXIT as a list under the party, asked through
/// <see cref="IShellUi"/> on every game; the member keys pick the current member on it; the list opens on the entry
/// last picked. Which entries are offered and what each does are the game's rules (<see cref="HallRules"/>).
/// </summary>
public static class ShellHall
{
    /// <summary>The hall's words, one per <see cref="HallEntry"/> (TotSF's and DQK's hall, in the shell's order).</summary>
    public static readonly IReadOnlyList<string> Words =
    [
        "CREATE CHARACTER", "ADD CHARACTER", "REMOVE CHARACTER", "MODIFY CHARACTER",
        "NEW NAME FOR CHARACTER", "TRAIN CHARACTER", "HUMAN CHANGE CLASS", "VIEW CHARACTER", "DELETE CHARACTER", "LOAD SAVED GAME", "SAVE CURRENT GAME",
        "BEGIN ADVENTURING", "EXIT",
    ];

    /// <summary>The hall's prompt.</summary>
    public const string Prompt = "CHOOSE A FUNCTION";

    /// <summary>The entries offered now, in the hall's order: the game's rule, and only entries the game has a routine
    /// for (EXIT and BEGIN always have one).</summary>
    public static IReadOnlyList<HallEntry> Offered(HallRules rules) =>
        [.. Enum.GetValues<HallEntry>().Where(e => Has(rules, e)
            && (e == HallEntry.Rename ? rules.CanRename?.Invoke() == true : rules.Offered(e)))];

    private static bool Has(HallRules r, HallEntry e) => e switch
    {
        HallEntry.Create => r.Create is not null,
        HallEntry.Add => r.Add is not null,
        HallEntry.Remove => r.Remove is not null,
        HallEntry.Modify => r.Modify is not null,
        HallEntry.Rename => r.Rename is not null,
        HallEntry.Train => r.Train is not null,
        HallEntry.ChangeClass => r.ChangeClass is not null,
        HallEntry.View => r.View is not null,
        HallEntry.Delete => r.Delete is not null,
        HallEntry.Load => r.Load is not null,
        HallEntry.Save => r.Save is not null,
        _ => true,
    };

    /// <summary>
    /// The hall until the party sets out or the player quits: the offered entries as a list (<paramref name="words"/>,
    /// one per <see cref="HallEntry"/>; null: <see cref="Words"/>), the member keys, the hidden key, each entry's routine,
    /// then the list again. Escape runs nothing (the hall is left by BEGIN or EXIT only).
    /// </summary>
    public static HallEnd Run(IShellUi ui, HallRules rules, IReadOnlyList<string>? words = null)
    {
        if (words is null || words.Count != Words.Count)
            words = Words;
        HallEntry? last = null;
        while (true)
        {
            rules.Before?.Invoke();
            var offered = Offered(rules);
            int lit = last is { } l ? offered.ToList().IndexOf(l) : -1;
            var a = ui.VerticalMenu(rules.Prompt?.Invoke() ?? Prompt, [.. offered.Select(e => words[(int)e])],
                new ShellMenuKeys { Members = true, Lit = lit >= 0 ? lit : null, Hidden = rules.HiddenKey is not null });
            if (ShellMenuKeys.IsMember(a, out int code))
            {
                rules.MemberKey?.Invoke(code);
                continue;
            }
            if (a == ShellMenuKeys.HiddenAnswer)
            {
                // not an entry: no Picked (the games differ on whether it clears their saved flag; the routine does)
                rules.HiddenKey?.Invoke();
                continue;
            }
            if (a is not int i || i < 0 || i >= offered.Count)
            {
                rules.Picked?.Invoke(null);
                continue;
            }
            var entry = offered[i];
            last = entry;
            rules.Picked?.Invoke(entry);
            switch (entry)
            {
                case HallEntry.Begin:
                    if (rules.Begin?.Invoke() ?? true)
                        return HallEnd.Begun;
                    break;
                case HallEntry.Exit:
                    if (rules.Exit?.Invoke() ?? true)
                        return HallEnd.Quit;
                    break;
                default:
                    Routine(rules, entry)?.Invoke();
                    break;
            }
            if (rules.Ended?.Invoke() is { } end)
                return end;
        }
    }

    private static Action? Routine(HallRules r, HallEntry e) => e switch
    {
        HallEntry.Create => r.Create,
        HallEntry.Add => r.Add,
        HallEntry.Remove => r.Remove,
        HallEntry.Modify => r.Modify,
        HallEntry.Rename => r.Rename,
        HallEntry.Train => r.Train,
        HallEntry.ChangeClass => r.ChangeClass,
        HallEntry.View => r.View,
        HallEntry.Delete => r.Delete,
        HallEntry.Load => r.Load,
        HallEntry.Save => r.Save,
        _ => null,
    };
}

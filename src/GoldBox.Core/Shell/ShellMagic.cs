using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's Magic works on (backlog step 18b, merge step 4; docs/plan/one-engine-survey.md section 2.7): the
/// game's own commands on its records and spell lists (PoR, Curse and SotSB: <see cref="CampSpells"/> /
/// <see cref="CampCast"/> through the Client's camp screens; Pools of Darkness: <see cref="PodCampSpells"/>).
/// </summary>
public sealed class MagicRules
{
    public Action? Cast { get; init; }
    public Action? Memorize { get; init; }
    public Action? Scribe { get; init; }
    public Action? Display { get; init; }

    /// <summary>REST (the rest for preparation); true when the rest ended the camp (interrupted).</summary>
    public Func<bool>? Rest { get; init; }

    /// <summary>Whether REST is on the line this round (PoD leaves it out where the rest encounter is certain, as its
    /// camp menu; the others always offer it).</summary>
    public Func<bool> RestOffered { get; init; } = () => true;

    /// <summary>A member key's answer (<see cref="ShellMenuKeys.Members"/>): the front end's own code.</summary>
    public Action<int>? MemberKey { get; init; }

    /// <summary>
    /// The ruleset's own commands (backlog step 4 G6: "ruleset-only commands added to the shell through the profile";
    /// Krynn's MOONS, <see cref="CokMoonsShell"/>), on the line before EXIT in place of REST: the line has 40 columns,
    /// and Magic's REST is the camp's own REST one menu up. Default: none.
    /// </summary>
    public IReadOnlyList<ShellRulesetCommand> Ruleset { get; init; } = [];
}

/// <summary>A ruleset-only shell command (<see cref="MagicRules.Ruleset"/>): its word, its hotkey (the word's first
/// letter is often taken: MOONS beside MEMORIZE) and what it does.</summary>
public sealed record ShellRulesetCommand(string Word, char Hotkey, Action Run);

/// <summary>
/// The shell's Magic (backlog step 18b, merge step 4): the line CAST MEMORIZE SCRIBE DISPLAY REST EXIT (every game's: PoR
/// 0x18C22, Curse, SotSB <c>tpov_00e1:1757</c>, PoD <c>tpov_006b:10ac</c>, the 1992 games') asked through
/// <see cref="IShellUi"/>, the member keys picking the current member on it, each command the game's rule
/// (<see cref="MagicRules"/>). After a command the line comes back with that command lit (SotSB's and PoD's, now every
/// game's). The spell lists the commands show are the shell's list page (<see cref="ChooseSpell"/>) on PoD; the Client's
/// camp keeps its own list page until the View / Items merge (step 9).
/// </summary>
public static class ShellMagic
{
    public enum Entry { Cast, Memorize, Scribe, Display, Rest, Exit }

    /// <summary>The 1992 games' Magic words.</summary>
    public static readonly IReadOnlyList<string> Words = ["CAST", "MEMORIZE", "SCRIBE", "DISPLAY", "REST", "EXIT"];

    /// <summary>The entries offered this round: every one, REST when the game offers it and no ruleset command
    /// takes its place.</summary>
    public static IReadOnlyList<Entry> Offered(MagicRules rules) =>
        [.. Enum.GetValues<Entry>().Where(e => e != Entry.Rest || rules.Ruleset.Count == 0 && rules.RestOffered())];

    /// <summary>
    /// Magic until EXIT, Escape or a rest that ends the camp: the line (<paramref name="words"/>, one per
    /// <see cref="Entry"/>; null: <see cref="Words"/>), each command, then the line again with it lit. True: the rest
    /// ended the camp.
    /// </summary>
    public static bool Run(IShellUi ui, MagicRules rules, IReadOnlyList<string>? words = null)
    {
        if (words is null || words.Count != Words.Count)
            words = Words;
        Entry? lit = null;
        int litExtra = -1;
        var extras = rules.Ruleset;
        while (true)
        {
            var offered = Offered(rules);
            var shown = offered.Select(e => words[(int)e]).ToList();
            int exitAt = offered.Count - 1; // the ruleset's words sit from here, EXIT after them
            shown.InsertRange(exitAt, extras.Select(x => x.Word));
            int at = litExtra >= 0 ? exitAt + litExtra : lit is { } l ? offered.ToList().IndexOf(l) : -1;
            var a = ui.MenuLine(null, shown, new ShellMenuKeys
            {
                Members = true,
                Lit = at > 0 ? at : null,
                Hotkeys = string.Concat(shown.Select((w, k) =>
                    k >= exitAt && k < exitAt + extras.Count ? extras[k - exitAt].Hotkey : char.ToUpperInvariant(w[0]))),
            });
            if (ShellMenuKeys.IsMember(a, out int code))
            {
                rules.MemberKey?.Invoke(code);
                continue;
            }
            if (a is not int i || i < 0 || i >= shown.Count)
                return false;
            litExtra = i >= exitAt && i < exitAt + extras.Count ? i - exitAt : -1;
            if (litExtra >= 0)
            {
                extras[litExtra].Run();
                continue;
            }
            if (i > exitAt)
                i -= extras.Count;
            lit = offered[i];
            switch (offered[i])
            {
                case Entry.Cast:
                    rules.Cast?.Invoke();
                    break;
                case Entry.Memorize:
                    rules.Memorize?.Invoke();
                    break;
                case Entry.Scribe:
                    rules.Scribe?.Invoke();
                    break;
                case Entry.Display:
                    rules.Display?.Invoke();
                    break;
                case Entry.Rest:
                    if (rules.Rest?.Invoke() == true)
                        return true;
                    break;
                default:
                    return false;
            }
        }
    }

    /// <summary>The spell list's word by what the list is for (the 1992 games' and PoD's <c>tpov_00bb:0123</c> words).</summary>
    public enum ListAction { Show, Cast, Memorize, Scribe, Learn, Keep }

    /// <summary>The list's word (Show: the list is only looked at).</summary>
    public static string Word(ListAction a) => a switch
    {
        ListAction.Cast => "CAST",
        ListAction.Memorize => "MEMORIZE",
        ListAction.Scribe => "SCRIBE",
        ListAction.Learn => "LEARN",
        ListAction.Keep => "KEEP",
        _ => "OK",
    };

    /// <summary>The list's prompt: "SPELLS OK?" for the pending list (Keep), else "CHOOSE SPELL:" (none for Show).</summary>
    public static string? Prompt(ListAction a) => a switch
    {
        ListAction.Keep => "SPELLS OK?",
        ListAction.Show => null,
        _ => "CHOOSE SPELL:",
    };

    /// <summary>A row's text: the spell's name, " (n)" for a count above one, " *" when pending; a level heading row
    /// before it is the front end's (the rows keep <see cref="CampSpellRow.HeadingLevel"/>).</summary>
    public static string RowText(CampSpellRow r, Func<int, string> name) =>
        $"{name(r.Spell)}{(r.Count > 1 ? $" ({r.Count})" : "")}{(r.Pending ? " *" : "")}";

    /// <summary>
    /// The shell's spell list: <paramref name="rows"/> on the list page with the action's word (Escape or Exit: none).
    /// Returns the row picked (the lit row; the first when none is lit), or null when the player left. With
    /// <see cref="ListAction.Show"/> the answer is only that the list was seen.
    /// </summary>
    public static int? ChooseSpell(IShellUi ui, IReadOnlyList<CampSpellRow> rows, Func<int, string> name, ListAction action)
    {
        if (rows.Count == 0)
            return null;
        var a = ui.ListPage(Prompt(action), [.. rows.Select(r => RowText(r, name))], [Word(action)]);
        return a is { Word: 0 } pick ? pick.Row ?? 0 : null;
    }

    /// <summary>
    /// The shell's spell list on a full page (merge step 9: the Client's camp lists, View's SPELLS): the title (the
    /// member's name and the list's words), a heading row before each level's first spell (<paramref name="heading"/>; null:
    /// none), the rows of <see cref="RowText"/>, the action's word (none for <see cref="ListAction.Show"/>), the front
    /// end's EXIT; opens on <paramref name="row"/> (the row of <paramref name="rows"/>) and hands back the row it leaves
    /// lit. Returns the row picked, or null when the player left or only looked.
    /// </summary>
    public static int? ChooseSpell(IShellUi ui, IReadOnlyList<CampSpellRow> rows, Func<int, string> name, ListAction action,
        string? title, Func<int, string>? heading, ref int row, IReadOnlyList<string>? notes = null)
    {
        if (rows.Count == 0)
            return null;
        var shown = new List<string>();
        var headings = new HashSet<int>();
        var spellOf = new List<int>(); // the row of `rows` each shown row is (−1: a heading)
        foreach (var (r, i) in rows.Select((r, i) => (r, i)))
        {
            if (heading is not null && r.HeadingLevel is { } level)
            {
                headings.Add(shown.Count);
                shown.Add(heading(level));
                spellOf.Add(-1);
            }
            shown.Add(RowText(r, name));
            spellOf.Add(i);
        }
        int start = Math.Max(0, spellOf.IndexOf(Math.Clamp(row, 0, rows.Count - 1)));
        var a = ui.ListPage(new ShellListPage(title, shown, action == ListAction.Show ? [] : [Word(action)])
        {
            Row = start,
            Headings = headings,
            Notes = notes,
        });
        if (a?.Row is int lit && lit >= 0 && lit < spellOf.Count)
            row = spellOf[lit] >= 0 ? spellOf[lit] : spellOf.Skip(lit).FirstOrDefault(x => x >= 0);
        if (action == ListAction.Show || a is not { Word: 0, Row: int at } || at < 0 || at >= spellOf.Count || spellOf[at] < 0)
            return null;
        return spellOf[at];
    }

    /// <summary>DISPLAY (the 1992 games', merge step 9): the party's spells and conditions as a page of rows (member names
    /// as headings) with the front end's EXIT alone.</summary>
    public static void Display(IShellUi ui, string? title, IReadOnlyList<string> rows, IReadOnlySet<int>? headings = null) =>
        ui.ListPage(new ShellListPage(title, rows, []) { Headings = headings });
}

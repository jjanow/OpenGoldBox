namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's camp works on (backlog step 18b, merge step 6; docs/plan/one-engine-survey.md section 2.3): the
/// front end's Save, Load and View, the shell's Magic, Rest, Alter and FIX with the game's rules behind them.
/// </summary>
public sealed class CampRules
{
    /// <summary>SAVE: the front end's save (the slot, the writer and its quit question).</summary>
    public Action? Save { get; init; }

    /// <summary>
    /// LOAD (the 1992 games' camp LOAD, DQK): loads another saved game in place of this one. The front end picks the save
    /// and hands the game over; true when the camp ends with it (a front end may also leave by its own way). Null: no
    /// LOAD here (the front end cannot load from the camp, or the module forbids it).
    /// </summary>
    public Func<bool>? Load { get; init; }

    /// <summary>Whether a game was saved in this camp (LOAD asks first when not).</summary>
    public Func<bool> Saved { get; init; } = () => false;

    /// <summary>VIEW: the front end's character view.</summary>
    public Action? View { get; init; }

    /// <summary>MAGIC: the shell's Magic (<see cref="ShellMagic"/>) on the game's rules; true when its rest ended the camp.</summary>
    public Func<bool>? Magic { get; init; }

    /// <summary>REST: the rest for preparation; true when it was interrupted (the camp ends).</summary>
    public Func<bool>? Rest { get; init; }

    /// <summary>ALTER: the shell's Alter (<see cref="ShellAlter"/>).</summary>
    public Action? Alter { get; init; }

    /// <summary>FIX: the shell's FIX (<see cref="ShellFix"/>); true when its rest was interrupted.</summary>
    public Func<bool>? Fix { get; init; }

    /// <summary>Whether REST and FIX are on the line this round (Pools of Darkness leaves both out where its rest
    /// encounter is certain, <c>tpov_006b:2829</c>; PoR, Curse and SotSB the same 1992 rule on their own cells,
    /// <see cref="Game.CampRest.RestOffered"/>). Default: always.</summary>
    public Func<bool> RestOffered { get; init; } = () => true;

    /// <summary>True once the game has ended (Save's quit question answered yes): the camp is not asked again.</summary>
    public Func<bool> Ended { get; init; } = () => false;

    /// <summary>A member key's answer (<see cref="ShellMenuKeys.Members"/>): the front end's own code.</summary>
    public Action<int>? MemberKey { get; init; }

    /// <summary>
    /// The ruleset's own camp commands (backlog step 4 G6: "ruleset-only commands added to the shell through the
    /// profile"; Krynn's MOONS, <see cref="CokMoonsShell"/>), on the line before EXIT. Default: none.
    /// </summary>
    public IReadOnlyList<ShellRulesetCommand> Ruleset { get; init; } = [];
}

/// <summary>A ruleset-only shell command (<see cref="CampRules.Ruleset"/>): its word, its hotkey (the word's first
/// letter is often taken: MOONS beside MAGIC) and what it does.</summary>
public sealed record ShellRulesetCommand(string Word, char Hotkey, Action Run);

/// <summary>
/// The shell's camp (backlog step 18b, merge step 6): the 1992 games' Encamp line SAVE LOAD VIEW MAGIC REST ALTER FIX EXIT
/// (DQK's words, TotSF's order; <c>docs/reference-experience.md</c> "Encamp") on every game, asked through
/// <see cref="IShellUi"/>, the member keys picking the current member on it. After a command the line comes back with
/// that command lit. The camp ends with EXIT, Escape, a rest (REST, Magic's REST or FIX's) that was interrupted, or a
/// LOAD that took.
/// </summary>
public static class ShellCamp
{
    public enum Entry { Save, Load, View, Magic, Rest, Alter, Fix, Exit }

    /// <summary>The 1992 games' Encamp words.</summary>
    public static readonly IReadOnlyList<string> Words = ["SAVE", "LOAD", "VIEW", "MAGIC", "REST", "ALTER", "FIX", "EXIT"];

    /// <summary>
    /// LOAD's question while the game is not saved in this camp (the 1992 LOAD replaces the running game): DQK's
    /// <see cref="Rules1992.CampRules1992.LoadUnsaved"/> in the shell's case.
    /// </summary>
    public static readonly string LoadQuestion = Rules1992.CampRules1992.LoadUnsaved.ToUpperInvariant();

    /// <summary>The entries offered this round, in the line's order (the whole line is 40 columns: no room for more).</summary>
    public static IReadOnlyList<Entry> Offered(CampRules rules)
    {
        bool rest = rules.RestOffered();
        return [.. Enum.GetValues<Entry>().Where(e => e switch
        {
            Entry.Load => rules.Load is not null,
            Entry.Rest => rest,
            Entry.Fix => rest && rules.Fix is not null,
            _ => true,
        })];
    }

    /// <summary>The words of <see cref="Offered"/>, the ruleset's commands (<see cref="CampRules.Ruleset"/>) before EXIT.
    /// With a ruleset command the line runs past 40 columns: how a front end fits it is its own [?].</summary>
    public static IReadOnlyList<string> WordsOf(CampRules rules)
    {
        var words = Offered(rules).Select(e => Words[(int)e]).ToList();
        words.InsertRange(words.Count - 1, rules.Ruleset.Select(r => r.Word));
        return words;
    }

    /// <summary>The camp until it ends; true when a rest was interrupted (an encounter follows).</summary>
    public static bool Run(IShellUi ui, CampRules rules)
    {
        Entry? lit = null;
        ShellRulesetCommand? litExtra = null;
        var extras = rules.Ruleset;
        while (!rules.Ended())
        {
            var offered = Offered(rules);
            var words = WordsOf(rules);
            int exitAt = offered.Count - 1; // the ruleset's words sit from here, EXIT after them
            int at = litExtra is { } x ? exitAt + extras.ToList().IndexOf(x)
                : lit is { } l ? offered.ToList().IndexOf(l) : -1;
            var a = ui.MenuLine(null, words, new ShellMenuKeys
            {
                Members = true,
                Lit = at > 0 ? at : null,
                Hotkeys = string.Concat(words.Select((w, k) => k >= exitAt && k < exitAt + extras.Count ? extras[k - exitAt].Hotkey : w[0])),
            });
            if (ShellMenuKeys.IsMember(a, out int code))
            {
                rules.MemberKey?.Invoke(code);
                continue;
            }
            if (a is not int i || i < 0 || i >= words.Count)
                return false;
            if (i >= exitAt && i < exitAt + extras.Count)
            {
                litExtra = extras[i - exitAt];
                lit = null;
                litExtra.Run();
                continue;
            }
            if (i > exitAt)
                i -= extras.Count;
            litExtra = null;
            lit = offered[i];
            switch (offered[i])
            {
                case Entry.Save:
                    rules.Save?.Invoke();
                    break;
                case Entry.Load:
                    if (Rules1992.CampRules1992.AskBeforeLoad(partyExists: true, rules.Saved()) && !ui.YesNo(LoadQuestion))
                        break;
                    if (rules.Load!())
                        return false;
                    break;
                case Entry.View:
                    rules.View?.Invoke();
                    break;
                case Entry.Magic:
                    if (rules.Magic?.Invoke() == true)
                        return true;
                    break;
                case Entry.Rest:
                    if (rules.Rest?.Invoke() == true)
                        return true;
                    break;
                case Entry.Alter:
                    rules.Alter?.Invoke();
                    break;
                case Entry.Fix:
                    if (rules.Fix?.Invoke() == true)
                        return true;
                    break;
                default:
                    return false;
            }
        }
        return false;
    }
}

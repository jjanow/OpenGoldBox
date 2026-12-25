namespace GoldBox.Core.Shell;

/// <summary>A word of the shell's adventure menu (<see cref="ShellAdventure"/>).</summary>
public enum AdventureCommand
{
    Area,
    Cast,
    View,
    Encamp,
    Search,
    Look,
    Inv,
    Save,
}

/// <summary>
/// What a game allows on the adventure menu (<see cref="ShellAdventure"/>): the words its overland line keeps, INV's list
/// and SAVE. What each word does stays the game's rule (the area loop's Area, Search, Look and Encamp; the front end's
/// Cast and View).
/// </summary>
public sealed class AdventureRules
{
    /// <summary>The party travels an overland map now (PoR: DS:49FA 2–4; PoD: game mode 3 with $0024 ≠ 0).</summary>
    public Func<bool> Overland { get; init; } = static () => false;

    /// <summary>The words the game's overland line keeps (null: every word, as in the 3D view).</summary>
    public IReadOnlySet<AdventureCommand>? OverlandCommands { get; init; }

    /// <summary>The place has no area map in the original's own line either (Gateway's overland, <c>tpov_00a3:0905</c>): no AREA.</summary>
    public Func<bool> NoArea { get; init; } = static () => false;

    /// <summary>
    /// INV's list: the party's special items (DQK's INV, DQK file 0x43CA1, docs/re/rules-1992.md "INV"). DQK keeps them
    /// as party-wide flag bytes that scripts set, not as item records; <see cref="ShellAdventure.SpecialItemList"/> is its
    /// rule. Null: the module has none, so the line has no INV. PoR, Curse, SotSB and PoD have no such flags, so none of
    /// the four brings a list.
    /// </summary>
    public Func<IReadOnlyList<string>>? SpecialItems { get; init; }

    /// <summary>SAVE straight from the adventure menu (MC's SAVE): false where the module forbids saving anywhere, or
    /// where the front end has nowhere to save.</summary>
    public bool Save { get; init; } = true;
}

/// <summary>
/// The shell's adventure menu (backlog step 18b, merge step 12; docs/plan/one-engine-survey.md section 2.2;
/// docs/reference-experience.md "Adventure menu"): AREA CAST VIEW ENCAMP SEARCH LOOK INV SAVE on every game, each word
/// offered by the game's rules (<see cref="AdventureRules"/>). The programs' own command lines (PoR DS:04B6, Curse's,
/// SotSB's, PoD DS:2F3A) are no longer read for it: their six words are this line's first six on every game.
/// </summary>
/// <remarks>
/// No MOVE: every module walks on the arrows at the line (user, s156: "the line has no MOVE word", after the last Gold
/// Box game); the 1992 list's MOVE also would not fit the 40 columns beside SAVE. The line is read by the explore screen
/// itself (the arrows walk, the member keys pick, the automap and journal open while it waits), so it is no
/// <see cref="IShellUi.MenuLine(string?, IReadOnlyList{string})"/> question; what a word opens asks through
/// <see cref="IShellUi"/> (INV here, SAVE the front end's save page).
/// </remarks>
public static class ShellAdventure
{
    /// <summary>The words in their order.</summary>
    public static readonly IReadOnlyList<AdventureCommand> Order =
    [
        AdventureCommand.Area, AdventureCommand.Cast, AdventureCommand.View, AdventureCommand.Encamp,
        AdventureCommand.Search, AdventureCommand.Look, AdventureCommand.Inv, AdventureCommand.Save,
    ];

    /// <summary>The row's width in characters.</summary>
    public const int Width = 40;

    /// <summary>PoR's overland line: the 3D line without AREA (DS:04DF, the DS:04B6 string without its first word).</summary>
    public static readonly IReadOnlySet<AdventureCommand> PorOverland = new HashSet<AdventureCommand>
    {
        AdventureCommand.Cast, AdventureCommand.View, AdventureCommand.Encamp, AdventureCommand.Search,
        AdventureCommand.Look, AdventureCommand.Inv, AdventureCommand.Save,
    };

    /// <summary>PoD's overland line: ENCAMP only (<c>tpov_0068:0214</c> mode 3 with $0024: entries 0 Move and 4 Encamp;
    /// read s186), with the shell's SAVE.</summary>
    public static readonly IReadOnlySet<AdventureCommand> PodOverland = new HashSet<AdventureCommand>
    {
        AdventureCommand.Encamp, AdventureCommand.Inv, AdventureCommand.Save,
    };

    /// <summary>The word shown for <paramref name="command"/>. Every word is taken by its first letter but SAVE:
    /// S is SEARCH's, and SAVE's key is F5 (decided s77).</summary>
    public static string Word(AdventureCommand command) => command switch
    {
        AdventureCommand.Area => "AREA",
        AdventureCommand.Cast => "CAST",
        AdventureCommand.View => "VIEW",
        AdventureCommand.Encamp => "ENCAMP",
        AdventureCommand.Search => "SEARCH",
        AdventureCommand.Look => "LOOK",
        AdventureCommand.Inv => "INV",
        AdventureCommand.Save => "SAVE",
        _ => throw new ArgumentOutOfRangeException(nameof(command)),
    };

    /// <summary>
    /// The words offered now, in order: on an overland only those its line keeps; INV only with a list; SAVE when
    /// allowed. A word that would run past <see cref="Width"/> is left off (INV first, so SAVE stays).
    /// </summary>
    public static IReadOnlyList<AdventureCommand> Line(AdventureRules rules)
    {
        bool overland = rules.Overland();
        var line = new List<AdventureCommand>();
        foreach (var c in Order)
        {
            if (overland && rules.OverlandCommands is { } kept && !kept.Contains(c))
                continue;
            if (c == AdventureCommand.Area && rules.NoArea())
                continue;
            if (c == AdventureCommand.Inv && rules.SpecialItems is null)
                continue;
            if (c == AdventureCommand.Save && !rules.Save)
                continue;
            line.Add(c);
        }
        if (Columns(line) > Width)
            line.Remove(AdventureCommand.Inv);
        return line;
    }

    /// <summary>The words of <paramref name="line"/>.</summary>
    public static string[] Words(IReadOnlyList<AdventureCommand> line) => [.. line.Select(Word)];

    /// <summary>The columns the words take, one space between them.</summary>
    public static int Columns(IReadOnlyList<AdventureCommand> line) =>
        line.Count == 0 ? 0 : line.Sum(c => Word(c).Length) + line.Count - 1;

    /// <summary>The command of a shown word, or null.</summary>
    public static AdventureCommand? Of(string word) =>
        Order.Cast<AdventureCommand?>().FirstOrDefault(c => Word(c!.Value) == word);

    /// <summary>
    /// INV: the party's special items on a text page under <see cref="InvPrompt"/>, shown until a key; nothing to list: a
    /// line in the text window. DQK's INV (file 0x43CA1) is a view too: its list page has only EXIT and the pick is ignored.
    /// </summary>
    public static void Inv(IShellUi ui, IReadOnlyList<string> items)
    {
        if (items.Count == 0)
        {
            ui.Print(NoItems, true);
            ui.Pause(900);
            return;
        }
        ui.TextPage([InvPrompt, "", .. items]);
    }

    /// <summary>
    /// DQK's INV list (file 0x43CA1): special item k (0 to <paramref name="names"/>.Count − 1) is held when game byte
    /// <paramref name="firstByte"/> + k is nonzero (DQK: bytes 0x6F–0x96, 40 items, names at DS:78C8); the held items'
    /// names in k order.
    /// </summary>
    public static IReadOnlyList<string> SpecialItemList(Func<int, int> gameByte, IReadOnlyList<string> names, int firstByte)
    {
        var held = new List<string>();
        for (var k = 0; k < names.Count; k++)
            if (gameByte(firstByte + k) != 0)
                held.Add(names[k]);
        return held;
    }

    /// <summary>INV's heading.</summary>
    public const string InvPrompt = "SPECIAL ITEMS";

    /// <summary>INV's line with nothing to list.</summary>
    public const string NoItems = "The party has no special items.";
}

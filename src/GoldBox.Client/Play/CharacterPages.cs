using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// The shell's character pages (<see cref="IShellUi.PickPage"/>, <see cref="IShellUi.RosterPage"/>, <see cref="IShellUi.SheetQuestion"/>,
/// <see cref="IShellUi.ModifyPage"/>, <see cref="IShellUi.IconMenu"/>) as the requests the party menu screen draws and
/// answers (<see cref="GoldBox.Client.Screens.PartyMenuScreen"/>; over a running game as its overlay), for every game.
/// </summary>
public static class CharacterPages
{
    private static readonly IReadOnlyList<string> YesNo = ["YES", "NO"];

    public static int? Pick(Func<PlayerRequest, object?> ask, string title, IReadOnlyList<string> rows) =>
        ask(new PickRequest(rows, ["SELECT", "EXIT"], 1) { Column = 3, Title = title })
            is ListAnswer { Action: PickRequest.RowChosen or 0 } a && a.Row < rows.Count ? a.Row : null;

    /// <summary>The roster page's rows on the screen: rows 2 to 22 of the frame.</summary>
    public const int RosterFirstRow = 2, RosterRows = 21;

    /// <summary>Add's list of characters: paged by NEXT / PREV between the page's words and EXIT.</summary>
    public static ShellListAnswer? Roster(Func<PlayerRequest, object?> ask, MenuHighlight? highlight, ShellListPage page)
    {
        int exit = page.Words.Count;
        IReadOnlyList<string> words = [.. page.Words, ShellAdd.ExitWord];
        var rows = page.Rows.Select(r => r.ToUpperInvariant()).ToList();
        var list = new ListRequest([], rows, words, exit, FirstRow: RosterFirstRow)
        {
            Selected = page.Row,
            RowActions = Enumerable.Range(0, exit).ToHashSet(),
            Paging = new ListPaging("NEXT", "PREV", RosterRows, exit),
            Spell = new SpellPageLayout("", 15, "") { CentredTitle = true, HintInFrame = true, Prompt = page.Prompt },
        };
        highlight?.ListEntered(page.Row, rows.Count);
        return ask(new PickRequest(rows, words, exit) { Prompt = page.Prompt, List = list }) is ListAnswer a
            && a.Action is PickRequest.RowChosen or >= 0 && a.Action != exit && a.Row >= 0 && a.Row < rows.Count
            ? new ShellListAnswer(a.Action == PickRequest.RowChosen ? 0 : a.Action, a.Row)
            : null;
    }

    public static bool SheetQuestion(Func<PlayerRequest, object?> ask, EclCharacter member, ShellSheet sheet, string question) =>
        ask(new SheetRequest(member, YesNo) { Page = sheet, Prompt = question, Lit = 0 }) is 0;

    public static ShellModifyAnswer Modify(Func<PlayerRequest, object?> ask, ShellModifyPage page) =>
        ask(new ModifyRequest(page)) is ShellModifyAnswer a ? a : new(ModifyKey.Exit);

    public static int? Icon(Func<PlayerRequest, object?> ask, ShellIconPage page) =>
        ask(new IconRequest(page, page.Words) { Hotkeys = page.Hotkeys, Lit = page.Lit, CancelAction = IconRequest.Escape }) is int i && i >= 0 ? i : null;

    public static bool IconQuestion(Func<PlayerRequest, object?> ask, ShellIconPage page, string question) =>
        ask(new IconRequest(page, YesNo) { Prompt = question, Lit = 1 }) is 0;
}

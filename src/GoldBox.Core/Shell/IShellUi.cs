using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// The questions the one shell asks the player (backlog step 18b, merge step 1; docs/plan/one-engine-survey.md section 5):
/// the text window, the menu line, a vertical menu, a list page, the member pick, an amount, yes / no, a typed line and a
/// full-screen text page. Called on the game's logic thread; every call may wait for the player.
/// </summary>
/// <remarks>
/// Shaped on PoD's player (<c>GoldBox.Data.Pod.IPodPlayer</c>, which extends it and answers every member through its own
/// calls). The Client's <c>Dialog</c> answers it for PoR, Curse and SotSB. The flows merged in steps 2–15 ask through this
/// interface only, so one flow runs on both stacks until step 14 leaves one host. Answers: an index counts from 0; null
/// means the player left (Escape, the pad's B, Exit) where the front end has such an answer.
/// </remarks>
public interface IShellUi
{
    /// <summary>Text into the text window, the window cleared first when <paramref name="clearFirst"/>.</summary>
    void Print(string text, bool clearFirst);

    /// <summary>A wait for any key.</summary>
    void WaitKey();

    /// <summary>A pause of <paramref name="milliseconds"/> (a message's time on the screen).</summary>
    void Pause(int milliseconds);

    /// <summary>The menu line on the bottom row (<paramref name="prompt"/>, then the words): the word's index, or null.</summary>
    int? MenuLine(string? prompt, IReadOnlyList<string> words);

    /// <summary>
    /// The menu line with the menu's own answers for the arrow keys and Confirm (<paramref name="keys"/>; the rest-time
    /// menu's Add / Subtract on Up / Down, its word moves on Left / Right): the word's index, a key's answer, or null.
    /// A front end without such keys answers as <see cref="MenuLine(string?, IReadOnlyList{string})"/>.
    /// </summary>
    int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys) => MenuLine(prompt, words);

    /// <summary>A vertical menu in the text window under <paramref name="prompt"/>: the item's index, or null.</summary>
    int? VerticalMenu(string? prompt, IReadOnlyList<string> items);

    /// <summary>
    /// The vertical menu with the menu's own key answers (<paramref name="keys"/>: the lit item, the member keys, the
    /// hidden key; the training hall's list under the party): the item's index, a key's answer, or null. A front end
    /// without such keys answers as <see cref="VerticalMenu(string?, IReadOnlyList{string})"/>.
    /// </summary>
    int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys) => VerticalMenu(prompt, items);

    /// <summary>A list of <paramref name="rows"/> with <paramref name="words"/> on the bottom row (the list's Exit added by
    /// the front end where it has one): the word and the lit row, or null when the player left.</summary>
    ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words);

    /// <summary>
    /// A list page with its member's heading, the row and word lit on opening (<see cref="ShellListPage"/>; merge step 9:
    /// the Items page, the spell lists). A front end without such a page answers as
    /// <see cref="ListPage(string?, IReadOnlyList{string}, IReadOnlyList{string})"/>.
    /// </summary>
    ShellListAnswer? ListPage(ShellListPage page) => ListPage(page.Prompt, page.Rows, page.Words);

    /// <summary>
    /// The engine's character page of <paramref name="member"/> (<see cref="ShellSheet"/>, laid out by
    /// <see cref="ShellSheetPage"/>) with the menu line <paramref name="words"/> under it (merge step 9: View): the word's
    /// index, or null. A front end without the page answers the menu line alone.
    /// </summary>
    int? SheetMenu(Ecl.EclCharacter member, ShellSheet sheet, IReadOnlyList<string> words, ShellMenuKeys keys) =>
        MenuLine(null, words, keys);

    /// <summary>A party member picked under <paramref name="prompt"/> (the member's index), or null.</summary>
    int? ChooseMember(string prompt);

    /// <summary>An amount typed under <paramref name="prompt"/>, 0..<paramref name="max"/>, or null when nothing was typed
    /// (a front end that answers Escape with 0 answers 0).</summary>
    long? Amount(string prompt, long max);

    /// <summary>The yes / no question: true on yes.</summary>
    bool YesNo(string prompt);

    /// <summary>A line typed under <paramref name="prompt"/>, at most <paramref name="maxLength"/> characters.</summary>
    string InputText(string prompt, int maxLength);

    /// <summary>A full-screen page of text <paramref name="lines"/>, shown until a key.</summary>
    void TextPage(IReadOnlyList<string> lines);

    // ---- The character pages (creation, Modify, the icon editor). A front end without one answers with its menus. -------

    /// <summary>A page of its own with <paramref name="rows"/> under <paramref name="title"/>, SELECT and EXIT on the bottom
    /// row (creation's lists, the class change): the row, or null when the player left.</summary>
    int? PickPage(string title, IReadOnlyList<string> rows) =>
        VerticalMenu(title, [.. rows, "EXIT"]) is int i && i >= 0 && i < rows.Count ? i : null;

    /// <summary>Add's page: the characters of a source with the page's words and EXIT on the bottom row.</summary>
    ShellListAnswer? RosterPage(ShellListPage page) => ListPage(page);

    /// <summary>The character page of <paramref name="member"/> with the yes / no <paramref name="question"/> under it, opened
    /// on YES: true on yes.</summary>
    bool SheetQuestion(Ecl.EclCharacter member, ShellSheet sheet, string question) => YesNo(question);

    /// <summary>Modify's page (<see cref="ShellModifyPage"/>): the player's next key. Escape answers Exit.</summary>
    ShellModifyAnswer ModifyPage(ShellModifyPage page)
    {
        const int up = -1001, down = -1002, left = -1003, right = -1004;
        return MenuLine(null, page.Words, new ShellMenuKeys(up, down, left, right)) switch
        {
            up => new(ModifyKey.Up),
            down => new(ModifyKey.Down),
            left => new(ModifyKey.Left),
            right => new(ModifyKey.Right),
            int word => page.Answer(word),
            null => new(ModifyKey.Exit),
        };
    }

    /// <summary>The icon editor's page (<see cref="ShellIconPage"/>: the old and the new icon) with one of its menus: the
    /// word's index, or null on Escape.</summary>
    int? IconMenu(ShellIconPage page) => MenuLine(null, page.Words, new ShellMenuKeys { Hotkeys = page.Hotkeys });

    /// <summary>The icon editor's question over its page: true on yes.</summary>
    bool IconQuestion(ShellIconPage page, string question) => YesNo(question);
}

/// <summary>A list page's answer (<see cref="IShellUi.ListPage(string?, IReadOnlyList{string}, IReadOnlyList{string})"/>):
/// the word's index and the lit row (null: none). A front end's own answers (option marks) are negative words.</summary>
public readonly record struct ShellListAnswer(int Word, int? Row);

/// <summary>A list page (<see cref="IShellUi.ListPage(ShellListPage)"/>): its title, rows and words (the front end adds
/// its Exit), the member whose page it is (its name and money as the heading; null: none), the row lit on opening and
/// the word lit (null: the first).</summary>
public sealed record ShellListPage(string? Prompt, IReadOnlyList<string> Rows, IReadOnlyList<string> Words)
{
    public Ecl.EclCharacter? Member { get; init; }
    public int Row { get; init; }
    public int? Lit { get; init; }

    /// <summary>The Items page's items, one per row (null: the page lists something else).</summary>
    public IReadOnlyList<byte[]>? Items { get; init; }

    /// <summary>Rows that are headings (a spell level's name, a member's name), not picked.</summary>
    public IReadOnlySet<int>? Headings { get; init; }

    /// <summary>Lines under the list (Memorize's slots left).</summary>
    public IReadOnlyList<string>? Notes { get; init; }
}

/// <summary>
/// A menu line's own key answers (<see cref="IShellUi.MenuLine(string?, IReadOnlyList{string}, ShellMenuKeys)"/>): the
/// answer for Up, Down, Left, Right and Confirm (null: the key does what it does on any menu line), and the words'
/// hotkeys (one character per word; null: each word's first letter).
/// </summary>
public sealed record ShellMenuKeys(int? Up = null, int? Down = null, int? Left = null, int? Right = null, int? Confirm = null)
{
    public string? Hotkeys { get; init; }

    /// <summary>The word lit when the line opens (null: the first, or <see cref="Confirm"/>'s).</summary>
    public int? Lit { get; init; }

    /// <summary>
    /// The member keys pick on this line (the camp's menus: Home / End or Up / Down, a click on the party list): the
    /// front end answers <see cref="Member"/>(its own code) and the caller hands the code back to the front end's member
    /// pick (<see cref="AlterRules.MemberKey"/>). Up / Down then answer as members unless <see cref="Up"/> /
    /// <see cref="Down"/> are set.
    /// </summary>
    public bool Members { get; init; }

    /// <summary>The front end's hidden key answers <see cref="HiddenAnswer"/> on this menu (the training hall's J: the
    /// programs' free training with their word).</summary>
    public bool Hidden { get; init; }

    /// <summary>The answer of the hidden key (<see cref="Hidden"/>; no item's index, no member answer).</summary>
    public const int HiddenAnswer = -400;

    /// <summary>The first member answer: <see cref="Member"/>(code) is this plus the code (codes are small).</summary>
    public const int MemberBase = -1_000_000;

    /// <summary>The answer of a member key with the front end's <paramref name="code"/>.</summary>
    public static int Member(int code) => MemberBase + code;

    /// <summary>True when <paramref name="answer"/> is a member key's; <paramref name="code"/> the front end's code.</summary>
    public static bool IsMember(int? answer, out int code)
    {
        code = answer is int a ? a - MemberBase : 0;
        return answer is int b && b < MemberBase / 2;
    }
}

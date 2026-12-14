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

    /// <summary>A vertical menu in the text window under <paramref name="prompt"/>: the item's index, or null.</summary>
    int? VerticalMenu(string? prompt, IReadOnlyList<string> items);

    /// <summary>A list of <paramref name="rows"/> with <paramref name="words"/> on the bottom row (the list's Exit added by
    /// the front end where it has one): the word and the lit row, or null when the player left.</summary>
    ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words);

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
}

/// <summary>A list page's answer (<see cref="IShellUi.ListPage"/>): the word's index and the lit row (null: none).</summary>
public readonly record struct ShellListAnswer(int Word, int? Row);

using System.Globalization;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// The questions the Client's screens ask on the logic thread, on top of <see cref="ScriptRunner.Ask"/> (or a
/// scripted answer function in tests): bottom-line menus, yes/no, key waits, numbers and full-screen lists. Texts go
/// to the program's text window (<see cref="TextWindow"/>). It answers the shell's questions (<see cref="IShellUi"/>,
/// backlog step 18b merge step 1) for PoR, Curse and SotSB.
/// </summary>
public sealed class Dialog(Func<PlayerRequest, object?> ask, TextWindow text) : IShellUi
{
    public TextWindow Text { get; } = text;

    /// <summary>The member pick behind <see cref="IShellUi.ChooseMember"/> (the host's, e.g.
    /// <see cref="ClientPlayer.PickCharacter"/>): the member's index or null. Null: no party, no pick.</summary>
    public Func<string, int?>? Members { get; init; }

    public object? Ask(PlayerRequest request) => ask(request);

    /// <summary>A menu on the bottom line; the answer is the item index, or a <see cref="ChoiceRequest"/> member answer.
    /// <paramref name="sotsbMembers"/>: SotSB's member keys (<see cref="ChoiceRequest.SotsbMembers"/>, Up / Down);
    /// <paramref name="pickFirst"/>: <see cref="ChoiceRequest.ExtendedKeysPickFirst"/>; <paramref name="zeroLeaves"/>:
    /// <see cref="ChoiceRequest.ZeroLeaves"/>.</summary>
    public int Menu(IReadOnlyList<string> items, string? prompt = null, int? cancel = null, bool partySelect = false,
        string? memberLetters = null, bool animates = false, Func<byte, int?>? extendedKeys = null,
        bool sotsbMembers = false, bool pickFirst = false, bool zeroLeaves = false) =>
        ask(new ChoiceRequest(null, items, false, cancel)
        {
            ZeroLeaves = zeroLeaves,
            MenuPrompt = prompt?.TrimEnd(), // the program's prompts carry a trailing space; the screen adds one
            PartySelect = partySelect,
            MemberLetters = memberLetters,
            Animates = animates, // the menu routine's flag [bp+0xA]: the picture window's animation runs while it waits
            ExtendedKeys = extendedKeys,
            ExtendedKeysPickFirst = pickFirst,
        }.SotsbMembers(sotsbMembers)) is int i ? i : cancel ?? 0;

    /// <summary>
    /// The menu helper GAME.OVR 0x8B57 (002B:0061) as the venue exit questions call it (Return flag [bp+8] = 0): the
    /// menu routine 0x2CC8C on the shared highlight with colours 13 / 10 / 15 and the keypad flag, until it returns a
    /// letter or digit (the set at 0x8B57's CS:1664); an item's hotkey answers its index. Return (13 with the flag 0)
    /// and Escape (0) loop; an extended key (Home / End) runs the party selection 0x23819 and the party list, then the
    /// menu again (answered here as <see cref="ChoiceRequest.PreviousMember"/> / <see cref="ChoiceRequest.NextMember"/>
    /// for the caller to apply). A letter that is no hotkey would answer 0xFF, but the menu routine ignores such keys
    /// (DOSBox-X s47: X, Escape and Return at the loot's question changed nothing). <b>Deliberate difference (user,
    /// s48)</b>: the keyboard's Return answers the lit word, as the pad's Confirm and a click do; Escape still does
    /// nothing (shop-format.md "Exit").
    /// </summary>
    /// SotSB's helper <c>tpov_007d:193e</c> is the same loop on its member pick <c>tpov_0100:39ae</c>
    /// (<paramref name="sotsb"/>: Up / Down the previous / next member, every other extended key the head).
    public int MenuHelper(IReadOnlyList<string> items, bool sotsb = false) =>
        ask(new ChoiceRequest(null, items, false) { PartySelect = true, ExtendedKeysPickFirst = true }.SotsbMembers(sotsb)) is int i ? i : 0;

    /// <summary>A vertical list in the text window under <paramref name="prompt"/>; the answer is the index.</summary>
    public int List(string? prompt, IReadOnlyList<string> items, int? cancel = null) =>
        ask(new ChoiceRequest(prompt, items, true, cancel)) is int i ? i : cancel ?? 0;

    /// <summary>
    /// The program's yes/no menu (0x2D9A0: "~Yes ~No" with the question as its prompt): true on Yes. Cancel = No. It
    /// sets the shared highlight to No before its menu (<see cref="ChoiceRequest.Selected"/> = 1).
    /// </summary>
    /// <paramref name="promptColour"/>: the caller's prompt colour (13 when null; 14 for the camp's and hall's warnings,
    /// the Amiga's pen 24 there, read s46). <paramref name="colours"/>: the words' and lit word's colours when the caller
    /// passes them otherwise (<see cref="ChoiceRequest.MenuColours"/>); the Amiga's copies of those callers pass words 16,
    /// capitals 28 (hunk 25 +0x3A72, hunk 22 +0x29CE, +0x2A28; read s46).
    /// <paramref name="selected"/>: the entry lit first (SotSB's <c>tpov_016b:1885</c> takes it as its first argument);
    /// <paramref name="promptAsIs"/>: the words straight after the prompt, no space added.
    /// <para>A question that fills row 24 (Curse's, SotSB's and Champions' leave the shop, temple or treasure, 42 to 47
    /// characters) goes into the text window after what stands there, as PoR and PoD print theirs: the programs leave
    /// YES NO past column 39, where the mouse cannot reach them and nobody sees them (s228; s211's PoD rule).</para>
    public bool YesNo(string? prompt = null, byte? promptColour = null, (byte Words, byte Lit)? colours = null,
        int selected = 1, bool promptAsIs = false)
    {
        if (prompt?.TrimEnd() is { Length: >= 39 } question)
        {
            Show(question, clear: false); // the texts before it end in a space
            prompt = null;
        }
        return ask(new ChoiceRequest(null, ["YES", "NO"], false, 1)
        {
            MenuPrompt = promptAsIs ? prompt : prompt?.TrimEnd(),
            PromptAsIs = promptAsIs,
            MenuPromptColour = promptColour,
            MenuColours = colours,
            Selected = selected,
            SelectedAlways = selected != 1,
        }) is int i && i == 0;
    }

    /// <summary>Print into the text window.</summary>
    public void Show(string message, bool clear = true, byte colour = TextWindow.ScriptColour) =>
        Text.Print(message, clear, colour);

    /// <summary>Print, then wait for a key: the Client's own notices (a command not built, no spell table, a failed save
    /// write) and the fallback items page used without the program's (<see cref="CharacterView.Items"/>). Program
    /// messages pause as the program does instead (audit s173: the Items page's row-24 messages and PauseOnly,
    /// <c>CharacterView.RowMessage</c>; Appraise with no gems in the three games' row-24 message).</summary>
    public void Say(string message, bool clear = true, byte colour = TextWindow.ScriptColour)
    {
        Show(message, clear, colour);
        WaitKey();
    }

    public void WaitKey(string? prompt = null) => ask(new KeyRequest(prompt));

    /// <summary>A key wait whose prompt is a white menu of the menu routine (<see cref="KeyRequest.AsMenu"/>);
    /// <paramref name="original"/> is the text in its original case, for the entry count.</summary>
    public void MenuKey(string prompt, string original) =>
        ask(new KeyRequest(prompt) { AsMenu = true, MenuEntries = KeyRequest.CountEntries(original), Original = original });

    /// <summary>A number typed on the bottom line (digits only); null when nothing was typed.</summary>
    public int? Number(string prompt)
    {
        var s = ask(new TextRequest(prompt.TrimEnd(), true, 6)) as string ?? "";
        return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    /// <summary>A full-screen list; the answer's action is −1 when nothing came back.</summary>
    public ListAnswer Page(ListRequest request) => ask(request) as ListAnswer ?? new ListAnswer(-1, 0);

    // ---- The shell's questions (IShellUi) ------------------------------------------------------------------------

    void IShellUi.Print(string text, bool clearFirst) => Show(text, clearFirst);

    void IShellUi.WaitKey() => WaitKey();

    void IShellUi.Pause(int milliseconds) => ask(new DelayRequest(TimeSpan.FromMilliseconds(milliseconds)));

    /// <summary>The menu line (<see cref="ChoiceRequest"/>, horizontal); Escape answers null.</summary>
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words) =>
        words.Count > 0 && ask(new ChoiceRequest(null, words, false, ShellCancel) { MenuPrompt = prompt?.TrimEnd() }) is int i
            && i >= 0 && i < words.Count ? i : null;

    /// <summary>SotSB's member keys on the camp's menu lines (<see cref="ChoiceRequest.SotsbMembers"/>: Up / Down the
    /// previous / next member) for <see cref="ShellMenuKeys.Members"/>; null: the other games' (Home / End).</summary>
    public Func<bool>? SotsbMemberKeys { get; init; }

    /// <summary>The menu line with its own key answers (<see cref="ChoiceRequest.UpAnswer"/>, <see cref="ChoiceRequest.LeftAnswer"/>,
    /// ...; the hotkeys as given), the lit word, and with <see cref="ShellMenuKeys.Members"/> the party selection
    /// (<see cref="ChoiceRequest.PartySelect"/>, the extended keys picking first; the answer
    /// <see cref="ShellMenuKeys.Member"/>(the request's member answer), which <see cref="TradeContext.SelectMember"/> takes);
    /// Escape answers null.</summary>
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys)
    {
        if (words.Count == 0)
            return null;
        var a = ask(new ChoiceRequest(null, words, false, ShellCancel)
        {
            MenuPrompt = prompt?.TrimEnd(),
            Hotkeys = keys.Hotkeys is { } h && h.Length == words.Count ? h : null,
            UpAnswer = keys.Up ?? (keys.Members ? ChoiceRequest.PreviousMember : null), // Up / Down pick the member in every module
            DownAnswer = keys.Down ?? (keys.Members ? ChoiceRequest.NextMember : null),
            LeftAnswer = keys.Left,
            RightAnswer = keys.Right,
            ConfirmAnswer = keys.Confirm,
            Selected = keys.Lit ?? 0,
            SelectedAlways = true, // the word asked for, else the first, whatever the last menu left lit
            PartySelect = keys.Members,
            ExtendedKeysPickFirst = keys.Members,
            Animates = keys.Members, // the camp's menus: the picture animates while they wait
        }.SotsbMembers(keys.Members && keys.Up is null && keys.Down is null && SotsbMemberKeys?.Invoke() == true));
        if (a is not int i)
            return null;
        if (i >= 0 && i < words.Count)
            return i;
        if (i == keys.Up || i == keys.Down || i == keys.Left || i == keys.Right || i == keys.Confirm)
            return i;
        if (keys.Members && (i is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember
            || i <= TradeContext.MemberPick))
            return ShellMenuKeys.Member(i);
        return null;
    }

    /// <summary>The vertical list in the text window (<see cref="List"/>); Escape answers null.</summary>
    int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items) =>
        items.Count > 0 && List(prompt, items, ShellCancel) is var i && i >= 0 && i < items.Count ? i : null;

    /// <summary>A full-screen list (<see cref="Page"/>) with the prompt as its title line; Cancel answers null.</summary>
    ShellListAnswer? IShellUi.ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words)
    {
        if (rows.Count == 0 || words.Count == 0)
            return null;
        var a = Page(new ListRequest(prompt is null ? [] : [new ListLine(prompt)], rows, words, ShellCancel));
        return a.Action >= 0 && a.Action < words.Count
            ? new ShellListAnswer(a.Action, a.Row >= 0 && a.Row < rows.Count ? a.Row : null)
            : null;
    }

    /// <summary>
    /// The shell's list page (merge step 9: the spell lists, DISPLAY, Items without the venue's page): the title line in
    /// cyan, the rows from row 5 with the headings as labels, paged by NEXT / PREV (18 rows), the words then EXIT, the notes
    /// under the rows; opens on the page's row and word. The word and the lit row, or null on EXIT / Escape.
    /// </summary>
    ShellListAnswer? IShellUi.ListPage(ShellListPage page)
    {
        if (page.Rows.Count == 0)
            return null;
        var lines = new List<ListLine>();
        if (page.Prompt is { Length: > 0 } title)
            lines.Add(new ListLine(title, 11, 1));
        if (page.Notes is { } notes)
            lines.AddRange(notes.Select(n => new ListLine(n, 10, 1)));
        int exit = page.Words.Count;
        var a = Page(LastShellPage = new ListRequest(lines, page.Rows, [.. page.Words, "EXIT"], exit, FirstRow: SpellLists.FirstRow)
        {
            Labels = page.Headings is { } h ? new HashSet<int>(h) : new HashSet<int>(),
            RowActions = Enumerable.Range(0, exit).ToHashSet(),
            Selected = Math.Clamp(page.Row, 0, page.Rows.Count - 1),
            SelectedAction = Math.Clamp(page.Lit ?? 0, 0, exit),
            Paging = new ListPaging("NEXT", "PREV", 18, exit),
            OpensOnHeadings = true,
        });
        int? row = a.Row >= 0 && a.Row < page.Rows.Count ? a.Row : null;
        return a.Action >= 0 && a.Action < exit ? new ShellListAnswer(a.Action, row) : row is int r && exit == 0 ? new ShellListAnswer(-1, r) : null;
    }

    /// <summary>The page the shell's last list page asked (the camp keeps it under its messages), or null.</summary>
    public ListRequest? LastShellPage { get; private set; }

    int? IShellUi.ChooseMember(string prompt) => Members?.Invoke(prompt);

    /// <summary>A number typed on the bottom line, clamped to 0..<paramref name="max"/>; null when nothing was typed.</summary>
    long? IShellUi.Amount(string prompt, long max)
    {
        var s = ask(new TextRequest(prompt.TrimEnd(), true, Math.Max(1, max.ToString(CultureInfo.InvariantCulture).Length))
        {
            Maximum = max is >= 0 and <= ushort.MaxValue ? (ushort)max : null,
        }) as string ?? "";
        return long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, 0, Math.Max(0, max)) : null;
    }

    bool IShellUi.YesNo(string prompt) => YesNo(prompt);

    string IShellUi.InputText(string prompt, int maxLength) =>
        ask(new TextRequest(prompt.TrimEnd(), false, maxLength)) as string ?? "";

    /// <summary>The lines as a full-screen page with EXIT alone on the bottom line.</summary>
    void IShellUi.TextPage(IReadOnlyList<string> lines) =>
        Page(new ListRequest([.. lines.Select(l => new ListLine(l))], [], ["EXIT"], 0));

    /// <summary>The cancel answer of the shell's menus (no item's index).</summary>
    private const int ShellCancel = -1;
}

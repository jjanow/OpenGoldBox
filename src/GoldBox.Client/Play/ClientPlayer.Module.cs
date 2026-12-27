using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The player for Pools of Darkness's flows (<see cref="IPodPlayer"/>; backlog step 18b merge step 14): every question they
/// ask goes to the same menus, lists, hall and text window as the other games' (<see cref="Dialog"/>). PoD's flows take an
/// extended key back from a menu as its scan code; the shell's member keys and Escape are handed back as those.
/// </summary>
public sealed partial class ClientPlayer : IPodPlayer
{
    private const int Escape = 0x1B;

    // ---- Text ------------------------------------------------------------------------------------------------------

    /// <summary>The colour of a script's text (PoD's global byte 0x38), or null: <see cref="TextWindow.ScriptColour"/>.</summary>
    public Func<byte>? ScriptTextColour { get; set; }

    void IPodPlayer.ClearText()
    {
        Text.Clear();
        Text.Home();
    }

    void IPodPlayer.PrintIn(string text, bool clearFirst, byte colour)
    {
        if (clearFirst)
            Text.Home();
        Text.Print(text, clearFirst, colour);
    }

    /// <summary>As <see cref="DamageReport"/> does it: from the last column, so the wrap starts the new row and pages a full window (s239:
    /// a row begun below the window went to its top over the text there).</summary>
    void IPodPlayer.HitLine(string line)
    {
        bool full = Text.Row > TextWindow.Bottom;
        if (full)
            Text.Pause?.Invoke();
        Text.MoveTo(TextWindow.Right, full ? TextWindow.Top : Text.Row);
        Text.Print(line, full, 15);
    }

    void IPodPlayer.PrintAt(int column, int row, string text, byte colour)
    {
        Text.MoveTo(column, row);
        Text.Print(text, false, colour);
    }

    void IPodPlayer.PutAt(int column, int row, string text, byte colour) => Text.Put(row, column, text, colour);

    void IPodPlayer.ClearFrom(int row)
    {
        int top = Math.Clamp(row, TextWindow.Top, TextWindow.Bottom);
        Text.ClearRect(TextWindow.Left, top, TextWindow.Right, TextWindow.Bottom);
        Text.MoveTo(TextWindow.Left, top);
    }

    void IPodPlayer.BottomLine(string text, byte ink, int milliseconds) =>
        runner.Ask(new DelayRequest(TimeSpan.FromMilliseconds(milliseconds)) { BottomLine = (text, ink) });

    /// <summary>The screens refused for want of the game's program data ("SHOP", ...), in order.</summary>
    public List<string> Refusals { get; } = [];

    /// <summary>A screen the module cannot run because it was made without the game's program (no rules files or kit): said on
    /// the bottom row until a key. An imported game has them all, so no screen of a released game answers this (s233).</summary>
    public void Refused(string what)
    {
        Refusals.Add(what);
        Log.Add($"{what} needs the game's program data, which this module lacks");
        Console.Error.WriteLine(Log[^1]);
        runner.Ask(new KeyRequest(RefusalLine(what)));
    }

    /// <summary>The refusal as the bottom row shows it: "WHAT: NO PROGRAM DATA", cut at 40 columns.</summary>
    public static string RefusalLine(string what)
    {
        var line = $"{what.ToUpperInvariant()}: NO PROGRAM DATA";
        return line.Length <= 40 ? line : line[..40];
    }

    // ---- The full-screen page --------------------------------------------------------------------------------------

    private volatile IReadOnlyList<PodPageDraw> _page = [];

    /// <summary>The character page (or another full-screen page) now up; empty: none. The menus show under it.</summary>
    public IReadOnlyList<PodPageDraw> PageDraws => _page;

    void IPodPlayer.Page(IReadOnlyList<PodPageDraw> draws) => _page = [.. draws];

    // ---- Pictures --------------------------------------------------------------------------------------------------

    private int _modulePicture = -1, _outdoorPicture = -1;
    private volatile bool _scriptPicture;

    /// <summary>The picture a flow put in the view window (its block), or null.</summary>
    public int? ModulePicture => Volatile.Read(ref _modulePicture) is var v and >= 0 ? v : null;

    /// <summary><see cref="ModulePicture"/> was put up by the script's PICTURE.</summary>
    public bool ModulePictureByScript => _scriptPicture;

    /// <summary>The script's outdoor picture over the whole window, or null.</summary>
    public int? OutdoorPicture => Volatile.Read(ref _outdoorPicture) is var v and >= 0 ? v : null;

    void IPodPlayer.ViewPicture(int? block, bool script)
    {
        Volatile.Write(ref _modulePicture, block ?? -1);
        _scriptPicture = script && block is not null;
    }

    void IPodPlayer.OutdoorPicture(int? v) => Volatile.Write(ref _outdoorPicture, v ?? -1);

    private volatile object? _moduleSprite; // boxed (int, int): one write

    /// <summary>The encounter's sprite over the 3D view and its frame from 1 (Pools of Darkness, The Dark Queen), or null.</summary>
    public (int Sprite, int Frame)? ModuleSprite => ((int, int)?)_moduleSprite;

    void IPodPlayer.ViewSprite((int Sprite, int Frame)? sprite) => _moduleSprite = sprite;

    /// <summary>The sprite is gone from the screen (the program's sprite flag went).</summary>
    public void ModuleSpriteGone() => _moduleSprite = null;

    /// <summary>The script's pictures are gone from the screen (the program's picture flag went).</summary>
    public void ScriptPicturesGone()
    {
        if (_scriptPicture)
            (_scriptPicture, _modulePicture) = (false, -1);
        Volatile.Write(ref _outdoorPicture, -1);
    }

    /// <summary>Opens the module's full-screen films by name (set by the module).</summary>
    public Func<string, IMovie?>? Movies { get; set; }

    void IPodPlayer.Animation(string id) => runner.Ask(new MovieRequest(id, () => Movies?.Invoke(id)));

    /// <summary>Opens the introduction's title pages (set by the module).</summary>
    public Func<PodIntro, IMovie?>? TitlePages { get; set; }

    void IPodPlayer.Introduction(PodIntro intro) => runner.Ask(new MovieRequest("titles", () => TitlePages?.Invoke(intro)));

    // ---- Menus -----------------------------------------------------------------------------------------------------

    private int _menuLit = -1;

    void IPodPlayer.SetMenuLit(byte lit) => _menuLit = lit - 1;
    byte? IPodPlayer.LastMenuLit() => MenuHighlight is { } h ? (byte)(h.Index + 1) : null;

    private ChoiceRequest WordLine(string? prompt, IReadOnlyList<string> words, int? cancel)
    {
        int lit = _menuLit;
        _menuLit = -1;
        return new ChoiceRequest(null, words, false, cancel)
        {
            Hotkeys = PodHostScreens.MenuHotkeys(words),
            MenuPrompt = prompt?.TrimEnd() is { Length: > 0 } p ? p : null,
            Selected = Math.Clamp(lit, 0, Math.Max(0, words.Count - 1)),
            SelectedAlways = true,
        };
    }

    ushort IPodPlayer.Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
    {
        if (items.Count == 0)
            return 0;
        if (!vertical)
        {
            // Escape answers the Exit word of a line that has one; on another it does nothing
            int? exit = items[^1].Trim().Equals("Exit", StringComparison.OrdinalIgnoreCase) ? items.Count - 1 : null;
            return runner.Ask(WordLine(prompt, items, exit)) is int i && i >= 0 && i < items.Count ? (ushort)i : (ushort)0;
        }
        // PoD's list windows (PodListWindowSpec) are the test players' model only: the shell's lists come through
        // IShellUi (VerticalMenu, ListPage) on this player, so a vertical Menu is the plain list
        return VerticalMenu(prompt ?? "", items);
    }

    private const int KeyEscape = -1001, KeyHome = -1002;

    private (int Answer, bool Extended) AskKeys(ChoiceRequest line)
    {
        if (line.Items.Count == 0 || runner.Ask(line) is not int a)
            return (Escape, true);
        return a switch
        {
            KeyEscape => (Escape, true),
            KeyHome => (0x47, true),
            ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember or <= TradeContext.MemberPick => (MemberCode(a), true),
            _ => (a, false),
        };
    }

    /// <summary>A member answer of the shell's menus as PoD's member keys take it (<see cref="PodMemberKeys"/>).</summary>
    private static int MemberCode(int answer) => answer switch
    {
        ChoiceRequest.PreviousMember => PodMemberKeys.Up,
        ChoiceRequest.NextMember => PodMemberKeys.Down,
        ChoiceRequest.FirstMember => PodMemberKeys.Click,
        _ => PodMemberKeys.Click + (TradeContext.MemberPick - answer),
    };

    (int Answer, bool Extended) IPodPlayer.KeyMenu(string? prompt, IReadOnlyList<string> words) =>
        AskKeys(WordLine(prompt, words, KeyEscape) with
        {
            UpAnswer = ChoiceRequest.PreviousMember,
            DownAnswer = ChoiceRequest.NextMember,
            ExtendedKeys = scan => scan == 0x47 ? KeyHome : null,
        });

    (int Answer, bool Extended) IPodPlayer.MemberKeyMenu(string? prompt, IReadOnlyList<string> words) =>
        AskKeys(WordLine(prompt, words, KeyEscape) with
        {
            UpAnswer = ChoiceRequest.PreviousMember,
            DownAnswer = ChoiceRequest.NextMember,
            PartySelect = true,
        });

    (byte Ascii, byte Scan) IPodPlayer.ReadKey() =>
        runner.Ask(new RawKeyRequest()) is ValueTuple<byte, byte> k ? k : ((byte)Escape, (byte)0);

    long IPodPlayer.InputAmount(string prompt, long max, byte colour) => Shell.Amount(prompt, max) ?? 0;

    bool IPodPlayer.KeyWaiting() => runner.Ask(new DelayRequest(TimeSpan.FromMilliseconds(15)) { ReportInput = true }) is true;

    int? IPodPlayer.PickMember(string prompt) =>
        ((IPodPlayer)this).PickMember(prompt, ["Select", "Exit"], PodPickArgs.Who(memory().Party?.CurrentIndex ?? 0));

    int? IPodPlayer.PickMember(string prompt, IReadOnlyList<string> words, PodPickArgs args)
    {
        if (memory().Party is not { Members.Count: > 0 } party)
            return null;
        var shown = PodMemberPick.Shown(words.Count == 2 ? words : ["Select", "Exit"], args);
        try
        {
            return PodMemberPick.Run(party.Members.Count, args, () => ((IPodPlayer)this).MemberKeyMenu(prompt, shown),
                k => ReleaseRosterNamesLit(party.Members[k]), k => party.CurrentIndex = k);
        }
        finally
        {
            ReleaseRosterNames();
        }
    }

    // ---- The shell's questions (IShellUi): the dialog's, its member answers in PoD's codes ------------------------------

    private static int? PodMembers(int? answer) =>
        ShellMenuKeys.IsMember(answer, out int code) ? ShellMenuKeys.Member(MemberCode(code)) : answer;

    void IShellUi.WaitKey() => Shell.WaitKey();
    void IShellUi.Pause(int milliseconds) => Shell.Pause(milliseconds);
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words) => Shell.MenuLine(prompt, words);
    int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys) =>
        PodMembers(Shell.MenuLine(prompt, words, keys));
    int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items) => Shell.VerticalMenu(prompt, items);

    /// <summary>The training hall's list: the same hall screen as the other games' (<see cref="HallScreens.Menu"/>).</summary>
    int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys) =>
        PodMembers(HallScreens.Menu(Dialog, prompt, items));

    ShellListAnswer? IShellUi.ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) =>
        Shell.ListPage(new ShellListPage(prompt, rows, words));
    ShellListAnswer? IShellUi.ListPage(ShellListPage page) =>
        page.Member is { } c && page.Prompt == ShellItems.Title && ItemsPage is { } itemsPage
            ? ItemsListPage(c, page, itemsPage)
            : Shell.ListPage(page);

    /// <summary>
    /// PoD's Items page (<see cref="PodHostScreens.ItemsPage(PodGame, EclCharacter, PodProgram?, ref bool, bool)"/>) on the
    /// page every game's Items uses (<see cref="ItemsPage"/>, backlog step 18d), with the shell's marks (ours): SORT ITEMS
    /// before the page, DETAILS (<see cref="PartyQol.DetailsAction"/>) and the WEAPON SETS marks taken here, the page then
    /// shown again. The entries' commands stay PoD's (the word goes back to <see cref="ShellItems"/>). The fight's Items
    /// (a page over the fight) is the same page (s211), without the sort: the other games' fight page doesn't sort.
    /// The shell took its rows before the sort, so the lit row goes in and comes back as the item it stands for.
    /// </summary>
    private ShellListAnswer? ItemsListPage(EclCharacter c, ShellListPage page, Func<EclCharacter, IReadOnlyList<string>, int, Func<byte[], string>, ListAnswer> itemsPage)
    {
        var types = Resources.ItemTypes;
        var asked = page.Items ?? DqkBundles.Listed(c);
        // the first showing (no word lit yet) opens at the top of the sorted list
        var lit = page is { Lit: null, Row: 0 } ? null : asked.ElementAtOrDefault(page.Row);
        while (true)
        {
            if (PartyQol.SortItems && types is not null && !PageOverFight)
                PartyTools.SortItems(c, types); // ours, option SORT ITEMS (off: the pack's own order; never in a fight)
            var listed = DqkBundles.Listed(c);
            var a = itemsPage(c, page.Words, Math.Max(0, RowOf(listed, lit)), PodHostScreens.ItemName);
            var item = listed.ElementAtOrDefault(a.Row);
            if (a.Action >= 0 && a.Action < page.Words.Count)
                return new ShellListAnswer(a.Action, RowOf(asked, item) is >= 0 and var at ? at : null);
            if (item is null)
                return null;
            lit = item;
            if (a.Action == PartyQol.DetailsAction)
                Dialog.Ask(new CharacterPageRequest(PartyQol.DetailsPage(c, item, PodHostScreens.ItemName(item), types),
                    ["EXIT"], null, 0) { Details = true }); // ours, ITEM DETAILS
            else if (WeaponSetQol.IsMarkAction(a.Action) && types is not null)
                WeaponSetQol.Apply(c, item, a.Action, types); // ours, WEAPON SETS: no record byte changes
            else
                return null;
        }

        // the item itself, not one with the same bytes
        static int RowOf(IReadOnlyList<byte[]> items, byte[]? item)
        {
            for (int i = 0; i < items.Count; i++)
                if (ReferenceEquals(items[i], item))
                    return i;
            return -1;
        }
    }

    int? IShellUi.SheetMenu(EclCharacter member, ShellSheet sheet, IReadOnlyList<string> words, ShellMenuKeys keys)
    {
        _page = PodPageDraw.Of(ShellSheetPage.Cells(sheet));
        return Shell.MenuLine(null, words, keys);
    }

    int? IShellUi.ChooseMember(string prompt) => ((IPodPlayer)this).PickMember(prompt);
    long? IShellUi.Amount(string prompt, long max) => Shell.Amount(prompt, max);
    bool IShellUi.YesNo(string prompt) => Shell.YesNo(prompt);
    string IShellUi.InputText(string prompt, int maxLength) => Shell.InputText(prompt, maxLength);
    void IShellUi.TextPage(IReadOnlyList<string> lines) => Shell.TextPage(lines);

    // the character pages: the party menu screen over the explore screen (ExploreScreen.PartyPages)
    int? IShellUi.PickPage(string title, IReadOnlyList<string> rows) => CharacterPages.Pick(runner.Ask, title, rows);
    ShellListAnswer? IShellUi.RosterPage(ShellListPage page) => CharacterPages.Roster(runner.Ask, MenuHighlight, page);
    bool IShellUi.SheetQuestion(EclCharacter member, ShellSheet sheet, string question) =>
        CharacterPages.SheetQuestion(runner.Ask, member, sheet, question);
    ShellModifyAnswer IShellUi.ModifyPage(ShellModifyPage page) => CharacterPages.Modify(runner.Ask, page);
    int? IShellUi.IconMenu(ShellIconPage page) => CharacterPages.Icon(runner.Ask, page);
    bool IShellUi.IconQuestion(ShellIconPage page, string question) => CharacterPages.IconQuestion(runner.Ask, page, question);

    // ---- Saves -----------------------------------------------------------------------------------------------------

    /// <summary>The slot a Pools of Darkness save goes into: the save list wherever a <see cref="SaveBook"/> is set, else
    /// <paramref name="menu"/>, the program's slot menu; null: given up.</summary>
    public char? PickSaveSlot(Func<char?> menu) =>
        Saves is { } book ? SavePages.PickSave(book, runner.Ask) : menu();

    /// <summary>The slot a Pools of Darkness load reads, as <see cref="PickSaveSlot"/>.</summary>
    public char? PickLoadSlot(Func<char?> menu) =>
        Saves is { } book ? SavePages.PickLoad(book, runner.Ask) : menu();

    /// <summary>Writes <paramref name="game"/> into <paramref name="slot"/> of the player's save book, its sections with it;
    /// the path.</summary>
    public string SaveModule(PodGame game, char slot, string kind)
    {
        var save = SaveBook.Finish(game.Save(SaveBook.BuildLetter(slot)), slot);
        BeginSave(slot, kind);
        return WriteSave(slot, Qol.Attach(save));
    }

    // ---- The fight -------------------------------------------------------------------------------------------------

    private volatile bool _pageOverFight;

    /// <summary>A full-screen page is up over the fight (View on a combatant's turn).</summary>
    public bool PageOverFight { get => _pageOverFight; set => _pageOverFight = value; }

    /// <summary>The fights run by <see cref="RunFight"/>.</summary>
    public int Fights { get; private set; }

    /// <summary>A module's fight on the combat screen, from the line that announces it to its last round.</summary>
    public void RunFight(Fight fight, bool dungeon)
    {
        Fights++;
        FightStarting?.Invoke(); // AUTOSAVE: the save taken at the last command prompt
        int speed = fight.Memory.GameSpeed;
        FightView.Speed = (byte)(speed <= 9 ? speed : 0);
        FightView.Dungeon = dungeon;
        Chooser.BattleBegins();
        Chooser.Attach(fight);
        fight.PodTurn.Noticed = Chooser.Notice; // turn undead's lines, the menu's and the AI's
        try
        {
            fight.Run();
        }
        finally
        {
            Chooser.Detach(fight);
            fight.Memory.GameSpeed = FightView.Speed;
        }
    }
}

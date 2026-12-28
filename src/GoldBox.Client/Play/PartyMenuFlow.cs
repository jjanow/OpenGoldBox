using GoldBox.Core.Shell;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>The training hall's list (the shell's <see cref="GoldBox.Core.Shell.ShellHall"/>): the entries offered, in the
/// hall's order, under the party list.</summary>
/// <param name="Items">The entries' words and which hall entry each is.</param>
public sealed record PartyMenuRequest(IReadOnlyList<(string Name, GoldBox.Core.Shell.HallEntry Item)> Items) : PlayerRequest
{
    /// <summary>The bottom line's prompt (colour 13).</summary>
    public string Prompt { get; init; } = "";

    /// <summary>The row lit when the list opens (the shell's hall: the entry last picked), or null: the first.</summary>
    public int? Lit { get; init; }
    /// <summary>A message drawn in the prompt's place on the bottom line, in yellow, until the next key. PoR's Drop prints
    /// its messages through START 0x2233 instead (a timed row-24 message in colour 10, <c>PartyMenuFlow.RowMessage</c>);
    /// Curse's and SotSB's menus keep this line.</summary>
    public string? Notice { get; init; }
}

/// <summary>
/// A list in the menu window (the program's vertical menu 0x2D669: rows from row 2, the picked one white, the others
/// green) with words on the bottom line. The answer is a <see cref="ListAnswer"/>: <see cref="RowChosen"/> when a row was
/// taken (Return, a click on it), else the word's index; Cancel answers <see cref="CancelAction"/>.
/// </summary>
public sealed record PickRequest(IReadOnlyList<string> Rows, IReadOnlyList<string> Actions, int CancelAction) : PlayerRequest
{
    public const int RowChosen = -1;

    public string? Prompt { get; init; }
    /// <summary>Column of the rows (the creation lists put two spaces before each name: column 3; Add's names: column 1).</summary>
    public int Column { get; init; } = 1;

    /// <summary>
    /// The list's label row ("Pick Race" …: creation's lists start with a flagged entry, +0x29 = 1, Amiga hunk 10
    /// +0xB00–0xB14 as DOS GAME.OVR 0x19FC4), drawn at (1, 2) in the list routine's flagged-row colour (DOS 13), the
    /// rows from row 3. Shown only when the list routine's window top is 0 on entry (<see cref="MenuHighlight.ListTop"/>):
    /// from the start on the Amiga (FS-UAE s43), on DOS once a list has taken the top to 0 (DOSBox-X s44, after camp
    /// Display); otherwise null and the rows start on row 2 (DOSBox-X s44, a fresh start).
    /// </summary>
    public string? Title { get; init; }

    /// <summary>The row lit first.</summary>
    public int Selected { get; init; }

    /// <summary>The first row's screen row.</summary>
    public int FirstRow => Title is null ? 2 : 3;

    /// <summary>
    /// The pick as the list routine's page (<see cref="GoldBox.Client.Screens.ListPage"/>: its window, Next / Prev and the
    /// shared top), drawn and answered instead of the rows above (Add's roster); its answer is that page's
    /// <see cref="ListAnswer"/>.
    /// </summary>
    public ListRequest? List { get; init; }
}

/// <summary>
/// The character page (View 0x21084: name, race, abilities, money, level, combat values, portrait) with words on the
/// bottom line after <see cref="Prompt"/>. The answer is the word's index, or a member switch
/// (<see cref="ChoiceRequest.PreviousMember"/> / <see cref="ChoiceRequest.NextMember"/>) when <see cref="PartySelect"/>.
/// </summary>
public sealed record SheetRequest(EclCharacter Character, IReadOnlyList<string> Actions) : PlayerRequest
{
    public string? Prompt { get; init; }
    public int? CancelAction { get; init; }
    public bool PartySelect { get; init; }

    /// <summary>
    /// View's menu (0x21AED's call of the menu routine 0x2CC8C at 0x21CD1, keypad flag 0): Return gives 13, which the
    /// loop takes for nothing, so a keyboard Return does nothing (the pad's A and a click take the highlighted word);
    /// the camp, shop, temple and loot open it over their own screens, and it ends when the page does.
    /// </summary>
    public bool IsView { get; init; }

    /// <summary>The page's contents (the shell's creation), or null: the screen asks the game's rule.</summary>
    public ShellSheet? Page { get; init; }

    /// <summary>The word lit when the page opens, or null: the shared highlight's.</summary>
    public int? Lit { get; init; }
}

/// <summary>
/// A page View opens through the item list routine 0x2D669: the Items page (0x21F32) or the coin list of drop money
/// (0x234E1). <see cref="Page"/> holds its texts and rows; <see cref="Sheet"/>, when set, is the character whose View
/// page stays under the list (the coin list: the money lines are the rows). The answer is a <see cref="ListAnswer"/>:
/// the entry and the selected row, or <see cref="PageRequest.RowPicked"/> when <see cref="PickRows"/> and a row was taken.
/// </summary>
public sealed record CharacterPageRequest(CombatPage Page, IReadOnlyList<string> Entries, string? Prompt, int CancelEntry)
    : PlayerRequest
{
    public EclCharacter? Sheet { get; init; }
    /// <summary>The coin list: any key takes the row (0x234E1 takes it whatever the key), so Return picks it.</summary>
    public bool PickRows { get; init; }
    /// <summary>The Items page (0x21F32): with ITEM DETAILS on, L / pad X / a click on DETAILS answer
    /// <see cref="PartyQol.DetailsAction"/> (docs/party-tools.md).</summary>
    public bool ItemsPage { get; init; }
    /// <summary>The item details page (ours, docs/party-tools.md).</summary>
    public bool Details { get; init; }
}

/// <summary>The icon editor's page (<see cref="ShellIconPage"/>: the old and the new combat icon, ready and action) with
/// one of its menus, or its question.</summary>
public sealed record IconRequest(ShellIconPage Page, IReadOnlyList<string> Actions) : PlayerRequest
{
    /// <summary>The answer for Escape in the editor's menus.</summary>
    public const int Escape = -1;

    public EclCharacter Character => Page.Character;
    public string? Prompt { get; init; }
    public int? CancelAction { get; init; }

    /// <summary>The hotkey of each word ("COLOR-1" answers 1); null: first letters.</summary>
    public string? Hotkeys { get; init; }

    /// <summary>The word lit when the menu opens, or null: the shared highlight's.</summary>
    public int? Lit { get; init; }
}

/// <summary>Modify's page (<see cref="ShellModifyPage"/>). The answer is a <see cref="ShellModifyAnswer"/>.</summary>
public sealed record ModifyRequest(ShellModifyPage Page) : PlayerRequest;

/// <summary>
/// The party menu (GAME.OVR 0x19AE0) and what it runs: Create (0x19EEB), Drop, View, Add, Remove, Load, Begin and Exit,
/// as game logic on the <see cref="ScriptRunner"/> thread. The rules are Core's (<see cref="PartyMenu"/>,
/// <see cref="CharacterCreation"/>); the characters go to the roster files (<see cref="PorRoster"/>) as the program's do.
/// Modify (0x1BA1E). Save writes the unstarted (or loaded) game (<see cref="SaveGame"/>), Load takes such a save back
/// into the menu. J (0x19E2C) and Train (0x1C32D) are the training hall's (<see cref="HallScreens.Password"/>,
/// <see cref="HallScreens.Train"/>) on the menu's party and generator: Train is offered once J saw the program's word
/// (the debug flag DS:470C) or when a loaded save's $6DA8 is set (DOSBox-X s24, <c>START STING</c>: J, then Train with
/// no gold or experience checks, the page, the question, "Congratulations" and the hit points raised).
/// </summary>
public sealed partial class PartyMenuFlow(Func<PlayerRequest, object?> ask, PartyMenuTexts texts, CreationTables? tables,
    BaseItemTable? items, PorRoster roster, uint seed)
{
    /// <summary>The party the entries work on: the menu's own before a game, the game's in the training hall.</summary>
    public EclParty Party { get; set; } = new();

    /// <summary>
    /// The program's shared menu highlight (DS:6B2B, <see cref="MenuHighlight"/>): the word menus on the bottom line
    /// open on it and a choice moves it; the main menu's hotkeys move it to their entry; the yes/no routine 0x2D9A0
    /// sets it to its second word (No) first (DOSBox-X s19: Keep and Is-this-icon-ok open on NO).
    /// </summary>
    public MenuHighlight Highlight { get; init; } = new();

    /// <summary>The game's generator: creation draws from it, and a new game goes on with its seed.</summary>
    public TurboPascalRandom Random { get; set; } = new(seed);

    /// <summary>A new game for the party (not run yet), when Begin is chosen.</summary>
    public Func<EclParty, uint, PorGame>? NewGame { get; init; }

    /// <summary>The save slots present (letters, in order) and a game loaded from one
    /// (<see cref="PorGame.LoadAtPartyMenu"/>: its entry run unless the save's interface state is 0). The third
    /// argument is the load's <c>started</c> hook, to call with the game before its entry runs.</summary>
    public Func<IReadOnlyList<char>>? SaveSlots { get; init; }
    public Func<char, uint, Action<PorGame>, PorGame>? LoadGame { get; init; }

    /// <summary>The SAVES options (docs/saves-qol.md): with its page on, Load and Save pick the slot there; null: the
    /// program's menus.</summary>
    public SaveBook? Saves { get; init; }

    /// <summary>Exit to DOS.</summary>
    public Action? Quit { get; init; }

    /// <summary>The game Begin or Load started, set before its entry runs (the screen hands over to it).</summary>
    public PorGame? Started { get; private set; }

    /// <summary>The hotkeys of the menu routine's line: PoR's DS:05F0, Curse's DS:052A (with H), or Champions' (with K and I).</summary>
    public string Hotkeys => Cok is not null ? CokStartMenu.Hotkeys : Cotab is null ? MenuHotkeys : CotabStartMenu.Hotkeys;

    /// <summary>The level stats 0x2AA87 the join runs.</summary>
    private void LevelStatsOf(EclCharacter c)
    {
        LevelStats.Apply(c, tables!.Levels);
        if (tables.Levels.Knights)
            PorKnights.GiveEffects(c);
    }

    /// <summary>
    /// The party menu's Save (0x19D9C → 0x1FD3E) before Begin: writes the game with the menu's party to slot A..J,
    /// interface state 0: the unstarted game, or the game a Load left in the menu (the third argument, else null); null
    /// when written, else what went wrong.
    /// </summary>
    public Func<char, EclParty, PorGame?, string?>? SaveGame { get; init; }

    /// <summary>The resources Train reads (the training tables, class and spell names, the hall's words); null: no Train.</summary>
    public ClientResources? Resources { get; init; }

    /// <summary>The word after START on the DOS command line (ParamStr(1)), or null: J compares it.</summary>
    public Func<string?> ProgramWord { get; init; } = () => null;

    /// <summary>The Amiga song hook, when the module and presentation setting provide it.</summary>
    public Action<int>? PlaySong { get; init; }

    /// <summary>Where the original stops on a run-time error (Train's payment; not reached with the debug flag).</summary>
    public Action<ProgramHaltException>? Halt { get; init; }

    /// <summary>J's message and Train's page, drawn by the screen while they are up.</summary>
    public HallState Hall { get; } = new();

    /// <summary>DS:470C, the debug flag J sets (cleared when the menu routine is entered, 0x19AF4).</summary>
    public bool DebugFlag { get; private set; }

    /// <summary>An answer to the menu: the hidden J (0x19E2C; the screen gives it for the action <c>HallJ</c>).</summary>
    public const char PasswordAnswer = HallScreens.PasswordKey;

    /// <summary>An answer to the menu: the letter of an entry not shown. The menu routine 0x2CC8C returns only the hotkeys
    /// of its line, and the party menu passes the fixed line DS:05F0 with every entry's letter and J
    /// (<see cref="MenuHotkeys"/>), so a hidden entry's letter comes back: it runs nothing but still clears DS:557D
    /// (0x19CB3: any non-extended key but E and S), so Exit asks for a save again; Escape (0) and space too. Other letters
    /// are not returned.</summary>
    public static readonly object OtherKey = new();

    /// <summary>The hotkeys of the menu routine's line DS:05F0 (v1.3): the eleven entries' letters and J.</summary>
    public const string MenuHotkeys = "CDMTVARLSBEJ";

    /// <summary>DS:557D as the loop holds it (tests).</summary>
    internal bool Saved => _saved;

    private string? _notice;
    private bool[]? _enabled;
    /// <summary>DS:557D: a save was written since the last menu key other than E and S (set at 0x2028F).</summary>
    private bool _saved;
    /// <summary>A save loaded with interface state 0: the menu goes on with its party; Begin runs its memory.</summary>
    private PorGame? _loaded;

    /// <summary>The game's memory when the menu runs in the training hall (PROGRAM 0); null at start-up.</summary>
    public EclMemory? GameMemory { get; set; }

    /// <summary>The program globals of the game the menu works on (the remembered cast target DS:6DB5 goes with a
    /// removed member, s51), or null at start-up before a Load.</summary>
    private GoldBox.Core.Game.SpellGlobals? Globals => (GameMemory ?? _loaded?.Memory)?.SpellGlobals;

    /// <summary>
    /// Whether the character page (View 0x21084, also Modify's) draws the portrait window: only with the portraits flag
    /// DS:49F5 set ($49FF bit 0) and the disk byte DS:5376 = 3 (0x21530–0x2153E). At start-up both hold (0xE965,
    /// 0x19AE7); a Load leaves the save's disk byte and flags (DOSBox-X s25: a state-0 save of disk 2, or with portraits
    /// off, shows Modify's page with no portrait and no box); the hall sets the disk to 3.
    /// CoK's page (<c>tpov_00a8:00a3</c>, read s227) has none, as Curse's and SotSB's.
    /// </summary>
    public bool PortraitShown => !_pagesOnly && Cotab is null && Sotsb is null && Cok is null && ((GameMemory ?? _loaded?.Memory) is not { } m || (CampSettings.Portraits(m) && (m.Disk == 3)));

    /// <summary>A save the hall's Load could not read (not in the original: its saves always fit).</summary>
    public void CouldNotLoad(char slot) => _notice = texts.CouldNotLoad(slot);

    /// <summary>The message an entry left for the bottom line (Drop's farewell, no saves), taken once.</summary>
    public string? TakeNotice()
    {
        var n = _notice;
        _notice = null;
        return n;
    }

    /// <summary>Runs the menu until a game starts (Begin, Load) or Exit is confirmed.</summary>
    public void Run()
    {
        if (Cotab is not null)
        {
            RunCotab();
            return;
        }
        if (Sotsb is not null)
        {
            RunSotsb();
            return;
        }
        if (Cok is not null)
        {
            RunCok();
            return;
        }
        DebugFlag = false;
        RunHall(PorHallRules());
    }

    /// <summary>VM $6DA8 as the menu reads it: a save loaded here (interface state 0) brings its memory; else 0.</summary>
    private ushort HallMask => (GameMemory ?? _loaded?.Memory)?.Read(TrainingHall.HallMaskCell) ?? 0;

    /// <summary>The visit to the hall: a new one each time its menu opens (<c>RunHall</c>).</summary>
    private TrainingVisit Visit { get => field ??= new(KeepTrainingExperience); set; }

    /// <summary>The player option that keeps the experience above one level when a character trains.</summary>
    public Func<bool> KeepTrainingExperience { get; init; } = () => PartyQol.KeepTrainingExperience;

    /// <summary>J and Train on the menu's party, generator and (after a load here) the save's speed and hall mask.</summary>
    private HallTrainer? Trainer() => Resources is not { } r ? null : new HallTrainer
    {
        Ask = ask,
        State = Hall,
        Text = r.HallTexts,
        Resources = r,
        Party = Party,
        Tables = r.Training,
        HallMask = HallMask,
        GameSpeed = (GameMemory ?? _loaded?.Memory)?.GameSpeed ?? 1,
        Random = n => Random.Next(n),
        Halt = Halt,
        ProgramWord = ProgramWord,
        Visit = Visit,
        YesNo = q => YesNo(q, 13, keepHighlight: Sotsb is not null), // "Do you wish to train?" (0x1C80E: 13; SotSB's tpov_016b:1885 leaves the shared cell: DOSBox-X s157 opens on Yes after the gate)
    };

    /// <summary>The yes/no 0x2D9A0; every party-menu question passes prompt colour 14 (the quit 0x19DF7, Drop's two
    /// 0x1B8F7 / 0x1B91C; the Amiga pen 24, hunk 10 +0xA38, +0x23D6, +0x23F2), the training question 13.</summary>
    private bool YesNo(string prompt, byte promptColour = 14, bool keepHighlight = false)
    {
        if (!keepHighlight)
            Highlight.Index = 1;
        return ask(new ChoiceRequest(null, texts.YesNo, false, 1) { MenuPrompt = prompt, MenuPromptColour = promptColour }) is 0;
    }

    // ---- Create ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// Create (0x19EEB): the shell's creation (<see cref="ShellCreate"/>) on PoR's rules (<see cref="CharacterCreation"/>),
    /// with PoR's portrait pick; the character is written to the roster.
    /// </summary>
    public void Create()
    {
        var cc = new CharacterCreation(tables!, Random.Next);
        IReadOnlyList<int> classes = [], alignments = [];
        ShellCreate.Run(Ui, new CreateRules
        {
            Races = [.. CharacterCreation.RaceCodes.Select(texts.Race)],
            PickRace = i => cc.PickRace(CharacterCreation.RaceCodes[i]),
            Genders = [texts.Gender(0), texts.Gender(1)],
            PickGender = cc.PickGender,
            Classes = () => [.. (classes = [.. cc.ClassChoices()]).Select(texts.ClassName)],
            PickClass = i => cc.PickClass(classes[i]),
            Alignments = () => [.. (alignments = [.. cc.AlignmentChoices()]).Select(texts.Alignment)],
            PickAlignment = i => cc.PickAlignment(alignments[i]),
            Roll = () => cc.Roll(items!),
            Character = () => cc.Character,
            Sheet = c => Sheet(c),
            SetName = name =>
            {
                cc.SetName(name.ToUpperInvariant());
                PlaySong?.Invoke(3);
            },
            Portrait = Portrait,
            IconDone = _ => PlaySong?.Invoke(3),
            Save = () => PorWriteRoster(cc.Character),
        });
    }

    /// <summary>
    /// Create's and Remove's roster write. The program's SaveChar (0x1E684) writes over a character of the same name without a word;
    /// ours asks first, as the later games' roster writers do (<see cref="CotabWriteRoster"/>, <see cref="WriteWho"/>):
    /// on No a new name until one is free or accepted. PoR's roster goes by the whole name, so what is typed is the
    /// character's name (docs/re/original-bugs.md "Create or Remove over a character of the same name").
    /// </summary>
    private void PorWriteRoster(EclCharacter c)
    {
        while (roster.Replaced(c.Name) is { } old && !YesNo(texts.Overwrite(old)))
        {
            string name;
            do
                name = Ui.InputText(ShellModify.NamePrompt, EclCharacter.MaxNameLength);
            while (name.Trim().Length == 0);
            c.Name = name.ToUpperInvariant();
        }
        roster.Save(c);
    }

    /// <summary>The portrait pick (0x1CD66): Head and Body step through 1..14 and 1..12; Keep is the only way out.</summary>
    internal void Portrait(EclCharacter c)
    {
        int? lit = 0;
        while (true)
        {
            var a = ask(new SheetRequest(c, ["HEAD", "BODY", "KEEP"]) { Lit = lit });
            lit = null;
            switch (a)
            {
                case 0:
                    c[CharacterCreation.PortraitHead] = (byte)(c[CharacterCreation.PortraitHead] < 14 ? c[CharacterCreation.PortraitHead] + 1 : 1);
                    break;
                case 1:
                    c[CharacterCreation.PortraitBody] = (byte)(c[CharacterCreation.PortraitBody] < 12 ? c[CharacterCreation.PortraitBody] + 1 : 1);
                    break;
                case 2:
                    return;
            }
        }
    }

    /// <summary>The camp Alter's ICON (0x1951F, <see cref="CampContext.EditIcon"/>): the shell's icon editor
    /// (<see cref="ShellIcon"/>), creation's last step too.</summary>
    public void EditIcon(EclCharacter c)
    {
        ShellIcon.Run(Ui, c);
        if (Cotab is null && Sotsb is null && Cok is null)
            PlaySong?.Invoke(3);
    }

    // ---- Modify -----------------------------------------------------------------------------------------------------

    /// <summary>
    /// Modify Character (0x1BA1E) on the current character: refused with the name and <c>PartyMsg.CantModify</c> when it has
    /// experience; else the shell's screen (<see cref="ShellModify"/>) on PoR's rules (<see cref="CharacterModify"/>; no name
    /// field). Nothing is written to the roster: the party's record changes.
    /// </summary>
    public void Modify()
    {
        if (Party.Current is not { } c)
            return;
        if (!CharacterModify.CanModify(c))
        {
            _notice = texts.CantModify(c.Name);
            return;
        }
        var m = new CharacterModify(tables!, items!, c);
        ShellModify.Run(Ui, c, new ModifyRules { Field = () => m.Field, Press = m.Press, Sheet = () => Sheet(c) });
    }

    // ---- the others -------------------------------------------------------------------------------------------------

    /// <summary>
    /// View (V at 0x19D13, shown with a current character: 0x19D23 calls 0x21AED, the routine the camp's V calls at
    /// 0x197B3): the character page (0x21084, with the portrait rule of <see cref="PortraitShown"/>) and the View menu
    /// after its prompt: Items, Spells, Trade, Drop as the character has them (<see cref="FightItemScreens.ViewEntries"/>;
    /// DS:49F3 is 0 here) and Exit. Home / End do nothing (the loop has no member selection); Exit or Escape go back to
    /// the party menu, where Home / End pick the member. The entries run
    /// <see cref="CharacterView"/>'s screens, the camp's.
    /// </summary>
    public void View()
    {
        var t = ViewTrade();
        try
        {
            CharacterView.Run(t, Venue.PartyMenu, ViewPage);
        }
        finally
        {
            PickScreen = false;
            PickText = null;
            TextOverPage = null;
        }
    }

    /// <summary>View's trade context on the menu's party (<see cref="View"/>): the camp's screens' rules here.</summary>
    internal TradeContext ViewTrade()
    {
        // The camp's screens on the menu's party. The party menu draws no text window: our notices (commands not built
        // yet) go on its bottom line. No pool or treasure list here.
        // Curse: the menu's game (the hall's, a Load's or the new game made for it) carries the kit: Curse's spell table
        // DS:37DC and magic-user slot rows DS:44AB. The Items page's Ready tpov_00af:1ed6 is the one routine every venue
        // reaches (callers tpov_005a:1673, the Items page, and the camp's), so its item handler tpov_00af:1b04
        // (CotabItemHandler) runs here as in the camp; View's S lists through the kit's table on a module.
        var cotabKit = Cotab is null ? null : Cotab.Hall?.Kit ?? (Party.Members.Count > 0 ? CotabGame().Kit : null);
        // Champions, Death Knights and SotSB keep their table in the running game's kit.
        var spellTable = Resources?.Spells ?? cotabKit?.Spells
            ?? (Cok is not null ? _cokGame?.Kit?.Spells : Sotsb is not null ? _sotsbGame?.SotsbSpellKit?.Spells : null);
        var memory = GameMemory ?? _loaded?.Memory;
        // The Items page's box (1, 21)–(38, 22) is the program's print (Trade's scribe warning, START 0x77F8 / Amiga
        // hunk 10 +0x5616; Drop's, Sell's and Id's where built): the Amiga's waits speed × 2 ticks after each word (hunk
        // 25 +0x1286, read s47: no typing flag), DOS's types per character only while DS:4A00 is set (only PRINT sets
        // it). Its text is drawn over the page (TextOverPage) while the command talks.
        var typing = new PacedPause();
        var box = new TextWindow
        {
            Typed = () =>
            {
                if (memory is { TypesText: true, GameSpeed: > 0 } m)
                    typing.Wait(TimeSpan.FromMilliseconds(ShellTiming.TypedCharacterMs(m.GameSpeed)), d => ask(new DelayRequest(d) { Chained = true }));
            },
        };
        TradeContext t = null!;
        t = new TradeContext
        {
            LightWord = i => Highlight.Index = i,
            Dialog = new Dialog(ask, box),
            TalkOverItemsPage = on => TextOverPage = on ? box : null,
            FrameOverItemsPage = on => TextOverPageFramed = on,
            Text = Resources?.Texts ?? new GameText(),
            CombatTexts = CombatTexts,
            Party = Party,
            Pool = new uint[7],
            // DS:49F3 = 0: Ready of an item with a handler (0x2250A → 0x2AEEA) runs it here too.
            ItemEffects = () => new EffectHandlers(n => Random.Next(n))
            {
                Cotab = Cotab is not null || Cok is not null,
                Cok = cotabKit is { Cok: true } || Cok is not null, // the item power's id and handler (CokItemCalls)
                Dkk = cotabKit is { Dkk: true } || IsDkk,
                CotabClassLevels = (cotabKit ?? _cokGame?.Kit)?.CotabClassLevels, // Strength's pass
                List = () => Party.Members,
                CurrentCharacter = () => Party.Current,
            },
            // Curse: its own item handler tpov_00af:1b04 (CotabItemHandler.Ready), not PoR's 0x2AEEA.
            CotabItemRules = cotabKit is { Program: FightProgram.Cotab, Sotsb: false, Cok: false } ik ? (ik.Spells, ik.CotabMageSlotRows) : null,
            // CoK: its own item handler tpov_00a8:1d96 (CokItems.Handler), not Curse's.
            CokItemRules = cotabKit is { Cok: true } || Cok is not null,
            Dkk = IsDkk, // View's Heal (tpov_0092)
            CokMemberPick = cotabKit is { Cok: true } || Cok is not null, // CoK: tpov_00a8:3334 / tpov_00e6:32c7
            // CoK's start menu: its stat pass tpov_00e6:0d20 on the loaded game (PoR's StatRecalc would read PoR's offsets)
            CotabRecalculate = Cok is not null
                ? _cokGame?.Vm.CokStatRecalc ?? (Cok.Program?.Invoke() is { } program ? program.Recalc.Stat : _ => { }) : null,
            Treasure = [],
            Random = n => Random.Next((ushort)n),
            Word =Resources?.ItemWord ?? (_ => null),
            CotabNames = Resources?.CotabItemNames ?? false,
            PodNames = Resources?.PodItemNames ?? false,
            IsScroll = Resources?.IsScroll ?? (_ => false),
            ItemTypes = items ?? Resources?.ItemTypes,
            Halt = Halt,
            // S (0x21D05: 0x239D6 kind 0, action 0), the call every caller of 0x21AED makes: the memorised list on the
            // list's own screen with Exit; S is in the redraw set, so the page comes back after it.
            ShowMemorised = Resources is { } r && spellTable is { } table
                ? () => SpellLists.ShowMemorised(t.Dialog, t.Text, r, ViewSpells(table, r, cok: cotabKit is { Cok: true } || Cok is not null), t.Current)
                : null,
            MessagesOnBottomLine = true,
            ItemsPage = (c, entries, row, name) => ItemsPage(c, entries, row, name),
            Coins = Coins,
            Memory = memory,
            PickMenu = Resources?.TargetMenu,
            Cotab = Cotab is not null || Cok is not null, // CoK too (as the camp: ClientPlayer Cotab). Curse's View entries (tpov_00af:0b70: Heal, Cure)
            Sotsb = Sotsb is not null, // SotSB's (tpov_0100:0d0f: Heal, Cure; DOSBox-X s156, the start menu's View)
            // Trade's START 0x3379 with DS:49F3 = 0 (case 0: everything inside the outer frame blanked); the member pick
            // then draws the party list in the party menu's layout with its pick lit (DOSBox-X s42, the hall of slot C).
            InterfaceRedraw = () =>
            {
                PickScreen = true;
                PickText = box; // Curse's Heal / Cure write their panel line into it (tpov_00ed:1788)
            },
            RosterDrawnLit = who => PickLit = who,
        };
        return t;
    }

    /// <summary>
    /// View's spell lists (S): Curse's castable test <c>tpov_00c2:0a74</c> mode 0 outside a fight (CotabSpellLists);
    /// SotSB's own <c>tpov_0113:0b3e</c> with <c>:0000</c> (<see cref="FightSpells.SotsbCanCast"/>, as the camp's), which
    /// the lists test before Curse's; CoK's own <c>tpov_00ba:0b21</c> (<see cref="CokSpellLists"/>) when <paramref name="cok"/>.
    /// </summary>
    internal CampSpells ViewSpells(SpellTable table, ClientResources r, bool cok = false) => new(table, cok ? CokSpellLists.IsScroll : it => r.ItemSlot(it) is > 10 and < 14)
    {
        Cok = cok,
        Dkk = IsDkk,
        Gtsf = Cotab is { Gtsf: true },
        CotabCastable = Cotab is { } hooks ? (c, id) => FightSpells.CotabCanCast(table[id & 0x7F].CastClass, c, false, hooks.Gtsf) : null,
        SotsbCastable = Sotsb is not null ? (c, id) => FightSpells.SotsbCanCast(table[id & 0x7F].CastClass, c, false, false) : null,
    };

    private CombatText CombatTexts => Resources?.CombatTexts ?? new CombatText();

    private string ItemName(byte[] item) =>
        ItemNames.Compose(item, Resources?.ItemWord ?? (_ => null), Party.Members.Any(m => m.HasEffect(5)), Resources?.CotabItemNames ?? false, Resources?.SotsbItemNames ?? false, Resources?.PodItemNames ?? false, Resources?.CokItemNames ?? false).Trim().ToUpperInvariant();

    /// <summary>
    /// View's Items (0x21F32): its page (<see cref="ItemsPages"/>, black outside a fight) with the list routine 0x2D669,
    /// which puts the shared cell on the first entry on entry (0x2D6B9). The entry picked and the row it applies to.
    /// </summary>
    public ListAnswer ItemsPage(EclCharacter c, IReadOnlyList<string> words, int row, Func<byte[], string>? itemName = null)
    {
        var text = CombatTexts;
        var page = ItemsPages.Build(text, c, DqkBundles.Listed(c), itemName ?? ItemName, row, grey: false,
            WeaponSetQol.On ? it => WeaponSetQol.MarkLetter(c, it, Resources?.ItemTypes) : null);
        // ours (ITEM DETAILS, standard since s207): the mark a click opens the details page with
        page.Texts.Add((PartyQol.DetailsColumn, 3, PartyQol.DetailsWord, 11));
        // SotSB's menu tpov_016b:13ee keeps the shared cell DS:8A61 (no reset): the page opens on the entry View's menu
        // left lit and, after a command, on that command (DOSBox-X s158: Use on an unreadied item leaves USE lit).
        if (Sotsb is null)
            Highlight.ItemList();
        else if (_sotsbItemsWord is int word)
            Highlight.Index = word;
        // 0x2D766 with the position word (0 on entry, 0x21F5F; then the row, kept through 0x21F32's loop): the list
        // routine's global top goes to the row at most, so after View's Items a Create shows its list labels.
        Highlight.ListEntered(page.Selected, page.Rows.Count);
        int exit = words.Count; // the shell's words, then EXIT
        var answer = ask(new CharacterPageRequest(page, [.. words, "EXIT"], null, exit) { ItemsPage = true })
            as ListAnswer ?? new ListAnswer(exit, row);
        if (Sotsb is not null && answer.Action >= 0 && answer.Action < exit)
            _sotsbItemsWord = answer.Action;
        return answer;
    }

    /// <summary>
    /// START 0x3379 drew case 0 for Trade's member pick (the party menu and the hall, DS:49F3 = 0): the screen inside
    /// the outer frame blank but for the party list (the party menu's layout) with <see cref="PickLit"/> lit, until the
    /// next page. Set by the item and money Trade (<see cref="TradeContext.InterfaceRedraw"/>).
    /// </summary>
    public bool PickScreen { get; set; }

    /// <summary>The text window View's commands write over the pick screen (Curse's Cure: <c>tpov_00ed:1788</c>'s name
    /// on row 18 and "is not diseased" from row 19, DOSBox-X s116 in the hall); null when nothing writes there.</summary>
    public TextWindow? PickText { get; set; }

    /// <summary>The member the pick lights (START 00BA:2CA1), or null for nobody.</summary>
    public EclCharacter? PickLit { get; set; }

    /// <summary>
    /// The venue's text window while an Items command (Sell, Id) talks over the Items page: its box (1, 21)–(38, 22) is
    /// drawn over the page, and the overlay stays up for the command's yes/no and row-24 messages. Null otherwise.
    /// </summary>
    public TextWindow? TextOverPage { get; set; }

    /// <summary>While an item handler's text (Ready → 0x2AEEA → START 0x16EC) shows over the Items page: the text window
    /// framed again and (1, 17)–(38, 22) its own, not only the box rows 21–22. The Amiga's window routine (hunk 25
    /// +0x19F4) draws the frame column of rows 16–23 again: the list's kept pixels there go.</summary>
    public bool TextOverPageFramed
    {
        get => _textOverPageFramed;
        set
        {
            _textOverPageFramed = value;
        }
    }

    private bool _textOverPageFramed;

    /// <summary>
    /// Drop money's coin pick and amount (0x234E1): the coin list over View's page (the money lines are its rows, the
    /// coin-type prompt in colour 13, then Exit; 0x2D669 stores 1 in the cell), then the amount (input 0x24F1D) on row
    /// 24 (0x24F1D: digits only, clamped to the count held as they are typed, Backspace, Return; Escape answers 0).
    /// Null when the player leaves the list. <paramref name="words"/>: the money Trade's texts (0x23190), null Drop's.
    /// </summary>
    public (int Kind, ushort Amount)? Coins(EclCharacter c, IReadOnlyList<int> kinds, CoinTexts? words = null)
    {
        var text = CombatTexts;
        var r = Resources ?? new ClientResources();
        var order = SheetRules.MoneyKinds(c).Where(kinds.Contains).ToList();
        int width = order.Count == 0 ? 0 : order.Max(k => SheetRules.CoinName(r, k).Length);
        var page = new CombatPage
        {
            FrameRows = [0, 23],
            Rows = [.. order.Select(k => SheetRules.CoinName(r, k).PadLeft(width) + " " +
                                         FightItemScreens.Coins(c, k).ToString(System.Globalization.CultureInfo.InvariantCulture))],
            RowCol = ShellSheetPage.MoneyNameEnd + 1 - width,
            FirstRow = ShellSheetPage.MoneyFirstRow,
            LastRow = Math.Max(ShellSheetPage.MoneyFirstRow, ShellSheetPage.MoneyFirstRow + order.Count - 1),
        };
        Highlight.ItemList();
        Highlight.ListEntered(0, order.Count); // the position word 0 before the call (Drop 0x2365B, the money Trade 0x2335A)
        var a = ask(new CharacterPageRequest(page, [text[CombatMsg.ViewExit].Trim()], (words?.Title ?? text[CombatMsg.SelectCoin]).Trim() + " ", 0)
        {
            Sheet = c,
            PickRows = true,
        }) as ListAnswer;
        if (a is null || a.Action != PageRequest.RowPicked || a.Row < 0 || a.Row >= order.Count)
            return null;
        int kind = SheetRules.PickedCoin(r, order[a.Row], c); // 0x234E1 / 0x23190 → 0x2581C
        string prompt = GameText.Cat(GameText.Cat(words?.HowMuch ?? text[CombatMsg.HowMuch], SheetRules.AmountCoinName(r, kind)),
            words?.WillYou ?? text[CombatMsg.WillYouDrop]).TrimEnd();
        // The input 0x24F1D: digits up to the count held (a larger number becomes the count as it is typed), Escape 0.
        var typed = (ask(new TextRequest(prompt, true, 6) { Maximum = FightItemScreens.Coins(c, kind) }) as string);
        ushort amount = ushort.TryParse(typed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : (ushort)0;
        return (kind, amount);
    }

    /// <summary>
    /// View's page: the engine's character page of <paramref name="c"/> (<see cref="Sheet"/>, drawn by the party menu's
    /// screen) with the shell's View words under it (<see cref="GoldBox.Core.Shell.ShellView"/>, backlog step 18b merge step
    /// 9; every caller of View: the party menu, the camp, shop, temple and loot menus). The word picked, or the last (EXIT)
    /// on Escape.
    /// </summary>
    public int ViewPage(EclCharacter c, IReadOnlyList<string> words)
    {
        _sotsbItemsWord = null;
        return ask(new SheetRequest(c, words)
        {
            Prompt = "",
            PartySelect = false,
            CancelAction = words.Count - 1,
            IsView = true,
        }) is int a ? a : words.Count - 1;
    }

    private bool _pagesOnly;

    /// <summary>A flow with no menu of its own, for the pages of a module whose hall runs elsewhere (Pools of Darkness's on
    /// the explore screen): what <see cref="GoldBox.Client.Screens.PartyMenuScreen"/> needs to show them.</summary>
    public static PartyMenuFlow PagesOnly(Func<PlayerRequest, object?> ask, ClientResources resources, MenuHighlight highlight) =>
        new(ask, new PartyMenuTexts(null, resources), null, null, null!, 1)
            { Resources = resources, Highlight = highlight, _pagesOnly = true };

    /// <summary>SotSB's Items page <c>tpov_0100:136a</c> sets DS:8A61 back to the word its menu returned after each
    /// command (a yes/no in between moved the cell): the word, until View's page is shown again.</summary>
    private int? _sotsbItemsWord;

    /// <summary>
    /// The engine's character page of <paramref name="c"/> by the game's rule (<see cref="SheetRules"/>: SotSB's record on
    /// SotSB, PoR's and Curse's otherwise), the readied weapon and armour from <paramref name="table"/> (ours, option WEAPON
    /// SETS: the spare weapon).
    /// </summary>
    public ShellSheet Sheet(EclCharacter c, BaseItemTable? table = null)
    {
        var r = Resources ?? new ClientResources();
        table ??= items ?? r.ItemTypes;
        bool detect = Party.Members.Any(m => m.HasEffect(5));
        if (Sotsb is not null)
            return SheetRules.Sotsb(r, c, GameMemory?.GameMode ?? 0, SotsbEquipment?.Invoke(c) ?? [],
                it => ItemNames.ComposeSotsb(it, r.ItemWord, detect).Trim().ToUpperInvariant());
        byte[]? weapon = null, armour = null;
        if (c.Items.Count > 0 && table is not null)
        {
            var eq = FightRules.Equipment(c, table);
            weapon = eq[FightRules.SlotWeapon];
            armour = eq[FightRules.SlotBodyArmour];
        }
        return SheetRules.Por(r, c, weapon, armour,
            it => ItemNames.Compose(it, r.ItemWord, cotab: r.CotabItemNames, sotsb: r.SotsbItemNames, pod: r.PodItemNames, cok: r.CokItemNames).Trim().ToUpperInvariant(),
            WeaponSetQol.Spare(c, weapon, table), CokSheetNames());
    }

    /// <summary>Remove: SaveChar (0x1E684) of the current character (<see cref="PorWriteRoster"/>: asked first when the
    /// roster has the name), then 0x1CC10.</summary>
    public void Remove()
    {
        if (Party.Current is not { } cur)
            return;
        PorWriteRoster(cur);
        PartyMenu.RemoveCurrent(Party, Globals);
    }

    /// <summary>Drop (0x1B8B6): asked twice, then the character leaves for good (its roster file stays).</summary>
    public void Drop()
    {
        if (Party.Current is not { } c)
            return;
        if (YesNo(texts.DropForever(c.NameInText)) && YesNo(texts.AreYouSure))
        {
            RowMessage(c[PartyMenu.InPlay] == 0 ? texts.DumpOutBack(c.NameInText) : texts.BidsFarewell(c.NameInText));
            PartyMenu.RemoveCurrent(Party, Globals); // tpov_0078:3291 after the message
        }
        else
            RowMessage(texts.SighOfRelief(c.NameInText));
    }

    /// <summary>START 0x2233 (read s173 from Drop, 0x1B8B6): row 24 cleared, the text at column 0 in colour 10, PauseOnly
    /// (<see cref="ShellTiming.Message"/>), row 24 cleared again. Speed 0 waits
    /// nothing, so nothing is seen.</summary>
    private void RowMessage(string text)
    {
        if (ShellTiming.Message((GameMemory ?? _loaded?.Memory)?.GameSpeed ?? 1) is { Ticks: > 0 } pause)
            ask(new DelayRequest(pause) { BottomLine = (text, TextWindow.ScriptColour) });
    }

    /// <summary>Load (0x1F5E8): a slot of the saves present; the game goes on from it.</summary>
    private void Load()
    {
        if (PickSlot() is not { } slot || LoadGame is null)
            return;
        PorGame g;
        try
        {
            // A game that goes on (interface state not 0) is started before its vector 4 runs, as Begin's is: the
            // entry may open the game's screens (the training hall), which the screen shows once it has handed over.
            g = LoadGame(slot, Random.Seed, s =>
            {
                if (s.LoadedInterfaceState != 0)
                    Started = s;
            });
        }
        catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
        {
            Started = null;
            // Not in the original (its saves always fit): a save this module refuses (another module or version).
            Console.Error.WriteLine($"load {slot}: {e.Message}");
            _notice = texts.CouldNotLoad(slot);
            return;
        }
        if (g.LoadedInterfaceState != 0)
        {
            Started = g;
            return;
        }
        // 0x19D8A: a save with interface state 0 (written here or in the training hall) leaves the menu up with its
        // party, the first member current (0x1FB99).
        _loaded = g;
        Party.Members.Clear();
        if (g.Memory.Party is { } p)
            Party.Members.AddRange(p.Members);
        Party.CurrentIndex = Party.Members.Count > 0 ? 0 : -1;
    }

    /// <summary>Load's slot menu: the letters A–J of the saves present and no Exit word (0x1F5FF–0x1F6C3 builds the list
    /// from the letters only; DOSBox-X s21); Escape gives up. Curse: its own prompt
    /// ("Load Which Game: ", module key PartyMsg.LoadWhich; DOSBox-X s120). The slot, or null (none, Escape).</summary>
    public char? PickSlot()
    {
        bool loads = LoadGame is not null || Cotab is not null || Sotsb is not null || Cok is not null;
        if (Saves is { } book && loads)
        {
            // QoL save list page (docs/saves-qol.md), in place of the letter menu
            if (book.LoadEntries().Count == 0)
            {
                _notice = texts.NoSaves;
                return null;
            }
            return SavePages.PickLoad(book, ask);
        }
        var slots = SaveSlots?.Invoke() ?? [];
        if (slots.Count == 0 || !loads)
        {
            _notice = texts.NoSaves;
            return null;
        }
        var words = slots.Select(s => s.ToString()).ToList();
        if (ask(new ChoiceRequest(null, words, false, words.Count) { MenuPrompt = CT("LoadWhich") ?? ST("LoadWhich") ?? texts.LoadWhich }) is not int k
            || k < 0 || k >= slots.Count)
            return null;
        return slots[k];
    }

    /// <summary>
    /// The save 0x1FD3E from the menu: the slot menu (the camp's words, <see cref="PartyMenuTexts.SaveSlots"/>; Escape
    /// gives up), then <see cref="SaveGame"/>. Returns whether a save was written (DS:557D := 1 at 0x2028F).
    /// </summary>
    private bool SaveMenu()
    {
        if (SaveGame is null)
        {
            _notice = texts.NotBuilt(texts.MenuItem((int)PartyMenuItem.Save));
            return false;
        }
        char slot;
        if (Saves is { } book)
        {
            // QoL save list page (docs/saves-qol.md), in place of the slot menu
            if (SavePages.PickSave(book, ask) is not { } picked)
                return false;
            slot = picked;
        }
        else
        {
            var (items, keys) = texts.SaveSlots;
            if (ask(new ChoiceRequest(null, items, false, -1) { MenuPrompt = texts.SaveWhich, Hotkeys = keys }) is not int i
                || i < 0 || i >= items.Count || keys[i] is < 'A' or > 'J')
                return false;
            slot = keys[i];
        }
        if (SaveGame(slot, Party, SaveTarget) is { } problem)
        {
            _notice = problem;
            return false;
        }
        return true;
    }
}

/// <summary>
/// The party menu's words: the program's own (DS tables and GAME.OVR strings, <see cref="PorTextCatalog"/> keys
/// <c>PartyMsg.*</c>), or short wordings of ours where the program or module does not hold them (an older module).
/// </summary>
public sealed class PartyMenuTexts(PorProgramData? program, ClientResources resources)
{
    private string? T(string key) => program?.Text("PartyMsg." + key);

    /// <summary>A PartyMsg text in the program's case, or null.</summary>
    public string? Text(string key) => T(key);

    /// <summary>DS:0619 + 42·i: the menu entries (v1.3).</summary>
    public string MenuItem(int i) =>
        program?.PascalString(0x619 + 42 * i, 40) is { Length: > 0 } s ? s : ((PartyMenuItem)i).ToString();

    public string QuitToDos => T("QuitToDos") ?? "QUIT? ";
    public string AreYouSure => T("AreYouSure") ?? "SURE? ";
    public string AddPrompt => T("AddPrompt") ?? "ADD: ";
    public string LoadWhich => T("LoadWhich") ?? "LOAD: ";
    /// <summary>The save's slot menu (0x1FCAB, 0x1FCBD), the camp's words.</summary>
    public string SaveWhich => resources.Texts[Msg.SaveWhich].TrimEnd();
    public (List<string> Items, string Hotkeys) SaveSlots => CampScreens.ParseMenu(resources.Texts.Original(Msg.SaveSlots));

    public IReadOnlyList<string> AddExit => Words(T("AddExit"), ["ADD", "EXIT"]);
    public IReadOnlyList<string> YesNo => Words(program?.Text("CombatMsg.YesNo"), ["YES", "NO"]);
    /// <summary>The lists' Exit word: the first word of the menu's Exit entry.</summary>
    public string Exit => MenuItem((int)PartyMenuItem.Exit).Split(' ')[0].ToUpperInvariant();

    /// <summary>View's prompt (0x21AC7, "View:": the words follow at once, as in the fight's View).</summary>
    public string ViewPrompt => (program?.Text("CombatMsg.ViewPrompt") ?? "VIEW:").ToUpperInvariant();

    /// <summary>View's words (0x21AA6–0x21AC2, the program's, each with its trailing space trimmed).</summary>
    public string ViewWord(ViewEntry e) =>
        (program?.Text("CombatMsg.View" + e) ?? e.ToString()).Trim().ToUpperInvariant();

    public string DropForever(string name) => (T("Drop") ?? "DROP ") + name + (T("Forever") ?? "? ");
    /// <summary>Ours: the program does not ask.</summary>
    public string Overwrite(string name) => "OVERWRITE " + name.ToUpperInvariant() + "? ";
    public string DumpOutBack(string name) => (T("YouDump") ?? "") + name + (T("OutBack") ?? " IS GONE.");
    public string BidsFarewell(string name) => name + (T("BidsFarewell") ?? " IS GONE.");
    public string SighOfRelief(string name) => name + (T("SighOfRelief") ?? " STAYS.");
    public string CantModify(string name) => name + (T("CantModify") ?? " HAS EXPERIENCE: NO CHANGES.");
    public string NotBuilt(string what) => what.ToUpperInvariant() + ": NOT IN THIS BUILD YET.";
    public string NoSaves => "NO SAVED GAMES FOUND.";
    /// <summary>Client only: a save the module refuses (<see cref="GoldBox.Data.Module.Por.PorEngineSave.Check"/>).</summary>
    public string CouldNotLoad(char slot) => $"SAVE {slot} COULD NOT BE LOADED.";

    public string Race(int code) => resources.Race(code) ?? $"RACE {code}";
    public string Gender(int g) => resources.Gender(g) ?? (g == 0 ? "MALE" : "FEMALE");
    public string ClassName(int code) => resources.ClassName(code) ?? $"CLASS {code}";
    public string Alignment(int a) => resources.Alignment(a) ?? $"ALIGNMENT {a}";

    private static IReadOnlyList<string> Words(string? line, string[] fallback) =>
        line is { Length: > 0 } ? line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToUpperInvariant()).ToList() : fallback;
}

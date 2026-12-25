using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// What Curse's start menu needs from the Client (<see cref="PartyMenuFlow.Cotab"/>): its game, saves, roster folder and
/// texts. docs/re/cotab-start-menu.md.
/// </summary>
public sealed class CotabMenuHooks
{
    /// <summary>A new game for the menu's party (<see cref="PorGame.CotabNewGame"/>), not run.</summary>
    public required Func<EclParty, CotabStartState, PorGame> NewGame { get; init; }

    /// <summary>The menu's Load of a slot (<see cref="PorGame.LoadCotabSave"/>, nothing run; the loader's roster erase is
    /// not followed, user s193). Throws <see cref="FormatException"/> / <see cref="IOException"/> for a save it cannot read.</summary>
    public required Func<char, PorGame> Load { get; init; }

    /// <summary>The save writer on a game (<see cref="PorGame.SaveCotab"/>, written as an engine save); null when written,
    /// else what went wrong.</summary>
    public required Func<char, PorGame, string?> Save { get; init; }

    /// <summary>The Curse roster folder: the program's own <c>NAME.GUY</c> / <c>.SWG</c> / <c>.FX</c> files.</summary>
    public required string RosterFolder { get; init; }

    /// <summary>The program's texts by catalogue key (the module's <c>text/en.json</c>).</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The next new game's start (<see cref="CotabStartState"/>): facing 0 at start-up, 2 after a reset.</summary>
    public CotabStartState Start { get; set; } = CotabStartState.StartUp;

    /// <summary>The title menu (Play / Demo) START's main program shows before this start menu, by its time-out
    /// (<see cref="CotabTitle.TimeOut"/>: at start-up and after a demo run); null: none.</summary>
    public TimeSpan? TitleTimeOut { get; init; }

    /// <summary>The game is Gateway to the Savage Frontier (Curse's menu with its own texts and rules).</summary>
    public bool Gtsf { get; init; }

    /// <summary>The running game when the menu is the training hall (PROGRAM 0); null at the start menu.</summary>
    public PorGame? Hall { get; set; }

    /// <summary>Curse's program (<c>--cotab DIR</c>): Create and Train read their tables from it; null: not offered.</summary>
    public GoldBox.Characters.CotabProgram? Program { get; init; }

    /// <summary>The original bugs Create and Train fix in play (docs/re/original-bugs.md "Thief skills +7").</summary>
    public GoldBox.Characters.CotabTraining.Fixes Fixes { get; init; } = GoldBox.Characters.CotabTraining.Fixes.Fixed;
}

public sealed partial class PartyMenuFlow
{
    /// <summary>Curse's start menu (<c>tpov_00a7:01cc</c>) in place of PoR's party menu; null: PoR's.</summary>
    public CotabMenuHooks? Cotab { get; init; }

    /// <summary>The Curse game the menu works on: the hall's, a Load's, or the new game made for Begin / Save / Add.</summary>
    private PorGame? _cotabGame;

    private string? CT(string key) => Cotab?.Texts.TryGetValue("PartyMsg." + key, out var s) == true ? s : null;

    /// <summary>The second start word is the program's debug word (the start menu's J of Curse, SotSB and CoK).</summary>
    private bool GivenDebugWord(string? word) => CotabTitle.IsDebugWord(CotabTitle.ParamStr(ProgramWord(), 2), word);

    private string CotabEntry(CotabMenuEntry e) => CT("MenuEntry" + (int)e) is { Length: > 0 } s ? s : e.ToString();

    /// <summary>
    /// PROGRAM 8's question after the end game and the hall (<c>tpov_003c:31dd</c>): <c>tpov_0104:11e4(0xF, 10, 0xD,
    /// <paramref name="question"/>)</c> (prompt colour 13); on Y the save writer <c>tpov_00a1:3f5e</c> with its slot menu
    /// (<see cref="SaveMenu"/>). Returns whether a save was written.
    /// </summary>
    public bool CotabEndSaveQuestion(string question)
    {
        if (Cotab?.Hall is { } hall)
        {
            _cotabGame = hall;
            Party = hall.Memory.Party ??= new EclParty();
            GameMemory = hall.Memory;
        }
        return YesNo(question, 13) && SaveMenu();
    }

    /// <summary>The game the menu's entries work on, made when first needed (<see cref="CotabMenuHooks.NewGame"/>): its VM
    /// runs LoadChar's recalculations for Add, its memory is what Save writes before Begin.</summary>
    private PorGame CotabGame()
    {
        if (_cotabGame is null)
        {
            _cotabGame = Cotab!.NewGame(Party, Cotab.Start);
            _cotabGame.Memory.GameMode = 0; // the menu's DS:4FD3 = 0 while it runs
        }
        _cotabGame.Memory.Party = Party;
        GameMemory = _cotabGame.Memory;
        return _cotabGame;
    }

    /// <summary>
    /// START's title menu (root:017f–01ca, and root:02d1–031f after a demo run): <c>tpov_0104:03d8</c> with the prompt
    /// root:0006 and the words root:0025 (colours 13 / 10 / 15), under the time-out DS:72B0 that answers D (DS:72B4).
    /// True: D, the demo (DS:4FD5 = 1). Escape answers 0, which is not D. Without the module's texts (an older import)
    /// the menu is left out.
    /// </summary>
    private bool CotabTitleMenu(TimeSpan timeOut)
    {
        if (CT("TitlePrompt") is not { } prompt || CT("TitleWords") is not { } line)
            return false;
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2)
            return false;
        Highlight.Index = 0;
        var answer = ask(new ChoiceRequest(null, words, false, CotabTitle.Play)
        {
            MenuPrompt = prompt, MenuPromptColour = 13, PromptAsIs = true, TimeOut = (timeOut, CotabTitle.Demo),
            BlankScreen = true,
        });
        return answer is int i && CotabTitle.StartsDemo(i);
    }

    /// <summary>
    /// <c>tpov_00a7:01cc</c>: DS:4FD3 kept and set to 0, DS:75A1 = 0; then the shell's hall (<see cref="ShellHall"/>) with
    /// Curse's rules: the enabled entries (<see cref="CotabStartMenu.Enabled"/>), Home / End the member (the set CS:013D),
    /// every answer but E and S clearing DS:5D0B, J the debug word (DOS) or free training (the Amiga's hook), and the
    /// routines of the menu. Begin returns (the area loop follows); Exit quits.
    /// </summary>
    private void RunCotab()
    {
        var hooks = Cotab!;
        if (hooks.Hall is { } hall)
        {
            _cotabGame = hall;
            Party = hall.Memory.Party ??= new EclParty();
            GameMemory = hall.Memory;
        }
        if (hooks.Hall is null && hooks.TitleTimeOut is { } timeOut && CotabTitleMenu(timeOut))
        {
            // The demo (root:01f6–0236): disk 1, game speed 9, no code wheel and no start menu; the area loop then
            // starts script 82 with nobody in the party (EclVm.NewGameAlternate).
            var demo = hooks.NewGame(new EclParty(), hooks.Start with { Demo = true });
            Party = demo.Memory.Party ?? Party;
            GameMemory = demo.Memory;
            Started = demo;
            demo.RunCotabBegin();
            return;
        }
        byte modeAtEntry = _cotabGame?.Memory.GameMode ?? 4; // the start-up's DS:4FD3 = 4
        if (_cotabGame is not null)
            _cotabGame.Memory.GameMode = 0;
        bool saved = false; // DS:5D0B
        bool debug = false; // DS:75A1
        // Curse's Amiga free training (A4 -0x2484, DOS's DS:75A1; cleared at each entry, h0:176d6): set by J with no word
        // (h0:17230). Its Train (h0:168e8) skips the same tests as DOS's Train with DS:75A1 (CotabTraining.Check).
        bool[]? enabled = null;
        var rules = new HallRules
        {
            Before = () =>
            {
                bool hallOrDebug = (_cotabGame?.Memory.Read(CotabStartMenu.HallCell) ?? 0) != 0 || debug;
                enabled = CotabStartMenu.Enabled(Party.Current, hallOrDebug, enabled);
            },
            Offered = e => CotabItem(e) is { } k && enabled![(int)k],
            Picked = e =>
            {
                // every key but E and S clears DS:5D0B (Escape and a hidden entry's letter too)
                if (e is not (HallEntry.Save or HallEntry.Exit))
                    saved = false;
                // The menu's hotkey line DS:052A has all thirteen words (C D M T H V A R L S B E J), the shown entries or
                // not: the hotkey moves DS:72AE to its word there (tpov_0104:03d8 at :06fe), so V leaves the cell on the
                // 6th entry and a View menu of five words opens on its first (DOSBox-X s116: TRADE lit after the hall's V).
                if (e is { } h && CotabItem(h) is { } k)
                    Highlight.Chosen((int)k);
            },
            Create = CotabCreate,
            Train = () => CotabTrain(debug), // tpov_00a7:4d07 / h0:168e8 with the flag: no status, gold, fee or hall test
            Modify = CotabModifyEntry,
            CanRename = CanRename,
            Rename = Rename,
            ChangeClass = CotabChangeClass,
            Delete = CotabDrop,
            View = () =>
            {
                CotabGame();
                View();
            },
            Add = CotabAdd,
            Remove = () =>
            {
                if (Party.Current is { } cur && CotabStartMenu.RemoveDrops(cur))
                    CotabDrop();
                else
                    CotabRemove();
            },
            Load = CotabLoad,
            Save = () =>
            {
                if (Party.Members.Count > 0)
                    saved = SaveMenu() || saved;
            },
            Begin = () =>
            {
                var g = _cotabGame;
                ushort endGame = g?.Memory.Read(CotabStartMenu.EndGameCell) ?? 0;
                if (!CotabStartMenu.BeginAllowed(Party.Members.Count, endGame, demo: false))
                    return false;
                // PROGRAM 0's menu after its Load (an empty party's): the program returns into the hall's script over the
                // loaded script area; here the running script is dropped and the loaded game entered as the start menu's
                // Begin enters it (HallBeginLoadedException; cotab-start-menu.md section 7).
                if (hooks.Hall is { } running && g is not null && !ReferenceEquals(g, running))
                    throw new HallBeginLoadedException(g, modeAtEntry, _cotabLoadedSlot);
                if (hooks.Hall is not null)
                {
                    // PROGRAM 0's menu: back to the running script (DS:4FD3 restored, $7EA8 = 0)
                    g!.Memory.GameMode = modeAtEntry;
                    g.Memory.Write(CotabStartMenu.HallCell, 0);
                    return true;
                }
                g = CotabGame();
                Started = g;
                g.RunCotabBegin(modeAtEntry);
                return true;
            },
            Exit = () =>
            {
                bool quit = YesNo(CT("QuitToDos") ?? texts.QuitToDos);
                bool? unsaved = quit && CotabStartMenu.AsksQuitUnsaved(Party.Members.Count, saved)
                    ? YesNo(CT("QuitUnsaved") ?? "QUIT UNSAVED? ") : null;
                switch (CotabStartMenu.Exit(quit, Party.Members.Count, saved, unsaved))
                {
                    case CotabExit.Quit:
                        Quit?.Invoke();
                        return true;
                    case CotabExit.SaveAndStay:
                        saved = SaveMenu() || saved;
                        break;
                }
                return false;
            },
            // Home / End select (the set CS:013D, tpov_00af:32cf); the Amiga's keypad 7 / 1 through its hook h0:17230
            MemberKey = code => PartyMenu.Select(Party, code == ChoiceRequest.NextMember ? 1 : -1),
            HiddenKey = () =>
            {
                // J (OVR 0x2064D): with ParamStr(2) equal to the word DS:8C94 it toggles DS:75A1 and shows the on / off
                // message (tpov_00ed:172c); else nothing. Like every key but E and S, it clears DS:5D0B.
                if (GivenDebugWord(CT("DebugWord")))
                {
                    debug = !debug;
                    _notice = CT(debug ? "FreeTrainingOn" : "FreeTrainingOff");
                }
                saved = false;
            },
        };
        RunHall(rules);
    }

    /// <summary>Curse's start-menu entry of a hall entry (DELETE is its Drop, HUMAN CHANGE CLASS its H).</summary>
    internal static CotabMenuEntry? CotabItem(HallEntry e) => e switch
    {
        HallEntry.Create => CotabMenuEntry.Create,
        HallEntry.Delete => CotabMenuEntry.Drop,
        HallEntry.Modify => CotabMenuEntry.Modify,
        HallEntry.Train => CotabMenuEntry.Train,
        HallEntry.ChangeClass => CotabMenuEntry.HumanChange,
        HallEntry.View => CotabMenuEntry.View,
        HallEntry.Add => CotabMenuEntry.Add,
        HallEntry.Remove => CotabMenuEntry.Remove,
        HallEntry.Load => CotabMenuEntry.Load,
        HallEntry.Save => CotabMenuEntry.Save,
        HallEntry.Begin => CotabMenuEntry.Begin,
        HallEntry.Exit => CotabMenuEntry.Exit,
        _ => null,
    };

    /// <summary>
    /// Drop (<c>tpov_00a7:25da</c>): asked twice (the program's yes/no keys), then the message (record 0x196 = 0: the
    /// dump wording, else the farewell), no roster erase (the program's <c>tpov_00a1:0c90</c> not followed, user s193) and the removal
    /// <c>tpov_00a7:3a25(1, 0)</c>; else the relief message. The party list is redrawn after either.
    /// </summary>
    private void CotabDrop()
    {
        if (Party.Current is not { } c)
            return;
        if (YesNo(texts.DropForever(c.NameInText)) && YesNo(texts.AreYouSure))
        {
            _notice = c[CreatureField.InPlay] == 0 ? texts.DumpOutBack(c.NameInText) : texts.BidsFarewell(c.NameInText);
            // The roster keeps the character's files (the program's erase tpov_00a1:0c90 not followed, user s193).
            CotabGame().Vm.PartyRules.RemoveCurrent(countDown: true);
        }
        else
            _notice = texts.SighOfRelief(c.NameInText);
    }

    /// <summary>
    /// Remove for a player character: the roster writer <c>tpov_00a1:0dfc</c> with no stem (the cleaned name; when that
    /// file exists, "overwrite?" and on No a new file name until one is free or accepted), then
    /// <c>tpov_00a7:3a25(1, 0)</c>.
    /// </summary>
    private void CotabRemove()
    {
        if (Party.Current is not { } c)
            return;
        if (CotabWriteRoster(c))
            CotabGame().Vm.PartyRules.RemoveCurrent(countDown: true);
    }

    /// <summary>The roster writer <c>tpov_00a1:0dfc</c> with no stem (Remove, Create's save): false on a disk error.</summary>
    private bool CotabWriteRoster(EclCharacter c)
    {
        var hooks = Cotab!;
        string stem = GoldBox.Data.Module.Cotab.CotabSaveGame.RosterStem(c.Name);
        while (stem.Length > 0 && CotabRosterFiles.Exists(hooks.RosterFolder, stem))
        {
            if (YesNo((CT("Overwrite") ?? "OVERWRITE ") + stem + (CT("OverwriteEnd") ?? "? ")))
                break;
            stem = "";
            while (stem.Length == 0)
                stem = GoldBox.Data.Module.Cotab.CotabSaveGame.RosterStem(
                    ask(new TextRequest(CT("NewFileName") ?? "NEW FILE NAME: ", false, 8)) as string ?? "");
        }
        try
        {
            CotabRosterFiles.Write(hooks.RosterFolder, c, stem);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _notice = "ROSTER: " + e.Message; // the program loops on its own disk errors
            return false;
        }
        return true;
    }

    private string NeedsProgram => Cotab?.Gtsf == true ? "NEEDS THE GAME'S TABLES: IMPORT IT AGAIN" : "NEEDS CURSE'S PROGRAM: START WITH --cotab DIR";

    /// <summary>
    /// Create (<c>tpov_00a7:0752</c>, <see cref="GoldBox.Characters.CotabCharacterCreation"/>): race, gender, class,
    /// alignment (Exit on a list leaves without a character); the roll with the training to the XP's level, the page
    /// and "roll again?" until No; the name (asked again while empty); then the save question with the name: Yes writes
    /// the character to the roster (<c>tpov_00a1:0dfc</c>), No drops it. The character never joins the party.
    /// The icon editor runs between the name and the question (<c>tpov_00a7:3ec6</c> at <c>tpov_00a7:241d</c>,
    /// <see cref="EditIcon"/>) on the new record.
    /// </summary>
    private void CotabCreate()
    {
        var hooks = Cotab!;
        if (hooks.Program is not { } ds)
        {
            _notice = CotabEntry(CotabMenuEntry.Create).Split(' ')[0] + " " + NeedsProgram;
            return;
        }
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, Random.Next, hooks.Fixes);
        string Name(string key, string fallback) => CT(key) ?? fallback;
        EclCharacter Shown()
        {
            var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
            c.Effects.AddRange(cc.Effects.Select(e => (byte[])[.. e, 0, 0, 0, 0]));
            return c;
        }
        IReadOnlyList<int> classes = [], alignments = [];
        ShellCreate.Run(Ui, new CreateRules
        {
            Races = [.. GoldBox.Characters.CotabCharacterCreation.RaceCodes.Select(r => Name($"Race{r}", $"RACE {r}"))],
            PickRace = i => cc.PickRace(GoldBox.Characters.CotabCharacterCreation.RaceCodes[i]),
            Genders = [Name("Gender0", "MALE"), Name("Gender1", "FEMALE")],
            PickGender = cc.PickGender,
            Classes = () => [.. (classes = [.. cc.ClassChoices()]).Select(k => Name($"Class{k}", $"CLASS {k}"))],
            PickClass = i => cc.PickClass(classes[i]),
            Alignments = () => [.. (alignments = [.. cc.AlignmentChoices()]).Select(a => Name($"Alignment{a}", $"ALIGNMENT {a}"))],
            PickAlignment = i => cc.PickAlignment(alignments[i]),
            Roll = cc.Roll,
            Character = Shown,
            Sheet = c => Sheet(c),
            SetName = name => cc.Keep(name.ToUpperInvariant()),
            IconDone = edited =>
            {
                // the editor's ten icon bytes 0x141..0x14A go back into Create's record
                int icon = edited.OffsetOf(IconEditor.Head);
                Array.Copy(edited.Record, icon, cc.Record, icon, 10);
            },
            Save = () => CotabWriteRoster(Shown()),
        });
    }

    /// <summary>
    /// Modify (<c>tpov_00a7:2830</c>, <see cref="GoldBox.Characters.CotabModify"/>) on the current character: refused
    /// with the name and <c>PartyMsg.CantModify</c> unless its XP is still Create's; else the Modify page for the six
    /// abilities and the hit points (Up / Down: Home / End, the previous / next field; Left / Right step the value; Keep
    /// = K, Exit = E). On the name field the Client asks the whole name with its text prompt (the program edits it
    /// key by key at row 1: a Client difference); Escape there puts the old values back. Nothing is written to the
    /// roster: the party's record changes.
    /// </summary>
    private void CotabModifyEntry()
    {
        if (Party.Current is not { } c)
            return;
        if (Cotab!.Program is not { } ds)
        {
            _notice = CotabEntry(CotabMenuEntry.Modify).Split(' ')[0] + " " + NeedsProgram;
            return;
        }
        if (!GoldBox.Characters.CotabModify.Allowed(c.Record, ds))
        {
            _notice = c.NameInText + (CT("CantModify") ?? texts.CantModify(""));
            return;
        }
        var m = new GoldBox.Characters.CotabModify(c.Record, ds);
        ShellModify.Run(Ui, c, new ModifyRules
        {
            Field = () => m.Field, // the page's numbers: hit points 6, name 7
            Press = key =>
            {
                // off the name first: its keys would be typed into it
                if (key is ModifyKey.Keep && m.Field == GoldBox.Characters.CotabModify.NameField)
                    m.Key(GoldBox.Characters.CotabModify.KeyEnter, false);
                switch (key)
                {
                    case ModifyKey.Up: m.Key(GoldBox.Characters.CotabModify.KeyHome, true); break;
                    case ModifyKey.Down: m.Key(GoldBox.Characters.CotabModify.KeyEnd, true); break;
                    case ModifyKey.Left: m.Key(GoldBox.Characters.CotabModify.KeyLeft, true); break;
                    case ModifyKey.Right: m.Key(GoldBox.Characters.CotabModify.KeyRight, true); break;
                    case ModifyKey.Keep: m.Key('K', false); break;
                    case ModifyKey.Exit: m.Key(0, false); break; // Escape
                }
                return m.Done;
            },
            Sheet = () => Sheet(c),
            SetName = name => m.SetName(name.ToUpperInvariant()),
        });
    }

    /// <summary>
    /// H (<c>tpov_00fe:0eed</c>, <see cref="GoldBox.Characters.CotabClassChange"/>) on the current character: the
    /// classes it qualifies for as a list under <c>PartyMsg.ChangeHeading</c>; none: the name with
    /// <c>PartyMsg.ChangeNotQualified</c> on the bottom line. Exit leaves with nothing changed; a pick changes the
    /// class and shows the name, <c>PartyMsg.ChangeIsNow</c>, the class name and <c>PartyMsg.ChangeIsNowEnd</c>
    /// (colour 10). The refusal is root:579f(15, 4) in the program: it hands both bytes to root:5029, 15 the ground and
    /// 4 the text (cotab-start-menu.md, DOSBox-X s122: red on white cells, for root:57f9's pause, then the row cleared),
    /// as the hall's <c>HallScreens.Message</c> draws it. The thief skills' stale bonus follows
    /// the fix set (docs/re/original-bugs.md "Thief skills +7").
    /// </summary>
    private void CotabChangeClass()
    {
        var hooks = Cotab!;
        if (Party.Current is not { } c)
            return;
        if (hooks.Program is not { } ds)
        {
            _notice = CotabEntry(CotabMenuEntry.HumanChange).Split(' ')[0] + " " + NeedsProgram;
            return;
        }
        void Say(string text, byte colour, byte ground = 0)
        {
            if (Trainer() is { } h)
                HallScreens.Message(h, text, colour, ground, cotab: true, atLeast: ShellTiming.ShellNote);
            else
                _notice = text;
        }
        var choices = GoldBox.Characters.CotabClassChange.Choices(c.Record, ds);
        if (choices.Count == 0)
        {
            // root:579f(15, 4): red on a white ground (DOSBox-X s122, 22 cells white under the text)
            Say(c.NameInText + (CT("ChangeNotQualified") ?? " DOES NOT QUALIFY."), 4, 15);
            return;
        }
        string ClassName(int k) => CT($"Class{k}") ?? $"CLASS {k}";
        if (Ui.PickPage(CT("ChangeHeading") ?? "PICK NEW CLASS", [.. choices.Select(ClassName)]) is not { } row)
            return;
        int cls = choices[row];
        var off = ItemCommands.TakenOffBy(c, () => GoldBox.Characters.CotabClassChange.Change(c.Record, c.Items, ds, cls, hooks.Fixes.ClassThiefResidue));
        if (off.Count > 0 && CotabGame() is { Kit: { } kit } g)
            foreach (var item in off)
                CotabItemHandler.Ready(g.OutsideEffects, c, item, true, kit.Spells, kit.CotabMageSlotRows);
        Say(c.NameInText + (CT("ChangeIsNow") ?? " IS NOW A ") + ClassName(cls) + (CT("ChangeIsNowEnd") ?? "."), 10);
    }

    /// <summary>
    /// Train (<c>tpov_00a7:4d07</c> in the hall, <see cref="GoldBox.Characters.CotabTraining"/>): the checks (a refusal
    /// is a bottom-line message); the page "NAME will become:" with the class the hall raises; the question; on Yes the
    /// message, the fee, the level and, for a magic-user level, the learn list (asked until a spell is picked). The hall's
    /// byte is the low byte of $7EA8.
    /// </summary>
    private void CotabTrain(bool freeTraining = false)
    {
        var hooks = Cotab!;
        if (Party.Current is not { } c)
            return;
        if (hooks.Program is not { } ds || Trainer() is not { } h)
        {
            _notice = CotabEntry(CotabMenuEntry.Train).Split(' ')[0] + " " + NeedsProgram;
            return;
        }
        string HT(string key) => hooks.Texts.TryGetValue(key, out var s) ? s : h.Text[key];
        int hallByte = (_cotabGame?.Memory.Read(CotabStartMenu.HallCell) ?? 0) & 0xFF;
        bool free = _cotabGame?.Memory.EndGameTrainFree ?? false; // DS:8B89, set after the end game
        int counted = Visit.Counted(c);
        var (refusal, mask, cap) = GoldBox.Characters.CotabTraining.Check(c.Record, ds, hallByte, free, freeTraining, counted);
        if (refusal != GoldBox.Characters.CotabTraining.Refusal.None)
        {
            string key = refusal switch
            {
                GoldBox.Characters.CotabTraining.Refusal.Status => "Hall.NotConscious",
                GoldBox.Characters.CotabTraining.Refusal.Money => "Hall.Costs",
                GoldBox.Characters.CotabTraining.Refusal.WrongHall => "Hall.WrongClass",
                _ => "Hall.NotEnoughXp",
            };
            HallScreens.Message(h, HT(key), 14, atLeast: ShellTiming.ShellNote);
            return;
        }
        string name = c.NameInText.ToUpperInvariant();
        var page = new List<(int, int, string, byte)>
        {
            (4, 4, name, 11),
            (name.Length + 4, 4, HT("Hall.WillBecome").ToUpperInvariant(), 10),
        };
        int row = 4;
        foreach (var (cls, level) in GoldBox.Characters.CotabTraining.Lines(c.Record, ds, mask))
        {
            row++;
            string words = (row == 5 ? HT("Hall.ALevel") : HT("Hall.AndALevel")).ToUpperInvariant();
            page.Add((6, row, words + level.ToString(System.Globalization.CultureInfo.InvariantCulture) + " "
                + (CT($"Class{cls}") ?? $"CLASS {cls}").ToUpperInvariant(), 10));
        }
        h.State.Page = page;
        try
        {
            if (!h.YesNo(HT("Hall.WishToTrain").ToUpperInvariant()))
                return;
            HallScreens.Message(h, HT("Hall.Congratulations"), 10, atLeast: ShellTiming.ShellNote);
        }
        finally
        {
            h.State.Page = null;
        }
        // the learn list (tpov_00a7:4d07 -> tpov_00af:347c kind 4 -> tpov_00c2:0a74 mode 4): CotabSpellLists' order and
        // headings over the program's spell table, on the record after the level-up; titled "Spells to Choose"
        Visit.Cut(c, cap);
        GoldBox.Characters.CotabTraining.Train(c.Record, ds, Random.Next, mask, hooks.Fixes,
            list => HallScreens.Learn(h, c, list, s => ds.S8(GoldBox.Characters.CotabProgram.Spells + s * 16 + 1),
                CotabLearnRows(c, ds, list), HT("Hall.ToChooseFrom")), free || freeTraining, c);
        Visit.Done(c, cap, freeTraining ? int.MaxValue : counted);
    }

    /// <summary>
    /// <c>tpov_00c2:0a74</c> mode 4 for training (<see cref="CotabSpellLists.Build"/>) over the program's spell table
    /// (DS:37DC, id x 16) with the castable test <c>tpov_00c2:001e</c> outside a fight. Null (the plain list) when its
    /// spells are not those of <paramref name="list"/> (<c>CotabTraining.Learnable</c>, the same rule): a guard only,
    /// since both follow mode 4; a mismatch would be a port bug, shown as the plain list.
    /// </summary>
    internal static IReadOnlyList<CampSpellRow>? CotabLearnRows(EclCharacter c, GoldBox.Characters.CotabProgram ds, IReadOnlyList<int> list)
    {
        var bytes = new byte[100 * 16];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = ds.At(GoldBox.Characters.CotabProgram.Spells + 16 + i);
        var table = SpellTable.FromBytes(bytes, 100);
        var rows = CotabSpellLists.Build(4, c, table, id => FightSpells.CotabCanCast(table[id].CastClass, c, false, ds.IsGateway));
        return rows.Select(r => r.Spell).Order().SequenceEqual(list.Order()) ? rows : null;
    }

    /// <summary>
    /// Load (enabled only with no current member): the slot, then the loader (<see cref="CotabMenuHooks.Load"/>); the menu
    /// stays up with the loaded party (the first member current) and Begin enters the loaded game.
    /// </summary>
    /// <summary>The slot of the menu's last Load (<see cref="HallBeginLoadedException.Slot"/>).</summary>
    private char _cotabLoadedSlot = 'A';

    private void CotabLoad()
    {
        if (PickSlot() is not { } slot)
            return;
        PorGame g;
        try
        {
            g = Cotab!.Load(slot);
        }
        catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"load {slot}: {e.Message}");
            _notice = texts.CouldNotLoad(slot);
            return;
        }
        _cotabGame = g;
        _cotabLoadedSlot = slot;
        Party.Members.Clear();
        if (g.Memory.Party is { } p)
            Party.Members.AddRange(p.Members);
        Party.CurrentIndex = Party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = Party;
        GameMemory = g.Memory;
    }

    /// <summary>The game the menu's Save writes (<see cref="SaveMenu"/>): Curse's, made when needed.</summary>
    private PorGame? SaveTarget => Cotab is not null ? CotabGame() : Sotsb is not null ? SotsbGame() : Cok is not null ? _cokGame : _loaded;
}

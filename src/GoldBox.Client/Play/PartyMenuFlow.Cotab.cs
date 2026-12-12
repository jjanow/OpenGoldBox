using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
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

    /// <summary>The menu's Load of a slot (<see cref="PorGame.LoadCotabSave"/>, nothing run; the ROSTER DELETES erase is
    /// the hook's). Throws <see cref="FormatException"/> / <see cref="IOException"/> for a save it cannot read.</summary>
    public required Func<char, PorGame> Load { get; init; }

    /// <summary>The save writer on a game (<see cref="PorGame.SaveCotab"/>, written as an engine save); null when written,
    /// else what went wrong.</summary>
    public required Func<char, PorGame, string?> Save { get; init; }

    /// <summary>The Curse roster folder: the program's own <c>NAME.GUY</c> / <c>.SWG</c> / <c>.FX</c> files.</summary>
    public required string RosterFolder { get; init; }

    /// <summary>The program's texts by catalogue key (the module's <c>text/en.json</c>).</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>ROSTER DELETES (decided s61, off by default): the program's roster erases <c>tpov_00a1:0c90</c> (Drop,
    /// Save, Load) on the roster folder only.</summary>
    public Func<bool> RosterDeletes { get; init; } = () => false;

    /// <summary>The next new game's start (<see cref="CotabStartState"/>): facing 0 at start-up, 2 after a reset.</summary>
    public CotabStartState Start { get; set; } = CotabStartState.StartUp;

    /// <summary>The title menu (Play / Demo) START's main program shows before this start menu, by its time-out
    /// (<see cref="CotabTitle.TimeOut"/>: at start-up and after a demo run); null: none.</summary>
    public TimeSpan? TitleTimeOut { get; init; }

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

    /// <summary>The icon editor's texts: Curse's, or SotSB's (its <c>tpov_00ef:3dfc</c> shows Curse's words).</summary>
    private string? IconText(string key) => CT(key) ?? (Sotsb is not null ? ST(key) : null);

    /// <summary>
    /// Curse's icon editor line for a menu state (DS:0723 + 41·state, <c>PartyMsg.IconMenu1</c> … <c>5</c> of the
    /// module's texts; a module imported before s117 lacks them and gets our wording with the same hotkeys), built as
    /// <c>tpov_00a7:3ec6</c> builds it: the colour line's third word replaced by the hair or face word (Delete /
    /// Insert at 13), the size line after the other size's word.
    /// </summary>
    private (List<string> Items, string Hotkeys) CotabIconMenu(IconEditor.Menu m, bool highNibble, bool offersSmall) =>
        PartyMenuTexts.IconMenu(IconText("IconMenu" + (int)m), m, highNibble, offersSmall, IconText);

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
    /// <c>tpov_00a7:01cc</c>: DS:4FD3 kept and set to 0, DS:75A1 = 0; then the loop: the party list and the enabled
    /// entries redrawn (<see cref="CotabStartMenu.Enabled"/>), the menu on the hotkey line DS:052A. Extended keys: Home /
    /// End select (the set CS:013D); others do nothing. Any other key clears DS:5D0B unless it is E or S, then runs its
    /// entry when enabled. Begin returns (the area loop follows); Exit quits.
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
        bool amigaFree = false;
        bool[]? enabled = null;
        while (true)
        {
            bool hallOrDebug = (_cotabGame?.Memory.Read(CotabStartMenu.HallCell) ?? 0) != 0 || debug || amigaFree;
            enabled = CotabStartMenu.Enabled(Party.Current, hallOrDebug, enabled);
            var shown = new List<(string, PartyMenuItem)>();
            var entries = new List<CotabMenuEntry>();
            for (int i = 0; i < CotabStartMenu.Count; i++)
                if (enabled[i])
                {
                    // The request's PoR item is not read in this mode: the Curse entry is entries[k].
                    shown.Add((CotabEntry((CotabMenuEntry)i), PartyMenuItem.Create));
                    entries.Add((CotabMenuEntry)i);
                }
            var answer = ask(new PartyMenuRequest(shown) { Prompt = CT("ChooseFunction") ?? texts.ChooseFunction, Notice = _notice });
            _notice = null;
            if (ReferenceEquals(answer, CotabAmigaFreeTraining))
            {
                // The Amiga's key hook h0:17230: nothing without a current member (h0:17266); J / j toggles A4 -0x2484 and
                // shows "training on" / "training off" (h0:1727a); no saved-flag clear (the hook's 1 is no entry).
                if (Party.Current is not null)
                {
                    amigaFree = !amigaFree;
                    _notice = CT(amigaFree ? "FreeTrainingOn" : "FreeTrainingOff");
                }
                continue;
            }
            if (answer is PasswordAnswer || ReferenceEquals(answer, OtherKey))
            {
                // J (OVR 0x2064D): with ParamStr(2) equal to the word DS:8C94 it toggles DS:75A1 and shows the on / off
                // message (tpov_00ed:172c); else nothing. Like every key but E and S, it clears DS:5D0B.
                if (answer is PasswordAnswer && CT("DebugWord") is { } word
                    && CotabTitle.IsDebugWord(CotabTitle.ParamStr(ProgramWord(), 2), word))
                {
                    debug = !debug;
                    _notice = CT(debug ? "FreeTrainingOn" : "FreeTrainingOff");
                }
                saved = false;
                continue;
            }
            if (answer is not int pick)
                continue;
            if (pick == ChoiceRequest.PreviousMember || pick == ChoiceRequest.NextMember)
            {
                PartyMenu.Select(Party, pick == ChoiceRequest.NextMember ? 1 : -1); // tpov_00af:32cf, then the list
                continue;
            }
            if (pick < 0 || pick >= entries.Count)
                continue;
            var entry = entries[pick];
            if (CotabStartMenu.ClearsSaved(char.ToUpperInvariant(shown[pick].Item1.FirstOrDefault())))
                saved = false;
            // The menu's hotkey line DS:052A has all thirteen words (C D M T H V A R L S B E J), the shown entries or
            // not: the hotkey moves DS:72AE to its word there (tpov_0104:03d8 at :06fe), so V leaves the cell on the
            // 6th entry and a View menu of five words opens on its first (DOSBox-X s116: TRADE lit after the hall's V).
            Highlight.Chosen((int)entry);
            switch (entry)
            {
                case CotabMenuEntry.Create:
                    CotabCreate();
                    break;
                case CotabMenuEntry.Train:
                    CotabTrain(debug || amigaFree); // tpov_00a7:4d07 / h0:168e8 with the flag: no status, gold, fee or hall test
                    break;
                case CotabMenuEntry.Modify:
                    CotabModifyEntry();
                    break;
                case CotabMenuEntry.HumanChange:
                    CotabChangeClass();
                    break;
                case CotabMenuEntry.Drop:
                    CotabDrop();
                    break;
                case CotabMenuEntry.View:
                    CotabGame();
                    View();
                    break;
                case CotabMenuEntry.Add:
                    CotabAdd();
                    break;
                case CotabMenuEntry.Remove:
                    if (Party.Current is { } cur && CotabStartMenu.RemoveDrops(cur))
                        CotabDrop();
                    else
                        CotabRemove();
                    break;
                case CotabMenuEntry.Load:
                    CotabLoad();
                    break;
                case CotabMenuEntry.Save:
                    if (Party.Members.Count > 0)
                        saved = SaveMenu() || saved;
                    break;
                case CotabMenuEntry.Begin:
                {
                    var g = _cotabGame;
                    ushort endGame = g?.Memory.Read(CotabStartMenu.EndGameCell) ?? 0;
                    if (!CotabStartMenu.BeginAllowed(Party.Members.Count, endGame, demo: false))
                        break;
                    // PROGRAM 0's menu after its Load (an empty party's): the program returns into the hall's script
                    // over the loaded script area; here the running script is dropped and the loaded game entered as
                    // the start menu's Begin enters it (HallBeginLoadedException; cotab-start-menu.md section 7).
                    if (hooks.Hall is { } running && g is not null && !ReferenceEquals(g, running))
                        throw new HallBeginLoadedException(g, modeAtEntry, _cotabLoadedSlot);
                    if (hooks.Hall is not null)
                    {
                        // PROGRAM 0's menu: back to the running script (DS:4FD3 restored, $7EA8 = 0)
                        g!.Memory.GameMode = modeAtEntry;
                        g.Memory.Write(CotabStartMenu.HallCell, 0);
                        return;
                    }
                    g = CotabGame();
                    Started = g;
                    g.RunCotabBegin(modeAtEntry);
                    return;
                }
                case CotabMenuEntry.Exit:
                {
                    bool quit = YesNo(CT("QuitToDos") ?? texts.QuitToDos);
                    bool? unsaved = quit && CotabStartMenu.AsksQuitUnsaved(Party.Members.Count, saved)
                        ? YesNo(CT("QuitUnsaved") ?? "QUIT UNSAVED? ") : null;
                    switch (CotabStartMenu.Exit(quit, Party.Members.Count, saved, unsaved))
                    {
                        case CotabExit.Quit:
                            Quit?.Invoke();
                            return;
                        case CotabExit.SaveAndStay:
                            saved = SaveMenu() || saved;
                            break;
                    }
                    break;
                }
                default:
                    _notice = texts.NotBuilt(shown[pick].Item1);
                    break;
            }
        }
    }

    /// <summary>
    /// Drop (<c>tpov_00a7:25da</c>): asked twice (the program's yes/no keys), then the message (record 0x196 = 0: the
    /// dump wording, else the farewell), the roster erase <c>tpov_00a1:0c90</c> (ROSTER DELETES) and the removal
    /// <c>tpov_00a7:3a25(1, 0)</c>; else the relief message. The party list is redrawn after either.
    /// </summary>
    private void CotabDrop()
    {
        if (Party.Current is not { } c)
            return;
        if (YesNo(texts.DropForever(c.Name)) && YesNo(texts.AreYouSure))
        {
            _notice = c[CreatureField.InPlay] == 0 ? texts.DumpOutBack(c.Name) : texts.BidsFarewell(c.Name);
            if (Cotab!.RosterDeletes())
                CotabRosterFiles.Erase(Cotab.RosterFolder,
                    ((string[])[".GUY", ".SWG", ".FX"]).Select(e => GoldBox.Data.Module.Cotab.CotabSaveGame.RosterStem(c.Name) + e));
            CotabGame().Vm.PartyRules.RemoveCurrent(countDown: true);
        }
        else
            _notice = texts.SighOfRelief(c.Name);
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

    private const string NeedsProgram = "NEEDS CURSE'S PROGRAM: START WITH --cotab DIR";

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
        if (Pick([.. GoldBox.Characters.CotabCharacterCreation.RaceCodes.Select(r => Name($"Race{r}", $"RACE {r}"))], "PickRace",
                CT("PickRace")) is not { } race)
            return;
        cc.PickRace(GoldBox.Characters.CotabCharacterCreation.RaceCodes[race]);
        if (Pick([Name("Gender0", "MALE"), Name("Gender1", "FEMALE")], "PickGender", CT("PickGender")) is not { } gender)
            return;
        cc.PickGender(gender);
        var classes = cc.ClassChoices();
        if (Pick([.. classes.Select(k => Name($"Class{k}", $"CLASS {k}"))], "PickClass", CT("PickClass")) is not { } cls)
            return;
        cc.PickClass(classes[cls]);
        var aligns = cc.AlignmentChoices();
        if (Pick([.. aligns.Select(a => Name($"Alignment{a}", $"ALIGNMENT {a}"))], "PickAlignment", CT("PickAlignment")) is not { } al)
            return;
        cc.PickAlignment(aligns[al]);
        EclCharacter Shown()
        {
            var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
            c.Effects.AddRange(cc.Effects.Select(e => (byte[])[.. e, 0, 0, 0, 0]));
            return c;
        }
        while (true)
        {
            cc.Roll();
            Highlight.Index = 1;
            if (ask(new SheetRequest(Shown(), texts.YesNo) { Prompt = CT("Reroll") ?? "ROLL AGAIN? " }) is not 0)
                break;
        }
        string name = "";
        while (name.Length == 0)
            name = AmigaView.CreationName(ask(new TextRequest(CT("CharacterName") ?? texts.CharacterName, false,
                EclCharacter.MaxNameLength)) as string ?? "", false);
        cc.Keep(name);
        // tpov_00a7:241d: the icon editor on the new record (its ten icon bytes 0x141..0x14A go back into Create's).
        var edited = Shown();
        EditIcon(edited);
        int icon = edited.OffsetOf(IconEditor.Head);
        Array.Copy(edited.Record, icon, cc.Record, icon, 10);
        // the question in colour 13 (DOSBox-X s122)
        if (!YesNo((CT("SaveCharacter") ?? "SAVE ") + name + (CT("SaveCharacterEnd") ?? "? "), 13))
            return;
        CotabWriteRoster(Shown());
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
        if (!GoldBox.Characters.CotabModify.Allowed(c.Record))
        {
            _notice = c.Name + (CT("CantModify") ?? texts.CantModify(""));
            return;
        }
        var m = new GoldBox.Characters.CotabModify(c.Record, ds);
        while (!m.Done)
        {
            if (m.Field == GoldBox.Characters.CotabModify.NameField)
            {
                if (ask(new TextRequest(CT("CharacterName") ?? texts.CharacterName, false, EclCharacter.MaxNameLength)) is not string typed)
                {
                    m.Key(0, false); // Escape
                    break;
                }
                if (typed.Length > 0)
                    m.SetName(AmigaView.CreationName(typed, false));
                m.Key(GoldBox.Characters.CotabModify.KeyEnter, false);
                continue;
            }
            var a = ask(new ModifyRequest(c, m.Field, texts.KeepExit) { Prompt = CT("ModifyPrompt") ?? texts.ModifyPrompt });
            if (a is int target and >= 0 and <= GoldBox.Characters.CotabModify.HpField)
            {
                // A click on another field: the cursor steps down to it, as End would.
                while (m.Field != target)
                    m.Key(GoldBox.Characters.CotabModify.KeyEnd, true);
                continue;
            }
            switch (a)
            {
                case ModifyKey.Up:
                    m.Key(GoldBox.Characters.CotabModify.KeyHome, true);
                    break;
                case ModifyKey.Down:
                    m.Key(GoldBox.Characters.CotabModify.KeyEnd, true);
                    break;
                case ModifyKey.Left:
                    m.Key(GoldBox.Characters.CotabModify.KeyLeft, true);
                    break;
                case ModifyKey.Right:
                    m.Key(GoldBox.Characters.CotabModify.KeyRight, true);
                    break;
                case ModifyKey.Keep:
                    m.Key('K', false);
                    break;
                case ModifyKey.Exit:
                    m.Key('E', false);
                    break;
            }
        }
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
                HallScreens.Message(h, text, colour, ground, cotab: true);
            else
                _notice = text;
        }
        var choices = GoldBox.Characters.CotabClassChange.Choices(c.Record, ds);
        if (choices.Count == 0)
        {
            // root:579f(15, 4): red on a white ground (DOSBox-X s122, 22 cells white under the text)
            Say(c.Name + (CT("ChangeNotQualified") ?? " DOES NOT QUALIFY."), 4, 15);
            return;
        }
        string ClassName(int k) => CT($"Class{k}") ?? $"CLASS {k}";
        if (Pick([.. choices.Select(ClassName)], "ChangeHeading", CT("ChangeHeading"), CT("ChangeSelect"), column: 1) is not { } row)
            return;
        int cls = choices[row];
        GoldBox.Characters.CotabClassChange.Change(c.Record, c.Items, ds, cls, hooks.Fixes.ClassThiefResidue);
        Say(c.Name + (CT("ChangeIsNow") ?? " IS NOW A ") + ClassName(cls) + (CT("ChangeIsNowEnd") ?? "."), 10);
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
        var (refusal, mask) = GoldBox.Characters.CotabTraining.Check(c.Record, ds, hallByte, free, freeTraining);
        if (refusal != GoldBox.Characters.CotabTraining.Refusal.None)
        {
            string key = refusal switch
            {
                GoldBox.Characters.CotabTraining.Refusal.Status => "Hall.NotConscious",
                GoldBox.Characters.CotabTraining.Refusal.Money => "Hall.Costs",
                GoldBox.Characters.CotabTraining.Refusal.WrongHall => "Hall.WrongClass",
                _ => "Hall.NotEnoughXp",
            };
            HallScreens.Message(h, HT(key), 14);
            return;
        }
        string name = AmigaView.Case(c.Name);
        var page = new List<(int, int, string, byte)>
        {
            (4, 4, name, 11),
            (name.Length + 4, 4, AmigaView.Case(HT("Hall.WillBecome")), 10),
        };
        int row = 4;
        foreach (var (cls, level) in GoldBox.Characters.CotabTraining.Lines(c.Record, ds, mask))
        {
            row++;
            string words = AmigaView.Case(row == 5 ? HT("Hall.ALevel") : HT("Hall.AndALevel"));
            page.Add((6, row, words + level.ToString(System.Globalization.CultureInfo.InvariantCulture) + " "
                + AmigaView.Case(CT($"Class{cls}") ?? $"CLASS {cls}"), 10));
        }
        h.State.Page = page;
        try
        {
            if (!h.YesNo(AmigaView.Case(HT("Hall.WishToTrain"))))
                return;
            HallScreens.Message(h, HT("Hall.Congratulations"), 10);
        }
        finally
        {
            h.State.Page = null;
        }
        // the learn list (tpov_00a7:4d07 -> tpov_00af:347c kind 4 -> tpov_00c2:0a74 mode 4): CotabSpellLists' order and
        // headings over the program's spell table, on the record after the level-up; titled "Spells to Choose"
        GoldBox.Characters.CotabTraining.Train(c.Record, ds, Random.Next, mask, hooks.Fixes,
            list => HallScreens.Learn(h, c, list, s => ds.S8(GoldBox.Characters.CotabProgram.Spells + s * 16 + 1),
                CotabLearnRows(c, ds, list), HT("Hall.ToChooseFrom")), free || freeTraining);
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
        var rows = CotabSpellLists.Build(4, c, table, id => FightSpells.CotabCanCast(table[id].CastClass, c, false));
        return rows.Select(r => r.Spell).Order().SequenceEqual(list.Order()) ? rows : null;
    }

    /// <summary>
    /// Add (<c>tpov_00a7:3648</c>): the source menu (Curse, Pool, Hillsfar, Exit; DS:759E = 0, 1, 2), then the list of
    /// that source until Exit, six player characters or eight members. Each pick not marked: LoadChar
    /// (<see cref="GoldBox.Data.Module.Cotab.CotabSaveGame.LoadChar"/>), the mark, the join test
    /// (<see cref="CotabStartMenu.AddTest"/>): the join <c>tpov_00a1:360a</c> ($7F3E + 1), or the mark taken off and the
    /// refusal. Pool and Hillsfar files are listed and converted by <see cref="GoldBox.Characters.CotabAddSources"/>
    /// (they need Curse's program tables, <see cref="CotabMenuHooks.Program"/>).
    /// </summary>
    private void CotabAdd()
    {
        var hooks = Cotab!;
        var sources = (CT("AddSources") ?? "CURSE POR HILLSFAR EXIT").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        Highlight.Index = 0;
        if (ask(new ChoiceRequest(null, [.. sources.Select(AmigaView.Case)], false, sources.Count - 1)
                { MenuPrompt = CT("AddFrom") ?? "ADD FROM: ", EmptyFrame = true }) is not int src || src < 0 || src >= sources.Count - 1)
            return;
        // DS:759E = 0, 1, 2: the list tpov_00a1:0465 of that source in the save folder (the roster folder here).
        var mode = (GoldBox.Characters.CotabAddSources.Mode)src;
        var list = GoldBox.Characters.CotabAddSources.List(hooks.RosterFolder, mode, Party.Members.Select(m => m.Name),
            CT("AddSavedGame") ?? "from saved game ");
        if (list.Count == 0)
            return;
        var rows = list.Select(x => x.Shown).ToList();
        var mark = CT("AddMark") ?? "* ";
        // "Add " keeps its space: the lit word is four cells and Exit starts two cells on (DOSBox-X s122)
        var words = new List<string> { CT("AddWord") is { Length: > 0 } aw ? aw.TrimStart() : "ADD ", AmigaView.Case(CotabEntry(CotabMenuEntry.Exit).Split(' ')[0]) };
        var g = CotabGame();
        int row = 0;
        // The list menu tpov_0104:0e9f's window (rows 2..0x16) with its Next / Prev words between the caller's word and
        // Exit: the page keeps the frame (DOSBox-X s122).
        var pageWords = CombatTexts.Words(CombatMsg.AimNextPrevManual);
        var paging = new ListPaging(pageWords.ElementAtOrDefault(0) ?? "NEXT", pageWords.ElementAtOrDefault(1) ?? "PREV", AddRows, 1);
        while (Party.Members.Count < 8)
        {
            var listRequest = new ListRequest([], [.. rows.Select(AmigaView.Case)], words, words.Count - 1, FirstRow: AddFirstRow)
            {
                Selected = row,
                RowActions = new HashSet<int> { 0 },
                Paging = paging,
                Spell = new SpellPageLayout("", 15, "") { CentredTitle = true, Prompt = AmigaView.Case(CT("AddPrompt") ?? texts.AddPrompt) },
            };
            Highlight.ListEntered(row, rows.Count);
            var a = ask(new PickRequest(rows, words, 1) { Prompt = CT("AddPrompt") ?? texts.AddPrompt, List = listRequest }) as ListAnswer;
            if (a is null || a.Action is not (PickRequest.RowChosen or 0))
                break;
            row = a.Row;
            if (row < 0 || row >= rows.Count || rows[row].StartsWith('*'))
                continue;
            bool missing = false;
            EclCharacter c;
            if (mode == GoldBox.Characters.CotabAddSources.Mode.Curse)
            {
                if (CotabRosterFiles.Read(hooks.RosterFolder, Path.GetFileNameWithoutExtension(list[row].File)) is not { } files)
                    continue;
                c = GoldBox.Data.Module.Cotab.CotabSaveGame.LoadChar(g.Vm, files.Record, files.Items, files.Effects, ref missing);
            }
            else
            {
                // LoadChar's conversions tpov_00a1:14b3 (Pool) and :1f35 (Hillsfar) read Curse's program tables.
                if (hooks.Program is not { } prog)
                {
                    _notice = texts.NotBuilt(sources[src]);
                    return;
                }
                try
                {
                    c = mode == GoldBox.Characters.CotabAddSources.Mode.Pool
                        ? GoldBox.Characters.CotabAddSources.LoadPool(list[row].File, prog, g.Vm, ref missing)
                        : GoldBox.Characters.CotabAddSources.LoadHillsfar(list[row].File, prog);
                }
                catch (FileNotFoundException e)
                {
                    // The open root:5eb7 (not quiet): on a hard disk "Couldn't find NAME.EXT. Check install." in colour
                    // 14 (root:5d0a) and another try, without end. The Client says it once and leaves the list
                    // (original-bugs.md "Add: a missing merge file never lets go").
                    Console.Error.WriteLine($"add {Path.GetFileName(list[row].File)}: {e.Message}");
                    // The file named is the one the merge opens: the .HIL's stem with .guy / .cha (DOSBox-X s125:
                    // "Couldn't find BAKSHI.cha. Check install."). The program writes the line through the BIOS
                    // (root:5d0a → root:5c10, the ROM's 8 × 8 letters, lower case kept, 40 characters); the Client
                    // has no ROM font and shows the words in the game's letters.
                    string line = AmigaView.Case((CT("CouldntFind") ?? "COULDN'T FIND ")
                        + (e.FileName ?? Path.GetFileName(list[row].File)) + (CT("CouldntFindEnd") ?? "."));
                    _notice = line.Length > 40 ? line[..40] : line;
                    break;
                }
                catch (Exception e) when (e is IOException or FormatException)
                {
                    Console.Error.WriteLine($"add {Path.GetFileName(list[row].File)}: {e.Message}");
                    continue;
                }
                // The Hillsfar paths all end in the silent training (tpov_00a1:1f35), which sets the hall's flag $7EA8
                // to 0xFF and leaves it: the program's start menu offers Train (and H to a human) from then until it
                // ends (DOSBox-X s122: CLERIC.HIL added, Train and H on the menu). Fixed here: the flag stays what
                // it was before the add, 0 on the start menu and the hall's own value in a hall (the conversion
                // writes no cell; original-bugs.md "Add: a Hillsfar character turns the start menu into a hall").
            }
            if (missing)
                g.Vm.Diagnostics.Add("add: LoadChar's recalculations not wired (Curse's program needed: --cotab DIR)");
            rows[row] = mark + rows[row];
            var (joins, why, name, pcs) = CotabStartMenu.AddTest(Party, c, g.Memory.Read(g.Vm.Profile.Cells.PartySize));
            if (joins)
            {
                GoldBox.Data.Module.Cotab.CotabSaveGame.Join(Party, c);
                g.Memory.Write(g.Vm.Profile.Cells.PartySize, (ushort)(g.Memory.Read(g.Vm.Profile.Cells.PartySize) + 1));
            }
            else
            {
                rows[row] = rows[row][mark.Length..];
                if (why is { } w)
                    _notice = w switch
                    {
                        AddRefusal.SecondOfKind => CT("AddPaladinEvil"),
                        AddRefusal.TooMany => CT("AddRangers"),
                        _ => name + CT("AddNoEvil"),
                    };
            }
            if (pcs >= 6 || g.Memory.Read(g.Vm.Profile.Cells.PartySize) >= 8)
                break;
        }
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
    private PorGame? SaveTarget => Cotab is not null ? CotabGame() : Sotsb is not null ? SotsbGame() : _loaded;
}

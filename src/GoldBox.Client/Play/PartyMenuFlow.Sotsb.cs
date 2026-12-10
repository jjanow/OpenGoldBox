using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>What Secret of the Silver Blades' start menu needs from the program (Program.cs builds it).</summary>
public sealed class SotsbMenuHooks
{
    /// <summary>The new game's state (<see cref="PorGame.SotsbNewGame"/>) with the menu's party; true: the demo.</summary>
    public required Func<EclParty, bool, PorGame> NewGame { get; init; }

    /// <summary>The loader <c>tpov_00f8:2813</c> (<see cref="PorGame.LoadSotsbSave"/>): nothing runs.</summary>
    public required Func<char, PorGame> Load { get; init; }

    /// <summary>The writer <c>tpov_00f8:2fab</c> on the game: null, or the problem.</summary>
    public required Func<char, PorGame, string?> Save { get; init; }

    /// <summary>The roster folder (the program's save path DS:7422): <c>NAME.WHO</c> / <c>.STF</c> / <c>.SFX</c>.</summary>
    public required string RosterFolder { get; init; }

    /// <summary>The module's texts by key (<see cref="GoldBox.Data.Sotsb.SotsbTextCatalog"/>).</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>ROSTER DELETES (Drop's roster erase <c>tpov_00f8:0c33</c>).</summary>
    public Func<bool> RosterDeletes { get; init; } = () => false;

    /// <summary>The title menu's time-out at start-up (DS:8A63 = 3000 hundredths), or null: no title menu.</summary>
    public TimeSpan? TitleTimeOut { get; set; }

    /// <summary>The title menu comes after a demo run (root:008b's loop, after the title <c>tpov_0047:0571</c> and the
    /// key drain root:733f): its prompt is root:006E (<c>PartyMsg.SotsbDemoPrompt</c>) and the two title lines are not
    /// written.</summary>
    public bool TitleAfterDemo { get; set; }

    /// <summary>The training routine on the program's data segment (<see cref="SotsbTraining"/>), or null without it
    /// (Train refused).</summary>
    public SotsbTraining? Training { get; init; }

    /// <summary>The recalculations on the program's data segment (<see cref="SotsbRecalc"/>: the class recalculation
    /// <c>tpov_0164:0366</c>, the class change's, the ITEMS table), with <see cref="Training"/>.</summary>
    public SotsbRecalc? Recalc { get; init; }

    /// <summary>The class change <c>tpov_0164:0f49</c> on the program's tables (<see cref="SotsbClassChange"/>), or null.</summary>
    public SotsbClassChange? ChangeClass { get; init; }

    /// <summary>The program's data segment (a game folder's START.EXE, or a module's rebuilt one:
    /// <c>SotsbProgram.StartMenuSegment</c>): Create, Modify and Add's Curse import read it; null without it (those
    /// refused).</summary>
    public byte[]? ProgramDs { get; init; }

    /// <summary>The Amiga port's own sound words (docs/re/sound.md §10.1: 17 after the training's "Congratulations...");
    /// null without SotSB's Amiga sound.</summary>
    public Action<int>? AmigaWord { get; init; }

    /// <summary>PROGRAM 0's menu (<c>tpov_0050:3596</c>): the running game the menu works on, or null at start-up.</summary>
    public PorGame? Hall { get; set; }
}

/// <summary>
/// Secret of the Silver Blades' start (docs/re/sotsb-start-menu.md): START's title menu (Play / Demo, root:008b) and
/// its start menu <c>tpov_00ef:01a1</c>, on PoR's party menu screen; PROGRAM 0 runs it on the running game as the
/// training hall (<c>PartyMenuFlow.SotsbHall.cs</c>); Create and Modify in <c>PartyMenuFlow.SotsbCreate.cs</c>.
/// </summary>
public sealed partial class PartyMenuFlow
{
    /// <summary>Set: the menu is SotSB's (<see cref="RunSotsb"/>).</summary>
    public SotsbMenuHooks? Sotsb { get; init; }

    /// <summary>SotSB's equipment pointers (record 0x165 + 4k) as the last stat recalculation left them, for the
    /// character page's weapon and armour rows (<see cref="SotsbSheet"/>); null: none shown.</summary>
    public Func<EclCharacter, byte[]?[]>? SotsbEquipment { get; set; }

    private PorGame? _sotsbGame;

    /// <summary>The bottom line for Initialize Mouse/Joystick (the Client's own words).</summary>
    private const string SotsbInputNotice = "MOUSE AND PADS: SET ON THE CONTROLS SCREEN";

    /// <summary>The slot of the menu's last Load (<see cref="HallBeginLoadedException.Slot"/>).</summary>
    private char _sotsbLoadedSlot = 'A';

    private string? ST(string key) => Sotsb?.Texts.TryGetValue("PartyMsg." + key, out var s) == true ? s : null;

    /// <summary>The entry's word (the module's <c>PartyMsg.SotsbMenuEntryN</c>, DS:06C0 + 42·i), or the program's own.</summary>
    private string SotsbEntry(SotsbMenuEntry e) => ST(SotsbEntryKey(e)) is { Length: > 0 } s ? s : e.ToString().ToUpperInvariant();

    /// <summary>The catalogue key of an entry: Curse's <c>MenuEntry0..10</c> for entries 0..10 (paired by text), SotSB's
    /// own for entry 11, Curse's <c>MenuEntry11</c> (Exit) for entry 12.</summary>
    private static string SotsbEntryKey(SotsbMenuEntry e) => e switch
    {
        SotsbMenuEntry.InitializeMouse => "SotsbMenuEntryInput",
        SotsbMenuEntry.Exit => "MenuEntry11",
        _ => "MenuEntry" + (int)e,
    };

    /// <summary>The game the entries work on: a load's, or a new game made for the menu (its VM runs LoadChar's
    /// recalculations for Add; Save writes its memory).</summary>
    private PorGame SotsbGame()
    {
        if (_sotsbGame is null)
        {
            _sotsbGame = Sotsb!.NewGame(Party, false);
            _sotsbGame.Memory.GameMode = 0; // the menu's DS:67E7 = 0 while it runs
        }
        _sotsbGame.Memory.Party = Party;
        GameMemory = _sotsbGame.Memory;
        return _sotsbGame;
    }

    /// <summary>
    /// The title menu (root:008b): <c>tpov_016b:03c9</c> with the prompt root:0055 (blanks) and the words root:0064
    /// (<c>PartyMsg.TitleWords</c>), colours 13 / 10 / 15, under the time-out DS:8A63 that answers D (DS:8A67); the two title lines
    /// root:0005 / root:002D at (0, 22) / (0, 23) in colour 0 on 10. True: D, the demo (DS:67E9 = 1). After a demo run
    /// (<paramref name="afterDemo"/>, root:008b's loop) the prompt is root:006E and no title line is written.
    /// </summary>
    private bool SotsbTitleMenu(TimeSpan timeOut, bool afterDemo = false)
    {
        var line1 = afterDemo ? null : ST("SotsbTitleLine1");
        var line2 = afterDemo ? null : ST("SotsbTitleLine2");
        var words = (ST("TitleWords") ?? "PLAY DEMO").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 2)
            return false;
        Highlight.Index = 0;
        var lines = new List<(int, int, string, byte, byte)>();
        if (line1 is not null)
            lines.Add((22, 0, line1, 0, 10));
        if (line2 is not null)
            lines.Add((23, 0, line2, 0, 10));
        var answer = ask(new ChoiceRequest(null, words, false, CotabTitle.Play)
        {
            MenuPrompt = (afterDemo ? ST("SotsbDemoPrompt") : ST("TitlePrompt")) ?? "", MenuPromptColour = 13, PromptAsIs = true, TimeOut = (timeOut, CotabTitle.Demo),
            BlankScreen = true, BlankLines = lines,
        });
        return answer is int i && CotabTitle.StartsDemo(i);
    }

    /// <summary>
    /// <c>tpov_00ef:01a1</c>: DS:A601 = 0, DS:67E7 kept and set to 0, DS:8DBC (free training) = 0, the list's row 0;
    /// then the loop: the enabled bytes (<see cref="SotsbStartMenu.Enabled"/>), the party list, the enabled entries in
    /// the list routine <c>tpov_016b:13ee</c> (rows 12..22, column 9, <c>PartyMsg.SotsbChooseFunction</c>, the word <c>PartyMsg.SotsbMenuSelect</c>); the
    /// chosen entry's first letter is the key. Escape and E give no entry (the routine reads a null node: nothing runs).
    /// Every key but E and S clears the saved flag DS:7523. B with a party (or the demo) returns into the area loop.
    /// </summary>
    private void RunSotsb()
    {
        var hooks = Sotsb!;
        if (hooks.Hall is { } running)
        {
            // PROGRAM 0 (tpov_0050:3596): the same routine on the running game; Train and H offered while $7EA8 is set
            _sotsbGame = running;
            Party = running.Memory.Party ??= new EclParty();
            GameMemory = running.Memory;
        }
        if (hooks.Hall is null && hooks.TitleTimeOut is { } timeOut)
        {
            hooks.TitleTimeOut = null;
            bool afterDemo = hooks.TitleAfterDemo;
            hooks.TitleAfterDemo = false;
            if (SotsbTitleMenu(timeOut, afterDemo))
            {
                // The demo (root:0262…): disk 2, game speed 9, no start menu; the area loop starts script 3.
                var demo = hooks.NewGame(new EclParty(), true);
                Party = demo.Memory.Party ?? Party;
                GameMemory = demo.Memory;
                Started = demo;
                demo.RunSotsbBegin();
                return;
            }
        }
        byte modeAtEntry = _sotsbGame?.Memory.GameMode ?? 4; // DS:67E7 at start-up: 4
        if (_sotsbGame is not null)
            _sotsbGame.Memory.GameMode = 0;
        bool saved = false; // DS:7523
        bool freeTraining = false; // DS:8DBC
        bool[]? enabled = null;
        int row = 0; // the list's row (the routine's local, kept between passes)
        while (true)
        {
            bool hall = (_sotsbGame?.Memory.Read(SotsbStartMenu.HallCell) ?? 0) != 0;
            enabled = SotsbStartMenu.Enabled(Party.Current is not null, hall || freeTraining, enabled);
            var entries = Enumerable.Range(0, SotsbStartMenu.Count).Where(i => enabled[i]).Select(i => (SotsbMenuEntry)i).ToList();
            var rows = entries.Select(e => AmigaView.Case(SotsbEntry(e))).ToList();
            row = Math.Clamp(row, 0, rows.Count - 1);
            Highlight.Index = 0;
            // The lit word keeps its space (DOSBox-X s156). Escape answers 1 (no word there): no node. A message of an
            // entry (tpov_0151:16e3) stands on the bottom line in place of the prompt until the next key.
            var a = ask(new PickRequest(rows, [ST("SotsbMenuSelect") ?? "SELECT "], 1)
            {
                Prompt = _notice ?? ST("SotsbChooseFunction") ?? texts.ChooseFunction, Column = SotsbStartMenu.Column,
                TopRow = SotsbStartMenu.FirstRow, Selected = row, PartyList = true,
            }) as ListAnswer;
            _notice = null;
            if (a is null || a.Action is not (PickRequest.RowChosen or 0))
            {
                // Escape / E: the routine returns no node; its key is no entry's letter (nothing runs), and not E or S
                saved = false;
                continue;
            }
            row = Math.Clamp(a.Row, 0, rows.Count - 1);
            var entry = entries[row];
            char key = SotsbStartMenu.Letters[(int)entry];
            if (SotsbStartMenu.ClearsSaved(key))
                saved = false;
            switch (entry)
            {
                case SotsbMenuEntry.Drop:
                    SotsbDrop();
                    break;
                case SotsbMenuEntry.View:
                    if (SotsbPickCharacter())
                    {
                        SotsbGame();
                        View();
                    }
                    break;
                case SotsbMenuEntry.Add:
                    SotsbAdd();
                    break;
                case SotsbMenuEntry.Train:
                    SotsbTrain(freeTraining);
                    break;
                case SotsbMenuEntry.HumanChange:
                    SotsbChangeClass();
                    break;
                case SotsbMenuEntry.InitializeMouse:
                    // tpov_00ef:5508: the mouse / joystick drivers' set-up and BLADES.CFG (a machine setting, not
                    // copied: docs/decisions.md (b)); the Client's input is set on its controls screen
                    _notice = SotsbInputNotice;
                    break;
                case SotsbMenuEntry.Remove:
                    if (Party.Current is not null && SotsbPickCharacter() && Party.Current is { } cur)
                    {
                        if (SotsbStartMenu.RemoveDrops(cur))
                            SotsbDrop(picked: true);
                        else if (SotsbWriteRoster(cur))
                            SotsbGame().Vm.PartyRules.RemoveCurrent(countDown: true); // tpov_00ef:38a4(1, 0)
                        var g = SotsbGame();
                        // DS:67F5 is the VM's LeaveArea (the area loop's entry sets it again from the party). DS:67F6 is
                        // 0 while PROGRAM 0 (tpov_0050:3596) runs the menu and 1 after it, 0 again at a new game
                        // (tpov_00a1:09ea); read s157: 1 only in a title menu after an earlier PROGRAM 0, where the
                        // area loop's entry sets 67F5 anyway, so 0 is taken.
                        if (SotsbStartMenu.RemoveSetsEmptyFlag(Party.Members.Count, ds67F6: false))
                            g.Vm.LeaveArea = true;
                    }
                    break;
                case SotsbMenuEntry.Load:
                    SotsbLoad();
                    break;
                case SotsbMenuEntry.Save:
                    if (Party.Members.Count > 0)
                        saved = SaveMenu() || saved;
                    break;
                case SotsbMenuEntry.Begin:
                    if (!SotsbStartMenu.BeginReturns(Party.Members.Count, demo: false))
                        break;
                    {
                        var g = SotsbGame();
                        // PROGRAM 0's menu after a Load: the loaded game entered as the start menu's Begin enters it
                        // (Curse's rule, HallBeginLoadedException; the running script ends here)
                        if (hooks.Hall is { } hallGame && !ReferenceEquals(g, hallGame))
                            throw new HallBeginLoadedException(g, modeAtEntry, _sotsbLoadedSlot, sotsb: true);
                        g.Memory.GameMode = modeAtEntry;
                        g.Memory.Write(SotsbStartMenu.HallCell, 0); // $7EA8 = 0 at the routine's end
                        if (hooks.Hall is not null)
                            return; // PROGRAM 0: back to the running script
                        Started = g;
                        g.RunSotsbBegin();
                        return;
                    }
                case SotsbMenuEntry.Exit:
                {
                    bool quit = YesNo(ST("QuitToDos") ?? texts.QuitToDos);
                    bool? unsaved = quit && CotabStartMenu.AsksQuitUnsaved(Party.Members.Count, saved)
                        ? YesNo(ST("SotsbQuitUnsaved") ?? "QUIT UNSAVED? ") : null;
                    switch (SotsbStartMenu.Exit(quit, Party.Members.Count, saved, unsaved))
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
                case SotsbMenuEntry.Create:
                    SotsbCreate();
                    break;
                case SotsbMenuEntry.Modify:
                    SotsbModifyEntry();
                    break;
            }
        }
    }

    /// <summary>
    /// <c>tpov_0100:40c8</c>, the gate before Drop, View, H and Remove: <c>PartyMsg.SotsbPickCharacter</c> with the words <c>PartyMsg.SotsbPickWords</c>
    /// (<c>tpov_016b:03c9</c>, colours 13 / 10 / 15); the extended Up / Down pick the previous / next member
    /// (<c>tpov_0100:39ae</c>, <see cref="PartySelection.SelectSotsb"/>, both wrapping; the Client's Home / End and the
    /// pad's shoulders do the same)
    /// and the party list is drawn again; the loop ends on S, E or Escape (the set CS:40A8 = {0, E, S}). True on S.
    /// </summary>
    private bool SotsbPickCharacter()
    {
        if (Party.Current is null)
            return false;
        var words = (ST("SotsbPickWords") ?? "SELECT EXIT").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        while (true)
        {
            Highlight.Index = 0;
            var a = ask(new ChoiceRequest(null, words, false, 1)
            {
                MenuPrompt = ST("SotsbPickCharacter") ?? "WHO? ", MenuPromptColour = 13, PartySelect = true,
                UpAnswer = ChoiceRequest.PreviousMember, DownAnswer = ChoiceRequest.NextMember, // the program's keys
            });
            if (a is int p && (p == ChoiceRequest.PreviousMember || p == ChoiceRequest.NextMember))
            {
                PartySelection.SelectSotsb(Party, p == ChoiceRequest.NextMember ? PartySelection.SotsbDown : PartySelection.SotsbUp);
                continue;
            }
            return a is 0;
        }
    }

    /// <summary>
    /// Drop <c>tpov_00ef:23bb</c>: the gate (<see cref="SotsbPickCharacter"/>), then Curse's two questions ("Drop " +
    /// Drop / Forever, AreYouSure); on two Y the message (record 0x1A7 = 0: YouDump / OutBack, else BidsFarewell), the roster erase <c>tpov_00f8:0c33</c> (ROSTER DELETES) and the removal
    /// <c>tpov_00ef:38a4(1, 0)</c>; else the relief message. Remove's NPC branch calls it after its own gate, which
    /// asks once more here (<paramref name="picked"/> skips nothing: the program asks twice).
    /// </summary>
    private void SotsbDrop(bool picked = false)
    {
        _ = picked;
        if (!SotsbPickCharacter() || Party.Current is not { } c)
            return;
        // the module's texts (Curse's keys at SotSB's offsets), else the Client's wordings
        string T(string key, Func<string> fallback) => ST(key) ?? fallback();
        if (YesNo(ST("Drop") is { } d && ST("Forever") is { } fe ? d + c.Name + fe : texts.DropForever(c.Name))
            && YesNo(T("AreYouSure", () => texts.AreYouSure)))
        {
            _notice = c.Record[0x1A7] == 0
                ? ST("YouDump") is { } yd && ST("OutBack") is { } ob ? yd + c.Name + ob : texts.DumpOutBack(c.Name)
                : ST("BidsFarewell") is { } bf ? c.Name + bf : texts.BidsFarewell(c.Name);
            if (Sotsb!.RosterDeletes())
                CotabRosterFiles.Erase(Sotsb.RosterFolder,
                    ((string[])[".WHO", ".STF", ".SFX"]).Select(e => GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(c.Name) + e));
            SotsbGame().Vm.PartyRules.RemoveCurrent(countDown: true);
        }
        else
            _notice = ST("SighOfRelief") is { } sr ? c.Name + sr : texts.SighOfRelief(c.Name);
    }

    /// <summary>
    /// The roster writer <c>tpov_00f8:0da0</c> with no stem (Remove): the cleaned name + <c>.WHO</c> (the 439-byte
    /// record), <c>.STF</c> (items) and <c>.SFX</c> (effects), as Curse's writer (the overwrite question when the file
    /// exists, then a new file name): SotSB's calls the menu, root:6931 and the yes/no <c>tpov_016b:1885</c> before the three
    /// files (s160; Curse's shape, 6931 not decompiled `[?]`); its disk test is <c>tpov_00f8:04f3</c> (machine side).
    /// </summary>
    private bool SotsbWriteRoster(EclCharacter c)
    {
        var hooks = Sotsb!;
        string stem = GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(c.Name);
        while (stem.Length > 0 && File.Exists(Path.Combine(hooks.RosterFolder, stem + ".WHO")))
        {
            if (YesNo((ST("Overwrite") ?? "OVERWRITE ") + stem + (ST("OverwriteEnd") ?? "? ")))
                break;
            stem = "";
            while (stem.Length == 0)
                stem = GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(
                    ask(new TextRequest(ST("NewFileName") ?? "NEW FILE NAME: ", false, 8)) as string ?? "");
        }
        try
        {
            SotsbRosterFiles.Write(hooks.RosterFolder, stem, c);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _notice = "ROSTER: " + e.Message;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Add <c>tpov_00ef:34d7</c>: the window cleared; <c>PartyMsg.AddFrom</c> with the words <c>PartyMsg.SotsbAddSources</c> (S: DS:8DBA =
    /// 1, SotSB's <c>*.who</c>; C: 0, Curse's <c>*.guy</c>; E / Escape leave); the list (<see cref="SotsbRosterFiles.List"/>)
    /// in the list routine with <c>PartyMsg.AddPrompt</c> and <c>PartyMsg.AddWord</c>; Return or A on a row not marked: LoadChar
    /// <c>tpov_00f8:1ceb</c>, the row marked, the join test (<see cref="SotsbStartMenu.AddTest"/>) and the join
    /// <c>tpov_00f8:2676</c>, or the refusal message. The loop ends on E, Escape, six player characters or $7F3E = 8.
    /// Curse's records go through the import <c>tpov_00f8:13c3</c> (<see cref="GoldBox.Data.Module.Sotsb.SotsbSaveGame.LoadCurseChar"/>): no items.
    /// </summary>
    private void SotsbAdd()
    {
        var hooks = Sotsb!;
        var sources = (ST("SotsbAddSources") ?? "SOTSB CURSE EXIT").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Highlight.Index = 0;
        if (ask(new ChoiceRequest(null, sources, false, sources.Length - 1)
                { MenuPrompt = ST("AddFrom") ?? "ADD FROM: ", EmptyFrame = true }) is not int src || src < 0 || src >= 2)
            return;
        var mode = src == 0 ? SotsbAddSources.Mode.Secret : SotsbAddSources.Mode.Curse;
        if (mode == SotsbAddSources.Mode.Curse && hooks.ProgramDs is null)
        {
            _notice = sources[1] + " " + SotsbNeedsProgram;
            return;
        }
        var list = SotsbRosterFiles.List(hooks.RosterFolder, mode, Party.Members.Select(m => m.Name));
        if (list.Count == 0)
            return;
        var rows = list.Select(x => x.Shown).ToList();
        var g = SotsbGame();
        int row = 0;
        int pcs = Party.Members.Count(m => m.Record[0xFF] < 0x80);
        while (pcs < 6 && Party.Members.Count < 8)
        {
            Highlight.Index = 0;
            var a = ask(new PickRequest([.. rows.Select(AmigaView.Case)], [(ST("AddWord") ?? "ADD ").TrimEnd(), texts.Exit], 1)
                { Prompt = ST("AddPrompt") ?? texts.AddPrompt, Column = 1, Selected = row }) as ListAnswer;
            if (a is null || a.Action is not (PickRequest.RowChosen or 0))
                break;
            row = a.Row;
            if (row < 0 || row >= rows.Count || rows[row].StartsWith('*'))
                continue;
            var files = SotsbRosterFiles.Read(hooks.RosterFolder, list[row].File);
            if (files is null)
                continue;
            bool missing = false;
            var c = mode == SotsbAddSources.Mode.Curse
                ? GoldBox.Data.Module.Sotsb.SotsbSaveGame.LoadCurseChar(g.Vm, files.Value.Record, hooks.ProgramDs, files.Value.Effects, ref missing)
                : GoldBox.Data.Module.Sotsb.SotsbSaveGame.LoadChar(g.Vm, files.Value.Record, files.Value.Items, files.Value.Effects, ref missing);
            rows[row] = "* " + rows[row];
            var (joins, why, name) = SotsbStartMenu.AddTest(Party.Members, c, Party.Members.Count);
            if (joins)
            {
                GoldBox.Data.Module.Sotsb.SotsbSaveGame.Join(g.Vm, Party, c, ref missing);
                if (c.Record[0xFF] < 0x80)
                    pcs++;
                continue;
            }
            // the mark comes off (root:cdab(2, 1, row)) and the refusal shows
            rows[row] = rows[row][2..];
            _notice = why switch
            {
                AddRefusal.SecondOfKind => ST("AddPaladinEvil"),
                AddRefusal.TooMany => ST("AddRangers"),
                AddRefusal.Conflict => name + ST("AddNoEvil"),
                _ => null,
            };
            if (_notice is not null)
                ask(new ChoiceRequest(null, [], false) { MenuPrompt = _notice, TimeOut = (TimeSpan.FromSeconds(1), 0) });
            _notice = null;
        }
    }

    /// <summary>Load <c>tpov_00f8:2813</c>: the slot, the loaded game's party in the menu; Begin enters it as a load.</summary>
    private void SotsbLoad()
    {
        if (PickSlot() is not { } slot)
            return;
        _sotsbLoadedSlot = slot;
        PorGame g;
        try
        {
            g = Sotsb!.Load(slot);
        }
        catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"load {slot}: {e.Message}");
            _notice = texts.CouldNotLoad(slot);
            return;
        }
        _sotsbGame = g;
        Party.Members.Clear();
        if (g.Memory.Party is { } p)
            Party.Members.AddRange(p.Members);
        Party.CurrentIndex = Party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = Party;
        GameMemory = g.Memory;
    }
}

/// <summary>
/// SotSB's roster files in the save folder: <c>NAME.WHO</c> (the 439-byte record), <c>NAME.STF</c> (items, 67 bytes
/// each), <c>NAME.SFX</c> (effects, 9 bytes each); the list Add builds from them (<c>tpov_00f8:0016</c>).
/// </summary>
public static class SotsbRosterFiles
{
    /// <summary>
    /// The scan <c>tpov_00f8:0016</c> of <paramref name="mode"/>'s pattern: files of the mode's size only; the name at 0
    /// (a 16-byte Pascal string); a file is left out when the NPC byte (<see cref="SotsbAddSources.NpcByte"/>) is above
    /// 0x7F or its name, padded to 15, is a member's. The row is the name padded to 15 with spaces.
    /// </summary>
    public static List<(string File, string Shown)> List(string folder, SotsbAddSources.Mode mode, IEnumerable<string> members)
    {
        var list = new List<(string, string)>();
        if (!Directory.Exists(folder))
            return list;
        var names = members.Select(n => n.PadRight(15)).ToHashSet();
        string ext = mode == SotsbAddSources.Mode.Curse ? ".GUY" : ".WHO";
        foreach (var f in Directory.EnumerateFiles(folder).Where(f => Path.GetExtension(f).Equals(ext, StringComparison.OrdinalIgnoreCase))
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            var b = File.ReadAllBytes(f);
            if (b.Length != SotsbAddSources.Size(mode))
                continue;
            int n = Math.Min(b[0], (byte)15);
            var name = System.Text.Encoding.Latin1.GetString(b, 1, n);
            if (b[SotsbAddSources.NpcByte(mode)] > 0x7F || names.Contains(name.PadRight(15)))
                continue;
            list.Add((Path.GetFileName(f), name.PadRight(15)));
        }
        return list;
    }

    /// <summary>The record and its side files of the list's <paramref name="file"/>, or null when it is gone.</summary>
    public static (byte[] Record, byte[]? Items, byte[]? Effects)? Read(string folder, string file)
    {
        var path = Path.Combine(folder, file);
        if (!File.Exists(path))
            return null;
        string stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(file));
        byte[]? Side(string ext) => Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).FirstOrDefault(f => string.Equals(f, stem + ext, StringComparison.OrdinalIgnoreCase)) is { } p
                ? File.ReadAllBytes(p) : null
            : null;
        return (File.ReadAllBytes(path), Side(".STF"), Side(".SFX"));
    }

    /// <summary>The writer with no stem: <c>stem.WHO</c>, and <c>.STF</c> / <c>.SFX</c> when the lists are not empty (an
    /// empty list's file erased).</summary>
    public static void Write(string folder, string stem, EclCharacter c)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, stem + ".WHO"), [.. c.Record]);
        foreach (var (name, bytes) in GoldBox.Data.Module.Sotsb.SotsbSaveGame.MemberFiles(stem, c).Skip(1))
            File.WriteAllBytes(Path.Combine(folder, name), bytes);
        if (c.Items.Count == 0)
            File.Delete(Path.Combine(folder, stem + ".STF"));
        if (c.Effects.Count == 0)
            File.Delete(Path.Combine(folder, stem + ".SFX"));
    }
}

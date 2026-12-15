using System.Diagnostics;
using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The exploring screen of a 3D area, laid out like the original (DOSBox-X, PoR v1.3 EGA): the 88×88 view at pixel
/// (24, 24), the party list on the right, the position line under it, the text window, and the command line at the
/// bottom. Commands go to the area loop (<see cref="AreaLoop"/>) on the logic thread (<see cref="ScriptRunner"/>);
/// while the logic waits for the player, the menu, text entry or pause it asked for is shown here. Every request
/// works with keyboard, mouse and pad alone.
/// </summary>
public sealed class ExploreScreen : IScreen
{
    private const int ViewX = 24, ViewY = 24;
    private const int StatusRow = 15, TextRow = 17, TextRows = 6, HelpRow = 21, MenuRow = 24;

    private readonly PorGame _game;
    private readonly ClientPlayer _player;
    private readonly ScriptRunner _runner;
    private readonly IScreenHost _host;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>The command line, read from the player's START.EXE (the first word is the area map); our stand-in when not found.</summary>
    /// <summary>The adventure menu's rules on this game (<see cref="ShellAdventure"/>).</summary>
    private readonly AdventureRules _adventure;

    /// <summary>
    /// The program's shared menu highlight (DS:6B2B, <see cref="MenuHighlight"/>): the command line's highlighted item
    /// and the combat screen's menus. A command taken by its hotkey moves it there (DOSBox-X: after S, SEARCH; arrows
    /// leave it); it starts where the load menu left it, the loaded slot's place among the saves present (DOSBox-X:
    /// saves A, B, J, Load B → CAST, then the first combat menu on View).
    /// When the Client started at the party menu, the cell is the one the menus share (the load menu left it on the
    /// slot's place); with --save it starts at the slot's place among the original saves present.
    /// </summary>
    private readonly MenuHighlight _highlight;

    // State of the request on screen.
    private PlayerRequest? _shown;
    private int _selected;
    private string _typed = "";
    /// <summary>The money input 0x24F1D's line and screen cells (<see cref="TextRequest.Maximum"/> set), else null.</summary>
    private GoldBox.Core.Game.MoneyInput? _money;
    private TimeSpan _delayEnd;
    private DelayRequest? _bottomLineDrawn;
    private readonly ListPage _list = new();
    /// <summary>The training hall's screen (PROGRAM 0), drawn while <see cref="ClientPlayer.Hall"/> is set.</summary>
    private readonly HallView _hall = new();
    /// <summary>A click already chose this answer (a party member, a key wait); given on the next update.</summary>
    private object? _clickAnswer;
    private bool _hasClickAnswer;
    /// <summary>The combat screen: it takes over drawing and input while a fight runs (<see cref="CombatView.Active"/>).</summary>
    private readonly CombatScreen _combat;

    /// <summary>The art setting and the art drawn through it (combat pictures, encounter pictures).</summary>
    private readonly ClientArt _art;

    /// <summary>The picture window's animation, played while a menu with the animate flag waits.</summary>
    private readonly PictureAnimation _anim = new();

    /// <summary>
    /// The camp's picture: on entering the camp (0x196A0 → START 0x27D9 with DS:49F3 = 2) the program loads PIC block
    /// 0x1D (START 0x2852) and its menus animate it.
    /// </summary>
    public const int CampPicture = 0x1D;

    /// <summary>What the picture window shows: the camp's picture while camping, else the encounter picture (or null).</summary>
    private ViewPicture? ShownPicture =>
        _player.Camping ? new ViewPicture(ViewPictureKind.Picture, CampPictureOf(_game.Memory), null, 0, PicDisk(_game.Memory, CampPictureOf(_game.Memory)))
        : _player.Interface == Venue.Loot && _player.LootDrawn
            ? new ViewPicture(ViewPictureKind.Picture, LootPictureOf(_game.Memory), null, 0, PicDisk(_game.Memory, LootPictureOf(_game.Memory)))
        : _player.ViewPicture;

    /// <summary>
    /// The shown picture's frame delays as Curse's loader left the set: with animation off at its load
    /// (<see cref="GoldBox.Core.Ecl.EclMemory.LoadedPictureFirstFrameOnly"/>) a PIC set has its first frame only. PoR: every frame.
    /// </summary>
    private IReadOnlyList<uint> ShownDelays(ViewPicture shown)
    {
        var delays = _art.Pictures.Delays(shown);
        var m = _game.Memory;
        if (!CotabPictures.Applies(m) && !SotsbPictures.Applies(m)) // SotSB's loader tpov_0178:00ec keeps Curse's rule (:0308)
            // The shell's ANIM (Alter, backlog step 18b merge step 3) on PoR: animation off shows a picture's first frame.
            return CotabPictures.LoadedFrames(delays, m.CotabAnimationOn == 0 && shown.Kind == ViewPictureKind.Picture);
        bool firstOnly = shown.Kind == ViewPictureKind.Picture && m.LoadedPictureName == CotabPictures.PicFile
            && m.LoadedPicture == shown.Id ? m.LoadedPictureFirstFrameOnly : CotabPictures.FirstFrameOnly(m, CotabPictures.PicFile);
        return CotabPictures.LoadedFrames(delays, firstOnly);
    }

    /// <summary>
    /// The loot menu's picture: 0x644B redraws the screen for DS:49F3 = 6 (START 0x3379, case 6 at 0x3458), which shows
    /// PIC block 1 through the same call as the camp's (0x3D0:0x2A) and draws no position line (read s21; DOSBox-X: the
    /// treasure chest).
    /// </summary>
    public const int LootPicture = 1;

    /// <summary>The camp's PIC: SotSB's 0x3B (<c>tpov_0151:3031</c> mode 2), else 0x1D.</summary>
    public static int CampPictureOf(GoldBox.Core.Ecl.EclMemory m) => SotsbPictures.Applies(m) ? SotsbPictures.CampPicture : CampPicture;

    /// <summary>The loot's PIC: SotSB's 0x3C (<c>tpov_0151:3031</c> mode 6; DOSBox-X s156: the treasure page), else 1.</summary>
    public static int LootPictureOf(GoldBox.Core.Ecl.EclMemory m) => SotsbPictures.Applies(m) ? SotsbPictures.LootPicture : LootPicture;

    /// <summary>The PIC file's disk for <paramref name="id"/>: SotSB's loader's fixed files (<see cref="SotsbPictures.PicDisk"/>), else the disk byte.</summary>
    public static int PicDisk(GoldBox.Core.Ecl.EclMemory m, int id) => SotsbPictures.Applies(m) ? SotsbPictures.PicDisk(id, m.Disk) : m.Disk;

    /// <summary>The combat screen this screen hands over to during a fight.</summary>
    public CombatScreen Combat => _combat;

    public ExploreScreen(PorGame game, ClientPlayer player, ScriptRunner runner, IScreenHost host, char lastLetter = 'A',
        ClientArt? art = null, MenuHighlight? highlight = null)
    {
        _highlight = highlight ?? new MenuHighlight { Index = SaveStartIndex(game, lastLetter) };
        _list.Shared = _highlight; // the list pages enter and page the list routine's global top (MenuHighlight.ListTop)
        _game = game;
        _player = player;
        player.MenuCellFirst = () => _highlight.Index = 0; // Curse's Cast: DS:72AE := 1
        game.Loop.Redrawn += () =>
        {
            player.PositionLineErased = false; // the step redraws the position line (0x17707)
            player.ViewDrawn(); // the view replaces the picture, sprite or blank on screen
            Interlocked.Increment(ref _viewRedraws); // and a picture kept on screen (DrawView)
        };
        player.PositionLineSource = () => StatusLine(game, player.CampingLine);
        // Another game than the line was last taken from (Curse's next demo run or new game after its area loop ended):
        // the area loop's entry draws the screen with the new game's line (DOSBox-X s120: the second demo run shows
        // "7,13 E 00:00", the reset's facing and clock, not the first run's last line).
        if (!ReferenceEquals(player.PositionLineGame, game))
        {
            player.PositionLineGame = game;
            player.PositionLineNow();
        }
        game.Loop.TravelFacingSet += player.PositionLineNow; // the overland arrow's new facing on the line before the step
        game.Loop.ViewDrawn += () =>
        {
            player.PositionLineNow(); // a turn draws the line after the view (0x17266); A leaves it as it was
            player.ViewDrawn(); // a turn or the area map (0x2EEF4) draws over the picture or blank (DOSBox-X s42)
            Interlocked.Increment(ref _viewRedraws);
        };
        game.Vm.ScriptSwitchStarted += player.SwitchStarted;
        // A switch whose rule drew no view leaves the old script's view in the window until something draws it
        // again (DOSBox-X s125, both games). PoR's overland command routine draws its screen as soon as the switch
        // is over (START 0x36FE, AreaLoop.OverlandInterfacePending): the kept view ends there.
        game.Vm.ScriptSwitchEnded += () =>
        {
            if (OverlandUi.Commands(game))
                player.SwitchEnded();
        };
        game.Vm.ScriptSwitchRedrawn += () =>
        {
            player.SwitchRedrawn(); // 0x3FF5: the new area's view over the old script's picture or blank
            Interlocked.Increment(ref _viewRedraws);
        };
        _runner = runner;
        _host = host;
        _art = art ?? new ClientArt(game.Content, null, new ScreenPalette(), Data.Por.PorArtChoice.Dos);
        _combat = new CombatScreen(player.FightView, _art.Combat, game.Art.Font, runner, player.Chooser.Text,
            player.Resources.ItemWord)
        {
            CotabItemNames = player.Resources.CotabItemNames,
            SotsbItemNames = player.Resources.SotsbItemNames,
            StatusName = s => player.Resources.StatusName(s),
            Report = Report,
            Highlight = _highlight,
            Pictures = _art.Pictures,
        };
        // The AI's key check (0xBB81) takes a key waiting from the AI turn's pauses (the logic thread runs only while
        // this screen's Update waits for it).
        if (game.Kit is { } kit)
        {
            kit.AiKey = () => _keys?.TakeAiKey() ?? 0;
            // Alt-X (0x1638E) works when the start word equals the program's copy of the debugging word (0x16374). The
            // Amiga program has no Alt-X (CombatScreen.AltKeys): under the Amiga art the AI's key check ignores it too.
            var program = game.Content.Program();
            // Curse's Alt-X (tpov_008d:48d9) compares ParamStr(2) with the word DS:8C94 (the start menu's debug word,
            // text key PartyMsg.DebugWord), not ParamStr(1) with a GAME.OVR string (read s151).
            kit.AltXEnabled = () => !AmigaView.On && AltXAllowed(program, player.ProgramWord);
        }
        _adventure = AdventureRulesOf(game, player);
    }

    /// <summary>
    /// The adventure menu's rules for PoR, Curse and SotSB (<see cref="ShellAdventure"/>): PoR's overland line without
    /// AREA, no INV (no special items in these games), SAVE wherever the player has a save book.
    /// </summary>
    internal static AdventureRules AdventureRulesOf(PorGame game, ClientPlayer player) => new()
    {
        Overland = () => OverlandUi.Commands(game),
        OverlandCommands = ShellAdventure.PorOverland,
        Save = player.Saves is not null,
    };

    /// <summary>Whether Alt-X works: PoR compares ParamStr(1) with its GAME.OVR word (<c>Fight.Password</c>); Curse
    /// (<c>tpov_008d:48d9</c>) compares ParamStr(2) with the debug word DS:8C94 (<c>PartyMsg.DebugWord</c>).</summary>
    internal static bool AltXAllowed(PorProgramData? program, string? tail) =>
        program?.Text("Fight.Password") is { Length: > 0 } word
            ? HallScreens.ParamStr1(tail) == word
            : program?.Text("PartyMsg.DebugWord") is { Length: > 0 } debugWord
                && CotabTitle.IsDebugWord(CotabTitle.ParamStr(tail, 2), debugWord);

    public PorGame Game => _game;

    /// <summary>The creation and roster pages over the training hall and the camp's icon editor (a <see cref="PartyMenuScreen"/>
    /// overlay), or null.</summary>
    public Func<IScreen>? PartyPages { get; init; }

    /// <summary>Curse: the start menu after its area loop ended (DS:4FE0; START's main loop runs the new-game reset
    /// <c>tpov_0060:06e5</c>, then <c>tpov_00a7:01cc</c> again), or null.</summary>
    public Func<IScreen?>? CotabMenu { get; init; }

    /// <summary>The party menu's page (rows 0–23) the Load came from, drawn under a Load's vector 4 while
    /// <see cref="ClientPlayer.PartyMenuUnder"/>.</summary>
    public byte[]? PartyMenuPage { get; set; }

    /// <summary>A save loaded in the training hall: the new game's screen (its entry run), or null when it failed.</summary>
    public Func<char, IScreen?>? LoadSave { get; init; }

    /// <summary>Curse: Begin in the hall's menu after its Load (<see cref="HallBeginLoadedException"/>): the running
    /// script has ended; the loaded game's screen with its entry run on a new script thread, or null when it failed.</summary>
    public Func<HallBeginLoadedException, IScreen?>? HallBegin { get; init; }

    /// <summary>The hall's Begin this screen has acted on (the fault stays on the runner until its next start).</summary>
    private HallBeginLoadedException? _hallBegun;

    /// <summary>
    /// The party menu after the party is destroyed (QoL <see cref="ClientSettings.AfterDefeatMenu"/>); null: as the
    /// original, whose game loop returns and the program quits to DOS (START 0x142, docs/re/start-menu.md section 8).
    /// </summary>
    public Func<IScreen?>? PartyMenu { get; init; }

    /// <summary>The controls screen's MAIN MENU row: the Client starts again at its main menu (backlog step 17); null: no row.</summary>
    public Action? MainMenu { get; init; }

    /// <summary>The phase 6 QoL options, by group (the controls screen's OPTIONS row); null or empty: no such row.</summary>
    public IReadOnlyList<OptionGroup>? OptionGroups { get; init; }

    /// <summary>The read-only info pages (QoL COMBAT INFO, PARTY HUD; docs/info-panels.md); null: none.</summary>
    public InfoPanels? Info { get; init; }
    /// <summary>QoL automap (lane B, docs/automap.md): its screen for the command line's <see cref="GameAction.Automap"/>
    /// (or a right click on the view), null while the option is off; null itself: no automap.</summary>
    public Func<IScreen?>? Automap { get; init; }

    /// <summary>The automap option is on (a right click on the view opens it; off, the click does nothing, as before).</summary>
    public Func<bool>? AutomapOn { get; init; }
    /// <summary>The party tools screen (GBC cheats, docs/party-tools.md) for the controls screen, or null when no tool
    /// is on.</summary>
    public Func<IScreenHost, IScreen?>? PartyTools { get; init; }
    /// <summary>Called on every update while the logic is parked (party, in a fight): the item cheats' watch.</summary>
    public Action<GoldBox.Core.Ecl.EclParty?, bool>? PartyWatch { get; init; }
    /// <summary>QoL JOURNAL: the journal screen (null while the option is off), opened by <see cref="GameAction.Journal"/>
    /// on the command line and from the controls screen's JOURNAL row; null: no journal.</summary>
    public Func<IScreen?>? Journal { get; init; }
    /// <summary>The ECL monitor for the quick menu (docs/debug-tools.md), built only when chosen (it takes the debug
    /// session's notice); null: no entry.</summary>
    public Func<IScreen?>? DebugMonitor { get; init; }
    /// <summary>DEBUG TOOLS is on: the quick menu lists <see cref="DebugMonitor"/>.</summary>
    public Func<bool>? DebugMonitorOn { get; init; }
    public Audio.SoundSetting? Sound { get; init; }

    /// <summary>
    /// The command line waits for a command: the automap's and the journal's keys act now (the same test for their keys
    /// and the quick menu's entries). The fight, a request the logic waits on, or this screen left: not.
    /// </summary>
    private bool AtCommandPrompt => !_combat.Active && !_left && _runner.Pending is null;

    /// <summary>
    /// The quick menu's entries as this screen stands (user s77 decision 4, docs/qol-plan.md "Quick menu"): each opens
    /// what its own key would open now, else is greyed out; the ECL monitor is listed only with DEBUG TOOLS on.
    /// </summary>
    public IReadOnlyList<QuickMenuEntry> QuickMenuEntries()
    {
        var list = new List<QuickMenuEntry>
        {
            new("PARTY PAGE", GameAction.PartyInfo, Info is { CanOpenParty: true } info ? info.PartyPage : null),
            new("AUTOMAP", GameAction.Automap, AtCommandPrompt && AutomapOn?.Invoke() == true ? Automap : null),
            new("JOURNAL", GameAction.Journal, AtCommandPrompt && Journal?.Invoke() is not null ? Journal : null),
        };
        if (DebugMonitor is not null && DebugMonitorOn?.Invoke() == true)
            list.Add(new("DEBUG MONITOR", GameAction.DebugMonitor, DebugMonitor));
        return list;
    }

    /// <summary>This screen handed over to another game or the menu.</summary>
    private bool _left;

    /// <summary>The action layer of the last update (the AI's key check reads its key buffer).</summary>
    private ActionInput? _keys;

    /// <summary>The shared menu highlight cell (0-based, DS:6B2B − 1).</summary>
    public int MenuHighlight => _highlight.Index;

    /// <summary>The highlighted entry of the bottom-line menu on screen.</summary>
    public int Selected => _selected;

    /// <summary>The picture window's animation frame (0-based).</summary>
    public int PictureFrame => _player.HeldPictureFrame ?? _anim.Shown;

    /// <summary>The adventure menu now (<see cref="ShellAdventure.Line"/>): the overland's words while DS:49FA is 2–4.</summary>
    private string[] Commands => ShellAdventure.Words(ShellAdventure.Line(_adventure));

    public bool ShowingAreaMap => _game.Loop.ShowAreaMap;

    // ---------------------------------------------------------------------------------------------------------------
    // Commands
    // ---------------------------------------------------------------------------------------------------------------

    private void Run(AreaCommand command)
    {
        if (_runner.Busy || _game.Loop.Defeated || _player.Halted is not null)
            return;
        _promptSeen = false;
        _player.Notice = null;
        if (_player.ViewBlanked && !OverlandUi.Shown(_game) && !CotabPictures.Applies(_game.Memory) && !SotsbPictures.Applies(_game.Memory)) // Curse's and SotSB's CLEARBOX draw the box
            _player.ViewBoxBlank = true; // the command's redraw draws the view alone (ClientPlayer.ViewBoxBlank)
        _player.ViewBlanked = false; // CLEARBOX's blank lasts until the next command's redraw (or a script switch's, SwitchRedrawn)
        char? letter = command switch
        {
            AreaCommand.AreaMap => 'A',
            AreaCommand.Encamp => 'E',
            AreaCommand.Search => 'S',
            AreaCommand.Look => 'L',
            _ => null,
        };
        if (letter is { } l)
            Took(l);
        if (command == AreaCommand.Encamp && SotsbPictures.Applies(_game.Memory))
            _player.SotsbEncampCell = true; // tpov_0050:3db9: DS:8A61 := 1 around the camp
        // The position line as the program leaves it: A loops inside the command routine with no redraw; every other
        // command redraws it (a turn, the step 0x17438, the camp) unless its script switches (see StaleStatusLine).
        if (command != AreaCommand.AreaMap)
        {
            _player.PositionLineErased = false;
            _player.ForgetPagePrompt(); // the command line is drawn again over the bottom row
            _player.CommandRedrawn(); // PROTECT's glyphs on the frame go with the redraw (ClientPlayer.ScreenGlyphs)
            _staleLine = null;
            _lineAtCommand = StatusLine(_game, _player.CampingLine);
            _scriptAtCommand = _game.Vm.CurrentScript;
        }
        // The command read's way out (PoR 0x17054 at tpov_0072:0d22, read s127; Curse tpov_0099:0b35, s125) clears the
        // text window (1, 17)–(38, 22) when a PRINT / PRINTCLR, VMENU or ENCMENU wrote since the last clear (DS:84E4 /
        // DS:8B80 = 0, then := 1): on the keys that end the read (Up, E, L; the overland's arrows), not on a turn, A,
        // S, C or V.
        if (_game.Loop.ReadClearsTextWindow(command))
            _player.Text.Clear();
        _player.PositionLineNow(); // the line on screen at the prompt, held while the command runs
        _runner.Start(() => _game.Loop.Execute(command));
        if (_runner.Fault is { } e)
            Report(e);
        AfterCommand();
    }

    /// <summary>
    /// C and V (0x17054 → 0x17CD2 / 0x21AED, both lines): the routine reads the next key after them, so no vector runs and
    /// no time passes (<see cref="AreaLoop.MenuCommand"/>); the shared highlight moves to the word (the View page opens
    /// on that cell). A CLEARBOX blank is not touched here: View's exit and Cast's redraw draw START 0x3379
    /// (<see cref="ClientPlayer.InterfaceDrawn"/>), a Cast with nothing memorised draws nothing (P s41).
    /// </summary>
    private void RunMenu(AreaCommand command)
    {
        if (_runner.Busy || _game.Loop.Defeated || _player.Halted is not null)
            return;
        _promptSeen = false;
        _player.Notice = null;
        Took(command == AreaCommand.View ? 'V' : 'C');
        _player.PositionLineNow(); // the line on screen at the prompt, held while the command runs
        _runner.Start(() => _game.Loop.MenuCommand(command));
        if (_runner.Fault is { } e)
            Report(e);
        AfterCommand();
    }

    /// <summary>The adventure menu's SAVE (docs/saves-qol.md): the camp's Save from the command line; no vector runs, no time passes.</summary>
    private void RunSaveAnywhere()
    {
        if (_runner.Busy || _game.Loop.Defeated || _player.Halted is not null)
            return;
        _player.Notice = null;
        _runner.Start(_player.SaveAnywhere);
        if (_runner.Fault is { } e)
            Report(e);
        AfterCommand();
    }

    /// <summary>A command prompt was seen since the last command (<see cref="ClientPlayer.CommandPrompt"/>).</summary>
    private bool _promptSeen;

    /// <summary>The area loop ended (party destroyed, DS:49FF, after its screen and key): the program quits, or the
    /// party menu follows with the option on. Curse (DS:4FE0: PROGRAM 3 or a wipe): the program goes back to its start
    /// menu <c>tpov_00a7:01cc</c> with a new game (<see cref="CotabMenu"/>).</summary>
    /// <summary>
    /// The next update runs <see cref="RunPass"/>: Curse's command read with no key is due. The program draws no command
    /// line and no help there (the overland camp's Exit: row 24 blank while the map is drawn, then vector 1's menu;
    /// DOSBox-X s134, the 80-forest camp), so a frame drawn in between shows neither.
    /// </summary>
    private bool PassDue => !_runner.Busy && !_game.Loop.Ended && !_game.Loop.Defeated && _player.Halted is null
        && _game.Loop.ReadsNoKey;

    /// <summary>
    /// Curse's command loop in a game mode other than 4 (<see cref="AreaLoop.ReadsNoKey"/>): no menu, no key; the read
    /// clears the text window when a PRINT, VMENU or ENCMENU wrote since the last read (DS:8B80), and the loop runs
    /// vector 0, the redraw (nothing in the window unless DS:759A asks for the big picture) and vector 1.
    /// </summary>
    private void RunPass()
    {
        _player.Notice = null;
        if (_game.Loop.ReadClearsTextWindow(AreaCommand.Pass)) // tpov_0099:0b35: DS:8B80 = 0 → the window cleared, DS:8B80 := 1
            _player.Text.Clear();
        _runner.Start(() => _game.Loop.Execute(AreaCommand.Pass));
        if (_runner.Fault is { } e)
            Report(e);
        AfterCommand();
    }

    private void AfterCommand()
    {
        if (_left)
            return;
        if (_game.Loop.Ended && !_game.Loop.VmSteps && PartyMenu is not null && PartyMenu() is { } menu)
            Leave(menu);
        else if (_game.Loop.Ended && _game.Loop.VmSteps && CotabMenu?.Invoke() is { } start)
            Leave(start);
        else if (_game.Loop.Ended)
        {
            _left = true;
            _host.Quit();
        }
        else if (_player.Halted is { } halt)
            _player.Notice = ClientPlayer.HaltNotice(halt);
    }

    private void Leave(IScreen next)
    {
        _left = true;
        _host.Replace(next);
    }

    private void Report(Exception e)
    {
        if (e is HallBeginLoadedException begin)
        {
            if (ReferenceEquals(begin, _hallBegun))
                return;
            _hallBegun = begin;
            if (HallBegin?.Invoke(begin) is { } loaded)
                Leave(loaded);
            else
                _player.Notice = $"SAVE {begin.Slot} COULD NOT BE LOADED.";
            return;
        }
        if (e is HallLoadException load)
        {
            if (LoadSave?.Invoke(load.Slot) is { } next)
                Leave(next);
            else
                _player.Notice = $"SAVE {load.Slot} COULD NOT BE LOADED.";
            return;
        }
        if (e is ProgramHaltException halt)
        {
            // The original quits to DOS there (ClientPlayer.Halt showed it when the screen had the hook): the game is over.
            _player.Halted ??= halt;
            _player.Notice = ClientPlayer.HaltNotice(halt);
            return;
        }

        Console.Error.WriteLine("game logic: " + e);
        _player.Notice = "ERROR: " + e.Message.ToUpperInvariant();
    }

    /// <summary>The action of an adventure menu word (<see cref="ShellAdventure"/>).</summary>
    private GameAction? CommandAction(string word) => ShellAdventure.Of(word) switch
    {
        AdventureCommand.Area => GameAction.AreaMap,
        AdventureCommand.Encamp => GameAction.Encamp,
        AdventureCommand.Search => GameAction.Search,
        AdventureCommand.Look => GameAction.Look,
        AdventureCommand.View => GameAction.View,
        AdventureCommand.Cast => GameAction.Cast,
        AdventureCommand.Save => GameAction.SaveAnywhere,
        _ => NotYet(word),
    };

    /// <summary>A command taken by its hotkey: the shared highlight moves to it. Curse's command line
    /// (<c>tpov_0099:08df</c>) then sets the cell DS:72AE := 1 for V (before View <c>tpov_00af:0b70</c>) and for E, so
    /// View's menu and the camp's open on their first word (DOSBox-X s120: ITEMS lit after the area menu's V; PoR
    /// leaves the cell on the command's word). Its C does the same when the member's status is 0, as the Cast
    /// routine itself does (<see cref="ClientPlayer.MenuCellFirst"/>).</summary>
    private void Took(char letter)
    {
        int at = Array.FindIndex(Commands, w => w[0] == letter);
        if (at >= 0)
            _highlight.Chosen(at);
        if (letter is 'V' or 'E' && CotabPictures.Applies(_game.Memory))
            _highlight.Index = 0;
    }

    /// <summary>
    /// The load menu's highlight after picking <paramref name="slot"/>: its place among the saves present (the menu
    /// lists the letters of the SAVGAM?.DAT files found, A to J; a module holds its shipped saves as engine saves
    /// <c>x.json</c>, which count the same). 0 when unknown.
    /// </summary>
    public static int LoadMenuIndex(string? saveFolder, char slot)
    {
        if (saveFolder is null || !Directory.Exists(saveFolder))
            return 0;
        var letters = Directory.EnumerateFiles(saveFolder)
            .Select(Path.GetFileName)
            .Select(n => n is { Length: 11 } && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase) &&
                         n.EndsWith(".DAT", StringComparison.OrdinalIgnoreCase) ? n[6]
                : n is { Length: 6 } && n.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? n[0]
                : '\0')
            .Select(char.ToUpperInvariant)
            .Where(ch => ch is >= 'A' and <= 'J')
            .Distinct()
            .Order()
            .ToList();
        int i = letters.IndexOf(slot);
        return i < 0 ? 0 : i;
    }

    /// <summary>
    /// The cell a game started straight from a save (<c>--save</c>, no start menu) opens with. PoR's Load goes into the
    /// game from its load menu, so the cell is the slot's place there (<see cref="LoadMenuIndex"/>; DOSBox-X s18). Curse's
    /// Load comes back to the start menu and the game starts with Begin; the start menu's read leaves the cell on the
    /// first entry (the Client's start menu: <c>MenuHighlight.Start(0)</c>), so the first command line has AREA lit and
    /// a fight's first menu MOVE, whatever slot was loaded (DOSBox-X s121 with slots A–D and s122 with A and D, slot D
    /// each time: AREA / MOVE lit). SotSB the same (Load back to its start menu, then Begin; DOSBox-X s156, slot C:
    /// MOVE, its line's first word, lit; the shell's line has no MOVE, <see cref="ShellAdventure"/>, so AREA is lit).
    /// </summary>
    public static int SaveStartIndex(PorGame game, char slot) =>
        CotabPictures.Applies(game.Memory) || SotsbPictures.Applies(game.Memory) ? 0 : LoadMenuIndex(game.Content.SaveFolder, char.ToUpperInvariant(slot));

    private GameAction? NotYet(string command)
    {
        Took(command[0]);
        _player.Notice = command + ": NOT IN THIS BUILD YET.";
        return null;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Mouse
    // ---------------------------------------------------------------------------------------------------------------

    public GameAction? MapClick(ScreenClick click)
    {
        if (Info?.Click(click, _runner.Pending) == true)
            return null;
        if (_combat.Active)
            return _combat.MapClick(click);
        Sync();
        if (_runner.Pending is { } request)
            return RequestClick(request, click);
        if (click.Right)
            return AutomapOn?.Invoke() == true && click.Y < MenuRow * 8 && click.X < 17 * 8 ? GameAction.Automap : null; // the automap (QoL)
        int col = click.X / 8, row = click.Y / 8;
        if (CotabBigPicture() is not null)
            return row == MenuRow && WordAt(Commands, col) is { } bigCmd ? CommandAction(Commands[bigCmd]) : null; // no view or party list under it
        if (OverlandUi.Commands(_game))
        {
            if (OverlandUi.Click(_game, click.X, click.Y) is { } travel)
                return travel;
        }
        else if (click.X >= ViewX && click.X < ViewX + 88 && click.Y >= ViewY && click.Y < ViewY + 88)
        {
            int vx = click.X - ViewX, vy = click.Y - ViewY;
            if (vx < 29) return GameAction.TurnLeft;
            if (vx >= 59) return GameAction.TurnRight;
            return vy >= 59 ? GameAction.TurnAround : GameAction.Forward;
        }
        if (col >= 17 && row >= 4 && _game.Memory.Party is { } party && row - 4 < Math.Min(8, party.Members.Count))
        {
            // A click on a name: the pick as Home / End would reach it (mouse stand-in for 0x173BF).
            party.CurrentIndex = row - 4;
            PositionLineDrawn();
            return null;
        }
        if (row == MenuRow && WordAt(Commands, col) is { } cmd)
            return CommandAction(Commands[cmd]);
        if (row == HelpRow + 1 && _player.Text.IsEmpty)
            return GameAction.Controls;
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_combat.Active)
        {
            _combat.Hover(x, y);
            return;
        }
        Sync();
        if (_runner.Pending is HallMenuRequest hm)
            _hall.Hover(hm, x / 8, y / 8);
        else if (_runner.Pending is ListRequest l)
            _list.Hover(l, x / 8, y / 8);
        else if (_runner.Pending is ChoiceRequest c && ItemAt(c, x / 8, y / 8) is { } i)
            _selected = i;
        else if (_runner.Pending is TextRequest t && CellAt(t, x / 8, y / 8) is { } k)
            _selected = k;
    }

    private GameAction? RequestClick(PlayerRequest request, ScreenClick click)
    {
        switch (request)
        {
            case KeyRequest:
                return GameAction.Confirm;
            case HallMenuRequest hm:
                if (!click.Right && _hall.Click(hm, click.X / 8, click.Y / 8, _game.Memory.Party?.Members.Count ?? 0) is { } ha)
                {
                    _clickAnswer = ha;
                    if (ha is char hk && HallScreens.EntryOf(hk) is { } he)
                        _highlight.Chosen((int)he);
                    _hasClickAnswer = true;
                }
                return null;
            case ListRequest l:
                return _list.Click(l, click);
            case ChoiceRequest { ListRow: not null } list:
                if (click.Right)
                    return GameAction.Cancel; // Escape: the highlighted entry (VMENU stores the position)
                if (click.Y / 8 == MenuRow && WordAt([.. ListWords(list).Select(w => w.Word)], click.X / 8 - 1) is { } wi)
                {
                    _listWord = wi;
                    _listPageClick = ListWords(list)[wi].Down;
                    return null;
                }
                if (ItemAt(list, click.X / 8, click.Y / 8) is { } li)
                {
                    _selected = li;
                    return GameAction.Confirm;
                }
                return null;
            case ChoiceRequest c:
                if (click.Right)
                    return c.CancelIndex is not null ? GameAction.Cancel : null;
                if (ItemAt(c, click.X / 8, click.Y / 8) is { } i)
                {
                    _selected = i;
                    if (c.ConfirmAnswer is null)
                        return GameAction.Confirm;
                    // the clicked item itself where Confirm has its own answer (the rest-time menu's Enter = Rest)
                    _clickAnswer = i;
                    _hasClickAnswer = true;
                    return null;
                }
                if (c.PartySelect && CotabBigPicture() is null && RosterAt(click.X / 8, click.Y / 8) is { } m)
                {
                    _clickAnswer = TradeContext.MemberPick - m;
                    _hasClickAnswer = true;
                }
                return null;
            case TextRequest t:
                if (click.Right)
                {
                    Backspace();
                    return null;
                }
                if (CellAt(t, click.X / 8, click.Y / 8) is { } k)
                {
                    _selected = k;
                    return GameAction.Confirm;
                }
                return null;
            default:
                return null;
        }
    }

    /// <summary>The word under a column of a line of words separated by one space.</summary>
    private static int? WordAt(IReadOnlyList<string> words, int col)
    {
        int c = 0;
        for (int i = 0; i < words.Count; i++)
        {
            if (col >= c && col < c + words[i].Length)
                return i;
            c += words[i].Length + 1;
        }
        return null;
    }

    private const int ListFirstRow = TextRow + 1, ListRows = TextRows - 1;

    /// <summary>A vertical list's first row and row count: VMENU's window (<see cref="ChoiceRequest.ListRow"/> to row 22)
    /// or the Client's own under the prompt.</summary>
    private static (int First, int Rows) ListWindow(ChoiceRequest c) =>
        c.ListRow is { } r ? (r, Math.Max(1, TextWindow.Bottom - r + 1)) : (ListFirstRow, ListRows);

    private int ListTop(ChoiceRequest c)
    {
        if (c.ListRow is not null)
            return _listTop;
        int rows = ListWindow(c).Rows;
        return Math.Clamp(_selected - rows + 1, 0, Math.Max(0, c.Items.Count - rows));
    }

    // ---- VMENU's list routine 0x2D669 (ChoiceRequest.ListRow; P s30, D s44) --------------------------------------

    /// <summary>The list window's first entry (DS:6B29, the shared <see cref="MenuHighlight.ListTop"/>): 0 when VMENU
    /// opens (its position 0, 0x2D766), moved only by Next / Prev, which leave it in the shared word.</summary>
    private int _listTop;

    /// <summary>The lit word of the list's menu line (the shared cell; 0x2D6B9 stores 1 on entry).</summary>
    private int _listWord;

    /// <summary>A click on Next (true) or Prev (false) waiting for the next update (ours).</summary>
    private bool? _listPageClick;

    /// <summary>The list's menu line: Next while entries remain below the window, Prev while the top is past 0
    /// (0x2D7E6–0x2D854; VMENU passes an empty word and no Exit). Each word with its direction (true = down).</summary>
    private List<(string Word, bool Down)> ListWords(ChoiceRequest c)
    {
        var words = new List<(string, bool)>();
        if (c.Paging is not { } p)
            return words;
        var (next, prev) = ListWindowSteps.Words(_listTop, ListWindow(c).Rows, c.Items.Count);
        if (next) words.Add((p.Next, true));
        if (prev) words.Add((p.Prev, false));
        return words;
    }

    /// <summary>The lit word as the menu routine shows it: a cell past the last entry goes back to the first (0x2CCE5).</summary>
    private int ListWord(ChoiceRequest c) => _listWord < ListWords(c).Count ? _listWord : 0;

    private void PageList(ChoiceRequest c, bool down)
    {
        (_selected, _listTop) = ListWindowSteps.Page(_selected, _listTop, ListWindow(c).Rows, c.Items.Count, down);
        _highlight.ListPaged(_listTop); // 0x2D502: the global word, kept for the next list
        _listWord = ListWord(c);
    }

    /// <summary>
    /// VMENU's keys as the list routine 0x2D669 takes them (read s44): Home / End (keypad 7 / 1; the Client's Up / Down
    /// too) move the highlight inside the window, wrapping there (0x2D594); N / P (the shown words' hotkeys) and PgDn /
    /// PgUp (keypad 3 / 9, only while the word shows) move the window by its rows, at most to the last full window
    /// (0x2D502); ',' / '.' (Left / Right) move the lit word; any other key the menu returns (Return, space) picks the
    /// highlighted entry, and so does Escape: 0x2D669 then returns no entry, but VMENU stores the position it leaves
    /// (0x1D9E). Other letters, E included, are no hotkey and do nothing (DOSBox-X s44). The pad pages with its
    /// shoulders / triggers as the spell lists (user s30). The Amiga's list routine (hunk 13 +0x2B76, keys +0x2E88–0x2F44,
    /// read s173; ecl-format.md VMENU, FS-UAE) moves the highlight with keypad 8 / 2 instead of 7 / 1 (which do nothing
    /// there), pages with keypad 9 / 3 and N / P the same, and Escape (or an Exit word's E) ends it, VMENU storing the
    /// position all the same: under Amiga the Client takes keypad 8 / 2 (and its Up / Down) and not Home / End.
    /// </summary>
    private Reply? ListAnswer(ChoiceRequest c, ActionInput input)
    {
        int n = c.Items.Count, rows = ListWindow(c).Rows;
        var words = ListWords(c);
        bool keys = input.LastDevice == InputDevice.Keyboard, pad = input.LastDevice == InputDevice.Gamepad;
        byte? digit = ListWindowRoutine.DigitRowKey(input);   // the digits' row 7 / 1 / 9 / 3 as the keypad's (s60)
        bool amiga = AmigaView.On;   // keypad 8 / 2 on the Amiga (hunk 13 +0x2EBA), 7 / 1 on DOS
        // The Amiga compares the characters '8' / '2', so the top row's digits move too.
        char? amigaDigit = amiga && keys && input.NewInput is (InputDevice.Keyboard, "D8" or "D2") && !input.NewShiftHeld
            ? input.NewInput.Value.Name[1] : null;
        if (n > 0 && (input.Pressed(GameAction.MenuUp) || (keys && input.Pressed(amiga ? GameAction.Forward : GameAction.StepUpLeft))
                || (!amiga && digit == ListWindowRoutine.HomeCode) || amigaDigit == '8'))
            _selected = ListWindowSteps.Step(_selected, _listTop, rows, n, down: false);
        if (n > 0 && (input.Pressed(GameAction.MenuDown) || (keys && input.Pressed(amiga ? GameAction.TurnAround : GameAction.StepDownLeft))
                || (!amiga && digit == ListWindowRoutine.EndCode) || amigaDigit == '2'))
            _selected = ListWindowSteps.Step(_selected, _listTop, rows, n, down: true);
        if (words.Count > 0 && input.Pressed(GameAction.MenuLeft))
            _listWord = (ListWord(c) + words.Count - 1) % words.Count;
        if (words.Count > 0 && input.Pressed(GameAction.MenuRight))
            _listWord = (ListWord(c) + 1) % words.Count;
        bool? page = _listPageClick;
        _listPageClick = null;
        if (input.Pressed(GameAction.StepDownRight) || (pad && input.Pressed(GameAction.NextMember)) || digit == ListWindowRoutine.PgDnCode)
            page = true;
        if (input.Pressed(GameAction.StepUpRight) || (pad && input.Pressed(GameAction.PreviousMember)) || digit == ListWindowRoutine.PgUpCode)
            page = false;
        if (input.NewInput is (InputDevice.Keyboard, { Length: 1 } key))
            for (int i = 0; i < words.Count; i++)
                if (words[i].Word.Length > 0 && char.ToUpperInvariant(words[i].Word[0]) == char.ToUpperInvariant(key[0]))
                {
                    _listWord = i; // the hotkey lights its entry (0x2CF48)
                    page = words[i].Down;
                }
        if (page is { } down && words.Any(w => w.Down == down))
        {
            PageList(c, down);
            return null;
        }
        if (n > 0 && (input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel)))
            return new Reply(_selected);
        return null;
    }

    /// <summary>The party-list member under a cell (rows 4–11, columns 17–38).</summary>
    private int? RosterAt(int col, int row)
    {
        int n = _game.Memory.Party?.Members.Count ?? 0;
        int i = row - 4;
        return col is >= 17 and <= 38 && i >= 0 && i < Math.Min(n, 8) ? i : null;
    }

    /// <summary>First column of a horizontal menu's items: after the menu prompt and a space.</summary>
    private static int MenuStart(ChoiceRequest c) => c.MenuPrompt is { Length: > 0 } p ? p.Length + (c.PromptAsIs ? 0 : 1) : 0;

    private int? ItemAt(ChoiceRequest c, int col, int row)
    {
        if (!c.Vertical)
            return row != MenuRow ? null : c.Columns is { } cols
                ? Enumerable.Range(0, Math.Min(cols.Count, c.Items.Count)).Cast<int?>()
                    .FirstOrDefault(i => col - MenuStart(c) >= cols[i!.Value] && col - MenuStart(c) < cols[i.Value] + c.Items[i.Value].Length)
                : WordAt(c.Items, col - MenuStart(c));
        int top = ListTop(c);
        var (first, rows) = ListWindow(c);
        int i = top + row - first;
        return row >= first && row < first + rows && i < c.Items.Count && col >= 1 ? i : null;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Text entry: typing on the keyboard, or a character grid for pad and mouse
    // ---------------------------------------------------------------------------------------------------------------

    private const string Digits = "0123456789";
    private const int GridCols = CharGrid.Columns;

    /// <summary>
    /// The grid's heading row: the text window's first (the grid over the text window), or for an area script's input
    /// with the Amiga QoL option (<see cref="GridOffText"/>) <see cref="OffTextRow"/>, over the view and the party
    /// list, so the script's text stays shown.
    /// </summary>
    private static int GridTop(TextRequest t) => GridOffText(t) ? OffTextRow : TextRow;

    /// <summary>The heading row of the grid placed off the text window (rows 2–7: the view and the party list).</summary>
    internal const int OffTextRow = 2;

    /// <summary>The columns the off-text grid's panel blanks (0–32: up to the party list's AC column).</summary>
    private const int OffTextColumns = 33;

    /// <summary>The QoL placement applies: an area script's input (<see cref="TextRequest.ScriptInput"/>) under the
    /// Amiga pages with <see cref="AmigaView.GridOffText"/> on.</summary>
    private static bool GridOffText(TextRequest t) => t.ScriptInput && AmigaView.On && AmigaView.GridOffText;

    private static int GridFirstRow(TextRequest t) => GridTop(t) + 1;

    private static string Charset(TextRequest t) => t.Numeric ? Digits : CharGrid.Letters;

    /// <summary>Grid cells (<see cref="CharGrid"/>'s layout): the characters, then DEL and OK.</summary>
    private static (int Col, int Row, string Label) Cell(TextRequest t, int k) => CharGrid.Cell(Charset(t), GridFirstRow(t), k);

    private static int CellCount(TextRequest t) => CharGrid.CellCount(Charset(t));

    private static int? CellAt(TextRequest t, int col, int row) => CharGrid.CellAt(Charset(t), GridFirstRow(t), col, row);

    private void Backspace()
    {
        if (_money is not null)
        {
            _money.Backspace();
            _typed = _money.Typed;
        }
        else if (_typed.Length > 0)
            _typed = _typed[..^1];
    }

    private void Type(TextRequest t, char ch)
    {
        if (t.Maximum is { } max)
        {
            // The money input 0x24F1D (Take's amount): digits only; a number above the maximum becomes it at once.
            _money ??= new GoldBox.Core.Game.MoneyInput(max, t.MaxLength);
            _money.Key(ch);
            _typed = _money.Typed;
            return;
        }
        if (_typed.Length < t.MaxLength && t.Takes(ch))
            _typed += ch;
        else
            TextRequest.Refused?.Invoke();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Update
    // ---------------------------------------------------------------------------------------------------------------

    public void Update(ActionInput input)
    {
        _keys = input;
        // The pad's Controls button held: the quick menu, when something in it opens here (else the release stays a tap).
        if (input.ControlsHeld && QuickMenuEntries() is var quick && QuickMenuScreen.Any(quick) && input.TakeControlsHold())
        {
            _host.Push(new QuickMenuScreen(_game.Art.Font, _host, quick));
            return;
        }
        if (input.Pressed(GameAction.Controls) && !(_runner.Pending is ChoiceRequest pc && ShiftedMenuKey(pc, input) is not null))
        {
            _host.Push(new ControlsScreen(_game.Art.Font, _host, _art, _player.ProgramWordSetting, Sound)
            {
                Options = OptionGroups is { Count: > 0 } groups ? () => new OptionsScreen(_game.Art.Font, _host, groups) : null,
                // phase 6 (docs/party-tools.md): the GBC party tools, out of fights, when one is on
                PartyTools = !_combat.Active && PartyTools?.Invoke(_host) is { } tools ? () => tools : null,
                SaveGame = !_combat.Active && _player.CanSave && !_runner.Busy ? RunSaveAnywhere : null,
                Journal = Journal,
                MainMenu = MainMenu,
            });
            return;
        }
        // Curse's hall menu runs on the overlay (PartyPages), which answered its Begin: the fault is taken here.
        if (!_runner.Busy && _runner.Fault is HallBeginLoadedException hallBegin && !ReferenceEquals(hallBegin, _hallBegun))
        {
            Report(hallBegin);
            return;
        }
        PartyWatch?.Invoke(_game.Memory.Party, _combat.Active); // phase 6: the item cheats (all off: nothing)
        if (Info?.Open(input) == true)
            return;
        if (_combat.Active)
        {
            _combat.Update(input);
            if (!_runner.Busy)
                AfterCommand();
            return;
        }
        Sync();
        var shown = ShownPicture;
        _anim.Show(shown);
        if (_player.PictureRecolour?.TakeHandoff() is { } handoff) // $4CFF's menu wait ended: one index for both ways
            _anim.Resume(handoff.Shown, handoff.Next);
        for (int steps = _player.TakePictureFrameSteps(); steps > 0; steps--) // Curse's CALL $6803
            _anim.CallStep(shown is null ? 0 : ShownDelays(shown).Count);
        bool everyPass = _runner.Pending is ChoiceRequest { EveryPass: true } or HallMenuRequest { EveryPass: true }
            or KeyRequest { EveryPass: true };
        if ((everyPass || _runner.Pending is ChoiceRequest { Animates: true }) && shown is not null)
        {
            var delays = ShownDelays(shown);
            if (everyPass) // $4AFF ≠ 0: a frame on every pass (0x2CDD6), one Client update each (ScriptRunner.EveryPass)
                delays = new uint[delays.Count];
            _anim.Tick(_clock.Elapsed, delays, _runner.AnimationSpeed);
            _player.PictureUndrawn = false; // the menu draws the frames (a camp picture loaded by START 0x3379 case 2 too)
        }
        if (_left)
            return;
        // Curse's hall in a running game (PROGRAM 0, the end game's tpov_00a7:01cc) is the start menu's own screen.
        if (PartyPages is { } pages && (PartyMenuScreen.IsPage(_runner.Pending) || _runner.Pending is PartyMenuRequest))
        {
            _host.Push(pages());
            return;
        }
        // Keys pressed during a pause wait for the next key read (ActionInput.ReadingKeys); a party page reads them there.
        input.ReadingKeys(_runner.Pending is not DelayRequest { ReportInput: false },
            _runner.Pending is not (KeyRequest { AsMenu: false } or TextRequest));
        if (_runner.Pending is { } request)
        {
            var reply = Answer(request, input);
            FollowHighlight(request, reply, input.Pressed(GameAction.Cancel));
            if (reply is { } answer)
            {
                if (answer.Value is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember)
                    _memberPicked = true; // the pick (0x23819) redraws the list with the new current member
                _bottomLineDrawn = null;
                _runner.Answer(answer.Value);
                if (_runner.Fault is { } e)
                    Report(e);
                if (!_runner.Busy)
                    AfterCommand();
            }
            return;
        }
        if (!_runner.Busy && _game.Loop.Ended && _game.Loop.VmSteps && !_left)
        {
            AfterCommand(); // Curse: DS:4FE0 already set by the entry (no command ran to see it)
            return;
        }
        if (PassDue)
        {
            RunPass(); // Curse outside game mode 4: the command read returns at once (AreaLoop.ReadsNoKey)
            return;
        }
        if (!_promptSeen && !_runner.Busy && !_game.Loop.Ended && !_game.Loop.Defeated && _player.Halted is null)
        {
            _promptSeen = true; // QoL AUTOSAVE: once per command prompt (docs/saves-qol.md)
            _player.CommandPrompt(_game);
        }
        GameAction? lit = LitCommand(input);
        if ((input.Pressed(GameAction.SaveAnywhere) || lit == GameAction.SaveAnywhere) && _player.CanSave)
        {
            RunSaveAnywhere();
            return;
        }

        if (input.Pressed(GameAction.Automap) && AtCommandPrompt && Automap?.Invoke() is { } automap)
        {
            _host.Push(automap); // QoL automap (lane B): off, the key does nothing, as the original's command line
            return;
        }
        if (input.Pressed(GameAction.Journal) && AtCommandPrompt && Journal?.Invoke() is { } journal)
        {
            _host.Push(journal);
            return;
        }
        if (OverlandUi.Commands(_game))
        {
            // The overland's arrows set the direction and travel (0x17390); its line has no A.
            if (input.Pressed(GameAction.Search)) Run(AreaCommand.Search);
            else if (input.Pressed(GameAction.Look)) Run(AreaCommand.Look);
            else if (input.Pressed(GameAction.Encamp)) Run(AreaCommand.Encamp);
            else if (input.Pressed(GameAction.View)) RunMenu(AreaCommand.View);
            else if (input.Pressed(GameAction.Cast)) RunMenu(AreaCommand.Cast);
            else if (OverlandUi.Travel(input) is { } travel) Run(travel);
            else PickMember(input);
            return;
        }
        if (input.Pressed(GameAction.AreaMap) || lit == GameAction.AreaMap) Run(AreaCommand.AreaMap);
        else if (input.Pressed(GameAction.Search) || lit == GameAction.Search) Run(AreaCommand.Search);
        else if (input.Pressed(GameAction.Look) || lit == GameAction.Look) Run(AreaCommand.Look);
        else if (input.Pressed(GameAction.Encamp) || lit == GameAction.Encamp) Run(AreaCommand.Encamp);
        else if (input.Pressed(GameAction.View) || lit == GameAction.View) RunMenu(AreaCommand.View);
        else if (input.Pressed(GameAction.Cast) || lit == GameAction.Cast) RunMenu(AreaCommand.Cast);
        else if (MoveLitWord(input)) { }
        else if (input.Pressed(GameAction.TurnLeft)) Run(AreaCommand.TurnLeft);
        else if (input.Pressed(GameAction.TurnRight)) Run(AreaCommand.TurnRight);
        else if (input.Pressed(GameAction.TurnAround)) Run(AreaCommand.TurnAround);
        else if (input.Pressed(GameAction.Forward)) Run(AreaCommand.Forward);
        else PickMember(input);
    }

    /// <summary>
    /// Return on the 3D command line. Curse's menu routine <c>tpov_0104:03d8</c> answers Return with the lit word's
    /// hotkey (the letter of entry DS:72AE; the command read <c>tpov_0099:08df</c> passes colours 15 / 10, so Return
    /// counts), and the command read runs it as the typed letter (DOSBox-X s121: Return on AREA shows the map, a
    /// second one the view; after '.' '.' it opens View). PoR's routine 0x2CC8C answers 0x0D itself there, which its
    /// command read 0x17254 matches with no word: nothing runs (read s121). The pad's Confirm goes the same way.
    /// SotSB's command read <c>tpov_00d6:08c3</c> calls the same menu routine <c>tpov_016b:03c9</c> with colours 15 / 10:
    /// Return runs the lit word as Curse's (DOSBox-X s157, save A at 3,3: Return on AREA shows the map, a second the view).
    /// </summary>
    private GameAction? LitCommand(ActionInput input)
    {
        if (!input.Pressed(GameAction.Confirm) || !AtCommandPrompt || _runner.Busy
            || !(CotabPictures.Applies(_game.Memory) || SotsbPictures.Applies(_game.Memory)) || OverlandUi.Commands(_game))
            return null;
        string[] words = Commands;
        return words.Length == 0 ? null : CommandAction(words[_highlight.Start(words.Length)]);
    }

    /// <summary>
    /// ',' / '.' on the command line: the menu routine (PoR 0x2CE93 / 0x2CEB7, Curse <c>tpov_0104:03d8</c>) moves the
    /// lit word and the shared cell, wrapping, and reads the next key; no command runs (DOSBox-X s121 on Curse; PoR
    /// read only).
    /// </summary>
    private bool MoveLitWord(ActionInput input)
    {
        if (input.NewInput is not (InputDevice.Keyboard, "OemComma" or "OemPeriod") || !AtCommandPrompt || _runner.Busy)
            return false;
        int n = Commands.Length;
        if (n == 0)
            return false;
        int at = _highlight.Start(n);
        _highlight.Index = input.NewInput is (InputDevice.Keyboard, "OemComma") ? (at + n - 1) % n : (at + 1) % n;
        return true;
    }

    /// <summary>
    /// Home / End on the command line (0x173BF): the member pick 0x23819, the party list and the position line drawn
    /// again (0x173D0, 0x173D9); no command runs. Also on the overland's line (the same routine). The commands go
    /// first: the pad's shoulders are Look / Encamp here (its triggers pick the member).
    /// </summary>
    private void PickMember(ActionInput input)
    {
        if (_game.Memory.Party is not { } party)
            return;
        bool sotsb = SotsbPictures.Applies(_game.Memory);
        if (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.NextMember))
            GoldBox.Core.Game.PartyMenu.Select(party, input.Pressed(GameAction.NextMember) ? 1 : -1);
        else if (sotsb && input.UsesAmigaKeys)
        {
            // The Amiga SotSB command line h0:2ea50 (s163, docs/re/sotsb-g9-gate.md "Result" 1): a flagged key goes to
            // its switch h0:2ed6e, where 0x82 / 0x84 / 0x86 / 0x88 turn and step and every other code reaches the pick
            // h0:24b6a (h0:2ed50), which moves only on 0x85 (keypad 1: the next) and 0x87 (keypad 7: the previous); a
            // plain key no command takes reaches it too (h0:2ebcc) and moves nothing. So no key gives the head here.
            if (AmigaSotsbCommandPick(input) is not { } code)
                return;
            GoldBox.Core.Game.PartySelection.SelectSotsbAmiga(party, code);
        }
        else if (input.UsesAmigaKeys && CotabPictures.Applies(_game.Memory))
        {
            if (CotabAmigaCommandPick(input) is not { } code)
                return;
            GoldBox.Core.Game.PartySelection.Select(party, code);
        }
        else if (ExtendedMemberAnswer(input, sotsb) is { } a)
            // 0x17254 / 0x173C3 pass any other extended key to 0x23819 too (user s50: the keys the Client leaves free)
            GoldBox.Core.Game.PartySelection.Select(party, a switch
            {
                ChoiceRequest.PreviousMember => GoldBox.Core.Game.PartySelection.Home,
                ChoiceRequest.NextMember => GoldBox.Core.Game.PartySelection.End,
                _ => (byte)0,
            });
        else
            return;
        PositionLineDrawn();
    }

    /// <summary>
    /// The s50 rule (user; shop-format.md "Party selection"): a keyboard key the Client gives no meaning to here (no
    /// menu or member action pressed with it) that the program passes to 0x23819 as an extended key
    /// (<see cref="DosKeys.MemberPick"/>): <see cref="ChoiceRequest.PreviousMember"/> / <see cref="ChoiceRequest.NextMember"/>
    /// for Home's / End's codes (keypad 7 / 1), else <see cref="ChoiceRequest.FirstMember"/>. Null otherwise. SotSB
    /// (<paramref name="sotsb"/>, <c>tpov_0100:39ae</c>): the program's member codes are Up / Down's, which the Client
    /// keeps (the arrows, or a menu's <see cref="ChoiceRequest.UpAnswer"/>), so every code here is the head.
    /// </summary>
    private static int? ExtendedMemberAnswer(ActionInput input, bool sotsb = false, bool cotab = false, bool cotabOverland = false)
    {
        if (input.NewInput is not (InputDevice.Keyboard, var name))
            return null;
        if (cotab && input.UsesAmigaKeys)
            return cotabOverland ? null : CotabAmigaMemberAnswer(input, name);
        if (DosKeys.MemberPick(name) is not { } code)
            return null;
        // The Amiga's menu routine (hunk 19 +0x4DD6 → +0x57D0, read s131) flags only the digits 1-9 (either row, and the
        // keys its table turns into them) for the party selection; the Amiga has no PgUp / PgDn / Ins, F1-F5 give 0xFF
        // and F6-F10's codes are no hotkeys, so they do nothing (FS-UAE s131: F5 left the member as it was).
        if (input.UsesAmigaKeys && !DosKeys.IsDigitKey(name))
            return null;
        foreach (var a in ClientMeaning)
            if (input.Pressed(a))
                return null;
        if (sotsb)
            return ChoiceRequest.FirstMember;
        return code switch
        {
            GoldBox.Core.Game.PartySelection.Home => ChoiceRequest.PreviousMember,
            GoldBox.Core.Game.PartySelection.End => ChoiceRequest.NextMember,
            _ => ChoiceRequest.FirstMember,
        };
    }

    /// <summary>
    /// Curse's Amiga member keys (read s163, docs/re/cotab-amiga-art.md section 7): the program's keymap gives only the keypad
    /// flagged codes (0xB0–0xB9, which the key reader <c>h0:3e178</c> turns into the directions 0x100–0x109), the key
    /// filter <c>h0:2819c</c> takes 0x101–0x108, Escape, backtick and the control codes, and the menu routine flags every
    /// code above 0x7F or below 0x20 (Escape and backtick as 0); the pick <c>h0:237a2</c> takes 0x87 (keypad 7) as the
    /// previous member, 0x85 (keypad 1) as the next and any other as the head. So keypad 3 / 9, Tab, Backspace and
    /// backtick give the head, keypad 5 / 0 nothing, the digits' row no member (a plain digit). Keys with a Client
    /// meaning keep it (the s50 rule: the arrows, keypad 8 / 2 / 4 / 6 (Forward and the turns), Return, Escape). Ctrl
    /// with a letter (codes 1–0x1A, through the filter, flagged) gives the head too (cotab-amiga-art.md section 7,
    /// s173), unless the Client binds that chord.
    /// </summary>
    private static int? CotabAmigaMemberAnswer(ActionInput input, string name)
    {
        int? answer = name switch
        {
            "NumPad7" => ChoiceRequest.PreviousMember,
            "NumPad1" => ChoiceRequest.NextMember,
            "NumPad2" or "NumPad3" or "NumPad4" or "NumPad6" or "NumPad8" or "NumPad9" or "Tab" or "Back" or "OemTilde"
                => ChoiceRequest.FirstMember,
            _ when CtrlLetter(name) => ChoiceRequest.FirstMember,
            _ => null,
        };
        if (answer is null)
            return null;
        foreach (var a in ClientMeaning)
            if (input.Pressed(a))
                return null;
        return answer;
    }

    /// <summary>
    /// Curse's Amiga shop (<c>h0:2ea60</c>), temple (<c>h0:37004</c>), loot (<c>h0:2d8d2</c>), its "Take:" (<c>h0:2d7fc</c>),
    /// Appraise (<c>h0:2ad94</c>) and the Select / Exit member pick (<c>h0:1be70</c>, through <c>h0:29090</c>) menus (read s164, docs/re/cotab-amiga-art.md section 7.3): their loops switch on the menu
    /// routine's byte without the flag, and a flagged key's byte is 0x80 + its low bits (<c>h0:289c8</c>), so no
    /// extended key answers as a letter (DOS's s51 / s53 rules are off) and plain G / O are no gadget (nothing); only
    /// 0x85 (keypad 1: the next member) and 0x87 (keypad 7: the previous) reach the pick <c>h0:237a2</c> (not in
    /// Appraise, whose loop has no pick), every other flagged code does nothing (no head, unlike the helper's
    /// <see cref="CotabAmigaMemberAnswer"/>), and backtick, which the routine turns into 0 as Escape, leaves where the
    /// loop takes 0 (<see cref="ChoiceRequest.ZeroLeaves"/>), and E in WHO's pick answers Select
    /// (<see cref="ChoiceRequest.EndsOnE"/>). Keys with a Client meaning keep it (the s50 rule).
    /// Null for a key that is not one of these (it then does what a plain key does).
    /// </summary>
    private static int? CotabAmigaVenueAnswer(ChoiceRequest c, ActionInput input)
    {
        if (input.NewInput is not (InputDevice.Keyboard, var name))
            return null;
        int? answer = name switch
        {
            "NumPad7" when c.PartySelect => ChoiceRequest.PreviousMember,
            "NumPad1" when c.PartySelect => ChoiceRequest.NextMember,
            "OemTilde" when c.ZeroLeaves => c.CancelIndex,
            _ => null,
        };
        // WHO's pick h0:1be70 with b = 0: E ends with the member kept (s165). A letter in a menu is its key there, so
        // E's Client binding (Encamp) does not stop it.
        if (name == "E" && c.EndsOnE)
            return 0;
        if (answer is null)
            return null;
        foreach (var a in ClientMeaning)
            if (input.Pressed(a))
                return null;
        return answer;
    }

    /// <summary>
    /// The Amiga SotSB pick's keys (s162, docs/re/sotsb-g9-gate.md "Result" 1): the key reader <c>h0:42992</c> gives the
    /// cursor keys CSI A / B (Shift: CSI T / S) the codes 0x108 / 0x104, and the keypad, whose keys the program's keymap
    /// sets to 0xB0–0xB9 (<c>h0:42bde</c>, raw 0x0F 0x1D 0x1E 0x1F 0x2D 0x2E 0x2F 0x3D 0x3E 0x3F), the eight directions
    /// 0x101–0x108 (8 → 0x108, 7 → 0x107, 2 → 0x104, 1 → 0x105); the menu routine <c>h0:29e38</c> hands them on as
    /// 0x80 + the low bits with the flag, and the pick <c>h0:24b6a</c> takes 0x87 / 0x88 as the previous member and
    /// 0x84 / 0x85 as the next. Up / Down are the menu's <see cref="ChoiceRequest.UpAnswer"/> / <see cref="ChoiceRequest.DownAnswer"/>;
    /// here the keypad's 7 / 8 and 1 / 2. Null for any other key (the digits' row answers the menu, as the program's).
    /// </summary>
    private static int? AmigaSotsbMemberAnswer(ActionInput input) => input.NewInput switch
    {
        (InputDevice.Keyboard, "NumPad7" or "NumPad8") => ChoiceRequest.PreviousMember,
        (InputDevice.Keyboard, "NumPad1" or "NumPad2") => ChoiceRequest.NextMember,
        _ => null,
    };

    /// <summary>
    /// The Amiga SotSB command line's member keys (h0:2ea50, s163): keypad 7 (0x107 → 0x87, the previous member) and
    /// keypad 1 (0x105 → 0x85, the next). Up / Down and keypad 8 / 2 (0x88 / 0x84) step and turn there, so unlike the
    /// menus (<see cref="AmigaSotsbMemberAnswer"/>) they pick nothing. Null for any other key.
    /// </summary>
    private static byte? AmigaSotsbCommandPick(ActionInput input) => input.NewInput switch
    {
        (InputDevice.Keyboard, "NumPad7") => GoldBox.Core.Game.PartySelection.AmigaPrevKeypad,
        (InputDevice.Keyboard, "NumPad1") => GoldBox.Core.Game.PartySelection.AmigaNextKeypad,
        _ => null,
    };

    /// <summary>Ctrl with a letter alone (the Amiga keymap's control codes 1–0x1A).</summary>
    internal static bool CtrlLetter(string name) =>
        name.Length == 6 && name.StartsWith("Ctrl+", StringComparison.Ordinal) && name[5] is >= 'A' and <= 'Z';

    /// <summary>
    /// Curse's Amiga 3D command line (h0:2bcc4, read s164, docs/re/cotab-amiga-art.md section 7.2): the menu routine h0:291fe
    /// registers the key filter h0:2819c (0x101–0x108, Escape, backtick, 1–0x1A) and flags them; the switch h0:2bf4e
    /// turns 0x82 / 0x84 / 0x86 / 0x88 (keypad 6 / 2 / 4 / 8, the arrows) and steps, and every other flagged code goes to
    /// the pick h0:237a2 (h0:2bf30; DOS's shape: 0x87 the previous, 0x85 the next, any other the head). So keypad 7 /
    /// 1 previous / next, keypad 3 / 9, Tab, Backspace and backtick the head; keypad 5 / 0 and the digits' row nothing.
    /// Keypad 8 / 2 / 4 / 6 never pick here, even rebound. Keys with a Client meaning keep it (the s50 rule: Escape,
    /// Return, the bound keys); Ctrl with a letter (codes 1–0x1A) the head too (s173). Null for any other key.
    /// </summary>
    private static byte? CotabAmigaCommandPick(ActionInput input)
    {
        if (input.NewInput is not (InputDevice.Keyboard, var name))
            return null;
        byte? code = name switch
        {
            "NumPad7" => GoldBox.Core.Game.PartySelection.Home,
            "NumPad1" => GoldBox.Core.Game.PartySelection.End,
            "NumPad3" or "NumPad9" or "Tab" or "Back" or "OemTilde" => 0,
            _ when CtrlLetter(name) => 0,
            _ => null,
        };
        if (code is null)
            return null;
        foreach (var a in ClientMeaning)
            if (input.Pressed(a))
                return null;
        return code;
    }

    /// <summary>
    /// Curse's Amiga Order in Place mode (<see cref="ChoiceRequest.CotabAmigaPlaceKeys"/>, h0:10b0): keypad 7 (0x87,
    /// h0:f2e) moves the member up, keypad 1 (0x85, h0:fb2) down; no other key moves it. Null otherwise.
    /// </summary>
    private static int? CotabAmigaPlaceAnswer(ActionInput input) => input.NewInput switch
    {
        (InputDevice.Keyboard, "NumPad7") => ChoiceRequest.PreviousMember,
        (InputDevice.Keyboard, "NumPad1") => ChoiceRequest.NextMember,
        _ => null,
    };

    /// <summary>
    /// The menu's own answer for this frame's extended key (<see cref="ChoiceRequest.ExtendedKeys"/>: the loot menu's
    /// s51 rule, the Take:, shop, temple and Appraise menus' s53 rule), or null. The menus run with the keypad flag, so
    /// a digit gives its cursor-pad code (<see cref="DosKeys.KeypadMenuScan"/>). A key with a Client meaning keeps it
    /// (as the s50 rule), unless Shift made it another key for the program than the bound one
    /// (<see cref="ShiftedMenuKey"/>); the member actions (Home / End) count only on a menu that picks members.
    /// </summary>
    private static int? MenuExtendedAnswer(ChoiceRequest c, ActionInput input)
    {
        if (c.ExtendedKeys is not { } keys || input.NewInput is not (InputDevice.Keyboard, var name)
            || DosKeys.KeypadMenuScan(name, input.NewShiftHeld) is not { } scan || keys(scan) is not { } answer)
            return null;
        if (ShiftedMenuKey(c, input) is not null)
            return answer;
        foreach (var a in ClientMeaning)
            if (input.Pressed(a) && (c.PartySelect || a is not (GameAction.PreviousMember or GameAction.NextMember)))
                return null;
        return answer;
    }

    /// <summary>The menu's answer for a Shift-F-key (Shift-F1..F10: codes of their own in the BIOS, so not the Client's
    /// binding of the bare F-key, e.g. F1 for the controls), or null.</summary>
    private static int? ShiftedMenuKey(ChoiceRequest c, ActionInput input)
    {
        if (c.ExtendedKeys is not { } keys || !input.NewShiftHeld || input.NewInput is not (InputDevice.Keyboard, var name)
            || DosKeys.ExtendedScan(name, true) is not { } scan || scan == DosKeys.ExtendedScan(name, false))
            return null;
        return keys(scan);
    }

    /// <summary>The actions that keep a key's Client meaning over the s50 member rule (menus, the command line).</summary>
    private static readonly GameAction[] ClientMeaning =
    [
        GameAction.MenuUp, GameAction.MenuDown, GameAction.MenuLeft, GameAction.MenuRight, GameAction.Confirm,
        GameAction.Cancel, GameAction.PreviousMember, GameAction.NextMember, GameAction.Forward, GameAction.TurnLeft,
        GameAction.TurnRight, GameAction.TurnAround, GameAction.AreaMap, GameAction.Controls, GameAction.Search,
        GameAction.Look, GameAction.Encamp, GameAction.View, GameAction.Cast,
    ];

    /// <summary>
    /// A new request on screen starts with nothing typed and its first item selected, except the menus that share the
    /// program's highlight cell (DS:6B2B, <see cref="MenuHighlight"/>): a bottom-line menu (the menu routine 0x2CC8C)
    /// opens on the cell, a yes/no first sets it to No (<see cref="ChoiceRequest.Selected"/>, 0x2D9A0); a vertical list
    /// (VMENU and the other item lists 0x2D669, WHO's one-entry "Select" menu) sets it to the first entry; a full-screen
    /// list page is an item list whose menu starts where the page asks, and the View page (0x21AED,
    /// <see cref="ListRequest.SharedHighlight"/>) opens on the cell.
    /// </summary>
    private void Sync()
    {
        var request = _runner.Pending;
        if (ReferenceEquals(request, _shown))
            return;
        _shown = request;
        // Row 24 is drawn again by a menu (0x2CC8C fills the row), a message, a prompt or the command line once the run
        // ends: PROTECT's glyphs there are gone (P, s30).
        if (request is ChoiceRequest or KeyRequest or TextRequest or DelayRequest { BottomLine: not null })
        {
            _player.BottomRowDrawn();
            if (request is not KeyRequest { PagePrompt: true })
                _player.ForgetPagePrompt(); // the page prompt left on row 24 is drawn over
        }
        _selected = 0;
        _typed = "";
        _money = null;
        _hasClickAnswer = false;
        if (request is ChoiceRequest { Animates: true })
            _anim.MenuOpened(_clock.Elapsed);
        switch (request)
        {
            case ChoiceRequest { Vertical: false } h:
                if (h.Selected != 0 || h.SelectedAlways)
                    _highlight.Index = h.Selected;
                _selected = _highlight.Start(h.Items.Count);
                break;
            case ChoiceRequest v:
                _highlight.ItemList();
                _selected = Math.Clamp(v.Selected, 0, Math.Max(0, v.Items.Count - 1));
                // 0x2D766 with VMENU's position 0 (0x1D51): the global top to 0 (an empty list leaves it).
                _listTop = v.ListRow is not null && v.Items.Count > 0 ? _highlight.ListEntered(0, v.Items.Count) : 0;
                (_listWord, _listPageClick) = (0, null);
                break;
            case KeyRequest { AsMenu: true } km:
                _highlight.Start(km.MenuEntries);
                break;
            case ListRequest l:
                _list.Sync(l);
                if (l.SharedHighlight || l.ActionFromCell)
                    _list.SetAction(l, _highlight.Start(l.Actions.Count));
                else
                    _highlight.Index = _list.SelectedAction; // _list.Sync entered the list routine's global top (ListPage.Shared)
                break;
        }

        if (request is DelayRequest d)
        {
            // A chained pause starts where the last one ended, unless that was longer ago than the pause itself.
            var start = _clock.Elapsed;
            if (d.Chained && _delayEnd <= start && start - _delayEnd < d.Duration)
                start = _delayEnd;
            _delayEnd = start + d.Duration;
        }
    }

    /// <summary><paramref name="KeepsCell"/>: the answer leaves the shared cell on the lit word (SotSB's menu
    /// <c>tpov_016b:03c9</c> moves DS:8A61 only for a letter, Left / Right and the mouse: an extended key the caller
    /// acts on, as the shop's Shift-F1 Take, returns with the cell where it was; G9 s162).</summary>
    private readonly record struct Reply(object? Value, bool KeepsCell = false);

    /// <summary>
    /// The shared cell follows a menu's highlight while it is up (',' / '.' move the cell itself in 0x2CC8C) and takes
    /// the chosen entry (a hotkey moves it there, 0x2CF48); Escape leaves it, and so does SotSB's extended key.
    /// </summary>
    private void FollowHighlight(PlayerRequest request, Reply? reply, bool cancelled)
    {
        switch (request)
        {
            case ChoiceRequest { ListRow: not null } list:
                _highlight.Index = ListWord(list); // 0x2D669 leaves the cell where its menu left it
                break;
            case ChoiceRequest { Vertical: false } h:
                _highlight.Index = !cancelled && reply is { KeepsCell: false, Value: int i } && i >= 0 && i < h.Items.Count ? i : _selected;
                break;
            case ListRequest l:
                _highlight.Index = !cancelled && l.Paging is null && reply is { Value: ListAnswer { Action: var a } } && a >= 0 && a < l.Actions.Count
                    ? a
                    : _list.SelectedAction;
                break;
        }
    }

    /// <summary>The answer to the request this frame, or null while the player has not answered.</summary>
    private Reply? Answer(PlayerRequest request, ActionInput input)
    {
        if (_hasClickAnswer)
        {
            _hasClickAnswer = false;
            return new Reply(_clickAnswer);
        }
        switch (request)
        {
            case KeyRequest:
                return input.NewInput is not null || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel)
                    ? new Reply(null)
                    : null;

            case HallMenuRequest hm:
                if (_hall.Answer(hm, input) is not { } ha)
                    return null;
                // The hall's menu runs through the shared menu routine: its hotkey sets the cell (DOSBox-X s22: after
                // Begin the area menu opens on its first word, the cell being past its last).
                if (ha is char hk && HallScreens.EntryOf(hk) is { } he)
                    _highlight.Chosen((int)he);
                return new Reply(ha);

            case ListRequest l:
                return _list.Update(l, input) is { } a ? new Reply(a) : null;

            case DelayRequest { ReportInput: true }:
                if (input.NewInput is not null || input.Clicks.Count > 0 || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel))
                    return new Reply(true);
                return _clock.Elapsed >= _delayEnd ? new Reply(false) : null;

            case DelayRequest { BottomLine: not null } d when d.Duration == TimeSpan.Zero
                && (_player.Hall is null || _player.PageUnder is not null) && !ReferenceEquals(d, _bottomLineDrawn):
                // A draw can be skipped between updates. Keep the line until it has had a frame on screen.
                return null;

            case DelayRequest:
                return _clock.Elapsed >= _delayEnd || input.SkipsPause ? new Reply(null) : null;

            case ChoiceRequest { ListRow: not null } list:
                return ListAnswer(list, input);

            case ChoiceRequest c:
            {
                int n = c.Items.Count;
                if (!c.Vertical && c.LeftAnswer is { } left && input.Pressed(GameAction.MenuLeft))
                    return new Reply(left);
                if (!c.Vertical && c.RightAnswer is { } right && input.Pressed(GameAction.MenuRight))
                    return new Reply(right);
                bool back = input.Pressed(c.Vertical ? GameAction.MenuUp : GameAction.MenuLeft);
                bool fwd = input.Pressed(c.Vertical ? GameAction.MenuDown : GameAction.MenuRight);
                if (back) _selected = (_selected + n - 1) % n;
                if (fwd) _selected = (_selected + 1) % n;
                if (input.Pressed(GameAction.Confirm))
                    return new Reply(c.ConfirmAnswer ?? _selected);
                // The Amiga's menu routine (hunk 19 +0x4DD6, read s131; FS-UAE s131 on a three-word HMENU): space (0x20
                // in its table) answers the lit word; right Alt / right Amiga move it (ActionInput.AmigaMenuKeys). The
                // Amiga shows no lit word (the gadgets' flags stay 0); the Client keeps its own.
                if (!c.Vertical && input.UsesAmigaKeys && input.NewInput is (InputDevice.Keyboard, "Space"))
                    return new Reply(c.ConfirmAnswer ?? _selected);
                if (input.Pressed(GameAction.Cancel) && c.CancelIndex is { } ci)
                    return new Reply(ci);
                if (!c.Vertical && c.UpAnswer is { } up && input.Pressed(GameAction.MenuUp))
                    return new Reply(up);
                if (!c.Vertical && c.DownAnswer is { } down && input.Pressed(GameAction.MenuDown))
                    return new Reply(down);
                // The menus that answer the arrows (Speed 0x193BD, the rest time 0x24535) run with the keypad flag: the
                // digits 8 / 2 / 4 / 6 of either row are Up / Down / Left / Right there (DS:288C; s60).
                // The Amiga SotSB pick takes the keypad's own codes (AmigaSotsbMemberAnswer), not the digits' row, and makes
                // no key the head (h0:24b6a, s162).
                bool amigaSotsbPick = c.SotsbMemberKeys && input.UsesAmigaKeys;
                if (!c.Vertical && amigaSotsbPick && AmigaSotsbMemberAnswer(input) is { } amigaPick)
                    return new Reply(amigaPick);
                if (!c.Vertical && !amigaSotsbPick && DosKeys.KeypadFlagCode(input) is { } pad
                    && (pad switch { 0x48 => c.UpAnswer, 0x50 => c.DownAnswer, 0x4B => c.LeftAnswer, 0x4D => c.RightAnswer, _ => null }) is { } padAnswer)
                    return new Reply(padAnswer);
                if (c.CotabAmigaPlaceKeys && input.UsesAmigaKeys && CotabAmigaPlaceAnswer(input) is { } place)
                    return new Reply(place);
                if (c.PartySelect && input.Pressed(GameAction.PreviousMember))
                    return new Reply(ChoiceRequest.PreviousMember);
                if (c.PartySelect && input.Pressed(GameAction.NextMember))
                    return new Reply(ChoiceRequest.NextMember);
                // Curse's Amiga venue menus (s164, CotabAmigaVenueAnswer): keypad 7 / 1 only, no G / O, no extended letters.
                // They are the menus that pick (shop, temple, loot, "Take:", the Select / Exit pick MemberPick) or have a
                // leaving 0 (Appraise).
                bool cotabAmigaVenue = input.UsesAmigaKeys && c.ExtendedKeys is not null && (c.PartySelect || c.ZeroLeaves)
                    && CotabPictures.Applies(_game.Memory);
                if (!c.Vertical && cotabAmigaVenue && CotabAmigaVenueAnswer(c, input) is { } venueAnswer)
                    return new Reply(venueAnswer);
                if (!cotabAmigaVenue && c.MemberLetters is { Length: 2 } ml && input.NewInput is (InputDevice.Keyboard, { Length: 1 } mk))
                {
                    if (mk[0] == ml[0])
                        return new Reply(ChoiceRequest.PreviousMember);
                    if (mk[0] == ml[1])
                        return new Reply(ChoiceRequest.NextMember);
                }
                // The original's hotkeys: the first letter of an item.
                if (input.NewInput is (InputDevice.Keyboard, { Length: 1 } key))
                    for (int i = 0; i < n; i++)
                        if (c.HotkeyOf(i) == key[0])
                        {
                            if (!c.Vertical)
                                _keptSelected = i; // the hotkey lights its entry (0x2CF48) and the row stays so
                            return new Reply(i);
                        }
                // The Amiga SotSB menus (s163: the temple h0:3ac58, shop h0:317b8, loot h0:306f0, its Take: h0:3059e,
                // the vault h0:3d8aa) switch on the menu routine's key byte, and a flagged key's byte is 0x80 + its low
                // bits (h0:29e38), never a letter: no extended key answers as its letter there (their flagged-H / P
                // branches h0:3ad06 / 3ad38 / 318bc cannot be reached). A member answer stays: their flagged keys go to
                // the pick h0:24b6a.
                bool amigaSotsbMenu = input.UsesAmigaKeys && SotsbPictures.Applies(_game.Memory);
                if (!cotabAmigaVenue && MenuExtendedAnswer(c, input) is { } ea
                    && (!amigaSotsbMenu || ea is ChoiceRequest.PreviousMember or ChoiceRequest.NextMember))
                    return new Reply(ea, KeepsCell: c.SotsbMemberKeys);
                if (c.ExtendedKeysPickFirst && !amigaSotsbPick && ExtendedMemberAnswer(input, c.SotsbMemberKeys, CotabPictures.Applies(_game.Memory), c.CotabOverlandHelper) is { } em)
                    return new Reply(em);
                return null;
            }

            case TextRequest t:
            {
                int cells = CellCount(t);
                if (input.NewInput is (InputDevice.Keyboard, var name))
                {
                    if (name == "Enter")
                        return new Reply(_typed);
                    if (name == "Escape" && t.Maximum is not null)
                        return new Reply(""); // 0x24F1D answers 0 to Escape
                    if (name == "Escape" && !AmigaView.On)
                        return new Reply(_typed); // START 0x7A73: Escape ends the line as Return does (0x7B83, s52)
                    if (name == "Back")
                    {
                        Backspace();
                        return null;
                    }
                    if (CharGrid.KeyChar(name, input, t.KeepsCase) is { } ch)
                    {
                        Type(t, ch);
                        return null;
                    }
                    if (name is "Up" or "Down" or "Left" or "Right" or "Escape")
                    {
                        // fall through to the grid moves below
                    }
                    else
                        return null;
                }
                if (input.Pressed(GameAction.MenuLeft)) _selected = (_selected + cells - 1) % cells;
                if (input.Pressed(GameAction.MenuRight)) _selected = (_selected + 1) % cells;
                if (input.Pressed(GameAction.MenuUp)) _selected = Math.Max(0, _selected - GridCols);
                if (input.Pressed(GameAction.MenuDown)) _selected = Math.Min(cells - 1, _selected + GridCols);
                if (input.Pressed(GameAction.Cancel))
                    Backspace();
                if (input.Pressed(GameAction.Confirm))
                {
                    var cs = Charset(t);
                    if (_selected < cs.Length)
                        Type(t, cs[_selected]);
                    else if (_selected == cs.Length)
                        Backspace();
                    else
                        return new Reply(_typed);
                }
                return null;
            }

            default:
                return new Reply(null);
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Draw
    // ---------------------------------------------------------------------------------------------------------------

    private bool _commandLineDrawn;
    private int _bottomRowClearsSeen;

    /// <summary>
    /// The last menu line drawn on row 24 and its highlighted entry (the chosen one once answered: a hotkey moves the
    /// highlight, 0x2CF48), and whether the last frame showed it. The menu routine leaves its row as it is; text typed
    /// after a pick (START 0x77F8's delays) does not touch row 24, so the line stays until something writes there (D s33:
    /// the camp's Magic menu stays while Memorize types its slot message).
    /// </summary>
    private ChoiceRequest? _keptMenu;
    /// <summary>Row 24's pixels in the last combat or area frame drawn (the party-destroyed and NPC share windows keep them).</summary>
    private byte[]? _combatRow24;
    /// <summary><see cref="CombatView.Row24Writes"/> and <see cref="CombatView.Row24Clears"/> when
    /// <see cref="_combatRow24"/> was last taken from a combat frame.</summary>
    private (int Writes, int Clears)? _combatRow24Seen;
    private int _keptSelected;
    private bool _keptMenuDrawn;

    public void Draw(IndexedFrame f, ActionInput input)
    {
        bool commandLineWasDrawn = _commandLineDrawn;
        _commandLineDrawn = false;
        bool keptMenuWasDrawn = _keptMenuDrawn;
        _keptMenuDrawn = false;
        if (_player.BottomRowClears is var clears && clears != _bottomRowClearsSeen)
        {
            // NEWECL's script load cleared row 24 (0x7814 → 0x2CFCA): the line kept through typing is gone.
            _bottomRowClearsSeen = clears;
            commandLineWasDrawn = keptMenuWasDrawn = false;
        }
        if (_combat.Active)
        {
            _player.ViewBoxBlank = false; // COMBAT's end draws the layout again (0x2635 → START 0x3379)
            _player.ReleaseRosterNames();
            _combat.Draw(f, input);
            // Row 24 as the fight left it: nothing writes the row between the fight's end and the party-destroyed
            // window's key line (0x6AA5 → 0x6B37–0x6BAA; DOSBox-X s39: the vampire's move line under "THE END!").
            _combatRow24 ??= new byte[f.Width * 8];
            Array.Copy(f.Pixels, MenuRow * 8 * f.Width, _combatRow24, 0, Math.Min(_combatRow24.Length, f.Pixels.Length - MenuRow * 8 * f.Width));
            // The pixels stay; the palette goes back (the combat screen swaps EGA colours 0 and 8, CombatScreen.SwapGrey).
            for (int i = 0; i < _combatRow24.Length; i++)
                _combatRow24[i] = _combatRow24[i] switch { 0 => 8, 8 => 0, var v => v };
            _combatRow24Seen = (_player.FightView.Row24Writes, _player.FightView.Row24Clears);
            return;
        }
        // A request the logic thread posted after this frame's Update: take its opening highlight before drawing it (D s39:
        // Drop's yes/no drew one frame with the previous menu's Yes lit before the yes/no routine's No, 0x2D9B9).
        Sync();
        var font = _game.Art.Font;
        var pending = _runner.Pending;
        // A full-screen page (a list, View, the hall, a window) covers the party list; the screen drawn after it draws
        // the list again (START 0x1307; D s38: the camp's View shows the revived name's colour again).
        if (pending is ListRequest page)
        {
            _player.ReleaseRosterNames();
            _list.Draw(f, font, page, input);
            return;
        }
        if (_player.PageUnder is { } under)
        {
            _player.ReleaseRosterNames();
            DrawOverPage(f, font, under, pending, input, keptMenuWasDrawn);
            return;
        }
        if (_player.Hall is { } hall)
        {
            _player.ReleaseRosterNames();
            _hall.Draw(f, font, hall, _game.Memory.Party, pending, _selected, input);
            // The frames a hall menu drew over the page while $4AFF was set, left until the loop draws the page again
            // (HallState.PictureOver; DOSBox-X s43).
            if (hall.PictureOver != HallPicture.None && hall.Page is null && ShownPicture is { } picture
                && _art.Pictures.Draw(f, ViewX, ViewY, picture, PictureFrame, _player.PictureRecolour) && hall.PictureOver == HallPicture.UnderList)
                HallView.DrawListOver(f, font, _game.Memory.Party);
            return;
        }
        if (_player.PartyMenuUnder && PartyMenuPage is { } menuPage && menuPage.Length <= f.Pixels.Length)
        {
            DrawOverPartyMenu(f, font, menuPage, pending, input);
            return;
        }
        f.Clear(0);
        if (_player.Window is { } window)
        {
            _player.ReleaseRosterNames();
            // A full-screen window (START 03F1:02E8 with 1, 1, 38, 22) and the bottom line.
            Chrome.Box(f, 0, 0, 39, 23);
            foreach (var line in window)
                if (line.Glyphs)
                    Chrome.Glyphs(f, font, line.Column, line.Row, Fit(line.Text, 39 - line.Column), line.Colour);
                else
                    Chrome.Text(f, font, line.Column, line.Row, Fit(line.Text, 39 - line.Column), line.Colour);
            // The press-enter menu with $4AFF set draws the loaded frames at cell (3, 3) over the window (KeyRequest.EveryPass).
            if (pending is KeyRequest { EveryPass: true } && ShownPicture is { } overWindow)
                _art.Pictures.Draw(f, ViewX, ViewY, overWindow, _anim.Frame);
            if (pending is KeyRequest wk)
                DrawKeyLine(f, font, wk, input);
            else if (pending is DelayRequest { BottomLine: not null } windowDelay)
                DrawBottomLine(f, font, windowDelay);
            else if (pending is DelayRequest or null && _player.PagePromptStands)
                DrawKeyLine(f, font, StalePagePrompt, input); // the wipe's message typed over the page prompt (FS-UAE s45)
            else if (_player.KeepsCombatRow24 && _combatRow24 is { } row24 && row24.Length == f.Width * 8)
            {
                // The fight's last row 24 (DOSBox-X s39). A message whose pause ended the fight's last step (the
                // teammate-dying line at the round's end, START 0x1693) was cleared after its pause though the last
                // frame drawn still showed it: the row is blank then (DOSBox-X s68, save D's wipe).
                if (_combatRow24Seen is var (seenWrites, seenClears) && _player.FightView.Row24Clears != seenClears
                    && _player.FightView.Row24Writes == seenWrites)
                    Array.Clear(row24);
                Array.Copy(row24, 0, f.Pixels, MenuRow * 8 * f.Width, row24.Length);
            }
            else if (pending is DelayRequest && !_player.WindowAfterFight)
                DrawLine(f, font, Commands, _highlight.Start(Commands.Length), 0); // the DAMAGE wipe's pause: row 24 kept (DOSBox-X s22)
            return;
        }
        if (CotabBigPicture() is { } big)
            DrawBigPictureLayout(f, font, big, pending);
        else
            DrawAreaLayout(f, font, pending, input);

        switch (pending)
        {
            case ChoiceRequest { Vertical: true } v:
                DrawVertical(f, font, v);
                break;
            case TextRequest t:
                if (GridOffText(t))
                    DrawTextWindow(f, font); // the QoL option: the script's text stays, the grid goes above it
                DrawTextEntry(f, font, t);
                break;
            default:
                DrawTextWindow(f, font);
                if (pending is ChoiceRequest { Prompt: { } prompt })
                    Chrome.Text(f, font, 1, TextRow + TextRows - 1, Fit(prompt, 38), Chrome.White);
                if (pending is null && _player.Text.IsEmpty && _player.Notice is null && !PassDue && KeyHints.Shown(input))
                    DrawHelp(f, font, input, OverlandUi.Commands(_game));
                break;
        }
        if (_player.Notice is { } notice)
        {
            Chrome.Clear(f, 1, TextRow, 38);
            Chrome.Text(f, font, 1, TextRow, Fit(notice, 38), Chrome.Yellow);
        }

        if (pending is ChoiceRequest { Vertical: false } h)
        {
            int start = MenuStart(h);
            if (h.MenuPrompt is { Length: > 0 } mp)
                Chrome.MenuPrompt(f, font, 0, MenuRow, mp, h.MenuPromptColour ?? MenuPromptColour);
            DrawLine(f, font, h.Items, _selected, start, h.HotkeyOf, h.Columns, h.ScriptText, Pens(h), h.MenuColours);
            (_keptMenu, _keptSelected, _keptMenuDrawn) = (h, _selected, true);
        }
        else if (pending is DelayRequest { BottomLine: null } or null && _runner.Busy && _player.PagePromptStands)
            // The text after a page prompt is typed with the prompt still on row 24 (its key wait does not blank it).
            DrawKeyLine(f, font, StalePagePrompt, input);
        else if (pending is DelayRequest { BottomLine: null } keptDelay
            && (keptDelay.KeepCommandLine || _player.Camping || _player.Interface == Venue.Loot)
            && keptMenuWasDrawn && _keptMenu is { } kept && !AmigaView.On)
            // typing keeps the row; in the camp a message's pause does too (D s33: the rest-time menu under the revive text),
            // and in the loot menu (D s51: the loot line with Detect lit under the Detect Magic cast's message).
            // The Amiga's menu routine blanks row 24 on every way out (hunk 19 +0x5372, +0x5560, +0x55DE, +0x564A, +0x56A6:
            // columns 0-39 of row 24 through hunk 25 +0x197A; FS-UAE s44: the row blank under the rest's interruption line).
        {
            if (kept.MenuPrompt is { Length: > 0 } kp)
                Chrome.MenuPrompt(f, font, 0, MenuRow, kp, kept.MenuPromptColour ?? MenuPromptColour);
            DrawLine(f, font, kept.Items, _keptSelected, MenuStart(kept), kept.HotkeyOf, kept.Columns, kept.ScriptText, Pens(kept), kept.MenuColours);
            _keptMenuDrawn = true;
        }
        else if (pending is null && PassDue)
        {
            // no command line: the keyless read draws none (PassDue)
        }
        else if (pending is null || pending is DelayRequest { BottomLine: null } delay
            && (_player.Scene is not null || (delay.KeepCommandLine && commandLineWasDrawn)))
        {
            // The end game (PROGRAM 8) does not draw on row 24: the command line stays (DOSBox-X s22).
            DrawLine(f, font, Commands, _highlight.Start(Commands.Length), 0);
            _commandLineDrawn = true;
        }
        else if (pending is TextRequest tr)
        {
            // Under the Amiga every line input is its input requester (hunk 25 +0xEC6: the area script's INPUTSTR at
            // hunk 16 +0x2486 and INPUTNUM through +0x1092 with an empty prompt, the amounts with theirs; s43).
            if (AmigaView.On && Chrome.AmigaGadget is { } gadget)
                gadget.Requester(f, font, AmigaView.Case(tr.Prompt), _typed, tr.MaxLength + 1);
            else
                DrawTypedLine(f, font, tr);
        }
        else if (pending is KeyRequest k)
            DrawKeyLine(f, font, k, input);
        else if (pending is DelayRequest { BottomLine: not null } bottomDelay)
            DrawBottomLine(f, font, bottomDelay);

        if (pending is null && !_runner.Busy && !PassDue)
            _player.BottomRowDrawn(); // the run ended: the command line is on row 24 again
        // PROTECT's glyphs outside the text box and the picture window (frame rows 16 / 23, row 24; P s30): drawn over
        // whatever is there, a glyph cell whole (black behind it), until something draws there again. The Amiga rune
        // font (Best / Amiga) draws its set bits only (JAM1, hunk 25 +0xBFC).
        foreach (var (c, r, g) in _player.ScreenGlyphs)
        {
            if (_art.Runes?.Draw(f, c, r, g) == true)
                continue;
            Chrome.Clear(f, c, r, 1);
            Chrome.Text(f, font, c, r, g.ToString(), Chrome.White);
        }
        // Row 24 as this area screen leaves it, for a window that comes up with nothing drawing the row first. DOS only:
        // the Amiga's menu routine blanks row 24 on its ways out (see the kept-menu case above), and its share window
        // after a COMBAT with no monsters was not seen in FS-UAE, so the Amiga keeps the blank row as before.
        _combatRow24Seen = null;
        if (AmigaView.On)
            _combatRow24 = null;
        else
        {
            _combatRow24 ??= new byte[f.Width * 8];
            Array.Copy(f.Pixels, MenuRow * 8 * f.Width, _combatRow24, 0, Math.Min(_combatRow24.Length, f.Pixels.Length - MenuRow * 8 * f.Width));
        }
    }

    /// <summary>
    /// Curse's big picture on the screen (<see cref="EclMemory.BigPictureShown"/>, cotab-ecl.md section 5b), or null: the
    /// camp and the venues draw their own layouts over it (Curse's redraw <c>tpov_00ed:2a29</c> modes 2 and 6).
    /// </summary>
    private BigPictureDraw? CotabBigPicture() =>
        (CotabPictures.Applies(_game.Memory) || SotsbPictures.Applies(_game.Memory)) && _player.Interface is null && !_player.Camping && _player.Scene is null
            ? _game.Memory.BigPictureShown : null;

    /// <summary>When the horizontal menu the overland marker blinks in came up (<c>tpov_0104:03d8</c>'s start time).</summary>
    private readonly System.Diagnostics.Stopwatch _markerClock = new();
    private PlayerRequest? _markerMenu;

    /// <summary>
    /// Curse's big-picture screen (<c>tpov_0110:087a</c>): the full window with the divider at row 16 (<c>root:1582</c>),
    /// BIGPIC <see cref="BigPictureDraw.Id"/> at pixel (8, 8) (an empty store or a missing block: the frame alone), a PIC
    /// drawn since at cell (3, 3) over it (PICTURE below 0x78), and in the overland's horizontal menus the marker
    /// blinking (<see cref="CotabPictures.MarkerBlinks"/>). No view box or position line, and no party list until
    /// a script switch ends in another mode than 3 (<see cref="BigPictureDraw.PartyListOver"/>).
    /// </summary>
    private void DrawBigPictureLayout(IndexedFrame f, TextFont font, BigPictureDraw big, PlayerRequest? pending)
    {
        Chrome.Box(f, 0, 0, 39, 23);
        Chrome.HLine(f, 16, 1, 38);
        Chrome.BraidCell(f, 0, 16, true);
        Chrome.BraidCell(f, 39, 16, true);
        if (big.Id != 0xFF)
            _art.Pictures.DrawBig(f, 8, 8, big.Id, big.Disk);
        if (big.PartyListOver)
        {
            // The switch's end drew the list over the picture (tpov_00ed:0798; DOSBox-X s127): cells 17–38 of each
            // member's row cleared first (root:17fd), and of the row after the last.
            int members = _game.Memory.Party?.Members.Count ?? 0;
            for (int row = 4; row <= 4 + members; row++)
                Chrome.Clear(f, 17, row, 22);
            DrawRoster(f, font);
        }
        if (big.ViewOver && _game.Loop.InView3D)
        {
            // A 3D view redraw since (tpov_0116:0820): the view alone over the picture, no box; then the position line.
            _game.DrawView(f, ViewX, ViewY, _game.Loop.ShowAreaMap);
            f.FillRect(17 * 8, StatusRow * 8, 22 * 8, 8, 0); // the line's cells 17–38 cleared over the picture (DOSBox-X s117)
            Chrome.Text(f, font, 17, StatusRow, ShownStatusLine(), Chrome.Green);
        }
        if (ShownPicture is { } picture)
            _art.Pictures.Draw(f, ViewX, ViewY, picture, PictureFrame, _player.PictureRecolour);
        if (pending is ChoiceRequest { Vertical: false } menu && CotabPictures.MarkerBlinks(_game.Memory)
            && _game.Content.OverlandPicture() is { } places && big.Id == places.Picture)
        {
            if (!ReferenceEquals(menu, _markerMenu))
            {
                _markerMenu = menu;
                _markerClock.Restart();
            }
            if (CotabPictures.MarkerOn(_markerClock.ElapsedMilliseconds / 10)
                && CotabPictures.MarkerCell(_game.Memory, places.Columns, places.Rows) is var (col, row))
                f.FillRect(col * 8, row * 8, 8, 8, 15);
        }
        else
            _markerMenu = null;
        if (_player.Fireworks is { } fireworks)
        {
            fireworks.Capture(f); // once: the screen under the bursts (the program reads it back pixel by pixel)
            fireworks.Overlay(f);
        }
    }

    /// <summary>The area screen's windows, view, party list and position line (START 0x3379's layouts; Curse's outdoor
    /// screen is <see cref="DrawBigPictureLayout"/>).</summary>
    private void DrawAreaLayout(IndexedFrame f, TextFont font, PlayerRequest? pending, ActionInput input)
    {
        // The area screen is up: a later window with no fight before it (a COMBAT with no monsters straight to the NPC
        // share, 0x6866 → 0x695E) keeps the area's row 24 instead, taken at the end of this draw (DOSBox-X s66, save E:
        // the command line under the typed share text until the key line).
        // Frame cells as on the original screen: outer box, the divider under the view and party list, the divider
        // between view and party list, the view's own box, the box over the command line.
        bool overlandBoxed = OverlandUi.Shown(_game) && OverlandBoxed;
        // The overland's layouts have no inner box (0x2E03F; START 0x3379 case 3), also when the redraw draws the 3D
        // view there ($49E6 != 0; PICTURE then draws no box either, 0x15B5).
        bool viewBox = !OverlandUi.Commands(_game) || overlandBoxed;
        bool overlandLayout = OverlandUi.Commands(_game) && (_game.Loop.OverlandInterfacePending || _game.Loop.OverlandLayout);
        if (Chrome.AmigaFrame is not null)
        {
            // The Amiga frames the screen as whole windows, later ones over earlier ones' shared cells. Seen in FS-UAE
            // (s39, the explore and camp screens after a load): the full window (1, 1)–(38, 22), the text box's
            // (1, 17)–(38, 22), the view's (1, 1)–(15, 15) and its box (3, 3)–(13, 13): rows 0, 16 and 23 are strips from
            // column 1, column 16 the view window's right side, the corners at (16, 0) and (16, 16) the view window's
            // (por-art-formats.md section 4 "Window frame"). That is the 3D layout (hunk 13 +0x5A82, the copy of START 0x32CA,
            // also under the overland's venues). The overland interface (hunk 13 +0x5E80 → hunk 25 +0x1D4E, the copy of
            // 0x2E03F) draws three windows instead: the view's (1, 1)–(15, 15), the party list's (17, 1)–(38, 15) and the
            // text box's (1, 17)–(38, 22), so column 16 is the party window's left side, row 0 over it that window's top
            // and (16, 16) the text box's top edge (FS-UAE s45, block 26's overland after a Load).
            if (overlandLayout)
            {
                Chrome.Box(f, 0, 0, 16, 16);
                Chrome.Box(f, 16, 0, 39, 16);
                Chrome.Box(f, 0, 16, 39, 23);
            }
            else
            {
                Chrome.Box(f, 0, 0, 39, 23);
                Chrome.Box(f, 0, 16, 39, 23);
                Chrome.Box(f, 0, 0, 16, 16);
            }
            if (viewBox)
                Chrome.Box(f, 2, 2, 14, 14);
        }
        else
        {
            Chrome.Box(f, 0, 0, 39, 23);
            Chrome.HLine(f, 16, 1, 38);
            Chrome.VLine(f, 16, 1, 15);
            if (viewBox)
                Chrome.Box(f, 2, 2, 14, 14); // the 3D view's own box; the overland view fills cells 1–15
            foreach (var (c, r) in new[] { (16, 0), (0, 16), (16, 16), (39, 16) })
                if (!(overlandLayout && (c, r) == (16, 16))) // the overland interface's text box frame runs through it (AreaLoop.OverlandLayout)
                    Chrome.BraidCell(f, c, r, true);
        }
        if (_player.TextBoxFramed && Chrome.AmigaFrame is null) // the Amiga camp keeps the view window's (16, 16) corner (seen in FS-UAE s39, por-art-formats.md section 4)
            Chrome.Box(f, 0, 16, 39, 23); // START 0x16EC's camp branch drew the box's frame again (D s33: the joint goes)

        DrawView(f, font);
        DrawRoster(f, font);

        if (PositionLineShown(_player.Interface, CotabPictures.Applies(_game.Memory) || SotsbPictures.Applies(_game.Memory))
            && !_player.PositionLineErased)
        {
            Chrome.Text(f, font, 17, StatusRow, ShownStatusLine(), Chrome.Green);
            if (ShellStatus.Place(PlaceName(_game)) is { } place) // the status panel's place line (merge step 12)
                Chrome.Text(f, font, 17, PlaceRow, place, Chrome.Green);
        }
        if (pending is ChoiceRequest choice && KeyHints.Shown(input)) // the Client's lines (option KEY HINTS, s135)
        {
            Chrome.Text(f, font, 17, 12, Fit(ChoiceHint(choice, input), 22), Chrome.Grey);
            if (choice.PartySelect)
                Chrome.Text(f, font, 17, 13, Fit(MemberHint(input), 22), Chrome.Grey);
        }
    }

    /// <summary>
    /// Whether the interface's redraw draws the position line. PoR (START 0x3379): cases 1 (shop, temple) and 6 (loot)
    /// draw none. Curse (<c>tpov_00ed:2a29</c>): mode 1 ends in the party list and the position line <c>:2b66</c>, so
    /// the shop's and the temple's menu keep the line on row 15, on entry and after Buy / Heal and View (DOSBox-X s127:
    /// "5,2 N 00:01" under the party list); mode 6 (loot) draws the list only. SotSB's <c>tpov_0151:3031</c> mode 1 the
    /// same (DOSBox-X s156: "14,6 S 00:01" under the shop's menu).
    /// </summary>
    public static bool PositionLineShown(Venue? venue, bool cotab) => venue switch
    {
        Venue.Loot => false,
        Venue.Shop => cotab,
        _ => true,
    };

    /// <summary>
    /// A party menu Load's vector 4 before START 0x3379 (<see cref="ClientPlayer.PartyMenuUnder"/>, DOSBox-X s42): the
    /// party menu's page stays, the picture goes at cell (3, 3) with no view box, the text box's text over the page, and
    /// row 24 holds the menu or key prompt asked (blank otherwise).
    /// </summary>
    private void DrawOverPartyMenu(IndexedFrame f, TextFont font, byte[] page, PlayerRequest? pending, ActionInput input)
    {
        f.Clear(0);
        Array.Copy(page, f.Pixels, page.Length);
        if (ShownPicture is { } picture && !_player.PictureUndrawn)
            _art.Pictures.Draw(f, ViewX, ViewY, picture, PictureFrame, _player.PictureRecolour);
        DrawTextWindow(f, font);
        switch (pending)
        {
            case ChoiceRequest { Vertical: false } h:
                if (h.MenuPrompt is { Length: > 0 } mp)
                    Chrome.MenuPrompt(f, font, 0, MenuRow, mp, h.MenuPromptColour ?? MenuPromptColour);
                DrawLine(f, font, h.Items, _selected, MenuStart(h), h.HotkeyOf, h.Columns, h.ScriptText, Pens(h), h.MenuColours);
                break;
            case KeyRequest k:
                DrawKeyLine(f, font, k, input);
                break;
            case DelayRequest { BottomLine: not null } d:
                DrawBottomLine(f, font, d);
                break;
            case ChoiceRequest { Vertical: true } v: // VMENU over the page (DOSBox-X s43: its rows in the text box)
                DrawVertical(f, font, v);
                break;
            case TextRequest t:
                DrawTextEntry(f, font, t);
                if (AmigaView.On && Chrome.AmigaGadget is { } gadget)
                    gadget.Requester(f, font, AmigaView.Case(t.Prompt), _typed, t.MaxLength + 1);
                else
                    DrawTypedLine(f, font, t);
                break;
        }
    }

    /// <summary>
    /// A list page left under the text box (<see cref="ClientPlayer.PageUnder"/>; the camp's Cast, 0x17D28 / 0x17D39,
    /// P s30 and DOSBox-X s29): the page as it was, the box's frame (one cell outside (1, 17)–(38, 22): rows 16 and 23,
    /// columns 0 and 39) over it with the inside blanked, the box's text, and on row 24 the list's menu line unless
    /// something else is asked there.
    /// </summary>
    private void DrawOverPage(IndexedFrame f, TextFont font, ListRequest under, PlayerRequest? pending, ActionInput input,
        bool keptMenuWasDrawn)
    {
        _list.Draw(f, font, under, input, highlight: false);
        if (_player.PageUnderBox)
        {
            if (!_player.PageUnderBare)
            {
                for (int r = TextWindow.Top; r <= TextWindow.Bottom; r++)
                    Chrome.Clear(f, TextWindow.Left, r, TextWindow.Right - TextWindow.Left + 1);
                if (_player.PageUnderFrame) // Curse's camp Cast blanks the box with no frame (root:17fd, DOSBox-X s116)
                    Chrome.Box(f, TextWindow.Left - 1, TextWindow.Top - 1, TextWindow.Right + 1, TextWindow.Bottom + 1);
            }
            switch (pending)
            {
                case ChoiceRequest { Vertical: true } v:
                    DrawVertical(f, font, v);
                    break;
                default:
                    DrawTextWindow(f, font);
                    break;
            }
        }
        if (pending is ChoiceRequest { Vertical: false } h)
        {
            Chrome.Clear(f, 0, MenuRow, 40);
            int start = MenuStart(h);
            if (h.MenuPrompt is { Length: > 0 } mp)
                Chrome.MenuPrompt(f, font, 0, MenuRow, mp, h.MenuPromptColour ?? MenuPromptColour);
            DrawLine(f, font, h.Items, _selected, start, h.HotkeyOf, h.Columns, h.ScriptText, Pens(h), h.MenuColours);
            (_keptMenu, _keptSelected, _keptMenuDrawn) = (h, _selected, true);
        }
        else if (pending is DelayRequest { BottomLine: null } && _player.Interface is Venue.Shop or Venue.Camp && keptMenuWasDrawn
            && AmigaView.On)
        {
            // The Amiga menu routine blanks row 24 on its way out (FS-UAE s44): the temple's "is cured." after the pay
            // question stands over a blank row (FS-UAE s68), not the heal list's line under it.
            Chrome.Clear(f, 0, MenuRow, 40);
            _keptMenuDrawn = true;
        }
        else if (pending is DelayRequest { BottomLine: null } && _player.Interface is Venue.Shop or Venue.Camp or null
            && keptMenuWasDrawn
            && _keptMenu is { } kept && !AmigaView.On)
        {
            // The temple's entries (D s51): the menu routine leaves row 24 as its question drew it, so the pay question's
            // line (the answer lit) stays under the "is cured" text and the handlers' messages after it. The camp's
            // Cast the same (D s66): a combat-only spell's "lose it" line stays under the no-spells message after it;
            // the command line's Cast too (Interface null, DS:49F3 = 4; DOSBox-X s68).
            Chrome.Clear(f, 0, MenuRow, 40);
            if (kept.MenuPrompt is { Length: > 0 } kp)
                Chrome.MenuPrompt(f, font, 0, MenuRow, kp, kept.MenuPromptColour ?? MenuPromptColour);
            DrawLine(f, font, kept.Items, _keptSelected, MenuStart(kept), kept.HotkeyOf, kept.Columns, kept.ScriptText, Pens(kept), kept.MenuColours);
            _keptMenuDrawn = true;
        }
        else if (pending is KeyRequest k)
        {
            Chrome.Clear(f, 0, MenuRow, 40);
            DrawKeyLine(f, font, k, input);
        }
        else if (pending is TextRequest t && !_player.PageUnderBox)
        {
            // Take's amount over its coin list (input 0x24F1D, colour 10; DOSBox-X s46): the question in green, a
            // space, the digits typed in white, no cursor; the pick grid for the pad and the mouse below the list.
            Chrome.Clear(f, 0, MenuRow, 40);
            if (AmigaView.On && Chrome.AmigaGadget is { } gadget)
                gadget.Requester(f, font, AmigaView.Case(t.Prompt), _typed, t.MaxLength + 1); // the Amiga's input requester (not seen here in FS-UAE)
            else
            {
                string question = Fit(AmigaView.Case(t.Prompt) + " ", 40);
                Chrome.Text(f, font, 0, MenuRow, question, Chrome.Green);
                // the typed line (0x24F1D's stale digits after a Backspace or a clamp fixed, s65: MoneyInput)
                Chrome.Text(f, font, question.Length, MenuRow, Fit(_money?.Shown ?? _typed, 40 - question.Length), Chrome.White);
            }
            if (input.LastDevice != InputDevice.Keyboard)
                DrawTextEntry(f, font, t);
        }
        else if (pending is DelayRequest { BottomLine: not null } delay)
        {
            Chrome.Clear(f, 0, MenuRow, 40);
            DrawBottomLine(f, font, delay);
        }
    }

    /// <summary>The text window's page prompt as its key wait drew it, left on row 24 (<see cref="ClientPlayer.PagePromptStands"/>).</summary>
    private static readonly KeyRequest StalePagePrompt = new() { PagePrompt = true };

    private void DrawBottomLine(IndexedFrame f, TextFont font, DelayRequest delay)
    {
        if (delay.BottomLine is not { } line)
            return;
        // Under the Amiga pages a timed line's DOS 14 is its caller's pen 24 (hunk 25 +0xE10's callers).
        if (!(AmigaView.On && AmigaView.TimedPen(line.Colour) is int pen && font.DrawAmiga(f, 0, MenuRow * 8, Fit(line.Text, 40), pen)))
            Chrome.Text(f, font, 0, MenuRow, Fit(line.Text, 40), line.Colour);
        _bottomLineDrawn = delay;
    }

    /// <summary>A key wait's line on row 24: at its column (<see cref="AmigaView.KeyColumn"/>), in the Amiga caller's own
    /// pen when it has one (<see cref="AmigaView.KeyPen"/>), else in the key colour.</summary>
    private void DrawKeyLine(IndexedFrame f, TextFont font, KeyRequest k, ActionInput input)
    {
        int col = AmigaView.KeyColumn(k);
        string text = Fit(KeyPrompt(k, input), 40 - col);
        if (AmigaView.KeyPen(k) is int pen && font.DrawAmiga(f, col * 8, MenuRow * 8, text, pen))
            return;
        // A menu-style key line under the Amiga pages: the menu routine draws its entries glyph by glyph (hunk 19
        // +0x4FD2–0x5070: each character through the glyph routine, both passes before the next), so a character's
        // pass 1 covers the pass-2 pixel the one before it left (FS-UAE s60: the summary's press-enter line).
        if (AmigaView.MenuKeyPen(k) is int menuPen)
        {
            for (int j = 0; j < text.Length; j++)
                AmigaMenuCharacter(f, font, col + j, text[j], new AmigaMenuPens(menuPen, menuPen));
            return;
        }
        // Curse: a key wait drawn as a one-entry menu is that entry lit, colour 0 on the lit colour (tpov_0104:01e9;
        // DOSBox-X s114: the summary's press-enter line inverse).
        if (Chrome.InverseLit && k.AsMenu && k.Colour is null && AmigaView.KeyColour(k) is null && text.TrimEnd() is { Length: > 0 } lit)
            font.Draw(f, col * 8, MenuRow * 8, lit, 0, Chrome.White);
        else
            Chrome.Text(f, font, col, MenuRow, text, KeyColour(k));
    }

    private static byte KeyColour(KeyRequest k) => AmigaView.KeyColour(k) ?? k.Colour ?? (k.AsMenu ? Chrome.White : MenuPromptColour);

    /// <summary>The menu routine's prompt colour and the page prompt's (0x2CC8C / START 0x7C85: 13).</summary>
    private const byte MenuPromptColour = 13;

    /// <summary>The script text window's cells (rows 17-22) as the program's routines left them, in their draw order
    /// (<see cref="Chrome.TextRuns"/>: whole strings and printed glyphs as the Amiga draws them), with the cells they drew
    /// over the frame: column 39, and under DOS's print row 23 and column 0 (TextWindow.PrintDos).</summary>
    private void DrawTextWindow(IndexedFrame f, TextFont font)
    {
        var t = _player.Text;
        foreach (var (r, c) in t.OutsideCells)
            if (r <= TextWindow.Bottom + 1)
                Chrome.Clear(f, c, r, 1); // a glyph cell is drawn whole: over the frame its background is black
        Chrome.TextRuns(f, font, t.Runs(TextWindow.Top, TextWindow.Bottom + 1),
            (c, r, ch) => _art.Runes?.Draw(f, c, r, ch) == true); // PROTECT's glyphs in the Amiga rune font
        // Pass-2 pixels a blanked whole string left on the frame right of the box (the Amiga end game, FS-UAE s69).
        foreach (var run in t.FrameSpill)
            font.DrawPassTwoFrom(f, run.Column * 8, run.Row * 8, run.Text, run.Colour, (TextWindow.Right + 1) * 8);
    }

    /// <summary>A key wait's line: the program's prompt for the keyboard, the button or click for pad and mouse.</summary>
    private string KeyPrompt(KeyRequest k, ActionInput input) => input.LastDevice switch
    {
        InputDevice.Gamepad => $"PRESS {PromptLabels.For(input.Bindings, GameAction.Confirm, InputDevice.Gamepad)} TO CONTINUE",
        InputDevice.Mouse => "CLICK TO CONTINUE",
        _ => AmigaView.KeyText(k) ?? (k.Prompt ?? _player.Resources.PagePrompt ?? "PRESS A KEY").ToUpperInvariant(),
    };

    /// <summary>How to switch the party member on the device used last (the original: Home / End).</summary>
    private static string ChoiceHint(ChoiceRequest c, ActionInput input)
    {
        var d = input.LastDevice;
        if (d == InputDevice.Mouse)
            return c.CancelIndex is null ? "CLICK: CHOOSE" : "CLICK / RIGHT CLICK";
        string L(GameAction a) => PromptLabels.For(input.Bindings, a, d);
        string pick = c.Vertical ? (d == InputDevice.Gamepad ? "DPAD " : "UP/DN ") : "";
        string s = $"{pick}{L(GameAction.Confirm)} OK";
        return c.CancelIndex is null ? s : $"{s} {L(GameAction.Cancel)} BACK";
    }

    private static string MemberHint(ActionInput input) => input.LastDevice switch
    {
        InputDevice.Mouse => "CLICK A NAME: WHO",
        var d => $"{PromptLabels.For(input.Bindings, GameAction.PreviousMember, d)}/{PromptLabels.For(input.Bindings, GameAction.NextMember, d)}: WHO",
    };

    private string? _staleLine, _lineAtCommand;
    private int _positionLineDrawsSeen;

    /// <summary>
    /// The program drew the position line now (START 0x34AB at a member pick 0x173D9 or a CALL $2C90 redraw 0x3A83):
    /// it shows the party's square again, whatever a script switch or a DAMAGE line left.
    /// </summary>
    private void PositionLineDrawn(bool now = true)
    {
        if (now)
            _player.PositionLineErased = false; // (ViewRedrawn took the line at the redraw itself)
        // A draw in a script switch (the new script's init redrawing the view) is the last line of the command: the
        // step's own draw is skipped, so it stands until the next command, whatever the switch's vector 0 / 1 pass
        // writes after it. DOSBox-X s190: SotSB block 32 entered from block 80 keeps "83,9 W" after its switch pass
        // counted 82,9 and the door's text was answered.
        _staleLine = !now && _scriptAtCommand != int.MinValue && _game.Vm.CurrentScript != _scriptAtCommand ? _player.DrawnPositionLine : null;
        _lineAtCommand = null;
    }
    private int _scriptAtCommand = int.MinValue;

    /// <summary>
    /// The position line on screen. The program draws it (START 0x34AB) only at fixed points: after a turn or a
    /// member pick in the command routine (GAME.OVR 0x17266, 0x173D9), after the step or its bump (0x17707, 0x17734),
    /// in the camp (0x197F5, rest 0x1804A), the full redraw of interface states 2–4 (START 0x3379; state 1 does not
    /// draw it) and ECL CALL $2C90 when it redraws the view (0x3A83, <see cref="ClientPlayer.ViewRedrawn"/>); read s21. A command whose script switches (an edge exit, NEWECL) skips the
    /// step, so the line keeps the old square until the next command (DOSBox-X s21: walking east off the slums at
    /// 15,4 into script 0 still shows "15,4 E"). Encounters and menus in the new area's entry leave it as well.
    /// </summary>
    internal string ShownStatusLine()
    {
        if (_player.PositionLineDraws != _positionLineDrawsSeen)
        {
            _positionLineDrawsSeen = _player.PositionLineDraws;
            PositionLineDrawn(now: false);
        }
        if (_staleLine is null && _lineAtCommand is not null && _game.Vm.CurrentScript != _scriptAtCommand)
            _staleLine = _lineAtCommand;
        // While a command runs, the line as the program last drew it (ClientPlayer.DrawnPositionLine): a script's own
        // writes to the position or the clock show at the next draw point only (DOSBox-X / FS-UAE s68, block 26).
        // Curse and SotSB: a step command whose step was not taken ($7EC9 ≥ 255 from vector 0, or another game mode)
        // draws no line: SotSB's tpov_00d6:0c3b calls tpov_0151:316a only inside its `$7EC9 < 255` branch (read s170),
        // Curse's tpov_0099:0b80 calls tpov_00ed:2b66 only inside its `$7EC9 (area 0x592) < 255` branch, refused steps
        // included (read s171), so the line stays as last drawn (AreaLoop.StepSkipped; DOSBox-X s169, block 32's door
        // move: "1,13 N"). PoR has no VM step (no StepGameMode), so StepSkipped stays false there.
        bool held = _runner.Busy || _game.Loop.StepSkipped;
        var line = _staleLine ?? (held ? _player.DrawnPositionLine : null) ?? StatusLine(_game, _player.CampingLine);
        if (!_player.PositionLineHeld)
        {
            _heldLine = null;
            return line;
        }
        return _heldLine ??= line;
    }

    /// <summary>The line shown when <see cref="ClientPlayer.PositionLineHeld"/> began.</summary>
    private string? _heldLine;

    /// <summary>
    /// The status line (the shell's, <see cref="ShellStatus.Line"/>) from PoR's position line rule (START.EXE 0x34AB,
    /// program read s11): "x,y " only where the area map is allowed ($49FB = 0), the facing, the time as HH:MM, then
    /// " CAMPING" in camp (DS:49F3 = 2) or " SEARCH" while Search is on ($6DCA bit 0). Drawn at row 15, column 17.
    /// </summary>
    public static string StatusLine(PorGame game, bool camping) => ShellStatus.Line(StatusFields(game, camping));

    /// <summary>The status panel's place line: the row above the status line.</summary>
    private const int PlaceRow = StatusRow - 1;

    /// <summary>
    /// The place the party is in, from the module only (as the save list names a save's place, <see cref="SaveBook.AreaName"/>):
    /// the running script's area; on the overland its <c>overland.name</c>, else its <c>mapNames</c> entry for the map cell
    /// (PoR $49C5, Curse and SotSB $4BC5: 0x36 below the no-area-map cell), then its <c>name</c>. Null: no name.
    /// </summary>
    internal static string? PlaceName(PorGame game)
    {
        if (game.Content is not GoldBox.Data.Module.GameModule module || module.AreaDocument(game.Vm.CurrentScript) is not { } a)
            return null;
        int map = game.Memory.Read((ushort)(game.Loop.NoAreaMapCell - 0x36)) & 0xFF;
        string? n = OverlandUi.Commands(game) ? a.Overland?.Name : a.MapNames?.GetValueOrDefault(map);
        return n is { Length: > 0 } ? n : a.Name;
    }

    /// <summary>The status line's fields on PoR, Curse and SotSB (<see cref="StatusLine"/>).</summary>
    public static GoldBox.Core.Shell.Rules1992.StatusLine1992.Fields StatusFields(PorGame game, bool camping)
    {
        var m = game.Memory;
        var (px, py) = Overland.StatusPosition(m); // the overland's x, y in modes 2–4 (START 0x34C2)
        (int X, int Y)? at = game.Loop.AreaMapAllowed ? (px, py) : null;
        int facing = m.Position.Facing;
        if (game.Vm.Profile.AreaLoop.AreaMapOnCell is { } pair)
        {
            // SotSB tpov_0151:316a (read s169): x,y always, the big-map pair $4CFD / $4CFE unless $4CFD = 255 (then the
            // square); the facing plus $4CFF (doubled in the 3D view, $4BE6 ≠ 0), mod 8. DOSBox-X s169: "49,87 E" in
            // block 81 and "0,15 E" in block 32 with $4BFB = 1 (docs/automap.md "Stitched areas").
            int bx = m.Read(pair);
            at = bx != 0xFF ? (bx & 0xFF, m.Read((ushort)(pair + 1)) & 0xFF) : (px, py);
            int turn = m.Read((ushort)(pair + 2)) & 0xFF;
            facing = (facing + (m.Read(m.Profile.Cells.ViewFlag) != 0 ? turn * 2 : turn)) & 0xFF;
            if (facing > 7)
                facing -= 8;
        }
        var (hours, minutes) = GameClock.HoursMinutes(m);
        var activity = camping ? GoldBox.Core.Shell.Rules1992.StatusLine1992.Activity.Camping
            : game.Loop.SearchOn ? GoldBox.Core.Shell.Rules1992.StatusLine1992.Activity.Search
            : GoldBox.Core.Shell.Rules1992.StatusLine1992.Activity.None;
        return new(at?.X, at?.Y, ShellStatus.FacingName(facing), hours, minutes, activity);
    }

    /// <summary>
    /// The picture the window last showed, its frame and <see cref="_viewRedraws"/> then: kept while a later one cannot
    /// be drawn (another disk's), until the view is redrawn.
    /// </summary>
    private (ViewPicture Picture, int Frame, int Redraws)? _pictureOnScreen;
    /// <summary>View redraws so far (AreaLoop.Redrawn, on the logic thread).</summary>
    private int _viewRedraws;

    /// <summary>
    /// The overland interface's lone marker over a 3D view (<see cref="AreaLoop.InterfaceMarker"/>), or the one it will
    /// draw before the first command (<see cref="AreaLoop.OverlandInterfacePending"/>: frame c at the party's square).
    /// </summary>
    private (OverlandMarkerDraw Draw, bool Covered)? OverlandMarkerOverView()
    {
        var loop = _game.Loop;
        if (loop.OverlandInterfacePending)
            return (new OverlandMarkerDraw(Overland.Position(_game.Memory), loop.MarkerCounter,
                _game.Memory.Position.Facing), false);
        return loop.InterfaceMarker is { } m ? (m, loop.InterfaceMarkerCovered) : null;
    }

    private void DrawOverlandMarker(IndexedFrame f, OverlandMarkerDraw m)
    {
        if (OverlandUi.Column(_game) is { } column)
            _art.Overland.Art.DrawMarker(f, OverlandUi.ViewX, OverlandUi.ViewY, Overland.MarkerCell(column, m.Square.X, m.Square.Y),
                m.Frame, m.Facing);
    }

    /// <summary>
    /// The overland window blanked with the 3D view's box in it (<see cref="OverlandUi.Boxed"/>), and under START 0x3379's
    /// boxed layout (0x32CA(1): cases 1, 2, 4 and 6; case 3, the overland's, has no box): the camp (case 2, its picture in
    /// the box; DOSBox-X s43, Encamp on the overland at 10,20 of block 26), the shop and temple (case 1, the box empty) and
    /// the loot menu (case 6, the chest in the box): DOSBox-X s44 on the same square, the window blank around the box.
    /// </summary>
    private bool OverlandBoxed => OverlandUi.Boxed(_player) || _player.Interface is Venue.Camp or Venue.Shop or Venue.Loot;

    /// <summary>The 88 × 88 view box as last drawn from the game's state, a 3D view or the box of a mode that draws
    /// none (kept for <see cref="ClientPlayer.ViewHeld"/>).</summary>
    private byte[]? _viewOnScreen;
    private const int ViewSize = 88;

    /// <summary>Takes the view box's 88 × 88 pixels of <paramref name="f"/> as what the window shows now.</summary>
    private void KeepView(IndexedFrame f)
    {
        var now = _viewOnScreen ??= new byte[ViewSize * ViewSize];
        for (int y = 0; y < ViewSize; y++)
            for (int x = 0; x < ViewSize; x++)
                now[y * ViewSize + x] = f[ViewX + x, ViewY + y];
    }

    private void DrawView(IndexedFrame f, TextFont font)
    {
        if (_player.Scene is { } scene)
        {
            HallView.DrawScene(f, scene, _art.Pictures); // the end game (PROGRAM 8) over the view and its box
            return;
        }
        if (_player.ViewHeld && _viewOnScreen is { } keptView)
        {
            // A script switch before its redraw, or after a switch whose rule drew none: the view the window showed
            // stays (ClientPlayer.ViewHeld), whatever the new script's mode would draw (PoR's overland after a
            // vector 4 that cleared $49E6, Curse's mode 3 after one that cleared $4BE6: DOSBox-X s125).
            for (int y = 0; y < ViewSize; y++)
                for (int x = 0; x < ViewSize; x++)
                    f[ViewX + x, ViewY + y] = keptView[y * ViewSize + x];
        }
        else if (OverlandUi.Shown(_game))
        {
            _viewOnScreen = null; // no 3D view in the window to keep (ClientPlayer.ViewHeld)
            // The overland view (OverlandUi); encounter pictures and the like go over it as over the 3D view
            // (DOSBox-X: a monster sprite at the 3D view's place over the tiles).
            if (_player.RecoveryView is { } pan && _game.Content.Overland() is { } map)
                // The land's recovery: 0x2DE38's 25 tiles over cells 1–15, whatever the window held.
                _art.Overland.Art.DrawTiles(f, OverlandUi.ViewX, OverlandUi.ViewY, map, pan.X, pan.Y, _game.Memory.Read);
            else if (OverlandBoxed)
            {
                OverlandUi.Blank(f); // a picture in the 3D view's box over a blank window (below)
                Chrome.Box(f, 2, 2, 14, 14);
            }
            else if (_player.ViewBlanked)
                OverlandUi.Blank(f); // CLEARBOX: cells 1–15 blank, no box (DOSBox-X s41)
            else if (!OverlandUi.Draw(f, _game, _art.Overland))
                Chrome.Text(f, font, 3, 7, "NO OVERLAND", Chrome.Cyan);
        }
        else if (!_game.Loop.InView3D)
        {
            // No view is drawn: the box keeps what the layout left in it. Kept like a 3D view, so a switch to a 3D
            // script whose rule draws no view (Curse's tpov_003c:36d6 with DS:47FB = 0) does not bring the new
            // script's view up before a routine draws it (ClientPlayer.ViewHeld).
            KeepView(f);
            // A mode the redraw 0x2DCF4 draws nothing for (DS:49FA 0 or 5+ with $49E6 = 0), or no map in memory (a game
            // the Client entered without one; a load always has the map buffer, PorGame.Loaded).
            // Curse outdoors: the camp and the venues draw the 3D layout with their picture in the box (tpov_00ed:2a29
            // modes 2 and 6; DOSBox-X s112, the loot after an overland fight: PIC 1 in the box): no view under it.
            // The end game (DS:4FD3 = 7, tpov_00ac:111c) draws its PICs at (3, 3) whatever the view.
            // Curse's CLEARBOX draws the 3D layout outdoors too (script 80's town entry): its box blank or a PIC in it.
            if (!(CotabPictures.Applies(_game.Memory) && (_player.Camping || _player.Interface is not null
                    || _game.Memory.GameMode == GoldBox.Core.Game.CotabEndGame.InterfaceState
                    || _game.Memory.BigPictureShown is null)))
            {
                Chrome.Text(f, font, 3, 7, "NO VIEW", Chrome.Cyan);
                return;
            }
        }
        else if (OverlandUi.Commands(_game) && OverlandMarkerOverView() is { } marker)
        {
            // The overland interface with $49E6 != 0: the 3D view from the map buffer and the interface's lone marker
            // over it; a later 3D redraw covers the marker's inner part (AreaLoop.InterfaceMarker, DOSBox-X s43).
            if (marker.Covered)
                DrawOverlandMarker(f, marker.Draw);
            _game.DrawView(f, ViewX, ViewY, _game.Loop.ShowAreaMap);
            if (!marker.Covered)
                DrawOverlandMarker(f, marker.Draw);
        }
        else
        {
            _game.DrawView(f, ViewX, ViewY, _game.Loop.ShowAreaMap);
            KeepView(f);
        }
        // SotSB's shop and temple (tpov_0151:3031 mode 1) draw the loaded PIC set's first frame at (3, 3) again, not a
        // blank box (DOSBox-X s156: the shopkeeper's picture under the shop's menu).
        bool venueBlank = _player.Interface == Venue.Shop && !SotsbPictures.Applies(_game.Memory);
        if (ShownPicture is null || _player.ViewBlanked || venueBlank)
            _pictureOnScreen = null;
        if (_player.ViewBlanked && OverlandUi.Shown(_game))
        {
            // CLEARBOX blanked cells 1–15 (OverlandUi.Blank above)
        }
        // Shop/temple (START 0x3379 case 1): the view box blanked, a PICTURE's PIC not shown, also before CLRMON
        // (DOSBox-X s22) and with the picture still armed (no CLRMON; DOSBox-X s24: empty on entry and after View →
        // Exit, the 3D view back on leaving); only the loader's last head + body (ClientPlayer.VenuePortrait).
        else if (venueBlank && _player.VenuePictureOver && ShownPicture is { } venuePicture
            && _art.Pictures.Draw(f, ViewX, ViewY, venuePicture, _anim.Frame))
        {
            // The first menu after a Save or a Load drew the loaded frames in the box ($4AFF; ClientPlayer.VenuePictureOver).
        }
        else if (venueBlank)
        {
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[ViewX + x, ViewY + y] = 0;
            // ... and the last head + body given to the loader (DS:49FD / 49FE), the parts the files have.
            var (head, body) = _player.VenuePortrait;
            _art.Pictures.DrawVenuePortrait(f, ViewX, ViewY, head, body, _game.Memory.Disk);
        }
        else if (_player.ViewBlanked && (CotabPictures.Applies(_game.Memory) || SotsbPictures.Applies(_game.Memory)))
        {
            // Curse's CLEARBOX (tpov_003c:2d38): the layout root:1466 with its gold box, the inside blank (SotSB's
            // tpov_0050:318c: its layout root:1c69, the same box).
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[ViewX + x, ViewY + y] = 0;
            // ... and a loaded sprite set's first frame over it (tpov_0110:000a; a PIC set clears ViewBlanked).
            if (_player.ViewPicture is { Kind: ViewPictureKind.SpriteSetFrame } set)
                _art.Pictures.Draw(f, ViewX, ViewY, set);
        }
        else if (_player.ViewBlanked)
        {
            // CLEARBOX blanks cells (1, 1)–(15, 15) (START 0x7E63 from 0x386D), the view's own box too; PROTECT's runes
            // go over it (ClientPlayer.DrawGlyphs; glyph cells drawn whole).
            for (int r = 1; r <= 15; r++)
                Chrome.Clear(f, 1, r, 15);
            foreach (var (c, r, g) in _player.ViewGlyphs)
                if (_art.Runes?.Draw(f, c, r, g) != true)
                    Chrome.Text(f, font, c, r, g.ToString(), Chrome.White);
        }
        else if (_player.PictureUndrawn && !_player.Camping)
        {
            // START 0x3379 case 2 loaded the camp's frames without drawing them: the window stays blank until a menu
            // animates them (ClientPlayer.PictureUndrawn; DOSBox-X s41).
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[ViewX + x, ViewY + y] = 0;
        }
        else if (ShownPicture is { } picture && _art.Pictures.Draw(f, ViewX, ViewY, picture, PictureFrame, _player.PictureRecolour))
        {
            // the encounter picture, portrait or sprite in the chosen art (ViewPictures)
            _pictureOnScreen = (picture, PictureFrame, Volatile.Read(ref _viewRedraws));
        }
        else if (ShownPicture is { } elsewhere && _art.Pictures.Exists(elsewhere))
        {
            // On another disk only: the program's loader finds no block and draws nothing, so the window keeps what it
            // showed: the view, or the picture drawn before (DOSBox-X s24: PICTURE 2, then PICTURE 3, which only PIC4
            // holds, leaves picture 2 up; the step's redraw then shows the view). The kept picture does not animate
            // in a later menu: the loader (tpov_03d0:00a2) first empties the frame table for the new block (:048f
            // frees the frames and zeroes the 0x42 bytes, the count included), finds no block and loads nothing, so the
            // menu has no frame to draw (read s173); it stays on the frame last drawn.
            if (_pictureOnScreen is { } kept && kept.Redraws == Volatile.Read(ref _viewRedraws))
                _art.Pictures.Draw(f, ViewX, ViewY, kept.Picture, kept.Frame);
        }
        else if (_player.ViewOverlay is { } lines)
        {
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[ViewX + x, ViewY + y] = 0;
            for (int i = 0; i < lines.Length && i < 11; i++)
                Chrome.Text(f, font, 3, 3 + i, Fit(lines[i], 11), Chrome.Yellow);
        }
        if (_player.Interface is not null || _player.Hall is not null)
            _player.ViewBoxBlank = false; // these screens draw the whole layout again (START 0x3379 → 0x272A)
        else if (_player.ViewBoxBlank && !_player.ViewBlanked && !OverlandUi.Shown(_game))
        {
            // A CLEARBOX blank followed by a view redraw (0x2DCF4 draws the 88 × 88 view alone): the window's cells 1–15
            // around the view, the view's box among them, stay blank (DOSBox-X s39).
            for (int r = 1; r <= 15; r++)
            {
                if (r is >= 3 and <= 13)
                {
                    Chrome.Clear(f, 1, r, 2);
                    Chrome.Clear(f, 14, r, 2);
                }
                else
                    Chrome.Clear(f, 1, r, 15);
            }
        }
    }

    /// <summary>A line of words on the bottom row as the original draws its menus: the highlighted item all white, the others with a white hotkey letter.</summary>
    internal static void DrawLine(IndexedFrame f, TextFont font, IReadOnlyList<string> items, int selected, int start,
        Func<int, char>? hotkey = null, IReadOnlyList<int>? columns = null, bool scriptText = false, AmigaMenuPens? amigaPens = null,
        (byte Words, byte Lit)? colours = null)
    {
        // The menu routine's word colours (ChoiceRequest.MenuColours): the words, the lit word and the hotkey letters.
        var (green, white) = colours is var (cw, cl) ? (cw, cl) : (Chrome.Green, Chrome.White);
        // Under Amiga the current entry is not lit: it is drawn as the others, then its gadget box complemented.
        var gadget = Chrome.AmigaGadget;
        int lit = selected;
        if (gadget is not null)
            selected = -1;
        // The Amiga menu routine draws the program's words as they are, each capital or digit in the hotkey pen and every
        // other character in the words' pen (hunk 19 +0x4FF6–0x5048; the routine has no script case, read s173). The
        // area script's HMENU reaches it only through the '~' helper (hunk 4 +0x1910: capitals lowered, the hotkey
        // raised; AmigaView.HmenuCase with its pens), so no script line is drawn all in the hotkey pen; scriptText comes
        // only with VMENU's list (ClientPlayer.VerticalMenu), which is not drawn here.
        bool amiga = AmigaView.On && !scriptText;
        if (amiga)
            items = AmigaView.MenuCase(items);
        int col = start;
        // Curse (tpov_0104:01e9): the lit entry's cells in colour 0 on the lit colour (CursePlacedWords below).
        var placed = Chrome.InverseLit && gadget is null && !amiga ? new List<(int Col, int Cap, string Word)>() : null;
        for (int i = 0; i < items.Count; i++)
        {
            var w = items[i];
            int k = hotkey is null ? 0 : Math.Max(0, w.IndexOf(hotkey(i))); // on the whole word, before any cut
            if (columns is not null && i < columns.Count)
                col = start + columns[i];
            if (col >= 40)
                break;
            if (col + w.Length > 40)
            {
                // The DOS menu lines draw character by character and the character routine skips a column past 39
                // (PoR 0x2CAA9 → root:726f, Curse's, SotSB tpov_016b:01d0 → root:55e7: column < 0x28 and row < 0x19,
                // read s169), so a word is cut at the screen's edge (DOSBox-X s165, Curse: a WHO with a 36-character
                // prompt (ECL4 block 33) then Select, lit, shows "SEL" in columns 37–39). The three Amiga programs cut
                // the same way (read s170 for Curse and SotSB; s171 for PoR: hunk 19 +0x4DD6 draws each word's
                // characters through hunk 25 +0xA4E, which skips a column of 0x28 on: AmigaView.cs, "Menu edge").
                w = w[..(40 - col)];
            }
            placed?.Add((col, col + k, w));
            if (amiga)
            {
                for (int j = 0; j < w.Length; j++)
                    AmigaMenuCharacter(f, font, col + j, w[j], amigaPens);
                if (i == lit)
                    gadget?.Entry(f, col, MenuRow, w);
                col += w.Length + 1;
                continue;
            }
            Chrome.Text(f, font, col, MenuRow, w, i == selected ? white : green);
            // The menu routine's entry runs from its capital (or digit) to two cells before the next one (0x2C99A, drawn
            // by 0x2CAA9; D s38, the rest-time menu "Rest   daYs": daYs lit shows "YS" white, Rest lit also lights the D;
            // D s39, the icon editor's "Parts color-1": Parts lit also lights COLOR). Every other line starts each
            // word with its hotkey, where this is the whole word.
            if (k > 0)
            {
                Chrome.Text(f, font, col, MenuRow, w[..Math.Min(k, w.Length)], green);
                if (i > 0 && i - 1 == selected && k > 1)
                    Chrome.Text(f, font, col, MenuRow, w[..Math.Min(k - 1, w.Length)], white);
            }
            if (k < w.Length) // a hotkey cut off at the edge is not drawn
                Chrome.Text(f, font, col + k, MenuRow, w.Substring(k, 1), white);
            if (i == lit)
                gadget?.Entry(f, col, MenuRow, w);
            col += w.Length + 1;
        }
        if (placed is not null)
            Chrome.InverseEntry(f, font, MenuRow, placed, selected, white);
    }

    /// <summary>
    /// The three pens of an Amiga menu call when they are not the usual ones (words 28, capitals 16: DOS colours 10 / 15
    /// through the text pens): creation's portrait menu passes 16 and 28 (hunk 10 +0x3778–0x3790).
    /// </summary>
    internal sealed record AmigaMenuPens(int Words, int Capitals);

    private static AmigaMenuPens? Pens(ChoiceRequest c) => c.AmigaPens is var (w, k) ? new AmigaMenuPens(w, k) : null;

    /// <summary>One character of an Amiga menu line (<see cref="AmigaView.IsHotkeyCharacter"/>).</summary>
    private static void AmigaMenuCharacter(IndexedFrame f, TextFont font, int col, char ch, AmigaMenuPens? pens)
    {
        bool hot = AmigaView.IsHotkeyCharacter(ch);
        if (pens is not null && font.DrawAmiga(f, col * 8, MenuRow * 8, ch.ToString(), hot ? pens.Capitals : pens.Words))
            return;
        Chrome.Text(f, font, col, MenuRow, ch.ToString(), hot ? Chrome.White : Chrome.Green);
    }

    private void DrawVertical(IndexedFrame f, TextFont font, ChoiceRequest c)
    {
        if (c.ListRow is not null)
        {
            // VMENU: the prompt in the text window, the list routine 0x2D669's rows under it (ClientPlayer.VerticalMenu).
            DrawTextWindow(f, font);
            var (first, rows) = ListWindow(c);
            int from = ListTop(c);
            for (int r = 0; r < rows && from + r < c.Items.Count; r++)
            {
                int i = from + r;
                Chrome.Clear(f, TextWindow.Left, first + r, TextWindow.Right - TextWindow.Left + 1);
                string row = Fit(c.Items[i], TextWindow.Right - TextWindow.Left + 1);
                // The lit row: DOS white; the Amiga list routine's bar (hunk 13 +0x2B76 through hunk 4 +0x1A4C, FS-UAE s45).
                if (i == _selected)
                    Chrome.Lit(f, font, TextWindow.Left, first + r, row, Chrome.White, listRow: true);
                else
                    Chrome.Text(f, font, TextWindow.Left, first + r, row, Chrome.Green);
            }
            // Row 24: the menu line " Next" / " Prev" through 0x2CC8C from column 0, so the words from column 1; the row
            // is blanked past the line (DOSBox-X s44).
            var words = ListWords(c).Select(w => w.Word).ToList();
            Chrome.Clear(f, 0, MenuRow, 40);
            DrawLine(f, font, words, ListWord(c), 1, i => words[i].Length > 0 ? words[i][0] : '\0');
            return;
        }
        if (c.Prompt is { Length: > 0 } p)
            Chrome.Text(f, font, 1, TextRow, Fit(p, 38), Chrome.White);
        int top = ListTop(c);
        for (int r = 0; r < ListRows && top + r < c.Items.Count; r++)
        {
            int i = top + r;
            Chrome.Text(f, font, 2, ListFirstRow + r, Fit(c.Items[i], 37), i == _selected ? Chrome.White : Chrome.Green);
            if (i == _selected)
                Chrome.Text(f, font, 1, ListFirstRow + r, ">", Chrome.Yellow);
        }
    }

    /// <summary>
    /// The line input START 0x7A73 on row 24: the prompt at column 0, each typed character at the next column from the
    /// prompt's length + 1 (0x7B0E), so with INPUTSTR's and INPUTNUM's empty prompt from column 1 (DOSBox-X s43). The
    /// "_" after it is the Client's; a Curse game shows none, as its routine root:53f6 draws none.
    /// </summary>
    private void DrawTypedLine(IndexedFrame f, TextFont font, TextRequest t) =>
        Chrome.Text(f, font, 0, MenuRow, Fit(t.Prompt + " " + _typed + (CotabPictures.Applies(_game.Memory) ? "" : "_"), 40), Chrome.White);

    private void DrawTextEntry(IndexedFrame f, TextFont font, TextRequest t)
    {
        if (GridOffText(t))
        {
            // A black panel behind the grid (its heading, the character rows and DEL / OK), one row round, as wide as
            // the party list's name column (the lit name's bar ends there).
            int last = Cell(t, CellCount(t) - 1).Row;
            for (int r = GridTop(t) - 1; r <= last + 1; r++)
                Chrome.Clear(f, 0, r, OffTextColumns);
        }
        Chrome.Text(f, font, 1, GridTop(t), "TYPE, OR PICK BELOW:", Chrome.Grey);
        for (int k = 0; k < CellCount(t); k++)
        {
            var (c, r, label) = Cell(t, k);
            Chrome.Text(f, font, c, r, label, k == _selected ? Chrome.White : Chrome.Green);
            if (k == _selected)
                Chrome.Text(f, font, c - 1, r, ">", Chrome.Yellow);
        }
    }

    /// <summary>
    /// The party list as the program last drew it. LOADCHAR changes the current member without a redraw (START 0x1307
    /// runs at fixed points), and EXIT puts the player's pick (DS:4436) back, so while a script has changed it
    /// (DS:4430) the list still marks the player's pick (DOSBox-X s21: the Tyr temple's party walk, LOADCHAR 0…7 in
    /// ECL3 block 0 $AF56, leaves the first member white while its question waits).
    /// </summary>
    private bool _memberPicked;

    /// <summary>The area script the party list was last drawn in (a switch or a new area draws it again).</summary>
    private int _rosterScript = int.MinValue;

    /// <summary>The party's size when the list was last drawn.</summary>
    private int _rosterCount = -1;

    private void DrawRoster(IndexedFrame f, TextFont font)
    {
        var party = _game.Memory.Party;
        if (party is not { ChangedByScript: true })
            _memberPicked = false;
        int? shown = !_memberPicked && party is { ChangedByScript: true, Selected: { } pick } && party.Members.IndexOf(pick) is >= 0 and var i
            ? i : null;
        // LOADMON appends the monsters to the party list (DS:5D96), but the program draws the list (START 0x1307) only at
        // fixed points, none between LOADMON and the fight: DOSBox-X s29 (a vampire loaded by a step's script) shows the
        // six members through "A battle begins". START 0x1307 (read s60) walks DS:5D96 whole with no row limit, so a redraw
        // there would list them; none comes.
        var monsters = _game.Encounter.State.Monsters;
        // Where the program draws the list while exploring (D s39, GAME.OVR read): an area's entry and a script switch
        // (LOADFILES + LOADPIECES 0x1B27 or the loop's 0x40BE, the switch's end 0x402B), a member picked with Home / End
        // (0x23819 then 0x0767), DAMAGE (0x96DD), the camp's entry and the full-screen pages. Not a step (0x17438), a
        // turn or the area map (0x2EEF4), the view's rebuild (0x2DCF4) or text and pictures: a held name stays.
        // A change of the party's size: every path that adds or removes a member draws the list (LOADCHAR's NPC removal
        // 0x10E7, ADDNPC 0x3940, the camp's Drop 0x19234).
        if (_game.Vm.CurrentScript != _rosterScript || (party?.Members.Count ?? 0) != _rosterCount)
        {
            _rosterScript = _game.Vm.CurrentScript;
            _rosterCount = party?.Members.Count ?? 0;
            _player.ReleaseRosterNames();
        }
        // LOADCHAR changes the current member without a redraw (the list keeps the player's pick): only the pick shown
        // counts.
        _player.ReleaseRosterNamesIfPicked(shown is int s ? party!.Members[s] : party?.Current);
        // START's member pick drew the list with its pick lit (or none); it stays so until the next redraw.
        if (_player.RosterLitOverride(out var lit) && party is not null)
            shown = lit is null ? -1 : party.Members.IndexOf(lit);
        Chrome.PartyList(f, font, party, 17, shown, monsters.Count > 0 ? monsters.Contains : null, _player.RosterNameHeld,
            _player.RosterAsDrawn);
    }

    /// <summary>Two help lines in the text window, in the device used last (keys, pad buttons, or mouse gestures).</summary>
    private static void DrawHelp(IndexedFrame f, TextFont font, ActionInput input, bool overland = false)
    {
        var d = input.LastDevice;
        var b = input.Bindings;
        string L(GameAction a) => PromptLabels.For(b, a, d);
        string move;
        if (d == InputDevice.Mouse)
            move = "MOVE: CLICK THE VIEW";
        else
        {
            var four = new[] { L(GameAction.Forward), L(GameAction.TurnLeft), L(GameAction.TurnRight), L(GameAction.TurnAround) };
            move = four.SequenceEqual(["UP", "LEFT", "RIGHT", "DOWN"]) ? "MOVE: ARROW KEYS"
                : four.SequenceEqual(["DPAD UP", "DPAD LEFT", "DPAD RIGHT", "DPAD DOWN"]) ? "MOVE: DPAD OR LEFT STICK"
                : "MOVE: " + string.Join("/", four);
        }
        string area = d == InputDevice.Mouse ? "CLICK AREA" : L(GameAction.AreaMap);
        string controls = d == InputDevice.Mouse ? "CLICK HERE" : L(GameAction.Controls);
        Chrome.Text(f, font, 1, HelpRow - 1, Fit(overland ? move.Replace("MOVE", "TRAVEL", StringComparison.Ordinal)
            : move + "  MAP: " + area, 38), Chrome.Grey);
        string cmds = d == InputDevice.Mouse
            ? "COMMANDS: CLICK THE BOTTOM LINE"
            : $"SEARCH {L(GameAction.Search)} LOOK {L(GameAction.Look)} CAMP {L(GameAction.Encamp)}";
        Chrome.Text(f, font, 1, HelpRow, Fit(cmds, 38), Chrome.Grey);
        string viewCast = d == InputDevice.Mouse ? "" : $"  VIEW {L(GameAction.View)} CAST {L(GameAction.Cast)}";
        Chrome.Text(f, font, 1, HelpRow + 1, Fit("CONTROLS: " + controls + viewCast, 38), Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

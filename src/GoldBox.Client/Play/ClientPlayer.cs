using System.Globalization;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>
/// The Client's side of a running game, on the logic thread: the innermost ECL host (text, menus, input lines and the
/// opcodes whose effect is not read), the encounter screens, the stand-in fight, the loot, shop, temple and camp
/// screens (<see cref="VenueScreens"/>), the door menu. Every question goes
/// to the UI thread through <see cref="ScriptRunner.Ask"/>; text and pictures change state the UI draws while the
/// logic is parked.
/// </summary>
public sealed partial class ClientPlayer(ScriptRunner runner, Func<EclMemory> memory) : IEclHost, IEncounterUi, ICombatRunner, IAreaUi
{
    /// <summary>
    /// The program's text window (PRINT / PRINTCLR box, cursor, paging). It types its text while DS:4A00 is set
    /// (<see cref="EclMemory.TypesText"/>, <see cref="TypeDelay"/>), as START 0x77F8 does for every caller.
    /// </summary>
    public TextWindow Text
    {
        get
        {
            _text.Typed ??= TypeDelay;
            _text.Hang ??= HangInPrint;
            return _text;
        }
    }

    /// <summary>
    /// DOS's print never returns (TextWindow.PrintDos: a box narrower than one cell, which no caller passes; the
    /// 255-character hang of P + D s47 is fixed, s48, view3d.md "Text window"): the program keeps drawing for ever and
    /// takes no key. The game logic parks here for good
    /// (the window can still be closed). Off with <see cref="TypesText"/> (tests).
    /// </summary>
    private void HangInPrint()
    {
        if (!TypesText)
            return;
        while (true)
            runner.Ask(new DelayRequest(TimeSpan.FromHours(1)) { KeepCommandLine = true });
    }

    private readonly TextWindow _text = new();

    /// <summary>
    /// A full-screen window's text through START 0x77F8 (the party-destroyed and party-killed messages): shown as it
    /// grows and typed as <see cref="TypeDelay"/> says.
    /// </summary>
    private void TypesInto(TextWindow box)
    {
        ShowTyped(box);
        box.Typed = () =>
        {
            ShowTyped(box);
            TypeDelay();
        };
    }

    /// <summary>
    /// After each character the text routine draws (0x7737): when DS:4A00 is set (<see cref="EclMemory.TypesText"/>)
    /// the shell's pause (START 0x777B–0x778D; <see cref="ShellTiming.TypedCharacterMs"/>); speed 0
    /// waits nothing. Off with <see cref="TypesText"/> (tests). Paced over the run of characters (<see cref="PacedPause"/>).
    /// </summary>
    private void TypeDelay()
    {
        if (!TypesText || _atOnce)
            return;
        var m = memory();
        if (m.TypesText && m.GameSpeed > 0)
            _typing.Wait(TimeSpan.FromMilliseconds(ShellTiming.TypedCharacterMs(m.GameSpeed)), t => runner.Ask(new DelayRequest(t)
            {
                Chained = true,
                KeepCommandLine = true,
            }));
    }

    /// <summary>The typing delays' pace: a delay shorter than a frame does not take a whole frame each.</summary>
    private readonly PacedPause _typing = new();

    /// <summary>The typing pace's clock (<see cref="PacedPause.Clock"/>; the tests' own).</summary>
    public Func<TimeSpan> TypingClock { get => _typing.Clock; set => _typing.Clock = value; }

    /// <summary>The program's texts for the screens (our wordings until <see cref="Resources"/> are set).</summary>
    public ClientResources Resources { get; set; } = new();

    /// <summary>The game (set once it is built): its random generator and encounter host.</summary>
    public Func<GoldBox.Data.Por.PorGame?> Game { get; set; } = () => null;

    /// <summary>The 1992 features the module allows (the manifest's <c>features</c>, its chain applied; s205, backlog step
    /// 18c): the adventure menu's SAVE, the camp's FIX and LEVEL, rest memorising, the automap, weapon sets, characters
    /// from other modules. Everything allowed until the host sets the module's.</summary>
    public GoldBox.Data.Module.ModuleFeatures Features { get; set; } = GoldBox.Data.Module.ModuleFeatures.All;

    /// <summary>CLEARBOX blanked the picture window (1,1)–(15,15) until the next command, or the script switch's redraw (0x3FF5, <see cref="SwitchRedrawn"/>).</summary>
    public bool ViewBlanked { get; set; }

    private Dialog? _dialog;
    private Dialog Dialog => _dialog ??= new Dialog(runner.Ask, Text)
    {
        Members = prompt => PickCharacter(prompt) is int i && i >= 0 ? i : null, // WHO's pick (IShellUi.ChooseMember)
        SotsbMemberKeys = ArrowMemberKeys,
    };

    /// <summary>The shell's questions on this player's <see cref="Play.Dialog"/> (backlog step 18b merge step 1).</summary>
    public GoldBox.Core.Shell.IShellUi Shell => Dialog;

    /// <summary>What the 3D view shows instead of the walls while an encounter or picture is up (null = the view).</summary>
    public string[]? ViewOverlay
    {
        get => _viewOverlay;
        private set
        {
            _viewOverlay = value;
            PictureUndrawn = false;
            if (value is null)
                ViewPicture = null;
        }
    }

    private string[]? _viewOverlay;

    /// <summary>The encounter picture, sprite or portrait the view shows (drawn by <see cref="ViewPictures"/>; null = none).</summary>
    public ViewPicture? ViewPicture { get; private set; }

    /// <summary>
    /// The PIC frame a program loop holds on the screen (Curse's end-game <c>tpov_00ac:0b79</c>: its frames on its own
    /// clock, the last one left up), or null: the view's own animation picks it. Cleared by the next picture.
    /// </summary>
    public int? HeldPictureFrame { get; set; }

    /// <summary>Curse's spirit recolour ($4CFF), or null (<see cref="CotabRecolouredPicture"/>). Cleared by the next picture.</summary>
    public CotabRecolouredPicture? PictureRecolour { get; set; }

    /// <summary>Curse's closing fireworks over BIGPIC 122 while they run (<see cref="CotabFireworksSurface"/>), or null.</summary>
    public CotabFireworksSurface? Fireworks { get; set; }

    /// <summary>The close-up is drawn over (the big-picture draw <c>tpov_0110:087a</c> covers cell (3, 3)).</summary>
    public void PictureCovered()
    {
        ViewPicture = null;
        HeldPictureFrame = null;
        PictureRecolour = null;
    }

    /// <summary>A one-line message (the area loop's own, or a stand-in notice) shown on the first text row.</summary>
    public string? Notice { get; set; }

    /// <summary>Host calls that have no player-facing effect yet, for the log.</summary>
    public List<string> Log { get; } = [];

    /// <summary>
    /// The request is a menu of the program's menu routine 0x2CC8C: every word menu and vertical menu (the camp's,
    /// hall's, party menu's, venues', the ECL menus, yes/no 0x2D9A0, the press-enter lines) and the pages whose menu line
    /// it draws (the item lists 0x2D669 call it at 0x2D8AC, View 0x21AED and its Items page, the icon editor, Modify). Not: a plain key wait
    /// (the page prompt, GetKey), a text input, a pause, the fight's move and aim cursor.
    /// </summary>
    public static bool IsProgramMenu(PlayerRequest request) => request is ChoiceRequest or ListRequest or KeyRequest { AsMenu: true }
        or PartyMenuRequest or PickRequest or SheetRequest or CharacterPageRequest or IconRequest or ModifyRequest or HallMenuRequest
        or PageRequest;

    /// <summary>
    /// Every call of the menu routine 0x2CC8C ends with VM $4AFF := 0 (0x2CFA7–0x2CFAD, its only exit; no other writer
    /// in START.EXE or GAME.OVR): <see cref="GoldBox.Core.Ecl.EclMemory.MenuAnimates"/> is cleared after each program
    /// menu the player answers (<see cref="ScriptRunner.Answered"/>), not only the ECL menus and the command line.
    /// DOSBox-X (s42): after a hall Save (which sets the cell) the hall's next menu ran before Begin, and the step's HMENU
    /// over PICTURE 2 after Begin stayed still.
    /// </summary>
    public void MenuEnded(PlayerRequest request)
    {
        // Curse's menu routine tpov_0104:03d8 clears $4CFF when a key is chosen (:07b7): the recolour stops there.
        if (IsProgramMenu(request) && Game() is { } cg && IsCotab() && cg.Memory.Read(RecolourCell) != 0)
        {
            cg.Memory.Write(RecolourCell, 0);
            if (PictureRecolour is { } rc)
                rc.Frozen = true;
        }
        if (IsProgramMenu(request) && Game() is { } g)
            g.Memory.MenuAnimates = false;
    }

    /// <summary>
    /// The menu routine 0x2CC8C draws the frame table at cell (3, 3) on every pass while VM $4AFF ≠ 0 and a picture is
    /// loaded (DS:6ABF > 0; 0x2CD5D–0x2CD9B), without waiting for the frames' delays (0x2CDD6), over whatever page is
    /// up. DOSBox-X (s43, a step's PICTURE 2 then PROGRAM 0): after a hall Save the hall's next menu drew the frames
    /// over its page; after a camp Save the quit question's yes/no ran the camp picture's frames on every pass (the camp
    /// menu after it held them 0.22 s again). A horizontal menu gets <see cref="ChoiceRequest.EveryPass"/> (and animates);
    /// the hall's menu leaves the picture on its page (<see cref="HallState.PictureOver"/>), a shop's or temple's in its
    /// view box (<see cref="VenuePictureOver"/>); the press-enter menu of the summary or NPC share window draws it over
    /// the window (<see cref="KeyRequest.EveryPass"/>). DOSBox-X (s44, a start-up Load whose vector 4 runs PICTURE 2 and
    /// then a shop, a temple, a COMBAT with no monsters or a VMENU): each first menu drew the frames on every pass. The
    /// other page menus (the item lists, View, Modify) are never the first menu after a Save or a Load in v1.3
    /// (training.md "The picture under $4AFF on other pages").
    /// </summary>
    public PlayerRequest MenuAsked(PlayerRequest request)
    {
        // Curse's menu routine with $4CFF ≠ 0 (tpov_0104:0511): a recoloured draw on every pass, each pass that draw's
        // machine time (the spirit's, CotabEndGame.SpiritPassTime; scaled by the QoL animation speed as a loop's hold).
        if (IsProgramMenu(request) && PictureRecolour is { Stepped: true, Frozen: false } rc && IsCotab()
            && Game() is { } cg && cg.Memory.Read(RecolourCell) != 0)
            rc.StartPasses(CotabEndGame.SpiritPassTime * (AnimationTiming.LoopHold(100, runner.AnimationSpeed) / 100));
        if (!IsProgramMenu(request) || Game() is not { } g || !g.Memory.MenuAnimates || !FramesLoaded)
            return request;
        switch (request)
        {
            case ChoiceRequest { EveryPass: false } c:
                if (Interface == Venue.Shop)
                    VenuePictureOver = true;
                return c with { Animates = true, EveryPass = true };
            case ChoiceRequest c:
                if (Interface == Venue.Shop)
                    VenuePictureOver = true;
                return c;
            case HallMenuRequest m:
                if (Hall is { } hall)
                    hall.PictureOver = HallPicture.Whole;
                return m with { EveryPass = true };
            case KeyRequest { AsMenu: true, EveryPass: false } k:
                return k with { EveryPass = true };
            default:
                return request;
        }
    }

    /// <summary>
    /// A picture is in the frame table DS:6ABE (loaded by 0x2E170: PICTURE, START 0x3379's camp and loot pictures) as
    /// far as the Client follows it: the camp's or loot's picture, or a script picture until the view is drawn again
    /// (the program frees the table at the command line's end, 0x17746). A block missing from the current disk leaves
    /// the program's table empty (0x2E24B; DOSBox-X s43: PICTURE 2 after the hall had set disk 3, nothing drawn); the
    /// Client keeps the picture and finds nothing to draw, the same screen.
    /// </summary>
    private bool FramesLoaded => Camping || (Interface == Venue.Loot && LootDrawn)
        || (ViewPicture is { Kind: ViewPictureKind.Picture } p && !ReferenceEquals(p, _freedPicture));

    /// <summary>
    /// The script picture the fight start freed (0xE402 frees the frame table DS:6ABE first, 0xE40D): no menu of the
    /// fight or after it draws it, even with $4AFF set (DOSBox-X s44: a start-up Load's vector 4 with PICTURE 2 and a
    /// COMBAT, the combat menu without it). A picture loaded later is another one.
    /// </summary>
    private ViewPicture? _freedPicture;

    /// <summary>
    /// A shop's or temple's first menu with $4AFF set drew the loaded picture in the view box (<see cref="MenuAsked"/>);
    /// its last frame stays until the loop draws its screen again (<see cref="TradeContext.VenueRedrawn"/>). DOSBox-X
    /// (s44): PICTURE 2 ran in the box under the shop's menu, stayed after Pool and was gone after View's exit.
    /// </summary>
    public bool VenuePictureOver { get; private set; }

    /// <summary>
    /// The loot menu drew its screen (START 0x3379 case 6 at 0x644B): the chest is in the frame table and the view box.
    /// Before it (the NPC share window and the summary) the table still holds what was loaded before the COMBAT.
    /// </summary>
    public bool LootDrawn { get; private set; }

    private int Choose(string? prompt, IReadOnlyList<string> items, bool vertical = false, int? cancel = null,
        bool animates = false, int? listRow = null, bool scriptText = false,
        ListPaging? paging = null, bool partySelect = false, bool sotsbMembers = false, bool cotabOverland = false)
    {
        // The menu routine 0x2CC8C also animates while VM $4AFF is not 0, and clears it at its end (AreaLoop.MenuAnimateCell).
        var mem = memory();
        bool everyPass = mem.MenuAnimates && FramesLoaded;
        animates |= everyPass;
        try
        {
            return runner.Ask(new ChoiceRequest(prompt, items, vertical, cancel)
                {
                    Animates = animates, EveryPass = everyPass, ListRow = listRow, Paging = paging, ScriptText = scriptText,
                    PartySelect = partySelect, ExtendedKeysPickFirst = partySelect, CotabOverlandHelper = cotabOverland,
                }.SotsbMembers(sotsbMembers))
                is int i ? i : 0;
        }
        finally
        {
            mem.MenuAnimates = false;
        }
    }

    /// <summary>
    /// DS:84E1, the picture animation's arm (<see cref="EclMemory.PictureArmed"/>; set by the step's pass 0x4223 and by
    /// PICTURE 255's redraw 0x1684, cleared by a head + body load 0x79E7 / 0x7B77). It is kept across a load in the
    /// game: the program's Load does not touch it (the Client carries it into the loaded game).
    /// </summary>
    public bool PictureArmed
    {
        get => memory().PictureArmed;
        set => memory().PictureArmed = value;
    }

    /// <summary>The text window types its text while DS:4A00 is set (<see cref="TypeDelay"/>); off only in tests that step through scripts.</summary>
    public bool TypesText { get; set; } = true;

    /// <summary>
    /// HMENU's and ENCMENU's animate flag: DS:84E0 and DS:84E1 (0x1E9E–0x1EB2, 0x2D8D–0x2DA1). Only over a PIC
    /// picture: with DS:84E0 still set under a sprite (PICTURE off the 3D view, PICTURE 255 there, then an encounter
    /// draw at a distance; read s173) the program plays its frame table, which then holds the sprite's distance frames,
    /// at cell (3, 3), a frame a pass (delay 0): an original bug (original-bugs.md), the Client keeps the sprite still.
    /// No shipped script takes that path (s173 scan with ecl.py over every block of PoR, Curse and SotSB: the five
    /// PICTURE 255 → SETUPMON at a distance runs are all in 3D-view blocks, where PICTURE 255 redraws and clears 84E0).
    /// </summary>
    private bool CloseUpAnimates => memory().PictureShown && PictureArmed && ViewPicture is { Kind: ViewPictureKind.Picture };

    /// <summary>A notice the player must acknowledge (stand-ins for screens not built yet).</summary>
    private void Acknowledge(string text)
    {
        PrintAtOnce(text);
        runner.Ask(new KeyRequest());
    }

    /// <summary>A notice in our words (not the program's text routine): shown at once, never typed.</summary>
    private void PrintAtOnce(string text)
    {
        _atOnce = true;
        try
        {
            Text.Print(text, clear: true, colour: 14);
        }
        finally
        {
            _atOnce = false;
        }
    }

    private bool _atOnce;

    /// <summary>The text window waits for a key when a page is full (START.EXE 0x7A12).</summary>
    public void InstallPaging() => Text.Pause = () =>
    {
        _pagePrompted = true;
        runner.Ask(new KeyRequest { PagePrompt = true });
    };

    /// <summary>Something else was drawn on the bottom row since the last page prompt.</summary>
    public void ForgetPagePrompt() => _pagePrompted = false;

    /// <summary>
    /// The text window's page prompt is still on the bottom row: its key wait (START 0x7A12, Amiga hunk 25 +0x1200) does
    /// not blank the row afterwards, so the prompt stays under the text that follows until a menu, key line or the
    /// command line draws there (DOSBox-X s22: the DAMAGE wipe's pause; FS-UAE s45: the party-killed window typed over it).
    /// </summary>
    public bool PagePromptStands => _pagePrompted;

    /// <summary>
    /// The position line was blanked by a DAMAGE line and not drawn again yet. Clearing it is a draw of the line (each
    /// site is one of the program's draw points of START 0x34AB): the line is taken then (<see cref="DrawnPositionLine"/>).
    /// </summary>
    public bool PositionLineErased
    {
        get => _positionLineErased;
        set
        {
            _positionLineErased = value;
            if (!value)
                PositionLineNow();
        }
    }
    private bool _positionLineErased;

    /// <summary>
    /// The position line as the program last drew it (START 0x34AB), taken through <see cref="PositionLineSource"/> at
    /// each draw point: the explore screen shows it while a command runs, so a script's later writes to the position or
    /// the clock show only at the next draw. DOSBox-X and FS-UAE s68: block 26's recovery path puts the party on 7,17,
    /// redraws (CALL $2C90), then moves it to 6,16 and calls $2C90 again with no redraw flag up, so the pyramid's
    /// question stands under "20,17"; the Client had shown the live "19,16".
    /// </summary>
    public string? DrawnPositionLine { get; private set; }

    /// <summary>The position line's text now (set by the explore screen).</summary>
    public Func<string>? PositionLineSource { get; set; }

    /// <summary>The game <see cref="DrawnPositionLine"/> was taken from (the explore screen of another game takes the
    /// line anew).</summary>
    public object? PositionLineGame { get; set; }

    /// <summary>The program drew the position line now (<see cref="DrawnPositionLine"/>).</summary>
    public void PositionLineNow() => DrawnPositionLine = PositionLineSource?.Invoke();

    /// <summary>The text window's page prompt was shown (it stays on the bottom line until something else is drawn there).</summary>
    private bool _pagePrompted;

    // ---- Text ----------------------------------------------------------------------------------------------------
    /// <summary>
    /// PRINT / PRINTCLR (GAME.OVR 0x174F): PRINTCLR starts at column 1, row 17 and blanks the box; colour 10. The
    /// handler sets DS:4A00 = 1 (0x1763) before the text and 0 after it (0x17DC; the VM sets
    /// <see cref="EclMemory.TypesText"/>), so the text is typed out: Delay(DS:49E2 × 10) ms after each character
    /// (START 0x777B).
    /// </summary>
    public void Print(string text, bool clearFirst)
    {
        if (clearFirst)
            Text.Home();
        Text.Print(text, clearFirst, ScriptTextColour?.Invoke() ?? TextWindow.ScriptColour);
        Journal.Printed(text, clearFirst);
        Quests.Printed(text);
    }
    public void PrintReturn()
    {
        Text.NewLine();
        Journal.NewLine();
    }

    /// <summary>QoL JOURNAL: the entries the script texts name (<see cref="JournalLog"/>; records only while the option is on).</summary>
    public JournalLog Journal { get; } = new();

    /// <summary>
    /// CLEARBOX (0x385A): blanks the picture window, cells (1, 1)–(15, 15) (START 0x7E63, 0x386D), not the text box,
    /// and sets DS:84DE (0x3872), which sends the next PROTECT below row 13 into the window.
    /// </summary>
    public void ClearBox()
    {
        if (IsCotab())
        {
            ClearBoxCotab(GoldBox.Core.Explore.CotabPictures.ClearBox(memory()));
            return;
        }
        if (IsSotsb() || IsCok())
        {
            // CoK's tpov_003e:3063 is the same on its cells (DS:4B4E := 0, the frame not with DS:4B4B; read s227).
            // SotSB's CLEARBOX tpov_0050:318c (SotsbPictures.ClearBox): Curse's layout; the set's frame not in the demo.
            ClearBoxCotab(GoldBox.Core.Explore.SotsbPictures.ClearBox(memory(), Game()?.Vm.NewGameAlternate ?? false));
            return;
        }
        ViewBlanked = true;
        ViewGlyphs = [];
        _windowCleared = true;
    }

    /// <summary>
    /// EXIT's display part (0xD4D–0xE31; also PROGRAM 9's end): with DS:84E2 set (a PROTECT went into the cleared
    /// window) two windows are drawn, (1, 1)–(15, 15) and, in the 3D view ($49E6 ≠ 0), (3, 3)–(13, 13) (START 0x41F8: a
    /// blank inside and a frame; no key wait), so the runes are gone; then the cursor goes to column 1, row 17 and
    /// DS:84DE and DS:84E2 are cleared. The Client's window stays blank until the next command's redraw.
    /// </summary>
    public void TextHome()
    {
        if (_glyphsInWindow)
        {
            ViewGlyphs = [];
            // The window (1, 1)–(15, 15) is drawn with its frame, cells 0–16 of rows 0 and 16 and columns 0 and 16.
            ScreenGlyphs = [.. ScreenGlyphs.Where(g => g.Col > 16 || g.Row > 16)];
        }
        _glyphsInWindow = false;
        _windowCleared = false;
        Text.Home();
    }

    /// <summary>
    /// Curse's CLEARBOX (<c>tpov_003c:2d38</c>, <see cref="GoldBox.Core.Explore.CotabPictures.ClearBox"/>): the area's 3D
    /// layout with its gold view box, party list and position line, also on the overland (script 80's town entry:
    /// CLEARBOX, then PICTURE 80; DOSBox-X s116, save at script 80 with $4C9C = 1: the town screen); the text window
    /// cleared (<c>root:1330</c> clears rows 1–22); the view's inside blank, or the loaded set's first frame at (3, 3)
    /// (a PIC, or an encounter's sprite set: <see cref="ViewPictureKind.SpriteSetFrame"/>).
    /// </summary>
    private void ClearBoxCotab((string File, byte Id)? pic)
    {
        // tpov_003c:2d38 draws the party list (tpov_00ed:0798) and the position line (:2b66) from memory now; both
        // return at once while DS:4FD3 = 3. DOSBox-X s132, the demo's page after its fight (SAVE 1 → $4BE6 makes the
        // mode 4, then CLEARBOX): the dead member's 0 HP in red and the fight's clock and facing.
        // SotSB: the party list tpov_0151:07c4 also in mode 3 while $4C38 is set (SotsbPictures.PartyListDrawn).
        // CoK's tpov_00e6:07ba tests the same cell (DS:4B28 + 0x270; read s227).
        bool sotsb = IsSotsb() || IsCok();
        if (sotsb ? GoldBox.Core.Explore.SotsbPictures.PartyListDrawn(memory()) : memory().GameMode != 3)
            ReleaseRosterNames();
        if (memory().GameMode != 3)
            PositionLineNow();
        Text.Clear();
        ViewGlyphs = [];
        if (pic is { File: GoldBox.Core.Explore.CotabPictures.PicFile, Id: var id })
            ShowPicture(id, null);
        else if (pic is { Id: var sprite })
        {
            // An encounter's sprite set left in DS:7246: its first frame, unmasked, at the box's corner.
            HeldPictureFrame = null;
            PictureRecolour = null;
            ViewBlanked = true; // the layout's blank box under it
            ViewOverlay = null;
            ViewPicture = new ViewPicture(ViewPictureKind.SpriteSetFrame, sprite, null, 0, memory().Disk);
        }
        else
        {
            ViewOverlay = null;
            if (ViewPicture is { Kind: ViewPictureKind.SpriteSetFrame })
                ViewPicture = null; // an earlier CLEARBOX's sprite frame: the set is gone
            ViewBlanked = true; // the inside of the gold box stays blank until a picture or the view's redraw
        }
    }

    /// <summary>DS:84DE: CLEARBOX ran since the last EXIT (0x3872; cleared by EXIT 0xE31 and the start-up 0xE9EF).</summary>
    private bool _windowCleared;

    /// <summary>DS:84E2: a PROTECT moved into the cleared window (0x3C17); EXIT then redraws it (0xD4D), the script init clears it (0x7696).</summary>
    private bool _glyphsInWindow;

    /// <summary>
    /// Glyph cells PROTECT drew in the picture window (cells 1–15), as (column, row, raw glyph character): drawn over
    /// the blank window while <see cref="ViewBlanked"/> holds. A new CLEARBOX or EXIT's redraw removes them.
    /// </summary>
    public (int Col, int Row, char Glyph)[] ViewGlyphs { get; private set; } = [];

    /// <summary>
    /// Glyph cells PROTECT drew outside the text box (rows 17–22, columns 1–39) and the picture window (cells 1–15):
    /// the frame rows 16 and 23, the frame columns, the party list's side of rows 0–15, and row 24 (P, s30; no v1.3
    /// script draws there). They are pixels in the program: they stay until something draws over them. Row 24: the
    /// next menu (0x2CC8C fills the row from its line's end to column 39 with blanks, 0x2CC16–0x2CC41), message (START
    /// 0x2233 clears the row) or prompt (<see cref="BottomRowDrawn"/>); cells 0–16 of rows 0–16: EXIT's window redraw
    /// (<see cref="TextHome"/>). When the program draws the other frame cells again (a full-screen redraw, START
    /// 0x3379, 28 callers) is not followed: no v1.3 script draws outside the text box and the window (ecl-format.md
    /// PROTECT, the 12 uses), so only a module's own script meets it; the Client keeps them until the next area
    /// command (<see cref="CommandRedrawn"/>).
    /// </summary>
    public (int Col, int Row, char Glyph)[] ScreenGlyphs { get; private set; } = [];

    /// <summary>Something was drawn on row 24 (a menu, a message, a prompt): the glyphs there are gone.</summary>
    public void BottomRowDrawn()
    {
        if (ScreenGlyphs.Any(g => g.Row == 24))
            ScreenGlyphs = [.. ScreenGlyphs.Where(g => g.Row != 24)];
    }

    /// <summary>An area command's redraw: the glyphs left on the frame and the bottom row are gone (see <see cref="ScreenGlyphs"/>).</summary>
    public void CommandRedrawn() => ScreenGlyphs = [];

    /// <summary>
    /// PROTECT (GAME.OVR 0x3BC3): one line of raw glyphs at the text cursor DS:5E24 / 5E25. When CLEARBOX ran
    /// (DS:84DE) and the row is above 13, the cursor first goes to column 2, row 5 (inside the cleared window) and
    /// DS:84E2 := 1. Each glyph is drawn through the glyph routine with its flag clear (START 0x726F: the byte is the
    /// glyph number in the text font, colour 15; columns above 39 or rows above 24 are not drawn) and the column moves
    /// on; at the end the row goes down one, the column stays (an empty line moves the row too). The glyphs go into the
    /// text box when the cursor is in rows 17–22 (a later clear of the box removes them), into the picture window
    /// in rows 1–15 and anywhere else into <see cref="ScreenGlyphs"/> (rows 16, 23, 24 and the frame; P, s30).
    /// </summary>
    public void DrawGlyphs(ushort address, IReadOnlyList<byte> glyphs)
    {
        int col = Text.Column, row = Text.Row;
        if (_windowCleared && row > 13)
        {
            (col, row) = (2, 5);
            _glyphsInWindow = true;
        }
        var inWindow = new List<(int, int, char)>(ViewGlyphs);
        var elsewhere = new List<(int, int, char)>(ScreenGlyphs);
        foreach (var g in glyphs)
        {
            char ch = TextFont.RawGlyph(g);
            if (col <= 39 && row <= 24)
            {
                if (row is >= TextWindow.Top and <= TextWindow.Bottom && col >= TextWindow.Left)
                    Text.Put(row, col, ch.ToString(), 15);
                else if (row is >= 1 and <= 15 && col is >= 1 and <= 15)
                {
                    inWindow.RemoveAll(c => c.Item1 == col && c.Item2 == row);
                    inWindow.Add((col, row, ch));
                }
                else
                {
                    elsewhere.RemoveAll(c => c.Item1 == col && c.Item2 == row);
                    elsewhere.Add((col, row, ch));
                }
            }
            col = (col + 1) & 0xFF; // DS:5E24 is a byte
        }
        ViewGlyphs = [.. inWindow];
        ScreenGlyphs = [.. elsewhere];
        Text.MoveTo(col, row + 1);
    }

    /// <summary>
    /// DELAY (and the land's recovery's PauseOnly): the message pause at the game speed DS:49E2
    /// (<see cref="EclMemory.GameSpeed"/>, <see cref="ShellTiming.Message"/>); speed 0 does not wait.
    /// </summary>
    public void Delay()
    {
        // Death Knights' DELAY tpov_002f:1c90 waits 600 ms at every game speed.
        var wait = memory().Profile.Name == GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110Name ? TimeSpan.FromMilliseconds(600)
            : ShellTiming.Message(memory().GameSpeed);
        if (wait > TimeSpan.Zero)
            runner.Ask(new DelayRequest(wait));
    }

    /// <summary>
    /// SotSB ADD EP's message (<c>tpov_0050:37f4</c>, read s173): the text window (1, 17)–(38, 22) cleared and the line
    /// printed in colour 10 by <c>root:58b9</c> (not typed out), then the game-speed hold <c>root:5ff7</c> (as
    /// <see cref="Delay"/>). No key is asked.
    /// </summary>
    public void ExperienceMessage(string? memberName)
    {
        var t = Resources.CombatTexts;
        string text = memberName is null ? t.Effect(SotsbEffectTexts.XpParty)
            : t.Effect(SotsbEffectTexts.XpMember) + memberName + t.Effect(SotsbEffectTexts.XpMemberEnd);
        ExperienceLine(text);
    }

    /// <summary>Gateway's (<c>tpov_0040:3767</c>): the same place and pause, with the amount.</summary>
    public void ExperienceMessage(string? memberName, int amount)
    {
        var t = Resources.CombatTexts;
        string who = memberName is null ? t.Effect("Gtsf.0040.3719") : t.Effect("Gtsf.0040.374e") + memberName + t.Effect("Gtsf.0040.375f");
        ExperienceLine(who + amount.ToString(System.Globalization.CultureInfo.InvariantCulture) + t.Effect("Gtsf.0040.373a"));
    }

    private void ExperienceLine(string text)
    {
        Text.Home();
        Text.Print(text, clear: true);
        Delay();
    }

    // ---- Menus and input -----------------------------------------------------------------------------------------
    /// <summary>
    /// VMENU (GAME.OVR 0x1C4E, read s43): the cursor to (1, 17) (0x1CCE), the prompt through START 0x77F8 into the box
    /// (1, 17)–(38, 22) with clear, colour 10 (0x1CD8–0x1CF0; typed only while DS:4A00 stands, as every 0x77F8 text),
    /// then the list routine 0x2D669 (through 0x8C5B, 0x1D99) with the window from row DS:5E25 + 1 to row 22, columns
    /// 1–38, colours 13 / 10 / 15, keypad flag 1, an empty prompt and word and no Exit, the position 0 (0x1D51). After
    /// the pick the box is blanked (START 0x7E63 through 0709:0DD3, 0x1DC2) and the cursor stays after the prompt
    /// (DOSBox-X s43: a PRINT after the menu went on at the prompt's end). A list longer than its window (no v1.3
    /// VMENU has one: at most 5 rows with the prompt) pages with the routine's Next / Prev (read and seen in DOSBox-X
    /// s44, scratch saves; the words as the spell lists', <see cref="CampScreens.Paging"/>): the screen's
    /// <c>ExploreScreen.ListAnswer</c>. Escape picks the highlighted entry too (VMENU stores the position, 0x1D9E).
    /// </summary>
    public ushort VerticalMenu(string prompt, IReadOnlyList<string> choices)
    {
        Text.Home();
        Text.Print(prompt, clear: true);
        int first = Math.Min(Text.Row + 1, TextWindow.Bottom);
        var words = Resources.CombatTexts.Words(CombatMsg.AimNextPrevManual);
        var paging = new ListPaging(words.ElementAtOrDefault(0) ?? "NEXT", words.ElementAtOrDefault(1) ?? "PREV",
            TextWindow.Bottom - first + 1, 0);
        int pick = Choose(null, Upper(choices), vertical: true, listRow: first, scriptText: true, paging: paging);
        Text.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        return (ushort)pick;
    }
    /// <summary>
    /// HMENU's menu is the menu helper (PoR 0x8B57, Curse <c>tpov_004c:17aa</c>, the same code): the menu routine with
    /// the extended-key flag; an extended key goes to the party selection (0x23819 / <c>tpov_00af:32cf</c>: Home / End,
    /// any other the first member), the party list is drawn again and the menu runs again. DOSBox-X s120 (Curse, the
    /// press-enter line after a text): End lights the next member. The Client's own keys keep their meaning
    /// (<see cref="ChoiceRequest.ExtendedKeysPickFirst"/>). The Amiga's helper (hunk 4 +0x1910) is the same loop: a
    /// digit the menu routine returns with the keypad flag goes to hunk 10 +0x6A40 ('7' the previous member, '1' the
    /// next, wrapping; any other digit the first) and the menu again; under the Amiga art the keys are left Shift /
    /// left Alt (<c>ActionInput.AmigaKeys</c>).
    /// </summary>
    public ushort HorizontalMenu(IReadOnlyList<string> choices)
    {
        string[] items = [.. Upper(OneWordSwap(choices)).Select(s => s)];
        return (ushort)MenuHelperLoop(keys => Choose(null, items, animates: CloseUpAnimates,
            partySelect: true, sotsbMembers: keys.Sotsb, cotabOverland: keys.CotabOverland));
    }

    /// <summary>
    /// The menu helper's loop (PoR 0x8B57, Curse <c>tpov_004c:17aa</c>, SotSB <c>tpov_007d:193e</c>): an extended key
    /// runs the party selection and the menu again. Its ECL callers are HMENU, ENCMENU and PARLEY (SotSB
    /// <c>tpov_0050:1183</c> / <c>:2511</c> / <c>:2c0e</c>, Curse <c>tpov_003c:10b4</c> / <c>:20bd</c> / <c>:27b7</c>;
    /// read s160). SotSB's pick <c>tpov_0100:39ae</c>: Up / Down the previous / next member, any other extended key the
    /// head. Under the Amiga art SotSB's helper <c>h0:11510</c> goes to the pick <c>h0:24b6a</c> (read s162,
    /// <see cref="PartySelection.SelectSotsbAmiga"/>): Up / keypad 8 / 7 the previous member, Down / keypad 2 / 1 the next
    /// (both wrap, as DOS's), no key the head (<c>ExploreScreen.AmigaSotsbMemberAnswer</c>). Curse's Amiga helper
    /// <c>h0:d74c</c> (read s163, docs/re/cotab-amiga-art.md section 7) sends flagged keys to the pick <c>h0:237a2</c>, DOS's
    /// shape (0x85 next, 0x87 previous, any other code the head), and only the keypad gives them
    /// (<c>ExploreScreen.CotabAmigaMemberAnswer</c>); in game mode 3 (the overland) it reads the menu through
    /// <c>h0:29300</c> and has no pick at all (<see cref="ChoiceRequest.CotabOverlandHelper"/>).
    /// </summary>
    private int MenuHelperLoop(Func<HelperKeys, int> choose)
    {
        while (true)
        {
            bool sotsb = ArrowMemberKeys();
            int a = choose(new HelperKeys(sotsb, !sotsb && IsCotab() && memory().GameMode == 3));
            if (a is not (ChoiceRequest.PreviousMember or ChoiceRequest.NextMember or ChoiceRequest.FirstMember))
                return a;
            if (a == ChoiceRequest.FirstMember && Game()?.Kit is { Dkk: true })
                continue; // Death Knights' pick tpov_0092:2bb2 knows Up and Down only
            // Death Knights tpov_0041:1631 picks a member only while $4CF7 is 1 and the game mode is not 3; else the menu runs again.
            if (memory() is { Profile.Name: GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110Name } dk && !PartySelection.DkkMenuPicks(dk))
                continue;
            if (memory().Party is { Members.Count: > 0 } sp && sotsb)
                PartySelection.SelectSotsb(sp, a switch
                {
                    ChoiceRequest.PreviousMember => PartySelection.SotsbUp,
                    ChoiceRequest.NextMember => PartySelection.SotsbDown,
                    _ => (byte)0,
                });
            else if (memory().Party is { Members.Count: > 0 } party)
                PartySelection.Select(party, a switch
                {
                    ChoiceRequest.PreviousMember => PartySelection.Home,
                    ChoiceRequest.NextMember => PartySelection.End,
                    _ => (byte)0,
                });
        }
    }

    /// <summary>The member keys a menu helper's menu takes (<see cref="MenuHelperLoop"/>): SotSB's, or Curse's in game
    /// mode 3 (<see cref="ChoiceRequest.CotabOverlandHelper"/>, applied under the Amiga keys).</summary>
    private readonly record struct HelperKeys(bool Sotsb, bool CotabOverland);

    /// <summary>
    /// HMENU (GAME.OVR 0x1E17, read s21): a menu of one word that equals the code string at 0x1DCB (exact compare,
    /// 0x1E76) is shown with the string at 0x1DF0 instead (0x1E8B), when the count operand is 1. DOSBox-X (s21, the
    /// harbor master in New Phlan) shows the second. Both are read from the player's program; without them nothing is
    /// swapped.
    /// </summary>
    private IReadOnlyList<string> OneWordSwap(IReadOnlyList<string> choices) =>
        choices.Count == 1 && Resources.Texts.FromFiles(Msg.HmenuButton) is { Length: > 0 } button
            && Resources.Texts.FromFiles(Msg.HmenuEnter) is { Length: > 0 } enter
            && string.Equals(choices[0], button, StringComparison.Ordinal)
            ? [enter]
            : choices;

    /// <summary>The line of a one-word menu is the program's own key line (HMENU's swapped word above, Death Knights'
    /// WAITKEY line), not a script's.</summary>
    public bool IsKeyLine(string line) =>
        new[] { Msg.HmenuEnter, Msg.HmenuButton }.Any(m =>
            Resources.Texts.FromFiles(m) is { Length: > 0 } own && string.Equals(own, line, StringComparison.OrdinalIgnoreCase));

    private static string[] Upper(IReadOnlyList<string> s) => [.. s.Select(c => c.ToUpperInvariant())];

    public int InputNumber()
    {
        // INPUTNUM (0x1697): the line input with an empty prompt (0x16B9) and 6 characters (START 0x7C1F).
        var request = new TextRequest("", true, 6) { ScriptInput = true };
        // DOS (START 0x7BF6, s52 under emulation): asked again until Val takes the line and the value is 0..65536
        // (an empty line too); the answer is its low word (DosLineInput.Number).
        while (true)
        {
            // A new request each time: the screens start a line afresh only for another request (the program's
            // 0x7A73 starts every line empty; the same one kept the refused text, s55).
            if (runner.Ask(request with { }) is not string line)
                return 0;
            if (DosLineInput.Number(line) is { } v)
                return v;
        }
    }

    /// <summary>INPUTSTR's line: the line input (the VM upper-cases it).</summary>
    public string InputString() =>
        runner.Ask(new TextRequest("", false, 40) { ScriptInput = true }) as string ?? "";

    /// <summary>WHO through the default host path (not used: <see cref="PickCharacter"/> answers).</summary>
    public void Who(string prompt)
    {
        if (PickCharacter(prompt) is { } i && i >= 0 && memory().Party is { } party)
            party.CurrentIndex = i;
    }

    /// <summary>
    /// WHO (GAME.OVR 0x3879, read s44): the operands, the text box (1, 17)–(38, 22) blanked (START 0x7E63 through
    /// 0709:0DD3; the cursor stays), then START's member pick 0x37E8 (00BA:2C48) with the prompt (string slot 1) and
    /// the Exit flag 0 on DS:5D92 itself: row 24 the prompt in colour 13 and "Select" alone, the party list drawn with
    /// the pick lit, Home / End move it (<see cref="MemberPick"/>). Escape clears the pick and the loop goes on; Select
    /// or Return then leaves nobody current (<see cref="IEclHost.NoCharacter"/>). CoK's WHO <c>tpov_003e:30b6</c> runs
    /// SotSB's pick (<see cref="TradeContext.CokMemberPick"/>): Down / Up move it and Escape does nothing.
    /// </summary>
    public int? PickCharacter(string prompt)
    {
        var party = memory().Party;
        if (party is null || party.Members.Count == 0 || Trade(null) is not { } t)
            return null;
        Text.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        var pick = MemberPick.Run(t, prompt.ToUpperInvariant(), party.Current, Resources.SelectMenu ?? "Select", who: true);
        return pick is null ? IEclHost.NoCharacter : party.Members.IndexOf(pick);
    }

    public ushort Parley(ushort haughty, ushort sly, ushort nice, ushort meek, ushort abusive) => 0; // EncounterHost answers
    public ushort? EncounterMenu(EclEncounterMenu menu) => null;                                       // EncounterHost answers

    // ---- Opcodes the encounter host or the VM answers ------------------------------------------------------------
    // LOADCHAR, CHKPARTY, ROB, DAMAGE and ADDNPC run in the VM's EclPartyRules (PoR, Curse, SotSB); the VM calls these
    // hooks only with no party attached (EclVm.PartyRulesFor), which play never meets: every game start and load of
    // the three games attaches one, empty or not (PorGame, CotabNewGame, the Curse and SotSB save loaders); only
    // replays, tools and a save document without a party list run without one (s171).
    public void LoadCharacter(ushort index) => Log.Add($"LOADCHAR {index}: no party attached");
    public void LoadMonster(ushort monster, ushort count, ushort picture) { }
    public void SetupMonster(ushort monster, ushort distance, ushort picture) { }
    public void Approach() { }
    public void ClearMonsters() { }
    public ushort PartyStrength() => 0;
    public EclPartyCheck CheckParty(ushort field, ushort effect)
    {
        Log.Add($"CHKPARTY {field} {effect}: no party attached, answered 0");
        return default;
    }
    public void Combat() { }
    public void Treasure(IReadOnlyList<ushort> values) { }
    public void Rob(ushort wholeParty, ushort moneyPercent, ushort itemChance) => Log.Add($"ROB {wholeParty} {moneyPercent} {itemChance}: no party attached");
    public void Damage(ushort attack, ushort dice, ushort sides, ushort bonus, ushort extra) =>
        Log.Add($"DAMAGE {attack} {dice}d{sides}+{bonus} {extra}: no party attached");
    public void SpriteOff() { }
    public bool FindItem(ushort item) => false;
    public void AddNpc(ushort monster, ushort morale) => Log.Add($"ADDNPC {monster} {morale}: no party attached");
    public (ushort Slot, ushort Character)? Spell(ushort spell) => null;
    public void Picture(ushort picture) { }
    public void LoadMap(int map) { }
    public void LoadOutdoorPicture() => Log.Add("outdoor big picture (LOADFILES; Curse: also after a fight)");
    /// <summary>The wall sets: the program's cache the save copies is <see cref="GoldBox.Data.Por.PorViewArt.WallCache"/>.</summary>
    public void LoadWallSet(int slot, int? set) { }
    public void Clock(ushort minutes) { }
    /// <summary>Curse's CALL id of the picture's next frame and hold (see <see cref="Call"/>).</summary>
    public const ushort CallPictureFrame = 0x6803;
    /// <summary>Curse's CALL id of the sound picked by $03DE (see <see cref="Call"/>).</summary>
    public const ushort CallCotabSound = 0xB200;
    /// <summary>SotSB's CALL id of the sound picked by $03DE (Curse's $B200 under SotSB's numbering; see <see cref="Call"/>).</summary>
    public const ushort CallSotsbSound = 0xB203;

    private int _pictureFrameSteps;

    /// <summary>The CALL $6803 frame steps since the last take (the explore screen applies them to its animation).</summary>
    public int TakePictureFrameSteps() => Interlocked.Exchange(ref _pictureFrameSteps, 0);

    public void Call(ushort routine)
    {
        Log.Add($"CALL {routine:X4}");
        // Curse's CALL $6803 (tpov_003c:2f23, read s124): the loaded PIC set's current frame DS:7247 drawn at (3, 3)
        // (tpov_0110:000a), the index one further (back to 1 above the count DS:7246), then root:57f9, Delay(DS:4FC2
        // × 100) ms. The demo's camp page has eleven after its text (script 82 $81E2–$820A: the fire's four frames in turn, 0.9 s
        // each at the demo's speed 9; DOSBox-X s122: the page stands 13.6 s).
        // SotSB's CALL $6803 (tpov_0050:33c6, read s156) is Curse's on its cells: the frame DS:89F2 + 8 × DS:89F5 drawn at
        // (3, 3) with flag 1 (tpov_0178:0000: the buffer draw and blit, no recolour), DS:89F5 one further (back to 1 above
        // the count DS:89F4), then root:5ff7, Delay(DS:67D6 × 100) ms. SotSB's scripts never call it (survey-sotsb.md section 10).
        // CoK's (tpov_003e:329b, read s227) is the same on DS:6DA0 / 6DA2 / 6DA3.
        if (routine == CallPictureFrame && (IsCotab() || IsSotsb() || IsCok()))
        {
            // No test of the count: with no set loaded (freed by tpov_0110:0556, which zeroes all 66 bytes: count 0,
            // index 0, every frame pointer nil) the frame's pointer is nil and tpov_0110:000a draws nothing; the index
            // still ends on 1 and the hold is still taken. The first call after a free reads entry 0, the two words
            // before the frames (the third sky picture's segment DS:7244 and the count / index word): see
            // original-bugs.md "CALL $6803 on a freed picture set"; nothing is drawn here.
            Interlocked.Increment(ref _pictureFrameSteps);
            if (FramesLoaded)
                PictureUndrawn = false; // the call draws the frame
            if (ShellTiming.Message(memory().GameSpeed) is var hold && hold > TimeSpan.Zero)
                runner.Ask(new DelayRequest(hold) { Chained = true }); // back to back: the screen's frame of delay in noticing each end does not add up
        }
        // CALL $BA03 (OVR 0x3AC6): the sound picked by the last write to $03DE (DS:84CC): 8 → step, 10 → cue 262A.
        // CoK's CALL (tpov_003e:329b) has no such id: nothing plays (cok_ecl_combat_call_oracle.py).
        if (routine == 0xBA03 && !IsCok() && memory().SpecialWriteValues.TryGetValue(0x03DE, out var which))
        {
            if (which == 8)
                Sound.Cue(GoldBox.Core.Sound.SoundCue.Step);
            else if (which == 10)
                Sound.Cue(GoldBox.Core.Sound.SoundCue.Fireball);
        }
        // Curse's CALL $B200 (tpov_003c:2feb, read s151): DS:8B66 ($03DE) = 10 → DS:25C4 (tune 10), any other value → the
        // step DS:25C2 (tune 9); script 33's walk calls it twice per square.
        // SotSB's CALL $B203 (tpov_0050:3489 / :3499 / :34a4, read s154; sound.md section 9.4): the same pick on $03DE (DS:A4B0):
        // 10 → DS:19DC (tune 10), any other value → the step DS:19DA (tune 9).
        if ((routine == CallCotabSound && GoldBox.Core.Ecl.Profiles.EclProfiles.IsCurse(memory().Profile))
            || (routine == CallSotsbSound && (IsCok() // CoK's $B203 (tpov_003e:329b): DS:8834 = 10 → DS:1E5E, else DS:1E5C
                || memory().Profile.Name is GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13Name
                    or GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110Name))) // tpov_002f:22cc, DS:DB5A
        {
            memory().SpecialWriteValues.TryGetValue(0x03DE, out var value);
            Sound.Cue(value == 10 ? GoldBox.Core.Sound.SoundCue.Fireball : GoldBox.Core.Sound.SoundCue.Step);
        }
    }

    /// <summary>Where the program's sound calls go (the Client's audio, or none).</summary>
    public GoldBox.Core.Sound.ISoundSink Sound { get; set; } = GoldBox.Core.Sound.NoSound.Instance;
    // Death Knights' SOUND (opcode 2C): the operand as the script gives it (docs/re/sound.md section 15).
    void IEclHost.Sound(bool music, byte number)
    {
        if (Sound is GtsfClientSound gateway)
            gateway.Script(music, number);
        else
            (Sound as DkkClientSound)?.Script(music ? (byte)(0x80 | number) : number);
    }
    public void Protect(ushort address) { } // PROTECT is drawn by DrawGlyphs (the VM passes the glyphs read)
    public ushort Random(ushort range) => 0; // AreaHost draws from the game's generator

    /// <summary>
    /// How long each view of the land's recovery stays: the program has no wait (the time is the recolour's 5,760
    /// random draws and the drawing), DOSBox-X at the reference 3000 cycles shows a view every 0.356 s (s58: from the
    /// first view to the last 3.48 s, the last 0.283 s after the 9th pan frame, then 1.87 s of PauseOnly before the
    /// redraw). Decided (user, s59): held, not flashed past at one update a frame (s40's rule would show the 9 views in
    /// 0.15 s), and stretched to 5 s from the first view to the last (9 × 0.51 s + 0.41 s, DOSBox-X's proportions,
    /// ×1.43) so the dissolve reads. An animation pause: the ANIMATION option scales or skips it.
    /// </summary>
    public static readonly TimeSpan RecoveryFrame = TimeSpan.FromMilliseconds(510);

    /// <summary>The 9th pan frame's hold: the whole-mode pass (no draws) before the last view (0.283 s in DOSBox-X,
    /// stretched as <see cref="RecoveryFrame"/>).</summary>
    public static readonly TimeSpan RecoveryLastPass = TimeSpan.FromMilliseconds(410);

    /// <summary>The overland art the land's recovery recolours (<see cref="OverlandArt.DosTile"/>), or null.</summary>
    public OverlandArt? RecoveryArt { get; set; }

    /// <summary>
    /// While the land's recovery pans (GAME.OVR 0x20D50 animated), the overland square at the view's top-left: the view
    /// shows those 25 tiles alone (0x2DE38, no marker); null otherwise.
    /// </summary>
    public (int X, int Y)? RecoveryView { get; private set; }

    /// <summary>
    /// GAME.OVR 0x20D50 (<see cref="GoldBox.Core.Explore.OverlandRecovery"/>): the DOS tiles recoloured in place with
    /// the game's generator (the draws are made under every art setting: DOS rules); Amiga sheets get the Amiga
    /// program's pass in step (hunk 13 +0x2872, <see cref="GoldBox.Core.Explore.AmigaOverlandRecovery"/>: its own map
    /// and generator, the game's generator untouched). Animated, each view (the first, the 9 pan frames, the last) is
    /// held <see cref="RecoveryFrame"/>, then PauseOnly twice (<see cref="Delay"/>).
    /// </summary>
    public void OverlandRecovery(GoldBox.Core.Explore.OverlandRecoveryTables tables, bool animated, Func<ushort, ushort> random)
    {
        var art = RecoveryArt;
        int view = 0;
        GoldBox.Core.Explore.OverlandRecovery.Run(tables, animated, t => art?.DosTile(t), random,
            (x, y) =>
            {
                RecoveryView = (x, y);
                // Each view stays until the next one is computed: a random pass after the first 10, the shorter whole
                // pass after the 9th pan frame; the last goes straight into the pauses.
                int n = view++;
                var hold = n < tables.Pan.Count ? RecoveryFrame
                    : n == tables.Pan.Count ? RecoveryLastPass : AnimationTiming.OneUpdate;
                runner.Ask(new DelayRequest(hold) { Animation = true });
            },
            Delay,
            randomMode =>
            {
                // The Amiga sheets with the Amiga program's own tables (the module's art/amiga/overland-recovery.json);
                // its views and pauses are DOS's (the same squares and order, AmigaOverlandRecoveryTests).
                if (art?.AmigaRecovery is { } amiga)
                    GoldBox.Core.Explore.AmigaOverlandRecovery.Pass(amiga, art.AmigaTile, randomMode,
                        _amigaGenerator ??= new(amiga), AmigaBeam);
            });
        RecoveryView = null;
        art?.MarkRecovered(tables);
    }

    /// <summary>The Amiga recolour's generator (hunk 27 +0x72C8): its state byte lives in the program's code hunk, 0
    /// at load and kept for the session.</summary>
    private GoldBox.Core.Explore.AmigaOverlandRecovery.Generator? _amigaGenerator;

    /// <summary>The beam position bytes the Amiga generator adds ($DFF006 / $DFF007): machine timing (rule (b)), taken from
    /// the Client's own random source (never the game's).</summary>
    private static byte AmigaBeam() => (byte)System.Random.Shared.Next(256);

    public void ScriptChanging(ushort script)
    {
        Log.Add($"NEWECL {script}");
        _glyphsInWindow = false; // the script init clears DS:84E2 (0x7696)
        // NEWECL's script load (0x1996 → 0x7814) clears row 24 (0x2CFCA), shows "Loading...Please Wait" there for the
        // disk's time (not shown: machine time) and clears it again; the row stays blank until the next menu or command
        // line (DOSBox-X s39: PICTURE; NEWECL 20 from save A, the new script's text typed under a blank row 24).
        ClearBottomRow();
    }

    /// <summary>Row 24 is blank until a menu, a message or the command line is drawn there again: a script's load, and the camp's
    /// end (its last call; Champions <c>tpov_009a</c> -> <c>tpov_00fd:0c7b</c>, Death Knights <c>tpov_0057:3106</c> -> <c>tpov_00e9:145d</c>).</summary>
    private void ClearBottomRow()
    {
        Interlocked.Increment(ref _bottomRowClears);
        BottomRowDrawn();
    }

    /// <summary>How often row 24 was cleared (<see cref="ClearBottomRow"/>); the explore screen drops the line it keeps.</summary>
    public int BottomRowClears => Volatile.Read(ref _bottomRowClears);
    private int _bottomRowClears;

    /// <summary>PROGRAM: 0 training hall (0x19AE0), 8 end game (0x20941), 9 camp (0x3B56: the camp menu, then the run ends).</summary>
    /// <summary>PROGRAM 9's camp menu (the VM runs vectors 2 and 3 around it): whether a rest was interrupted.</summary>
    public bool ProgramCamp() => Camp();

    public void Program(ushort program)
    {
        switch (program)
        {
            case 8 when IsGtsf(): GtsfEndPages(); break; // Gateway (tpov_0040:349f): its own ending, the script goes on
            case not (0 or 9) when IsGtsf(): break;
            // SotSB's PROGRAM 0 (tpov_0050:3596): its start menu tpov_00ef:01a1 on the running game (PartyMenuFlow.Sotsb)
            case 0 when IsSotsb() && SotsbHall is not null: RunHall(SotsbHall); break;
            case 0 when IsSotsb(): Refused("the training hall"); break;
            // SotSB's PROGRAM tpov_0050:3596 acts on 0 and 9 only: any other id (8, the start script's 3) loads its
            // operand and does nothing (no end game: SotSB's scripts never use 8).
            case not 9 when IsSotsb(): break;
            case 0 when CokHall is not null && IsCok(): RunHall(CokHall); break; // CoK: tpov_003e:3473 -> tpov_00a4:01b4
            case 0 when CotabHall is not null: RunHall(CotabHall); break; // Curse: tpov_00a7:0000 and :01cc
            case 0: TrainingHall(); break;
            case 8 when IsCotab(): // Curse: tpov_00ac:111c (no FINAL blocks)
                CotabEndScreens.Run(this, Text, runner.Ask, memory(), CotabEndText ?? (_ => null), Resources.Texts[Msg.PressAnyKey],
                    Game()?.Rng);
                if (CotabEndSave is { } endSave)
                {
                    // tpov_003c:3169..: the writes (DS:8B89 too), the hall tpov_00a7:01cc, the save question; the VM then
                    // halts without writing again (EndGameTrainFree is set)
                    GoldBox.Core.Game.CotabEndGame.Finish(memory());
                    CotabHall?.Invoke();
                    endSave();
                    // then the program halts (START 0x6700, back to DOS): the Client closes, as the camp's Quit to DOS
                    // (Xvfb s116: the hall's Exit, "quit anyway" Y, the question Y, slot C saved, then the window closed)
                    Quit?.Invoke();
                }
                break;
            case 8: EndGameSequence(); break;
            case 9: Camp(); break;
        }
    }

    /// <summary>PROGRAM 0's hall on the running game: its list is the last party list drawn, so the frame's shows the members as
    /// the hall left them (a trained member's new hit points).</summary>
    private void RunHall(Action hall)
    {
        hall();
        ReleaseRosterNames();
    }

    /// <summary>
    /// Curse's end-game texts: the Pascal string at <c>tpov_00ac</c>:offset of the <c>--cotab</c> GAME.OVR
    /// (<see cref="CotabEndGame.Text"/>), or null without the program (the pages then print empty).
    /// </summary>
    public Func<ushort, string?>? CotabEndText { get; set; }

    /// <summary>Curse's save question after the end game and the hall (<c>tpov_003c:31dd</c>, then <c>tpov_00a1:3f5e</c> on Y).</summary>
    public Action? CotabEndSave { get; set; }

    private bool IsGtsf() => GoldBox.Core.Ecl.Profiles.EclProfiles.IsGtsf((Game()?.Memory ?? memory()).Profile);

    private bool IsCotab() => Game()?.Memory is { } gm && GoldBox.Core.Explore.CotabPictures.Applies(gm);

    /// <summary>The running game is Secret of the Silver Blades . Curse-only paths stay keyed on
    /// <see cref="IsCotab"/>: their Core state (CotabPictures and the like) reads Curse's cells.</summary>
    private bool IsSotsb() => GoldBox.Core.Explore.SotsbPictures.Applies(Game()?.Memory ?? memory());

    /// <summary>CoK's PROGRAM 0: its start menu on the running game (<see cref="PartyMenuFlow.Cok"/>); null for the others.</summary>
    public Action? CokHall { get; set; }

    /// <summary>Champions of Krynn or Death Knights of Krynn, the same program for the shell.</summary>
    private bool IsCok() => GoldBox.Core.Ecl.Profiles.EclProfiles.IsKrynn((Game()?.Memory ?? memory()).Profile);

    /// <summary>The games whose member pick takes Up / Down (0x48 / 0x50) and makes every other extended key the head:
    /// SotSB's <c>tpov_0100:39ae</c> and CoK's <c>tpov_00a8:3334</c> (the same walk; CokCampAlterProgramTests).</summary>
    private bool ArrowMemberKeys() => IsSotsb() || IsCok();

    /// <summary>Curse's PROGRAM 0: its start menu on the running game (<see cref="PartyMenuFlow.Cotab"/>); null for PoR.</summary>
    public Action? CotabHall { get; set; }

    /// <summary>SotSB's PROGRAM 0: its start menu on the running game (<see cref="PartyMenuFlow.Sotsb"/>); null: refused.</summary>
    public Action? SotsbHall { get; set; }

    /// <summary>The training hall's screen while it is open (<see cref="HallScreens"/>), else null.</summary>
    public HallState? Hall { get; private set; }

    /// <summary>The end game's pictures over the view while it runs, else null.</summary>
    public EndScene? Scene { get; set; }

    /// <summary>
    /// An end-game block in the chosen art (disk, block → the FINAL picture, from the disk's file or any disk's), or
    /// null: the art setting's source for <see cref="HallScreens.AmigaEndGame"/>. Unset: DOS only.
    /// </summary>
    public Func<int, int, PorArtImage?>? EndArt { get; set; }

    /// <summary>
    /// Under Best / Amiga with the Amiga blocks, play the Amiga program's end game (on, the default) rather than DOS's
    /// with the Amiga dragon and spirit over the DOS arena pictures (the user decision of s5 names the arena pictures
    /// as DOS fill-ins; the Amiga sequence has no place for them).
    /// </summary>
    public bool AmigaEndGame { get; set; } = true;


    /// <summary>The frame delays of <c>PIC</c> block <paramref name="block"/> of the current disk (DS:5376), or empty.</summary>
    public IReadOnlyList<uint> PictureDelays(int block)
    {
        var content = Game()?.Content;
        IReadOnlyList<uint> delays = content?.Picture($"PIC{Screens.PorViewWindow.PicDisk(memory(), block)}", block) is { Count: > 0 } frames
            ? [.. frames.Select(f => f.Delay ?? 0)]
            : [];
        // Curse's end animation loads its PIC set then (tpov_00ac:0b79 → tpov_0110:0103): animation off keeps frame 1.
        return IsCotab() ? GoldBox.Core.Explore.CotabPictures.LoadedFrames(delays,
            GoldBox.Core.Explore.CotabPictures.FirstFrameOnly(memory(), GoldBox.Core.Explore.CotabPictures.PicFile)) : delays;
    }

    /// <summary>The frame delays of an end-game animation block (FINAL of the disk, else of any disk), or null.</summary>
    public Func<int, int, IReadOnlyList<uint>>? EndArtDelays => (disk, block) =>
    {
        var content = Game()?.Content;
        if (content is null)
            return [];
        foreach (int d in new[] { disk }.Concat(Enumerable.Range(1, 8)))
            if (content.Picture(EndGame.FileName(d), block) is { Count: > 0 } frames)
                return [.. frames.Select(f => f.Delay ?? 0)];
        return [];
    };

    /// <summary>The player option that keeps the experience above one level when a character trains.</summary>
    public Func<bool> KeepTrainingExperience { get; init; } = () => PartyQol.KeepTrainingExperience;

    /// <summary>
    /// The training hall (PROGRAM 0, 0x19AE0; docs/re/training.md): its menu over the party, Train Character with
    /// Core's rules, View and Save as in camp; DS:49F3 is 0 meanwhile (saved as such), then the area view returns.
    /// </summary>
    public void TrainingHall()
    {
        if (Trade(Game()?.Encounter.State) is not { } t)
            return;
        var game = Game();
        var camp = CampContextFor(t);
        var hall = new HallState();
        var context = new HallContext
        {
            Visit = new(KeepTrainingExperience),
            Camp = new CampContext
            {
                Trade = camp.Trade, State = camp.State, Spells = camp.Spells, Rest = camp.Rest, Memory = camp.Memory,
                Cast = camp.Cast, Resources = camp.Resources, Save = l => SaveGame(l, 0), Saves = camp.Saves, Quit = camp.Quit,
                EditIcon = camp.EditIcon, Highlight = camp.Highlight, Features = camp.Features,
                CokSpells = camp.CokSpells, RulesProfile = camp.RulesProfile,
            },
            State = hall,
            Text = Resources.HallTexts,
            Memory = memory(),
            Tables = Resources.Training,
            Random = n => game is null ? (ushort)0 : game.Rng.Next(n),
            Defaults = Resources.HallDefaults,
            Hooks = HallHooks,
            ProgramWord = () => ProgramWord,
        };
        Hall = hall;
        var mem = memory();
        mem.InterfaceState = 0; // 0x19AF9
        try
        {
            HallScreens.Run(context);
            // Begin sets DS:49F3 := 4 (0x19DCF); a Load of a save with another state leaves the menu with the save's
            // value (0x1F87B, 0x19D91; PorGame.LoadInHall). PROGRAM 0 then calls START 0x3379 (0x3B95), which draws every
            // window again (the text box blanked, the cursor DS:5E24/5E25 kept: DOSBox-X s22, a PRINT after PROGRAM 0
            // runs on after the earlier text, on the empty row) and by the state the view (4, 3) or the camp's picture
            // (2: a camp save, the usual kind; DOSBox-X s39/s41).
            if (!hall.LeaveAfterLoad)
                mem.InterfaceState = 4;
            DrawInterface();
        }
        finally
        {
            Hall = null;
        }
    }

    /// <summary>
    /// A screen that draws its own windows (the camp, a shop or temple, the loot menu, a fight) replaces the overland
    /// interface's layout (<see cref="GoldBox.Core.Explore.AreaLoop.OverlandLayout"/>): each draws START 0x3379 (the
    /// shop and temple case 1, the loot menu case 6, the camp case 2), and COMBAT's handler ends with START 0x3379 case 3
    /// on the overland (GAME.OVR 0x25F7–0x2635) whatever ran, so the joint at (16, 16) is back for the screen after it.
    /// It stays: the interface (START 0x36FE, no joint) is drawn again only at a command routine entry with DS:49F9 &lt; 2
    /// (0x17285), and on the overland DS:49F9 is 2–4 after the first command (0x173E7) and after the area loop's restart
    /// (0x3F28). DOSBox-X s44 (save-overland 26 10,20,N, vector 0 = a fight, a loot, a shop, a temple once): the joint
    /// on each screen, after it and after the next step.
    /// </summary>
    private void OtherLayout() => Game()?.Loop.OtherLayoutDrawn();

    /// <summary>
    /// START 0x3379 drew the screen for interface state <paramref name="state"/> while exploring (<see
    /// cref="GoldBox.Core.Explore.AreaLoop.DrawInterface"/>: the hall's end, a load's entry, the command line's View and
    /// Cast; P s41). 0x32CA draws every window again, each blanked inside: the text box (the cursor stays), the picture
    /// window and, in cases 1, 2, 4 and 6 (0x32CA(1)), the 3D view's box (a CLEARBOX blank and its ring are gone, PROTECT's runes with
    /// them); the party list (0x1307) and the position line (0x34AB). Case 2 shows the camp's picture (PIC 0x1D,
    /// 0x2E170) until the next view redraw; cases 3 and 4 redraw the view next (0x2DCF4, the area loop's redraw).
    /// </summary>
    /// <summary>START 0x3379 by the game's DS:49F3 (<see cref="GoldBox.Core.Explore.AreaLoop.DrawInterface"/>, followed here).</summary>
    public void DrawInterface()
    {
        if (Game() is not { } g)
        {
            InterfaceDrawn(memory().InterfaceState);
            return;
        }
        FollowInterface(g);
        g.Loop.DrawInterface();
    }

    private readonly HashSet<GoldBox.Data.Por.PorGame> _interfaceFollowed = [];

    /// <summary>Follows the game's START 0x3379 draws (<see cref="InterfaceDrawn"/>), once per game.</summary>
    public void FollowInterface(GoldBox.Data.Por.PorGame g)
    {
        if (_interfaceFollowed.Add(g))
            g.Loop.InterfaceDrawn += InterfaceDrawn;
    }

    /// <summary>
    /// A party menu Load's vector 4 is running before START 0x3379 drew the game's screen (inside the LOADFILES /
    /// LOADPIECES pair, or after the vector): the party menu's page is still on screen and vector 4 draws over it, the
    /// picture at cell (3, 3) without the view's box, the text in the text box's place, menus on row 24 (DOSBox-X s42:
    /// PRINT, PICTURE 2, HMENU in vector 4, loaded from the start-up menu). Set by the front end for that load only.
    /// </summary>
    public bool PartyMenuUnder { get; set; }

    public void InterfaceDrawn(byte state)
    {
        PartyMenuUnder = false;
        _viewHeld = false;
        if (state is not (2 or 3 or 4))
            return;
        WindowsDrawn();
        PositionLineErased = false;
        if (state == 2)
        {
            ShowPicture((byte)Screens.PorViewWindow.CampPictureOf(memory()), null);
            PictureUndrawn = true;
        }
    }

    /// <summary>
    /// START 0x3379's window part (00BA:272A, every case but 0 and 5): the four windows (1, 1)–(38, 22), the text box
    /// (1, 17)–(38, 22), the picture window (1, 1)–(15, 15) and, but in case 3, the 3D view's box (3, 3)–(13, 13), each
    /// through START 03F1:02E8, which blanks its inside (03F1:0137): the text box is empty (the cursor DS:5E24/5E25
    /// kept), a CLEARBOX blank, PROTECT's runes and a framed text box are gone; then the party list.
    /// </summary>
    private void WindowsDrawn()
    {
        ViewBlanked = false;
        TextBoxFramed = false; // the joints come back with the windows (D s41: a member message, then Cast's list and Escape)
        ViewGlyphs = [];
        _glyphsInWindow = false;
        ScreenGlyphs = [.. ScreenGlyphs.Where(g => g.Row == 24)];
        Text.ClearRect(TextWindow.Left, TextWindow.Top, TextWindow.Right, TextWindow.Bottom);
        ReleaseRosterNames();
    }

    /// <summary>
    /// START 0x3379 for a venue's interface state (DS:49F3 = 1 shop and temple, 6 loot menu): <see cref="WindowsDrawn"/>,
    /// then case 1 the head + body in the box (<see cref="VenuePortrait"/>), case 6 the chest (PIC 1) into the frame
    /// table. The shop's and temple's entries (GAME.OVR 0x721E, 0x528B), the loot menu's (0x645C) and the redraws after
    /// Buy, Take and Appraise (0x743C, 0x744D; 0x5479, 0x548A), the heal list (0x51A0) and View (0x21D4F). DOSBox-X s47
    /// (test save J: a loot, then a shop): the loot's exit question is gone from the text box when the shop opens.
    /// </summary>
    private void VenueDrawn()
    {
        PartyMenuUnder = false;
        WindowsDrawn();
        VenuePictureOver = false;
        if (Interface == Venue.Shop && GoldBox.Core.Explore.SotsbPictures.IsCok(memory()))
        {
            // CoK tpov_00e6:2c17 mode 1, DKoK tpov_00cf:2db0 modes 1 and 7: the position line drawn too, also after a NEWECL
            // (Death Knights' bank is a script of its own).
            PositionLineErased = false;
            Interlocked.Increment(ref _positionLineDraws);
        }
        if (Interface == Venue.Loot)
            LootDrawn = true;
    }

    /// <summary>
    /// START 0x3379 case 2 loads the camp's PIC 0x1D into the frame table (0x2E170 with 0) without drawing it: the window
    /// (in the 3D view's box) stays blank until a menu animates the frames (HMENU / ENCMENU with DS:84E0 and 84E1 set,
    /// the camp's menus), which then stay drawn (DOSBox-X s41: after a hall Load of a camp save the HMENU drew the camp
    /// picture; View's exit there left the box blank). Any other picture or view redraw ends it.
    /// </summary>
    public bool PictureUndrawn { get; set; }

    /// <summary>
    /// The position line ends in "CAMPING" (START 0x366D: DS:49F3 = 2): in the camp, and after a training hall's Load of
    /// a camp save until DS:49F3 is written again (<see cref="GoldBox.Core.Ecl.EclMemory.InterfaceState"/>). The
    /// overland interface due at the next command routine (START 0x3701 sets 3, then draws the line) has written it
    /// already as far as the screen goes (DOSBox-X s43: a hall Load of a location-type-2 camp save, no CAMPING).
    /// </summary>
    public bool CampingLine => Camping || (Interface is null && Hall is null && memory().InterfaceState == 2
        && Game()?.Loop.OverlandInterfacePending != true);

    /// <summary>The word after START on the DOS command line (ParamStr(1); the hall's J, Alt-X, the intro skips), or null.
    /// Since s207 a session value only (no setting): <c>--param WORD</c> (dev flag) or the controls screen's START WORD row,
    /// which is there only with DEBUG TOOLS on (<see cref="DebugOn"/>).</summary>
    public string? ProgramWord { get; set; }

    /// <summary>Whether DEBUG TOOLS is on (<see cref="ClientSettings.DebugTools"/>); false for a bare player.</summary>
    public Func<bool> DebugOn { get; set; } = () => false;

    /// <summary>The start word as a row the controls screen edits, or null (no row) with DEBUG TOOLS off.</summary>
    public Screens.WordSetting? ProgramWordSetting => DebugOn() ? new(() => ProgramWord, w => ProgramWord = w) : null;

    /// <summary>The hall entries other screens provide (character creation, the roster); empty ones show a notice.</summary>
    public HallHooks HallHooks { get; } = new();

    /// <summary>The end game (PROGRAM 8, 0x20941): <see cref="HallScreens.EndGameSequence"/>.</summary>
    public void EndGameSequence() => HallScreens.EndGameSequence(this, Text, runner.Ask, memory());

    // ---- IEncounterUi ---------------------------------------------------------------------------------------------
    public void ShowEncounter(byte sprite, byte picture, int distance)
    {
        // The text stays the stand-in where the art is missing (ExploreScreen draws ViewPicture when it can).
        ViewBlanked = false; // a picture after CLEARBOX shows (DOSBox-X, s19: CLEARBOX, CALL $0806, PICTURE 40)
        ViewOverlay = distance == 0
            ? ["CLOSE-UP", $"PIC {picture}", "", "(ART NOT", "FOUND)"]
            : ["MONSTER", $"SPRITE {sprite}", $"DISTANCE {distance}", "", "(ART NOT", "FOUND)"];
        // At distance 0 the close-up: PIC when $6DE1 = 255, else head $6DE1 + body (ecl-format.md "SETUPMON"; DOSBox-X
        // s19: the new game's guide is a portrait).
        ushort head = GoldBox.Core.Game.EncounterHost.ReadHeadPicture(memory());
        if (distance == 0 && head != 255)
            VenuePortrait = ((byte)head, picture); // the close-up's head + body through 0x79E4 (0x7B77)
        ViewPicture = distance == 0
            ? head != 255
                ? new ViewPicture(ViewPictureKind.Portrait, picture, head, 0, memory().Disk)
                : new ViewPicture(ViewPictureKind.Picture, picture, null, 0, Screens.PorViewWindow.PicDisk(memory(), picture))
            : new ViewPicture(ViewPictureKind.Sprite, sprite, null, distance, Screens.PorViewWindow.SpriteDisk(memory(), sprite))
            {
                OnOverland = memory().ViewMode != 1,
            };
    }

    /// <summary>The encounter draw's sprite without a close-up (0x7A98–0x7AB7), at distance 0 too.</summary>
    public void ShowEncounterSprite(byte sprite, byte picture, int distance)
    {
        if (distance > 0)
        {
            ShowEncounter(sprite, picture, distance);
            return;
        }
        ViewBlanked = false;
        ViewOverlay = ["MONSTER", $"SPRITE {sprite}", $"DISTANCE {distance}", "", "(ART NOT", "FOUND)"];
        ViewPicture = new ViewPicture(ViewPictureKind.Sprite, sprite, null, 0, Screens.PorViewWindow.SpriteDisk(memory(), sprite))
        {
            OnOverland = memory().ViewMode != 1,
        };
    }

    /// <summary>Curse's $4CFF (area word 0x3FE): while not 0 the PIC frame draw recolours (cotab-ecl.md section 5b).</summary>
    private const ushort RecolourCell = 0x4CFF;

    /// <summary>The clock of the menu wait's recoloured passes (<see cref="CotabRecolouredPicture.Now"/>; the tests' own), or null: real time.</summary>
    public Func<TimeSpan>? RecolourClock { get; set; }

    public void ShowPicture(byte picture, byte? head)
    {
        HeldPictureFrame = null;
        PictureRecolour = null;
        ViewBlanked = false; // a picture after CLEARBOX shows (DOSBox-X, s19: CLEARBOX, CALL $0806, PICTURE 40)
        ViewOverlay = head is { } h ? ["PICTURE", $"HEAD {h}", $"BODY {picture}"] : ["PICTURE", $"{picture}"];
        ViewPicture = head is { } hd
            ? new ViewPicture(ViewPictureKind.Portrait, picture, hd, 0, memory().Disk)
            : new ViewPicture(ViewPictureKind.Picture, picture, null, 0, Screens.PorViewWindow.PicDisk(memory(), picture));
        if (head is { } last)
            VenuePortrait = (last, picture); // the head + body loader 0x79E4 (0x79EF / 0x79F5)
        else if (IsCotab() && memory().Read(RecolourCell) != 0)
        {
            // A script's own $4CFF (script 51 $8415: SAVE #1, [$4CFF]; PICTURE #55, the bonds fading): the frame draw
            // tpov_0110:000a recolours the PIC on every draw until a menu's key clears the cell (MenuEnded).
            // PICTURE's own draw recolours once (DOSBox-X s125, PIC 55: 4281 light red pixels as stored, 5113 as first
            // shown); the menu wait then draws once per pass (MenuAsked). Generator: rule (b), see CotabRecolouredPicture.
            PictureRecolour = new CotabRecolouredPicture(picture, new TurboPascalRandom(RecolourCell)) { Stepped = true };
            if (RecolourClock is { } clock)
                PictureRecolour.Now = clock;
            PictureRecolour.NextDraw();
        }
    }

    /// <summary>
    /// The head and body the head + body loader was last given (GAME.OVR 0x79E4 writes DS:49FD / 49FE; Amiga hunk 4
    /// +0x5DC writes hunk 32 +0xC4 / +0xC5): a PICTURE with $6DE1 ≠ 255 and a portrait close-up. The shop and temple
    /// screen draws them in the view box (START 0x3379 case 1, <see cref="ViewPictures.DrawVenuePortrait"/>). Not
    /// saved. Start value 0, 0: the Amiga's are in its zeroed BSS hunk 32, so a fresh session's shop shows head 0
    /// alone (body.dax has no block 0; FS-UAE s45, block 26's overland). DOS's lie past START's initialised data (DS
    /// 0–0x442F) and the Turbo Pascal start-up clears nothing, so they hold what memory held when START loaded: 0, 0 in
    /// DOSBox-X (s46, a state taken at the party menu after a plain boot, and the residue probe at the first heal list),
    /// whose RAM starts cleared; on a real machine whatever was there (an uninitialised read: an original bug, fixed
    /// by starting at 0, 0 as DOSBox-X and the Amiga do; `original-bugs.md`, s66). DOSBox-X s46: a temple and a shop entered
    /// right after PICTURE with $6DE1 = 5 (head 5 + body 2) show that portrait in the box, also again after the heal list.
    /// </summary>
    public (byte Head, byte Body) VenuePortrait { get; private set; }

    /// <summary>How often CALL $2C90 redrew the view and the position line (0x3A83); the explore screen follows it.</summary>
    public int PositionLineDraws => _positionLineDraws;
    private int _positionLineDraws;

    public void ViewRedrawn()
    {
        _viewHeld = false;
        if (IsCotab() || IsSotsb() || IsCok()) // SotSB's CALL $2DCB: tpov_0151:316a after the view (tpov_0050:33c6); CoK's $2E10: tpov_00e6:2d75
            PositionLineNow(); // CALL $2E10's redraw draws the line after the view (tpov_00ed:2b66; DOSBox-X s122, script 67's walk)
        PositionLineErased = false;
        Interlocked.Increment(ref _positionLineDraws);
    }

    /// <summary>
    /// The script switch's redraw (0x3FF5 → 0x2DCF4) drew the view over the window: a CLEARBOX blank or a picture of
    /// the old script's is gone from the screen (the flags DS:84E0 / 84E1 are not touched).
    /// </summary>
    public void SwitchRedrawn() => ViewDrawn();

    /// <summary>
    /// Curse's script switch is between its start and its view redraw (<c>tpov_003c:3677</c>: vector 4 runs before the
    /// redraw <c>:36d6</c>–<c>:3706</c>): the window keeps the view it showed, the old script's, under the new script's
    /// entry texts (DOSBox-X s122, scripts 3, 4, 17, 21, 34, 50, 67 and 69 entered by NEWECL). Ended by every routine
    /// that draws the view: the switch's redraw, CALL $2E10's, a command's, an interface's. A switch whose rule
    /// draws no view (from the 3D view to PoR's overland modes or Curse's mode 3) leaves the old one up after its
    /// end too (DOSBox-X s125, both games): on PoR until the overland command routine draws its screen, right after
    /// the switch (<see cref="SwitchEnded"/>), on Curse until the next routine that draws the window. PoR's switch 0x3EFA reads the same (vector 4,
    /// then the redraw 0x3FF5) and DOSBox-X shows the same (s124: the Slums' view under a test script's entry page,
    /// which loaded another map; the Client drew the new map at once, 2955 pixels in the box).
    /// </summary>
    public bool ViewHeld => _viewHeld;
    private volatile bool _viewHeld;

    /// <summary>CALL $C01E (<see cref="GoldBox.Core.Game.IEncounterServices.ViewKept"/>, both games): the party moved,
    /// the window still shows the old square until a routine draws the view (Curse's CALL $2E10, the area loop's
    /// redraw, a command, an interface).</summary>
    public void ViewKept() => _viewHeld = true;

    /// <summary>The script switch starts a pass (<see cref="GoldBox.Core.Ecl.EclVm.ScriptSwitchStarted"/>).</summary>
    public void SwitchStarted() => _viewHeld = true;

    /// <summary>The script switch ended (<see cref="GoldBox.Core.Ecl.EclVm.ScriptSwitchEnded"/>) and PoR's overland
    /// command routine draws its screen next (the explore screen calls this only then).</summary>
    public void SwitchEnded() => _viewHeld = false;

    public void RestoreView()
    {
        ViewOverlay = null;
        // The later programs' redraw (CALL $2E10 / $2DCB, PICTURE 255) draws the view or the big picture over a
        // CLEARBOX blank: Death Knights script 36's walk to the temple (CLEARBOX, a text, then CALL $C01E, CALL $2DCB
        // per step) shows every square. PoR's cases keep the blank until the next command (above).
        if (IsCotab() || IsSotsb() || IsCok())
        {
            ViewBlanked = false;
            _viewHeld = false; // the redraw reads the square now: PICTURE 255 after CALL $C01E shows the new one
        }
    }

    /// <summary>
    /// The view redraw 0x2DCF4 (the step, Look, the camp's end, an area's entry: <c>AreaLoop.Redrawn</c>) drew the
    /// view over the window: a picture, sprite or CLEARBOX blank is gone from the screen (DOSBox-X s24: a picture stays
    /// up until the step's redraw). The flags DS:84E0 / 84E3 are not touched here.
    /// </summary>
    public void ViewDrawn()
    {
        _viewHeld = false;
        ViewBlanked = false;
        ViewOverlay = null;
    }

    public int ChooseEncounterAction(EncounterMenuKind kind, string? text, int distance, EncounterMenuLook look)
    {
        EncounterText(text, look);
        // The program's two menu lines (GAME.OVR 0x2BE1 / 0x2BFD; v1.3 spells the fourth word differently from our old stand-in).
        var items = Resources.Texts.Words(kind == EncounterMenuKind.CombatWaitFleeAdvance
            ? Msg.EncounterMenuAdvance : Msg.EncounterMenuParley);
        // The menu helper (ENCMENU's call: Curse tpov_003c:23c3, SotSB tpov_0050:281a): an extended key picks a member and
        // the menu runs again (s160). PoR: Curse's ENCMENU is PoR's with the same helper (cotab-ecl.md row 29). The Amiga
        // programs' ENCMENU / PARLEY call their menu helper too (s161, through the A4 / hunk stubs Ghidra's xrefs miss: PoR
        // hunk 16 +0x3DBA / +0x4318 -> stub +0x56B2 -> hunk 4 +0x1910; Curse h0:1f8f8 / h0:1fd98 -> h0:d74c; SotSB
        // h0:200f0 / h0:20590 -> h0:11510), so the pick is on under the Amiga art as well.
        return MenuHelperLoop(keys => Choose(null, items, animates: look.MayAnimate && CloseUpAnimates, partySelect: true,
            sotsbMembers: keys.Sotsb, cotabOverland: keys.CotabOverland));
    }

    public void ShowEncounterMessage(EncounterMessage message)
    {
        // The program's two fixed lines (GAME.OVR 0x2C1A / 0x2C2B).
        Text.Print(Resources.Texts[message == EncounterMessage.BothSidesWait ? Msg.BothSidesWait : Msg.MonstersFlee], clear: true);
        runner.Ask(new DelayRequest(TimeSpan.FromMilliseconds(900)));
    }

    /// <summary>
    /// ENCMENU's distance text at each menu pass (Curse <c>tpov_003c:223b</c>): the window cleared first, or, for
    /// Curse on the overland (<see cref="EncounterMenuLook.ClearsText"/> off), the cursor to the window's corner (1, 17)
    /// (<c>:224f</c>) and the text over what the window holds, without blanking it (DOSBox-X s151,
    /// <c>trace_encmenu_overland</c>: the cells past the shorter text keep the earlier PRINTCLR's).
    /// </summary>
    public void EncounterText(string? text, EncounterMenuLook look)
    {
        if (text is null)
            return;
        if (look.ClearsText)
            Text.Print(text, clear: true);
        else
        {
            Text.Home();
            Text.Print(text);
        }
    }

    // GAME.OVR 0x32EE; the menu helper as ENCMENU's (Curse tpov_003c:281f, SotSB tpov_0050:2c0e; the Amiga programs' too,
    // s161, see ChooseEncounterAction): an extended key picks a member.
    public int ChooseParleyAttitude() => MenuHelperLoop(keys => Choose(null, Resources.Texts.Words(Msg.ParleyAttitudes),
        partySelect: true, sotsbMembers: keys.Sotsb, cotabOverland: keys.CotabOverland));

    /// <summary>LoadCombatIcon: the combat screen draws the monsters of icon slot <paramref name="slot"/> (record 0xBF) with this CPIC
    /// of the disk now in DS:5376 (0x31C34 reads CPIC&lt;disk&gt;): the picture in the low byte, the disk above it.</summary>
    public void LoadCombatIcon(byte picture, int slot) => FightView.IconPictures[slot] = picture | (Game()?.Memory.Disk ?? 0) << 8;

    // ---- ICombatRunner ---------------------------------------------------------------------------------------------
    /// <summary>
    /// No fight was built (game files without the fight tables): a notice, then the creatures keep their status as
    /// loaded, so the after-combat step treats the fight as won. A stand-in, not the game's outcome.
    /// </summary>
    public void Fight(EncounterState state)
    {
        if (IsSotsb())
            Refused("the fight"); // no SotSB fight kit (FightProgram is Por / Cotab); the host counts it as won
        else
            AcknowledgeFight(state);
    }

    private void AcknowledgeFight(EncounterState state) =>
        Acknowledge($"A FIGHT WITH {state.Monsters.Count} CREATURES. THE FIGHT IS NOT IN THIS BUILD YET: IT COUNTS AS WON.");

    /// <summary>The members of the party now (the weapon sets' save section reads them at a Save).</summary>
    public IEnumerable<EclCharacter> PartyMembers => memory().Party?.Members ?? [];

    /// <summary>What the combat screen shows (<see cref="Screens.CombatScreen"/>); active while a fight runs.</summary>
    public CombatView FightView { get; } = new();

    /// <summary>The Amiga song hooks, when the module and presentation setting provide them.</summary>
    public Action<int>? PlaySong { get; init; }

    private CombatChooser? _chooser;

    /// <summary>The player's side of the combat menu (passed to the game as <c>PorPlayer.FightMenu</c>).</summary>
    public CombatChooser Chooser => _chooser ??= new CombatChooser(runner.Ask, FightView)
    {
        Resources = () => Resources,
        Typing = () => memory().TypesText,
        PortraitsOn = () => CampSettings.Portraits(memory()),
    };

    /// <summary>
    /// The real fight (arena and placement done): shown on the combat screen while it runs; party members not on Quick
    /// get the combat menu (<see cref="Chooser"/>). The game speed is DS:49E2 (<see cref="EclMemory.GameSpeed"/>): the
    /// Done menu's Speed changes it for the rest of the game, as the camp's Alter Speed does.
    /// </summary>
    public void Fight(EncounterState state, GoldBox.Core.Game.Fight fight)
    {
        FightStarting?.Invoke(); // QoL AUTOSAVE (off by default): the save taken at the last command prompt
        Bestiary.Fought(state);
        OtherLayout();
        PartyMenuUnder = false; // the combat screen replaces a party menu page
        _freedPicture = ViewPicture; // 0xE40D: the fight start frees the frame table
        int speed = memory().GameSpeed;
        FightView.Speed = (byte)(speed <= 9 ? speed : 0);
        // DUNGCOM only when DS:49FA = 1, else WILDCOM (0xD81B; combat-menu.md "Ground"); Curse: the view flag $4BE6 (tpov_005d:1030)
        FightView.Dungeon = GoldBox.Data.Por.PorFight.DungeonArena(memory());
        // The fight start's line on the area screen (0xE430–0xE452). The program shows it before the arena is built;
        // the build draws nothing and only the arena's own dice, so showing it after FightKit.Create changes nothing.
        PlaySong?.Invoke(2);
        // Curse's Amiga port (h0:5612, the fight start): stop, then the fanfare (word 14), which the program waits out.
        if (IsCotab())
        {
            CotabAmigaCommand?.Invoke(255);
            CotabAmigaCommand?.Invoke(14);
        }
        // SotSB's (h0:625a): stop, track 1 (word 15); then "A battle begins..." at (0, 24) (h0:62a0) and word 2 (h0:62e6),
        // which waits for the track's end (docs/re/sound.md section 10.1).
        else if (IsSotsb())
        {
            CotabAmigaCommand?.Invoke(255);
            CotabAmigaCommand?.Invoke(15);
        }
        Chooser.BattleBegins();
        if (IsSotsb())
            CotabAmigaCommand?.Invoke(2);
        Chooser.Attach(fight);
        fight.State.Sound = Sound;
        try
        {
            fight.Run();
        }
        finally
        {
            Chooser.Detach(fight);                 // copies the menu's speed into the view
            memory().GameSpeed = FightView.Speed;
        }
    }

    /// <summary>The NPC share window, the summary and the loot menu (<see cref="VenueScreens.Loot"/>), DS:49F3 = 6.</summary>
    public void Loot(EncounterState state, AfterCombatOutcome outcome)
    {
        // SotSB's treasure page tpov_0072:0fb0 is Curse's tpov_0045:10c3 (75 slots for Detect); Take copies 0x43-byte
        // records (SotsbItems.CopyFor; docs/re/sotsb-town.md section 3).
        if (Trade(state) is not { } t)
            return;
        OtherLayout();
        Interface = Venue.Loot;
        if (IsCotab())
        {
            GoldBox.Core.Explore.CotabPictures.PicLoaded(memory(), GoldBox.Core.Explore.CotabPictures.LootPicture); // tpov_00ed:2a29 mode 6
            CotabAmigaCommand?.Invoke(16); // the Amiga port's loot routine starts song 1 (h0:2d8e4)
        }
        else if (IsSotsb())
        {
            GoldBox.Core.Explore.CotabPictures.PicLoaded(memory(), GoldBox.Core.Explore.SotsbPictures.LootPicture); // tpov_0151:3031 mode 6
            CotabAmigaCommand?.Invoke(16); // the Amiga port's loot routine h0:306f0 starts track 2 (h0:30706)
        }
        PartyMenuUnder = false; // the window 03F1:02E8 (1, 1, 38, 22) over the whole page, then START 0x3379 case 6
        LootDrawn = false;
        var camp = CampContextFor(t);
        t.LootDetect = spell => CampScreens.LootDetect(camp, spell);
        try
        {
            VenueScreens.Loot(t, outcome, state.Duel, Game()?.Encounter.NpcsTakingShare ?? []);
            if (IsSotsb() || Game()?.Content.Game == GameProfiles.Gtsf)
                CotabAmigaCommand?.Invoke(255); // the Amiga port's loot routine ends with word 255 (h0:30992, Gateway's h0:2a8fe): the song stops
        }
        finally
        {
            t.LootDetect = null;
            Interface = null;
            LootDrawn = false;
            Window = null;
            WindowAfterFight = false;
            // COMBAT's last call, START 0x3379 case 3 / 4 (0x2635), draws the view again (s47); not with $4C38 set
            // (SotsbPictures.RedrawsView): the script draws its own picture next.
            if (GoldBox.Core.Explore.SotsbPictures.RedrawsView(memory(), ViewMode()))
                ViewOverlay = null;
        }
    }

    /// <summary>The interface mode COMBAT ends in: 4 with the 3D view, 3 without.</summary>
    private int ViewMode() => memory().Read(memory().Profile.Cells.ViewFlag) != 0 ? 4 : 3;

    /// <summary>The party is destroyed: the side panels (the automap, the party HUD) are not drawn beside the end's screen,
    /// nor after it until a game asks for a command again (<see cref="CommandPrompt"/>).</summary>
    public void PartyGone() => SidePanels = false;

    /// <summary>The side panels are drawn (<see cref="PartyGone"/>).</summary>
    public bool SidePanels { get; private set; } = true;

    /// <summary>An adventure starts (its screen is made): the panels are back before the first command line, as an opening
    /// text or fight may come first after another party's end.</summary>
    public void AdventureStarts() => SidePanels = true;

    /// <summary>
    /// The "party destroyed" screen after a fight (0x6B37–0x6BAA, DOSBox-X s22): a full-screen window (START 03F1:02E8
    /// with 1, 1, 38, 22) with its title centred on row 1 in white, the message through the text routine in the box
    /// (2, 5)–(37, 22), colour 10, cleared first (so it starts at column 2, row 5 and wraps at column 37), then the key
    /// line of START 0x7C85 in colour 13 and a key. Then the program quits (ExploreScreen).
    /// </summary>
    public void PartyDestroyed(EncounterState state)
    {
        PartyGone();
        PlaySong?.Invoke(5);
        // Curse's Amiga port (h0:2dec0): song 2 under the message, stopped after the key (h0:2ded6, word 255).
        // SotSB's (h0:30de4): track 4, stopped after the key (h0:30dfa). The game is asked only with an Amiga device.
        int amigaWord = CotabAmigaCommand is null ? 0 : IsCotab() ? 17 : IsSotsb() ? 18 : 0;
        if (amigaWord != 0)
            CotabAmigaCommand!.Invoke(amigaWord);
        var t = Resources.Texts;
        var box = new TextWindow(1, 1, 38, 22);
        // Curse (tpov_0045:17a2, the defeat branch): the window root:1330 has no title; the text box (2, 5)–(37, 22) in
        // colour 10 and the key line in colour 13 as PoR's (DOSBox-X s112, save D's overland fight). SotSB's
        // (tpov_0072:17b8: root:19d0(1), root:58b9, root:5e1d) has none either (DOSBox-X s157, Marcus's trap).
        if (Game()?.Memory is not { } gm || !(GoldBox.Core.Explore.CotabPictures.Applies(gm) || GoldBox.Core.Explore.SotsbPictures.Applies(gm)))
        {
            string title = t[Msg.EndTitle];
            box.Put(1, Math.Max(1, (1 + 38 - title.Length) / 2), title, 15);
        }
        WindowAfterFight = true;
        KeepsCombatRow24 = true;
        TypesInto(box); // before 0x6BAF: typed when DS:4A00 was set as the fight began
        try
        {
            box.PrintIn(2, 5, 37, 22, t[Msg.MonstersRejoice], clear: true, colour: 10);
            ShowTyped(box);
            runner.Ask(new KeyRequest(t[Msg.PressAnyKey]) { Original = t.Raw(Msg.PressAnyKey) });
            if (amigaWord != 0)
                CotabAmigaCommand?.Invoke(255);
        }
        finally
        {
            Window = null;
            WindowAfterFight = false;
            KeepsCombatRow24 = false;
        }
    }

    /// <summary>
    /// Curse's (and SotSB's, section 10.1) Amiga sound words with no DOS cue (<see cref="GoldBox.Client.Audio.ClientAudio.CotabCommand"/>,
    /// docs/re/sound.md section 8.1); null without Curse's Amiga sound.
    /// </summary>
    public Action<int>? CotabAmigaCommand { get; set; }

    // ---- ECL DAMAGE (GAME.OVR 0x34BB, the line routine 0x959F; DOSBox-X s22) ----------------------------------------

    /// <summary>
    /// One DAMAGE line (0x959F, before the hit is applied): two spaces, the name and the dies text (HP + 10 below the
    /// damage) or the hit text, the damage and the points text. When the cursor row is already below 22 it goes to
    /// row 17 and the white press-enter line waits first (the box is then cleared by the print). The column is set to
    /// 38 so the line starts on a new row; it is printed in the text box (1, 17)–(38, 22) in colour 15, so a full box
    /// shows the text routine's page prompt. The party list is drawn again after each hit (00BA:0767; the Client draws
    /// it from memory every frame).
    /// </summary>
    public void DamageReport(EclDamageReport report)
    {
        var t = Resources.Texts;
        string line = "  " + report.Target.NameInText + (report.Dies
            ? t[Msg.DamageDies]
            : t[Msg.DamageHitFor] + report.Damage.ToString(System.Globalization.CultureInfo.InvariantCulture) + t[Msg.DamagePoints]);
        bool clear = false;
        if (Text.Row > TextWindow.Bottom)
        {
            Text.MoveTo(Text.Column, TextWindow.Top);
            clear = true;
            runner.Ask(new KeyRequest(t[Msg.DamageHitContinue])
            {
                Colour = 15,
                Original = t.Raw(Msg.DamageHitContinue),
            });
        }
        Text.MoveTo(TextWindow.Right, Text.Row);
        // The Amiga prints the line with pen 24 (hunk 4 +0x238A), not colour 15's usual pen 30 (s45; red c00/800 in FS-UAE).
        Text.Print(line, clear, colour: (byte)15);
    }

    /// <summary>
    /// After the line, the hit is applied (START 0x2DC8 at 0x96BF), then 0x96D0 blanks cells (17, 1)–(38, 15), so the
    /// position line on row 15 is gone until the next redraw point (DOSBox-X s22), and the party list is drawn again
    /// (0x96DD: START 0x0767) with the new HP and colour. s60: the list was taken before the hit, one line late (DOSBox-X:
    /// at the sixth line's page prompt the fifth member already shows 0 HP in red).
    /// </summary>
    public void DamageApplied(EclCharacter target)
    {
        PositionLineErased = true;
        ReleaseRosterNames();
    }

    /// <summary>
    /// The end of DAMAGE (0x375A–0x37E4). Party killed: a full-screen window whose title the message's clear erases at
    /// once, the message at column 1, row 1 in colour 10, Delay(3000) (a fixed 3 s; the bottom line keeps what was
    /// there, e.g. the page prompt), then the program's end. Every DAMAGE then shows the white press-enter line on the
    /// bottom row (START 0x7C85, colour 15) and waits for a key; after a wipe the program exits to DOS. The Amiga
    /// (hunk 16 +0x4674–0x46DC) draws the same window, title and message, starts song 5 and goes straight to its
    /// press-enter key wait (pen 28 at column 1): no Delay, so row 24 never shows the stale prompt.
    /// </summary>
    public void DamageEnd(bool partyKilled)
    {
        var t = Resources.Texts;
        if (partyKilled)
        {
            PartyGone();
            PlaySong?.Invoke(5);
            var box = new TextWindow(1, 1, 38, 22);
            TypesInto(box);
            box.PrintIn(1, 1, 38, 22, t[Msg.PartyKilled], clear: true, colour: 10);
            ShowTyped(box);
            // Row 24 keeps what was there: the page prompt, or else the command line (DOSBox-X s22, a one-line wipe).
            (string, byte)? stale = _pagePrompted ? ((Resources.PagePrompt ?? "PRESS A KEY").ToUpperInvariant(), (byte)13) : null;
            runner.Ask(new DelayRequest(ShellTiming.PartyKilled) { BottomLine = stale });
        }
        try
        {
            runner.Ask(new KeyRequest(t[Msg.DamageContinue])
            {
                Colour = 15,
                Original = t.Raw(Msg.DamageContinue),
            });
        }
        finally
        {
            Window = null;
            _pagePrompted = false;
        }
    }

    // SotSB's shop tpov_0079:0804 runs Buy tpov_0079:0469 (SotsbShop, TradeContext.Sotsb; docs/re/sotsb-town.md section 4).
    public void Shop(EncounterState state) => InVenue(state, VenueScreens.Shop);

    // SotSB's temple tpov_006c:0c89 is the same menu; its heal list is SotSB's own (free; SotsbTemple, sotsb-town.md section 5).
    public void Temple(EncounterState state) => InVenue(state, t => VenueScreens.Temple(t, PorVaultOf(t)));

    /// <summary>Shop and temple: DS:49F3 = 1 while the menu runs.</summary>
    private void InVenue(EncounterState state, Action<TradeContext> screen)
    {
        if (Trade(state) is not { } t)
            return;
        OtherLayout();
        Interface = Venue.Shop;
        VenueDrawn(); // the entry's START 0x3379 case 1 (0x721E, 0x528B): a party menu page and the text box are gone
        try
        {
            screen(t);
        }
        finally
        {
            Interface = null;
            VenuePictureOver = false;
            // COMBAT's last call, START 0x3379 case 3 / 4 (0x2635, read s47), draws every window and the view again
            // (EncounterHost.InterfaceRedraw); CLRMON before the venue cleared the picture flag, so nothing comes back.
            // SotSB and CoK without a view keep the script's picture (EncounterHost.VenueKeepsPicture).
            // Curse's mode 3 redraw leaves PIC 80 up (CotabPictures.VenueShowsPicture).
            bool cotabKeeps = GoldBox.Core.Explore.CotabPictures.VenueShowsPicture(memory()) && ViewMode() == 3;
            if (!cotabKeeps && !EncounterHost.VenueKeepsPicture(memory()) && GoldBox.Core.Explore.SotsbPictures.RedrawsView(memory(), ViewMode()))
                ViewOverlay = null;
            else
                ReleaseRosterNames(); // no redraw follows: the list as the venue leaves it (hit points, armour)
        }
    }

    /// <summary>A full-screen window over the screen (the fight summary, 0x5E94), or null.</summary>
    public IReadOnlyList<WindowLine>? Window
    {
        get => _shownWindow;
        set
        {
            _typedBox = null;
            _shownWindow = value;
        }
    }
    private IReadOnlyList<WindowLine>? _shownWindow;
    private TextWindow? _typedBox;

    /// <summary>The printed lines of <see cref="Window"/> as one running text with what is still to be typed, for the
    /// clear letters: without it a half-typed word is read as a whole one. A new one for each frame, as it counts the cells drawn for it.</summary>
    public TextProse? WindowProse => _typedBox is { } box
        ? new TextProse(box.PrintLeft, box.PrintRight, box.StartsMidSentence, box.Wrapped, box.Rest) : null;

    private void ShowTyped(TextWindow box)
    {
        Window = box.WindowLines();
        _typedBox = box;
    }

    /// <summary>
    /// A list page left on the screen under the text box (<see cref="TradeContext.ShowPageUnder"/>: the camp's spell list
    /// while a cast runs, P + D s29/s30), or null.
    /// </summary>
    public ListRequest? PageUnder { get; set; }

    /// <summary>With <see cref="PageUnder"/>: the text box is drawn over the page (false: the page alone, <see cref="TradeContext.ShowPageAlone"/>).</summary>
    public bool PageUnderBox { get; set; } = true;

    /// <summary>With <see cref="PageUnderBox"/>: the box's texts go straight over the page, no frame and nothing blanked
    /// (<see cref="TradeContext.ShowPageBare"/>), until START 0x16EC frames the box again.</summary>
    public bool PageUnderBare { get; set; }

    /// <summary>With <see cref="PageUnderBox"/> and not <see cref="PageUnderBare"/>: the box's frame is drawn around the
    /// blanked inside (false: blanked only, Curse's camp Cast, <see cref="TradeContext.ShowPageCleared"/>).</summary>
    public bool PageUnderFrame { get; set; } = true;

    /// <summary>The command line's shared menu cell to its first entry (Curse's Cast, DS:72AE := 1); set by the
    /// explore screen, which owns the cell.</summary>
    public Action? MenuCellFirst { get; set; }

    /// <summary>The text box's frame was drawn again over the screen's (<see cref="TradeContext.FrameTextBox"/>).</summary>
    public bool TextBoxFramed { get; set; }

    /// <summary>The position line is held as last drawn (<see cref="TradeContext.HoldPositionLine"/>).</summary>
    public bool PositionLineHeld { get; set; }

    /// <summary>
    /// The window came up over the combat screen (the party-destroyed page, the NPC share): no area command line on row
    /// 24 while its text types, unlike the DAMAGE wipe's window over the area screen, whose command line stays. The
    /// party-destroyed page shows the fight's last row 24 there (<see cref="KeepsCombatRow24"/>; blank in s29's run).
    /// </summary>
    public bool WindowAfterFight { get; set; }

    /// <summary>
    /// The party-destroyed or NPC share window is up: row 24 keeps what the combat screen last showed there until the
    /// key line or menu.
    /// From the party's defeat (0x6AA5: the results 0x5A47 and 0x672A call no screen unit, 0709 / 03F1 / 0464) to the window
    /// (03F1:02E8 over rows 0–23), its text (0709:0768 in (2, 5)–(37, 22)) and the key line (0709:0BF5 at 0x6BAA),
    /// nothing writes row 24 (DOSBox-X s39: the vampire's "MOVE/ATTACK, MOVE LEFT = 11" under the typed text; s29's run
    /// left the row blank because the fight had).
    /// </summary>
    public bool KeepsCombatRow24 { get; private set; }

    /// <summary>The interface state the screens are in (DS:49F3: 1 shop/temple, 2 camp, 6 loot), null while exploring.</summary>
    public Venue? Interface { get; private set; }

    /// <summary>The list routine's Next / Prev words (<see cref="TradeContext.ListWords"/>).</summary>
    internal static (string Next, string Prev) ListWords(CombatText text)
    {
        var w = text.Words(CombatMsg.AimNextPrevManual);
        return (w.ElementAtOrDefault(0) ?? "NEXT", w.ElementAtOrDefault(1) ?? "PREV");
    }

    /// <summary>The context of the money and item screens on <paramref name="state"/>'s pool and treasure list.</summary>
    internal TradeContext? Trade(EncounterState? state)
    {
        if (memory().Party is not { } party)
            return null;
        var game = Game();
        TradeContext t = null!;
        t = new TradeContext
        {
            LightWord = i => { if (MenuHighlight is { } h) h.Index = i; },
            Dialog = Dialog,
            // View's S outside a fight (0x21D05: 0x239D6 in show mode): the memorised list as the camp draws it.
            ShowMemorised = () => CampScreens.ShowMemorised(CampContextFor(t)),
            ShowWindow = w =>
            {
                Window = w;
                if (w is null)
                    WindowAfterFight = KeepsCombatRow24 = false;
            },
            TypesInto = box =>
            {
                // The NPC share window (0x6866 → 0x695E) comes after the removal 0x672A like the party-destroyed one:
                // only the window 03F1:02E8, its lines 0709:0768 and then the menu routine 03C5:002A (row 24), so row
                // 24 keeps the fight's last line while the lines type (DOSBox-X s39: "CONTINUE BATTLE:YES NO").
                WindowAfterFight = true;
                KeepsCombatRow24 = true;
                TypesInto(box);
            },
            ShowPageUnder = p => (PageUnder, PageUnderBox, PageUnderBare, PageUnderFrame) = (p, true, false, true),
            ShowPageAlone = p => (PageUnder, PageUnderBox, PageUnderBare, PageUnderFrame) = (p, false, false, true),
            ShowPageBare = p => (PageUnder, PageUnderBox, PageUnderBare, PageUnderFrame) = (p, true, true, true),
            ShowPageCleared = p => (PageUnder, PageUnderBox, PageUnderBare, PageUnderFrame) = (p, true, false, false),
            // False is START 0x27D9 / 0x3379's redraw, whose camp case draws the position line (s60: DOSBox-X shows
            // the camping word on it when the camp opens after a DAMAGE wipe in vector 2, which had blanked it).
            FrameTextBox = on =>
            {
                TextBoxFramed = on;
                if (on)
                    PageUnderBare = false; // START 0x16EC's frame (and blanked box) over the page
                else
                    PositionLineErased = false;
            },
            HoldRosterName = HoldRosterName,
            RosterDrawn = ReleaseRosterNames,
            VenueRedrawn = VenueDrawn,
            RosterDrawnLit = ReleaseRosterNamesLit,
            HoldPositionLine = on =>
            {
                PositionLineHeld = on;
                if (!on)
                    PositionLineNow(); // the line drawn again after the rest (0x1804A)
            },
            Text = Resources.Texts,
            CombatTexts = Resources.CombatTexts,
            ListWords = ListWords(Resources.CombatTexts),
            Party = party,
            Pool = state?.Money ?? new uint[7],
            Treasure = state?.TreasureItems ?? [],
            Random = n => game is null ? 0 : game.Rng.Next((ushort)n),
            Word = Resources.ItemWord,
            CotabNames = Resources.CotabItemNames,
            PodNames = Resources.PodItemNames,
            IsScroll = Resources.IsScroll,
            ItemTypes = Resources.ItemTypes,
            TempleNames = Resources.TempleNames,
            Training = Resources.Training,
            Effects = game?.OutsideEffects,
            Cotab = game?.Kit is { Program: FightProgram.Cotab, Sotsb: false },
            CotabClassLevels = game?.Kit?.CotabClassLevels,
            // SotSB: its stat recalculation tpov_0151:2141 (SotsbRecalc, attached to the VM when the program's data
            // segment or the module's rules files are there); without it the record stays as it is (PoR's would write PoR's offsets).
            CotabRecalculate = game?.Kit is { Program: FightProgram.Cotab } ck ? ck.Recalculate
                : IsSotsb() ? game?.Vm.SotsbStatRecalc
                    ?? (c => Log.Add($"(b) no-engine fallback (a module run): the stat recalculation without the program's data segment: {c.Name} kept as it is"))
                : null,
            // SotSB: Ready / unready tpov_0100:1c0f with its item handler tpov_0100:1a23 (SotsbItemHandler, the trade
            // context's ItemHandler; CharacterView.Ready refuses a magic item without one, so the log is a fallback).
            SotsbReady = game?.SotsbRecalc is { } sr && IsSotsb()
                ? (c, item, context, handler) => sr.Ready(c, item, context, handler ?? ((_, it, removed) => Log.Add(
                    $"Secret of the Silver Blades: the item handler tpov_0100:1a23 (kind {it[0x3E] & 0x7F}, {(removed ? "unready" : "ready")}) has no SotSB kit")))
                : null,
            // Curse: the camp's engine with its spells and answers (CampContextFor: EffectHandlers.CampSpells /
            // CampHooks), which a handler the item handler runs outside a fight picks or casts with (the rays 0x57's
            // combat-only yes/no).
            // SotSB: its handler tpov_0100:1a23 (SotsbItemHandler: kinds 0, 1, 3, 5, 9) on the kit's spells, once a host
            // has a SotSB kit (SotsbItemRules); its effect engine is used for the effect removal and the (b) reports of a host without a part.
            ItemEffects = IsSotsb() ? (game?.Kit is { Sotsb: true } sKit ? () => { var fx = CampEffects(party); fx.SotsbClassLevels = sKit.SotsbClassLevels; return fx; } : null)
                : new Func<EffectHandlers>(() => game?.Kit is { Program: FightProgram.Cotab } ? CampContextFor(t).Effects! : CampEffects(party)),
            Cue = cue => Sound.Cue(cue),
            Sotsb = IsSotsb(),
            SotsbItemRules = game?.Kit is { Sotsb: true } sk ? (sk.Spells, sk.SotsbMageGains) : null,
            CotabItemRules = game?.Kit is { Program: FightProgram.Cotab, Sotsb: false, Cok: false } ik ? (ik.Spells, ik.CotabMageSlotRows) : null,
            CokItemRules = game?.Kit is { Cok: true }, // CoK: tpov_00a8:1d96 (CokItems.Handler)
            CokMemberPick = IsCok() || game?.Kit is { Dkk: true }, // Death Knights: tpov_0092:2bb2
            Dkk = game?.Kit is { Dkk: true },
            KrynnTraining = game?.Kit?.CokTraining,
            KrynnClass = game?.Kit?.CokRecalc is { } krynn ? c => krynn.Class(c) : null,
            SpellName = Resources.SpellName,
            Halt = Halt,
            ViewPage = ViewPage,
            ItemsPage = ItemsPage,
            TalkOverItemsPage = on => ItemsTalk?.Invoke(on ? Text : null),
            FrameOverItemsPage = on => ItemsTalkFramed?.Invoke(on),
            Coins = Coins,
            Memory = memory(),
            PickMenu = Resources.TargetMenu,
            // Trade's START 0x3379 (0x22781, 0x231A4): from the command line (no venue) the exploring layout for
            // DS:49F3 = 3 / 4, as View's exit and Cast draw it; in the camp, shop, temple and loot menu the text box
            // cleared and the party list drawn (as the camp's Cast target pick, 0x27AFA).
            InterfaceRedraw = () =>
            {
                if (Interface is null)
                {
                    DrawInterface();
                    return;
                }
                Text.Clear();
                TextBoxFramed = false;
                ReleaseRosterNames();
            },
        };
        return t;
    }

    /// <summary>View's Items page and Drop's coin list (0x21F32, 0x234E1; the party menu's, <see cref="PartyMenuFlow"/>),
    /// set with <see cref="ViewPage"/>.</summary>
    public Func<EclCharacter, IReadOnlyList<string>, int, Func<byte[], string>, ListAnswer>? ItemsPage { get; set; }
    public Func<EclCharacter, IReadOnlyList<int>, CoinTexts?, (int Kind, ushort Amount)?>? Coins { get; set; }

    /// <summary>The text window Sell / Id talk in over <see cref="ItemsPage"/> (null when they are done), set with it.</summary>
    public Action<TextWindow?>? ItemsTalk { get; set; }

    /// <summary>On while an item handler's text shows framed over <see cref="ItemsPage"/> (<see cref="TradeContext.FrameOverItemsPage"/>).</summary>
    public Action<bool>? ItemsTalkFramed { get; set; }

    /// <summary>
    /// View's page and menu as the program draws them (0x21AED; the party menu's, <see cref="PartyMenuFlow.ViewPage"/>),
    /// for the camp's, shop's, temple's and loot menu's View; null: <see cref="CharacterView"/>'s own page.
    /// </summary>
    public Func<EclCharacter, IReadOnlyList<string>, int>? ViewPage { get; set; }

    /// <summary>The screens' shared menu highlight (Program's one cell), for the camp's Curse reset; null in tests.</summary>
    public MenuHighlight? MenuHighlight { get; set; }

    /// <summary>The run-time error the original program would have quit to DOS with; the game is over (null = running).</summary>
    public ProgramHaltException? Halted { get; set; }

    /// <summary>
    /// The original quits to DOS here (a Turbo Pascal run-time error, e.g. 200 in Share with no member to take a share):
    /// the game ends. Our message in the text window and a key, then the Client closes (<see cref="Quit"/>); the caller
    /// throws the halt on, so the logic stops where the program did.
    /// </summary>
    public void Halt(ProgramHaltException e)
    {
        Halted = e;
        Log.Add($"program halt: run-time error {e.Code} ({e.Message})");
        Console.Error.WriteLine($"game logic: the original program halts here with run-time error {e.Code}: {e.Message}");
        PrintAtOnce(HaltNotice(e));
        runner.Ask(new KeyRequest());
        Quit?.Invoke();
    }

    /// <summary>The line shown when the original program would quit to DOS (our wording).</summary>
    public static string HaltNotice(ProgramHaltException e) =>
        $"RUN-TIME ERROR {e.Code.ToString(CultureInfo.InvariantCulture)}: THE ORIGINAL GAME QUITS TO DOS HERE. THE GAME IS OVER.";

    // ---- IAreaUi ---------------------------------------------------------------------------------------------------
    public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices)
    {
        var items = choices.Select(c => c.ToString().ToUpperInvariant()).Append("EXIT").ToList();
        // Our wording for the menu's title; the program's (GAME.OVR cs:0xD64) is not reproduced.
        int i = Choose(barrier == DoorBarrier.Barred ? "A BARRED DOOR." : "A LOCKED DOOR.", items, cancel: items.Count - 1);
        return i >= 0 && i < choices.Count ? choices[i] : null;
    }

    /// <summary>The bump of a refused step or failed door (OVR 0x176FE): cue DS:2622.</summary>
    public void Bump() => Sound.Cue(GoldBox.Core.Sound.SoundCue.Impact);

    /// <summary>A CRT Delay of the program's own in the area loop (Curse's move, Delay(50) after the step sound).</summary>
    public void Hold(TimeSpan time)
    {
        if (time > TimeSpan.Zero)
            runner.Ask(new DelayRequest(time));
    }

    /// <summary>
    /// The command routine's two messages (0x170F1: A where $49FB ≠ 0, 3D view only; 0x16FEE: the overland step onto a
    /// river while $4AA2 = 0) go through START 0x7DF8 with colour 14 (<see cref="Flash"/>).
    /// </summary>
    public void Message(AreaMessage message) =>
        Flash(Resources.Texts[message == AreaMessage.NoAreaMapHere ? Msg.NoAreaMapHere : Msg.RiverBlocks], 14);

    /// <summary>
    /// The bottom-line message START 0x7DF8 (0x709:0xD68; the combat routine 0x2233 with a colour argument): row 24
    /// cleared (0x767B over columns 0–39), the text at column 0 in <paramref name="colour"/> (0x76B6), PauseOnly
    /// (0x7E4E: Delay(DS:49E2 × 225) ms), row 24 cleared. The rest of the screen stays as it was; the command line comes
    /// back with the next command read. Speed 0 waits 0 ms, so nothing is seen.
    /// </summary>
    public void Flash(string text, byte colour)
    {
        if (ShellTiming.Message(memory().GameSpeed) is { Ticks: > 0 } pause)
            runner.Ask(new DelayRequest(pause) { BottomLine = (text, colour) });
    }

    /// <summary>
    /// The program's camp and rest variables (DS:6DC2, DS:6DD8, DS:49FB, DS:471E, DS:6DD0): the game's
    /// (<see cref="GoldBox.Data.Por.PorGame.Camp"/>, shared with the clock of exploration and the fights' end of round);
    /// a set of the Client's own only while no game is built.
    /// </summary>
    public CampState CampState => Game()?.Camp ?? _noGameCamp;

    /// <summary>
    /// The session's QoL save sections (phase 6, <see cref="GoldBox.Data.Module.QolSaveSections"/>): each QoL feature
    /// registers its section here; every game Save attaches them, every Load hands them back.
    /// </summary>
    public GoldBox.Data.Module.QolSaveSections Qol { get; } = new();

    /// <summary>The camp-care options (phase 6 lane A, <see cref="CampCareOptions"/>); all off by default.</summary>
    public CampCareOptions CampCare { get; set; } = new();
    private readonly CampState _noGameCamp = new();

    /// <summary>
    /// The camp's effect engine, set up as the game's outside a fight (<see cref="GoldBox.Data.Por.PorGame.OutsideEffects"/>):
    /// the race-name tables, the experience table and the level seams (<see cref="FightKit.WireLevels"/>: the race level
    /// limit, the level stats 0x2AA87). A fresh one per camp: the camp's spells hook their own caster into it.
    /// </summary>
    public EffectHandlers CampEffects(EclParty party)
    {
        var game = Game();
        Func<ushort, ushort> random = n => game is null ? (ushort)0 : game.Rng.Next(n);
        var kit = game?.Kit;
        var effects = new EffectHandlers(random, (kit ?? game?.SotsbSpellKit)?.Names)
        {
            List = () => party.Members,
            CurrentCharacter = () => party.Current,
            ExperienceTable = kit?.Experience,
            Session = game?.Memory, // the session's rest re-memorising (EclMemory.KeepCastSpells)
            KeepCastDefault = ShellStandards.KeepCast(Features), // the shell's standard where the session sets none
            // Curse: its handlers, effect add and ability recalculation (docs/re/cotab-spells.md)
            Gtsf = kit is { Gtsf: true },
            Cotab = kit is { Program: FightProgram.Cotab, Sotsb: false }, // SotSB's camp handlers are its own (Sotsb), not Curse's
            SotsbSpellTable = game?.SotsbSpellKit?.SotsbSpellBytes, // SotSB's casting level (docs/re/sotsb-spells.md)
            SotsbClassLevels = game?.SotsbSpellKit?.SotsbClassLevels, // tpov_0145:16c0's table (Raise Dead, Remove Curse)
            CotabClassLevels = kit?.CotabClassLevels,
            ClassPass = game?.ClassPass, // the spell slots back at the end of a feeblemind (s236)
            // SotSB's handlers and heal tpov_0145:21bf: class 12's (EffectHandlers.Sotsb) and the rest (EffectHandlers.SotsbMore,
            // the callouts, clouds, breath, swallow, blast; sotsb-party.md section 6, s156 / s157; settled s164)
            Sotsb = IsSotsb(),
            // SotSB: the touch spells' recalculation tpov_0151:2141 (FightSpells.SotsbTouch)
            Recalculate = IsSotsb() ? game?.Vm.SotsbStatRecalc
                : kit is { Cok: true } ? game?.Vm.CokStatRecalc // CoK: its stat pass tpov_00e6:0d20 (CokRecalc, PorGame.WireCok)
                : null,
            // CoK: its dispatch (EffectHandlers.CokTable) over Curse's handlers (s220 lane W)
            Cok = kit is { Cok: true },
            // Death Knights: its own handlers, the level drain and Restoration's class recalculation tpov_00e5:050b
            Dkk = kit is { Dkk: true },
            DkkTraining = kit is { Dkk: true } ? kit.CokTraining : null,
            DkkClassRecalc = kit is { Dkk: true, CokRecalc: { } dkkRecalc } ? dkkRecalc.Class : null,
        };
        if (game is not null)
            effects.SotsbAgeChanged = game.Memory.SotsbAgeChanged; // SotSB DS:7D44: Haste outside a fight counts at the next fight's end
        FightKit.WireLevels(effects, kit?.LevelTables, kit?.CotabClassRecalc, kit?.CotabThiefSkills); // Curse: its race limit and class recalculation
        return effects;
    }

    private readonly HashSet<GoldBox.Data.Por.PorGame> _effectsShown = [];

    /// <summary>
    /// Shows the handler messages of the game's effect engine outside a fight (<see cref="GoldBox.Data.Por.PorGame.OutsideEffects"/>:
    /// the effect timeout after each clock advance while exploring, read s30) on the area's text window, START 0x16EC's
    /// out-of-fight layout with DS:6DDA = 0 (<see cref="OutsideEffectMessages"/>). Once per game.
    /// </summary>
    public void ShowOutsideEffects(GoldBox.Data.Por.PorGame g)
    {
        if (!_effectsShown.Add(g))
            return;
        var shown = new OutsideEffectMessages(Text, runner.Ask, () => memory().GameSpeed, Resources.CombatTexts, () => false,
            cue => Sound.Cue(cue), revived: HoldRosterName, listDrawn: ReleaseRosterNames);
        g.OutsideEffects.Event += (c, e) => shown.Show(c, e, g.OutsideEffects);
        FollowInterface(g); // START 0x3379 while exploring (a load's entry, View, Cast)
    }

    private readonly HashSet<EclCharacter> _rosterHeld = [];
    private EclCharacter? _rosterDrawnCurrent;
    private Dictionary<EclCharacter, EclCharacter>? _rosterDrawn;

    /// <summary>The member the list shows as current: the player's pick while a script's LOADCHAR has changed DS:5D92.</summary>
    private EclCharacter? ShownCurrent() =>
        memory().Party is { } p && p.ChangedByScript && p.Selected is { } pick ? pick : memory().Party?.Current;

    /// <summary>A member the party list still shows out of play (light red) until it is drawn again (<see cref="TradeContext.HoldRosterName"/>).</summary>
    public void HoldRosterName(EclCharacter c)
    {
        lock (_rosterHeld)
            _rosterHeld.Add(c);
    }

    /// <summary>
    /// The party list is drawn again (START 0x0767 / 0x1307, or the screen redrawn after a full-screen page): held names
    /// show their colour again, and the list's values (names, colours, AC, HP) are taken from memory now and shown as
    /// drawn until the next redraw point (D s39: a heal's new HP shows only when the list is drawn after its message).
    /// </summary>
    public void ReleaseRosterNames() => DrawRoster(false, null);

    /// <summary>The party list drawn with <paramref name="lit"/> as its lit member (none for null) instead of the current
    /// one: START's member pick 0x37E8 passes its pick to 00BA:0767 (00BA:2CA1); DS:5D92 does not change.</summary>
    public void ReleaseRosterNamesLit(EclCharacter? lit) => DrawRoster(true, lit);

    /// <summary>The party list drawn again from memory with its lit member as it is: a party tool changed the members
    /// (docs/party-tools.md), and a member pick may be waiting under the tools' page.</summary>
    public void RefreshRoster()
    {
        bool litSet = RosterLitOverride(out var lit);
        DrawRoster(litSet, lit);
    }

    /// <summary>The lit member of the last list drawn by the member pick, while that drawing is on screen.</summary>
    public bool RosterLitOverride(out EclCharacter? lit)
    {
        lock (_rosterHeld)
        {
            lit = _rosterLit;
            return _rosterLitSet;
        }
    }

    private EclCharacter? _rosterLit;
    private bool _rosterLitSet;

    private void DrawRoster(bool litSet, EclCharacter? lit)
    {
        Dictionary<EclCharacter, EclCharacter>? drawn = null;
        EclCharacter? current = null;
        try
        {
            if (memory().Party is { } p)
            {
                drawn = new Dictionary<EclCharacter, EclCharacter>(ReferenceEqualityComparer.Instance);
                foreach (var m in p.Members.ToArray())
                {
                    var d = new EclCharacter(m.Record, m.Record.Length);
                    d.CopyHpFrom(m);
                    drawn[m] = d;
                }
                current = ShownCurrent();
            }
        }
        catch (InvalidOperationException)
        {
            return; // the list changed while it was copied: the next redraw point takes it
        }
        lock (_rosterHeld)
        {
            _rosterHeld.Clear();
            _rosterDrawn = drawn;
            _rosterDrawnCurrent = current;
            _rosterLitSet = litSet;
            _rosterLit = lit;
        }
    }

    public bool RosterNameHeld(EclCharacter c)
    {
        lock (_rosterHeld)
            return _rosterHeld.Count > 0 && _rosterHeld.Contains(c);
    }

    /// <summary>A member as the party list last drew it (itself before the first redraw point, or when it joined since).</summary>
    public EclCharacter RosterAsDrawn(EclCharacter c)
    {
        lock (_rosterHeld)
            return _rosterDrawn is { } d && d.TryGetValue(c, out var shown) ? shown : c;
    }

    /// <summary>Another current member: picking one redraws the party list (0x23819; D s38: Home at the camp menu).</summary>
    public void ReleaseRosterNamesIfPicked(EclCharacter? current)
    {
        bool picked;
        lock (_rosterHeld)
            picked = _rosterDrawn is null || !ReferenceEquals(current, _rosterDrawnCurrent);
        if (picked)
            ReleaseRosterNames();
    }

    /// <summary>Where the camp's Save writes (the player's save folder; the game folder is never written).</summary>
    public string? SaveFolder { get; set; }

    /// <summary>Quit to DOS (the camp's Save and Drop questions): closes the Client.</summary>
    public Action? Quit { get; set; }

    /// <summary>
    /// The icon editor 0x1D1AC on a character (the party menu's, <see cref="PartyMenuFlow.EditIcon"/>), run by the camp's
    /// Alter Icon on the logic thread; null: the camp says it is missing.
    /// </summary>
    public Action<EclCharacter>? IconEditor { get; set; }

    /// <summary>
    /// The camp menu (0x196A0, <see cref="VenueScreens.Camp"/>) after vector 2; true when a rest was interrupted (the
    /// area loop then runs vector 3).
    /// </summary>
    /// <summary>
    /// The next <see cref="Camp"/> comes from SotSB's command line: the area loop <c>tpov_0050:3db9</c> keeps the lit-word
    /// cell DS:8A61, sets it to 1 (the first word) for the camp and puts it back after (DOSBox-X s156: the camp line
    /// opens on Save); PROGRAM 9 does not.
    /// </summary>
    public bool SotsbEncampCell { get; set; }

    public bool Camp()
    {
        bool encampCell = SotsbEncampCell;
        SotsbEncampCell = false;
        // SotSB's camp tpov_00e1:30df (PROGRAM 9, the command line's Encamp): Curse's path with SotSB's lines and
        // entries (CampContext.Sotsb, docs/re/sotsb-town.md section 2).
        if (Trade(Game()?.Encounter.State) is not { } t)
            return false;
        var before = Interface;
        OtherLayout(); // D s43: the camp on the overland shows the joint at (16, 16), and so does the screen after its Exit
        Interface = Venue.Camp;
        var mem = memory();
        byte state = mem.InterfaceState;
        mem.InterfaceState = 2; // 0x196AC; the old value back on the way out (0x197F2)
        // Curse tpov_009d:242b: the loaded PIC set kept (DS:729B / DS:72A5), mode 2's PIC 29, the kept one back at the end
        (string, byte)? keptPicture = IsCotab() ? GoldBox.Core.Explore.CotabPictures.CampEnter(mem) : null;
        bool interrupted;
        (MenuHighlight, int)? keptCell = null;
        CampContext? camp = null;
        try
        {
            if (!IsSotsb()) // SotSB's camp starts no song (tpov_00e1:30df)
                PlaySong?.Invoke(1);
            camp = CampContextFor(t);
            t.UseItem = (who, item) => CampScreens.UseItem(camp, who, item);
            if (encampCell && IsSotsb() && camp.Highlight is { } hl)
            {
                keptCell = (hl, hl.Index);
                hl.Index = 0;
            }
            interrupted = VenueScreens.Camp(camp);
        }
        finally
        {
            if (keptCell is var (cellOwner, cell))
                cellOwner.Index = cell;
            if (!IsSotsb())
                PlaySong?.Invoke(0);
            Interface = before;
            mem.InterfaceState = state;
            if (keptPicture is { } kept)
                GoldBox.Core.Explore.CotabPictures.CampLeave(mem, kept);
            // The camp's way out draws the position line with the old state back (PoR 0x197F2 / 0x197F5; Curse
            // tpov_009d:242b restores DS:4FD3, then tpov_00ed:2b66): no CAMPING under a script's menu that runs on
            // after PROGRAM 9 (DOSBox-X s132: the inn camps of scripts 80 and 81 back at the town menu).
            PositionLineNow();
            Interlocked.Increment(ref _positionLineDraws);
        }
        // Curse's camp routine tpov_003c:3094: after an interrupted rest the interface redraw tpov_00ed:2a29, then
        // vector 3 (DOSBox-X s121: the area's view, the party list and the position line without CAMPING, row 24
        // blank, before the script's picture and text; the rest-time menu stayed on row 24 under the script's text).
        if (interrupted && IsCotab())
        {
            DrawInterface();
            Interlocked.Increment(ref _bottomRowClears);
        }
        return interrupted;
    }


    /// <summary>
    /// The command line's V (0x1710F / 0x17327 → 0x21AED): the View page and menu on the current member, as the camp's,
    /// with DS:49F3 = 3 or 4 (Items offers Use, no Sell / Id); its exit (0x21D4F) draws START 0x3379 for the state.
    /// </summary>
    public void View()
    {
        if (Trade(Game()?.Encounter.State) is not { } t)
            return;
        var camp = CampContextFor(t, DrawInterface);
        // SotSB: the item use tpov_0100:27b6 (CampCast.UseItemSotsb) on its spell kit; refused without one.
        t.UseItem = IsSotsb() && Game()?.SotsbSpellKit is null ? (_, _) => Refused("using an item")
            : (who, item) => CampScreens.UseItem(camp, who, item);
        CharacterView.Run(t, Venue.Explore);
        DrawInterface();
    }

    /// <summary>
    /// The command line's C (0x170F8 / 0x1731C → 0x17CD2): the camp Magic menu's Cast outside the camp (<see
    /// cref="CampScreens.CastMenu"/>); its redraws (0x17D96 after a list, the target pick's 0x27AFA) are START 0x3379 for
    /// the interface state (<see cref="GoldBox.Core.Explore.AreaLoop.DrawInterface"/>), not the camp's.
    /// </summary>
    public void Cast()
    {
        // SotSB: tpov_0113:1403 outside a fight on its own table, castable test and routines (FightSpells.Sotsb,
        // docs/re/sotsb-spells.md); refused only without the rules files' spell table.
        if (IsSotsb() && Game()?.SotsbSpellKit is null)
        {
            Refused("cast");
            return;
        }
        if (Trade(Game()?.Encounter.State) is not { } t)
            return;
        CampScreens.CastMenu(CampContextFor(t, DrawInterface));
    }

    /// <summary>
    /// The spell table the camp's lists and Cast run on: the program's; on Curse without one (a module carries no
    /// program) the kit's table DS:37DC (<see cref="FightKit.Spells"/>), so Cast, Memorize and Scribe work there with
    /// Curse's own pieces (<see cref="FightSpells.Cotab"/>, <c>CotabSpellLists</c>). Null: no table, no Cast.
    /// </summary>
    internal static SpellTable? CampSpellTable(SpellTable? program, bool cotab, SpellTable? kit) =>
        program ?? (cotab ? kit : null);

    /// <summary>The camp's rules on this game: spell table, scroll test, the effect engine out of combat, the generator.</summary>
    private CampContext CampContextFor(TradeContext t, Action? interfaceRedraw = null)
    {
        var mem = memory();
        var game = Game();
        Func<ushort, ushort> random = n => game is null ? (ushort)0 : game.Rng.Next(n);
        var effects = CampEffects(t.Party);
        var castTable = effects.Sotsb ? game?.SotsbSpellKit?.Spells
            : CampSpellTable(Resources.Spells, effects.Cotab, game?.Kit?.Spells);
        var table = castTable ?? new SpellTable(new Dictionary<int, SpellInfo>());
        // Curse: the lists of tpov_00c2:0a74 with the castable test :001e outside a fight (CotabSpellLists); SotSB:
        // tpov_0113:0b3e with :0000 (SotsbSpellLists).
        // SotSB: the readable test tpov_0113:6440 goes by type (0x27, 0x28, 0x49). The camp's scribe routines below walk
        // top-level items; SotSB's tpov_00e1:0023 / :10a7 also walk a bundle's pieces (CampSpells.ScrollRecords, s157)
        var spells = new CampSpells(table, effects.Sotsb ? SotsbScrolls.Readable
            : effects.Cok || game?.Kit is { Cok: true } ? CokSpellLists.IsScroll : it => Resources.ItemSlot(it) is > 10 and < 14)
        {
            Gtsf = effects.Gtsf,
            CotabCastable = effects.Cotab ? (c, id) => FightSpells.CotabCanCast(table[id & 0x7F].CastClass, c, false, effects.Gtsf) : null,
            SotsbCastable = effects.Sotsb ? (c, id) => FightSpells.SotsbCanCast(table[id & 0x7F].CastClass, c, false, false) : null,
            // CoK: its own lists tpov_00ba:0b21 (CokSpellLists; record offsets of its own, ids to 0x6B).
            Cok = effects.Cok || game?.Kit is { Cok: true },
            Dkk = effects.Dkk,
        };
        var state = CampState;
        var rest = new CampRest(mem, state, spells, random, (c, e) => effects.RemoveEffect(c, e[0], e),
            c => effects.RestoreHitPoints(c, 1, false));
        // Curse on a module: no PoR program, so the cast runs on the kit's table (DS:37DC) with Curse's own pieces
        // (FightSpells.Cotab: the castable test, casting level, miscast; the lists CotabSpellLists).
        var casts = castTable is null ? null : new FightSpells(table, effects, random)
        {
            // Curse's casting level, castable test, miscast, routines; SotSB's own through Curse's (FightSpells.Sotsb)
            Globals = mem.SpellGlobals, Cotab = effects.Cotab || effects.Sotsb, SotsbMemory = mem, // the touch roll's $7F70 / $7F71
            Gtsf = effects.Gtsf,
            CotabExperienceRows = game?.Kit?.CotabExperienceRows, // Curse's Restoration (DS:4293)
            Dkk = effects.Dkk, DkkProgramByte = game?.Kit?.DkkProgramByte, // Death Knights: DS:C150 (FightSpells.DkkE2.cs)
            Cok = effects.Cok, // CoK: its routine table DS:6E3A (FightSpells.CokTable.cs), as the fight's (FightKit)
        };
        var fix = new CampFix(rest, random, (c, n) => effects.RestoreHitPoints(c, n, false)); // Curse's FIX rule (PoR, Curse)
        var camp = new CampContext
        {
            Trade = t,
            RowCleared = ClearBottomRow,
            Highlight = MenuHighlight,
            // CoK (s220 lane W): Memorize's rules tpov_009a (CokCampSpells) and MOONS (the rules profile "cok-1.2")
            CokSpells = game?.Kit is { Cok: true } ? new CokCampSpells(table) : null,
            RulesProfile = game?.Content.Game.Rules,
            State = state,
            Spells = spells,
            Rest = rest,
            Memory = mem,
            Cast = casts is null ? null : new CampCast(casts, t.Party),
            Resources = Resources,
            Save = SaveGame,
            Saves = Saves,
            Quit = Quit,
            // The camp's LOAD (the 1992 games'): SotSB Amiga v1.0's own (h0:2516, the start menu on the running game);
            // else the save list and the screen's load (CampScreens.LoadFromCamp)
            Load = Saves is not null ? CampScreens.LoadFromCamp : null,
            // On the overland the editor's end reloads icon slots 11 and 12 (0x1D84A), one of them a marker slot.
            // Curse's editor tpov_00a7:3ec6 has no such reload (it ends at tpov_0121:0130) and needs none: Curse's
            // overland marker is no icon but an 8 x 8 cell of colour 15 (DS:8C90, tpov_0109; cotab-ecl.md "The
            // overland marker"), so the editor's scratch slots leave it as it was (s171).
            // CoK: Curse's engine and marker, the same.
            EditIcon = IconEditor is { } edit ? c => { edit(c); if (!IsCotab() && !effects.Cok) game?.Loop.IconEditorDone(); } : null,
            Effects = effects,
            Cue = cue => Sound.Cue(cue),
            InterfaceRedraw = interfaceRedraw,
            CotabCast = effects.Cotab, // Curse's Cast tpov_009d:04d5 (s116)
            CotabPics = IsCotab(), // Curse's camp: Order's Amiga Place keys
            MenuCellFirst = effects.Cotab ? MenuCellFirst : null,
            Care = IsSotsb() || IsGtsf() ? SotsbCampCare() : effects.Cok ? CokCampCare() : CampCare,
            Sotsb = IsSotsb(),
            Refuse = IsSotsb() ? Refused : null,
            SaveCount = IsSotsb() ? () => Game()?.SotsbCampSaveCount() : null,
            SotsbRandom = IsSotsb() ? n => random((ushort)n) : null, // SotSB's Fix tpov_00e1:2f86 (SotsbCampFix)
            Fix = fix,
            GtsfFix = effects.Gtsf && casts is not null ? new GtsfCampFix(fix, effects, casts.CureDiseaseOf) : null, // tpov_00ac:28fd
            DkkRandom = effects.Dkk ? random : null, // Death Knights' FIX tpov_0057:2fd4 (DkkCampFix)
            Features = Features, // the module's campFix and difficulty (step 18c)
        };
        // Curse: a handler run outside a fight with a pick or a cast (the specials, the rays 0x57) asks through the
        // camp's answers: the combat-only lines and yes/no, the member pick, the end's clear (CampScreens.CastHooks).
        effects.CampHooks = CampScreens.CastHooks(camp);
        return camp;
    }

    /// <summary>
    /// The camp's Save (0x1FD3E): the wall sets into $4AFA–$4AFF (the picture flags $49FF are already the cell here),
    /// then the save as the program builds <c>SAVGAMx.DAT</c> (interface state 2, camp) with the party, written as an
    /// engine save <c>x.json</c> into <see cref="SaveFolder"/> (docs/module-format.md section 15; <c>goldbox-import
    /// save-export</c> writes the original files from it). The save takes the location type from DS:49FA
    /// (<see cref="EclMemory.ViewMode"/>) and writes the game speed DS:49E2 (<see cref="EclMemory.GameSpeed"/>) into
    /// $49FC, as the program does.
    /// </summary>
    public string? SaveGame(char letter) => SaveGame(letter, 2);

    /// <summary>The save with the interface state DS:49F3 the program writes (2 camp, 0 the training hall).</summary>
    public string? SaveGame(char letter, byte interfaceState)
    {
        // Curse: its own writer (tpov_00a1:3f5e); the camp (and SAVE ANYWHERE) with DS:4FD3 = 2 as tpov_009d:242b sets it.
        // Gateway's is the same program's.
        if (Game() is { Content.Game: var gp } cg && gp.CurseProgram)
            return SaveCotab(letter, cg, interfaceState == 0 ? "hall" : "camp", interfaceState == 0 ? null : (byte)2);
        // SotSB: its own writer (tpov_00f8:2fab) with the camp's mode 2 (SaveSotsb).
        if (Game() is { Content.Game: var sp } sg && sp == GoldBox.Data.Games.GameProfiles.Sotsb)
            return SaveSotsb(letter, sg, interfaceState == 0 ? "hall" : "camp");
        // CoK: its own writer (tpov_009e:22de, SotSB's layout) with the camp's mode 2 (tpov_009a:2c3e), never PoR's.
        // Death Knights: tpov_005a:2808, the camp's mode 2 (tpov_0057) as well.
        if (Game() is { } kg && (kg.IsDkk || kg.Content.Game == GoldBox.Data.Games.GameProfiles.Cok))
            return SaveKrynn(letter, kg, interfaceState == 0 ? "hall" : "camp");
        if (SaveFolder is null || memory().Party is not { } party || Game() is null)
            return "NO SAVE FOLDER.";
        var mem = memory();
        Game()!.Art.WallCache.WriteTo(mem); // the wall-set cache DS:6AAE + 4·slot into $4AFA–$4AFF (0x1FE70)
        mem.MenuAnimates = mem.Read(GoldBox.Core.Explore.AreaLoop.MenuAnimateCell) != 0; // the cells written (0x1FE70)
        try
        {
            var bytes = GoldBox.Data.Por.PorSaveGame.Build(mem, party.Members.Count, SaveBook.BuildLetter(letter), interfaceState);
            var content = Game()!.Content;
            var save = SaveBook.Finish(GoldBox.Data.Module.Por.PorEngineSave.FromOriginal(bytes, party,
                GoldBox.Data.Module.Por.PorEngineSave.Identity(content), content.LoadBlock, content.VmProfile), letter);
            BeginSave(letter, interfaceState == 0 ? "hall" : "camp");
            if (Game()!.Qol is { } qol)
                save = qol.Attach(save);
            var path = WriteSave(letter, save);
            Log.Add($"saved slot {letter} to {path}");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "SAVE FAILED: " + e.Message;
        }
    }

    /// <summary>
    /// Curse's save writer (<see cref="GoldBox.Data.Por.PorGame.SaveCotab"/>, <c>tpov_00a1:3f5e</c>) on
    /// <paramref name="g"/>: the original files built as the program writes them, kept as an engine save <c>x.json</c> in
    /// <see cref="SaveFolder"/> (<see cref="GoldBox.Data.Module.Cotab.CotabEngineSave"/>; <c>goldbox-import
    /// save-export</c> writes the original files from it); the writer's roster erase is not followed (user s193).
    /// <paramref name="gameMode"/>: DS:4FD3 of the screen it is written from (the camp's 2).
    /// </summary>
    public string? SaveCotab(char letter, GoldBox.Data.Por.PorGame g, string kind, byte? gameMode = null)
    {
        if (SaveFolder is null)
            return "NO SAVE FOLDER.";
        try
        {
            // tpov_00a1:3f5e step 2: the disk-space test before anything is written, on the save folder's drive (the
            // slot's file stands for SAVGAMx.DAT). No room: the program's line, and no save.
            if (!GoldBox.Data.Module.Cotab.CotabSaveGame.HasRoom(DiskFree(SaveFolder),
                    GoldBox.Data.Module.Cotab.CotabSaveGame.RoomNeeded(g.Memory.Party ?? new GoldBox.Core.Ecl.EclParty(), SlotExists(letter))))
                return (g.Content.ModuleTexts()?.GetValueOrDefault("PartyMsg.SaveNoRoom") ?? "CAN'T SAVE. NO ROOM ON THIS DISK.").ToUpperInvariant();
            var files = g.SaveCotab(SaveBook.BuildLetter(letter), gameMode);
            var save = SaveBook.Finish(GoldBox.Data.Module.Cotab.CotabEngineSave.FromOriginal(files.Savgam, files.Read,
                GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content), g.Content.LoadBlock,
                new GoldBox.Data.Module.SourceRef { Container = files.SaveName }, g.Memory.Profile), letter);
            save = GoldBox.Data.Module.SavedHitPoints.Attach(save, g.Memory.Party?.Members); // HP above 255 (the files hold 255)
            BeginSave(letter, kind);
            if (Qol is { } qol)
                save = qol.Attach(save);
            var path = WriteSave(letter, save);
            Log.Add($"saved slot {letter} ({kind}) to {path}");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "SAVE FAILED: " + e.Message;
        }
    }

    /// <summary>
    /// CoK's save writer (<see cref="GoldBox.Data.Por.PorGame.SaveCok"/>, <c>tpov_009e:22de</c>) on <paramref name="g"/>,
    /// kept as an engine save <c>x.json</c> in <see cref="SaveFolder"/> (<see cref="GoldBox.Data.Module.Cok.CokEngineSave"/>);
    /// a camp save holds game mode 2 (<c>tpov_009a:2c3e</c>). The writer's room test and roster erase are machine side:
    /// neither is made, as SotSB's.
    /// </summary>
    /// <remarks>Death Knights' writer <c>tpov_005a:2808</c> (<see cref="GoldBox.Data.Por.PorGame.SaveDkkDocument"/>): the start menu's save
    /// holds mode 0, the camp's 2 and the raised save count (<see cref="GoldBox.Data.Por.PorGame.CampSaveDkkDocument"/>).</remarks>
    public string? SaveKrynn(char letter, GoldBox.Data.Por.PorGame g, string kind)
    {
        if (SaveFolder is null)
            return "NO SAVE FOLDER.";
        try
        {
            var save = SaveBook.Finish(!g.IsDkk ? CokSave(letter, g, kind)
                : kind == "camp" ? g.CampSaveDkkDocument(SaveBook.BuildLetter(letter))
                : g.SaveDkkDocument(SaveBook.BuildLetter(letter), 0), letter);
            BeginSave(letter, kind);
            if (Qol is { } qol)
                save = qol.Attach(save);
            var path = WriteSave(letter, save);
            Log.Add($"saved slot {letter} ({kind}) to {path}");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "SAVE FAILED: " + e.Message;
        }
    }

    private static GoldBox.Data.Module.EngineSaveDocument CokSave(char letter, GoldBox.Data.Por.PorGame g, string kind)
    {
        // The camp's Save is tpov_009a:2c31 (the save count $4C3C, then the writer with game mode 2).
        var files = kind == "camp" ? g.CampSaveCok(SaveBook.BuildLetter(letter)) : g.SaveCok(SaveBook.BuildLetter(letter));
        var save = SaveBook.Finish(GoldBox.Data.Module.Cok.CokEngineSave.FromOriginal(files.Savgam, files.Read,
            GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content), new GoldBox.Data.Module.SourceRef { Container = files.SaveName }),
            letter);
        return GoldBox.Data.Module.SavedHitPoints.Attach(save, g.Memory.Party?.Members); // HP above 255 (the files hold 255)
    }

    /// <summary>
    /// SotSB's save writer (<see cref="GoldBox.Data.Por.PorGame.SaveSotsb"/>, <c>tpov_00f8:2fab</c>) on
    /// <paramref name="g"/>, kept as an engine save <c>x.json</c> in <see cref="SaveFolder"/>
    /// (<see cref="GoldBox.Data.Module.Sotsb.SotsbEngineSave"/>), then the writer's roster erase (<see cref="SotsbSaved"/>).
    /// The writer's room test (DiskFree as Curse's, `tpov_00f8:2fab` + `:2de3`) is machine side: none is made.
    /// </summary>
    public string? SaveSotsb(char letter, GoldBox.Data.Por.PorGame g, string kind)
    {
        if (SaveFolder is null)
            return "NO SAVE FOLDER.";
        try
        {
            // The camp menu tpov_00e1:30df sets DS:67E7 := 2 for its run (:30ec, put back at :3302), so a camp save holds
            // mode 2 (read s160); the loader hands it on as DS:67E8 (the entry redraw, PICTURE, LOADFILES).
            byte mode = g.Memory.GameMode;
            if (kind == "camp")
                g.Memory.GameMode = 2;
            GoldBox.Data.Module.Sotsb.SotsbSaveFiles files;
            try
            {
                files = g.SaveSotsb(SaveBook.BuildLetter(letter));
            }
            finally
            {
                g.Memory.GameMode = mode;
            }
            var save = SaveBook.Finish(GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromOriginal(files.Savgam, files.Read,
                GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content), new GoldBox.Data.Module.SourceRef { Container = files.SaveName }),
                letter);
            save = GoldBox.Data.Module.SavedHitPoints.Attach(save, g.Memory.Party?.Members); // HP above 255 (the files hold 255)
            BeginSave(letter, kind);
            if (Qol is { } qol)
                save = qol.Attach(save);
            var path = WriteSave(letter, save);
            Log.Add($"saved slot {letter} ({kind}) to {path}");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "SAVE FAILED: " + e.Message;
        }
    }

    /// <summary>The free bytes of the drive a folder is on (the program's DiskFree), asked of the nearest folder that
    /// exists. When the host cannot tell, the answer is "plenty": the write itself then reports a full disk (the
    /// program refuses a drive it cannot read; a host folder is not a DOS drive). Settable for tests.</summary>
    public Func<string, long> DiskFree { get; set; } = folder =>
    {
        try
        {
            string? dir = Path.GetFullPath(folder);
            while (dir is not null && !Directory.Exists(dir))
                dir = Path.GetDirectoryName(dir);
            return dir is null ? long.MaxValue : new DriveInfo(dir).AvailableFreeSpace;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return long.MaxValue;
        }
    };

    /// <summary>The slot's save is there already (the program's test of <c>SAVGAMx.DAT</c>).</summary>
    private bool SlotExists(char letter) =>
        SaveFolder is { } f && File.Exists(Path.Combine(f, GoldBox.Data.Module.Por.PorEngineSave.FileName(letter)));

    /// <summary>
    /// The party menu's Save before Begin (0x19D9C → 0x1FD3E): the unstarted game as the program saves it
    /// (<see cref="GoldBox.Data.Por.PorGame.UnstartedSave"/>, interface state 0), written as an engine save
    /// <c>x.json</c> into <see cref="SaveFolder"/>; the menu's Load takes it back into the menu. After such a Load
    /// (<paramref name="loaded"/>) the loaded game's memory is saved instead
    /// (<see cref="GoldBox.Data.Por.PorGame.SaveAtPartyMenu"/>). Returns null when written, else what went wrong.
    /// </summary>
    public string? SaveAtPartyMenu(char letter, EclParty party, GoldBox.Data.Games.IGameContent content,
        GoldBox.Data.Por.PorGame? loaded = null)
    {
        if (SaveFolder is null)
            return "NO SAVE FOLDER.";
        try
        {
            char build = SaveBook.BuildLetter(letter);
            var save = SaveBook.Finish(loaded is not null ? loaded.SaveAtPartyMenu(party, build)
                : GoldBox.Data.Por.PorGame.UnstartedSave(content, party, build), letter);
            BeginSave(letter, "menu");
            if (Qol is { } qol)
                save = qol.Attach(save);
            var path = WriteSave(letter, save);
            Log.Add($"saved slot {letter} (party menu) to {path}");
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "SAVE FAILED: " + e.Message;
        }
    }

    /// <summary>The camp menu is up (the position line says CAMPING, DS:49F3 = 2).</summary>
    public bool Camping => Interface == Venue.Camp;
}

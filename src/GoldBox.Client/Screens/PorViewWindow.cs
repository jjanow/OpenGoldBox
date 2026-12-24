using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The view window of the 16-colour games (Pool of Radiance, Curse, Silver Blades) in the art the player chose
/// (<see cref="ClientArt"/>): the 3D view and area map, the overland, the encounter, camp and treasure pictures with their
/// animation, Curse's big pictures and the end game's scenes.
/// </summary>
public sealed class PorViewWindow : ViewWindow
{
    private readonly PorGame _game;
    private readonly ClientPlayer _player;
    private readonly ScriptRunner _runner;
    private readonly ClientArt _art;

    public PorViewWindow(PorGame game, ClientPlayer player, ScriptRunner runner, ClientArt art)
    {
        _game = game;
        _player = player;
        _runner = runner;
        _art = art;
        game.Loop.Redrawn += () =>
        {
            player.PositionLineErased = false; // the step redraws the position line (0x17707)
            player.ViewDrawn(); // the view replaces the picture, sprite or blank on screen
            Interlocked.Increment(ref _viewRedraws); // and a picture kept on screen (DrawView)
        };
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
    }

    public override TextFont Font => _game.Art.Font;
    public override bool Wide => CotabBigPicture() is not null;
    public override bool ViewBox => !OverlandUi.Commands(_game) || (OverlandUi.Shown(_game) && OverlandBoxed);
    public override bool StatusShown =>
        PositionLineShown(_player.Interface, CotabPictures.Applies(_game.Memory) || SotsbPictures.Rules(_game.Memory))
        && !_player.PositionLineErased;
    public override int PictureFrame => _player.HeldPictureFrame ?? _anim.Shown;

    public override void Update(PlayerRequest? pending)
    {
        var shown = ShownPicture;
        _anim.Show(shown);
        if (_player.PictureRecolour?.TakeHandoff() is { } handoff) // $4CFF's menu wait ended: one index for both ways
            _anim.Resume(handoff.Shown, handoff.Next);
        for (int steps = _player.TakePictureFrameSteps(); steps > 0; steps--) // Curse's CALL $6803
            _anim.CallStep(shown is null ? 0 : ShownDelays(shown).Count);
        bool everyPass = pending is ChoiceRequest { EveryPass: true } or HallMenuRequest { EveryPass: true }
            or KeyRequest { EveryPass: true };
        if ((everyPass || pending is ChoiceRequest { Animates: true }) && shown is not null)
        {
            var delays = ShownDelays(shown);
            if (everyPass) // $4AFF ≠ 0: a frame on every pass (0x2CDD6), one Client update each (ScriptRunner.EveryPass)
                delays = new uint[delays.Count];
            _anim.Tick(_runner.Clock.Elapsed, delays, _runner.AnimationSpeed);
            _player.PictureUndrawn = false; // the menu draws the frames (a camp picture loaded by START 0x3379 case 2 too)
        }
    }

    public override void MenuOpened() => _anim.MenuOpened(_runner.Clock.Elapsed);

    public override void Draw(IndexedFrame f, PlayerRequest? pending)
    {
        if (CotabBigPicture() is { } big)
            DrawBigPicture(f, big, pending);
        else
            DrawView(f, Font);
    }

    public override bool DrawPicture(IndexedFrame f) => ShownPicture is { } picture
        && _art.Pictures.Draw(f, X, Y, picture, PictureFrame, _player.PictureRecolour);

    public override bool DrawGlyph(IndexedFrame f, int col, int row, char glyph) => _art.Runes?.Draw(f, col, row, glyph) == true;

    public override GameAction? Travel(int x, int y) => OverlandUi.Click(_game, x, y);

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
        if (!CotabPictures.Applies(m) && !SotsbPictures.Rules(m)) // SotSB's loader tpov_0178:00ec keeps Curse's rule (:0308)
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

    /// <summary>The camp's PIC: SotSB's and CoK's 0x3B (<c>tpov_0151:3031</c> / CoK <c>tpov_00e6:2c17</c> mode 2), else 0x1D.</summary>
    public static int CampPictureOf(GoldBox.Core.Ecl.EclMemory m) => SotsbPictures.Rules(m) ? SotsbPictures.CampPicture : CampPicture;

    /// <summary>The loot's PIC: SotSB's 0x3C (<c>tpov_0151:3031</c> mode 6; DOSBox-X s156: the treasure page), else 1.</summary>
    public static int LootPictureOf(GoldBox.Core.Ecl.EclMemory m) => SotsbPictures.Rules(m) ? SotsbPictures.LootPicture : LootPicture;

    /// <summary>The PIC file's disk for <paramref name="id"/>: SotSB's loader's fixed files (<see cref="SotsbPictures.PicDisk"/>), else the disk byte.</summary>
    public static int PicDisk(GoldBox.Core.Ecl.EclMemory m, int id) => DkkPictures.Applies(m) ? DkkPictures.PicDisk(id, m.Disk) : SotsbPictures.Applies(m) ? SotsbPictures.PicDisk(id, m.Disk) : m.Disk;

    /// <summary>The SPRIT file's disk for <paramref name="id"/>: Death Knights' fixed file (<see cref="DkkPictures.SpriteDisk"/>), else the disk byte.</summary>
    public static int SpriteDisk(GoldBox.Core.Ecl.EclMemory m, int id) => DkkPictures.Applies(m) ? DkkPictures.SpriteDisk(id, m.Disk) : m.Disk;

    /// <summary>
    /// Curse's big picture on the screen (<see cref="EclMemory.BigPictureShown"/>, cotab-ecl.md section 5b), or null: the
    /// camp and the venues draw their own layouts over it (Curse's redraw <c>tpov_00ed:2a29</c> modes 2 and 6).
    /// </summary>
    private BigPictureDraw? CotabBigPicture() =>
        (CotabPictures.Applies(_game.Memory) || SotsbPictures.Rules(_game.Memory)) && _player.Interface is null && !_player.Camping && _player.Scene is null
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
    private void DrawBigPicture(IndexedFrame f, BigPictureDraw big, PlayerRequest? pending)
    {
        if (big.Id != 0xFF)
            _art.Pictures.DrawBig(f, 8, 8, big.Id, DkkPictures.Applies(_game.Memory) ? DkkPictures.FileOfDisk(big.Disk) : big.Disk);
        foreach (var (id, disk) in big.Placed ?? []) // Gateway's, each at its own place
            _art.Pictures.DrawBig(f, 0, 0, id, disk, seeThrough: true, ownPlace: true);
        if (CokOverland.MarkerCell(_game.Memory, big.Id) is var (markerColumn, markerRow))
            _art.Pictures.DrawOverlandMarker(f, markerColumn * 8, markerRow * 8);
        if (big.PartyListOver)
        {
            // The switch's end drew the list over the picture (tpov_00ed:0798; DOSBox-X s127): cells 17–38 of each
            // member's row cleared first (root:17fd), and of the row after the last.
            int members = _game.Memory.Party?.Members.Count ?? 0;
            for (int row = 4; row <= 4 + members; row++)
                Chrome.Clear(f, 17, row, 22);
            PartyList(f);
        }
        if (big.ViewOver && (_game.Loop.InView3D || _game.Loop.InTileMap))
        {
            // A 3D view redraw since (tpov_0116:0820): the view alone over the picture, no box; then the position line.
            _game.DrawView(f, X, Y, _game.Loop.ShowAreaMap);
            f.FillRect(17 * 8, 15 * 8, 22 * 8, 8, 0); // the line's cells 17–38 cleared over the picture (DOSBox-X s117)
            StatusLine(f);
        }
        if (ShownPicture is { } picture)
            _art.Pictures.Draw(f, X, Y, picture, PictureFrame, _player.PictureRecolour);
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

    /// <summary>
    /// Whether the interface's redraw draws the position line. PoR (START 0x3379): cases 1 (shop, temple) and 6 (loot)
    /// draw none. Curse (<c>tpov_00ed:2a29</c>): mode 1 ends in the party list and the position line <c>:2b66</c>, so
    /// the shop's and the temple's menu keep the line on row 15, on entry and after Buy / Heal and View (DOSBox-X s127:
    /// "5,2 N 00:01" under the party list); mode 6 (loot) draws the list only. SotSB's <c>tpov_0151:3031</c> mode 1 the
    /// same (DOSBox-X s156: "14,6 S 00:01" under the shop's menu).
    /// </summary>
    internal static bool PositionLineShown(Venue? venue, bool cotab) => venue switch
    {
        Venue.Loot => false,
        Venue.Shop => cotab,
        _ => true,
    };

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

    
    /// <summary>Takes the view box's 88 × 88 pixels of <paramref name="f"/> as what the window shows now.</summary>
    private void KeepView(IndexedFrame f)
    {
        var now = _viewOnScreen ??= new byte[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                now[y * Size + x] = f[X + x, Y + y];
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
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    f[X + x, Y + y] = keptView[y * Size + x];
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
        else if (!_game.Loop.InView3D && !_game.Loop.InTileMap)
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
            // CoK's town menus (script 17: $4BE6 = 0 over a map) draw no view either: the box holds the script's PICTURE.
            if (!GoldBox.Core.Ecl.Profiles.EclProfiles.IsKrynn(_game.Memory.Profile) && !(CotabPictures.Applies(_game.Memory) && (_player.Camping || _player.Interface is not null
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
            _game.DrawView(f, X, Y, _game.Loop.ShowAreaMap);
            if (!marker.Covered)
                DrawOverlandMarker(f, marker.Draw);
        }
        else if (CotabPictures.GtsfViewOff(_game.Memory))
            KeepView(f); // the box stays as the layout left it, blank
        else
        {
            _game.DrawView(f, X, Y, _game.Loop.ShowAreaMap);
            KeepView(f);
        }
        // SotSB's shop and temple (tpov_0151:3031 mode 1) draw the loaded PIC set's first frame at (3, 3) again, not a
        // blank box (DOSBox-X s156: the shopkeeper's picture under the shop's menu). CoK's tpov_00e6:2c17 mode 1 the same
        // with $4BE6 = 0; with a view it draws the last head + body. Death Knights' tpov_00cf:2db0 always draws the set, and
        // the bank's name under it in the vault (mode 7).
        if (_player.VaultName is { } vault)
            Chrome.Text(f, font, 1, 15, vault.ToUpperInvariant(), Chrome.Green);
        bool venueBlank = _player.Interface == Venue.Shop && !SotsbPictures.Applies(_game.Memory)
            && !GoldBox.Core.Game.EncounterHost.VenueDrawsPicture(_game.Memory);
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
            && _art.Pictures.Draw(f, X, Y, venuePicture, _anim.Frame))
        {
            // The first menu after a Save or a Load drew the loaded frames in the box ($4AFF; ClientPlayer.VenuePictureOver).
        }
        else if (venueBlank)
        {
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[X + x, Y + y] = 0;
            // ... and the last head + body given to the loader (DS:49FD / 49FE), the parts the files have.
            var (head, body) = _player.VenuePortrait;
            _art.Pictures.DrawVenuePortrait(f, X, Y, head, body, _game.Memory.Disk);
        }
        else if (_player.ViewBlanked && (CotabPictures.Applies(_game.Memory) || SotsbPictures.Rules(_game.Memory)))
        {
            // Curse's CLEARBOX (tpov_003c:2d38): the layout root:1466 with its gold box, the inside blank (SotSB's
            // tpov_0050:318c: its layout root:1c69, the same box).
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[X + x, Y + y] = 0;
            // ... and a loaded sprite set's first frame over it (tpov_0110:000a; a PIC set clears ViewBlanked).
            if (_player.ViewPicture is { Kind: ViewPictureKind.SpriteSetFrame } set)
                _art.Pictures.Draw(f, X, Y, set);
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
                    f[X + x, Y + y] = 0;
        }
        else if (ShownPicture is { } picture && _art.Pictures.Draw(f, X, Y, picture, PictureFrame, _player.PictureRecolour))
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
                _art.Pictures.Draw(f, X, Y, kept.Picture, kept.Frame);
        }
        else if (_player.ViewOverlay is { } lines)
        {
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    f[X + x, Y + y] = 0;
            for (int i = 0; i < lines.Length && i < 11; i++)
                Chrome.Text(f, font, 3, 3 + i, lines[i].Length > 11 ? lines[i][..11] : lines[i], Chrome.Yellow);
        }
    }
}

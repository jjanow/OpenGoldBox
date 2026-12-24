using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Explore;

/// <summary>A command of the 3D explore screen (command routine GAME.OVR 0x17054).</summary>
public enum AreaCommand
{
    /// <summary>Up arrow: the forward key (0x16D58), vector 0, the step (0x17438), vector 1.</summary>
    Forward,
    /// <summary>Left arrow: facing + 6. No script, no time.</summary>
    TurnLeft,
    /// <summary>Right arrow: facing + 2.</summary>
    TurnRight,
    /// <summary>Down arrow: facing + 4.</summary>
    TurnAround,
    /// <summary>A: area map on/off, unless $49FB ≠ 0.</summary>
    AreaMap,
    /// <summary>S: Search mode on/off ($6DCA bit 0). Steps then cost 10 minutes.</summary>
    Search,
    /// <summary>L: Look: $6DCA |= 2, 10 minutes, then vector 1 alone with $6DCA = 1.</summary>
    Look,
    /// <summary>E: Encamp (0x3B19): vector 2, the camp menu, vector 3 when a rest was interrupted.</summary>
    Encamp,
    /// <summary>
    /// Overland (DS:49FA 2–4) arrows (0x17390–0x173BD): Up / Right / Down / Left set the facing to 0 / 2 / 4 / 6 and
    /// end the command; vector 0, the overland step (<see cref="Overland.Step"/>), the redraw and vector 1 follow.
    /// Ignored in the 3D view; the 3D commands Forward, the turns and A are ignored on the overland (its command
    /// line, DS:04DF, has no A, and its arrows do not turn).
    /// </summary>
    TravelNorth,
    TravelEast,
    TravelSouth,
    TravelWest,
    /// <summary>V: View 0x21AED, on both lines (<see cref="AreaLoop.MenuCommand"/>; not through <see cref="AreaLoop.Execute"/>).</summary>
    View,
    /// <summary>C: Cast 0x17CD2, on both lines (<see cref="AreaLoop.MenuCommand"/>; not through <see cref="AreaLoop.Execute"/>).</summary>
    Cast,
    /// <summary>
    /// No key: Curse's command read in a game mode other than 4 returns at once (<see cref="AreaLoop.ReadsNoKey"/>,
    /// <c>tpov_0099:08df</c>), and the loop runs vector 0, the step's mode test (no step), the redraw and vector 1.
    /// </summary>
    Pass,
    /// <summary>
    /// CoK's overland diagonals (<c>tpov_0092:09ec</c> in game mode 3: PgUp / PgDn / End / Home set the facing to
    /// 1 / 3 / 5 / 7 and end the read, as the four arrows set 0 / 2 / 4 / 6). Ignored everywhere else.
    /// </summary>
    TravelNorthEast,
    TravelSouthEast,
    TravelSouthWest,
    TravelNorthWest,
}

/// <summary>Messages the explore loop itself shows (the program's own fixed texts are not reproduced).</summary>
public enum AreaMessage
{
    /// <summary>A pressed where $49FB ≠ 0 (cs:0x97B, shown in colour 14).</summary>
    NoAreaMapHere,
    /// <summary>An overland step onto a river tile while $4AA2 = 0 (GAME.OVR cs:0x7F4 of the unit at 0x166CB, colour 14).</summary>
    RiverBlocks,
}

/// <summary>The player-facing side of the explore loop that is not an ECL host call.</summary>
public interface IAreaUi
{
    /// <summary>
    /// The door menu (0x17480 / 0x175BF): one choice from <paramref name="choices"/>, or null for Exit (any other key).
    /// Throw to abandon the command.
    /// </summary>
    DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices);

    /// <summary>The step was refused or a door try failed (the program plays its bump sound, DS:2622).</summary>
    void Bump();

    /// <summary>A wait of the program's own (CRT Delay), e.g. Curse's move Delay(50) (<c>tpov_0099:0813</c>).</summary>
    void Hold(TimeSpan time) { }

    void Message(AreaMessage message);

    /// <summary>
    /// The camp menu (0x196A0: rest, memorise, …; camp.md, the Client's CampScreens): returns the "rest interrupted"
    /// flag the program's rest loop returns (true = vector 3 runs).
    /// </summary>
    bool Camp();

    /// <summary>The command line's V: View 0x21AED on the current member; its exit draws START 0x3379 (0x21D4F).</summary>
    void View() { }

    /// <summary>The command line's C: Cast 0x17CD2 (the camp Magic menu's routine) outside the camp.</summary>
    void Cast() { }
}

/// <summary>
/// The area loop of PoR DOS v1.3 (GAME.OVR 0x403E, with the command routine 0x17054, the forward key 0x16D58, the step
/// 0x17438 and the move 0x16E06), program read s11. It owns the map in memory and runs the area script's vectors in
/// the VM. The party position is the VM's (<see cref="EclMemory.Position"/>): scripts move the party too.
/// One generator (<see cref="Rng"/>) serves RANDOM and the door rolls, so the draws come in program order.
/// </summary>
public sealed class AreaLoop : IMapWalk
{
    /// <summary>VM cells the loop uses: $6DC9 (step cancel, 255), $6DCA (search/look mode), $6DD5 (left the map),
    /// $49F0/$49F1 (previous x, y), $49F2 (previous script), $49FB (no area map), $49E6 (3D view).</summary>
    public const ushort CancelStep = 0x6DC9, SearchMode = 0x6DCA, PreviousX = 0x49F0, PreviousY = 0x49F1,
        PreviousScript = 0x49F2, NoAreaMap = 0x49FB, View3DCell = 0x49E6;

    /// <summary>
    /// VM $4AFF (word [DS:49D2]+0x3FE; the save's third wall-set slot cell, $4AFC + 3): the menu routine 0x2CC8C animates
    /// the picture's frames when its own flag is set or this cell is not 0 (0x2CD5D–0x2CD6D, with frames in the table,
    /// DS:6ABF), and clears the cell at its end (0x2CFAD); nothing else in START.EXE or GAME.OVR writes it (P s41). A
    /// Load brings the save's value (non-zero after any save: the wall-set slots), so the first menu after a Load with
    /// no command line between animates: after a training hall's Load of a camp save the script's HMENU animated the
    /// camp picture START 0x3379 case 2 had loaded (DOSBox-X s39 / s41), while after a start-up Load the command line
    /// clears it first (an HMENU in the first step's vector 0 stays on its first frame, DOSBox-X s24 / s41), and a loaded
    /// game's vector 4 runs before any menu (PICTURE 2 + HMENU there animates, DOSBox-X s41). The engine keeps the
    /// program's zero apart from the cell (<see cref="EclMemory.MenuAnimates"/>). Every menu of the routine clears it, the
    /// camp's, hall's and venues' too (the Client's front end after each answered menu, s42). While it is set the routine
    /// moves to the next frame on every pass without waiting for the frame's delay (0x2CDD6; the Client one update per
    /// frame, user s42), and it draws the loaded frame table over whatever page is up: DOSBox-X s43, PICTURE 2 over the
    /// hall's page after each hall Save while the picture is in the table (the Client's <c>ClientPlayer.MenuAsked</c>).
    /// </summary>
    public const ushort MenuAnimateCell = 0x4AFF;

    public AreaLoop(EclVm vm, TurboPascalRandom rng, IAreaUi ui)
    {
        Vm = vm;
        Rng = rng;
        Ui = ui;
        vm.ScriptSwitchEventByte = _ => EventHere();
    }

    public EclVm Vm { get; }
    public EclMemory Memory => Vm.Memory;

    /// <summary>
    /// The program's sound calls here (docs/re/sound.md section 2.4): the step cue in the move (0x16E09), on turning left or
    /// right (0x171DB / 0x17220) and after a command whose redraw finds x or y changed (0x4215). The bump is
    /// <see cref="IAreaUi.Bump"/>. None by default.
    /// </summary>
    public Sound.ISoundSink Sound { get; set; } = GoldBox.Core.Sound.NoSound.Instance;

    /// <summary>
    /// The effect timeout 0x23DCC (count, unit) that the clock routine 0x241A1 runs after every advance (a step, Look,
    /// the CLOCK opcode through <see cref="AreaHost"/>): <see cref="GoldBox.Core.Game.CampTime.TimeOutEffects(EclMemory, byte[], bool, int, int, Action{EclCharacter, byte[]})"/>
    /// with the session's flags. Null: the clock alone.
    /// </summary>
    public Action<int, int>? EffectTimeout { get; set; }

    /// <summary>0x241A1: the game clock (<see cref="GameClock.Advance"/>), then <see cref="EffectTimeout"/>.</summary>
    public void AdvanceClock(int unit, int count)
    {
        GameClock.Advance(Memory, unit, count);
        EffectTimeout?.Invoke(count, unit);
    }
    public TurboPascalRandom Rng { get; }
    public IAreaUi Ui { get; }

    /// <summary>The 3D map in memory (null until a LOADFILES loaded one, or outdoors).</summary>
    public AreaMap? Map { get; private set; }

    /// <summary>The overland map (<see cref="Overland"/>), or null when the content has none (no overland step then).</summary>
    public OverlandMap? OverlandMap { get; set; }

    /// <summary>
    /// The column where the overland x = 0 of view mode m (2–4) sits: the program's DS:3C76[m], a module's area
    /// <c>overland.column</c>. Null: no overland step.
    /// </summary>
    public Func<int, int?>? OverlandColumn { get; set; }

    /// <summary>Reads GEO&lt;disk&gt; block id; null when there is none.</summary>
    public Func<int, int, AreaMap?>? MapSource { get; set; }

    /// <summary>Called after a new map is in memory (the Client re-renders, the encounter host gets the planes).</summary>
    public event Action<AreaMap>? MapLoaded;

    /// <summary>The door-menu flags DS:6DDE–6DE0 (reset by every completed step).</summary>
    public DoorMenuFlags DoorFlags { get; } = new();

    /// <summary>DS:6AAC: the area map is shown instead of the 3D view.</summary>
    public bool ShowAreaMap
    {
        get => Memory.AreaMapShown;
        private set => Memory.AreaMapShown = value;
    }

    /// <summary>Every VM run of the last command (for diagnostics: a fault or an unhandled opcode ends one).</summary>
    public List<EclRunResult> Runs { get; } = [];

    /// <summary>DS:49FF: the party was defeated; the area loop ends (the caller leaves the area).</summary>
    public bool Defeated => Vm.ExternalStop || Ended;

    /// <summary>
    /// The redraw 0x2DCF4 draws the 3D view: DS:49FA = 1 or $49E6 ≠ 0 (0x2DCFA–0x2DD15: $49E6 ≠ 0 makes the mode 1);
    /// modes 2–4 with $49E6 = 0 are the overland (<see cref="Overland.Shown"/>), any other mode draws nothing.
    /// Curse's redraw <c>tpov_010d:00ba</c> tests its own cell $4BE6 (area word 0x1CC) and no view mode
    /// (<see cref="EclAreaLoopRules.ViewModeDraws3D"/>); the cell is the profile's view flag.
    /// </summary>
    public static bool Draws3D(EclMemory m) =>
        (m.Profile.AreaLoop.ViewModeDraws3D && m.ViewMode == 1) || m.Read(m.Profile.Cells.ViewFlag) != 0
        || (m.Profile.AreaLoop.SecondViewFlag is { } second && m.Read(second) != 0) // SotSB $4C38
        || CotabPictures.TileMap(m); // Gateway draws its overland as a view

    /// <summary>
    /// The 3D view is up (<see cref="Draws3D"/>) and a map is in memory. A loaded game always has one: a Load that reads
    /// no map leaves the program's buffer as it was (PorGame.Loaded, view3d.md "No map loaded: the map buffer").
    /// </summary>
    public bool InView3D => Map is not null && Draws3D(Memory) && !CotabPictures.TileMap(Memory);

    /// <summary>Gateway's overland tiles are up (<see cref="CotabPictures.TileMap"/>) and a map is in memory.</summary>
    public bool InTileMap => Map is not null && CotabPictures.TileMap(Memory);

    public bool SearchOn => (ReadCell(SearchCell) & 1) != 0;

    /// <summary>
    /// True when the VM applies the step's mode and cancel rules (Curse, <see cref="EclAreaLoopRules.StepGameMode"/>):
    /// the command loop goes through <see cref="EclVm.ForwardKey"/> and <see cref="EclVm.RunStepAfterRead"/> with
    /// <see cref="VmStep"/> as the host's part, on the profile's cells (Curse $7EC9 / $7ECA / $7ED5, stored raw).
    /// </summary>
    public bool VmSteps => Vm.Profile.AreaLoop.StepGameMode is not null;

    /// <summary>
    /// The next command read takes no key (<see cref="EclAreaLoopRules.CommandLineGameMode"/>: Curse outside game mode
    /// 4): the front end runs <see cref="AreaCommand.Pass"/> instead of waiting at a command line.
    /// </summary>
    public bool ReadsNoKey => Vm.Profile.AreaLoop.CommandLineGameMode is { } mode && Memory.GameMode != mode
        && !(CokOverlandMode && Vm.Profile.AreaLoop.OverlandReadCell is { } read && (Memory.Cell(read) ?? 0) != 0);

    /// <summary>
    /// CoK's overland game mode (DS:4B49 = <see cref="EclAreaLoopRules.OverlandStepGameMode"/>, 3): the command read
    /// <c>tpov_0092:09ec</c> takes the eight directions (the arrows are the same keys: Up / Right / Down / Left set the
    /// facing 0 / 2 / 4 / 6, so <see cref="AreaCommand.Forward"/> and the turns count as travel there) and Encamp, while
    /// <see cref="EclAreaLoopRules.OverlandReadCell"/> is set (<see cref="ReadsNoKey"/>).
    /// </summary>
    public bool CokOverlandMode => Vm.Profile.AreaLoop.OverlandStepGameMode is { } mode && Memory.GameMode == mode;

    /// <summary>The overland command line takes the commands: PoR's view modes 2–4, or CoK's game mode 3.</summary>
    public bool OverlandCommands => Overland.Commands(Memory) || CokOverlandMode;

    private static bool IsTravel(AreaCommand c) => c is AreaCommand.TravelNorth or AreaCommand.TravelEast
        or AreaCommand.TravelSouth or AreaCommand.TravelWest or AreaCommand.TravelNorthEast or AreaCommand.TravelSouthEast
        or AreaCommand.TravelSouthWest or AreaCommand.TravelNorthWest;

    /// <summary>
    /// The keys that end the command read (PoR 0x17054, read s127; Curse <c>tpov_0099:08df</c>, s125): in the 3D view
    /// (PoR DS:49FA = 1, Curse's mode 4) E, L and the Up arrow (after the forward key 0x16D58; a refused step ends it
    /// too); on PoR's overland (DS:49FA 2–4) E, L and each of the four arrows; and the read that takes no key
    /// (<see cref="AreaCommand.Pass"/>). The turns, A, S, C, V and every other key loop inside the routine.
    /// </summary>
    public bool EndsRead(AreaCommand command) => command switch
    {
        AreaCommand.Pass or AreaCommand.Look or AreaCommand.Encamp => true,
        AreaCommand.Forward or AreaCommand.TurnLeft or AreaCommand.TurnRight or AreaCommand.TurnAround when CokOverlandMode => true,
        AreaCommand.Forward => !Overland.Commands(Memory),
        AreaCommand.TravelNorthEast or AreaCommand.TravelSouthEast or AreaCommand.TravelSouthWest
            or AreaCommand.TravelNorthWest => CokOverlandMode,
        AreaCommand.TravelNorth or AreaCommand.TravelEast or AreaCommand.TravelSouth or AreaCommand.TravelWest => OverlandCommands,
        _ => false,
    };

    /// <summary>
    /// The command read's way out (PoR 0x17054's last lines <c>tpov_0072:0d22</c>–<c>:0d3a</c>, Curse
    /// <c>tpov_0099:0b35</c>): when DS:84E4 (Curse DS:8B80, <see cref="EclMemory.TextWindowCleared"/>) is 0, the text
    /// window (1, 17)–(38, 22) is cleared (START 0x4047(22, 38, 17, 1)) and the byte set to 1. True: the caller clears
    /// the window before the command runs. So a text a script printed (PRINT, PRINTCLR, VMENU, ENCMENU) stays through
    /// turns, A, S, C and V and goes at the next key that ends the read; a text from anything else is not cleared here.
    /// </summary>
    public bool ReadClearsTextWindow(AreaCommand command)
    {
        if (!EndsRead(command) || Memory.TextWindowCleared)
            return false;
        Memory.TextWindowCleared = true;
        return true;
    }

    /// <summary>The door and step rules of the running game (<see cref="EclAreaLoopRules.Doors"/>).</summary>
    public DoorRuleSet Doors => Vm.Profile.AreaLoop.Doors;

    /// <summary>The running game's "no area map" cell (<see cref="EclAreaLoopRules.NoAreaMapCell"/>; PoR $49FB, Curse $4BFB).</summary>
    public ushort NoAreaMapCell => Vm.Profile.AreaLoop.NoAreaMapCell ?? NoAreaMap;

    /// <summary>The area map and the position line's "x,y " are allowed here (the cell is 0).</summary>
    public bool AreaMapAllowed => Memory.Read(NoAreaMapCell) == 0;

    /// <summary>
    /// The redraw keeps the area map here: <see cref="AreaMapAllowed"/> and, on SotSB, $4CFD = 255
    /// (<see cref="EclAreaLoopRules.AreaMapOnCell"/>; the cell holds the big-map x in the stitched areas,
    /// docs/automap.md "Stitched areas"). The automap follows this; the A command tests only the first.
    /// </summary>
    public bool AreaMapKept =>
        AreaMapAllowed && !(Vm.Profile.AreaLoop.AreaMapOnCell is { } on && Memory.Read(on) != 0xFF);

    private ushort SearchCell => VmSteps ? Vm.Profile.AreaLoop.SearchModeCell ?? SearchMode : SearchMode;

    private ushort ReadCell(ushort cell) =>
        VmSteps ? Memory.Cells6B00[cell - Vm.Profile.Cells.CharacterView] : Memory.Read(cell);

    // Curse's command read and Look store the area cells straight (tpov_0099:08df, OVR 0x4184); PoR through the writer.
    private void WriteCell(ushort cell, ushort value)
    {
        if (VmSteps)
            Memory.StoreRaw(cell, value);
        else
            Memory.Write(cell, value);
    }

    /// <summary>
    /// The last Curse command the VM ran (<see cref="VmSteps"/>: the step, the Look path or the camp). When its
    /// <c>AreaLoopEnded</c> is set (DS:4FE0: PROGRAM 3, or DAMAGE killing the whole party) the area loop has ended
    /// (<see cref="Ended"/>): the program's main loop then runs the new-game init <c>tpov_0060:06e5</c> (the VM memory
    /// and the party list cleared) and goes back to the start menu <c>tpov_00a7:01cc</c> (root:0292 onwards).
    /// </summary>
    public EclCommandResult? LastVmCommand { get; private set; }

    /// <summary>LOADFILES of map <paramref name="id"/> (the GEO loader 0x2F9BE always re-reads the block, undoing door edits).</summary>
    public void LoadMap(int id)
    {
        var map = MapSource?.Invoke(Memory.Disk, id);
        if (map is null)
        {
            Vm.Diagnostics.Add($"LOADFILES: no GEO{Memory.Disk} block {id}");
            return;
        }
        SetMap(map);
    }

    /// <summary>Puts a map in memory (also used when a save is loaded: the load re-reads map $49C5).</summary>
    public void SetMap(AreaMap map)
    {
        Map = map;
        if (Ecl.Profiles.EclProfiles.IsGtsf(Memory.Profile))
        {
            map.TileFaces = () => CotabPictures.TileMap(Memory);
            var p = Memory.Position;
            p.WallAheadRead = () =>
                Memory.Cells4900[CotabPictures.GtsfWayAheadCell - 0x4B00] = (ushort)map.Passage((sbyte)p.X, (sbyte)p.Y, p.Facing);
        }
        UpdateBounded();
        MapLoaded?.Invoke(map);
    }

    /// <summary>
    /// Whether off-map squares read 0 instead of wrapping while script <c>s</c> runs (<see cref="AreaMap.Bounded"/>).
    /// Default: PoR's program rule (GAME.OVR 0x2EC5D, scripts 0 and 10); a module sets it from its areas' <c>noWrapOffMap</c>.
    /// </summary>
    public Func<int, bool> NoWrapOffMap { get; set; } = s => s is 0 or 10;

    private void UpdateBounded()
    {
        if (Map is not null)
            Map.Bounded = NoWrapOffMap(Vm.CurrentScript);
    }

    /// <summary>The event accessor 0x2EE71 for the party's square (0 with no map).</summary>
    public byte EventHere() => Map is null ? (byte)0 : (byte)Map.Event(Memory.Position.X, Memory.Position.Y);

    /// <summary>Raised at each view redraw (after the step or its bump, and the other callers of <see cref="Redraw"/>).</summary>
    public event Action? Redrawn;

    /// <summary>
    /// Raised after a step command's vectors have run (Curse / SotSB: vector 0, the step or its cancel, vector 1). Ours,
    /// for the automap: SotSB's block 32 moves the party through a door in vector 0 and cancels the step ($7EC9 = 255),
    /// so no redraw follows the move, and its CALL $2DCB redraw comes before the step vector counts the step into the
    /// big-map pair (DOSBox-X s169); here both are done (docs/automap.md "Stitched areas").
    /// </summary>
    public event Action? StepEnded;

    /// <summary>
    /// The last step command reached the step but did not take it (Curse / SotSB: a script set $7EC9 ≥ 255 in vector 0,
    /// or the game mode allowed no step), so the step's view redraw, and with it the position line, did not run. The
    /// Client keeps the line as last drawn then: SotSB's block 32 door move (DOSBox-X s169: "1,13 N" stays up after the
    /// move until the next draw; docs/automap.md "Stitched areas").
    /// </summary>
    public bool StepSkipped { get; private set; }

    /// <summary>
    /// A step command's vectors are running (Curse / SotSB: from vector 0 to the end of vector 1). Curse's stitched
    /// scripts count the step into their big-map pair in vector 1, after the step's redraw: the automap records them
    /// at <see cref="StepEnded"/> only (docs/automap.md "Stitched areas").
    /// </summary>
    public bool StepCommandRunning { get; private set; }

    /// <summary>
    /// Raised when a turn (0x2ED72, then 0x2EEF4) or the area map toggle (0x2EEF4) draws the 88 × 88 view (or the area
    /// map) into the window: whatever picture was there is gone, as at a redraw, but nothing else of 0x2DCF4 runs (no
    /// event byte, no area-map switch-off). DOSBox-X (s42): after a hall Load of a camp save, View and Escape left the
    /// box blank (START 0x3379 case 2), and Left drew the view there, CAMPING kept.
    /// </summary>
    public event Action? ViewDrawn;

    /// <summary>Any of <see cref="Redrawn"/>, <see cref="ViewDrawn"/>, <see cref="StepEnded"/> and the VM's script
    /// switch's redraw (<see cref="EclVm.ScriptSwitchRedrawn"/>).</summary>
    public event Action? Seen
    {
        add
        {
            Redrawn += value;
            ViewDrawn += value;
            StepEnded += value;
            Vm.ScriptSwitchRedrawn += value;
        }
        remove
        {
            Redrawn -= value;
            ViewDrawn -= value;
            StepEnded -= value;
            Vm.ScriptSwitchRedrawn -= value;
        }
    }

    /// <inheritdoc/>
    public void Land(int x, int y, int facing)
    {
        if (Map is not { } map)
            return;
        var p = Memory.Position;
        (p.X, p.Y, p.Facing) = ((byte)x, (byte)y, (byte)facing);
        p.WallAhead = (byte)map.Wall(x, y, facing);
        p.EventByte = EventHere();
        DoorFlags.Reset();
        Redraw();
    }

    /// <summary>
    /// An overland arrow set the party's facing: the position line shows the new facing from here on (DOSBox-X and
    /// FS-UAE s68: the river's message on row 24 stands under "18,19 E" after East from 18,19 N), before the step.
    /// </summary>
    public event Action? TravelFacingSet;

    /// <summary>
    /// The view redraw's state part (0x2DCF4): the event byte of the party's square is read again; the area map is
    /// switched off where $49FB ≠ 0. The program does this when DS:49FA = 1 or $49E6 ≠ 0 (0x2DCFA–0x2DD15).
    /// </summary>
    public void Redraw()
    {
        // Curse tpov_010d:00ba: with DS:4FE0 set (PROGRAM 3, a DAMAGE that left no member in play) nothing is read,
        // stored or drawn: the event byte DS:722D, the sky DS:7224 and the window stay as they were.
        if (Memory.Profile.AreaLoop.RedrawSkippedOnLeaveArea && Vm.LeaveArea)
            return;
        ViewOverBigPicture();
        Redrawn?.Invoke();
        if (Overland.Shown(Memory))
        {
            // 0x2DD10 → 0x2DE39 (the tiles) and 0x2DB87 (the marker, which advances DS:6DDC).
            Overland.Redrawn(Memory);
            return;
        }
        if (Map is null || !Draws3D(Memory))
            return;
        if (InterfaceMarker is not null)
            InterfaceMarkerCovered = true;
        Memory.Position.EventByte = EventHere();
        CotabBackdrop.LatchSky(Memory);
        SotsbPictures.LatchSky(Memory); // tpov_0174:0034's DS:89D2 (read s173)
        if (!AreaMapKept)
            ShowAreaMap = false; // SotSB: also unless $4CFD = 255 (tpov_0174's redraw, sotsb-party.md section 4a)
    }

    /// <summary>
    /// Curse's 3D view draw <c>tpov_0116:0820</c> (a step's, a turn's, the area map's) draws the view's 88 × 88 pixels
    /// alone: a big picture on the screen stays around it (<see cref="BigPictureDraw.ViewOver"/>; cotab-ecl.md section 5b).
    /// </summary>
    private void ViewOverBigPicture()
    {
        // SotSB's 3D view draw tpov_017e:0815 (read s173, sotsb13) is Curse's shape: the backdrop :017b, the pieces :0429
        // at depths 2, 1, 0 and the flush root:3cc4, or the area map :0000; the same 88 x 88 pixels alone.
        if ((CotabPictures.Applies(Memory) || SotsbPictures.Rules(Memory)) && Memory.Read(Memory.Profile.Cells.ViewFlag) != 0
            && Memory.BigPictureShown is { ViewOver: false } big)
            Memory.BigPictureShown = big with { ViewOver = true };
    }

    /// <summary>
    /// DS:6DDC, the overland marker's animation counter (0–5): the frame the next overland redraw draws
    /// (<see cref="Overland.MarkerFrame"/>); each redraw advances it. The frame on screen is the one before it, with
    /// the frame <see cref="MarkerCounter"/> itself drawn over it while <see cref="OverlandInterfacePending"/>.
    /// Held in <see cref="EclMemory.MarkerCounter"/> (a load keeps the session's value, see PorGame's loaded entry).
    /// </summary>
    public int MarkerCounter
    {
        get => Memory.MarkerCounter;
        set => Memory.MarkerCounter = value;
    }

    /// <summary>
    /// The overland interface is drawn when the command routine starts in modes 2–4 with DS:49F9 &lt; 2 (0x17285, START
    /// 0x36FE): the ICON frames are loaded, the view is redrawn (tiles and marker, frame c) and the marker drawn once
    /// more alone (frame c + 1, over the first). True while that is still to come for the next command: a Client
    /// shows the view as it will look then (DOSBox-X: frames 2 and 3 after a load).
    /// </summary>
    public bool OverlandInterfacePending => Overland.Commands(Memory) && Memory.PreviousViewMode < 2 && !_interfaceDrawn;

    /// <summary>
    /// The overland interface was drawn in this run of the command routine. Only the keys that end the routine reach
    /// 0x173E7 (DS:49F9 := DS:49FA: the arrows, L, E); S, C, V and the member keys loop back to its key read (0x1738A /
    /// 0x173D5 → 0x172E3), so the interface is drawn once per routine entry, not once per key.
    /// </summary>
    private bool _interfaceDrawn;

    /// <summary>The command routine's start (0x17054): on the overland with DS:49F9 &lt; 2, the interface (START 0x36FE).</summary>
    private void EnterCommandRoutine()
    {
        if (!OverlandInterfacePending)
            return;
        // START 0x370B redraws (0x2DCF4; the tiles and a marker, 0x2DB87, only when it draws the overland), then 0x3710
        // draws the marker alone; each 0x2DB87 advances DS:6DDC. With $49E6 != 0 the redraw draws the 3D view, so the
        // lone marker is frame c and the counter goes on by one (DOSBox-X s43: DS:6DDC 1 after a start-up Load).
        bool tiles = Overland.Shown(Memory);
        int c = MarkerCounter;
        MarkerCounter = (c + (tiles ? 2 : 1)) % 6;
        Memory.MarkerFacing = Memory.Position.Facing; // drawn before the command's key sets a new facing
        Memory.MarkerDrawnTwice = tiles; // frame c + 1 over frame c, until the next redraw
        MarkerSlots[0] = 0; // 0x17285–0x172D5: ICON 0, 1, 2 into the animation slots 9, 10, 11
        MarkerSlots[1] = 1;
        MarkerSlots[2] = 2;
        Memory.InterfaceState = 3; // START 0x3701
        _interfaceDrawn = true;
        OverlandLayout = true;
        // With $49E6 != 0 the interface's redraw draws the 3D view (from the map buffer) and its lone marker goes over it.
        InterfaceMarker = tiles ? null : new OverlandMarkerDraw(Overland.Position(Memory), c, Memory.Position.Facing);
        InterfaceMarkerCovered = false;
    }

    /// <summary>
    /// The overland interface (START 0x36FE) drew its window layout (GAME.OVR 0x2E03F: windows (1, 1)–(15, 15),
    /// (17, 1)–(38, 15), (1, 17)–(38, 22) in that order, so the text box's top edge runs through cell (16, 16) with no
    /// joint and there is no inner box; DOSBox-X s43: no joint at (16, 16) on the overland). Cleared when START 0x3379
    /// draws the 3D layout (<see cref="DrawInterface"/>: 0x32CA ends with the (1, 1)–(15, 15) window, joint at (16, 16)).
    /// </summary>
    public bool OverlandLayout { get; private set; }

    /// <summary>
    /// The interface's lone marker (0x2DB87 after the redraw, START 0x371C) when the redraw drew the 3D view instead of
    /// the tiles (DS:49FA 2–4 with $49E6 != 0, e.g. a save of location type 2 with $49E6 = 1: DOSBox-X s43 showed the 3D
    /// view of the map buffer with the horseman over its top-left corner). It stays on the screen: a later 3D redraw
    /// draws the 88 × 88 view over the part inside it (<see cref="InterfaceMarkerCovered"/>; DOSBox-X: after a step the
    /// part outside the view was still there). Null when the tiles were drawn, or after START 0x3379.
    /// </summary>
    public OverlandMarkerDraw? InterfaceMarker { get; private set; }

    /// <summary>A screen with its own windows (the camp, a venue, a fight) was drawn: the overland interface's layout and
    /// its lone marker are gone.</summary>
    public void OtherLayoutDrawn()
    {
        OverlandLayout = false;
        InterfaceMarker = null;
    }

    /// <summary>A 3D redraw since <see cref="InterfaceMarker"/> was drawn (the view is over its inner part).</summary>
    public bool InterfaceMarkerCovered { get; private set; }

    /// <summary>0x173E7: the command routine ends with DS:49F9 := DS:49FA (the next entry draws no overland interface).</summary>
    private void LeaveCommandRoutine()
    {
        Memory.PreviousViewMode = Memory.ViewMode;
        _interfaceDrawn = false;
    }

    /// <summary>
    /// START 0x3379 while exploring, by DS:49F3 (<see cref="EclMemory.InterfaceState"/>): the window layout (0x32CA:
    /// cases 2 and 4 with the 3D view's box, 3 without), then for 3 and 4 the view redraw 0x2DCF4 (<see cref="Redraw"/>),
    /// for 2 the camp's picture (PIC 0x1D, 0x2E170); then the party list (0x1307) and the position line (0x34AB).
    /// <see cref="InterfaceDrawn"/> is raised first (the windows come before the view).
    /// </summary>
    public void DrawInterface()
    {
        OverlandLayout = false;
        InterfaceMarker = null;
        byte state = Memory.InterfaceState;
        // Curse's redraw tpov_00ed:2a29: outdoors (DS:4FD3 = 3) the big picture again (cotab-ecl.md section 5b); other
        // modes draw their own layout over it.
        if (CotabPictures.Applies(Memory))
            CotabPictures.InterfaceRedraw(Memory, Memory.Read(Memory.Profile.Cells.ViewFlag) == 0, Vm.LeaveArea);
        else if (SotsbPictures.Rules(Memory))
            SotsbPictures.InterfaceRedraw(Memory, Vm.LeaveArea); // SotSB's tpov_0151:3031, CoK's tpov_00e6:2c17
        bool redraws = state is 3 or 4 && SotsbPictures.RedrawsView(Memory, state);
        InterfaceDrawn?.Invoke(state);
        if (redraws)
            Redraw();
    }

    /// <summary>
    /// Curse's 3D layout <c>root:1466</c> with the party list and the position line and no view redraw (the LOADFILES /
    /// LOADPIECES handler's end <c>tpov_003c:0d8d</c>): <see cref="InterfaceDrawn"/> with state 4 alone. A big picture
    /// on the screen is drawn over.
    /// </summary>
    public void DrawLayout()
    {
        OverlandLayout = false;
        InterfaceMarker = null;
        Memory.BigPictureShown = null;
        InterfaceDrawn?.Invoke(4);
    }

    /// <summary>
    /// START 0x3379 drew the screen for the interface state passed (<see cref="DrawInterface"/>): every window again
    /// (the text box blanked, the cursor kept), the party list and the position line; raised before the view redraw.
    /// </summary>
    public event Action<byte>? InterfaceDrawn;

    /// <summary>
    /// C and V on the command line (0x17054: 3D 0x170F8 / 0x1710F, overland 0x1731C / 0x17327): Cast 0x17CD2 (3D only
    /// when the current member's status 0x10C is 0; the overland branch has no check) and View 0x21AED. Neither ends the
    /// routine: no vector, no time, no step; the position line is drawn again (0x17266 / 0x173D9) and the key read
    /// loops. View's exit (0x21D4F) and Cast's end after a list (0x17D96) draw START 0x3379 (<see cref="DrawInterface"/>,
    /// called by the screens). On the overland the interface comes first as for every key (<see cref="EnterCommandRoutine"/>).
    /// </summary>
    public void MenuCommand(AreaCommand command)
    {
        if (Ended || command is not (AreaCommand.View or AreaCommand.Cast))
            return;
        if ((command == AreaCommand.Pass) != ReadsNoKey)
            return; // a key where the read takes none, or a pass where it waits for one
        Memory.MenuAnimates = false; // the command line's menu 0x2CC8C ended (0x2CFAD: $4AFF := 0)
        EnterCommandRoutine();
        if (command == AreaCommand.View)
            Ui.View();
        else if (Overland.Commands(Memory) || Memory.Party?.Current is not { } who || who[CreatureField.Status] == 0)
            Ui.Cast();
    }

    /// <summary>
    /// The ICON blocks in the marker's animation slots 9, 10, 11 (each slot holds block b and b + 128): 0, 1, 2 as the
    /// overland interface loads them (0x17285–0x172D5: ICON 0 → 9, 1 → 10, 2 → 11). The icon editor changes slot 11
    /// on the overland (<see cref="IconEditorDone"/>) until the next interface load.
    /// </summary>
    public int[] MarkerSlots { get; } = [0, 1, 2];

    /// <summary>The overland interface's slot load (0x17285–0x172D5): ICON 0, 1, 2 into marker slots 9, 10, 11.</summary>
    public void ReloadMarkerSlots()
    {
        MarkerSlots[0] = 0;
        MarkerSlots[1] = 1;
        MarkerSlots[2] = 2;
    }

    /// <summary>
    /// The end of the icon editor 0x1D1AC (the camp's Alter Icon): with DS:49FA &gt; 1 (0x1D843) it loads ICON block 0
    /// into icon slot 11 and block 1 into slot 12 (0x1D84A–0x1D879; the editor itself used slot 12). Slot 11 is the
    /// marker's third animation slot, which held block 2: until the overland interface loads the slots again (an entry
    /// from a 3D area), marker counters 4 and 5 draw ICON blocks 0 and 128 instead of 2 and 130 (DOSBox-X s25: after
    /// Alter Icon on the overland and a walk the marker went 0, 128, 0, 128, 1, 129, 0 for counters 4, 5, 0 … 4, a
    /// program bug, kept). Slot 12 is not a marker slot: nothing to show.
    /// </summary>
    public void IconEditorDone()
    {
        if (Memory.ViewMode > 1)
            MarkerSlots[2] = 0;
    }

    /// <summary>Runs a vector; after a NEWECL, the new script's vectors (0x3EFA).</summary>
    public EclRunResult Run(int vector)
    {
        var r = Vm.RunVector(vector);
        Runs.Add(r);
        if (Vm.ScriptChanged) // DS:442F stays set until followed (0x41A1, 0x4230, 0x4159)
        {
            r = Vm.FollowScriptChanges();
            Runs.Add(r);
            UpdateBounded();
        }
        return r;
    }

    /// <summary>One command, as the area loop runs it after the command routine returns (or inside it, for turns).</summary>
    public void Execute(AreaCommand command)
    {
        StepSkipped = false;
        if (command is AreaCommand.View or AreaCommand.Cast)
        {
            MenuCommand(command); // no vector, no step: the routine reads the next key
            return;
        }
        Runs.Clear();
        LastVmCommand = null;
        if (Ended)
            return;
        Memory.MenuAnimates = false; // the command line's menu 0x2CC8C ended (0x2CFAD: $4AFF := 0)
        if (VmSteps)
            Vm.CommandRead(!_afterCampOrLook); // Curse tpov_0099:08df: clears $7EC9; a top-of-loop read writes $4BF2
        else
        {
            Vm.CommandRead();
            Memory.Write(CancelStep, 0); // 0x17060: every command read starts with $6DC9 = 0
        }
        if (CokOverlandMode)
        {
            // CoK tpov_0092:09ec, mode 3: the arrows set the facing (Up 0, Right 2, Down 4, Left 6) as PgUp / PgDn / End
            // / Home do the diagonals; besides them only E (Encamp) is on the line.
            command = command switch
            {
                AreaCommand.Forward => AreaCommand.TravelNorth,
                AreaCommand.TurnRight => AreaCommand.TravelEast,
                AreaCommand.TurnAround => AreaCommand.TravelSouth,
                AreaCommand.TurnLeft => AreaCommand.TravelWest,
                _ => command,
            };
            if (!IsTravel(command) && command is not (AreaCommand.Encamp or AreaCommand.Pass))
                return;
        }
        else if (command is AreaCommand.TravelNorthEast or AreaCommand.TravelSouthEast or AreaCommand.TravelSouthWest
                 or AreaCommand.TravelNorthWest)
            return; // CoK's overland only
        bool overland = OverlandCommands;
        if (overland ? command is AreaCommand.Forward or AreaCommand.TurnLeft or AreaCommand.TurnRight
                or AreaCommand.TurnAround or AreaCommand.AreaMap
            : command is AreaCommand.TravelNorth or AreaCommand.TravelEast or AreaCommand.TravelSouth
                or AreaCommand.TravelWest)
            return; // not on this mode's command line (0x17054: DS:49FA = 1 or 2–4 branch)
        EnterCommandRoutine();
        switch (command)
        {
            case AreaCommand.TravelNorth: Memory.Position.Facing = Facing.North; break;
            case AreaCommand.TravelEast: Memory.Position.Facing = Facing.East; break;
            case AreaCommand.TravelSouth: Memory.Position.Facing = Facing.South; break;
            case AreaCommand.TravelWest: Memory.Position.Facing = Facing.West; break;
            case AreaCommand.TravelNorthEast: Memory.Position.Facing = 1; break;
            case AreaCommand.TravelSouthEast: Memory.Position.Facing = 3; break;
            case AreaCommand.TravelSouthWest: Memory.Position.Facing = 5; break;
            case AreaCommand.TravelNorthWest: Memory.Position.Facing = 7; break;
        }
        if (IsTravel(command))
            TravelFacingSet?.Invoke();
        switch (command)
        {
            case AreaCommand.TurnLeft:
                Sound.Cue(GoldBox.Core.Sound.SoundCue.Step);
                Turn(Facing.Left(Memory.Position.Facing));
                return;
            case AreaCommand.TurnRight:
                Sound.Cue(GoldBox.Core.Sound.SoundCue.Step);
                Turn(Facing.Right(Memory.Position.Facing));
                return;
            case AreaCommand.TurnAround: Turn(Facing.Back(Memory.Position.Facing)); return;
            case AreaCommand.AreaMap:
                if (AreaMapAllowed && !CotabPictures.TileMap(Memory)) // Gateway tpov_00a3:0905: no A on its overland
                {
                    ShowAreaMap = !ShowAreaMap;
                    ViewOverBigPicture();
                    ViewDrawn?.Invoke(); // 0x2EEF4
                }
                else
                    Ui.Message(AreaMessage.NoAreaMapHere);
                return;
            case AreaCommand.Search:
                WriteCell(SearchCell, (ushort)(ReadCell(SearchCell) ^ 1));
                return;
            case AreaCommand.Look:
                WriteCell(SearchCell, (ushort)(ReadCell(SearchCell) | 2));
                AdvanceClock(GameClock.TenMinutes, 1);
                break;
            case AreaCommand.Forward:
                if (VmSteps)
                {
                    // Curse tpov_0099:0765: the face test, then the edge cell $7ED5
                    var q = Memory.Position;
                    Vm.ForwardKey((byte)(Map?.Passage(q.X, q.Y, q.Facing) ?? DoorBarrier.Impassable));
                }
                else
                    ForwardKey();
                break;
        }

        LeaveCommandRoutine(); // 0x173E7: the command routine ends with DS:49F9 := DS:49FA
        // The area loop (0x40DB–0x40FA): $49F2 = the current block after the command read, except for the read that
        // follows a camp or a Look (0x4172–0x418F reads the next command and goes straight back to 0x40FF; s52).
        if (!_afterCampOrLook && !VmSteps) // Curse's command read wrote $4BF2 itself
            Memory.Write(PreviousScript, (ushort)Vm.CurrentScript);
        _afterCampOrLook = false;
        try
        {
            // 0x4118 / 0x4192 / 0x41AF: with DS:49FF already set when the command routine returns (a vector 4 at the
            // entry destroyed the party) the loop runs no camp, Look, vector or step: only a pending script switch
            // (0x41A1 → 0x3EFA, whose vectors then run nothing), and it ends (0x423B). ecl-format.md "DS:49FF in a switch", AreaLoopProgramTests.
            if (Vm.ExternalStop)
            {
                if (Vm.ScriptChanged)
                {
                    Runs.Add(Vm.FollowScriptChanges());
                    UpdateBounded();
                }
                return;
            }
            if (command == AreaCommand.Encamp && VmSteps)
            {
                // Curse OVR 0x399D: the camp routine tpov_003c:3094 (vector 2, the camp menu, vector 3 after an
                // interrupted rest; no switch after a NEWECL), then the view redraw tpov_010d:00ba.
                var camp = LastVmCommand = Vm.RunCampCommand();
                Runs.Add(camp.Last);
                Redraw();
                _afterCampOrLook = true;
                return;
            }
            if (command == AreaCommand.Encamp)
            {
                Encamp();
                _afterCampOrLook = true;
                // 0x4172 → 0x40FF: a camp vector that destroyed the party goes back with the same key, so 0x4192 /
                // 0x41A1 follow a NEWECL left by vector 2 or 3 (0x3EFA) before the loop ends (ecl-format.md "DS:49FF in a switch").
                if (Vm.ExternalStop && Vm.ScriptChanged)
                {
                    Runs.Add(Vm.FollowScriptChanges());
                    UpdateBounded();
                }
                return;
            }
            if (ReadCell(SearchCell) > 1)
            {
                if (VmSteps)
                {
                    // OVR 0x4184: $7ECA = 1, the view redraw, vector 1, the switch after a NEWECL, then bit 0 back
                    Redraw();
                    var look = LastVmCommand = Vm.RunLookCommand();
                    Runs.Add(look.Last);
                    UpdateBounded();
                }
                else
                    LookRun();
                _afterCampOrLook = true;
                return;
            }

            if (VmSteps)
            {
                // Curse OVR 0x41AF–0x4302: vector 0, the step tpov_0099:0b80 (the VM's mode and cancel rules, then the
                // host's face, door menu and move), the step sound, vector 1 and the switches (EclVm.RunStepAfterRead).
                EclCommandResult cmd;
                bool stepped = false;
                StepCommandRunning = true;
                try { cmd = LastVmCommand = Vm.RunStepAfterRead(_ => { stepped = true; VmStep(); }); }
                finally { StepCommandRunning = false; }
                StepSkipped = cmd.Stepped && !stepped;
                Runs.Add(cmd.Last);
                UpdateBounded();
                StepEnded?.Invoke();
                if (cmd.PositionChanged)
                    Sound.Cue(GoldBox.Core.Sound.SoundCue.Step); // DS:25C2 when x or y changed or is negative
                return;
            }

            // Vector 0, then (unless the script changed or the party is defeated) the step and vector 1.
            var r = Vm.RunVector(0);
            Runs.Add(r);
            if (Vm.ScriptChanged)
            {
                Runs.Add(Vm.FollowScriptChanges());
                UpdateBounded();
                return;
            }
            if (Defeated || r.Reason is not EclStopReason.Exit)
                return;
            Memory.Write(PreviousX, Memory.Position.X);
            Memory.Write(PreviousY, Memory.Position.Y);
            Step();
            Redraw();
            if (Memory.Position.X != Memory.Read(PreviousX) || Memory.Position.Y != Memory.Read(PreviousY))
                Sound.Cue(GoldBox.Core.Sound.SoundCue.Step); // 0x4215
            // The pass right before vector 1: the close-up flag DS:84E0 cleared (0x421E) and DS:84E1, the picture's
            // animation arm, set (0x4223); HMENU / ENCMENU animate only while both are set. Vector 0 runs before it, so a
            // PICTURE there after a start-up load (DS:84E1 still 0) does not animate (DOSBox-X s24).
            Memory.PictureShown = false;
            Memory.PictureArmed = true;
            Run(1);
        }
        finally
        {
            // 0x4245: when DS:49FF is set the area loop ends and clears it (the party was destroyed).
            if (Vm.ExternalStop)
            {
                Vm.ExternalStop = false;
                _ended = true;
            }
            // Curse: the command ended the area loop by DS:4FE0 (EclVm cleared the flag, as the loop's end does).
            if (VmSteps && LastVmCommand?.AreaLoopEnded == true)
                _ended = true;
        }
    }

    /// <summary>
    /// The area loop has ended (PoR: the party was destroyed, DS:49FF); no more commands run. Curse: a command ended it by
    /// DS:4FE0 (<see cref="LastVmCommand"/>), or the flag is still set from the entry (vector 4 or its switch ran
    /// PROGRAM 3 or a wipe: the program's loop <c>tpov_003c:3758</c> then reads no command at all).
    /// The demo's entry ends it too (<see cref="EclVm.DemoEntryRan"/>: SotSB sets no leave flag there).
    /// </summary>
    public bool Ended => _ended || (VmSteps && (Vm.LeaveArea || Vm.DemoEntryRan));
    private bool _ended;

    /// <summary>0x4172: the camp or Look path ended; the next command read does not write $49F2.</summary>
    private bool _afterCampOrLook;

    /// <summary>
    /// $49F2 as the next command read leaves it (0x40DB–0x40FA): the current block, or the cell as it is after a camp
    /// or a Look. For a save made at the command line as a camp Save would make it (QoL SAVE ANYWHERE, AUTOSAVE).
    /// </summary>
    public ushort PreviousScriptAtRead => _afterCampOrLook ? Memory.Read(PreviousScript) : (ushort)Vm.CurrentScript;

    /// <summary>
    /// The camp routine 0x3B19: vector 2, the camp menu (0x196A0), vector 3 if the rest was interrupted, redraw. Both
    /// vectors run through the run loop 0x3EB7 alone: a NEWECL there is not followed here (no 0x3EFA); the script-changed
    /// flag stays set and the next command's vector 0 (0x41A1) or a Look's vector 1 (0x4159) follows it (s52: Core had
    /// followed it at once, vectors 4, 0, 1 before the camp menu). The camp menu opens after a NEWECL too, and after a
    /// vector 2 that destroyed the party (DS:49FF set by DAMAGE): 0x3B19 opens 0x196A0 whatever, and neither tests
    /// DS:49FF (s60). Vector 3 then runs nothing (0x3EB7 tests DS:49FF before the first opcode), and the area loop
    /// ends at 0x4172. Only the engine's own stops (a fault, the step budget, a missing input answer) skip the menu:
    /// the program has no such run.
    /// </summary>
    private void Encamp()
    {
        var r = Vm.RunVector(2);
        Runs.Add(r);
        if (r.Reason is EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.ExternalStop && Ui.Camp())
            Runs.Add(Vm.RunVector(3));
        Redraw();
    }

    /// <summary>0x4132: vector 1 alone with $6DCA = 1, then bit 0 of the old value back (Look, or $6DCA &gt; 1).</summary>
    private void LookRun()
    {
        ushort keep = (ushort)(Memory.Read(SearchMode) & 1);
        Memory.Write(SearchMode, 1);
        Redraw();
        Run(1);
        Memory.Write(SearchMode, keep);
    }

    private void Turn(int facing)
    {
        var p = Memory.Position;
        p.Facing = (byte)facing;
        p.WallAhead = (byte)(Map?.Wall(p.X, p.Y, facing) ?? 0);
        ViewOverBigPicture();
        ViewDrawn?.Invoke(); // 0x2EEF4
    }

    /// <summary>
    /// The forward key (0x16D58): $6DD5 = 0; when the party's own face is not impassable and the square ahead is off
    /// the 16×16 grid, $6DD5 = 1 (the position is clamped to the edge it already is on). An impassable face on the map
    /// edge leaves $6DD5 = 0.
    /// </summary>
    public void ForwardKey()
    {
        Memory.Write(EclVm.EdgeStepCell, 0);
        var p = Memory.Position;
        if (Map is null || Map.Passage(p.X, p.Y, p.Facing) == DoorBarrier.Impassable)
            return;
        int nx = (sbyte)p.X + Facing.DeltaX(p.Facing), ny = (sbyte)p.Y + Facing.DeltaY(p.Facing);
        if (!AreaMap.InMap(nx, ny))
            Memory.Write(EclVm.EdgeStepCell, 1);
    }

    /// <summary>
    /// The step after vector 0 (0x17438, read whole s52): only in the 3D view (DS:49FA = 1) or on the overland (2–4);
    /// there it is cancelled when the script set $6DC9 ≥ 255 ($6DC9 back to 0; in any other mode $6DC9 is left as it
    /// is); else by the party's own face: 1 moves, 2/3 open the door menu (one try), 0 refuses. A refused step or
    /// failed try bumps.
    /// </summary>
    public void Step()
    {
        if (Memory.ViewMode != 1 && !Overland.Commands(Memory))
            return;
        if (Memory.Read(CancelStep) >= 255)
        {
            Memory.Write(CancelStep, 0);
            return;
        }
        if (Overland.Commands(Memory))
        {
            // 0x1771B: DS:49FA 2–4 → the overland step 0x16EE3 (DS:49FA other than 1–4: no step at all).
            if (OverlandMap is { } om && OverlandColumn?.Invoke(Memory.ViewMode) is { } column
                && Overland.Step(Memory, om, column, AdvanceClock) == OverlandStep.River)
                Ui.Message(AreaMessage.RiverBlocks);
            return;
        }
        if (Memory.ViewMode != 1)
            return;
        if (Map is null)
            return;
        var p = Memory.Position;
        var barrier = Map.Passage(p.X, p.Y, p.Facing);
        bool moved = barrier switch
        {
            DoorBarrier.Passable => true,
            DoorBarrier.Locked or DoorBarrier.Barred => DoorMenu(barrier),
            _ => false,
        };
        if (moved)
            Move();
        else if (Doors.BumpOnRefusal)
            Ui.Bump();
    }

    /// <summary>
    /// The host's part of Curse's step <c>tpov_0099:0b80</c> (the VM has checked the game mode and $7EC9): DS:759A = 1
    /// (drawing), the face test <c>tpov_0116:0573</c>: 1 moves, 2 / 3 the door menu, 0 nothing; a move runs
    /// <see cref="Move"/>; then the view redraw. No bump sound in Curse (<see cref="DoorRuleSet.BumpOnRefusal"/>).
    /// </summary>
    public void VmStep()
    {
        if (CokOverlandMode)
        {
            // CoK tpov_0092:0e77, mode 3 (the VM checked $7EC9 < 0xFF): the overland step :08d5, the clock
            // tpov_00af:0549(3, 12) and the effect timeout through AdvanceClock (cok-explore.md section 4), the redraw.
            CokOverland.Step(Memory, Memory.Position.Facing, AdvanceClock);
            Redraw();
            return;
        }
        if (Map is null)
            return;
        var p = Memory.Position;
        var barrier = Map.Passage(p.X, p.Y, p.Facing);
        bool moved = barrier switch
        {
            DoorBarrier.Passable => true,
            DoorBarrier.Locked or DoorBarrier.Barred => DoorMenu(barrier),
            _ => false,
        };
        if (moved)
            Move();
        else if (Doors.BumpOnRefusal)
            Ui.Bump();
        Redraw();
    }

    private bool DoorMenu(DoorBarrier barrier)
    {
        if (!Doors.Menu)
            return false;
        var p = Memory.Position;
        var members = Memory.Party?.Members ?? [];
        var party = members.Select(DoorMember.FromCharacter).ToList();
        var choices = DoorRules.MenuChoices(barrier, party, DoorFlags, Doors);
        if (choices.Count == 0)
        {
            // PoR 0x166CB: only Exit left: the face becomes a wall. Curse's tpov_0099:003c is empty.
            if (Doors.SealWhenOnlyExit)
                DoorMap.Seal(Map!.Planes, p.X, p.Y, p.Facing);
            return false;
        }
        var choice = Ui.ChooseDoorAction(barrier, choices);
        if (choice is not { } c || !choices.Contains(c))
            return false;
        DoorAttempt a;
        switch (c)
        {
            case DoorAction.Bash:
                a = DoorRules.Bash(barrier, party, Rng, DoorFlags, Doors);
                break;
            case DoorAction.Pick:
                a = DoorRules.Pick(barrier, party, Rng, DoorFlags);
                break;
            default:
                // 0x16D13 only clears the slot and 0x17438 steps with no face set, so the program leaves the door
                // locked in the map. Original bug, fixed (user, s53): Knock sets both faces as Bash and Pick (0x167D4)
                a = DoorRules.Knock(party);
                if (a.Opened)
                    // The session's rest re-memorising, as every other cast; Gateway's own program keeps it too (tpov_00a3:071a: 0x9F)
                    members[a.Member][DoorMember.SpellSlotsOffset + a.KnockSlot] =
                        (byte)((Memory.KeepCastSpells ?? Ecl.Profiles.EclProfiles.IsGtsf(Vm.Profile)) ? DoorRules.KnockSpell | 0x80 : 0);
                break;
        }
        if (a.Opened)
            DoorMap.Open(Map!.Planes, p.X, p.Y, p.Facing);
        return a.Opened;
    }

    /// <summary>
    /// The move (0x16E06): one square ahead, wrapping 0 ↔ 15; wall ahead and event byte read again; the door flags
    /// reset; the clock advances 1 minute, or 10 with Search on.
    /// </summary>
    public void Move()
    {
        Sound.Cue(GoldBox.Core.Sound.SoundCue.Step); // 0x16E09
        if (Doors.MoveDelayMs > 0)
            Ui.Hold(TimeSpan.FromMilliseconds(Doors.MoveDelayMs)); // Curse tpov_0099:0813: Delay(50) after the sound
        var p = Memory.Position;
        int x = (sbyte)p.X + Facing.DeltaX(p.Facing), y = (sbyte)p.Y + Facing.DeltaY(p.Facing);
        x = x < 0 ? 15 : x > 15 ? 0 : x;
        y = y < 0 ? 15 : y > 15 ? 0 : y;
        p.X = (byte)x;
        p.Y = (byte)y;
        p.WallAhead = (byte)(Map?.Wall(x, y, p.Facing) ?? 0);
        DoorFlags.Reset();
        p.EventByte = EventHere();
        if (SearchOn)
            AdvanceClock(GameClock.TenMinutes, 1);
        else
            AdvanceClock(GameClock.Minutes, 1);
    }
}

/// <summary>A marker the overland interface drew alone: the overland square, the frame (counter 0–5) and the facing.</summary>
public sealed record OverlandMarkerDraw((int X, int Y) Square, int Frame, byte Facing);

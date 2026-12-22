namespace GoldBox.Core.Ecl.Profiles;

/// <summary>How the area loop follows a NEWECL (the script switch).</summary>
public enum EclScriptSwitchShape
{
    /// <summary>
    /// PoR (0x3EFA): vector 4, the view-mode rules for blocks 25–27, the redraw, vector 0 of the script now loaded, then
    /// vector 1 unless vector 0 switched again (ecl-format.md "Steps, doors and script switches").
    /// </summary>
    Por13,
    /// <summary>
    /// Curse (<c>tpov_003c:3677</c>, OVR 0x3F80; cotab-ecl.md section 7): every pass runs vector 4; the old-script cell is
    /// written after vector 4 only (when it did not switch again), then vectors 0 and 1 while no NEWECL ran. CoK's
    /// <c>tpov_003e:3b47</c> is the same switch (cok-ecl.md section 7.13, s221).
    /// </summary>
    Cotab,
}

/// <summary>
/// The area loop facts of one dialect the VM and a game host use (cotab-ecl.md section 7, section 10). Null or false: the dialect has
/// no such rule (SotSB's rules are read: sotsb-party.md section 4, G9 s160).
/// </summary>
public sealed record EclAreaLoopRules
{
    /// <summary>The script switch's shape.</summary>
    public required EclScriptSwitchShape ScriptSwitch { get; init; }

    /// <summary>
    /// The script a new game starts (the old-script cell is 0 at area-loop entry): Curse 1 (<c>tpov_003c:3758</c>,
    /// DS:8B78 := 1). Null: the dialect has no such rule in the area loop (PoR starts from its own menu code).
    /// </summary>
    public int? NewGameScript { get; init; }

    /// <summary>
    /// The new-game script when the flag <see cref="EclVm.NewGameAlternate"/> (Curse DS:4FD5, the demo flag) is set:
    /// Curse 82. Then only vector 4 runs and the party is removed (<c>tpov_00a7:3a25(1, 1)</c> until the list is empty).
    /// </summary>
    public int? NewGameAlternateScript { get; init; }

    /// <summary>
    /// The disk byte a new game sets with <see cref="NewGameScript"/> / <see cref="NewGameAlternateScript"/>: SotSB 2 /
    /// 1 (<c>tpov_0050:3db9</c>, DS:7420). Null: the disk is left as it is (Curse).
    /// </summary>
    public (byte Script, byte Alternate)? NewGameDisks { get; init; }

    /// <summary>
    /// The area loop's entry sets the leave-area flag when the demo flag is clear and no list member is in play (SotSB
    /// DS:67F5 = <c>tpov_0050:3d56</c>). False: the entry leaves the flag as it is (Curse).
    /// </summary>
    public bool EntryLeavesWhenPartyOut { get; init; }

    /// <summary>
    /// When the command loop ends (the leave-area flag), every list member is removed, the icon slot freed and the
    /// party size counted down (SotSB <c>tpov_00ef:38a4</c> per member, Ghidra's (1, 0)). False: the members stay (Curse:
    /// the main program's reset empties the list).
    /// </summary>
    public bool PartyRemovedAtEnd { get; init; }

    /// <summary>
    /// The PROGRAM id that sets the leave-area flag (Curse 3: DS:4FE0 := 1). While the flag is set the run loop
    /// dispatches nothing and the command loop does no step; the area loop clears it when it ends.
    /// </summary>
    public ushort? LeaveAreaProgramId { get; init; }

    /// <summary>
    /// The run loop dispatches nothing while the leave-area flag is set (Curse DS:4FE0, SotSB DS:67F5: the run loop
    /// <c>tpov_0050:3bf2</c> tests it before each opcode), so a DAMAGE that leaves no member in play ends the vector
    /// there and no later vector runs. False: the dialect has no such flag (PoR).
    /// </summary>
    public bool RunLoopStopsOnLeaveArea { get; init; }

    /// <summary>
    /// The game-mode bytes a changed write to the view flag ($4BE6) drives: the old mode is kept (Curse DS:4FD4, SotSB
    /// DS:67E8), then the mode (Curse DS:4FD3, SotSB DS:67E7) becomes <c>Cleared</c> for a value of 0, else <c>Set</c>.
    /// Curse (writer OVR 0x8E2A): 3 / 4. SotSB (OVR 0x9F68): 4 / 4. PoR: none.
    /// </summary>
    public (byte Cleared, byte Set)? ViewFlagGameModes { get; init; }

    /// <summary>
    /// The game mode the area loop stores at entry, straight into the byte (no writer): Curse DS:4FD3 := 4, then 3 when
    /// $4BE6 = 0 (<c>tpov_003c:3758</c>).
    /// </summary>
    public (byte Entry, byte ViewFlagClear)? EntryGameModes { get; init; }

    /// <summary>
    /// The area loop redraws after a loaded game's vector 4: Curse <c>tpov_003c:3852</c> (DS:8B88, DS:4FDB, DS:4FD3 ≠ 3;
    /// <c>EclVm.EntryRedraw</c>). PoR's first pass has its own rule (<c>EclVm.EntryDrawArmed</c>); SotSB's switch <c>tpov_0050:3c5c</c> redraws when
    /// DS:59B7 is set and not (DS:67E8 = 4 and DS:67E7 ≠ 4), or when both are 4 (read s160: display, not ported).
    /// </summary>
    public bool EntryRedraw { get; init; }

    /// <summary>
    /// The game mode COMBAT's handler stores last, straight into the byte (no writer, the kept mode untouched): Curse
    /// DS:4FD3 := 3 while $4BE6 = 0, else 4 (<c>tpov_003c:17e4</c>). PoR: none (its handler sets DS:49F3 by the view
    /// mode instead). SotSB: (3, 4), <c>tpov_0050:1a60</c> (s156).
    /// </summary>
    public (byte ViewFlagClear, byte ViewFlagSet)? CombatEndGameModes { get; init; }

    /// <summary>
    /// The view redraw draws the 3D view in view mode 1 whatever the view flag holds (PoR 0x2DCFA–0x2DD15: DS:49FA = 1
    /// or $49E6 ≠ 0). False: the view flag alone decides (Curse <c>tpov_010d:00ba</c>: area word 0x1CC, the cell
    /// $4BE6, ≠ 0; read s125). The cell is the profile's <c>Cells.ViewFlag</c> (<c>AreaLoop.Draws3D</c>).
    /// SotSB: false (its redraw <c>tpov_0174:0034</c>, read s127).
    /// </summary>
    public bool ViewModeDraws3D { get; init; }

    /// <summary>
    /// A second VM cell whose non-zero value also makes the redraw draw the 3D view (<c>AreaLoop.Draws3D</c>): SotSB's
    /// redraw <c>tpov_0174:0034</c> tests area words 0x1CC and 0x270, the cells $4BE6 and $4C38 (read s156). Null: the
    /// view flag alone.
    /// </summary>
    public ushort? SecondViewFlag { get; init; }

    /// <summary>
    /// The view redraw does nothing while the leave-area flag is set (Curse <c>tpov_010d:00ba</c>: DS:4FE0 ≠ 0 skips
    /// the event byte, the sky store DS:7224, the area-map switch-off, the view and the DS:759A clear; read s125).
    /// PoR's 0x2DCF4 does not test DS:49FF; SotSB's DS:67F5 does (read s127).
    /// </summary>
    public bool RedrawSkippedOnLeaveArea { get; init; }

    /// <summary>The script init stores the view flag = 1 straight into the area (Curse OVR 0x82C0: no mode switch).</summary>
    public bool InitStoresViewFlagRaw { get; init; }

    /// <summary>
    /// The script init leaves the loading-save flag set (Curse DS:4FDB): the area loop clears it after the first vector
    /// 4 and the switch that may follow. False: the init clears it (PoR DS:49F8).
    /// </summary>
    public bool InitKeepsLoadingFlag { get; init; }

    /// <summary>
    /// The edge cell the forward key sets and each script-switch pass clears: PoR $6DD5 (<see cref="EclVm.EdgeStepCell"/>),
    /// Curse $7ED5 (view offset 0x2D5, area offset 0x5AA). Null: not read (SotSB).
    /// </summary>
    public ushort? EdgeStepCell { get; init; }

    /// <summary>
    /// The Search / Look mode cell (area offset 0x594 in Curse): the command read's S key toggles bit 0 (PoR: Search, a step
    /// costs 10 minutes), L ORs in 2 (Look; the clock call tpov_00b6:03fa(2, 1), PoR's 10-minute advance); above 1 the command loop runs the Look
    /// path (vector 1 alone with the cell = 1, then bit 0 back). PoR $6DCA (<c>AreaLoop.SearchMode</c>, Look path
    /// 0x4132), Curse $7ECA (<c>tpov_0099:08df</c>; loop OVR 0x4184). Null: not read (SotSB).
    /// </summary>
    public ushort? SearchModeCell { get; init; }

    /// <summary>
    /// The "no area map" cell (globals word 0x1F6): not 0, the A command prints its message instead of the map, the
    /// view redraw clears the map flag and the position line leaves the "x,y " out. PoR $49FB (0x17254, START
    /// 0x34AB), Curse $4BFB (<c>tpov_0099:08df</c>, <c>tpov_00ed:2b66</c>; DOSBox-X s121: script 49 shows "S 03:00").
    /// Null: PoR's cell (<c>AreaLoop.NoAreaMap</c>; SotSB's not read).
    /// </summary>
    public ushort? NoAreaMapCell { get; init; }

    /// <summary>
    /// SotSB's second area-map cell (globals word 0x3FA, $4CFD; the view redraw, sotsb-party.md section 4a): the redraw clears
    /// the map flag unless it holds 255. The A command does not test it (it toggles the flag and draws the view). Null:
    /// no such cell (PoR, Curse).
    /// </summary>
    public ushort? AreaMapOnCell { get; init; }

    /// <summary>
    /// The stitched areas (docs/automap.md "Stitched areas"): the scripts that lay a big area over one 16 × 16 map and
    /// keep the party's big-map square in <see cref="StitchedPair"/>, with whether their rooms turn against the big map
    /// by its turn cell (SotSB $4CFF, block 32 only). Script → turns. Null: none.
    /// </summary>
    public IReadOnlyDictionary<int, bool>? StitchedScripts { get; init; }

    /// <summary>The stitched scripts' big-map pair (<see cref="StitchedScripts"/>): SotSB $4CFD / $4CFE, Curse $4C04 / $4C03.</summary>
    public StitchedPairCells? StitchedPair { get; init; }

    /// <summary>
    /// The stitched scripts whose big maps are told apart by a cell (SotSB's mines, scripts 49–51: $4C69, the level the
    /// lift's block 48 stores; Curse's part $4C08). Their stitched maps are keyed by <c>script × 1000 + the cell</c>
    /// (SotSB 49003 = "AREA 49 LEVEL 3"). Script → cell. Null: none.
    /// </summary>
    public IReadOnlyDictionary<int, StitchedLevelCell>? StitchedLevels { get; init; }

    /// <summary>
    /// The stitched scripts whose whole 16 × 16 map lies once on the big map, at a fixed offset (big = small + offset):
    /// the automap places them by it, not by the pair. SotSB block 81 (the frost giant village, offset 49, 79: both entries,
    /// block 82's entry pair and every step counted from them, read s170): its three escort moves and the uncounted
    /// door into the king's bedroom leave the pair one row lower (offset 49, 80), the scripts' own slips
    /// (docs/re/original-bugs.md), which would draw the village a row low.
    /// Null: none.
    /// </summary>
    public IReadOnlyDictionary<int, (int X, int Y)>? StitchedOffsets { get; init; }

    /// <summary>
    /// Per stitched script the wall type its step vector turns into a table move (the party is moved to another square
    /// through that face, which has barrier 0): the automap draws such faces as walked through. SotSB (read s170):
    /// blocks 80 and 82 wall 5 (<c>L8461</c> / <c>L82FF</c>), the mines 49–51 wall 1 (block 49 <c>L80FF</c>). Null: none.
    /// </summary>
    public IReadOnlyDictionary<int, int>? StitchedPassWalls { get; init; }

    /// <summary>
    /// Per stitched script the squares whose big-map square is known whatever the pair says (docs/automap.md "Pair
    /// slips", s190): the automap keeps a correction (<see cref="GoldBox.Core.Qol.AutomapState.PairFix"/>) that it sets, whenever the
    /// party stands on one, to the anchor's square less the pair, and adds to the pair until the script changes. For the
    /// scripts' own slips that leave the pair off for the rest of the stay while the position line keeps it (the s170
    /// rule of block 81): SotSB block 80's remorhaz push-back (<c>L8D09</c>), block 32's switch pass counting the
    /// wall ahead on arrival (<c>L8769</c> → <c>L87A5</c>) and its entry 9's table pair. Null: none.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<StitchedAnchor>>? StitchedAnchors { get; init; }

    /// <summary>
    /// The step-cancel cell a script sets to 255 or more in vector 0 to cancel the step: PoR $6DC9 (the host's
    /// <c>AreaLoop.Step</c>), Curse $7EC9 (area offset 0x592). Null: not read (SotSB).
    /// </summary>
    public ushort? StepCancelCell { get; init; }

    /// <summary>
    /// CoK: the game mode (DS:4B49 = 3) in which the movement routine <c>tpov_0092:0e77</c> takes the overland step
    /// <c>tpov_0092:08d5</c> (<see cref="Explore.CokOverland"/>) while <see cref="StepCancelCell"/> is below 0xFF (at
    /// 0xFF or above nothing happens and the cell is kept). The VM checks the mode and the cell
    /// (<see cref="EclVm.RunStepAfterRead"/>); the host's step (<c>AreaLoop.VmStep</c>) runs the move. Null: no
    /// such branch (the other games' overland is PoR's <c>Overland.Step</c> on the view modes).
    /// </summary>
    public byte? OverlandStepGameMode { get; init; }

    /// <summary>
    /// CoK: in <see cref="OverlandStepGameMode"/> the command read <c>tpov_0092:09ec</c> takes keys only while this cell
    /// is not 0 ($4CF7, area block +0x3EE; the overland script ECL1 block 16 sets it to 1 in its init and to 0 where
    /// it moves the party itself). Its keys there are the eight directions (they set the facing and end the read) and
    /// Encamp. With the cell at 0, and in any mode but 3 and 4, the read takes no key. Null: no such read.
    /// </summary>
    public ushort? OverlandReadCell { get; init; }

    /// <summary>
    /// CoK <c>tpov_0092:0e77</c>: in a game mode that is neither <see cref="StepGameMode"/> nor
    /// <see cref="OverlandStepGameMode"/> the movement routine clears <see cref="StepCancelCell"/> (Curse's
    /// <c>tpov_0099:0b80</c> leaves it). False: the cell is kept there.
    /// </summary>
    public bool StepCancelClearedInOtherModes { get; init; }

    /// <summary>
    /// Curse: the VM applies the step rules of <c>tpov_0099:0b80</c> itself (<see cref="EclVm.RunStepCommand"/>): the
    /// step runs only with this game mode (DS:4FD3 = 4, the 3D view); there <see cref="StepCancelCell"/> ≥ 255 cancels it
    /// and clears the cell. Every command read (<c>tpov_0099:08df</c>) clears the cancel cell first. Null: the host's
    /// step applies them (PoR <c>AreaLoop.Step</c>).
    /// </summary>
    public byte? StepGameMode { get; init; }

    /// <summary>
    /// The command read shows its menu and waits for keys only in this game mode (Curse <c>tpov_0099:08df</c>: DS:4FD3
    /// = 4; read s125). In any other mode it returns at once, so the command loop runs its pass (vector 0, no step,
    /// the redraw, vector 1, the switch after a NEWECL) again and again with no key: the overland script 80 lives in
    /// that loop (its vector 1 is the travel menu). DOSBox-X s125: a test script in mode 3 whose vector 0 prints a
    /// page and waits showed the page again after each key. The key byte the read returns there is an uninitialised
    /// local ((b) stack residue: the Client takes it as not E). Null: the read always waits (PoR). SotSB: 4
    /// (<c>tpov_00d6:08c3</c>).
    /// </summary>
    public byte? CommandLineGameMode { get; init; }

    /// <summary>The door menu's and step's game rules (docs/re/cotab-ecl.md section 7 "Doors"): PoR's unless set.</summary>
    public Doors.DoorRuleSet Doors { get; init; } = GoldBox.Core.Doors.DoorRuleSet.Por;

    /// <summary>
    /// Where DIV stores its remainder before the quotient, straight into the area: Curse $7F3F (OVR 0xAA3, area offset
    /// 0x67E). Null: no remainder store (PoR's VM: its handler 0xEE9 stores the quotient only, read s173). SotSB: $7F3F (<c>tpov_0050:0149</c>, s160). CoK: $7F3F (<c>tpov_003e:019a</c>).
    /// </summary>
    public ushort? DivRemainderCell { get; init; }

    /// <summary>
    /// The cells the command loop sets to the party's x, y before each step (PoR $49F0 / $49F1; Curse $4BF0 / $4BF1,
    /// OVR 0x4279–0x428E). Null: not read (SotSB).
    /// </summary>
    public (ushort X, ushort Y)? StepFromCells { get; init; }

    /// <summary>
    /// The step-from write sign-extends the position bytes (Curse: <c>(int)(char)DS:7229</c>); false: zero-extends
    /// (PoR's <c>AreaLoop</c>).
    /// </summary>
    public bool StepFromSignExtended { get; init; }

    /// <summary>
    /// The first of the seven game-clock words (minute segment, minutes, ten minutes, hour, day, month, years elapsed)
    /// the clock routine counts up: PoR $49C6 (0x241A1, <c>GameClock</c>), Curse $4BC6–$4BCC (<c>tpov_00b6:03fa</c>, read
    /// s93: the same routine and order, the carry <c>tpov_00b6:0317</c> with the same limits at DS:3E2C, the year carry
    /// ageing record word 0x76 over the list DS:6524). Null: not read (SotSB); the clock then does not move.
    /// </summary>
    public ushort? ClockFirstCell { get; init; } = 0x49C6;

    /// <summary>The year word's carry limit: PoR and Curse 256 (DS:363A / DS:3E2C), SotSB 100 (DS:4BFE).</summary>
    public ushort ClockYearLimit { get; init; } = 256;

    /// <summary>
    /// A year overflow ages every member and also subtracts the limit (SotSB <c>tpov_010c:0240</c>, which then sets
    /// DS:7D44 = 1: an age changed, so the next fight's end runs the ageing test, <see cref="Game.SotsbAging"/>). False: the members age and the year word keeps counting (PoR 0x240BE, Curse).
    /// </summary>
    public bool ClockYearWraps { get; init; }

    /// <summary>
    /// CoK: the clock's carry is <c>tpov_00af:0459</c> (<see cref="Game.CokMoons.Normalise"/>), whose hours' carry runs the
    /// moons' midnight advance (<see cref="Game.CokMoons.Midnight"/>); the clock advance <c>tpov_00af:0549</c> calls it after
    /// each add (s220 lane W). False: <see cref="Explore.GameClock.Normalise(ushort[], EclParty?, ushort, bool)"/>.
    /// </summary>
    public bool ClockKrynnMoons { get; init; }

    /// <summary>
    /// Each top-of-loop command read stores the running script id into the old-script cell while no switch is pending
    /// (Curse: $4BF2 := DS:8B78 when DS:47F9 = 0). PoR's <c>AreaLoop</c> does its own write ($49F2, 0x40DB–0x40FA), so
    /// its profile leaves this false.
    /// </summary>
    public bool CommandReadWritesScriptId { get; init; }
}

/// <summary>
/// The big-map pair of a dialect's stitched areas (docs/automap.md "Stitched areas"): x and y cells, SotSB's turn cell,
/// the x value that means "outside the big map" and when the scripts count a step into the pair.
/// </summary>
public sealed record StitchedPairCells(ushort X, ushort Y)
{
    /// <summary>The rooms' turn against the big map, 0–3 (SotSB $4CFF), for the scripts flagged in <see cref="EclAreaLoopRules.StitchedScripts"/>.</summary>
    public ushort? Turn { get; init; }

    /// <summary>
    /// SotSB 255: x or y holding it means the party is outside the big map (the 16 × 16 map is recorded as usual).
    /// Null (Curse): in a stitched script everything recorded goes onto the big map; a pair off it records nothing.
    /// </summary>
    public byte? Outside { get; init; }

    /// <summary>
    /// The scripts count a step into the pair after the step's redraw (Curse: vector 1, block 21 <c>L82C8</c>), so
    /// nothing is recorded on the big map while a step command runs; its end records (<c>AreaLoop.StepEnded</c>).
    /// SotSB counts it in vector 0, before the step.
    /// </summary>
    public bool CountedAfterStep { get; init; }
}

/// <summary>
/// A square of a stitched script whose big-map square is fixed (<see cref="EclAreaLoopRules.StitchedAnchors"/>): small
/// square (<paramref name="X"/>, <paramref name="Y"/>) lies on big square (<paramref name="Bx"/>, <paramref name="By"/>)
/// while every cell of <paramref name="When"/> holds its value (low byte).
/// </summary>
public sealed record StitchedAnchor(int X, int Y, int Bx, int By, IReadOnlyList<(ushort Cell, int Value)> When);

/// <summary>The cell of a stitched map's key (<see cref="EclAreaLoopRules.StitchedLevels"/>): the name shows <c>Word</c> and
/// the value plus <c>Shown</c> (SotSB "LEVEL" + 0, the program's level; Curse "PART" + 1).</summary>
public readonly record struct StitchedLevelCell(ushort Cell, string Word, int Shown = 0)
{
    /// <summary>
    /// A second cell of the key, for a script whose part holds several levels on one pair (Curse block 53: the part
    /// $4C08 and the level $4C07, s173). The key is then <c>script × 1000 + cell × 10 + this cell</c> (53011 = "AREA 53
    /// PART 2 LEVEL 2"), named with <see cref="SubWord"/> and the value plus <see cref="SubShown"/>. Null: one cell.
    /// </summary>
    public ushort? SubCell { get; init; }

    /// <summary>The name's word for <see cref="SubCell"/>.</summary>
    public string SubWord { get; init; } = "LEVEL";

    /// <summary>Added to <see cref="SubCell"/>'s value in the name.</summary>
    public int SubShown { get; init; }

    /// <summary>
    /// The values of <see cref="Cell"/> that lay out a map: in the others the script is not stitched (its 16 × 16 map is
    /// recorded as usual). Curse block 53: part 2 only ($4C08 = 1); parts 1 and 3 do not lay the caves out (the
    /// pair runs without bound, docs/automap.md). Null: every value.
    /// </summary>
    public IReadOnlySet<int>? Only { get; init; }
}

using System.Collections.Frozen;

namespace GoldBox.Core.Ecl.Profiles;

/// <summary>A module names a VM profile the engine does not have.</summary>
public sealed class UnknownEclProfileException(string name)
    : Exception($"unknown VM profile \"{name}\" (this engine has: {string.Join(", ", EclProfiles.Names)})")
{
    public string Name { get; } = name;
}

/// <summary>
/// A VM profile the engine knows but the game host does not play (<c>GameModule.Playable</c>): its scripts run only in
/// the headless VM. None since s239 (the Dark Queen's flip); the check stays for the next game.
/// </summary>
public sealed class EclProfileNotRunnableException(EclProfile profile)
    : NotSupportedException($"VM profile {profile.Name}: handler set {profile.Handlers} runs in the headless VM " +
                            "only; this version cannot play it yet")
{
    public EclProfile Profile { get; } = profile;
}

/// <summary>
/// The VM profiles that ship with the engine, by the name a module's manifest gives as <c>vm</c>
/// (docs/module-format.md section 5.1). Names are compared exactly (ordinal, case-sensitive).
/// </summary>
public static class EclProfiles
{
    public const string Por13Name = "ecl-por-1.3";

    /// <summary>
    /// Pool of Radiance DOS v1.3 (docs/re/ecl-format.md). The values are the constants the VM was written with
    /// (<see cref="EclLayout"/>, <see cref="EclMemory"/>, <see cref="EclOpcodes"/>).
    /// </summary>
    public static EclProfile Por13 { get; } = new()
    {
        Name = Por13Name,
        ScriptBase = EclLayout.Base,
        ScriptPrefix = EclLayout.Prefix,
        ScriptAreaSize = EclLayout.AreaSize,
        VectorCount = EclLayout.VectorCount,
        InitVector = EclLayout.VectorInit,
        // ecl-format.md "VM memory map": all four regions are in the save (offsets 1, 2049, 4097, 5121).
        Regions =
        [
            new("4900", EclMemory.Area4900, EclMemory.Area4900End, 16, Saved: true),
            new("6B00", EclMemory.Area6B00, EclMemory.Area6B00End, 16, Saved: true),
            new("9700", EclMemory.Area9700, EclMemory.Area9700End, 16, Saved: true),
            new("script", EclLayout.Base, EclLayout.End, 8, Saved: true),
        ],
        OperandWidth = EclOperandWidthRule.FromAddressRegion,
        UnmappedRead = EclUnmappedRead.StackResidue,
        Opcodes = EclOpcodes.Por13,
        ReturnOnEmptyStack = EclReturnOnEmptyStack.FallsThrough,
        // combat-format.md "CALL ids" (handler 0x3A15); the effects are in EncounterHost and the hosts behind it.
        CallIds = new Dictionary<ushort, string>
        {
            [0x2C90] = "event byte read again, redraw",
            [0x8000] = "mirror duel",
            [0x8001] = "solo fight",
            [0xBA03] = "sound",
            [0xC018] = "wall ahead read again",
            [0xC01E] = "one square forward",
        }.ToFrozenDictionary(),
        // ecl-format.md opcode 0x38; the effects are the host's (IEclHost.Program).
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "training hall",
            [8] = "end game",
            [9] = "camp",
        }.ToFrozenDictionary(),
        ProgramIdsThatExit = new HashSet<ushort> { 9 }.ToFrozenSet(), // camp (0x3B56), then EXIT (0x3BBC)
        CharacterView = EclCharacterView.Por6B00Redirection,
        Handlers = EclHandlerSet.Por13,
        Cells = new EclCells
        {
            OldScriptId = 0x49F2,
            ViewFlag = 0x49E6,
            MapId = 0x49C5,
            MapLoadedClear = 0x6DC9,
            WallFlags = [0x49E7, 0x49E8],
            PartySize = 0x6E3E,
            SurpriseResult = 0x6DCB,
            InitWrites = [(0x6DE1, 255), (0x6DD2, 0), (0x6DD3, 0), (0x49E5, 0)],
            InitSetsViewFlag = true,
            InitClears = [(0x4A00, 0x4A1F), (0x6E79, 0x6E82)],
            CharacterView = 0x6B00,
        },
        RecordSize = 0x11D,
        ScriptBytesSaved = true,
        DiskCell = 0x6E12, // DS:5376
        BankedKinds = new HashSet<string> { "wallset", "monster", "itemList", "treasureList", "effectList" }.ToFrozenSet(),
        DiskCheckedKinds = new HashSet<string> { "script", "map" }.ToFrozenSet(),
        AreaLoop = new EclAreaLoopRules
        {
            ScriptSwitch = EclScriptSwitchShape.Por13,   // 0x3EFA
            ViewModeDraws3D = true,                     // 0x2DCFA–0x2DD15: DS:49FA = 1 or $49E6 ≠ 0
            EdgeStepCell = EclVm.EdgeStepCell,          // $6DD5 (0x16D58)
            SearchModeCell = 0x6DCA,                    // S / L (AreaLoop.SearchMode, Look path 0x4132)
            StepCancelCell = 0x6DC9,                    // AreaLoop.CancelStep (the host's step 0x17438)
            StepFromCells = (0x49F0, 0x49F1),           // AreaLoop, before the step 0x17438
        },
    };

    public const string Sotsb13Name = "ecl-sotsb-1.3";

    /// <summary>
    /// Secret of the Silver Blades DOS v1.30 (docs/re/survey-sotsb.md; the same VM in v1.00, v1.10, v1.20 and the 1992
    /// WizardWorks "v1.3"). PoR's VM with the regions moved, its own opcode and IF-skip tables, RETURN-exits and other
    /// CALL / PROGRAM ids, the cells of <see cref="EclCells"/> and the $7C00 character view. Offsets are SotSB v1.30
    /// GAME.OVR file offsets.
    /// </summary>
    public static EclProfile Sotsb13 { get; } = new()
    {
        Name = Sotsb13Name,
        // Script loader OVR 0x939F: clears 0x1E00 bytes, copies the block from offset 2 (prefix 0x1388 dropped);
        // classifier OVR 0x9774: script area $8000–$9DFF; init OVR 0x922C reads five vectors, init = vector 4.
        ScriptBase = 0x8000,
        ScriptPrefix = 2,
        ScriptAreaSize = 0x1E00,
        VectorCount = 5,
        InitVector = 4,
        // Classifier OVR 0x9774, reader OVR 0xA0F1, writer OVR 0x9F3A: PoR's regions moved (survey section 3.3). The save
        // (writer ≈OVR 0x26AE0) holds the three word areas, not the script (survey section 6).
        Regions =
        [
            new("4B00", 0x4B00, 0x4EFF, 16, Saved: true),
            new("7A00", 0x7A00, 0x7BFF, 16, Saved: true),
            new("7C00", 0x7C00, 0x7FFF, 16, Saved: true),
            new("script", 0x8000, 0x9DFF, 8, Saved: false),
        ],
        OperandWidth = EclOperandWidthRule.FromAddressRegion,  // value fetch OVR 0x91AB, as PoR
        UnmappedRead = EclUnmappedRead.StackResidue,           // reader OVR 0xA1DD sets nothing, as PoR
        Opcodes = EclOpcodes.Sotsb,
        ReturnOnEmptyStack = EclReturnOnEmptyStack.Exits,      // OVR 0x170A → EXIT 0x0C0B
        // CALL OVR 0x3FD1 compares field − 0x7FFF; the raw field values are listed (survey-sotsb.md section 10.4).
        CallIds = new Dictionary<ushort, string>
        {
            [0x2DCB] = "view refresh (event byte and wall ahead read again, redraw when a flag is set)",
            [0x6803] = "next frame of the loaded PIC set at (3, 3) (DS:89F2 / 89F4 / 89F5), then Delay(DS:67D6 x 100) ms (tpov_0050:33c6, Curse's)",
            [0xB203] = "sound picked by $03DE (8 or 10)",
            [0xC018] = "wall ahead read again, only while $4BE6 = 0 (OVR 0x40C7)",
            [0xC01E] = "one square forward (OVR 0xAD2B)",
        }.ToFrozenDictionary(),
        // PROGRAM OVR 0x41A1.
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "the start menu tpov_00ef:01a1 (OVR 0x1D73D, sotsb-start-menu.md section 2) via 0x41EA, as PoR's training hall",
            [9] = "camp",
        }.ToFrozenDictionary(),
        ProgramIdsThatExit = new HashSet<ushort> { 9 }.ToFrozenSet(),
        ProgramExitGuardCell = 0x4C38, // OVR 0x422E: EXIT only when $4C38 = 0
        CharacterView = EclCharacterView.Sotsb7C00Redirection,
        Handlers = EclHandlerSet.Sotsb,
        // survey-sotsb.md section 10: every cell read from the handler that uses it.
        Cells = new EclCells
        {
            OldScriptId = 0x4BF2,      // NEWECL OVR 0x184E
            ViewFlag = 0x4BE6,         // LOADFILES OVR 0x18F9
            MapId = 0x4BC5,            // OVR 0x190E
            MapLoadedClear = 0x7EC9,   // OVR 0x1922
            WallFlags = [0x4BE7, 0x4BE8, 0x4BE9], // LOADPIECES OVR 0x1947, 0x1956, 0x1965
            PartySize = 0x7F3E,        // character view case 0x33E (OVR 0x9CFD)
            SurpriseResult = 0x02CB,   // SURPRISE OVR 0x2658: a constant with no region base (lost)
            InitWrites = [(0x7EE1, 255), (0x7ED2, 0), (0x7ED3, 0), (0x4BE5, 0)], // script init OVR 0x9291–0x92B8
            InitSetsViewFlag = false,  // no $4BE6 write in OVR 0x922C
            InitClears = [(0x4C00, 0x4C1F), (0x7F79, 0x7F82)],
            CharacterView = 0x7C00,
        },
        RecordSize = 0x1B7,
        ScriptBytesSaved = false, // reloaded by id from $4BF2
        DiskCell = 0x7F12,        // case 0x312 of the character view (PoR $6E12)
        // ECL, GEO, WALLDEF, 8X8D and ITEM keep the disk digit (DS:7420); monsters are always MON1 (OVR 0x25BDA).
        // MON1ITM / MON1SPC: their name builders were not read; settled s173 by the files: the game ships only MON1CHA,
        // MON1ITM and MON1SPC, so no other digit names a file.
        BankedKinds = new HashSet<string> { "wallset", "tile", "treasureList" }.ToFrozenSet(),
        DiskCheckedKinds = new HashSet<string> { "script", "map" }.ToFrozenSet(),
        // sotsb-party.md section 4: the area loop tpov_0050:3db9 (OVR 0x49C4), Curse's with SotSB's cells, and the switch
        // tpov_0050:3c5c (OVR 0x4867), Curse's shape.
        AreaLoop = new EclAreaLoopRules
        {
            ScriptSwitch = EclScriptSwitchShape.Cotab,
            // The redraw tpov_0174:0034 (read s127, sotsb-party.md section 4a): nothing while DS:67F5 is set; its 3D test is
            // $4BE6 ≠ 0 or $4C38 ≠ 0 (globals words 0x1CC, 0x270; the area pointer DS:67C6 is $4B00), no view-mode
            // byte. Checked against DOSBox-X s156 (sets 7 and 13: the view's 88 × 88 pixels equal).
            ViewModeDraws3D = false,
            SecondViewFlag = 0x4C38,
            RedrawSkippedOnLeaveArea = true,
            NoAreaMapCell = 0x4BFB,              // globals word 0x1F6 (tpov_00d6:08c3's A, the redraw)
            AreaMapOnCell = 0x4CFD,              // globals word 0x3FA: the redraw keeps the map only at 255 (s157)
            // The big-map pair $4CFD / $4CFE (and block 32's turn $4CFF) of the stitched areas (automap.md, s159/s169).
            StitchedScripts = new Dictionary<int, bool> { [32] = true, [49] = false, [50] = false, [51] = false, [80] = false, [81] = false, [82] = false },
            StitchedPair = new StitchedPairCells(0x4CFD, 0x4CFE) { Turn = 0x4CFF, Outside = 0xFF },
            StitchedLevels = new Dictionary<int, StitchedLevelCell> // the mines' level (block 48's lift, s169)
            {
                [49] = new(0x4C69, "LEVEL"), [50] = new(0x4C69, "LEVEL"), [51] = new(0x4C69, "LEVEL"),
            },
            StitchedOffsets = new Dictionary<int, (int, int)> { [81] = (49, 79) }, // block 81 placed by its map (s170)
            StitchedPassWalls = new Dictionary<int, int> { [49] = 1, [50] = 1, [51] = 1, [80] = 5, [82] = 5 }, // table moves (s170)
            // The scripts' pair slips, placed by the squares the scripts' own tables and entry 0's network give (s190,
            // DOSBox-X): block 80's 6,3 (crevasse $4C05 = 0, side $4C6B = 0) at 33,77, where the remorhaz pushes the
            // party back without the pair; block 32 (room $4C4B, turn $4CFF = 0) at the arrivals whose switch pass counts
            // the wall ahead (entries 10, 11, 12) and the mine's (entry 9's table pair is two squares east; every stay
            // there ends on 3,14 by L8983).
            StitchedAnchors = new Dictionary<int, IReadOnlyList<StitchedAnchor>>
            {
                [80] = [new(6, 3, 33, 77, [(0x4C05, 0), (0x4C6B, 0)])],
                [32] =
                [
                    new(5, 1, 83, 9, [(0x4C4B, 4), (0x4CFF, 0)]),    // entry 12, from block 80
                    new(0, 2, 30, 47, [(0x4C4B, 8), (0x4CFF, 0)]),   // entry 10, from block 34
                    new(1, 2, 38, 56, [(0x4C4B, 10), (0x4CFF, 0)]),  // entry 11, from block 34
                    new(4, 13, 45, 38, [(0x4C4B, 8), (0x4CFF, 0)]),  // entry 9, from the mines (the table says 47,38)
                    new(3, 14, 44, 39, [(0x4C4B, 8), (0x4CFF, 0)]),  // where the mine's arrival ends (L8983)
                ],
            },
            CommandLineGameMode = 4,             // tpov_00d6:08c3 reads keys only with DS:67E7 = 4
            NewGameScript = 17,                  // $4BF2 = 0 and DS:67E9 clear: script 0x11 on disk 2
            NewGameAlternateScript = 3,          // the demo (DS:67E9): script 3 on disk 1
            NewGameDisks = (2, 1),
            EntryLeavesWhenPartyOut = true,      // DS:67F5 = tpov_0050:3d56
            PartyRemovedAtEnd = true,            // tpov_00ef:38a4 per member when the loop ends
            RunLoopStopsOnLeaveArea = true,      // tpov_0050:3bf2 runs while DS:59B4 = 0 and DS:67F5 = 0
            ViewFlagGameModes = (4, 4),          // writer OVR 0x9F68
            EntryGameModes = (4, 3),             // DS:67E7 := 4, then 3 while $4BE6 = 0
            CombatEndGameModes = (3, 4),         // COMBAT tpov_0050:1a60's end: DS:67E7 := 3 while $4BE6 = 0, else 4 (s156 Y3)
            InitKeepsLoadingFlag = true,         // DS:67F0: the area loop clears it after vector 4 and the switch
            EdgeStepCell = 0x7ED5,               // view offset 0x5AA, cleared by the switch
            SearchModeCell = 0x7ECA,             // view offset 0x594: S xor 1, L or 2 (tpov_00d6:08c3)
            StepCancelCell = 0x7EC9,             // view offset 0x592: cleared by each command read, >= 255 cancels
            StepGameMode = 4,                    // tpov_00d6:0c3b steps only with DS:67E7 = 4
            DivRemainderCell = 0x7F3F,           // DIV tpov_0050:0149 (OVR 0xD54): byte offset 0x67E of the view area, as Curse (s160)
            Doors = GoldBox.Core.Doors.DoorRuleSet.Cotab, // tpov_00d6: Curse's door routines on SotSB's cells (sotsb-party.md section 7)
            StepFromCells = (0x4BF0, 0x4BF1),    // globals offsets 0x1E0, 0x1E2, (int)(char) of the position bytes
            StepFromSignExtended = true,
            CommandReadWritesScriptId = true,    // $4BF2 := DS:A4C2 at each top-of-loop read while DS:59B5 = 0
            ClockFirstCell = 0x4BC6,             // tpov_010c:033b: $4BC6–$4BCC, Curse's order
            ClockYearLimit = 100,                // DS:4C0A (limits DS:4BFE: 10, 10, 6, 24, 30, 12, 100)
            ClockYearWraps = true,               // tpov_010c:0240 subtracts the limit after ageing the members
        },
    };

    public const string Cotab13Name = "ecl-cotab-1.3";

    /// <summary>
    /// Curse of the Azure Bonds DOS v1.3 (docs/re/cotab-ecl.md; v1.2 has the same VM). SotSB's memory map, PoR's
    /// special cells and most of PoR's handlers, its own opcode and IF-skip tables (3E–40, two-operand CLOCK,
    /// PROTECT as the copy-protection check), RETURN-exits, Curse's CALL / PROGRAM ids, the $7C00 view into the
    /// 422-byte record, and the script saved with the game. Offsets are Curse v1.3 GAME.OVR file offsets.
    /// </summary>
    public static EclProfile Cotab13 { get; } = new()
    {
        Name = Cotab13Name,
        // Loader tpov_004c:036c (OVR 0x8444): clears 0x1E00 bytes, copies the block from offset 2; classifier
        // tpov_004c:0723 (OVR 0x87FB): script $8000–$9DFF; init tpov_004c:01e8 (OVR 0x82C0) reads five vectors.
        ScriptBase = 0x8000,
        ScriptPrefix = 2,
        ScriptAreaSize = 0x1E00,
        VectorCount = 5,
        InitVector = 4,
        // Classifier OVR 0x87FB, reader OVR 0x8FEE, writer OVR 0x8E2A. The save (writer tpov_00a1:3f5e, OVR 0x1F68F)
        // holds all four, script bytes included (13,149 bytes).
        Regions =
        [
            new("4B00", 0x4B00, 0x4EFF, 16, Saved: true),
            new("7A00", 0x7A00, 0x7BFF, 16, Saved: true),
            new("7C00", 0x7C00, 0x7FFF, 16, Saved: true),
            new("script", 0x8000, 0x9DFF, 8, Saved: true),
        ],
        OperandWidth = EclOperandWidthRule.FromAddressRegion,  // value fetch tpov_004c:0168 (OVR 0x8240), as PoR
        UnmappedRead = EclUnmappedRead.StackResidue,           // reader OVR 0x8FEE: the result local is not set
        Opcodes = EclOpcodes.Cotab,
        ReturnOnEmptyStack = EclReturnOnEmptyStack.Exits,      // RETURN OVR 0x13C1 → EXIT OVR 0x959
        // CALL OVR 0x382C compares field − 0x7FFF; the raw field values are listed.
        CallIds = new Dictionary<ushort, string>
        {
            [0x2E10] = "view refresh (event byte read again; redraw and wall ahead read again when DS:47FB and a redraw flag are set)",
            [0x6803] = "the PIC set's current frame drawn at (3, 3), the index DS:7247 one further, then root:57f9 (speed × 100 ms)",
            [0x8000] = "tpov_004c:1b9a(1) (PoR's $8000 mirror duel on Curse's record)",
            [0x8001] = "tpov_004c:1b9a(0) (PoR's $8001 solo fight on Curse's record)",
            [0xB200] = "sound picked by $03DE (10: DS:25C4, else DS:25C2)",
            [0xC018] = "wall ahead read again, only while $4BE6 = 0",
            [0xC01E] = "one square forward (tpov_004c:1b01)",
        }.ToFrozenDictionary(),
        // PROGRAM OVR 0x3A07 compares the operand's low byte.
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "tpov_00a7:0000 and :01cc (the start menu on the running game, as PoR's training hall: cotab-ecl.md, PROGRAM), then a redraw while $4BE6 = 0",
            [3] = "DS:4FE0 = 1 (the area loop OVR 0x4061 ends), then EXIT",
            [8] = "end game: the end sequence tpov_00ac:111c, party fields reset, then a question and the save (tpov_00a1:3f5e) (cotab-ecl.md, PROGRAM; CotabEndGame)",
            [9] = "camp (tpov_009d:0000 with the PC saved), then EXIT",
        }.ToFrozenDictionary(),
        ProgramIdsThatExit = new HashSet<ushort> { 3, 9 }.ToFrozenSet(),
        ProgramExitGuardCell = null, // 9 always exits (no guard as SotSB's $4C38)
        CharacterView = EclCharacterView.Cotab7C00Redirection,
        Handlers = EclHandlerSet.Cotab,
        Cells = new EclCells
        {
            OldScriptId = 0x4BF2,      // NEWECL OVR 0x14F0 (globals offset 0x1E4)
            ViewFlag = 0x4BE6,         // LOADFILES OVR 0x154A (offset 0x1CC)
            MapId = 0x4BC5,            // offset 0x18A
            MapLoadedClear = 0x7EC9,   // character-view offset 0x592
            WallFlags = [0x4BE7, 0x4BE8], // LOADPIECES offsets 0x1CE, 0x1D0 (PoR's two flags)
            PartySize = 0x7F3E,        // view case 0x33E (OVR 0x8C04)
            SurpriseResult = 0x02CB,   // SURPRISE OVR 0x2027 writes the constant $02CB: no cell, no write case (lost)
            InitWrites = [(0x7EE1, 255), (0x7ED2, 0), (0x7ED3, 0), (0x4BE5, 0)], // script init OVR 0x82C0
            InitSetsViewFlag = true,   // $4BE6 = 1 after the vectors, as PoR
            InitClears = [(0x4C00, 0x4C1F), (0x7F79, 0x7F82)], // unless DS:4FDB (a save is being loaded)
            CharacterView = 0x7C00,
        },
        RecordSize = 0x1A6,
        ScriptBytesSaved = true,  // 0x1E00-byte block write in tpov_00a1:3f5e; the area loop does not reload it
        DiskCell = 0x7F12,        // view case 0x312: the disk byte DS:5C08
        // The disk digit DS:5C08 names ECL, GEO, WALLDEF (tpov_0116:1025), ITEM (TREASURE OVR 0x24A6), MON<d>CHA /
        // ITM / SPC (tpov_00a1:329c) and the pictures (tpov_0110). 8X8D's name builder was not read; settled s151
        // (cotab-ecl.md): the only shipped names are 8X8D<disk>, which the scripts' disk number selects.
        BankedKinds = new HashSet<string> { "wallset", "monster", "itemList", "treasureList", "effectList" }.ToFrozenSet(),
        DiskCheckedKinds = new HashSet<string> { "script", "map" }.ToFrozenSet(),
        // cotab-ecl.md section 7: the area loop tpov_003c:3758 (OVR 0x4061) and the switch tpov_003c:3677 (OVR 0x3F80).
        AreaLoop = new EclAreaLoopRules
        {
            ScriptSwitch = EclScriptSwitchShape.Cotab,
            NewGameScript = 1,
            NewGameAlternateScript = 82,         // the demo (DS:4FD5)
            RedrawSkippedOnLeaveArea = true,     // tpov_010d:00ba tests DS:4FE0 first; its 3D test is $4BE6 alone
            LeaveAreaProgramId = 3,              // DS:4FE0
            RunLoopStopsOnLeaveArea = true,      // the run loop tests DS:4FE0 before each opcode
            ViewFlagGameModes = (3, 4),          // writer OVR 0x8E2A: DS:4FD4 := DS:4FD3, DS:4FD3 := 3 / 4
            EntryGameModes = (4, 3),             // DS:4FD3 := 4, then 3 while $4BE6 = 0
            EntryRedraw = true,                  // tpov_003c:3852: the redraw after a loaded game's vector 4
            CombatEndGameModes = (3, 4),         // COMBAT tpov_003c:17e4: DS:4FD3 := 3 while $4BE6 = 0, else 4
            InitStoresViewFlagRaw = true,        // OVR 0x82C0
            InitKeepsLoadingFlag = true,         // DS:4FDB
            EdgeStepCell = 0x7ED5,               // view offset 0x2D5
            SearchModeCell = 0x7ECA,             // S xor 1, L or 2 (tpov_0099:08df), area offset 0x594
            NoAreaMapCell = 0x4BFB,              // globals word 0x1F6 (tpov_0099:08df, tpov_00ed:2b66)
            StepCancelCell = 0x7EC9,             // area offset 0x592: cleared by each command read, >= 255 cancels
            Doors = GoldBox.Core.Doors.DoorRuleSet.Cotab, // tpov_0099:0b80 and its door routines (cotab-ecl.md section 7 "Doors")
            StepGameMode = 4,                    // tpov_0099:0b80 steps only with DS:4FD3 = 4
            CommandLineGameMode = 4,             // tpov_0099:08df reads keys only with DS:4FD3 = 4
            DivRemainderCell = 0x7F3F,           // OVR 0xAA3, view offset 0x33F
            StepFromCells = (0x4BF0, 0x4BF1),    // globals offsets 0x1E0, 0x1E2 (OVR 0x4279–0x428E)
            StepFromSignExtended = true,
            CommandReadWritesScriptId = true,    // $4BF2 := DS:8B78 at each top-of-loop read while DS:47F9 = 0
            ClockFirstCell = 0x4BC6,             // tpov_00b6:03fa: $4BC6–$4BCC, PoR's order and limits (DS:3E2C)
            // The stitched areas (automap.md "Stitched areas", s170): ECL3 block 21 and ECL6 block 69 keep a big-map pair
            // $4C04 (x) / $4C03 (y), counted in vector 1 after the step; $4C08 picks the part (the init's entry and the
            // door tables). ECL5 block 53 keeps the same pair: its part 2 ($4C08 = 1) lays one map per level $4C07 (s173);
            // parts 1 and 3 are not maps (DOSBox-X: a loop back to its entry square moves the pair 8 squares) and keep
            // the 16 × 16 record.
            StitchedScripts = new Dictionary<int, bool> { [21] = false, [53] = false, [69] = false },
            StitchedPair = new StitchedPairCells(0x4C04, 0x4C03) { CountedAfterStep = true },
            StitchedLevels = new Dictionary<int, StitchedLevelCell>
            {
                [21] = new(0x4C08, "PART", 1), [69] = new(0x4C08, "PART", 1),
                [53] = new(0x4C08, "PART", 1) { SubCell = 0x4C07, SubShown = 1, Only = new HashSet<int> { 1 } },
            },
        },
    };

    public const string Cok12Name = "ecl-cok-1.2";

    public const string Gtsf12Name = "ecl-gtsf-1.2";

    /// <summary>
    /// Gateway to the Savage Frontier DOS v1.2 (docs/re/survey-gtsf.md section 3): Curse's program with its own opcode table (32 and 40
    /// with four operands, 41) and what <see cref="IsGtsf"/> gates in the handlers. It runs Curse's handler set, so every
    /// <see cref="EclHandlerSet.Cotab"/> test holds for it.
    /// </summary>
    public static EclProfile Gtsf12 { get; } = Cotab13 with
    {
        Name = Gtsf12Name,
        Opcodes = EclOpcodes.Gtsf,
        // CALL tpov_0040:3150 compares field - 0x7FFF; the raw field values are listed (docs/re/gtsf-scripts.md section 3).
        CallIds = new Dictionary<ushort, string>
        {
            [0x0809] = "a one-word menu that waits for Return, the answer dropped; the text window cleared",
            [0x080C] = "a yes / no menu: 0 or 1 stored in $7F79, the text window cleared, the flags set by comparing it with 1",
            [0x080F] = "the current character's coins changed up (tpov_00cb:0000(3); PROGRAM 6 is the same)",
            [0x2E10] = "view refresh (event byte read again; redraw and wall ahead read again when DS:56A4 and a redraw flag are set)",
            [0x6803] = "the PIC set's current frame drawn at (3, 3), the index one further, then the message delay",
            [0x8000] = "tpov_0053:1cb8(1) (PoR's $8000 mirror duel)",
            [0x8001] = "tpov_0053:1cb8(0) (PoR's $8001 solo fight)",
            [0xB200] = "sound: $03DE below 0x80 an effect (tpov_017b:0000), else music (tpov_0160:0027, value AND 0x7F)",
            [0xC01A] = "wall ahead read again (tpov_0123:0000), with no $4BE6 test; Curse's $C018 is no id here",
            [0xC01E] = "one square forward (tpov_0053:1c37)",
        }.ToFrozenDictionary(),
        // PROGRAM tpov_0040:349f compares the operand's low byte; 3 and 9 end with EXIT, as Curse's.
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "tpov_00b6:03b9 (the start menu on the running game)",
            [3] = "DS:5D96 = 1 (the area loop ends), then EXIT",
            [6] = "the current character's coins changed up (tpov_00cb:0000(3))",
            [8] = "the ending's pages tpov_00bd:03ab; the script goes on (no Curse party reset, save question or halt)",
            [9] = "camp (tpov_0040:33af), then EXIT",
            [0x11] = "the whole screen cleared (tpov_0157:100a)",
            [0x12] = "every member not at full HP or out of play put back in play at full HP (tpov_0040:33f9); \"=\" when there was one",
        }.ToFrozenDictionary(),
        AreaLoop = Cotab13.AreaLoop with
        {
            // DS:6B4E = 2 at the start (root) and at Begin (tpov_00b6:03b9): scripts 1 and 82 are ECL2's; there is no ECL1.
            NewGameDisks = (2, 2),
            // DS:5D8A holds 3 in the whole area loop (entry tpov_0040:3d17, COMBAT's end tpov_0040:1976) and the $4BE6 writer
            // has no mode case. The engine numbers that one mode 4, Curse's with a step and a command line (3 is
            // Curse's overland, which Gateway has not); a save's byte is 3.
            ViewFlagGameModes = null,
            EntryGameModes = (4, 4),
            CombatEndGameModes = (4, 4),
            StitchedScripts = new Dictionary<int, bool>(), // Curse's own scripts
            StitchedLevels = new Dictionary<int, StitchedLevelCell>(),
        },
    };

    /// <summary>Curse of the Azure Bonds or Gateway to the Savage Frontier: the same program for most host rules (Gateway's own
    /// differences are tested first, <see cref="IsGtsf"/>).</summary>
    public static bool IsCurse(EclProfile profile) => profile.Handlers == EclHandlerSet.Cotab;

    /// <summary>Gateway to the Savage Frontier: Curse's program with its own differences.</summary>
    public static bool IsGtsf(EclProfile profile) => profile.Name == Gtsf12Name;

    /// <summary>Champions of Krynn or Death Knights of Krynn: the same program for most host rules (Death Knights' own
    /// differences are tested first).</summary>
    public static bool IsKrynn(EclProfile profile) => profile.Handlers is EclHandlerSet.Cok or EclHandlerSet.Dkk;

    /// <summary>
    /// Champions of Krynn DOS v1.2 (docs/re/cok-ecl.md, cok-view.md; survey-cok.md). SotSB's regions, opcode table,
    /// dispatcher, IF-skip and RETURN-exits; Curse's two wall flags and writer list; its own CALL ids, LOADPIECES and the
    /// $7C00 view of the 409-byte record. Its handlers: <see cref="EclHandlerSet.Cok"/>, played since
    /// s227 (docs/re/cok-routine-ledger.md). v1.1 has the same scripts and data files; its program was not compared. Offsets are CoK
    /// v1.2 GAME.OVR file offsets; <c>tpov_NNNN:off</c> are the cok12 Ghidra project's.
    /// </summary>
    public static EclProfile Cok12 { get; } = new()
    {
        Name = Cok12Name,
        // Loader tpov_004e:036e / :03fb (OVR 0x8DAF, 0x8E3C); init :027f–:02ea (OVR 0x8CC0–0x8D2B), vector 4 first
        // (tpov_003e:3b8c, OVR 0x44F8).
        ScriptBase = 0x8000,
        ScriptPrefix = 2,
        ScriptAreaSize = 0x1E00,
        VectorCount = 5,
        InitVector = 4,
        // Classifier tpov_004e:0718 (OVR 0x9159): SotSB's regions.
        Regions =
        [
            new("4B00", 0x4B00, 0x4EFF, 16, Saved: true),
            new("7A00", 0x7A00, 0x7BFF, 16, Saved: true),
            new("7C00", 0x7C00, 0x7FFF, 16, Saved: true),
            new("script", 0x8000, 0x9DFF, 8, Saved: false),
        ],
        OperandWidth = EclOperandWidthRule.FromAddressRegion,  // value fetch OVR 0x8BA9
        UnmappedRead = EclUnmappedRead.StackResidue,           // reader OVR 0x9A0B
        Opcodes = EclOpcodes.Sotsb,                            // dispatcher OVR 0x41D9, IF-skip OVR 0xA8B5: SotSB's tables
        ReturnOnEmptyStack = EclReturnOnEmptyStack.Exits,      // RETURN OVR 0x14E4 → EXIT OVR 0x9BC
        // CALL OVR 0x3C28 compares field − 0x7FFF (cok-ecl.md section 3.2).
        CallIds = new Dictionary<ushort, string>
        {
            [0x2E10] = "view refresh (event byte read; when DS:884A/884D/884F/8850/8852 is set: redraw, flags cleared, wall ahead read again)",
            [0x6803] = "next frame of the loaded picture set",
            [0xB203] = "sound picked by $03DE (8 or 10)",
            [0xC018] = "wall ahead read again, only while $4BE6 = 0",
            [0xC01E] = "one square forward, DS:8850 := 1 (tpov_004e:1bed)",
        }.ToFrozenDictionary(),
        // PROGRAM OVR 0x3E20 compares the low byte.
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "the start menu / party hall tpov_00a4:01b4 (cok-ecl.md section 7.13)",
            [9] = "camp: vector 2, the camp, vector 3 when it returns a flag",
        }.ToFrozenDictionary(),
        ProgramIdsThatExit = new HashSet<ushort> { 9 }.ToFrozenSet(), // OVR 0x3E54
        ProgramExitGuardCell = 0x4C38, // OVR 0x3E6C: EXIT only when $4C38 = 0
        CharacterView = EclCharacterView.Cok7C00Redirection, // reader OVR 0x921A, writer OVR 0x9641 (cok-view.md)
        Handlers = EclHandlerSet.Cok,
        Cells = new EclCells
        {
            OldScriptId = 0x4BF2,      // NEWECL OVR 0x161D
            ViewFlag = 0x4BE6,         // LOADFILES OVR 0x16B3
            MapId = 0x4BC5,            // OVR 0x16C4
            MapLoadedClear = 0x7EC9,   // OVR 0x16D8
            WallFlags = [0x4BE7, 0x4BE8], // LOADPIECES OVR 0x16FD, 0x1709 (Curse's two)
            PartySize = 0x7F3E,        // view case 0x33E (cok-view.md)
            SurpriseResult = 0x02CB,   // SURPRISE OVR 0x2275 (lost, as SotSB's)
            InitWrites = [(0x7EE1, 255), (0x7ED2, 0), (0x7ED3, 0), (0x4BE5, 0)], // init OVR 0x8C98–0x8CBB
            InitSetsViewFlag = false,  // no $4BE6 write (OVR 0x8D2E)
            InitClears = [(0x4C00, 0x4C1F), (0x7F79, 0x7F82)], // OVR 0x8D4F, 0x8D74, unless DS:4B52 (a save is being loaded)
            CharacterView = 0x7C00,
        },
        RecordSize = 0x199,
        ScriptBytesSaved = false, // the save drops the script bytes (survey-cok.md section 6)
        DiskCell = 0x7F12,        // view case 0x312: the disk byte DS:5782
        // Every name builder (ECL, GEO, WALLDEF, ITEM, MON, 8X8D) uses the disk byte DS:5782 and none asks for a disk; the
        // ids decide (cok-ecl.md section 5, s217): ECL and GEO ids are unique, WALLDEF, ITEM and MON repeat. The art
        // (s218, survey-cok.md section 4): 8X8D repeats ids 11 and 23 ("tile"), PIC and CPIC ("picture"), SPRIT
        // ("sprite"); HEAD/BODY repeat too (no kind name). Art is banked by the file's digit in its path (art/dos/pic/2/…).
        // PIC, CPIC and SPRIT's builders (tpov_0105:00e4, :05b9, :07ed, tpov_011f:01d0) use the disk byte too (read s228).
        BankedKinds = new HashSet<string> { "wallset", "monster", "itemList", "treasureList", "effectList", "tile", "picture", "sprite" }.ToFrozenSet(),
        DiskCheckedKinds = new HashSet<string> { "script", "map" }.ToFrozenSet(),
        // The area loop tpov_003e:3c28 and the switch tpov_003e:3b47 (s221 B, cok-ecl.md section 1.5): Curse's
        // tpov_003c:3758 / :3677 on CoK's cells, step for step. The command read tpov_0092:09ec, its cancel cell and the
        // doors are tpov_0092's (cok-explore.md); DS:4B57, the loop's stop, is set by no PROGRAM id.
        AreaLoop = new EclAreaLoopRules
        {
            ScriptSwitch = EclScriptSwitchShape.Cotab,
            NewGameScript = 36,                  // $4BF2 = 0: script 0x24 (DS:8846), the party picked by tpov_00e6:07ba
            NewGameAlternateScript = 57,         // with DS:4B4B set: 0x39, vector 4 only, then the party removed
            EntryGameModes = (4, 3),             // DS:4B49 := 4, then 3 while $4BE6 = 0
            CombatEndGameModes = (3, 4),         // COMBAT tpov_003e:191c's end: DS:4B49 := 3 while $4BE6 = 0, else 4 (s222)
            EntryRedraw = true,                  // a loaded game (DS:4B52) redraws after vector 4 unless DS:4B49 = 3
            InitKeepsLoadingFlag = true,         // DS:4B52 := 0 after vector 4 and the switch
            PartyRemovedAtEnd = true,            // tpov_00a4:3b0a(1, 0) per member when the loop ends
            EdgeStepCell = 0x7ED5,               // area offset 0x5AA, cleared by the switch (:3b47)
            SearchModeCell = 0x7ECA,             // area offset 0x594: above 1 the loop runs vector 1 with it at 1
            StepFromCells = (0x4BF0, 0x4BF1),    // globals offsets 0x1E0, 0x1E2, (int)(char) of the position bytes
            StepFromSignExtended = true,
            // The command read tpov_0092:09ec is Curse's tpov_0099:08df (cok-ecl.md section 7.13): $7EC9 := 0, keys only
            // in mode 4 (A tests $4BFB, C, V, E, S, L, the turns, the forward key :0765 = Curse's) and in mode 3 while
            // $4CF7 is set (the eight directions set the facing, E). The movement routine tpov_0092:0e77 is Curse's
            // tpov_0099:0b80 in mode 4 (the face test, the door menu :02f3 / :05b6 / :0720 and the move :0813 all
            // Curse's), the overland step :08d5 in mode 3 while $7EC9 < 0xFF (cell kept at 0xFF), and $7EC9 := 0 in any
            // other mode.
            StepGameMode = 4,
            CommandLineGameMode = 4,
            OverlandStepGameMode = 3,
            OverlandReadCell = 0x4CF7,
            StepCancelClearedInOtherModes = true,
            StepCancelCell = 0x7EC9,
            Doors = GoldBox.Core.Doors.DoorRuleSet.Cotab,
            NoAreaMapCell = 0x4BFB,              // area block +0x1F6 (tpov_0092:09ec's A)
            DivRemainderCell = 0x7F3F,           // DIV tpov_003e:019a: v1 mod v2 to DS:4B2C + 0x67E, as Curse (s228)
            // DS:4B57, Curse's DS:4FE0: the run loop tpov_003e:3add runs while it is 0, the redraw tpov_0102:00ba draws
            // only while it is 0, the area loop ends on it. Set by the after-combat defeat tpov_0047:0574 and the party
            // wipe test tpov_003e:2c80; no PROGRAM id sets it (tpov_003e:3473 handles 0 and 9 only).
            RunLoopStopsOnLeaveArea = true,
            RedrawSkippedOnLeaveArea = true,
            CommandReadWritesScriptId = true,    // $4BF2 := DS:8846 at each top-of-loop read while DS:43B9 = 0
            ViewFlagGameModes = (3, 4),
            // tpov_00af:0549 (the clock advance, s220 lane W): the seven words at $4BC6.. (Curse's cells), unit param_1
            // stepped count times, each add carried by tpov_00af:0459 (the moons' midnight on the hours' carry); then
            // tpov_00af:0171(unit, count), the effect timeout. Year limit 256 (DS:3874), no wrap.
            ClockFirstCell = 0x4BC6,
            ClockKrynnMoons = true,
        },
    };

    public const string Dkk110Name = "ecl-dkk-1.10";

    /// <summary>
    /// Death Knights of Krynn DOS v1.10 (docs/re/dkk-ecl.md; survey-dkk.md section 3): Champions' regions with one byte per
    /// cell, the opcode table of <see cref="EclOpcodes.Dkk"/> and its own handlers. <c>tpov_NNNN:off</c> are the dkok110
    /// Ghidra project's.
    /// </summary>
    public static EclProfile Dkk110 { get; } = Cok12 with
    {
        Name = Dkk110Name,
        Regions = // classifier tpov_0041:0679
        [
            new("4B00", 0x4B00, 0x4EFF, 8, Saved: true),
            new("7A00", 0x7A00, 0x7BFF, 8, Saved: true),
            new("7C00", 0x7C00, 0x7FFF, 8, Saved: true),
            new("script", 0x8000, 0x9DFF, 8, Saved: false),
        ],
        OperandWidth = EclOperandWidthRule.FromOperandType, // reader tpov_0041:0d85, writer :0bc1
        UnmappedRead = EclUnmappedRead.Zero,
        Opcodes = EclOpcodes.Dkk,                           // dispatcher tpov_002f:2a54, IF-skip tpov_0041:1b48
        Handlers = EclHandlerSet.Dkk,
        CharacterView = EclCharacterView.Dkk7C00Redirection,
        RecordSize = 0x1B4,                                 // CreatureLayout.Dkk
        BankedKinds = new HashSet<string> { "wallset" }.ToFrozenSet(), // monsters come from the MON1 files on every disk, tpov_005a:19a2
        // CALL tpov_002f: Champions' ids, the view refresh under Silver Blades' (section 3 of dkk-ecl.md).
        CallIds = new Dictionary<ushort, string>
        {
            [0x2DCB] = "view refresh tpov_002f:1dd9",
            [0x6803] = "next frame of the loaded picture set",
            [0xB203] = "sound picked by DS:DB5A (8 or 10)",
            [0xC018] = "wall ahead read again, only while $4BE6 = 0",
            [0xC01E] = "one square forward, wrapping inside 0..15",
        }.ToFrozenDictionary(),
        ProgramExitGuardCell = 0x4CF7,                      // PROGRAM 9 runs EXIT only when $4CF7 = 1
        ProgramExitGuardValue = 1,
        EndsRun = new HashSet<byte> { 0x23 }.ToFrozenSet(), // CLEARTEXT runs EXIT
        Cells = Cok12.Cells with { InitWrites = [(0x7ED2, 0), (0x7ED3, 0)] }, // init tpov_0041:01c1
        AreaLoop = Cok12.AreaLoop! with                     // tpov_002f:2e06, the switch :2d28
        {
            NewGameScript = 16,                             // disk 1
            NewGameAlternateScript = 2,                     // the demo DS:8C50, disk 5: vector 4 only, then the party removed
            NewGameDisks = (1, 5),
            Doors = GoldBox.Core.Doors.DoorRuleSet.Dkk,     // tpov_0054:06ec: no door menu
            StepFromSignExtended = false,                   // bytes: the signed x / y are compared with the unsigned cell
        },
    };

    public const string Pod110Name = "ecl-pod-1.10";

    /// <summary>
    /// Pools of Darkness DOS v1.10 (docs/re/pod-ecl.md; survey-pod.md section 3; v1.00 has the same tables). A redesigned
    /// VM: the script at $8000, a 1,024-byte global area $0001–$0400 of byte cells read and written 1 or 2 bytes wide as
    /// the handler's type byte says, the current character's 510-byte record at $0401–$0800, unmapped reads 0, its own
    /// opcode meanings and IF-skip table. The cells, CALL / PROGRAM ids and area loop rules are pod-ecl.md section 5.
    /// Offsets are PoD v1.10 GAME.OVR file offsets; <c>tpov_NNNN:off</c> are the pod110 Ghidra project's.
    /// </summary>
    public static EclProfile Pod110 { get; } = new()
    {
        Name = Pod110Name,
        // Loader tpov_0055:02be (OVR 0x68A9) clears the 0x1E00-byte buffer DS:87FC and copies the block from offset 2;
        // init tpov_0055:01c1 (OVR 0x67AC) reads five vectors into DS:8800–8808 (vector 4 = $8014 in every block).
        ScriptBase = 0x8000,
        ScriptPrefix = 2,
        ScriptAreaSize = 0x1E00,
        VectorCount = 5,
        InitVector = 4,
        // Classifier OVR 0x6B9E, reader OVR 0x6F14, writer OVR 0x6D51 (pod-ecl.md section 1). The save keeps only the
        // global area (section 4.1).
        Regions =
        [
            new("globals", 0x0001, 0x0400, 8, Saved: true),
            new("record", 0x0401, 0x0800, 8, Saved: false),
            new("script", 0x8000, 0x9DFF, 8, Saved: false),
        ],
        OperandWidth = EclOperandWidthRule.FromOperandType,
        UnmappedRead = EclUnmappedRead.Zero,
        Opcodes = EclOpcodes.Pod,
        ReturnOnEmptyStack = EclReturnOnEmptyStack.Exits,      // RETURN OVR 0xCE8 calls the EXIT handler
        // CALL tpov_0040:1e4a (OVR 0x2090) takes the raw field as the id (pod-ecl.md section 3.3).
        CallIds = new Dictionary<ushort, string>
        {
            [1] = "view refresh tpov_0055:16b9: event byte read again; redraw when a redraw flag is set, then the wall ahead",
            [2] = "one square forward tpov_0055:1285, wrapping inside 0..15; event byte and wall ahead read again",
            [3] = "picture animation: the next frame of the loaded picture at (3, 3), then a delay of $0012 x 100 ms",
        }.ToFrozenDictionary(),
        // PROGRAM tpov_0040:1f1f (OVR 0x2165) compares the value's low byte.
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "tpov_0075:011f, the start / character menu, then a redraw outdoors with $0024 = 1",
            [1] = "save to slot Z (tpov_006e:2989 pushed (0, 1)), then quit to DOS with exit code 23",
            [2] = "quit to DOS (root:6700(0))",
            [9] = "camp tpov_0040:1ec2 (vector 2, the camp menu, vector 3 if interrupted), then EXIT only while $0024 = 1",
        }.ToFrozenDictionary(),
        ProgramIdsThatExit = new HashSet<ushort> { 9 }.ToFrozenSet(),
        ProgramExitGuardCell = 0x0024, // global byte 0x23
        ProgramExitGuardValue = 1,
        EndsRun = new HashSet<byte> { 0x23 }.ToFrozenSet(), // CLEARTEXT OVR 0x26F4 ends with the EXIT handler
        CharacterView = EclCharacterView.PodRecordWindow,
        Handlers = EclHandlerSet.Pod,
        Cells = new EclCells
        {
            OldScriptId = 0x0016,      // global byte 0x15: NEWECL tpov_0040:0c04 and the area loop (section 2.3, 2.4)
            ViewFlag = 0x0022,         // global byte 0x21: 0 = outdoors (game mode 3), else 3D (4); writer case (1.4)
            MapId = 0x0013,            // LOADFILES tpov_0040:0c58: global byte 0x12
            MapLoadedClear = 0x0003,   // LOADFILES: global byte 0x02 := 0 after a map load
            WallFlags = [],            // LOADPIECES is gone (0x37 = FINDNAME); LOADFILES loads one WALLDEF block
            PartySize = 0x0020,        // global byte 0x1F (the save loader, DAMAGE's random member)
            SurpriseResult = 0x0000,   // SURPRISE is gone (0x23 = CLEARTEXT): unused
            InitWrites = [(0x002B, 0), (0x002C, 0)], // init tpov_0055:01c1 step 4: global bytes 0x2A, 0x2B
            InitSetsViewFlag = false,  // no view-flag write in the init (section 2.1)
            InitClears = [(0x0097, 0x00C8)], // step 6: 50 bytes at global byte 0x96 unless DS:8811 (a .pty just loaded)
            CharacterView = 0x0401,
        },
        RecordSize = 0x1FE,
        ScriptBytesSaved = false,      // the save holds the global area only; the area loop reloads the script by $0016
        DiskCell = null,               // one file per kind, digit fixed (ECL1, GEO1, WALLDEF1): no disks
        BankedKinds = new HashSet<string>().ToFrozenSet(),
        DiskCheckedKinds = new HashSet<string>().ToFrozenSet(),
        // pod-ecl.md sections 2.3–2.5: the area loop tpov_0040:2a30 (OVR 0x2C76) and the switch tpov_0040:2960 (OVR 0x2BA6).
        AreaLoop = new EclAreaLoopRules
        {
            // The switch: vector 4; without a NEWECL $0016 := the running id, the redraw, vector 0, vector 1, then the
            // saved current character back (Curse's shape; the redraw test is PoD's own, EclVm.FollowScriptChangeCotab).
            ScriptSwitch = EclScriptSwitchShape.Cotab,
            NewGameScript = 16,                  // $0016 = 0 at area-loop entry: script 16 (and tpov_00ec:07c0)
            NewGameAlternateScript = 4,          // the demo (DS:880E): script 4, vector 4 only, then the party removed
            EntryGameModes = (4, 3),             // DS:880C := 4, then 3 while $0022 = 0 (steps 1, 3)
            CombatEndGameModes = (3, 4),         // COMBAT tpov_0040:11fd: DS:880C := 3 while $0022 = 0, else 4
            StepFromCells = (0x0017, 0x0018),    // step 8: global bytes 0x16 / 0x17 := DS:A9F3 / A9F4 before the step tpov_0068:0664
            CommandReadWritesScriptId = true,    // step 8: after the command loop, global byte 0x15 := DS:C580 while no NEWECL ran (PoD tpov_0040:2a30)
            InitKeepsLoadingFlag = true,         // DS:8811 is cleared by the area loop after its first pass (tpov_0040:2b43)
            ClockFirstCell = null,               // the seven byte counters $0005–$000B: GameClock's word cells do not fit; CLOCK goes to the host (not ported)
        },
    };

    public const string Dqk11Name = "ecl-dqk-1.1";

    /// <summary>
    /// The Dark Queen of Krynn DOS v1.1 (docs/re/dqk-ecl.md; survey-dqk.md section 4): Pools of Darkness' VM in Borland C.
    /// The same global area, cells and opcode roles; the script without a size word at $8000-$AEE2, the 414-byte record
    /// behind the window, an IF-skip that takes whole instructions, its own LOADMON / COMBAT / LOADFILES / CALL 2, and
    /// scripts 4 (new game) and 7 (demo). Offsets are DQK.EXE v1.1 file offsets.
    /// </summary>
    public static EclProfile Dqk11 { get; } = Pod110 with
    {
        Name = Dqk11Name,
        ScriptPrefix = 0,
        ScriptAreaSize = 0x2EE3,       // the classifier 0x40637: 12,003 bytes
        Regions =
        [
            new("globals", 0x0001, 0x0400, 8, Saved: true),
            new("record", 0x0401, 0x0800, 8, Saved: false),
            new("script", 0x8000, 0xAEE2, 8, Saved: false),
        ],
        Opcodes = EclOpcodes.Dqk,
        CallIds = new Dictionary<ushort, string>
        {
            [1] = "view refresh 0x41583: event byte read again; redraw when a redraw flag is set, then the wall ahead",
            [2] = "one square forward 0x41446, wrapping at the map's own size; square byte, event byte and wall ahead read again",
            [3] = "picture animation: the next frame of the loaded picture",
        }.ToFrozenDictionary(),
        ProgramIds = new Dictionary<ushort, string>
        {
            [0] = "the start / character menu",
            [1] = "save, then the ending and quit (0x264F:03CB)",
            [2] = "quit to DOS",
            [3] = "0x4F66D (current character, 1): one level drained from the current character (the coffin vampire)",
            [9] = "camp (vector 2, the camp menu, vector 3 if interrupted), then EXIT only while $0024 = 1",
        }.ToFrozenDictionary(),
        CharacterView = EclCharacterView.DqkRecordWindow,
        Handlers = EclHandlerSet.Dqk,
        RecordSize = DqkRecord.Size,
        // The area loop 0x32DED: Pools' with its own two start scripts.
        AreaLoop = Pod110.AreaLoop with
        {
            NewGameScript = 4,
            NewGameAlternateScript = 7,
        },
    };

    private static readonly Dictionary<string, EclProfile> All = new(StringComparer.Ordinal)
    {
        [Por13.Name] = Por13,
        [Sotsb13.Name] = Sotsb13,
        [Cotab13.Name] = Cotab13,
        [Gtsf12.Name] = Gtsf12,
        [Cok12.Name] = Cok12,
        [Dkk110.Name] = Dkk110,
        [Pod110.Name] = Pod110,
        [Dqk11.Name] = Dqk11,
    };

    /// <summary>
    /// The profile of code that names none (a DOS game folder, <c>new EclMemory()</c>): PoR v1.3. A module without
    /// <c>vm</c> does not get it (<see cref="ForVm"/>).
    /// </summary>
    public static EclProfile Default => Por13;

    public static IEnumerable<string> Names => All.Keys;

    public static bool TryGet(string name, out EclProfile profile) => All.TryGetValue(name, out profile!);

    /// <summary>The profile named <paramref name="name"/>; throws <see cref="UnknownEclProfileException"/> when there is none.</summary>
    public static EclProfile Get(string name) =>
        All.TryGetValue(name, out var p) ? p : throw new UnknownEclProfileException(name);

    /// <summary>
    /// The profile for a manifest's <c>vm</c>: null when it is absent (no ECL VM: an event-only module,
    /// docs/module-format.md section 4), else <see cref="Get"/>.
    /// </summary>
    public static EclProfile? ForVm(string? vm) => vm is null ? null : Get(vm);
}

namespace GoldBox.Core.Ecl.Profiles;

/// <summary>One region of the VM address space (docs/re/ecl-format.md "VM memory map").</summary>
/// <param name="Name">Region name, as <see cref="EclMemory.RegionOf"/> gives it.</param>
/// <param name="Start">First address.</param>
/// <param name="End">Last address.</param>
/// <param name="CellBits">Width of one cell: 16 (word cells) or 8 (the script bytes).</param>
/// <param name="Saved">Whether a save stores the region.</param>
public sealed record EclMemoryRegion(string Name, ushort Start, ushort End, int CellBits, bool Saved)
{
    public int Cells => End - Start + 1;
}

/// <summary>Where a memory read takes its width from.</summary>
public enum EclOperandWidthRule
{
    /// <summary>PoR: from the address region (16-bit cell areas, byte script area), never from the operand type.</summary>
    FromAddressRegion,

    /// <summary>
    /// PoD: from a type byte each handler passes to the reader / writer (GAME.OVR 0x6F14 / 0x6D51): type &lt;= 1 is one
    /// byte, any other two (little-endian, overlapping); usually the destination operand's type, operand 1's for
    /// SAVETABLE and FINDCHAR (docs/re/survey-pod.md section 3.3).
    /// </summary>
    FromOperandType,
}

/// <summary>What a read of an address outside every region and special-address list returns.</summary>
public enum EclUnmappedRead
{
    /// <summary>
    /// PoR: stack residue (an uninitialised local of the reader). The VM uses <see cref="EclVmPolicy.UndefinedValue"/>
    /// (or the COMPARE residue it models) and logs the read.
    /// </summary>
    StackResidue,

    /// <summary>PoD: 0 (the reader zeroes its result first, GAME.OVR 0x6F38); writes there are ignored.</summary>
    Zero,
}

/// <summary>What RETURN does when the GOSUB stack is empty.</summary>
public enum EclReturnOnEmptyStack
{
    /// <summary>PoR: nothing; the PC is already past the opcode, so the run goes on with the next instruction.</summary>
    FallsThrough,
    /// <summary>
    /// Curse / SotSB: the run ends as at EXIT (SotSB OVR 0x170A calls the EXIT handler 0x0C0B when the stack is empty;
    /// docs/re/survey-sotsb.md section 3.4).
    /// </summary>
    Exits,
}

/// <summary>How scripts see the current character.</summary>
public enum EclCharacterView
{
    /// <summary>
    /// PoR: plain $6B00-area cells, some of them redirected to the current character's record or to program variables
    /// on read, with side effects on write (routines 0x7C8F / 0x7F47). The list is code in <see cref="EclMemory"/>.
    /// </summary>
    Por6B00Redirection,
    /// <summary>
    /// SotSB: PoR's redirection scheme at $7C00 into the 439-byte record (reader OVR 0x9830, writer OVR 0x9D20;
    /// docs/re/survey-sotsb.md section 3.3). The case list is code in <see cref="EclMemory"/>.
    /// </summary>
    Sotsb7C00Redirection,
    /// <summary>
    /// Curse: PoR's case offsets at $7C00 into the 422-byte record (reader GAME.OVR 0x88BC, writer OVR 0x8C27;
    /// docs/re/cotab-ecl.md section 4). The case list is code in <see cref="EclMemory"/>.
    /// </summary>
    Cotab7C00Redirection,

    /// <summary>
    /// CoK: SotSB's case set re-pointed into the 409-byte record (reader GAME.OVR 0x921A, writer OVR 0x9641;
    /// docs/re/cok-view.md). The case list is code in <see cref="EclMemory"/> (<c>EclMemory.CokView.cs</c>).
    /// </summary>
    Cok7C00Redirection,

    /// <summary>
    /// Death Knights: its own case list on the joined 436-byte record (reader <c>tpov_0041:073a</c>, writer
    /// <c>tpov_0041:0a9a</c>; docs/re/dkk-ecl.md section 2). The case list is code in <see cref="EclMemory"/>
    /// (<c>EclMemory.DkkView.cs</c>).
    /// </summary>
    Dkk7C00Redirection,

    /// <summary>
    /// PoD: the current character's 510-byte record mapped whole at $0401–$0800 (byte addr − $401; reader GAME.OVR
    /// 0x6BEA), writes through a per-field whitelist (OVR 0x6C3F; docs/re/survey-pod.md section 3.3).
    /// </summary>
    PodRecordWindow,

    /// <summary>
    /// Dark Queen: Pools' window offsets at $0401-$0800, each mapped to its field of the 414-byte record (reader DQK.EXE
    /// 0x406CD, writer 0x41E1E; docs/re/dqk-ecl.md section 2). Offsets it does not list read 0 and ignore writes.
    /// </summary>
    DqkRecordWindow,
}

/// <summary>The opcode handlers (code). A profile names its set; the VM runs only the sets it has.</summary>
public enum EclHandlerSet
{
    /// <summary>PoR v1.3: <c>EclVm.Execute</c> and the reader/writer of <see cref="EclMemory"/>.</summary>
    Por13,
    /// <summary>
    /// SotSB v1.00–v1.30 (docs/re/survey-sotsb.md sections 3.5, 10): PoR's handlers plus RETURN-exits, two-operand CLOCK,
    /// the 0x3C stub (no row), opcodes 3E–41, SotSB's NEWECL, LOADFILES/LOADPIECES, LOADCHAR, SURPRISE cell and
    /// PROGRAM ids, the moved cells (<see cref="EclProfile.Cells"/>) and the $7C00 character view. The opcodes on the
    /// record (PARTYSTR, PSURPRISE, CHKPARTY, ROB, DAMAGE, SPELL, ADDNPC) run SotSB's own reads of the 439-byte record
    /// (EclVm, EclPartyRules: tpov_0050 handlers, read s155–s171); the host hooks are only the no-party fallback.
    /// </summary>
    Sotsb,
    /// <summary>
    /// Curse of the Azure Bonds v1.2–v1.3 (docs/re/cotab-ecl.md): PoR's handlers with RETURN-exits, two-operand CLOCK,
    /// PROTECT as the copy-protection check (host), opcodes 3E–40, Curse's NEWECL, LOADFILES (an extra outdoor call)
    /// and LOADPIECES (PoR's), the $4BE6 mode switch, the cells of <see cref="EclProfile.Cells"/> and the $7C00 view.
    /// The opcodes on the record (PARTYSTR, PSURPRISE, CHKPARTY, ROB, DAMAGE, SPELL, ADDNPC) run Curse's own reads of
    /// the 422-byte record (EclVm, EclPartyRules: tpov_003c handlers); the host hooks are only the no-party fallback.
    /// </summary>
    Cotab,

    /// <summary>
    /// Pools of Darkness v1.00–v1.10 (docs/re/pod-ecl.md, survey-pod.md section 3): a redesigned VM (byte-addressed
    /// globals with the width from the operand type, the record window, unmapped reads 0) and its own opcode meanings.
    /// <see cref="EclMemory"/> (its PoD model) and <see cref="EclVm"/> (<c>EclVm.Pod.cs</c>) run it.
    /// </summary>
    Pod,
    /// <summary>
    /// Champions of Krynn v1.2 (docs/re/cok-ecl.md): SotSB's opcode table, dispatcher and IF-skip, RETURN-exits, Curse's
    /// two wall flags and LOADFILES without the outdoor call (SotSB's), its own LOADPIECES (<c>tpov_003e:0cf4</c>), camp
    /// as PROGRAM 9 and the $7C00 view of the 409-byte record (docs/re/cok-view.md). The opcodes on
    /// the record are <c>CokEclRules</c>' (docs/re/cok-ecl.md section 7).
    /// </summary>
    Cok,
    /// <summary>
    /// Death Knights of Krynn v1.10 (docs/re/survey-dkk.md section 3): Pools of Darkness' opcode table with three-operand
    /// LOADFILES / LOADPIECES, Champions' addresses with one byte of storage each, the width from the operand type.
    /// </summary>
    Dkk,
    /// <summary>
    /// The Dark Queen of Krynn v1.1 (docs/re/dqk-ecl.md): Pools of Darkness' VM rewritten in C. The memory model and the
    /// handlers are Pools' (<c>EclMemory.Pod.cs</c>, <c>EclVm.Pod.cs</c>) with the differences in <c>EclMemory.Dqk.cs</c> and
    /// <c>EclVm.Dqk.cs</c>.
    /// </summary>
    Dqk,
}

/// <summary>
/// The fixed VM cells the handlers and the script init use (they move with the regions from dialect to dialect).
/// Docs: ecl-format.md (PoR), survey-sotsb.md section 10 (SotSB, each with its GAME.OVR offset).
/// </summary>
public sealed record EclCells
{
    /// <summary>NEWECL stores the old script id here (PoR $49F2; SotSB $4BF2, OVR 0x184E).</summary>
    public required ushort OldScriptId { get; init; }
    /// <summary>The 3D-view flag LOADFILES tests (PoR $49E6; SotSB $4BE6, OVR 0x18F9).</summary>
    public required ushort ViewFlag { get; init; }
    /// <summary>LOADFILES stores the map id here (PoR $49C5; SotSB $4BC5, OVR 0x190E).</summary>
    public required ushort MapId { get; init; }
    /// <summary>LOADFILES clears this after a map load (PoR $6DC9; SotSB $7EC9, OVR 0x1922).</summary>
    public required ushort MapLoadedClear { get; init; }
    /// <summary>LOADPIECES' slot flags (PoR $49E7, $49E8; SotSB $4BE7, $4BE8 and a third, $4BE9, OVR 0x1947–0x196B).</summary>
    public required IReadOnlyList<ushort> WallFlags { get; init; }
    /// <summary>The party size (PoR $6E3E; SotSB $7F3E, character-view read case 0x33E).</summary>
    public required ushort PartySize { get; init; }
    /// <summary>
    /// Where SURPRISE writes its result (PoR $6DCB; SotSB writes the constant $02CB through the writer, OVR 0x2658,
    /// which is no region cell and no special write case: the result is lost).
    /// </summary>
    public required ushort SurpriseResult { get; init; }
    /// <summary>The script init's fixed writes, in program order (PoR 0x7689; SotSB OVR 0x9291–0x92B8).</summary>
    public required IReadOnlyList<(ushort Cell, ushort Value)> InitWrites { get; init; }
    /// <summary>The script init sets <see cref="ViewFlag"/> to 1 after the vectors (PoR yes; SotSB no, OVR 0x922C).</summary>
    public required bool InitSetsViewFlag { get; init; }
    /// <summary>
    /// Ranges the script init zeroes unless a save is being loaded (PoR $4A00–$4A1F, $6E79–$6E82; SotSB $4C00–$4C1F,
    /// $7F79–$7F82, OVR 0x9332–0x937A).
    /// </summary>
    public required IReadOnlyList<(ushort First, ushort Last)> InitClears { get; init; }
    /// <summary>First cell of the character view (PoR $6B00; SotSB $7C00).</summary>
    public required ushort CharacterView { get; init; }
}

/// <summary>
/// A VM profile (docs/module-format.md section 5.1): the choices of one ECL dialect, named by a module's <c>vm</c>. Choices
/// that are data are fields here; choices that are code (the opcode handlers, the character view) are named by
/// <see cref="Handlers"/> and <see cref="CharacterView"/> and live in <see cref="EclVm"/> and <see cref="EclMemory"/>.
/// What a VM does on undefined ground (an unhandled opcode, a read past a buffer) is <see cref="EclVmPolicy"/>, which is per VM instance, not per profile.
/// Profiles come from <see cref="EclProfiles"/>.
/// </summary>
public sealed record EclProfile
{
    /// <summary>The name a module's manifest uses (<c>vm</c>).</summary>
    public required string Name { get; init; }

    /// <summary>VM address of the first loaded script byte.</summary>
    public required ushort ScriptBase { get; init; }
    /// <summary>Block bytes in front of the script that are not loaded.</summary>
    public required int ScriptPrefix { get; init; }
    /// <summary>Size of the script area: longer blocks are cut to it.</summary>
    public required int ScriptAreaSize { get; init; }
    /// <summary>Entry vectors at the start of a script.</summary>
    public required int VectorCount { get; init; }
    /// <summary>The vector run on a script switch and after a load.</summary>
    public required int InitVector { get; init; }

    /// <summary>The memory regions, in address order.</summary>
    public required IReadOnlyList<EclMemoryRegion> Regions { get; init; }
    public required EclOperandWidthRule OperandWidth { get; init; }
    public required EclUnmappedRead UnmappedRead { get; init; }

    /// <summary>Opcode table: handler rows, operand counts, variadic count position, and the IF-skip counts.</summary>
    public required EclOpcodeTable Opcodes { get; init; }
    public required EclReturnOnEmptyStack ReturnOnEmptyStack { get; init; }

    /// <summary>CALL ids (raw operand address) the program implements, with what each does. Other ids do nothing.</summary>
    public required IReadOnlyDictionary<ushort, string> CallIds { get; init; }
    /// <summary>PROGRAM ids the program implements, with what each does. Other ids do nothing.</summary>
    public required IReadOnlyDictionary<ushort, string> ProgramIds { get; init; }
    /// <summary>PROGRAM ids after which the run ends like EXIT (subject to <see cref="ProgramExitGuardCell"/>).</summary>
    public required IReadOnlySet<ushort> ProgramIdsThatExit { get; init; }
    /// <summary>
    /// When set, a PROGRAM id of <see cref="ProgramIdsThatExit"/> ends the run only while this VM cell holds
    /// <see cref="ProgramExitGuardValue"/> (SotSB: $4C38 = 0, OVR 0x422E; PoD: $0024 = 1, <c>tpov_0040:1f1f</c>). Null: it
    /// always does (PoR).
    /// </summary>
    public ushort? ProgramExitGuardCell { get; init; }

    /// <summary>The value <see cref="ProgramExitGuardCell"/> must hold for the exit (SotSB 0, PoD 1).</summary>
    public ushort ProgramExitGuardValue { get; init; }

    /// <summary>
    /// Opcodes beyond EXIT / GOTO / RETURN / NEWECL whose handler always ends the run (PoD: 0x23, GAME.OVR 0x26F4, calls
    /// the EXIT handler). The flow analysis stops there; empty for PoR, Curse and SotSB.
    /// </summary>
    public IReadOnlySet<byte> EndsRun { get; init; } = new HashSet<byte>();

    public required EclCharacterView CharacterView { get; init; }
    public required EclHandlerSet Handlers { get; init; }

    /// <summary>The fixed cells the handlers use.</summary>
    public required EclCells Cells { get; init; }

    /// <summary>Size of a character / monster record (PoR 285; SotSB 439).</summary>
    public required int RecordSize { get; init; }

    /// <summary>Whether a save stores the script bytes (else the script is reloaded by id).</summary>
    public required bool ScriptBytesSaved { get; init; }

    /// <summary>The VM cell that holds the current disk, or null for a dialect with no disks.</summary>
    public required ushort? DiskCell { get; init; }
    /// <summary>Resource kinds (module-format.md section 2 names) whose lookups go through the bank = current disk.</summary>
    public required IReadOnlySet<string> BankedKinds { get; init; }
    /// <summary>
    /// Resource kinds kept in bank 0 whose <c>meta.disk</c> is checked against the current disk (the program opens the
    /// current disk's file and fails when the block is not there).
    /// </summary>
    public required IReadOnlySet<string> DiskCheckedKinds { get; init; }

    /// <summary>Last script address.</summary>
    public ushort ScriptEnd => (ushort)(ScriptBase + ScriptAreaSize - 1);

    /// <summary>Block offset (prefix included) of VM script address <paramref name="addr"/>.</summary>
    public int AddressToOffset(int addr) => addr - ScriptBase + ScriptPrefix;
    /// <summary>VM script address of block offset <paramref name="off"/> (prefix included).</summary>
    public ushort OffsetToAddress(int off) => (ushort)(ScriptBase + off - ScriptPrefix);
    /// <summary>Block offset of the first byte after the vector table.</summary>
    public int FirstCodeOffset => ScriptPrefix + 4 * VectorCount;

    public override string ToString() => Name;

    // Area loop (cotab-ecl.md sections 7, 10). Kept together at the end of the class.

    /// <summary>The area loop's facts: start script, leave-area flag, mode bytes, switch shape, step cells.</summary>
    public required EclAreaLoopRules AreaLoop { get; init; }
}

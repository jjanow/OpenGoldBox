using System.Globalization;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>Supplies script blocks (whole DAX blocks, prefix included) by disk and script id.</summary>
public interface IEclScriptSource
{
    /// <summary>The block, or null when <c>ECL&lt;disk&gt;.DAX</c> has no block <paramref name="script"/>.</summary>
    byte[]? LoadBlock(int disk, int script);
}

/// <summary>Why a run ended.</summary>
public enum EclStopReason
{
    /// <summary>EXIT (0x00), or PROGRAM 9 (which ends the run like EXIT).</summary>
    Exit,
    /// <summary>NEWECL (0x20): the new script is loaded; its vectors 4, 0, 1 are next (<see cref="EclVm.FollowScriptChanges"/>).</summary>
    NewScript,
    /// <summary>The party-defeated flag DS:49FF was set (<see cref="EclVm.ExternalStop"/>).</summary>
    ExternalStop,
    /// <summary>The step budget ran out.</summary>
    Budget,
    /// <summary>A VM fault: PC outside the script area, a decode past the end, a missing script, DIV by zero.</summary>
    Fault,
    /// <summary>An opcode with no handler (PoR: 0x1F, ≥ 0x3E; SotSB: 0x1F, 0x3C, ≥ 0x42) with <see cref="UnhandledOpcodeMode.StopWithDiagnostic"/>.</summary>
    UnhandledOpcode,
    /// <summary>The host had no answer for an input request (<see cref="EclAwaitingInput"/>); the game would be waiting.</summary>
    AwaitingInput,
}

public sealed record EclRunResult(EclStopReason Reason, int Steps, string? Message = null);

/// <summary>A condition the original program does not survive or leaves undefined.</summary>
public sealed class EclVmFault(string message) : Exception(message);

/// <summary>
/// Headless ECL virtual machine for Pool of Radiance (DOS v1.3), built from docs/re/ecl-format.md, and for Secret of
/// the Silver Blades (the <see cref="EclHandlerSet.Sotsb"/> branches, docs/re/survey-sotsb.md section 10). Instructions are
/// decoded at run time from the live script area at the PC (scripts may write into it). Operand slots and string
/// slots persist from one instruction to the next as in the program, so a type-0 operand used as an address keeps
/// the previous high byte. Every opcode's effect is program-checked (ecl-format.md opcode table, From P); the choices
/// the spec leaves open live in <see cref="EclVmPolicy"/>. The dialect's data (script layout, opcode and IF-skip
/// tables, PROGRAM ids that end the run, the fixed cells) comes from the <see cref="Profile"/>; the handlers here are
/// the <see cref="EclHandlerSet.Por13"/> code with the SotSB handlers branching off where the program differs.
/// </summary>
public sealed partial class EclVm
{
    /// <summary>Flag indices, in DS:6F78..6F7D order.</summary>
    public const int FlagEq = 0, FlagNe = 1, FlagLt = 2, FlagGt = 3, FlagLe = 4, FlagGe = 5;

    private const int SlotCount = 3 + 255 + 2; // largest fixed part + largest count + spare
    private readonly byte[] _slotType = new byte[SlotCount];
    private readonly byte[] _slotLo = new byte[SlotCount];
    private readonly byte[] _slotHi = new byte[SlotCount];
    /// <summary>String slot used by each operand (0 = none): the k-th text operand of the instruction fills slot k.</summary>
    private readonly int[] _slotString = new int[SlotCount];
    /// <summary>String slots DS:6FC8 + 256·k (k from 1); they keep their text until a later text operand replaces it.</summary>
    private readonly string[] _strings = Enumerable.Repeat("", SlotCount + 1).ToArray();
    private int _textOperands;
    /// <summary>Operands loaded by the current instruction, as loaded (a variadic tail reuses slots 1..n).</summary>
    private readonly List<EclTraceOperand> _loaded = [];

    private readonly Stack<ushort> _gosub = new();
    /// <summary>Opcode dispatched by the current and by the previous step (not the IF-skipped one; CLOCK uses it).</summary>
    private byte _lastHandler = 0xFF, _previousHandler = 0xFF;
    /// <summary>Value of the last memory read made by a numeric COMPARE operand fetch: the reader's stack slot.</summary>
    private ushort? _compareReadResidue;
    private EclTraceStep? _step;
    private long _seq;
    private bool _pendingNotLoaded;

    public EclMemory Memory { get; }
    public IEclHost Host { get; }
    public EclVmPolicy Policy => Memory.Policy;
    /// <summary>The VM profile (docs/module-format.md section 5.1): the memory's, so the two never disagree.</summary>
    public EclProfile Profile => Memory.Profile;
    public IEclScriptSource? Scripts { get; set; }
    public IEclTraceSink? Trace { get; set; }

    /// <summary>Program counter (DS:49ED).</summary>
    public ushort Pc { get; set; }
    /// <summary>The five entry vectors (DS:49E3..49EB), raw 16-bit fields.</summary>
    public ushort[] Vectors { get; }

    /// <summary>The address of the instruction now executing (its opcode), or null between instructions: while a host
    /// call waits for the player inside one, <see cref="Pc"/> may already be past its operands. Read-only, for the
    /// debug monitor (docs/debug-tools.md).</summary>
    public ushort? InstructionPc => _step?.Pc;
    /// <summary>Compare flags = ≠ &lt; &gt; ≤ ≥ (DS:6F78..6F7D).</summary>
    public bool[] Flags { get; } = new bool[6];

    public int StackDepth => _gosub.Count;
    public IReadOnlyCollection<ushort> GosubStack => _gosub;

    /// <summary>String slot <paramref name="k"/> (1-based), as the last text operand that used it left it.</summary>
    public string StringSlot(int k) => _strings[k];

    /// <summary>Script id now loaded.</summary>
    public int CurrentScript { get; private set; } = -1;
    /// <summary>Disk number the current script was loaded from.</summary>
    public int CurrentDisk { get; set; }
    /// <summary>Script id given to the last NEWECL, until <see cref="FollowScriptChanges"/> runs its vectors.</summary>
    public int? PendingScript { get; private set; }

    /// <summary>Stop flag (DS:442E).</summary>
    public bool StopFlag { get; private set; }
    /// <summary>
    /// Script-changed flag (DS:442F): set by NEWECL and, as in the program, not cleared by the run loop; only
    /// <see cref="FollowScriptChanges"/> (0x3FFA) and <see cref="RunLoadedGame"/> (area entry, 0x4062) clear it. After
    /// running vector 0 or 1 for a command, a caller follows the switch whenever this is set (0x41A1, 0x4230, 0x4159).
    /// </summary>
    public bool ScriptChanged { get; private set; }
    private bool _newEclThisRun;
    /// <summary>Between a Load (0x403E) and the first command read: DS:4436 is stale.</summary>
    private bool _afterLoadBeforeCommand;
    /// <summary>DS:49FF "party defeated": while set, the run loop stops (set by DAMAGE and the after-combat check in the game).</summary>
    public bool ExternalStop { get; set; }
    /// <summary>
    /// The land's recovery tables from the module (<c>rules/overland.json</c> "recovery"), for the switch into block 26
    /// (0x3F86); null: the module has none, and the recovery is skipped with a diagnostic.
    /// </summary>
    public Explore.OverlandRecoveryTables? OverlandRecovery { get; set; }
    /// <summary>
    /// DS:49F8 "loading a save": set by the main menu's Load command; the next script init then keeps $4A00–$4A1F and
    /// $6E79–$6E82, and clears this flag.
    /// </summary>
    public bool LoadingSave { get; set; }

    /// <summary>
    /// Curse DS:4FE0, set by PROGRAM 3 (OVR 0x3A07): the run loop (tpov_003c:3607, OVR 0x3F10) dispatches only while
    /// it is 0, so every later run executes nothing, and the area loop (OVR 0x4061) ends and clears it. The host clears
    /// it when it leaves the area loop. The caller (the main loop in <c>entry</c>, <c>root:0292</c>; cotab13 s171) then
    /// resets the whole game state (<c>tpov_0060:06e5</c>: the VM areas zeroed, position 7, 13 facing 2, DS:4FE0 = 0,
    /// mode 4) and goes back to the start menu (<c>tpov_00a7:0000</c> / <c>:01cc</c>); the Client leaves to its start
    /// menu there (<c>ExploreScreen.AfterCommand</c>'s CotabMenu, <c>Program.CotabMenuAfter</c>: the reset's start state, then
    /// the start menu).
    /// </summary>
    public bool LeaveArea { get; set; }

    /// <summary>
    /// Curse PROGRAM 8 (OVR 0x3A07) ends in START 0x6700, which restores the program's interrupt vectors and halts
    /// (START 0x9059): the game is over and nothing else runs.
    /// </summary>
    public bool GameEnded { get; set; }

    /// <summary>
    /// DS:4432: the area loop's first pass (0x403E) arms it (0x4058) and clears DS:4433 / DS:4434; LOADFILES sets 4434
    /// (0x19F8), LOADPIECES 4433 (0x1A66). Once all three are set the handler's end draws the interface (START 0x3379
    /// and the party list, 0x1B05–0x1B2C: <see cref="EntryInterfaceDue"/>) and clears 4432, so the first pass's own
    /// draw at 0x40BE does not run. Armed by the loaded entry (<see cref="ArmEntryDraw"/>).
    /// </summary>
    public bool EntryDrawArmed { get; set; }
    private bool _entryFiles, _entryPieces;

    /// <summary>Raised when a LOADFILES / LOADPIECES pair completes in an armed first pass (0x1B1A).</summary>
    public event Action? EntryInterfaceDue;

    /// <summary>The first pass arms the pair's draw (0x4044–0x4058).</summary>
    public void ArmEntryDraw() => (EntryDrawArmed, _entryFiles, _entryPieces) = (true, false, false);

    private void EntryPairStep(bool files)
    {
        if (files)
            _entryFiles = true;
        else
            _entryPieces = true;
        if (EntryDrawArmed && _entryFiles && _entryPieces)
        {
            EntryInterfaceDue?.Invoke();
            EntryDrawArmed = false; // 0x1B2C
        }
    }

    /// <summary>Opcode now executing / previous (DS:6F7F / 6F7E).</summary>
    public byte Opcode { get; set; }
    public byte PreviousOpcode { get; set; }
    public int CurrentVector { get; private set; } = -1;

    /// <summary>Diagnostics that occurred outside a traced step.</summary>
    public List<string> Diagnostics { get; } = [];
    /// <summary>Count of all diagnostics since construction.</summary>
    public int DiagnosticCount { get; private set; }

    /// <summary>The party opcodes read from the program (LOADCHAR, CHKPARTY, SPELL, ROB, DAMAGE); draws go through the host.</summary>
    public EclPartyRules PartyRules { get; }

    /// <summary>The effect handlers DAMAGE runs (<see cref="EclPartyRules.EffectTrigger"/>).</summary>
    public Game.EffectHandlers Effects { get; }

    /// <param name="memory">The VM memory; it carries the profile (<see cref="EclMemory.Profile"/>).</param>
    /// <param name="host">The game side.</param>
    /// <param name="profile">The VM profile, when the caller names one: it must be the memory's.</param>
    public EclVm(EclMemory memory, IEclHost host, EclProfile? profile = null)
    {
        if (profile is not null && !ReferenceEquals(profile, memory.Profile))
            throw new ArgumentException(
                $"VM profile {profile.Name} differs from the memory's ({memory.Profile.Name})", nameof(profile));
        Memory = memory;
        Host = host;
        Vectors = new ushort[Profile.VectorCount];
        PartyRules = new EclPartyRules(memory, range =>
        {
            ushort r = 0;
            HostCall("Random", [Num(range)], () => Num(r), () => r = Host.Random((ushort)range));
            return r;
        });
        PartyRules.Diagnostic += Diag;
        // DAMAGE's saving throw (class 12) and to-hit (class 16) effects: the program's handlers (0x2B1E4; Curse's
        // lists and handlers through tpov_00e3:0414).
        Effects = new Game.EffectHandlers(n => (ushort)PartyRules.Random(n))
        {
            // CoK runs Curse's engine with its own handler table DS:6B94 and dispatcher tpov_00db:057c (as its kit does).
            Cotab = CotabHandlers || CokFamily,
            Cok = CokFamily,
            Dkk = DkkHandlers,
            Sotsb = Profile.Handlers == Profiles.EclHandlerSet.Sotsb,
            SotsbAgeChanged = Memory.SotsbAgeChanged, // SotSB DS:7D44: one program global (Haste, the year carry)
        };
        Effects.AttachTo(PartyRules);
        // CoK's to-hit tpov_00db:0ffb and save :113a run the dispatcher tpov_00db:057c on the roll (CokExploreRolls):
        // the VM's effect engine, whichever engine Effects is when the roll runs.
        if (CokFamily)
            CokRollTrigger = (m, cls, roll) => Effects.EclTrigger(m, cls, roll, PartyRules.LastSaveType);
        PartyRules.Damaged += d => HostCall("DamageReport", [d.Target.Name, Num(d.Damage), d.Dies ? "dies" : "hit"], null,
            () => Host.DamageReport(d));
        PartyRules.DamageApplied += m => Host.DamageApplied(m); // drawing only: not a traced host call
        Memory.Written += w => _step?.Writes.Add(w);
        Memory.Diagnostic += Diag;
        Memory.WallSetRequested += (slot, set) =>
            HostCall("LoadWallSet", [Num(slot), Num(set)], null, () => Host.LoadWallSet(slot, set));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Script loading
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>Disk number for the next script load: DS:5376 (= VM $6E12).</summary>
    public int DiskForLoad() => Memory.Disk;

    /// <summary>Loads script <paramref name="script"/> from <see cref="Scripts"/> (disk from <see cref="DiskForLoad"/>) and runs the script init.</summary>
    public void LoadScript(int script, int? disk = null)
    {
        int d = disk ?? DiskForLoad();
        if (Scripts is null)
            throw new EclVmFault($"no script source to load script {script}");
        var block = Scripts.LoadBlock(d, script);
        if (block is null && disk is null && Profile.Name == EclProfiles.Por13Name && OwnDisk(script) is { } own)
        {
            // Original bug (docs/re/original-bugs.md "Fleeing at Stojanow Gate"): PoR's ECL2 block 9 switches to
            // block 6 (ECL5) without setting $6E12, and the program's loader 0x7814 retries its load
            // forever. The script's own disk is taken instead, as a SAVE #d, [$6E12] before the NEWECL would (PoR only:
            // $6E12 is PoR's disk cell; the other games still fault).
            Memory.Write(0x6E12, (ushort)own);
            d = own;
            block = Scripts.LoadBlock(d, script);
        }
        if (block is null)
            throw new EclVmFault($"no script {script} on disk {d}");
        LoadScriptBlock(block, script, d);
    }

    /// <summary>The one disk (1–8) other than the current that holds <paramref name="script"/>, or null.</summary>
    private int? OwnDisk(int script)
    {
        int? found = null;
        for (int k = 1; k <= 8; k++)
        {
            if (k == Memory.Disk || Scripts!.LoadBlock(k, script) is null)
                continue;
            if (found is not null)
                return null;
            found = k;
        }
        return found;
    }

    /// <summary>Copies a block (minus its prefix) to $9900 and runs the script init (<see cref="InitScript"/>).</summary>
    public void LoadScriptBlock(ReadOnlySpan<byte> block, int script, int disk, bool? loadingSave = null)
    {
        Memory.LoadScriptBlock(block);
        CurrentScript = script;
        CurrentDisk = disk;
        if (loadingSave is { } l)
            LoadingSave = l;
        InitScript();
        Trace?.Event("load", new Dictionary<string, string>
        {
            ["script"] = script.ToString(CultureInfo.InvariantCulture),
            ["disk"] = disk.ToString(CultureInfo.InvariantCulture),
            ["vectors"] = string.Join(",", Vectors.Select(JsonlTraceWriter.Hex)),
        });
    }

    /// <summary>
    /// Script init (GAME.OVR 0x7689) on the script already in the area: PC = $9900, GOSUB stack and the six flags
    /// cleared, $6DE1 = 255, $6DD2 = $6DD3 = 0, $49E5 = 0, the five vectors read, $49E6 = 1; unless
    /// <see cref="LoadingSave"/> (DS:49F8) is set, $4A00–$4A1F and $6E79–$6E82 are zeroed; DS:49F8 is cleared. It also
    /// resets the 3D-view colour bytes behind $C059 / $C05F (DS:6F68 = 0x41, DS:6F69 = 9, 0x76A3). The cells come from
    /// <see cref="EclProfile.Cells"/>: SotSB's init (OVR 0x922C) writes $7EE1, $7ED2, $7ED3 and $4BE5, sets no view flag
    /// and clears $4C00–$4C1F and $7F79–$7F82 unless DS:67F0 is set.
    /// </summary>
    public void InitScript()
    {
        var cells = Profile.Cells;
        _gosub.Clear();
        Memory.PictureShown = false; // 0x768F (SotSB OVR 0x9237: DS:A4C8)
        Memory.ClearEncounterDraw(); // 0x76B2: DS:84C8–84C9
        Memory.Ds84D2 = false; // 0x7699 (SotSB OVR 0x923C: DS:A4B6, A4B7)
        Memory.Ds84D3 = false;
        PodClearFlags(); // all six; Dark Queen (0x402FB) the first four
        if (PodHandlers)
        {
            PodIconSlot = 8; // PoD init tpov_0055:01c1 step 3: DS:B029 := 8
            Memory.PodView.ScriptInitialised(); // PoD tpov_0055:01c1: DS:C584 := 0, DS:C588 := 1, DS:C56E (2) := 0
        }
        Memory.SpecialWriteValues[0xC059] = 0x41;
        Memory.SpecialWriteValues[0xC05F] = 0x09;
        Memory.ViewRedrawFlags |= ViewRedraw.Backdrop; // 0x76AD: DS:84E5 := 1 (SotSB OVR 0x9250: DS:A4CB)
        foreach (var (cell, value) in cells.InitWrites)
            Memory.Write(cell, value);
        ReadVectors();
        if (cells.InitSetsViewFlag)
        {
            // Curse's init (OVR 0x82C0) stores $4BE6 = 1 straight into the area: the writer's mode switch does not run.
            if (Profile.AreaLoop.InitStoresViewFlagRaw)
                Memory.StoreRaw(cells.ViewFlag, 1);
            else
                Memory.Write(cells.ViewFlag, 1);
        }
        if (!LoadingSave)
        {
            foreach (var (first, last) in cells.InitClears)
                for (int a = first; a <= last; a++)
                    Memory.Write((ushort)a, 0);
        }
        // Curse's init (OVR 0x82C0) leaves DS:4FDB set: the area loop clears it after vector 4 and the switch chain
        // (OVR 0x4061), so a script switch right after a load keeps the cells too (RunLoadedGame).
        if (!Profile.AreaLoop.InitKeepsLoadingFlag)
            LoadingSave = false;
        Memory.RaiseScriptInitialised();
    }

    /// <summary>
    /// Reads the vectors from the script area. The loader sets PC = $9900 and five times loads one operand starting
    /// one byte further on (that byte is ignored).
    /// </summary>
    public void ReadVectors()
    {
        Pc = Profile.ScriptBase;
        for (int k = 0; k < Profile.VectorCount; k++)
        {
            _textOperands = 0;
            LoadOperands(1, 1);
            Vectors[k] = RawWord(1); // raw 16-bit field, not dereferenced
        }
    }

    /// <summary>Marks a script as current without loading (state taken from a save or a capture).</summary>
    public void SetCurrentScript(int script, int disk)
    {
        CurrentScript = script;
        CurrentDisk = disk;
    }

    /// <summary>
    /// The main menu's "Load game" (save already copied into memory): DS:49F8 set, the script init on the saved
    /// script (no file read), then vector 4.
    /// </summary>
    public EclRunResult RunLoadedGame(int maxSteps = 100_000)
    {
        // Area entry 0x403E: DS:4430 and DS:442F cleared (0x404E, 0x4062). A NEWECL in this vector 4 runs nothing
        // further now: the program goes on to read a command with DS:442F still set, so the next command's vector 0
        // (or 1) is followed by FollowScriptChanges (ecl-format.md "Steps, doors and script switches").
        if (Memory.Party is { } party)
        {
            party.ChangedByScript = false;
            party.Selected = null; // DS:4436 is stale until the command read after vector 4 (CommandRead)
        }
        _afterLoadBeforeCommand = true;
        ScriptChanged = false;
        Memory.FilesLoadedSinceSwitch = false; // DS:4431 := 0 (0x4053)
        LoadingSave = true;
        if (Profile.AreaLoop.NewGameScript is not null)
            return RunAreaEntry(maxSteps); // Curse: the area loop tpov_003c:3758 (EclVm.AreaLoop.cs)
        InitScript();
        Trace?.Event("restore", new Dictionary<string, string>
        {
            ["script"] = CurrentScript.ToString(CultureInfo.InvariantCulture),
            ["disk"] = CurrentDisk.ToString(CultureInfo.InvariantCulture),
            ["vectors"] = string.Join(",", Vectors.Select(JsonlTraceWriter.Hex)),
        });
        var r = RunVector(Profile.InitVector, maxSteps);
        // 0x40CD-0x40D6: after vector 4 the area loop writes $49F2 = the block now current (DS:84DC), so a NEWECL in
        // this vector 4 leaves the new block there, not the old one NEWECL wrote (ecl-format.md "DS:49FF in a switch", AreaLoopProgramTests).
        if (PorHandlers)
            Memory.Write(0x49F2, (ushort)CurrentScript);
        CommandRead();
        return r;
    }

    /// <summary>
    /// The area loop reads a command (0x40DB / 0x4179): the current character is remembered as the selected one
    /// (DS:4436), which EXIT and PROGRAM restore after a LOADCHAR. Call before running vector 0 or 1 for a key.
    /// </summary>
    public void CommandRead() => CommandRead(true);

    /// <summary>
    /// <see cref="CommandRead()"/>; <paramref name="topOfLoop"/>: the read at the top of the command loop, after which
    /// Curse stores the running id into $4BF2 while no switch is pending (<see cref="EclAreaLoopRules.CommandReadWritesScriptId"/>);
    /// the reads after a camp or a $7ECA run do not.
    /// </summary>
    public void CommandRead(bool topOfLoop)
    {
        if (topOfLoop && Profile.AreaLoop.CommandReadWritesScriptId && !ScriptChanged)
            Memory.Write(Profile.Cells.OldScriptId, (byte)CurrentScript);
        _afterLoadBeforeCommand = false;
        // Curse tpov_0099:08df: the read first clears the step-cancel cell $7EC9, straight into the area.
        if (Profile.AreaLoop is { StepGameMode: not null, StepCancelCell: { } cancel })
            Memory.StoreRaw(cancel, 0);
        if (Memory.Party is { } party)
            party.Selected = party.Current;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Running
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>Run loop (GAME.OVR 0x3EB7): PC = vector, execute until the stop flag or the budget.</summary>
    public EclRunResult RunVector(int vector, int maxSteps = 100_000)
    {
        CurrentVector = vector;
        return RunFrom(Vectors[vector], maxSteps);
    }

    /// <summary>Runs from an address until stopped.</summary>
    public EclRunResult RunFrom(ushort pc, int maxSteps = 100_000)
    {
        Pc = pc;
        StopFlag = false;
        _newEclThisRun = false;
        Trace?.Event("run", new Dictionary<string, string>
        {
            ["script"] = CurrentScript.ToString(CultureInfo.InvariantCulture),
            ["vec"] = CurrentVector.ToString(CultureInfo.InvariantCulture),
            ["pc"] = JsonlTraceWriter.Hex(pc),
        });
        int steps = 0;
        EclRunResult result;
        while (true)
        {
            if (GameEnded)
            {
                result = new EclRunResult(EclStopReason.Exit, steps, "the program ended (PROGRAM 8, START 0x6700)");
                break;
            }
            if ((LeaveArea || RestartArea) && Profile.AreaLoop.RunLoopStopsOnLeaveArea)
            {
                result = new EclRunResult(EclStopReason.Exit, steps, "the leave-area flag set (Curse DS:4FE0, SotSB DS:67F5): the run loop dispatches nothing");
                break;
            }
            if (StopFlag)
            {
                result = new EclRunResult(_newEclThisRun ? EclStopReason.NewScript : EclStopReason.Exit, steps);
                break;
            }
            if (ExternalStop)
            {
                result = new EclRunResult(EclStopReason.ExternalStop, steps);
                break;
            }
            if (steps >= maxSteps)
            {
                result = new EclRunResult(EclStopReason.Budget, steps);
                break;
            }
            steps++;
            var r = Step();
            if (r is not null)
            {
                result = r with { Steps = steps };
                break;
            }
        }
        Trace?.Event("end", new Dictionary<string, string>
        {
            ["reason"] = result.Reason.ToString(),
            ["steps"] = result.Steps.ToString(CultureInfo.InvariantCulture),
            ["pc"] = JsonlTraceWriter.Hex(Pc),
        });
        return result;
    }

    /// <summary>VM $6DD5: set by the forward-step key when the step leaves the 16×16 map (geo-format.md "Edges").</summary>
    public const ushort EdgeStepCell = 0x6DD5;

    /// <summary>
    /// The event accessor (0x2EE71) for the party's square on the map in memory, for the two re-reads at a script
    /// switch: at the start of each pass (argument false: the old map is still in memory) and in the view redraw after
    /// vector 4 (argument true: vector 4's LOADFILES has loaded the new map; 0x3FF5 → 0x2DD22). Null leaves
    /// <see cref="EclPartyPosition.EventByte"/> as it is. The second read happens only when the redraw runs
    /// (DS:49F9 / DS:49FA / DS:4431 test at 0x3FD2–0x3FF5) and the view is 3D (0x2DCF4's own test).
    /// </summary>
    public Func<bool, byte>? ScriptSwitchEventByte { get; set; }

    /// <summary>
    /// The script switch redrew the view after vector 4 (0x3FD2–0x3FF5 → 0x2DCF4): the window shows the view (3D or
    /// overland) again, over a picture or a CLEARBOX blank left by the old script.
    /// </summary>
    public event Action? ScriptSwitchRedrawn;

    /// <summary>
    /// Curse's script switch <c>tpov_003c:3677</c> starts a pass (the new script loaded, vector 4 not yet run): the
    /// screen still shows the old script's view and keeps it through vector 4's texts and key waits, until the pass's
    /// redraw (<see cref="ScriptSwitchRedrawn"/>, <c>:36d6</c>–<c>:3706</c>) or another routine draws the view (DOSBox-X
    /// s122: script 1's view under script 3's entry text). PoR's switch 0x3EFA the same, its redraw at 0x3FF5
    /// (DOSBox-X s124; no shipped PoR script prints in vector 4 before a CALL $2C90, so only a test script shows it).
    /// Display only.
    /// </summary>
    public event Action? ScriptSwitchStarted;

    /// <summary>The last pass of the script switch ended (no NEWECL pending, or a run ended abnormally).</summary>
    public event Action? ScriptSwitchEnded;

    /// <summary>
    /// After a run that switched scripts (routine 0x3EFA), while the script-changed flag DS:442F is set: the new script
    /// is already loaded and initialised by NEWECL. Each pass reads the event byte of the party's square again
    /// (<see cref="ScriptSwitchEventByte"/>), clears the edge-step cell $6DD5 (0x3F00–0x3F16), saves the current
    /// character, sets the view mode DS:49FA = 1 and runs vector 4. The flag is **not** tested after vector 4: the view
    /// mode becomes 2/3/4 for blocks 25/26/27 with $49E6 = 0, the redraw re-reads the event byte, the flag is cleared
    /// (0x3FFA) and vector 0 of the script now loaded runs (after a NEWECL in vector 4 that is the newest script's, whose
    /// vector 4 is skipped); unless vector 0 set the flag again, vector 1 runs and the saved current character is
    /// restored (0x4016). Repeats while the flag is set (at most <paramref name="maxSwitches"/> passes).
    /// </summary>
    public EclRunResult FollowScriptChanges(int maxStepsPerRun = 100_000, int maxSwitches = 32)
    {
        bool started = false;
        try
        {
            return FollowScriptChangePasses(maxStepsPerRun, maxSwitches, ref started);
        }
        finally
        {
            if (started)
                ScriptSwitchEnded?.Invoke(); // PoR's shape; Curse's raises its own
        }
    }

    private EclRunResult FollowScriptChangePasses(int maxStepsPerRun, int maxSwitches, ref bool started)
    {
        var last = new EclRunResult(EclStopReason.Exit, 0);
        for (int i = 0; i < maxSwitches && ScriptChanged; i++)
        {
            LoadPending();
            if (Profile.AreaLoop.ScriptSwitch == EclScriptSwitchShape.Cotab)
            {
                ScriptSwitchStarted?.Invoke();
                last = FollowScriptChangeCotab(maxStepsPerRun, out bool ok);
                if (!ok || !ScriptChanged)
                    ScriptSwitchEnded?.Invoke();
                if (!ok)
                    return last;
                if (!ScriptChanged)
                    Memory.PreviousGameMode = Memory.GameMode; // tpov_003c:3753, DS:4FD4 := DS:4FD3 once no NEWECL is pending
                continue;
            }
            if (ScriptSwitchEventByte?.Invoke(false) is { } ev)
                Memory.Position.EventByte = ev;
            Memory.Write(EdgeStepCell, 0);
            var saved = Memory.Party?.Current;
            Memory.PreviousViewMode = Memory.ViewMode; // DS:49F9 := DS:49FA (0x3F28)
            Memory.ViewMode = 1;
            // PoR's switch 0x3EFA runs vector 4 before its redraw (0x3FF5) too: the window keeps the old script's
            // view under vector 4's texts (DOSBox-X s124, the entry-page test save: 0 pixels in the box).
            started = true;
            ScriptSwitchStarted?.Invoke();
            last = RunVector(Profile.InitVector, maxStepsPerRun);
            // 0x3EFA never tests DS:49FF: after a vector that destroyed the party the pass goes on (view mode, redraw,
            // vectors 0 and 1, which then run nothing, and the current member restored; ecl-format.md "DS:49FF in a switch", AreaLoopProgramTests).
            if (last.Reason is not (EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.ExternalStop))
                return last;
            LoadPending();
            if (ReadMem(Profile.Cells.ViewFlag) == 0 && CurrentScript is >= 25 and <= 27)
            {
                Memory.ViewMode = (byte)(CurrentScript - 23);
                // 0x3F6D–0x3F89: into block 26 with Yarash beaten and the river flag clear, the land's recovery
                // (0x20D50 animated, before the redraw below).
                if (CurrentScript == Explore.OverlandRecovery.Block
                    && ReadMem(Explore.OverlandRecovery.YarashCell) == Explore.OverlandRecovery.YarashBeaten
                    && ReadMem(Explore.OverlandRecovery.RiverCell) == 0)
                {
                    if (OverlandRecovery is { } tables)
                        Host.OverlandRecovery(tables, true, Host.Random);
                    else
                        Diag("the land's recovery (0x20D50) has no tables in the module (rules/overland.json \"recovery\"): not run, RandSeed not drawn");
                }
            }
            Memory.InterfaceState = (byte)(Memory.ViewMode == 1 ? 4 : 3); // DS:49F3 (0x3F3B–0x3F99)
            // The redraw 0x2DCF4 runs (0x3FD2–0x3FF5) when the view mode stayed 1, or when the old mode was outdoors or
            // the new one is 1 and vector 4 loaded files (DS:4431); it re-reads the event byte only in the 3D view
            // (DS:49FA = 1 or $49E6 ≠ 0, 0x2DCFA–0x2DD27).
            byte before = Memory.PreviousViewMode, now = Memory.ViewMode;
            bool redraw = (before == 1 && now == 1) || ((before > 1 || now == 1) && Memory.FilesLoadedSinceSwitch);
            if (redraw && (now == 1 || ReadMem(Profile.Cells.ViewFlag) != 0) && ScriptSwitchEventByte?.Invoke(true) is { } ev2)
                Memory.Position.EventByte = ev2;
            if (redraw)
            {
                Explore.Overland.Redrawn(Memory); // on the overland the redraw draws the marker (DS:6DDC + 1)
                ScriptSwitchRedrawn?.Invoke();
            }
            ScriptChanged = false;
            last = RunVector(0, maxStepsPerRun);
            if (last.Reason is not (EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.ExternalStop))
                return last;
            if (ScriptChanged)
                continue;
            last = RunVector(1, maxStepsPerRun);
            if (Memory.Party is { } party)
                party.SetCurrent(saved);
            if (last.Reason is not (EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.ExternalStop))
                return last;
        }
        return last;
    }

    /// <summary>
    /// PROGRAM 9 (0x3BA7–0x3BB8): PC saved, the camp routine 0x3B19 inside the running script: vector 2 through the run
    /// loop 0x3EB7 (a nested run; a NEWECL there is not followed, its flag stays set), the camp menu
    /// (<see cref="IEclHost.ProgramCamp"/>), vector 3 when a rest was interrupted, the view redraw (drawing); PC restored,
    /// and the caller then ends the run (EXIT, 0x3BBC). s52: Core had run the camp menu alone, so an interrupted rest
    /// never ran vector 3 (ECL3 block 0 at $A1AD, ECL7 block 17 at $A5EF).
    /// </summary>
    private void ProgramCamp()
    {
        ushort pc = Pc;
        int vector = CurrentVector;
        var step = _step; // the nested runs trace their own steps; PROGRAM's host call stays on this one
        RunVector(2);
        StopFlag = false; // 0x3EF0: the run loop clears the stop flag on its way out
        if (Host.ProgramCamp())
        {
            RunVector(3);
            StopFlag = false;
        }
        Pc = pc;
        CurrentVector = vector;
        _step = step;
    }

    /// <summary>Loads the script a NEWECL named when no script source was attached at the time.</summary>
    private void LoadPending()
    {
        if (PendingScript is { } next)
        {
            PendingScript = null;
            if (_pendingNotLoaded)
            {
                _pendingNotLoaded = false;
                LoadScript(next);
            }
        }
    }

    /// <summary>Executes one instruction. Returns a result when the step ended the run abnormally, else null.</summary>
    public EclRunResult? Step()
    {
        var step = new EclTraceStep
        {
            Seq = _seq++,
            Script = CurrentScript,
            Disk = CurrentDisk,
            Vector = CurrentVector,
            Pc = Pc,
        };
        Array.Copy(Flags, step.FlagsIn, 6);
        _step = step;
        Memory.BeginInstruction();
        _loaded.Clear();
        _textOperands = 0;
        EclRunResult? result = null;
        try
        {
            var op = FetchByte(Pc, "opcode");
            PreviousOpcode = Opcode;
            Opcode = op;
            _previousHandler = _lastHandler;
            _lastHandler = op;
            step.Op = op;
            result = Execute(op);
        }
        catch (EclVmFault f)
        {
            step.Diagnostics.Add("fault: " + f.Message);
            DiagnosticCount++;
            StopFlag = true;
            result = new EclRunResult(EclStopReason.Fault, 0, f.Message);
        }
        catch (EclAwaitingInput w)
        {
            result = new EclRunResult(EclStopReason.AwaitingInput, 0, w.Message);
        }
        Memory.BeginInstruction(); // a host's own stores after it are not made from what it read
        step.Operands.AddRange(_loaded);
        Array.Copy(Flags, step.Flags, 6);
        step.StackDepth = _gosub.Count;
        step.NextPc = Pc;
        if (result is not null)
            step.End = result.Reason.ToString();
        else if (StopFlag)
            step.End = _newEclThisRun ? nameof(EclStopReason.NewScript) : nameof(EclStopReason.Exit);
        _step = null;
        Trace?.Step(step);
        return result;
    }

    /// <summary>True for PoR's handler set; false for SotSB, whose differing handlers branch on it.</summary>
    private bool PorHandlers => Profile.Handlers == EclHandlerSet.Por13;
    /// <summary>True for Curse's handler set (docs/re/cotab-ecl.md), which branches off PoR's and SotSB's where it differs.</summary>
    private bool CotabHandlers => Profile.Handlers == EclHandlerSet.Cotab;
    /// <summary>True for SotSB's handler set (docs/re/survey-sotsb.md section 10, docs/re/sotsb-party.md).</summary>
    private bool SotsbHandlers => Profile.Handlers == EclHandlerSet.Sotsb;
    /// <summary>True for CoK's handler set (docs/re/cok-ecl.md): headless only; its record handlers are read (cok-ecl.md section 7, s217) but not ported yet (G6).</summary>
    private bool CokHandlers => Profile.Handlers == EclHandlerSet.Cok;

    /// <summary>
    /// The party opcodes run on the attached party for PoR, Curse (read for the 422-byte record, docs/re/cotab-ecl.md
    /// section 5), SotSB (read for the 439-byte record, docs/re/sotsb-party.md; each opcode has its SotSB branch) and CoK
    /// (the 409-byte record, docs/re/cok-ecl.md section 7: <see cref="CokEclRules"/>, EclVm.Cok.cs); without
    /// a party they go to the host, with a diagnostic.
    /// </summary>
    private bool PartyRulesFor(string opcode)
    {
        if (Memory.Party is null)
        {
            Diag($"{opcode} with no party attached: host call");
            return false;
        }
        if (!PorHandlers && !CotabHandlers && !SotsbHandlers && !CokHandlers)
        {
            Diag($"{opcode}: the {Profile.Name} profile has no handlers ported for its {Profile.RecordSize}-byte record; host call");
            return false;
        }
        return true;
    }

    private EclRunResult? Execute(byte op)
    {
        var info = Profile.Opcodes.Get(op);
        if (info is null)
        {
            // ecl-format.md "Instructions and control flow" (DOSBox-X): 0x1F and >= 0x3E have no dispatcher case; the
            // PC is not advanced, so the original hangs. EclVmPolicy.UnhandledOpcode picks how the VM reports it.
            Diag($"opcode {op:X2} has no handler (the original hangs here)");
            if (Policy.UnhandledOpcode == UnhandledOpcodeMode.Hang)
                return null; // PC stays: the next step executes the same byte (until the budget runs out)
            return new EclRunResult(EclStopReason.UnhandledOpcode, 0, $"opcode {op:X2} at {Pc:X4}");
        }

        if (info.Variadic == EclVariadic.None)
            LoadOperands(1, info.FixedCount);
        if (PodHandlers)
            return ExecutePod(op, info); // EclVm.Pod.cs
        if (DkkHandlers)
            return ExecuteDkk(op, info); // EclVm.Dkk.cs

        switch (op)
        {
            // ---- Control flow (P) --------------------------------------------------------------------------------
            case EclOpcodes.Exit:
                DoExit();
                return null;
            case EclOpcodes.Goto:
                Pc = TargetWord(1);
                return null;
            case EclOpcodes.Gosub:
            {
                var target = TargetWord(1);
                _gosub.Push(Pc);
                Pc = target;
                return null;
            }
            case EclOpcodes.Return:
                // P: steps past the opcode (done by the loader). Empty stack: PoR falls through; SotSB (OVR 0x170A)
                // calls the EXIT handler (EclReturnOnEmptyStack.Exits).
                if (_gosub.Count > 0)
                    Pc = _gosub.Pop();
                else if (Profile.ReturnOnEmptyStack == EclReturnOnEmptyStack.Exits)
                    DoExit();
                return null;
            case EclOpcodes.Compare:
                DoCompare();
                return null;
            case >= EclOpcodes.IfEq and <= EclOpcodes.IfGe:
            {
                bool taken = Flags[op - EclOpcodes.IfEq];
                _step!.IfTaken = taken;
                if (!taken)
                    SkipNextInstruction();
                return null;
            }
            case EclOpcodes.OnGoto:
            case EclOpcodes.OnGosub:
            {
                // P (0x263E): selector and count are the low bytes of their values, fetched before the targets are
                // loaded into slots 1..count.
                int sel = 0;
                int count = LoadVariadic(info, () => sel = Value(1) & 0xFF);
                if (sel < count)
                {
                    var target = TargetWord(1 + sel);
                    if (op == EclOpcodes.OnGosub)
                        _gosub.Push(Pc);
                    Pc = target;
                }
                return null;
            }
            case EclOpcodes.NewEcl:
            {
                // P (0x1917): $49F2 = current script id, load ECL<disk>.DAX block v and run the script init at once;
                // the run stops and the caller runs the new script's vectors 4, 0, 1. SotSB (OVR 0x1837): the old id
                // (the byte DS:A4C2) goes to $4BF2 before the operand's value is fetched, and the id is its low byte.
                // Its loader (OVR 0x939F) retries until the block is there and always returns 1, so the failure branch
                // (OVR 0x1890) is never taken; a missing block is a VM fault here.
                int script;
                if (PorHandlers)
                {
                    script = Value(1);
                    Memory.Write(Profile.Cells.OldScriptId, (ushort)CurrentScript);
                }
                else
                {
                    Memory.Write(Profile.Cells.OldScriptId, (byte)CurrentScript);
                    script = Value(1) & 0xFF;
                }
                if (!CotabHandlers && !CokHandlers) // Curse's DS:47FB (and CoK's, Curse-same) is cleared by the area loop's start only (tpov_003c:3785)
                    Memory.FilesLoadedSinceSwitch = false; // DS:4431 := 0 (0x19AA)
                HostCall("ScriptChanging", [Num(script)], null, () => Host.ScriptChanging((ushort)script));
                if (Scripts is null)
                {
                    Diag($"no script source: script {script} not loaded until FollowScriptChanges");
                    _pendingNotLoaded = true;
                }
                else
                {
                    LoadScript(script);
                    _pendingNotLoaded = false;
                }
                PendingScript = script;
                StopFlag = true;
                ScriptChanged = true;
                _newEclThisRun = true;
                return null;
            }
            case EclOpcodes.Save:
                // P (0xFD8): a = v; a source of type >= 0x80 (0x80, 0x81, and any other high type) stores string
                // slot 1 at a (SAVE-text rules, EclMemory.WriteText).
                if (_slotType[1] >= 0x80)
                    Memory.WriteText(DestWord(2), _strings[1]);
                else
                    Memory.Write(DestWord(2), Value16(1));
                return null;

            // ---- Arithmetic, logic, tables (P) --------------------------------------------------------------------
            case EclOpcodes.Add:
                Memory.Write(DestWord(3), (ushort)(Value(1) + Value(2))); // 16-bit wrap
                return null;
            case EclOpcodes.Sub:
            {
                int v1 = Value(1), v2 = Value(2);
                Memory.Write(DestWord(3), (ushort)(v2 - v1)); // P: second minus first, 16-bit wrap
                return null;
            }
            case EclOpcodes.Mul:
                Memory.Write(DestWord(3), (ushort)(Value(1) * Value(2))); // low 16 bits
                return null;
            case EclOpcodes.Div:
            {
                int v1 = Value(1), v2 = Value(2);
                var dst = DestWord(3);
                if (v2 == 0)
                {
                    // P: an 8086 div by zero (CPU interrupt 0). The only INT 0 vector set in START.EXE / GAME.OVR is
                    // the Turbo Pascal start-up's (START 0xACD8, the System unit's handler): the game ends with
                    // "Runtime error 200" (as Curse's divide, cotab-after-combat.md). The VM stops the run as a fault.
                    throw new EclVmFault("DIV by zero: the original ends with run-time error 200 (Turbo Pascal's INT 0 handler)");
                }
                // Curse (OVR 0xAA3): the remainder goes straight into $7F3F (area offset 0x67E) before the quotient.
                if (Profile.AreaLoop.DivRemainderCell is { } remainder)
                    Memory.StoreRaw(remainder, (ushort)(v1 % v2));
                Memory.Write(dst, (ushort)(v1 / v2)); // unsigned quotient
                return null;
            }
            case EclOpcodes.And:
            case EclOpcodes.Or:
            {
                // P (0x1B35): result = low byte of v1 AND/OR v2; flags from the flag setter on (0, result).
                int v1 = Value(1), v2 = Value(2);
                int r = (op == EclOpcodes.And ? v1 & v2 : v1 | v2) & 0xFF;
                SetFlags(0.CompareTo(r));
                Memory.Write(DestWord(3), (ushort)r);
                return null;
            }
            case EclOpcodes.CmpAnd:
            {
                // P (0x1833): all six flags cleared, then "=" if both pairs are equal (16-bit), else "≠".
                int a1 = Value(1), b1 = Value(2), a2 = Value(3), b2 = Value(4);
                Array.Clear(Flags);
                if (a1 == b1 && a2 == b2)
                    Flags[FlagEq] = true;
                else
                    Flags[FlagNe] = true;
                return null;
            }
            case EclOpcodes.GetTable:
            {
                // P (0x1BA4): value at (a1 + low byte of v2), 16-bit add.
                var table = DestWord(1);
                int index = Value(2) & 0xFF;
                var dst = DestWord(3);
                Memory.Write(dst, ReadMem((ushort)(table + index)));
                return null;
            }
            case EclOpcodes.SaveTable:
            {
                // P (0x1C02): store v1 at (a2 + v3), full 16-bit index.
                int v = Value(1);
                var table = DestWord(2);
                int index = Value(3);
                Memory.Write((ushort)(table + index), (ushort)v);
                return null;
            }
            case EclOpcodes.Random:
            {
                // P (0xF7A): n = low byte of v, plus 1 unless 255; result = Random(n), stored as a byte.
                int n = Value(1) & 0xFF;
                if (n < 255)
                    n++;
                var dst = DestWord(2);
                ushort r = 0;
                HostCall("Random", [Num(n)], () => Num(r), () => r = Host.Random((ushort)n));
                if (r >= n)
                    Diag($"host returned {r} for Random({n}) (range 0..{n - 1})");
                Memory.Write(dst, (byte)r);
                return null;
            }

            // ---- Party (P) -----------------------------------------------------------------------------------------
            case EclOpcodes.PartyStr:
            {
                var dst = DestWord(1);
                ushort r = 0;
                if (PartyRulesFor("PARTYSTR"))
                    r = CotabHandlers ? CotabPartyStrength(Memory.Party!, EclMemory.CotabSecondClassActive)
                        : SotsbHandlers ? CotabPartyStrength(Memory.Party!, EclMemory.SotsbSecondClassActive)
                        : CokHandlers ? CotabPartyStrength(Memory.Party!, EclMemory.CokSecondClassActive) // tpov_003e:136c
                        : PartyStrength(Memory.Party!);
                else
                    HostCall("PartyStrength", [], () => Num(r), () => r = Host.PartyStrength());
                Memory.Write(dst, r);
                return null;
            }
            case EclOpcodes.PSurprise:
            {
                // P: a1 = 1 if a party member's class (record 0x2F) is ranger (4) or cleric/ranger (10), else 0; a2 = 0.
                // Curse (tpov_003c:167e, OVR 0x1F87): the same at its class byte 0x75; SotSB (tpov_0050:18fc, OVR
                // 0x2507) at 0x6C.
                ushort ranger = 0;
                if (PartyRulesFor("PSURPRISE"))
                    ranger = (ushort)(Memory.Party!.Members.Any(m => m[CreatureField.Class] is 4 or 10) ? 1 : 0);
                else
                    Diag("PSURPRISE with no party attached: no ranger"); // no-party fallback, not met in play
                Memory.Write(DestWord(1), ranger);
                Memory.Write(DestWord(2), 0);
                return null;
            }
            case EclOpcodes.Surprise:
            {
                // P (0x240F): X = b4 + 2 − b1, Y = b2 + 2 − b3 (signed bytes), r1, r2 = 1d6; 2 if r2 ≤ Y, else 1 if
                // r1 ≤ X, else 0, written to $6DCB. Which side each value describes is Lee's reading (a name only).
                var b = Values(1, 4).Select(x => x & 0xFF).ToArray();
                int x = (sbyte)(byte)(b[3] + 2 - b[0]);
                int y = (sbyte)(byte)(b[1] + 2 - b[2]);
                int r1 = DieRoll(6), r2 = DieRoll(6);
                int result = r2 <= y ? 2 : r1 <= x ? 1 : 0;
                // SotSB (OVR 0x25A3): same rule and dice (OVR 0x36FAE), but the result goes through the writer to the
                // constant $02CB, which no region or special write case takes: it is lost.
                Memory.Write(Profile.Cells.SurpriseResult, (ushort)result);
                return null;
            }
            case EclOpcodes.FindItem when GtsfHandlers:
                DoFindItemGtsf(); // tpov_0040:29bd (EclVm.Gtsf.cs)
                return null;
            case EclOpcodes.FindItem:
            {
                // P (0x33B0): all flags cleared and "≠" set; "=" (and "≠" cleared) if any party member carries an
                // item whose byte 0x2E equals the low byte of v (byte 0x2E is the item type: the ITEMS index and SotSB's name routine tpov_0151:0438). SotSB's
                // handler (OVR 0x38B8) is the same: item list at record 0x161, next item +0x2A, byte +0x2E.
                int item = Value(1) & 0xFF;
                bool found = false;
                if (Memory.Party is { } party)
                    found = party.Members.Any(m => m.Items.Any(it => it.Length > 0x2E && it[0x2E] == item));
                else
                {
                    Diag("FINDITEM with no party attached: host answer used");
                    HostCall("FindItem", [Num(item)], () => found ? "1" : "0", () => found = Host.FindItem((ushort)item));
                }
                Array.Clear(Flags);
                Flags[found ? FlagEq : FlagNe] = true;
                return null;
            }

            // ---- Menus (shape P; VMENU's result is the highlighted entry's position, s44; HMENU's the picked word's, s173) ----
            case EclOpcodes.VMenu:
            {
                // P (0x1C4E): the destination and the prompt (string slot 1) are taken before the tail load; the
                // choices then fill operand and string slots 1..count.
                ushort dst = 0;
                string prompt = "";
                int count = LoadVariadic(info, () => { dst = DestWord(1); prompt = _strings[1]; });
                var choices = Enumerable.Range(1, count).Select(Text).ToList();
                ushort r = 0;
                Memory.TextWindowCleared = false; // DS:84E4 := 0 (PoR tpov_001f:0f0f, Curse tpov_003c:0ef0)
                HostCall("VerticalMenu", [prompt, .. choices], () => Num(r), () => r = Host.VerticalMenu(prompt, choices));
                Memory.Write(dst, r);
                return null;
            }
            case EclOpcodes.HMenu:
            {
                // P (0x1E17): destination taken before the tail load; the choices fill slots 1..count.
                ushort dst = 0;
                int count = LoadVariadic(info, () => dst = DestWord(1));
                var choices = Enumerable.Range(1, count).Select(Text).ToList();
                ushort r = 0;
                HostCall("HorizontalMenu", [.. choices], () => Num(r), () => r = Host.HorizontalMenu(choices));
                Memory.Write(dst, r);
                return null;
            }
            case EclOpcodes.InputNum:
            {
                // P (0x1697): the length operand is loaded but never fetched; low 16 bits of the number stored.
                var dst = DestWord(2);
                int r = 0;
                HostCall("InputNumber", [], () => Num(r), () => r = Host.InputNumber());
                Memory.Write(dst, (ushort)r);
                return null;
            }
            case EclOpcodes.InputStr:
            {
                // P (0x16DA): length operand never fetched; 0x20–0x7A, at most 40, upper-cased, empty = one space.
                var dst = DestWord(2);
                string r = "";
                HostCall("InputString", [], () => r, () => r = Host.InputString());
                Memory.WriteText(dst, NormaliseInput(r));
                return null;
            }

            // ---- Host-delegated (effects program-checked: ecl-format.md opcode table, From P) ------------------------
            case EclOpcodes.Print:
            case EclOpcodes.PrintClr:
            {
                // Op 11/12: P (layout: view3d.md "Text window"). P (0x174F): an operand of type < 0x80 is fetched as a number,
                // converted with Str (START.EXE 0x1C13: unsigned 16-bit, decimal, no padding) into string slot 1,
                // and printed from there (DOSBox: PRINTCLR 12345 then PRINT 5 shows "123455").
                string text;
                if (_slotType[1] < 0x80)
                    _strings[1] = text = Value16(1).ToString(CultureInfo.InvariantCulture);
                else
                    text = _strings[1];
                bool clear = op == EclOpcodes.PrintClr;
                // DS:4A00 = 1 (0x1763) for the text, 0 after it (0x17DC): PRINT always types and leaves typing off.
                Memory.TypesText = true;
                Memory.TextWindowCleared = false; // DS:84E4 := 0 (PoR tpov_001f:0a18, Curse tpov_003c:0a2b)
                HostCall(clear ? "PrintClear" : "Print", [text], null, () => Host.Print(text, clear));
                Memory.TypesText = false;
                return null;
            }
            case EclOpcodes.PrintRet:
                HostCall("PrintReturn", [], null, Host.PrintReturn); // op 33: P, ecl-format.md
                return null;
            case EclOpcodes.ClearBox:
                HostCall("ClearBox", [], null, Host.ClearBox); // op 3D: P, ecl-format.md
                if (CotabHandlers)
                    Memory.EntryLayoutDue = false; // tpov_003c:2d73, DS:8B88 := 0 (DS:8B7A := 1 has no reader)
                return null;
            case EclOpcodes.Delay:
                HostCall("Delay", [], null, Host.Delay); // P: game speed × 225 ms (host)
                return null;
            case EclOpcodes.Who:
            {
                // P (0x3879): the pick menu writes the chosen record into DS:5D92 (DS:4430 not set: survives EXIT).
                var prompt = Text(1);
                int? pick = null;
                HostCall("PickCharacter", [prompt], () => pick?.ToString(CultureInfo.InvariantCulture) ?? "none",
                    () => pick = Host.PickCharacter(prompt));
                if (pick is { } k && Memory.Party is { } party)
                {
                    if (k == IEclHost.NoCharacter)
                    {
                        // Escape, then Select: DS:5D92 = nil (START 0x3976–0x3993).
                        party.CurrentIndex = -1;
                        Diag("WHO: Escape left no current character (DS:5D92 = nil)");
                    }
                    else if (k >= 0 && k < party.Members.Count)
                        party.CurrentIndex = k;
                    else
                        Diag($"WHO: host picked {k}, not a party-list member");
                }
                return null;
            }
            case EclOpcodes.Parley:
            {
                // Op 2C: P (ecl-format.md "Encounters")
                var v = Values(1, 5);
                var dst = DestWord(6);
                ushort r = 0;
                HostCall("Parley", v.Select(Num).ToArray(), () => Num(r), () => r = Host.Parley(v[0], v[1], v[2], v[3], v[4]));
                Memory.Write(dst, r);
                return null;
            }
            case EclOpcodes.EncMenu:
            {
                // Op 29: P (ecl-format.md "Encounters").
                var menu = new EclEncounterMenu(Value16(1), Value16(2), Value16(3), DestWord(4), Values(5, 5),
                    [Text(10), Text(11), Text(12)], Value16(13), Value16(14));
                ushort? r = null;
                Memory.TextWindowCleared = false; // DS:84E4 := 0 (PoR tpov_001f:1f04, Curse tpov_003c:20c9)
                HostCall("EncounterMenu",
                    [Num(menu.Monster), Num(menu.Distance), Num(menu.Picture), JsonlTraceWriter.Hex(menu.DestinationAddress),
                     .. menu.Reactions.Select(Num), .. menu.DistanceTexts, Num(menu.Move1), Num(menu.Move2)],
                    () => r is { } x ? Num(x) : "none", () => r = Host.EncounterMenu(menu));
                if (r is { } result) // P (0x2C3E): a reaction value of 5 or more writes nothing
                    Memory.Write(menu.DestinationAddress, result);
                return null;
            }
            case EclOpcodes.LoadChar:
            {
                // P (0x1026): select list member v AND 0x7F; bit 0x80 with DS:84D2/84D3 removes it (EclPartyRules).
                // CoK (tpov_003e:02e9) is Curse's with the next pointer at +0x17F (cok-ecl.md section 4.1); its removal arm
                // tests DS:883A / 883B, which nothing sets (cok-view.md), so it is unreachable as in SotSB.
                var v = Value16(1);
                if (Memory.Party is not null)
                {
                    var removed = PartyRules.LoadCharacter(v & 0xFF);
                    if (removed is not null)
                        _step?.HostCalls.Add(new EclTraceHostCall("RemoveFromParty", [removed.Name], null));
                }
                else
                {
                    Diag("LOADCHAR with no party attached: host call only");
                    HostCall("LoadCharacter", [Num(v)], null, () => Host.LoadCharacter(v));
                }
                return null;
            }
            case EclOpcodes.LoadMon:
            {
                var v = Values(1, 3); // op 0B: P, ecl-format.md
                HostCall("LoadMonster", v.Select(Num).ToArray(), null, () => Host.LoadMonster(v[0], v[1], v[2]));
                return null;
            }
            case EclOpcodes.SetupMon:
            {
                var v = Values(1, 3); // op 0C: P, ecl-format.md
                HostCall("SetupMonster", v.Select(Num).ToArray(), null, () => Host.SetupMonster(v[0], v[1], v[2]));
                return null;
            }
            case EclOpcodes.Approach:
                HostCall("Approach", [], null, Host.Approach); // op 0D: P, ecl-format.md
                return null;
            case EclOpcodes.ClrMon:
                HostCall("ClearMonsters", [], null, Host.ClearMonsters); // op 1C: P, ecl-format.md
                return null;
            case EclOpcodes.ChkParty:
            {
                // P (0x217B): the selector is the raw field for a type-1 operand, else its value; e = low byte of v2.
                // Curse (OVR 0x1D5D): the same operands; its selectors in EclPartyRules.CheckParty.
                ushort field = _slotType[1] == 1 ? RawWord(1) : Value16(1);
                ushort effect = (ushort)(Value(2) & 0xFF);
                var dsts = new[] { DestWord(3), DestWord(4), DestWord(5), DestWord(6) };
                EclPartyCheck r = default;
                if (SotsbHandlers && PartyRulesFor("CHKPARTY"))
                {
                    // SotSB (tpov_0050:1521, OVR 0x212C): selector − 0x7C00; EclPartyRules.SotsbCheckParty.
                    if (PartyRules.SotsbCheckParty(field, effect, out bool averageResidue) is not { } c)
                        return null;
                    Memory.Write(dsts[0], c.Min);
                    Memory.Write(dsts[1], c.Max);
                    if (averageResidue)
                        Diag($"(b) CHKPARTY ${field:X4}: the program writes stack residue to ${dsts[2]:X4}; left as it is");
                    else
                        Memory.Write(dsts[2], c.Average);
                    Memory.Write(dsts[3], c.Any);
                    return null;
                }
                if (PartyRulesFor("CHKPARTY"))
                {
                    if ((CokHandlers ? CokCheckParty(field, effect) : PartyRules.CheckParty(field, effect)) is not { } c)
                        return null; // other selectors write nothing
                    r = c;
                }
                else
                {
                    HostCall("CheckParty", [Num(field), Num(effect)], () => $"{r.Min},{r.Max},{r.Average},{r.Any}",
                        () => r = Host.CheckParty(field, effect));
                }
                Memory.Write(dsts[0], r.Min);
                Memory.Write(dsts[1], r.Max);
                Memory.Write(dsts[2], r.Average);
                Memory.Write(dsts[3], r.Any);
                return null;
            }
            case EclOpcodes.Combat:
                HostCall("Combat", [], null, Host.Combat); // op 24: P (entry), ecl-format.md
                return null;
            case EclOpcodes.Treasure:
            {
                var v = Values(1, 8); // op 27: P (partly), ecl-format.md
                HostCall("Treasure", v.Select(Num).ToArray(), null, () => Host.Treasure(v));
                return null;
            }
            case EclOpcodes.Rob:
            {
                // P (0x2AF7): v1 who, v2 the money percentage and the item chance (operand 2 fetched twice); v3 unused.
                // Curse (OVR 0x287F) and SotSB (tpov_0050:23d1, OVR 0x2FDC): v3 is the item chance (fetched after v2).
                bool three = CotabHandlers || SotsbHandlers || CokHandlers; // CoK: Curse's handler, record offsets moved
                var v = three ? Values(1, 3) : Values(1, 2);
                ushort chance = three ? v[2] : v[1];
                if (PartyRulesFor("ROB"))
                {
                    if (CokHandlers)
                        CokRules.Rob(v[0] & 0xFF, v[1] & 0xFF, chance & 0xFF); // tpov_003e:229e: money +0xEB, readied items unreadied
                    else
                        PartyRules.Rob(v[0] & 0xFF, v[1] & 0xFF, chance & 0xFF);
                }
                else
                    HostCall("Rob", [Num(v[0]), Num(v[1]), Num(chance)], null, () => Host.Rob(v[0], v[1], chance));
                return null;
            }
            case EclOpcodes.Damage:
            {
                // P (0x34BB): flags, dice count, sides, bonus, to-hit / save type (low bytes); EclPartyRules.Damage.
                // An operand from an HP read above 255 saturates at 255 instead of wrapping, the bonus stays whole (wide
                // HP: CoK 9010 "DAMAGE by HP", 8E12 HP + 1 via $7F79; docs/re/wide-hp.md section 7).
                var v = Values(1, 5, out var b, whole: 3);
                if (PartyRulesFor("DAMAGE"))
                {
                    bool killed = SotsbHandlers
                        ? PartyRules.SotsbDamage(b[0], b[1], b[2], b[3], b[4])
                        : CokHandlers ? CokRules.Damage(b[0], b[1], b[2], b[3], b[4])
                        : PartyRules.Damage(b[0], b[1], b[2], b[3], b[4]);
                    if (CokHandlers)
                        LeaveArea = killed; // CoK tpov_003e:2c80: DS:4B57 = 1 when no list member has +0x189 set
                    else if (SotsbHandlers)
                        LeaveArea = killed; // SotSB tpov_0050:2d82: DS:67F5 = 1 when no list member has 0x1A7 set, else 0
                    else if (CotabHandlers)
                        LeaveArea = killed; // Curse OVR 0x3505: DS:4FE0 = 1 when no list member is in play (0x196), else 0
                    else if (killed)
                        ExternalStop = true; // DS:49FF: no list member left in play
                    HostCall("DamageEnd", [killed ? "killed" : "alive"], null, () => Host.DamageEnd(killed));
                }
                else
                    HostCall("Damage", v.Select(Num).ToArray(), null, () => Host.Damage(v[0], v[1], v[2], v[3], v[4]));
                return null;
            }
            case EclOpcodes.SpriteOff:
                HostCall("SpriteOff", [], null, Host.SpriteOff); // op 31: P, ecl-format.md
                return null;
            case EclOpcodes.AddNpc:
                DoAddNpc();
                return null;
            case EclOpcodes.Spell:
            {
                // P (0x3949): both destinations keep only the low byte of their raw field ($00xx: outside every VM
                // area), so v1.3's use writes nothing; the search covers the first member only (residue byte, policy).
                int spell = Value(1) & 0xFF;
                ushort d1 = (ushort)(RawWord(2) & 0xFF), d2 = (ushort)(RawWord(3) & 0xFF);
                (ushort, ushort)? r = null;
                if (CotabHandlers || SotsbHandlers || CokHandlers)
                {
                    // CoK: SotSB's shape (cok-ecl.md). Curse (tpov_003c:2e33, OVR 0x373C) and SotSB (tpov_0050:32ba, OVR 0x3EC5): real destinations
                    // (tpov_004c:06d7 / tpov_007d:06b4), the whole list searched.
                    d1 = DestWord(2);
                    d2 = DestWord(3);
                }
                if (PartyRulesFor("SPELL"))
                {
                    var (index, count) = GtsfHandlers ? PartyRules.GtsfSpell(spell) // tpov_0040:3038
                        : CotabHandlers ? PartyRules.CotabSpell(spell)
                        : CokHandlers ? CokRules.Spell(spell) // tpov_003e:318b: slots +0x1E..+0x57
                        : SotsbHandlers ? PartyRules.SotsbSpell(spell)
                        : PartyRules.Spell(spell, Policy.SpellFoundResidue);
                    r = (index, count);
                }
                else
                    HostCall("Spell", [Num(spell)], () => r is { } x ? $"{x.Item1},{x.Item2}" : "none", () => r = Host.Spell((ushort)spell));
                if (r is { } res)
                {
                    Memory.Write(d1, res.Item1);
                    Memory.Write(d2, res.Item2);
                }
                return null;
            }
            case EclOpcodes.Picture:
            {
                var v = Value16(1); // op 0E: P (shape), ecl-format.md
                HostCall("Picture", [Num(v)], null, () => Host.Picture(v));
                return null;
            }
            case EclOpcodes.LoadFiles:
                Memory.FilesLoadedSinceSwitch = true; // DS:4431 := 1 (0x19C8; SotSB OVR 0x18B8: DS:59B7)
                if (PorHandlers)
                {
                    DoLoadFiles();
                    EntryPairStep(files: true);
                }
                else if (CotabHandlers)
                {
                    Memory.FilesLoadedInLoop = true; // DS:47FD := 1 (tpov_003c:0c7f)
                    DoLoadFilesCotab();
                    LoadPairEndCotab();
                }
                else
                    DoLoadFilesSotsb(); // CoK tpov_003e:0cf4: the same body (no outdoor call)
                return null;
            case EclOpcodes.LoadPieces:
                Memory.FilesLoadedSinceSwitch = true;
                if (PorHandlers)
                {
                    DoLoadPieces();
                    EntryPairStep(files: false);
                }
                else if (CotabHandlers)
                {
                    Memory.PiecesLoadedInLoop = true; // DS:47FC := 1 (tpov_003c:0ce2)
                    DoLoadPiecesCotab();
                    LoadPairEndCotab();
                }
                else if (CokHandlers)
                    DoLoadPiecesCok();
                else
                    DoLoadPiecesSotsb();
                return null;
            case EclOpcodes.Clock when !PorHandlers:
            {
                // SotSB (OVR 0x3D37): two plain fetches, low bytes, to the clock routine OVR 0x2BA0D (amount, unit).
                byte amount = (byte)Value(1), unit = (byte)Value(2);
                HostCall("AdvanceClock", [Num(amount), Num(unit)], null, () => Host.AdvanceClock(amount, unit));
                return null;
            }
            case EclOpcodes.Clock:
            {
                // P (0x3807): loads its operand, then fetches the amount with an uninitialised local as the operand
                // index: the high byte of the stack word the previous handler left there. After GOSUB (the only v1.3
                // case, ECL7 block 17 $9D37) that byte is 0. Operand index 0 aliases the bytes in front of the
                // operand arrays: type = DS:7005 (never written: 0), low byte = DS:7085 = high byte of operand slot
                // 64. So the amount is slot 64's high byte, 0 unless an instruction loaded 64 operands. DOSBox
                // (2026-11-17): +0 minutes, then +5 after an ON GOTO whose 64th target had high byte 5.
                if (_previousHandler != EclOpcodes.Gosub)
                    Diag($"(b) CLOCK after opcode {_previousHandler:X2}, not GOSUB: the operand index is other stack residue; index 0 assumed");
                ushort v = _slotHi[64];
                HostCall("Clock", [Num(v)], null, () => Host.Clock(v));
                return null;
            }
            case EclOpcodes.Call:
            {
                var routine = DestWord(1); // raw address picks the routine (P ids); each id's effect is the host's, read per id
                if (GtsfHandlers && CallGtsf(routine))
                    return null;
                HostCall("Call", [JsonlTraceWriter.Hex(routine)], null, () => Host.Call(routine));
                return null;
            }
            case EclOpcodes.Program:
            {
                RestoreSelected(); // 0x3B5C (SotSB OVR 0x41B2), before the operand is loaded
                // ids P; each id's effect is the host's, read per id. SotSB (OVR 0x41DB) compares the low byte.
                var v = PorHandlers ? Value16(1) : (ushort)(Value(1) & 0xFF);
                // Curse's 9 (OVR 0x3A07 -> tpov_003c:3094) is PoR's camp routine: vector 2, camp menu, vector 3 when a
                // rest was interrupted. Curse's 3 sets DS:4FE0, which ends the area loop (OVR 0x4061), then EXIT.
                // CoK's 9 (OVR 0x3E20): vector 2, the camp, vector 3 when it returns a flag (cok-ecl.md).
                if ((PorHandlers || CotabHandlers || CokHandlers) && v == 9)
                    HostCall("Program", [Num(v)], null, ProgramCamp);
                else if (GtsfHandlers && ProgramGtsf((byte)v))
                    return null;
                else
                    HostCall("Program", [Num(v)], null, () => Host.Program(v));
                if (Profile.AreaLoop.LeaveAreaProgramId == v)
                    LeaveArea = true; // DS:4FE0 := 1
                if (CotabHandlers && !GtsfHandlers && v == 8) // Gateway's 8 (tpov_0040:349f) is the ending's pages alone: the script goes on
                {
                    if (!Memory.EndGameTrainFree) // a host that ran the hall and the save question has done them already
                        Game.CotabEndGame.Finish(Memory); // tpov_003c:30fe after 111c: DS:8B89, $4CFD, $7EA8, HP to max, status
                    GameEnded = true; // START 0x6700: the program halts
                    return null;
                }
                if (Profile.ProgramIdsThatExit.Contains(v) && (Profile.ProgramExitGuardCell is not { } guard || Memory.Read(guard) == Profile.ProgramExitGuardValue))
                    DoExit(); // P: camp (0x3B56), then EXIT (0x3BBC): the run ends (SotSB: only while the guard cell is 0)
                return null;
            }
            case EclOpcodes.Protect when CotabHandlers:
                // Curse (OVR 0x3B48): DS:8B62-8B63 (the encounter draw) and DS:8B7C (picture shown) cleared, then the
                // operand loaded (never read), the copy-protection check (tpov_003f:0118) and a redraw.
                Memory.ClearEncounterDraw();
                Memory.PictureShown = false;
                HostCall("CopyProtection", [], null, Host.CopyProtection);
                return null;
            case EclOpcodes.Protect:
            {
                // P (0x3BC3): glyph g = (VM read at a + i) + 1 as a byte, drawn while g > 1. DS:84E0 cleared (0x3BDA).
                var a = RawWord(1);
                Memory.ClearEncounterDraw(); // 0x3BC9: DS:84C8–84C9
                Memory.PictureShown = false;
                var glyphs = new List<byte>();
                for (int i = 0; i < 256; i++)
                {
                    byte g = (byte)(ReadMem((ushort)(a + i)) + 1);
                    if (g <= 1)
                        break;
                    glyphs.Add(g);
                }
                HostCall("DrawGlyphs", [JsonlTraceWriter.Hex(a), string.Join(" ", glyphs)], null, () => Host.DrawGlyphs(a, glyphs));
                return null;
            }

            // ---- Curse / SotSB opcodes 3E–41 (survey-sotsb.md section 10.4) -----------------------------------------------
            case EclOpcodes.Dump:
                DoDump();
                return null;
            case EclOpcodes.FindSpecial:
            {
                // OVR 0x4282: the six flags cleared, then "=" if the current character's effect list (record 0xFB,
                // next +5) holds an effect whose byte 0 is the operand's low byte (OVR 0x3AA19), else "≠".
                Array.Clear(Flags);
                byte effect = (byte)Value(1);
                bool has = false;
                if (Memory.Party?.Current is { } c)
                    has = c.HasEffect(effect);
                else
                    Diag("(b) FINDSPECIAL with no current character: the program reads through a nil pointer; \"≠\" set");
                Flags[has ? FlagEq : FlagNe] = true;
                return null;
            }
            case EclOpcodes.DestroyItems when GtsfHandlers:
                DoDestroyItemsGtsf(); // tpov_0040:361f
                return null;
            case EclOpcodes.AddEp when GtsfHandlers:
                DoAddEpGtsf(); // tpov_0040:3767
                return null;
            case EclOpcodes.DestroyItems when CokHandlers:
                DoDestroyItemsCok(); // tpov_003e:35a3
                return null;
            case EclOpcodes.DestroyItems:
                DoDestroyItems();
                return null;
            case EclOpcodes.AddEp when CokHandlers:
                DoAddEpCok(); // tpov_003e:36dc
                return null;
            case EclOpcodes.AddEp:
                DoAddEp();
                return null;
        }
        throw new InvalidOperationException($"opcode {op:X2} has a table row but no case");
    }

    /// <summary>
    /// DUMP (SotSB OVR 0x424F; no operand, PC + 1): the current character is removed from the party list (OVR 0x20E40
    /// with (0, 1), <see cref="EclPartyRules.RemoveCurrent"/>), the new current one becomes the selected one (DS:59BB,
    /// which EXIT and PROGRAM restore) and the party list is redrawn (OVR 0x38915, display).
    /// </summary>
    private void DoDump()
    {
        if (Memory.Party is not { } party)
        {
            Diag("DUMP with no party attached: nothing removed");
            return;
        }
        var removed = PartyRules.RemoveCurrent();
        if (removed is not null)
            _step?.HostCalls.Add(new EclTraceHostCall("RemoveFromParty", [removed.Name], null));
        party.Selected = party.Current;
    }

    /// <summary>
    /// DESTROY ITEMS (SotSB OVR 0x42D3): for each party member in list order, each carried item whose byte 0x2E equals
    /// the operand's low byte is removed (OVR 0x3966C) with that member made current; a readied one (byte 0x34 ≠ 0) is
    /// first unreadied by OVR 0x28D70 (SotSB <c>tpov_0100:1c0f</c>, <see cref="SotsbReady"/>, with its item handler 1a23, <see cref="SotsbItemHandler"/>). After each
    /// member, OVR 0x3A292 runs on it (SotSB <c>tpov_0050:36c8</c>: the stat recalculation <c>tpov_0151:2141</c>,
    /// <see cref="SotsbStatRecalc"/>). Then the old current character is current again.
    /// </summary>
    private void DoDestroyItems()
    {
        byte type = (byte)Value(1);
        if (Memory.Party is not { } party)
        {
            Diag("DESTROYITEMS with no party attached: nothing removed");
            return;
        }
        var saved = party.Current;
        foreach (var m in party.Members.ToList())
        {
            foreach (var item in m.Items.ToList())
            {
                if (item.Length <= 0x2E || item[0x2E] != type)
                    continue;
                if (CotabHandlers)
                {
                    // Curse (OVR 0x3C02): tpov_00ed:159c unlinks and frees the item; the current character stays.
                    m.Items.Remove(item);
                    _step?.HostCalls.Add(new EclTraceHostCall("ItemDestroyed", [m.Name, Num(type)], null));
                    continue;
                }
                party.SetCurrent(m);
                if (item.Length > 0x34 && item[0x34] != 0)
                {
                    // SotSB (tpov_0050:36c8, DS:7D38 := the member): tpov_0100:1c0f (OVR 0x28D70) unreadies it first.
                    if (SotsbHandlers && SotsbReady is { } ready)
                    {
                        var r = ready(m, item);
                        if (r.Message)
                            _step?.HostCalls.Add(new EclTraceHostCall("ReadyMessage", [m.Name, r.Refusal.ToString()], null));
                    }
                    else
                        Diag("DESTROYITEMS: a readied item is unreadied by OVR 0x28D70 first (no SotSB recalculations attached; record left as it is)");
                }
                m.Items.Remove(item);
                _step?.HostCalls.Add(new EclTraceHostCall("ItemDestroyed", [m.Name, Num(type)], null));
            }
            if (CotabHandlers)
            {
                // Curse (tpov_003c:32f9, read s145): tpov_00ed:0c20 on every member after its own items, whether or
                // not one was removed; the current character is not changed.
                if (CotabStatRecalc is { } recalc)
                    recalc(m);
                else
                    Diag("DESTROYITEMS: Curse's recalculation tpov_00ed:0c20 not wired (Curse's program needed)");
            }
            else if (SotsbHandlers)
            {
                // SotSB (tpov_0050:36c8, read s155): tpov_0151:2141 on every member after its own items.
                if (SotsbStatRecalc is { } recalc)
                    recalc(m);
                else
                    Diag("DESTROYITEMS: SotSB's recalculation tpov_0151:2141 not wired (SotSB's program needed)");
            }
        }
        if (CotabHandlers)
            return;
        if (!SotsbHandlers)
            Diag("DESTROYITEMS: no per-member routine for this handler set (opcode 0x40 is Curse's and SotSB's only)");
        party.SetCurrent(saved);
    }

    /// <summary>
    /// ADD EP (SotSB OVR 0x43FF): amount = operand 2's 16-bit value (fetched first), who = operand 1's low byte. The
    /// text cursor goes to column 1, row 17 and the message is shown (<see cref="IEclHost.ExperienceMessage"/>). who ≠
    /// 0: every party member, else the current character. For each, the share is amount div (number of record bytes
    /// 0x111–0x117 that are &gt; 0 as signed bytes), unsigned; a member with none is a divide fault (8086 div by zero).
    /// When record byte 0x1A7 (in play, docs/re/sotsb-party.md section 1) ≠ 0 the share is added to the dword at record 0x12C.
    /// </summary>
    private void DoAddEp()
    {
        ushort amount = Value16(2);
        int who = Value(1) & 0xFF;
        var party = Memory.Party;
        if (party is null)
        {
            Diag("ADDEP with no party attached: nothing added");
            return;
        }
        List<EclCharacter> members;
        if (who != 0)
        {
            HostCall("ExperienceMessage", ["party"], null, () => Host.ExperienceMessage(null));
            members = [.. party.Members];
        }
        else if (party.Current is { } c)
        {
            HostCall("ExperienceMessage", [c.Name], null, () => Host.ExperienceMessage(c.Name));
            members = [c];
        }
        else
        {
            Diag("(b) ADDEP for the current character with none current: the program reads through a nil pointer; nothing added");
            return;
        }
        foreach (var m in members)
        {
            int classes = 0;
            for (int k = 0; k <= 6; k++) // OVR 0x4486–0x449E: k = 0 … 6, the test after the body
                if ((sbyte)m[0x111 + k] > 0)
                    classes++;
            if (classes == 0)
                throw new EclVmFault($"ADDEP: {m.Name} has no record byte 0x111–0x117 above 0: divide by zero (the original ends with run-time error 200)");
            uint share = (uint)(amount / classes);
            if (m[0x1A7] == 0)
                continue;
            uint before = (uint)(m.Word(0x12C) | (m.Word(0x12E) << 16));
            uint after = before + share;
            m.SetWord(0x12C, (ushort)after);
            m.SetWord(0x12E, (ushort)(after >> 16));
            _step?.HostCalls.Add(new EclTraceHostCall("ExperienceAdded", [m.Name, Num((int)share)], Num((int)after)));
        }
    }

    /// <summary>
    /// ADDNPC (P, 0x38C4): with $6E3E ≤ 7 the host builds the record (0x1F248: monster loader, Random(256), portrait
    /// rolls), which is appended to the party list and becomes current: icon slot 0xBF = lowest of 0..7 unused,
    /// $6E3E + 1, then the level stats 0x2AA87 on it (0x1F55A; <see cref="Game.EffectHandlers.LevelStats"/> of
    /// <see cref="Effects"/>, wired by <see cref="Game.FightKit.WireLevels"/>; unwired: skipped with a diagnostic). The
    /// program then, added or not, gives the current record 0x84 = (low byte of v2 / 2) OR 0x80 and 0x10E = 1 when the monster is 24,
    /// else 0; when nobody joined nothing is written here (docs/re/original-bugs.md).
    /// </summary>
    private void DoAddNpc()
    {
        int monster = Value(1) & 0xFF;
        var party = Memory.Party;
        if (!PartyRulesFor("ADDNPC") || party is null)
        {
            var v = Values(1, 2);
            HostCall("AddNpc", v.Select(Num).ToArray(), null, () => Host.AddNpc(v[0], v[1]));
            return;
        }
        if (CotabHandlers || SotsbHandlers || CokHandlers)
        {
            DoAddNpcCotab(party, monster); // CoK tpov_003e:311c → tpov_009e:18fc; SotSB tpov_0050:3247 → tpov_00f8:25c3: the same steps (sotsb-party.md section 3)
            return;
        }
        if (ReadMem(EclPartyRules.PartySizeCell) > 7)
        {
            Diag($"ADDNPC {monster}: the party is full, nobody joins"); // the program marks the current member (original-bugs.md)
            return;
        }
        EclCharacter? npc = null;
        HostCall("CreateNpc", [Num(monster)], () => npc?.Name ?? "none", () => npc = Host.CreateNpc((ushort)monster));
        if (npc is null)
        {
            var v = Values(1, 2);
            Diag("ADDNPC: the host built no record; AddNpc called instead");
            HostCall("AddNpc", v.Select(Num).ToArray(), null, () => Host.AddNpc(v[0], v[1]));
            return;
        }
        var used = party.Members.Select(m => (int)m[CreatureField.IconOrder]).Where(x => x < 8).ToHashSet();
        byte slot = 0;
        while (slot < 8 && used.Contains(slot))
            slot++;
        npc[CreatureField.IconOrder] = slot;
        party.Members.Add(npc);
        party.CurrentIndex = party.Members.Count - 1;
        Memory.Write(EclPartyRules.PartySizeCell, (ushort)(ReadMem(EclPartyRules.PartySizeCell) + 1));
        if (Effects.LevelStats is { } levelStats)
            levelStats(npc);
        else
            Diag("ADDNPC: level stats 0x2AA87 not wired (no tables); the record keeps its loaded bytes");
        int morale = Value(2) & 0xFF;
        if (party.Current is { } cur)
        {
            cur[EclPartyRules.Morale] = (byte)((morale >> 1) | 0x80);
            cur[EclPartyRules.Hostile] = (byte)(monster == 24 ? 1 : 0);
        }
        else
            Diag("ADDNPC: no current character for the morale byte");
    }

    /// <summary>
    /// Curse: <c>tpov_00fe:03c6</c>, the class-derived recalculation (GoldBox.Characters <c>CotabPorImport.RecalcClassStats</c>),
    /// run by ADDNPC on a loaded record whose 0xF7 is ≥ 0x80. Null: skipped with a diagnostic.
    /// </summary>
    public Action<EclCharacter>? CotabClassRecalc { get; set; }

    /// <summary>
    /// Curse: <c>tpov_00fe:0aea</c>, the thief-skill recalculation (GoldBox.Characters <c>CotabPorImport.RecalcThiefSkills</c>),
    /// run by the item handler <c>tpov_00af:1b04</c> kinds 2 and 11 (<see cref="Game.CotabItemHandler"/>). Null: not carried
    /// (a module, no <c>--cotab DIR</c>): skipped with a diagnostic.
    /// </summary>
    public Action<EclCharacter>? CotabThiefSkills { get; set; }

    /// <summary>SotSB: <c>tpov_0164:0366</c>, the class recalculation (<see cref="Game.SotsbRecalc.Class"/>, wired by
    /// <see cref="Game.SotsbRecalc.Attach"/>), run by LoadChar, and by the join (the loader's and ADDNPC's) on a record whose
    /// 0xFF is ≥ 0x80. Null: skipped with a diagnostic.</summary>
    public Action<EclCharacter>? SotsbClassRecalc { get; set; }

    /// <summary>SotSB: <c>tpov_0151:2141</c>, the stat recalculation (<see cref="Game.SotsbRecalc.Stat"/>), run by LoadChar,
    /// by ADDNPC on the current record and by DESTROY ITEMS on every member. Null: skipped with a diagnostic.</summary>
    public Action<EclCharacter>? SotsbStatRecalc { get; set; }

    /// <summary>SotSB: <c>tpov_0100:1c0f</c>, Ready / unready (<see cref="Game.SotsbRecalc.Ready"/>) on the member and
    /// item given, run by DESTROY ITEMS and ROB on a readied item before it is removed; the answer is whether a message
    /// was shown (a cursed item: "It's Cursed", and the item stays readied). Null: skipped with a diagnostic.</summary>
    public Func<EclCharacter, byte[], Game.ReadyResult>? SotsbReady { get; set; }

    /// <summary>SotSB: the item handler <c>tpov_0100:1a23</c>(readied, item) that <see cref="SotsbReady"/> runs for a
    /// magic item (kind 0x3E &gt; 0x7F; <see cref="Game.SotsbItemHandler.Ready"/> on the host's spells), read when it
    /// runs. Null: the handler is reported, not run (a host without SotSB's spell kit).</summary>
    public Action<EclCharacter, byte[], bool>? SotsbItemHandler { get; set; }

    /// <summary>
    /// Curse: <c>tpov_00ed:0c20</c>, the item and stat recalculation (GoldBox.Characters <c>CotabPorImport.RecalcStats</c>),
    /// run by ADDNPC on the current record. Null: skipped with a diagnostic.
    /// </summary>
    public Action<EclCharacter>? CotabStatRecalc { get; set; }

    /// <summary>
    /// Curse: what a game load runs on each member after reading its files (the save loader <c>tpov_00a1:37b5</c>):
    /// LoadChar's <c>tpov_00ed:0c20</c> then <c>tpov_00fe:03c6</c> (<c>tpov_00a1:22a0</c>, docs/re/cotab-por-import.md
    /// "Recalculation with items"), then, for a record whose 0xF7 is ≥ 0x80, the second <c>tpov_00fe:03c6</c> of
    /// <c>tpov_00a1:360a</c> (GoldBox.Characters <c>CotabPorImport.RecalcLoad</c>). Null: the record keeps its file bytes,
    /// with a diagnostic.
    /// </summary>
    public Action<EclCharacter>? CotabLoadRecalc { get; set; }

    /// <summary>SotSB: LoadChar's pair (<c>tpov_00f8:1ceb</c>: <c>tpov_0151:2141</c> then <c>tpov_0164:0366</c>,
    /// <see cref="Game.SotsbRecalc.Load"/>, with the fix of "Stats of an unreadied item" unless attached faithful).
    /// Null: the loader runs <see cref="SotsbStatRecalc"/> and <see cref="SotsbClassRecalc"/> one after the other.</summary>
    public Action<EclCharacter>? SotsbLoadRecalc { get; set; }

    /// <summary>
    /// Curse ADDNPC (tpov_003c:2dca, OVR 0x36D3). tpov_00a1:357d(v1): with the party size cell $7F3E (a word) &lt; 8 the
    /// host loads monster v1's record (<see cref="IEclHost.CreateNpc"/>: tpov_00a1:329c, MON&lt;disk&gt;CHA with its ITM
    /// items and SPC effects; no random draws, no portrait rolls), record 0x126 = v1, then tpov_00a1:360a: appended to
    /// the list and current, icon slot 0x143 = lowest of 0..7 unused, $7F3E + 1, and tpov_00fe:03c6 when its 0xF7 is
    /// ≥ 0x80; then its combat icon is loaded (tpov_012a:01d0, display). The program then, added or not, gives the current record
    /// 0xF7 = (low byte of v2 / 2) OR 0x80 (here only when the NPC joined, docs/re/original-bugs.md), tpov_00ed:0c20 runs on it and the party list is redrawn (tpov_00ed:0798,
    /// <see cref="IEclHost.ShowPartyList"/>). A missing record halts the program (<see cref="GameEnded"/>). No 0x10E write
    /// and no level stats (PoR's).
    /// <para>SotSB (<c>tpov_0050:3247</c>, OVR 0x3E52 → <c>tpov_00f8:25c3</c>) takes the same steps on its record: the
    /// loader <c>tpov_00f8:22e6</c> (always <c>MON1CHA</c> / <c>SPC</c> / <c>ITM</c>; a missing block halts), the id into 0x12B,
    /// <c>tpov_00f8:2676</c> (0x155 = 0xFF, appended, current, the lowest free slot 0..7, $7F3E + 1, <c>tpov_0164:0366</c>
    /// when 0xFF ≥ 0x80: <see cref="SotsbClassRecalc"/>), the icon (with the demo flag DS:67E9 ids 0x32 / 0x33 / 0x34 load
    /// the icons of 0x4D / 0x4C / 0x42: display only); then morale into 0xFF, <c>tpov_0151:2141</c>
    /// (<see cref="SotsbStatRecalc"/>) and the party list redraw <c>tpov_0151:07c4</c>.</para>
    /// </summary>
    private void DoAddNpcCotab(EclParty party, int monster)
    {
        ushort size = Profile.Cells.PartySize;
        if (ReadMem(size) >= 8)
        {
            Diag($"ADDNPC {monster}: the party is full, nobody joins"); // the program marks the current member (original-bugs.md)
            return;
        }
        EclCharacter? npc = null;
        HostCall("CreateNpc", [Num(monster)], () => npc?.Name ?? "none", () => npc = Host.CreateNpc((ushort)monster));
        if (npc is null)
        {
            // tpov_00a1:329c: no MON<disk>CHA block: a message (0000:561a) and the program halts (0000:6700)
            Diag($"ADDNPC: no record for monster {monster} on disk {Memory.Disk}; the program halts");
            GameEnded = true;
            StopFlag = true;
            return;
        }
        npc[CreatureField.RandomByte] = (byte)monster;
        var used = party.Members.Select(m => (int)m[CreatureField.IconOrder]).Where(x => x < 8).ToHashSet();
        byte slot = 0;
        while (slot < 8 && used.Contains(slot))
            slot++;
        npc[CreatureField.IconOrder] = slot;
        party.Members.Add(npc);
        party.CurrentIndex = party.Members.Count - 1;
        Memory.Write(size, (ushort)(ReadMem(size) + 1));
        if (npc[CreatureField.Npc] > 0x7F)
        {
            if ((CokFamily ? CokClassRecalc : SotsbHandlers ? SotsbClassRecalc : CotabClassRecalc) is { } classRecalc)
                classRecalc(npc);
            else
                Diag(CokFamily
                    ? "ADDNPC: tpov_00f7:0433 (class recalculation) not wired (no CoK tables attached; play attaches them); the record keeps its loaded bytes"
                    : SotsbHandlers
                    ? "ADDNPC: tpov_0164:0366 (class recalculation) not wired (no SotSB program attached; play attaches it); the record keeps its loaded bytes"
                    : "ADDNPC: tpov_00fe:03c6 (class recalculation) not wired (no Curse tables attached; play attaches them); the record keeps its loaded bytes");
        }
        // Curse tpov_00a1:35df: tpov_012a:01d0(0x143, v1, "CPIC"); CoK tpov_009e:18fc: tpov_011f:01d0(0x137, id, "CPIC") (read s227)
        if (CotabHandlers || CokFamily)
            Host.LoadNpcIcon((byte)monster, npc[CreatureField.IconOrder]);
        else if (SotsbHandlers) // tpov_00f8:25c3: tpov_0195:01cf(0x155, id, "CPIC"); the demo's 0x32 / 0x33 / 0x34 show 0x4D / 0x4C / 0x42
            Host.LoadNpcIcon((byte)(NewGameAlternate ? monster switch { 0x32 => 0x4D, 0x33 => 0x4C, 0x34 => 0x42, _ => monster } : monster),
                npc[CreatureField.IconOrder]);
        int morale = Value(2) & 0xFF;
        if (party.Current is { } cur)
        {
            cur[CreatureField.Npc] = (byte)((morale >> 1) | 0x80);
            if ((CokFamily ? CokStatRecalc : SotsbHandlers ? SotsbStatRecalc : CotabStatRecalc) is { } statRecalc)
                statRecalc(cur);
            else
                Diag(CokFamily
                    ? "ADDNPC: tpov_00e6:0d20 (stat recalculation) not wired; the record keeps its bytes"
                    : SotsbHandlers
                    ? "ADDNPC: tpov_0151:2141 (stat recalculation) not wired (no SotSB program attached; play attaches it); the record keeps its bytes"
                    : "ADDNPC: tpov_00ed:0c20 (stat recalculation) not wired (no Curse tables attached; play attaches them); the record keeps its bytes");
            Host.ShowPartyList(cur); // tpov_00ed:0798, display only
        }
        else
            Diag("ADDNPC: no current character for the morale byte");
    }

    private void DoExit()
    {
        RestoreSelected(); // 0xDAC
        Memory.ClearEncounterDraw(); // 0xDC6: DS:84C8–84C9
        Memory.PictureShown = false; // 0xDD7 (DS:84E1 is not touched)
        _gosub.Clear();
        StopFlag = true;
        Host.TextHome(); // display only: the text cursor back to column 1, row 17 (not traced)
    }

    /// <summary>EXIT (0xDAC) and PROGRAM (0x3B5C): after a LOADCHAR (DS:4430) the selected character (DS:4436) is current again.</summary>
    private void RestoreSelected()
    {
        if (Memory.Party is { ChangedByScript: true } party)
        {
            if (party.Selected is { } sel && party.Members.Contains(sel))
                party.SetCurrent(sel);
            else if (_afterLoadBeforeCommand)
            {
                // After a Load, DS:4436 still holds a pointer from before the load until the first command read, so
                // the restore leaves no party record current (DOSBox s11, party_opcodes).
                Diag("EXIT/PROGRAM after LOADCHAR before the first command after a Load: DS:4436 is stale; no current character");
                party.CurrentIndex = -1;
            }
            else
                Diag("EXIT/PROGRAM after LOADCHAR with no selected character noted (CommandRead not called): current kept");
            party.ChangedByScript = false;
        }
    }

    /// <summary>
    /// LOADFILES (P, handler 0x19BA): if o1 is not 255 or 127 and $49E6 ≠ 0, $49C5 = o1, GEO block o1 is loaded and
    /// $6DC9 = 0; if o3 ≠ 255 and $49E6 = 0, the fixed BACPAC picture is loaded. o2 is not used.
    /// </summary>
    private void DoLoadFiles()
    {
        int o1 = Value(1) & 0xFF, o3 = Value(3) & 0xFF;
        bool view3d = ReadMem(Profile.Cells.ViewFlag) != 0;
        if (o1 is not (255 or 127) && view3d)
        {
            Memory.Write(Profile.Cells.MapId, (ushort)o1);
            HostCall("LoadMap", [Num(o1)], null, () => Host.LoadMap(o1));
            Memory.Write(Profile.Cells.MapLoadedClear, 0);
        }
        if (o3 != 255 && !view3d)
            HostCall("LoadOutdoorPicture", [], null, Host.LoadOutdoorPicture);
    }

    /// <summary>
    /// LOADPIECES (P, handler 0x19BA): o1 = 127 loads wall set 0 into slot 1 only. Else, if $49E7 and $49E8 are both
    /// non-zero, o1 goes to slot 1 and o3 to slot 3. Else each slot k gets set o_k; 255 marks it empty (only the
    /// cache words DS:6AAE / 6AB0 + 4k := 0xFFFF; its walls and tiles stay). In the two-flag branch the program hands
    /// a 255 to the loader 0x2F6FF, which finds no WALLDEF block 255 and stops the game with its load error: an original
    /// bug, fixed (s68, docs/re/original-bugs.md): a 255 there is the other branch's empty slot. No shipped script
    /// reaches it (the flags are set only in Valjevo Castle and the graveyard, whose LOADPIECES name no 255).
    /// </summary>
    private void DoLoadPieces()
    {
        int[] o = [Value(1) & 0xFF, Value(2) & 0xFF, Value(3) & 0xFF];
        if (o[0] == 127)
        {
            WallSet(1, 0);
            return;
        }
        int[] slots = ReadMem(0x49E7) != 0 && ReadMem(0x49E8) != 0 ? [1, 3] : [1, 2, 3];
        foreach (var k in slots)
            WallSet(k, o[k - 1] == 255 ? null : o[k - 1]);
    }

    /// <summary>
    /// SotSB LOADFILES (OVR 0x18AA, shared with LOADPIECES): all three values fetched (low bytes); if o1 is not 255 or
    /// 127 and $4BE6 ≠ 0, $4BC5 = o1, GEO block o1 is loaded (OVR 0x40A6D) and $7EC9 = 0. No outdoor branch. The
    /// redraw after both LOADFILES and LOADPIECES ran with game mode 3 (OVR 0x1A68–0x1AA2) is display only (no VM cell).
    /// </summary>
    private void DoLoadFilesSotsb()
    {
        var o = Values(1, 3);
        int o1 = o[0] & 0xFF;
        if (o1 is not (255 or 127) && ReadMem(Profile.Cells.ViewFlag) != 0)
        {
            Memory.Write(Profile.Cells.MapId, (ushort)o1);
            HostCall("LoadMap", [Num(o1)], null, () => Host.LoadMap(o1));
            Memory.Write(Profile.Cells.MapLoadedClear, 0);
        }
    }

    /// <summary>
    /// SotSB LOADPIECES (OVR 0x18AA): o1 = 127 loads set 0 into slot 1 only. With $4BE7 and $4BE8 both ≠ 0: when $4BE9 ≠
    /// 0, slot 1 gets o1 (255 empties it) and slots 2 and 3 get o2 / o3 only when not 255 or 127 (else they keep their
    /// set); when $4BE9 = 0, slot 1 as before and slot 3 gets o3 (255 or 127 empties it). Otherwise each slot k gets
    /// o_k, and 255 or 127 empties it.
    /// </summary>
    private void DoLoadPiecesSotsb()
    {
        int[] o = [.. Values(1, 3).Select(x => x & 0xFF)];
        static bool Set(int x) => x is not (255 or 127);
        if (o[0] == 127)
        {
            WallSet(1, 0);
            return;
        }
        var f = Profile.Cells.WallFlags;
        if (ReadMem(f[0]) != 0 && ReadMem(f[1]) != 0)
        {
            WallSet(1, o[0] == 255 ? null : o[0]);
            if (ReadMem(f[2]) != 0)
            {
                if (Set(o[1]))
                    WallSet(2, o[1]);
                if (Set(o[2]))
                    WallSet(3, o[2]);
            }
            else
                WallSet(3, Set(o[2]) ? o[2] : null);
            return;
        }
        for (int k = 1; k <= 3; k++)
            WallSet(k, Set(o[k - 1]) ? o[k - 1] : null);
    }

    /// <summary>
    /// Curse LOADFILES (OVR 0x154A, shared with LOADPIECES): all three values fetched (low bytes); DS:47FD set. If o1 is
    /// not 255 or 127 and $4BE6 ≠ 0: $4BC5 = o1, GEO block o1 is loaded (tpov_0116:130d) and $7EC9 = 0. If o3 ≠ 255,
    /// $4BE6 = 0 and DS:72A4 (the loaded PIC's id) ≠ 0x50 (PIC 80): the big-picture load tpov_0110:080c(0x79)
    /// (<see cref="Explore.CotabPictures.Load"/>; no draw).
    /// The handler's end, once both LOADFILES and LOADPIECES ran (DS:47FC, 47FD) with DS:4FD4 = 3:
    /// <see cref="LoadPairEndCotab"/>.
    /// </summary>
    private void DoLoadFilesCotab()
    {
        var o = Values(1, 3);
        int o1 = o[0] & 0xFF, o3 = o[2] & 0xFF;
        // Gateway tpov_0040:0de0: no $4BE6 test, and no big-picture load for o3.
        if (o1 is not (255 or 127) && (GtsfHandlers || ReadMem(Profile.Cells.ViewFlag) != 0))
        {
            Memory.Write(Profile.Cells.MapId, (ushort)o1);
            HostCall("LoadMap", [Num(o1)], null, () => Host.LoadMap(o1));
            Memory.Write(Profile.Cells.MapLoadedClear, 0);
        }
        if (GtsfHandlers)
            return;
        // tpov_003c:0c41: the big-picture load tpov_0110:080c(0x79) (load only; the redraw draws it), unless PIC 80 is
        // the loaded PIC (DS:72A4 = 0x50; cotab-ecl.md section 5b).
        if (o3 != 255 && ReadMem(Profile.Cells.ViewFlag) == 0 && Memory.LoadedPicture != Explore.CotabPictures.KeepsScreen)
        {
            Explore.CotabPictures.Load(Memory, Explore.CotabPictures.Overland);
            HostCall("LoadOutdoorPicture", [], null, Host.LoadOutdoorPicture);
        }
    }

    /// <summary>
    /// Curse LOADPIECES (OVR 0x154A): o1 = 127 loads set 0 into slot 1 only (tpov_0116:1025(1, 0)). Else with $4BE7 or
    /// $4BE8 = 0, each slot k gets o_k, and 255 empties it (its cache words := 0xFFFF). With both ≠ 0, slot 1 gets o1
    /// and slot 3 o3, each only when not 255 (a 255 leaves the slot as it is): PoR's rule without its load of block 255.
    /// </summary>
    private void DoLoadPiecesCotab()
    {
        int[] o = [.. Values(1, 3).Select(x => x & 0xFF)];
        if (o[0] == 127)
        {
            WallSet(1, 0);
            return;
        }
        var f = Profile.Cells.WallFlags;
        if (ReadMem(f[0]) != 0 && ReadMem(f[1]) != 0)
        {
            if (o[0] != 255)
                WallSet(1, o[0]);
            if (o[2] != 255)
                WallSet(3, o[2]);
            return;
        }
        for (int k = 1; k <= 3; k++)
            WallSet(k, o[k - 1] == 255 ? null : o[k - 1]);
    }

    /// <summary>
    /// CoK LOADPIECES (<c>tpov_003e:0cf4</c>, shared with LOADFILES): o1 = 127 loads set 0 into slot 1 only. Else with
    /// $4BE7 or $4BE8 = 0, each slot k gets o_k and 255 empties it (127 is loaded as a set here). With both ≠ 0, slot 1
    /// gets o1 (255 empties it: DS:6D8A/6D8C := 0xFFFF) and slot 3 o3 (255 or 127 empties it: DS:6D92/6D94); slot 2
    /// keeps its set. Curse's rule, except that a 255 here empties the slot where Curse leaves it. The handler's end (a
    /// redraw once both ran with DS:4B4A = 3) is display only.
    /// </summary>
    private void DoLoadPiecesCok()
    {
        int[] o = [.. Values(1, 3).Select(x => x & 0xFF)];
        if (o[0] == 127)
        {
            WallSet(1, 0);
            return;
        }
        var f = Profile.Cells.WallFlags;
        if (ReadMem(f[0]) != 0 && ReadMem(f[1]) != 0)
        {
            WallSet(1, o[0] == 255 ? null : o[0]);
            WallSet(3, o[2] is 255 or 127 ? null : o[2]);
            return;
        }
        for (int k = 1; k <= 3; k++)
            WallSet(k, o[k - 1] == 255 ? null : o[k - 1]);
    }

    /// <summary>
    /// One pass of Curse's script switch (tpov_003c:3677, OVR 0x3F80), with the new script loaded: DS:47F9 cleared, the
    /// event byte read again, $7ED5 = 0, the current character saved, vector 4; without a NEWECL there (DS:47F9), $4BF2
    /// = the running id, a redraw (display), vector 0, then vector 1 and the saved character restored, each only while
    /// no NEWECL ran. A NEWECL ends the pass and the next one starts with the newest script's vector 4 (the caller
    /// loops while one ran). <paramref name="ok"/> is false when a run ended abnormally. The redraw is the view redraw
    /// <c>tpov_010d:00ba</c> (<see cref="ScriptSwitchRedrawn"/>), run when ((DS:4FD4 ≠ 4 or DS:4FD3 = 4) and DS:47FB ≠ 0)
    /// or (DS:4FD4 = 4 and DS:4FD3 = 4) (<c>tpov_003c:36d6</c>–<c>:3706</c>); the caller stores DS:4FD4 := DS:4FD3 after
    /// the last pass.
    /// </summary>
    private EclRunResult FollowScriptChangeCotab(int maxSteps, out bool ok)
    {
        static bool Ok(EclRunResult r) => r.Reason is EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.ExternalStop;
        ScriptChanged = false;
        if (ScriptSwitchEventByte?.Invoke(false) is { } ev)
            Memory.Position.EventByte = ev;
        if (Profile.AreaLoop.EdgeStepCell is { } edge)
            Memory.Write(edge, 0); // $7ED5 (area offset 0x5AA)
        if (PodHandlers)
            Memory.StoreRaw(0x0021, 0); // PoD tpov_0040:2960: global byte 0x20 := 0 each pass
        var saved = Memory.Party?.Current;
        if (CokFamily)
            SelectCurrent(true); // CoK tpov_003e:3b47, DKoK tpov_002f:2d28
        var last = RunVector(Profile.InitVector, maxSteps);
        ok = Ok(last);
        LoadPending();
        if (!ok || ScriptChanged)
            return last;
        Memory.Write(Profile.Cells.OldScriptId, (byte)CurrentScript);
        byte before = Memory.PreviousGameMode, now = Memory.GameMode; // DS:4FD4, DS:4FD3
        // The redraw itself does nothing while DS:4FE0 is set (a vector 4 that ran PROGRAM 3 or destroyed the party):
        // no sky store, no view (tpov_010d:00ba; EclAreaLoopRules.RedrawSkippedOnLeaveArea).
        if (PodHandlers)
        {
            // PoD tpov_0040:2960: the redraw when DS:880D ≠ 4 or DS:880C = 4 (display only).
            if (before != 4 || now == 4)
                ScriptSwitchRedrawn?.Invoke();
        }
        else if ((((before != 4 || now == 4) && Memory.FilesLoadedSinceSwitch) || (before == 4 && now == 4))
            && !(LeaveArea && Profile.AreaLoop.RedrawSkippedOnLeaveArea))
        {
            Explore.CotabBackdrop.LatchSky(Memory); // DS:7224, kept through vectors 0 and 1 until the next redraw
            ScriptSwitchRedrawn?.Invoke();
        }
        last = RunVector(0, maxSteps);
        ok = Ok(last);
        LoadPending();
        if (!ok || ScriptChanged)
            return last;
        last = RunVector(1, maxSteps);
        ok = Ok(last);
        LoadPending();
        if (ok && !ScriptChanged && Memory.Party is { } party)
            party.SetCurrent(saved);
        if (ok && !ScriptChanged && !PodHandlers)
            Explore.CotabPictures.SwitchEndPartyList(Memory); // tpov_00ed:0798 on the restored character (:3741)
        return last;
    }

    private void WallSet(int slot, int? set) =>
        HostCall("LoadWallSet", [Num(slot), set is { } s ? Num(s) : "empty"], null, () => Host.LoadWallSet(slot, set));

    /// <summary>
    /// PARTYSTR (P, 0x200C): sum over members of (HP + 5·max(AC − 60, 0) + 5·max(THAC0 − 39, 0) + 8·MU level + 4·cleric
    /// level) / 10, record bytes 0x11B, 0x111, 0x110, 0x9B, 0x96; the low byte of the total is stored.
    /// The level bytes are read unsigned, as the program does (tpov_001f:1355–1372: each byte loaded with XOR AH, AH;
    /// read s173).
    /// </summary>
    private static ushort PartyStrength(EclParty party)
    {
        int total = 0;
        foreach (var m in party.Members)
        {
            // PoR 0x11B HP, 0x111 AC, 0x110 THAC0, 0x9B magic-user level, 0x96 cleric level
            int s = m.Hp + 5 * Math.Max(m[CreatureField.Ac] - 60, 0) + 5 * Math.Max(m[CreatureField.Thac0] - 39, 0)
                    + 8 * m[CreatureField.Levels + 5] + 4 * m[CreatureField.Levels];
            total += s / 10;
        }
        return (ushort)(total & 0xFF);
    }

    /// <summary>
    /// Curse PARTYSTR (tpov_003c:12a9, OVR 0x1BB2): PoR's sum, with the dual-class level terms: f = tpov_00fe:13d1
    /// (<see cref="EclMemory.CotabSecondClassActive"/>), magic-user level byte (record 0x10E + 0x116 × f) × 8 and cleric
    /// level byte (0x109 + 0x111 × f) × 4 (signed bytes summed, kept as a byte); HP 0x1A4, AC 0x19A, THAC0 0x199. Each
    /// member's sum div 10 is added to a byte.
    /// </summary>
    /// <remarks>SotSB (<c>tpov_0050:137c</c>, OVR 0x1F87): the same sum on its fields (HP 0x1B5, AC 0x1AB, THAC0
    /// 0x1AA, levels 0x111 / 0x116 and old levels 0x118 / 0x11D) with f = <c>tpov_0164:0d6b</c>
    /// (<see cref="EclMemory.SotsbSecondClassActive"/>).</remarks>
    private static ushort CotabPartyStrength(EclParty party, Func<EclCharacter, int> secondClassActive)
    {
        int total = 0;
        foreach (var m in party.Members)
        {
            int f = secondClassActive(m);
            int mage = (byte)((sbyte)m[CreatureField.Levels + 5] + (sbyte)m[CreatureField.LevelsOld + 5] * f);
            int cleric = (byte)((sbyte)m[CreatureField.Levels] + (sbyte)m[CreatureField.LevelsOld] * f);
            int s = m.Hp + 5 * Math.Max(m[CreatureField.Ac] - 60, 0) + 5 * Math.Max(m[CreatureField.Thac0] - 39, 0)
                    + 8 * mage + 4 * cleric;
            total = (total + s / 10) & 0xFF;
        }
        return (ushort)total;
    }

    /// <summary>One die: Random(sides) + 1 (dice routine 0x2BCCD with count 1).</summary>
    private int DieRoll(int sides)
    {
        ushort r = 0;
        HostCall("Random", [Num(sides)], () => Num(r), () => r = Host.Random((ushort)sides));
        return r + 1;
    }

    /// <summary>INPUTSTR rules (P): characters 0x20–0x7A, at most 40, upper-cased; empty input is stored as one space.</summary>
    public static string NormaliseInput(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
        {
            if (ch < 0x20 || ch > 0x7A)
                continue;
            if (sb.Length == 40)
                break;
            sb.Append(ch is >= 'a' and <= 'z' ? (char)(ch - 32) : ch);
        }
        return sb.Length == 0 ? " " : sb.ToString();
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Operand loading (GAME.OVR 0x74D3) and value fetch (0x7609)
    // ---------------------------------------------------------------------------------------------------------------

    private byte FetchByte(int address, string what)
    {
        var b = Memory.FetchCode(address);
        if (b is null)
            throw new EclVmFault($"{what} fetch at {address & 0xFFFF:X4} is outside the script area");
        return b.Value;
    }

    /// <summary>
    /// Loads <paramref name="count"/> operands into slots <paramref name="first"/>.. . Like the program's loader it
    /// first steps the PC past one byte (the opcode) and leaves the PC on the byte after the last operand. The k-th
    /// text operand (type 0x80 or 0x81) of the instruction fills string slot k; a 0x81 text is read from VM memory now.
    /// </summary>
    private void LoadOperands(int first, int count)
    {
        int pc = Pc + 1;
        for (int i = first; i < first + count; i++)
        {
            if (i >= SlotCount)
                throw new EclVmFault($"operand index {i} beyond the slot arrays");
            byte t = FetchByte(pc++, "operand type");
            _slotType[i] = t;
            _slotString[i] = 0;
            switch (t)
            {
                case 1 or 2 or 3:
                    _slotLo[i] = FetchByte(pc++, "operand");
                    _slotHi[i] = FetchByte(pc++, "operand");
                    break;
                case 0x81:
                    _slotLo[i] = FetchByte(pc++, "operand");
                    _slotHi[i] = FetchByte(pc++, "operand");
                    _slotString[i] = ++_textOperands;
                    _strings[_textOperands] = Memory.ReadText(RawWord(i));
                    break;
                case 0x80:
                {
                    int n = FetchByte(pc++, "text length");
                    var packed = new byte[n];
                    for (int k = 0; k < n; k++)
                        packed[k] = FetchByte(pc++, "text");
                    _slotString[i] = ++_textOperands;
                    var unpacked = EclText.Unpack(packed);
                    _strings[_textOperands] = EclText.Slot(unpacked);
                    // P: the loader stores the length byte in lo and leaves hi as it was (value fetch, 0x764D).
                    _slotLo[i] = (byte)n;
                    break;
                }
                default:
                    // Type 0 writes only lo; hi keeps the previous instruction's value (spec, "Jump targets").
                    if (t != 0)
                        Diag($"(b) operand type {t:X2}: loader takes one byte, value undefined");
                    _slotLo[i] = FetchByte(pc++, "operand");
                    break;
            }
            _loaded.Add(new EclTraceOperand(t, _slotLo[i], HasHi(t) ? _slotHi[i] : null,
                t == 0x80 ? _strings[_slotString[i]] : null));
        }
        Pc = (ushort)pc;
    }

    /// <summary>
    /// Variadic opcodes (P: ON 0x263E, VMENU 0x1C4E, HMENU 0x1E17): load the fixed part, take the low byte of the
    /// last fixed operand's value (value fetch) as the count, let the handler read what it needs from the fixed
    /// operands (<paramref name="beforeTail"/>), then step the PC back one byte and call the loader again for the
    /// tail. That second load starts over: the tail fills operand slots 1..count and, as the loader's text counter
    /// starts at 0 on every call (0x74D3), string slots from 1. So after the instruction the fixed operands are gone
    /// from the slots.
    /// </summary>
    private int LoadVariadic(EclOpcodeInfo info, Action? beforeTail = null)
    {
        LoadOperands(1, info.FixedCount);
        int count = Value(info.FixedCount) & 0xFF;
        if (_slotType[info.FixedCount] != 0)
            Diag($"(b) variadic count from operand type {_slotType[info.FixedCount]:X2} (never in v1.3)");
        if (count >= SlotCount)
            throw new EclVmFault($"variadic count {count} too large");
        beforeTail?.Invoke();
        Pc--;
        _textOperands = 0;
        LoadOperands(1, count);
        return count;
    }

    private static bool HasHi(byte type) => type is 1 or 2 or 3 or 0x81;

    /// <summary>Raw 16-bit field lo | hi &lt;&lt; 8 (hi may be stale for one-byte types).</summary>
    private ushort RawWord(int i) => (ushort)(_slotLo[i] | (_slotHi[i] << 8));

    /// <summary>A destination address: the raw field whatever the type (P for SAVE).</summary>
    private ushort DestWord(int i)
    {
        if (!HasHi(_slotType[i]))
            Diag($"(b) operand {i} of type {_slotType[i]:X2} used as an address: high byte is left over from an earlier instruction");
        return RawWord(i);
    }

    /// <summary>A jump target: the raw field (P); a type-0 target is undefined in the program.</summary>
    private ushort TargetWord(int i)
    {
        if (!HasHi(_slotType[i]))
            Diag($"(b) jump target operand {i} has type {_slotType[i]:X2}: high byte is left over, target undefined");
        return RawWord(i);
    }

    /// <summary>Value fetch: types 0/2 immediate, 1/3 memory (width by region), 0x81 the raw field, 0x80 like type 1.</summary>
    private int Value(int i)
    {
        switch (_slotType[i])
        {
            case 0: return _slotLo[i];
            case 2: return RawWord(i);
            case 0x81: return RawWord(i);
            case 1 or 3: return ReadMem(RawWord(i));
            case 0x80:
                // P (0x764D): a text fetched as a value is read like type 1 at (length | stale hi << 8).
                Diag($"text operand {i} used as a number: VM read at ${RawWord(i):X4} (length | old high byte); never in v1.3");
                return ReadMem(RawWord(i));
            default:
                Diag($"(b) value of operand type {_slotType[i]:X2} is undefined, using {Policy.UndefinedValue}");
                return Policy.UndefinedValue;
        }
    }

    private ushort Value16(int i) => (ushort)Value(i);

    private ushort[] Values(int first, int count)
    {
        var v = new ushort[count];
        for (int k = 0; k < count; k++)
            v[k] = (ushort)Value(first + k);
        return v;
    }

    /// <summary>The operands and their low bytes; a byte saturates at 255 when its operand came from an HP read above
    /// 255 (<see cref="EclMemory.HpByte"/>), and stays whole at index <paramref name="whole"/>.</summary>
    private ushort[] Values(int first, int count, out int[] bytes, int whole = -1)
    {
        var v = new ushort[count];
        bytes = new int[count];
        for (int k = 0; k < count; k++)
        {
            int before = Memory.WideHpReads;
            v[k] = (ushort)Value(first + k);
            bytes[k] = Memory.WideHpReads != before && v[k] > 0xFF ? (k == whole ? v[k] : 0xFF) : v[k] & 0xFF;
        }
        return v;
    }

    private ushort ReadMem(ushort a)
    {
        var v = Memory.Read(a);
        _step?.Reads.Add(new EclTraceRead(a, v));
        return v;
    }

    /// <summary>
    /// Text of an operand: its string slot for types 0x80/0x81. Other types: the decimal value, logged (PRINT itself
    /// makes Str(value) its text, 0x174F; another handler's string slot would hold an older text: rule (b), stale slot).
    /// </summary>
    private string Text(int i)
    {
        if (_slotString[i] > 0)
            return _strings[_slotString[i]];
        Diag($"(b) operand {i} of type {_slotType[i]:X2} used as text: printed as its value");
        return Value(i).ToString(CultureInfo.InvariantCulture);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Flags and IF-skip
    // ---------------------------------------------------------------------------------------------------------------

    private void DoCompare()
    {
        int c;
        if (_slotType[1] >= 0x80 || _slotType[2] >= 0x80)
        {
            // P (0xE6C / 0x8CE8): string slot 1 against slot 2, bytes unsigned, shorter is less, case-sensitive.
            if (_slotType[1] < 0x80 || _slotType[2] < 0x80)
                Diag("COMPARE of a text with a number: string slot 2 holds an older text (never in v1.3)");
            c = CompareText(_strings[1], _strings[2]);
        }
        else
        {
            // P: unsigned 16-bit, operand 1 against operand 2 (flag setter 0x8DBE).
            // The reader leaves an undefined read's value as whatever its stack slot holds. In COMPARE that slot is
            // the one the previous COMPARE operand read used, so an undefined read returns that value (DOSBox,
            // 2026-11-17: COMPARE [$035F] after COMPARE [x], #8 compared as x). Other deep handlers in between may
            // overwrite the slot: stack residue, rule (b) (no v1.3 outcome depends on it).
            int a = CompareOperand(1), b = CompareOperand(2);
            c = a.CompareTo(b);
        }
        SetFlags(c);
    }

    private int CompareOperand(int i)
    {
        if (_slotType[i] is not (1 or 3))
            return Value(i);
        Memory.UndefinedReadResidue = _compareReadResidue;
        try
        {
            int v = Value(i);
            _compareReadResidue = (ushort)v;
            return v;
        }
        finally
        {
            Memory.UndefinedReadResidue = null;
        }
    }

    /// <summary>Turbo Pascal string order: byte by byte (unsigned) over the shorter length, then the shorter is less.</summary>
    public static int CompareText(string a, string b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            int d = (a[i] & 0xFF) - (b[i] & 0xFF);
            if (d != 0)
                return d;
        }
        return a.Length - b.Length;
    }

    private void SetFlags(int c)
    {
        Flags[FlagEq] = c == 0;
        Flags[FlagNe] = c != 0;
        Flags[FlagLt] = c < 0;
        Flags[FlagGt] = c > 0;
        Flags[FlagLe] = c <= 0;
        Flags[FlagGe] = c >= 0;
    }

    /// <summary>
    /// IF false (GAME.OVR 0x9379): skip the next instruction using the separate skip-count table. For 0C, 36 and the
    /// variadic opcodes the count is short, so execution resumes inside the operands (reproduced on purpose).
    /// The VM only advances the PC. Whether the skip routine also fills the operand slots changes only the leftover high
    /// bytes an undefined operand read sees (stack residue, rule (b)); the defined reads never use them.
    /// </summary>
    private void SkipNextInstruction()
    {
        byte next = FetchByte(Pc, "skipped opcode");
        int n = Profile.Opcodes.SkipCount(next);
        var full = Profile.Opcodes.Get(next);
        int p = Pc + 1, tail = 0;
        for (int k = 0; k < n + tail; k++)
        {
            byte t = FetchByte(p, "skipped operand type");
            if (k == n - 1 && Profile.Opcodes.SkipsVariadicTail && full is { Variadic: not EclVariadic.None })
                tail = SkippedCount(p, t); // Dark Queen 0x41645: the last fixed operand's value, then that many more
            p += t switch
            {
                1 or 2 or 3 or 0x81 => 3,
                0x80 => 2 + FetchByte(p + 1, "skipped text length"),
                _ => 2,
            };
        }
        if (full is not null && n != full.FixedCount)
            Diag($"IF skips {Profile.Opcodes.Name(next)} with a short operand count: resumes inside its operands");
        // DOSBox (load_saveA / load_saveB captures): after an IF skipped a GOTO, the next instruction's "previous
        // opcode" (DS:6F7E) was the skipped GOTO, not the IF: the skip leaves the skipped opcode in DS:6F7F.
        Opcode = next;
        Pc = (ushort)p;
    }

    /// <summary>The value of a skipped variadic opcode's count operand at <paramref name="p"/>, low byte.</summary>
    private int SkippedCount(int p, byte type)
    {
        int lo = FetchByte(p + 1, "skipped count");
        if (type is not (1 or 3))
            return lo;
        return Memory.ReadTyped((ushort)(lo | FetchByte(p + 2, "skipped count") << 8), type) & 0xFF;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Host calls and diagnostics
    // ---------------------------------------------------------------------------------------------------------------

    private void HostCall(string name, string[] args, Func<string>? result, Action call)
    {
        try
        {
            call();
        }
        catch (EclAwaitingInput)
        {
            _step?.HostCalls.Add(new EclTraceHostCall(name, args, "(awaiting input)"));
            throw;
        }
        _step?.HostCalls.Add(new EclTraceHostCall(name, args, result?.Invoke()));
    }

    private static string Num(int v) => v.ToString(CultureInfo.InvariantCulture);
    private static string Num(ushort v) => v.ToString(CultureInfo.InvariantCulture);

    private void Diag(string message)
    {
        DiagnosticCount++;
        if (_step is not null)
            _step.Diagnostics.Add(message);
        else
            Diagnostics.Add(message);
    }
}

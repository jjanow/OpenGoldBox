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
    /// Curse (<c>tpov_003c:3677</c>, OVR 0x3F80; cotab-ecl.md §7): every pass runs vector 4; the old-script cell is
    /// written after vector 4 only (when it did not switch again), then vectors 0 and 1 while no NEWECL ran.
    /// </summary>
    Cotab,
    /// <summary>SotSB: the area loop (OVR 0x4A50 …) was not read `[?]`; the VM runs vectors 4, 0 and 1.</summary>
    Unread,
}

/// <summary>
/// The area loop facts of one dialect the VM and a game host use (cotab-ecl.md §7, §10). Null or false: the dialect has
/// no such rule, or it was not read (`[?]`, SotSB).
/// </summary>
public sealed class EclAreaLoopRules
{
    /// <summary>The script switch's shape.</summary>
    public required EclScriptSwitchShape ScriptSwitch { get; init; }

    /// <summary>
    /// The script a new game starts (the old-script cell is 0 at area-loop entry): Curse 1 (<c>tpov_003c:3758</c>,
    /// DS:8B78 := 1). Null: the dialect has no such rule in the area loop (PoR starts from its own menu code).
    /// </summary>
    public int? NewGameScript { get; init; }

    /// <summary>
    /// The new-game script when the flag <see cref="EclVm.NewGameAlternate"/> (Curse DS:4FD5, meaning `[?]`) is set:
    /// Curse 82. Then only vector 4 runs and the party is removed (<c>tpov_00a7:3a25(1, 1)</c> until the list is empty).
    /// </summary>
    public int? NewGameAlternateScript { get; init; }

    /// <summary>
    /// The PROGRAM id that sets the leave-area flag (Curse 3: DS:4FE0 := 1). While the flag is set the run loop
    /// dispatches nothing and the command loop does no step; the area loop clears it when it ends.
    /// </summary>
    public ushort? LeaveAreaProgramId { get; init; }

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
    /// Where DIV stores its remainder before the quotient, straight into the area: Curse $7F3F (OVR 0xAA3, area offset
    /// 0x67E). Null: no remainder store (PoR's VM; `[?]` not checked in the PoR program; SotSB not read).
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
    /// Each top-of-loop command read stores the running script id into the old-script cell while no switch is pending
    /// (Curse: $4BF2 := DS:8B78 when DS:47F9 = 0). PoR's <c>AreaLoop</c> does its own write ($49F2, 0x40DB–0x40FA), so
    /// its profile leaves this false.
    /// </summary>
    public bool CommandReadWritesScriptId { get; init; }
}

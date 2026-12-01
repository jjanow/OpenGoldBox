using System.Globalization;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>What one command of the area loop did (<see cref="EclVm.RunStepCommand"/>, <see cref="EclVm.RunLookCommand"/>).</summary>
/// <param name="Last">The last run's result (<see cref="EclStopReason.Exit"/> with 0 steps when nothing ran).</param>
/// <param name="Stepped">The step callback ran (no NEWECL and no leave-area flag after vector 0).</param>
/// <param name="PositionChanged">The step moved the party: the program plays the step sound (Curse DS:25C2).</param>
/// <param name="AreaLoopEnded">The leave-area flag was set: the area loop ended and cleared it.</param>
public sealed record EclCommandResult(EclRunResult Last, bool Stepped, bool PositionChanged, bool AreaLoopEnded);

public sealed partial class EclVm
{
    /// <summary>
    /// Curse DS:4FD5 `[?]` (meaning not read): when set, a new game starts
    /// <see cref="EclAreaLoopRules.NewGameAlternateScript"/> (82), runs only its vector 4 and empties the party.
    /// </summary>
    public bool NewGameAlternate { get; set; }

    /// <summary>
    /// The area loop's entry up to the first command read, for a profile with <see cref="EclAreaLoopRules.NewGameScript"/>
    /// (Curse <c>tpov_003c:3758</c>, OVR 0x4061; cotab-ecl.md §7). Set <see cref="EclVm.LoadingSave"/> (DS:4FDB) first
    /// for a loaded game (<see cref="EclVm.RunLoadedGame"/> does).
    /// <list type="number">
    /// <item>The game mode is stored straight: DS:4FD3 = 4, then 3 while $4BE6 = 0 (<see cref="EclAreaLoopRules.EntryGameModes"/>).</item>
    /// <item>The script is $4BF2; 0 is a new game: script 1, or 82 with <see cref="NewGameAlternate"/>. `[?]` With 1
    /// the program first calls <c>tpov_00ed_0798</c> on the current character (not modelled).</item>
    /// <item>The script is loaded by id from the current disk unless a save is being loaded and $4BF2 ≠ 0 (then the saved
    /// bytes are kept; DS:47FB = 1, display only).</item>
    /// <item>The script init and vector 4. With DS:4FD5 set nothing else runs and the party is removed
    /// (<c>tpov_00a7_3a25(1, 1)</c> until the list is empty; `[?]` not modelled here).</item>
    /// <item>Without a NEWECL $4BF2 = the running id; with one, the script switch at once (its inits still under DS:4FDB).
    /// Then DS:4FDB = 0 and the first command read (<see cref="EclVm.CommandRead()"/>).</item>
    /// </list>
    /// </summary>
    public EclRunResult RunAreaEntry(int maxSteps = 100_000)
    {
        var rules = Profile.AreaLoop;
        if (rules.NewGameScript is not { } newGame)
            throw new InvalidOperationException($"{Profile.Name} has no area-loop entry rule (NewGameScript)");
        if (rules.EntryGameModes is { } modes)
            Memory.GameMode = Memory.Read(Profile.Cells.ViewFlag) == 0 ? modes.ViewFlagClear : modes.Entry;
        int saved = Memory.Read(Profile.Cells.OldScriptId);
        int script = saved & 0xFF; // DS:8B78, the id byte
        if (saved == 0)
        {
            script = NewGameAlternate && rules.NewGameAlternateScript is { } alt ? alt : newGame;
            if (!NewGameAlternate)
                Diag("[?] new game: tpov_00ed_0798 on the current character before the load (not modelled)");
        }
        if (!LoadingSave || saved == 0)
        {
            var block = Scripts?.LoadBlock(Memory.Disk, script)
                ?? throw new EclVmFault($"no script {script} on disk {Memory.Disk} for the area loop");
            Memory.LoadScriptBlock(block);
        }
        SetCurrentScript(script, Memory.Disk);
        InitScript();
        Trace?.Event("restore", new Dictionary<string, string>
        {
            ["script"] = CurrentScript.ToString(CultureInfo.InvariantCulture),
            ["disk"] = CurrentDisk.ToString(CultureInfo.InvariantCulture),
            ["vectors"] = string.Join(",", Vectors.Select(JsonlTraceWriter.Hex)),
        });
        var r = RunVector(Profile.InitVector, maxSteps);
        if (saved == 0 && NewGameAlternate)
        {
            // OVR: the DS:4FD5 branch: no $4BF2 write, no switch, DS:4FDB left as it is.
            Diag("[?] DS:4FD5 start: tpov_00a7_3a25(1, 1) removes every member (not modelled)");
            return r;
        }
        if (!ScriptChanged)
            Memory.Write(Profile.Cells.OldScriptId, (byte)CurrentScript);
        else if (r.Reason is EclStopReason.NewScript)
            r = FollowScriptChanges(maxSteps);
        LoadingSave = false;
        CommandRead();
        return r;
    }

    /// <summary>
    /// One forward-step key in Curse's command loop (OVR 0x4184–0x4302; cotab-ecl.md §7), after the command read
    /// (<see cref="EclVm.CommandRead(bool)"/>; <paramref name="topOfLoopRead"/> false for a key read after a camp or a
    /// <see cref="RunLookCommand"/>):
    /// <list type="number">
    /// <item><paramref name="leavesMap"/>, when given, is stored into the edge cell ($7ED5) first. `[?]` Curse's
    /// forward-key edge rule was not read; the host decides it (PoR's rule: <c>AreaLoop.ForwardKey</c>).</item>
    /// <item>Vector 0 (skipped while the leave-area flag DS:4FE0 is set). After a NEWECL the script switch runs and the
    /// program does **not** step.</item>
    /// <item>While DS:4FE0 is clear: $4BF0 / $4BF1 = x, y (sign-extended, OVR 0x4279–0x428E), the program's step
    /// (<paramref name="step"/>: <c>tpov_0099_0b80</c> and <c>tpov_010d_00ba</c>, host code `[?]`), the step sound when x
    /// or y changed or is negative, DS:8B7C = 0 and DS:8B7D = 1 (<see cref="EclMemory.PictureShown"/> /
    /// <see cref="EclMemory.PictureArmed"/>), vector 1, and the switch after a NEWECL.</item>
    /// <item>When DS:4FE0 is set at the end, the area loop ends and clears it.</item>
    /// </list>
    /// A refused step is a <paramref name="step"/> that leaves the position: vectors 0 and 1 run all the same.
    /// </summary>
    public EclCommandResult RunStepCommand(Action<EclMemory> step, bool? leavesMap = null, bool topOfLoopRead = true,
        int maxSteps = 100_000)
    {
        var rules = Profile.AreaLoop;
        CommandRead(topOfLoopRead);
        if (leavesMap is { } edge && rules.EdgeStepCell is { } cell)
            Memory.Write(cell, (ushort)(edge ? 1 : 0));
        var none = new EclRunResult(EclStopReason.Exit, 0);
        // [?] With DS:4FE0 set the program still runs a pending switch (tpov_003c:3677 outside the DS:4FE0 test);
        // the run loop then dispatches nothing. Not modelled: the loop just ends.
        if (LeaveArea)
            return End(none, false, false);
        var last = RunVector(0, maxSteps);
        if (ScriptChanged)
            return End(FollowScriptChanges(maxSteps), false, false);
        // Only a run that ended normally steps (a host stop, a fault or a missing answer pauses here).
        if (last.Reason is not EclStopReason.Exit || LeaveArea)
            return End(last, false, false);
        var p = Memory.Position;
        if (rules.StepFromCells is { } from)
        {
            Memory.Write(from.X, rules.StepFromSignExtended ? (ushort)(sbyte)p.X : p.X);
            Memory.Write(from.Y, rules.StepFromSignExtended ? (ushort)(sbyte)p.Y : p.Y);
        }
        sbyte x0 = (sbyte)p.X, y0 = (sbyte)p.Y;
        step(Memory);
        bool moved = (sbyte)p.X < 0 || (sbyte)p.X != x0 || (sbyte)p.Y < 0 || (sbyte)p.Y != y0;
        Memory.PictureShown = false; // DS:8B7C = 0
        Memory.PictureArmed = true;  // DS:8B7D = 1
        last = RunVector(1, maxSteps);
        if (ScriptChanged)
            last = FollowScriptChanges(maxSteps);
        return End(last, true, moved);
    }

    /// <summary>
    /// A key while Curse's $7ECA is above 1 (OVR 0x4184–0x4302; the same code shape and +0x1100 shift as PoR's Look path
    /// 0x4132 on $6DCA, `[?]` $7ECA's meaning): DS:8B79 = $7ECA AND 1, $7ECA = 1, <c>tpov_010d_00ba</c> (host `[?]`),
    /// vector 1, the switch after a NEWECL, then $7ECA = DS:8B79. The command read before it is the caller's; the next
    /// read is not a top-of-loop read (pass <c>topOfLoopRead: false</c> to <see cref="RunStepCommand"/>).
    /// </summary>
    public EclCommandResult RunLookCommand(ushort lookCell, int maxSteps = 100_000)
    {
        if (LeaveArea)
            return End(new EclRunResult(EclStopReason.Exit, 0), false, false);
        // Straight into the area (*(DS:4FB6 + 0x594)), not through the writer.
        ushort keep = (ushort)(Memory.Cells6B00[lookCell - Profile.Cells.CharacterView] & 1);
        Memory.StoreRaw(lookCell, 1);
        var last = RunVector(1, maxSteps);
        if (ScriptChanged)
            last = FollowScriptChanges(maxSteps);
        Memory.StoreRaw(lookCell, keep);
        return End(last, false, false);
    }

    private EclCommandResult End(EclRunResult last, bool stepped, bool moved)
    {
        bool ended = LeaveArea;
        if (ended)
            LeaveArea = false; // the area loop ends: DS:4FE0 := 0
        return new EclCommandResult(last, stepped, moved, ended);
    }
}

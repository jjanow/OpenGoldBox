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
    /// Curse DS:4FD5, the demo flag (START, `root:0130`–`0340`): set when the title menu ("Play / Demo",
    /// <c>tpov_0104:03d8</c> with the time-out key D: DS:72B0 = 3000, DS:72B4 = 'D') answers D. The demo skips the
    /// code-wheel check <c>tpov_003f:0118</c> and the start menu <c>tpov_00a7:01cc</c>, uses disk 1 and DS:4FC2 = 9; the area
    /// loop then starts <see cref="EclAreaLoopRules.NewGameAlternateScript"/> (82) on a new game, runs only its vector 4
    /// and empties the party. After the loop the menu comes back (time-out 1000, D again); another key clears the flag
    /// and starts the real game after the code-wheel check. <c>tpov_0060:0054</c> (the new-game init) clears it.
    /// </summary>
    public bool NewGameAlternate { get; set; }

    /// <summary>
    /// The demo's area-loop entry ran (<see cref="NewGameAlternate"/>): the program's loop returns after vector 4 with no
    /// command loop (Curse <c>tpov_003c:3758</c>; SotSB <c>tpov_0050:3db9</c>, whose command loop runs only with DS:67E9
    /// clear, :3e95), so START goes on (the title again). Cleared by every entry.
    /// </summary>
    public bool DemoEntryRan { get; private set; }

    /// <summary>
    /// The area loop's entry up to the first command read, for a profile with <see cref="EclAreaLoopRules.NewGameScript"/>
    /// (Curse <c>tpov_003c:3758</c>, OVR 0x4061; cotab-ecl.md section 7). Set <see cref="EclVm.LoadingSave"/> (DS:4FDB) first
    /// for a loaded game (<see cref="EclVm.RunLoadedGame"/> does).
    /// <list type="number">
    /// <item>The game mode is stored straight: DS:4FD3 = 4, then 3 while $4BE6 = 0 (<see cref="EclAreaLoopRules.EntryGameModes"/>).</item>
    /// <item>The script is $4BF2; 0 is a new game: script 1, or 82 with <see cref="NewGameAlternate"/>. With 1
    /// the program first calls <c>tpov_00ed_0798</c> on the current character (the party list redrawn, display only:
    /// <see cref="IEclHost.ShowPartyList"/>).</item>
    /// <item>The script is loaded by id from the current disk unless a save is being loaded and $4BF2 ≠ 0 (then the saved
    /// bytes are kept; DS:47FB = 1, display only).</item>
    /// <item>The script init and vector 4. With DS:4FD5 set nothing else runs and the party is removed
    /// (<c>tpov_00a7_3a25(1, 1)</c> until the list is empty, the party size left as it is).</item>
    /// <item>Without a NEWECL $4BF2 = the running id; with one, the script switch at once (its inits still under DS:4FDB).
    /// Then DS:4FDB = 0 and the first command read (<see cref="EclVm.CommandRead()"/>).</item>
    /// </list>
    /// </summary>
    public EclRunResult RunAreaEntry(int maxSteps = 100_000)
    {
        var rules = Profile.AreaLoop;
        DemoEntryRan = false;
        RestartArea = false; // Death Knights tpov_002f:2e06: DS:8C5B := 0 at the top of the loop
        if (rules.NewGameScript is not { } newGame)
            throw new InvalidOperationException($"{Profile.Name} has no area-loop entry rule (NewGameScript)");
        if (rules.EntryLeavesWhenPartyOut)
        {
            // SotSB tpov_0050:3d56: DS:67F5 = 1 when the demo flag DS:67E9 is clear and no list member has 0x1A7 set.
            LeaveArea = !NewGameAlternate && !(Memory.Party?.Members.Any(m => m[CreatureField.InPlay] != 0) ?? false);
        }
        if (rules.EntryGameModes is { } modes)
            Memory.GameMode = Memory.Read(Profile.Cells.ViewFlag) == 0 ? modes.ViewFlagClear : modes.Entry;
        int saved = Memory.Read(Profile.Cells.OldScriptId);
        int script = saved & 0xFF; // DS:8B78, the id byte
        // tpov_003c:3776–37a5: DS:47FC / 47FD := 0; DS:8B88 := 1, then 0 when the script word is 0 (a new game).
        Memory.PiecesLoadedInLoop = false;
        Memory.FilesLoadedInLoop = false;
        Memory.EntryLayoutDue = rules.EntryRedraw && saved != 0;
        // DS:47FB := 0 (:3785), then 1 for a loaded game that keeps its script bytes (:3807); LOADFILES / LOADPIECES
        // set it too. CALL $2E10 and the script switch redraw only while it is set.
        if (rules.EntryRedraw)
            Memory.FilesLoadedSinceSwitch = LoadingSave && saved != 0 && !CokFamily; // CoK DS:43BB, DKoK DS:84B7: := 0 only
        if (CokFamily)
            SelectCurrent(false); // CoK tpov_003e:3c28, DKoK tpov_002f:2e06: a LOADCHAR in vector 4 is undone by its EXIT
        if (saved == 0)
        {
            script = NewGameAlternate && rules.NewGameAlternateScript is { } alt ? alt : newGame;
            if (rules.NewGameDisks is { } disks)
                Memory.Disk = NewGameAlternate ? disks.Alternate : disks.Script; // SotSB DS:7420 = 1 / 2
            if (!NewGameAlternate)
                Host.ShowPartyList(Memory.Party?.Current); // tpov_00ed:0798 (SotSB tpov_0151:07c4), display only
        }
        // Curse keeps the saved bytes of a loaded game; SotSB saves none and always reloads (tpov_007d:032c).
        if (!LoadingSave || saved == 0 || !Profile.ScriptBytesSaved)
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
        if (NewGameAlternate)
        {
            // The demo branch (DS:4FD5, OVR 0x4120): no $4BF2 write, no switch, DS:4FDB left as it is, no command loop;
            // tpov_00a7_3a25(1, 1) until the list DS:6524 is empty: the current member is unlinked and freed, the
            // party size $7F3E is not counted down (p2 = 1); p1 = 1 first frees its icon slot (tpov_012a:0156 on
            // record 0x143, display).
            DemoEntryRan = true;
            if (Memory.Party is { } party)
            {
                while (party.Members.Count > 0)
                {
                    if (party.Current is null)
                        party.CurrentIndex = 0; // tpov_00a7:3a25: a null current becomes the head
                    var removed = PartyRules.RemoveCurrent(countDown: false);
                    if (removed is not null)
                        _step?.HostCalls.Add(new EclTraceHostCall("RemoveFromParty", [removed.Name], null));
                }
            }
            return r;
        }
        if (!ScriptChanged)
            Memory.Write(Profile.Cells.OldScriptId, (byte)CurrentScript);
        else if (r.Reason is EclStopReason.NewScript)
            r = FollowScriptChanges(maxSteps);
        if (rules.EntryRedraw && r.Reason is EclStopReason.Exit or EclStopReason.NewScript)
            EntryRedraw();
        LoadingSave = false;
        CommandRead();
        return r;
    }

    /// <summary>
    /// The current member becomes the one EXIT puts back after a LOADCHAR (CoK DS:43BF, DKoK DS:84BB := the current
    /// pointer); at the area loop's top the LOADCHAR flag (DS:43BA, DS:84B6) is cleared too.
    /// </summary>
    private void SelectCurrent(bool keepFlag)
    {
        if (Memory.Party is not { } party)
            return;
        party.Selected = party.Current;
        if (!keepFlag)
            party.ChangedByScript = false;
    }

    /// <summary>
    /// The area loop's redraw after vector 4 and its switch (<c>tpov_003c:3852</c>–<c>:3876</c>; cotab-ecl.md section 7), only
    /// in a loaded game (DS:4FDB ≠ 0) outside the overland (DS:4FD3 ≠ 3): with DS:8B88 = 1 the redraw
    /// <c>tpov_00ed:2a29</c> (<see cref="EntryInterfaceDue"/>: in mode 4 the 3D layout, the view, the party list and the
    /// position line, DS:8B88 := 0); then DS:759A := 1 and the view redraw <c>tpov_010d:00ba</c>
    /// (<see cref="EntryViewRedraw"/>). This is what takes down the picture a loaded game's vector 4 left up (save A's
    /// arm). A CLEARBOX in that vector 4 (DS:8B88 := 0) leaves the view redraw alone.
    /// </summary>
    private void EntryRedraw()
    {
        if (Memory.GameMode == 3 || !LoadingSave)
            return;
        if (Memory.EntryLayoutDue)
            EntryInterfaceDue?.Invoke();
        Memory.BigPictureRedraw = true; // DS:759A := 1
        EntryViewRedraw?.Invoke();
    }

    /// <summary>The view redraw <c>tpov_010d:00ba</c> the area loop runs after a loaded game's vector 4 (<see cref="EntryRedraw"/>).</summary>
    public event Action? EntryViewRedraw;

    /// <summary>
    /// The end of Curse's LOADFILES / LOADPIECES handler (<c>tpov_003c:0d8d</c>–<c>:0dcc</c>): once both ran in this area
    /// loop (DS:47FC, DS:47FD) and the mode before the last $4BE6 write was the overland's (DS:4FD4 = 3): outside the
    /// overland (DS:4FD3 ≠ 3) and with DS:8B88 set, the 3D layout <c>root:1466</c>, the party list and the position line
    /// (<see cref="EntryLayoutDrawn"/>; no view); DS:8B88 := 0 either way.
    /// </summary>
    private void LoadPairEndCotab()
    {
        if (!Memory.PiecesLoadedInLoop || !Memory.FilesLoadedInLoop || Memory.PreviousGameMode != 3)
            return;
        if (Memory.GameMode != 3 && Memory.EntryLayoutDue)
            EntryLayoutDrawn?.Invoke();
        Memory.EntryLayoutDue = false;
    }

    /// <summary>The 3D layout, party list and position line drawn by <see cref="LoadPairEndCotab"/> (no view redraw).</summary>
    public event Action? EntryLayoutDrawn;

    /// <summary>
    /// One forward-step key in Curse's command loop (OVR 0x4184–0x4302; cotab-ecl.md section 7), after the command read
    /// (<see cref="EclVm.CommandRead(bool)"/>; <paramref name="topOfLoopRead"/> false for a key read after a camp or a
    /// <see cref="RunLookCommand"/>):
    /// <list type="number">
    /// <item><paramref name="leavesMap"/>, when given, is stored into the edge cell ($7ED5) first (Curse's rule:
    /// <see cref="ForwardKey"/>, PoR's <c>AreaLoop.ForwardKey</c>).</item>
    /// <item>Vector 0 (skipped while the leave-area flag DS:4FE0 is set). After a NEWECL the script switch runs and the
    /// program does **not** step.</item>
    /// <item>While DS:4FE0 is clear: $4BF0 / $4BF1 = x, y (sign-extended, OVR 0x4279–0x428E), the program's step
    /// (<c>tpov_0099_0b80</c>: with <see cref="EclAreaLoopRules.StepGameMode"/> the VM runs <paramref name="step"/> only
    /// in that mode and while the cancel cell $7EC9 is below 255, else clears the cell; <paramref name="step"/> is the
    /// host's part: the face <c>tpov_0116:0573</c> 1 moves (<c>tpov_0099:0813</c>), 2 / 3 the door menu, 0 nothing;
    /// then <c>tpov_010d_00ba</c>, the view redraw), the step sound when x
    /// or y changed or is negative, DS:8B7C = 0 and DS:8B7D = 1 (<see cref="EclMemory.PictureShown"/> /
    /// <see cref="EclMemory.PictureArmed"/>), vector 1, and the switch after a NEWECL.</item>
    /// <item>When DS:4FE0 is set at the end, the area loop ends and clears it.</item>
    /// </list>
    /// A refused step is a <paramref name="step"/> that leaves the position: vectors 0 and 1 run all the same.
    /// </summary>
    public EclCommandResult RunStepCommand(Action<EclMemory> step, bool? leavesMap = null, bool topOfLoopRead = true,
        int maxSteps = 100_000)
    {
        CommandRead(topOfLoopRead);
        return RunStepAfterRead(step, leavesMap, maxSteps);
    }

    /// <summary>
    /// <see cref="RunStepCommand"/> after its command read: for a host that runs the read itself (the game host's
    /// <c>AreaLoop.Execute</c>, whose command routine handles the turns, Search and Look in between).
    /// </summary>
    public EclCommandResult RunStepAfterRead(Action<EclMemory> step, bool? leavesMap = null, int maxSteps = 100_000)
    {
        var rules = Profile.AreaLoop;
        if (leavesMap is { } edge && rules.EdgeStepCell is { } cell)
            Memory.Write(cell, (ushort)(edge ? 1 : 0));
        var none = new EclRunResult(EclStopReason.Exit, 0);
        // With DS:4FE0 set the program still runs a pending switch (tpov_003c:3677 outside the DS:4FE0 test): the PIC
        // set freed (drawing), $4BF2 := DS:8B78, DS:729B / DS:72A5 / DS:4FD4 reset; the run loop dispatches nothing and
        // the view redraw tests DS:4FE0. Everything it writes is cleared by the reset tpov_0060:06e5 that follows the
        // area loop (cotab13 s171, LeaveArea), so the loop just ends here.
        if (LeaveArea)
            return End(none, false, false);
        var last = RunVector(0, maxSteps);
        if (ScriptChanged)
            return End(FollowScriptChanges(maxSteps), false, false);
        // Only a run that ended normally steps (a host stop, a fault or a missing answer pauses here).
        // Death Knights tpov_002f:2e06 tests DS:8C5B (the start menu's reset) beside the leave-area flag before the step.
        if (last.Reason is not EclStopReason.Exit || LeaveArea || RestartArea)
            return End(last, false, false);
        var p = Memory.Position;
        if (rules.StepFromCells is { } from)
        {
            Memory.Write(from.X, rules.StepFromSignExtended ? (ushort)(sbyte)p.X : p.X);
            Memory.Write(from.Y, rules.StepFromSignExtended ? (ushort)(sbyte)p.Y : p.Y);
        }
        sbyte x0 = (sbyte)p.X, y0 = (sbyte)p.Y;
        if (rules.StepGameMode is not { } stepMode)
            step(Memory);
        else if (Memory.GameMode == stepMode && rules.StepCancelCell is { } cancel)
        {
            // tpov_0099:0b80: with DS:4FD3 = 4, $7EC9 < 255 steps (the host: the face, the door menu, the move),
            // else $7EC9 = 0 and no step. In any other mode no step (the drawing calls after it are the host's).
            if (Memory.Cells6B00[cancel - Profile.Cells.CharacterView] < 0xFF)
                step(Memory);
            else
                Memory.StoreRaw(cancel, 0);
        }
        else if (rules.OverlandStepGameMode is { } overland && Memory.GameMode == overland
                 && rules.StepCancelCell is { } overlandCancel)
        {
            // CoK tpov_0092:0e77, DS:4B49 = 3: $7EC9 < 255 takes the overland step tpov_0092:08d5 (the host's), else
            // nothing: the cell is kept.
            if (Memory.Cells6B00[overlandCancel - Profile.Cells.CharacterView] < 0xFF)
                step(Memory);
        }
        else if (rules.StepCancelClearedInOtherModes && rules.StepCancelCell is { } other)
            Memory.StoreRaw(other, 0); // CoK tpov_0092:0e77: any other mode clears $7EC9
        // The step sound's test (Curse OVR 0x4215 area, CoK tpov_003e:3e80): x or y negative, or not the word the loop
        // stored before the step ($4BF0 / $4BF1, which CoK's overland step overwrites with the overland square).
        int fromX = x0, fromY = y0;
        if (rules.StepFromCells is { } fromCells)
        {
            fromX = (short)Memory.Read(fromCells.X);
            fromY = (short)Memory.Read(fromCells.Y);
        }
        bool moved = (sbyte)p.X < 0 || (sbyte)p.X != fromX || (sbyte)p.Y < 0 || (sbyte)p.Y != fromY;
        Memory.PictureShown = false; // DS:8B7C = 0
        Memory.PictureArmed = true;  // DS:8B7D = 1
        last = RunVector(1, maxSteps);
        if (ScriptChanged)
            last = FollowScriptChanges(maxSteps);
        return End(last, true, moved);
    }

    /// <summary>
    /// A key while Curse's Search / Look cell $7ECA (<see cref="EclAreaLoopRules.SearchModeCell"/>; the command read's L
    /// ORs in 2) is above 1 (OVR 0x4184–0x4302; the same code shape and +0x1100 shift as PoR's Look path 0x4132 on
    /// $6DCA): DS:8B79 = $7ECA AND 1, $7ECA = 1, the view redraw <c>tpov_010d_00ba</c> (run by the caller, <c>AreaLoop</c>'s Redraw before this call),
    /// vector 1, the switch after a NEWECL, then $7ECA = DS:8B79. The command read before it is the caller's; the next
    /// read is not a top-of-loop read (pass <c>topOfLoopRead: false</c> to <see cref="RunStepCommand"/>).
    /// </summary>
    public EclCommandResult RunLookCommand(ushort? lookCell = null, int maxSteps = 100_000)
    {
        ushort cell = lookCell ?? Profile.AreaLoop.SearchModeCell
            ?? throw new InvalidOperationException("The profile has no Search / Look cell");
        if (LeaveArea || RestartArea)
            return End(new EclRunResult(EclStopReason.Exit, 0), false, false);
        // Straight into the area (*(DS:4FB6 + 0x594)), not through the writer.
        ushort keep = (ushort)(Memory.Cells6B00[cell - Profile.Cells.CharacterView] & 1);
        Memory.StoreRaw(cell, 1);
        var last = RunVector(1, maxSteps);
        if (ScriptChanged)
            last = FollowScriptChanges(maxSteps);
        Memory.StoreRaw(cell, keep);
        return End(last, false, false);
    }

    /// <summary>
    /// Curse's forward key (<c>tpov_0099:0765</c>, from the command read on the up key; PoR's 0x16D58 rule): the edge
    /// cell $7ED5 = 0; when the party's face <paramref name="face"/> (<c>tpov_0116:0573</c>, 0 = impassable) is not 0
    /// and the square ahead (deltas DS:2696 / DS:269F, PoR's) is off the 16×16 grid, the coordinate is clamped to 0 or
    /// 15 and $7ED5 = 1. The position does not move here (the step does). Returns whether $7ED5 was set; pass it as
    /// <c>leavesMap</c> to <see cref="RunStepCommand"/>, or let this write stand and pass null.
    /// </summary>
    public bool ForwardKey(byte face)
    {
        var rules = Profile.AreaLoop;
        if (rules.EdgeStepCell is { } edgeCell)
            Memory.Write(edgeCell, 0);
        if (face == 0)
            return false;
        var p = Memory.Position;
        int nx = (sbyte)p.X + Explore.Facing.DeltaX(p.Facing), ny = (sbyte)p.Y + Explore.Facing.DeltaY(p.Facing);
        bool edge = false;
        if (nx > 15) { p.X = 15; edge = true; }
        if (nx < 0) { p.X = 0; edge = true; }
        if (ny > 15) { p.Y = 15; edge = true; }
        if (ny < 0) { p.Y = 0; edge = true; }
        if (edge && rules.EdgeStepCell is { } cell)
            Memory.Write(cell, 1);
        return edge;
    }

    /// <summary>
    /// The camp key E in Curse's command loop (OVR 0x399D, tpov_003c:38df: <c>tpov_009d_0000</c>, the overlay units'
    /// initialisers, then the camp routine <c>tpov_003c:3094</c>, the same one PROGRAM 9 runs): vector 2 (DS:4FC7)
    /// through <c>tpov_003c:3607</c>, the camp menu (<see cref="IEclHost.ProgramCamp"/>; <c>tpov_009d:242b</c>), and when
    /// a rest was interrupted the redraw <c>tpov_00ed:2a29</c> and vector 3 (DS:4FC9); then DS:759A = 1, the view redraw
    /// <c>tpov_010d:00ba</c>, DS:5D0B = 0 (drawing). A NEWECL in either vector is not followed here (no
    /// <c>tpov_003c:3677</c>; its flag stays set, and the next key's vector 0 or Look's vector 1, run in the block
    /// NEWECL already loaded, is followed by the switch with no step, as <see cref="RunStepAfterRead"/> does; ECL2 block
    /// 1, ECL3 block 17 and ECL4 block 32 reach a NEWECL from vector 3; s150). Skipped while DS:4FE0 is set. The next key read is not a top-of-loop
    /// read (pass <c>topOfLoopRead: false</c> to <see cref="RunStepCommand"/>).
    /// </summary>
    public EclCommandResult RunCampCommand()
    {
        if (LeaveArea || RestartArea)
            return End(new EclRunResult(EclStopReason.Exit, 0), false, false);
        HostCall("Camp", [], null, ProgramCamp);
        return End(new EclRunResult(EclStopReason.Exit, 0), false, false);
    }

    private EclCommandResult End(EclRunResult last, bool stepped, bool moved)
    {
        if (RestartArea && !LeaveArea)
        {
            // Death Knights tpov_002f:2e06: DS:8C5B set (the start menu's reset) starts the area loop over.
            RestartArea = false;
            return new EclCommandResult(RunAreaEntry(), stepped, moved, false);
        }
        bool ended = LeaveArea;
        if (ended)
        {
            LeaveArea = false; // the area loop ends: DS:4FE0 (SotSB DS:67F5) := 0
            if (Profile.AreaLoop.PartyRemovedAtEnd && Memory.Party is { } party)
            {
                // SotSB tpov_0050:3db9: tpov_00ef:38a4 (icon slot freed, $7F3E − 1) on each member from the head.
                while (party.Members.Count > 0)
                {
                    party.CurrentIndex = 0;
                    var removed = PartyRules.RemoveCurrent();
                    if (removed is not null)
                        _step?.HostCalls.Add(new EclTraceHostCall("RemoveFromParty", [removed.Name], null));
                }
            }
        }
        return new EclCommandResult(last, stepped, moved, ended);
    }
}

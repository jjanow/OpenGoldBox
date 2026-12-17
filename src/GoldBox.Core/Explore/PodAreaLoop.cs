using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>A command the PoD command loop <c>tpov_0068:0214</c> takes (docs/re/pod-explore.md section 3).</summary>
public enum PodCommand
{
    /// <summary>Up in 3D (move mode): the forward key <c>tpov_0068:0000</c>, then the step.</summary>
    Forward,
    /// <summary>Left in 3D: facing + 6 (mod 8), no vector.</summary>
    TurnLeft,
    /// <summary>Right in 3D: facing + 2.</summary>
    TurnRight,
    /// <summary>Down in 3D: facing + 4.</summary>
    TurnAround,
    /// <summary>The overland's direction keys (mode 3 with $0024 ≠ 0): the facing set (<see cref="PodExplore.OverlandFacing"/>), then the step.</summary>
    Travel,
    /// <summary>Word 4, Encamp: the camp routine, then the next command read (not a top-of-loop read).</summary>
    Encamp,
    /// <summary>Word 5, Search: global byte 0x18 bit 0 toggled, no vector.</summary>
    Search,
    /// <summary>Word 6, Look: byte 0x18 |= 2 and the loop returns; the search pass (vector 1) runs, then the next read.</summary>
    Look,
    /// <summary>Word 1, Area: DS:A9F2 toggled unless global byte 0x19 ($001A) forbids it (the area map).</summary>
    Area,
    /// <summary>No key (mode 3 with $0024 = 0, or any mode but 3 / 4): the loop returns at once and the step runs.</summary>
    Pass,
}

/// <summary>
/// Pools of Darkness's area loop <c>tpov_0040:2a30</c> (PoD; pod-ecl.md section 2.3) from the command loop on, on the VM:
/// the entry (steps 1–7) is <see cref="EclVm.RunLoadedGame"/> / <see cref="EclVm.RunAreaEntry"/>; each command is one
/// pass of step 8: the command read (<see cref="PodExplore.CommandRead"/>, $0016 := DS:C580 at a top-of-loop read),
/// the camp and search passes while global byte 0x18 ≥ 2 or the command is camp, vector 0, then (without a NEWECL)
/// $0017 / $0018 := x, y, the step <see cref="PodExplore.Step"/>, vector 1 and the switch. Turns, Search and Area stay
/// inside the command loop (no vector). Drawing, the camp menu and every screen are the host's
/// (<see cref="IEclHost"/>, <see cref="Redraw"/>).
/// </summary>
public sealed class PodAreaLoop(EclVm vm) : IMapWalk
{
    // PoD tpov_0040:2a30 the area loop's step 8 (Execute); steps 1–7 are the VM's RunAreaEntry

    public EclVm Vm { get; } = vm;
    public EclMemory Memory => Vm.Memory;

    /// <summary>The loaded map (LOADFILES' GEO block; the host sets it), or null.</summary>
    public AreaMap? Map { get; set; }

    /// <summary>The effects' end (<c>tpov_00e2:0104</c>, the spells' removal); null removes from the list only.</summary>
    public Action<EclCharacter, byte[]>? EffectExpired { get; set; }

    /// <summary>The view redraw <c>tpov_010e:0000</c> / <c>tpov_00ec:301c</c> (the host draws from the state).</summary>
    public event Action? Redraw;

    /// <summary>The text key of the Area word's refusal (DS:2178 in the text catalogue).</summary>
    public const string AreaNotHereKey = "PodExplore.AreaNotHere";

    /// <summary>A bottom-row notice (<c>root:54b0</c>, PoD): row 24 cleared, the text (catalogue key) in colour 14 for
    /// the given milliseconds, the row cleared again.</summary>
    public event Action<string, int>? Notice;

    /// <summary>After each step (the step sound DS:3DFE of the 3D move is the host's).</summary>
    public event Action<PodStepKind>? Stepped;

    /// <summary>What the last step did (null: no step ran).</summary>
    public PodStepKind? LastStep { get; private set; }

    /// <summary>The runs of the last command (vector 0, 1, the switches).</summary>
    public List<EclRunResult> Runs { get; } = [];

    /// <summary>The next command read is not a top-of-loop read (after a camp or a search pass, the inner loop's read).</summary>
    private bool _innerRead;

    /// <summary>
    /// The area loop has ended: the party is gone (DS:8814) or the VM asked to leave. Tested before every command, the
    /// first one included: the original does not test DS:8814 between the init run (vector 4) and its first command
    /// read, so a party destroyed in a script's init gets an area screen with an empty list and a live command bar
    /// until one command leaves (rule c, original-bugs.md "a command bar for a destroyed party"; pod-ecl.md section
    /// 2.3, s190). Here the start menu follows the defeat line at once.
    /// </summary>
    public bool Ended => Vm.PodPartyGone || Vm.ExternalStop;

    /// <summary>The command loop reads keys: game mode 4, or mode 3 with global byte 0x23 ($0024) ≠ 0.</summary>
    public bool ReadsKeys => Memory.GameMode == 4 || (Memory.GameMode == 3 && Memory.PodGlobals[PodExplore.OverlandCommandsByte] != 0);

    /// <summary>The 3D command line (mode 4), as opposed to the overland's.</summary>
    public bool InView3D => Memory.GameMode == 4;

    bool IMapWalk.InView3D => InView3D && Map is not null;

    /// <summary>The Area word is not refused here (global byte 0x19, $001A).</summary>
    public bool AreaMapKept => Memory.PodGlobals[NoAreaMapByte] == 0;

    /// <summary>Global byte 0x19 ($001A): not 0 where the Area word is refused.</summary>
    public const int NoAreaMapByte = 0x19;

    bool IMapWalk.StepCommandRunning => false;

    /// <summary>Each redraw of the loop, and the end of each command (a vector may have moved the party after the step's
    /// redraw).</summary>
    public event Action? Seen;

    /// <inheritdoc/>
    public void Land(int x, int y, int facing)
    {
        if (Map is not { } map)
            return;
        var p = Memory.Position;
        (p.X, p.Y, p.Facing) = ((byte)x, (byte)y, (byte)facing);
        p.WallAhead = PodExplore.Wall(map, Vm.CurrentScript, x, y, facing);
        p.EventByte = PodExplore.EventByte(map, Vm.CurrentScript, x, y);
        Drawn();
    }

    /// <summary>The entry (area-loop steps 1–7): a loaded game (<see cref="EclVm.RunLoadedGame"/>) or a new one.</summary>
    public EclRunResult Begin(bool loaded)
    {
        Runs.Clear();
        var r = loaded ? Vm.RunLoadedGame() : Vm.RunAreaEntry();
        Runs.Add(r);
        _innerRead = false;
        Drawn();
        return r;
    }

    /// <summary>The host's redraw; each of the loop's redraws draws the position line (<c>tpov_00ec:301c</c>).</summary>
    private void Drawn()
    {
        Memory.PodLineDrawn();
        Redraw?.Invoke();
        Seen?.Invoke();
    }

    private void Read()
    {
        PodExplore.CommandRead(Memory); // tpov_0068:0214's first statement (PoD)
        Vm.CommandRead(!_innerRead);    // $0016 := DS:C580 at the top-of-loop read (tpov_0040:2a30)
        _innerRead = false;
    }

    /// <summary>
    /// One command. Turns, Search and Area run inside the command loop and return false (no vector ran); the others end
    /// the loop and return true. <paramref name="facing"/> is the overland's new facing for <see cref="PodCommand.Travel"/>.
    /// </summary>
    public bool Execute(PodCommand command, byte facing = 0)
    {
        bool left = Run(command, facing);
        if (left)
            Seen?.Invoke();
        return left;
    }

    private bool Run(PodCommand command, byte facing)
    {
        LastStep = null;
        if (Ended)
            return false;
        var m = Memory;
        int script = Vm.CurrentScript;
        switch (command)
        {
            case PodCommand.TurnLeft:
            case PodCommand.TurnRight:
            case PodCommand.TurnAround:
                if (!InView3D)
                    return false;
                PodExplore.CommandRead(m);
                PodExplore.Turn(m, Map, script, command == PodCommand.TurnLeft ? 6 : command == PodCommand.TurnRight ? 2 : 4);
                Drawn();
                return false;
            case PodCommand.Search:
                if (!InView3D)
                    return false;
                PodExplore.CommandRead(m);
                m.PodGlobals[PodExplore.SearchByte] ^= 1; // word 5 (tpov_0068:0214)
                Drawn();
                return false;
            case PodCommand.Area:
                // Word 1 (tpov_0068:0214, PoD): with $001A ≠ 0 (unless ParamStr(3) is the developer word DS:C5A6, set by
                // PoD root:73f0: left out) the bottom-row notice DS:2178 (root:54b0(DS:2178, 14, 0): row 24 cleared, the text in colour
                // 14, the delay factor $0012 × 100 ms, the row cleared); else DS:A9F2 toggled (the area map), DS:C612 := 1,
                // the view drawn.
                if (!InView3D)
                    return false;
                if (!AreaMapKept)
                {
                    Notice?.Invoke(AreaNotHereKey, m.PodGlobals[0x11] * 100);
                    return false;
                }
                m.PodA9F2 = (byte)(m.PodA9F2 == 0 ? 1 : 0);
                Drawn();
                return false;
        }
        Runs.Clear();
        Read();
        if (command == PodCommand.Look)
        {
            // Word 6 (tpov_0068:0214, PoD): byte 0x18 |= 2, the redraw, ten minutes (tpov_00b2:02e7(2, 1)), DS:880A :=
            // vector 1, the loop returns.
            m.PodGlobals[PodExplore.SearchByte] |= 2;
            Drawn();
            PodExplore.AdvanceClock(m, 2, 1, null, EffectExpired);
        }
        // tpov_0040:2a30 step 8: while byte 0x18 ≥ 2 or the command is camp (and not leaving).
        if (command == PodCommand.Encamp)
        {
            var camp = Vm.RunCampCommand(); // vector 2, the camp menu (IEclHost.ProgramCamp), vector 3 when interrupted
            Runs.Add(camp.Last);
            Drawn();
            _innerRead = true;
            return true;
        }
        if (m.PodGlobals[PodExplore.SearchByte] >= 2)
        {
            byte keep = (byte)(m.PodGlobals[PodExplore.SearchByte] & 1); // DS:C581
            m.PodGlobals[PodExplore.SearchByte] = 1;
            Drawn();
            var r = Vm.RunVector(1);
            Runs.Add(r);
            if (Vm.ScriptChanged)
                Runs.Add(Vm.FollowScriptChanges());
            m.PodGlobals[PodExplore.SearchByte] = keep;
            _innerRead = true;
            return true;
        }
        if (command == PodCommand.Travel)
            m.Position.Facing = facing;
        if (command == PodCommand.Forward && InView3D && Map is not null)
            PodExplore.ForwardKey(m, Map, script);
        var cmd = Vm.RunStepAfterRead(mem =>
        {
            LastStep = PodExplore.Step(mem, Map, Vm.CurrentScript, null, expired: EffectExpired);
            Stepped?.Invoke(LastStep.Value);
            Drawn();
            mem.PodView.PictureShown = false; // PoD tpov_0040:2a30: DS:C584 := 0 after the step's redraw
        });
        Runs.Add(cmd.Last);
        return true;
    }
}

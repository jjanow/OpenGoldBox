using System.Globalization;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// A key that makes PoD's area loop act (pod-ecl.md section 2.3, step 8): vector 0, the program's step, vector 1
/// (EclVm.RunStepCommand). The square, facing, view bytes after the step are the trace's own <c>P:</c> lines
/// (DS:A9F3–A9F7): no map is read. A refused step leaves them as they were. In the overland (game mode 3) the program
/// moves the party in globals $0025 / $0026 (<see cref="PodTraceReplay.OverlandStep"/>), the facing is the trace's.
/// </summary>
public sealed record PodStepAction : CaptureAction;

/// <summary>The area loop's entry from the dumped state (EclVm.RunLoadedGame): the answers queued before it apply to it.</summary>
public sealed record PodStartAction : CaptureAction;

/// <summary>A turn: the program changes the facing (and the view bytes) only; no vector runs.</summary>
public sealed record PodTurnAction : CaptureAction;

/// <summary>
/// A PoD golden trace (tests/fixtures-private/pod/dosbox-v1.10, README there). The start state is the trace's one
/// dump (<see cref="PodTraceDump"/>), taken by the hook before the first instruction (after the program's Load and the
/// script init); the replay copies it into the VM and runs the area entry (<c>RunLoadedGame</c>), then the actions.
/// <paramref name="EndsInProgram"/>: the recording stopped while the program was inside the trace's last instruction
/// (a fight the run never finished): the VM going on past it is not a difference.
/// </summary>
public sealed record PodTraceScenario(
    string Name,
    string Input,
    IReadOnlyList<CaptureAction> Actions,
    string TraceFile,
    bool EndsInProgram = false,
    int? ExpectedMatch = null,
    string? Why = null);

/// <summary>
/// The hook's one-time state dump (tools/dosbox/ecltrace_pod.s; docs/re/dosbox-trace-method.md "Pools of Darkness"):
/// "B:" 26 DS bytes (880D 880C, A9F3–A9F7, A9F8–A9FB, C580, 8800–8809, 7DE6 8814 C594, 880E), "Gaaaa:" the global
/// area, "Cnn:oooo:" the 510-byte party records, "Unn" the current member, "Fnn:" effects, "Inn:" items; and the
/// "P:" lines (DS:A9F3–A9F7 after a change) with the index of the E line they precede.
/// </summary>
public sealed class PodTraceDump
{
    public byte[] DsBytes { get; private set; } = [];
    public byte[] Globals { get; } = new byte[EclMemory.PodGlobalSize];
    public SortedDictionary<int, List<byte>> Records { get; } = [];
    public Dictionary<int, List<byte[]>> Effects { get; } = [];
    public Dictionary<int, List<byte[]>> Items { get; } = [];
    public int Current { get; private set; } = -1;
    public List<E9TraceLine> Lines { get; } = [];
    /// <summary>(index of the E line it precedes, x, y, facing, wall ahead, event byte).</summary>
    public List<(int At, byte[] Pos)> Positions { get; } = [];

    public byte PreviousGameMode => DsBytes[0];
    public byte GameMode => DsBytes[1];
    public ReadOnlySpan<byte> Position => DsBytes.AsSpan(2, 5);
    public ushort WallSet => (ushort)(DsBytes[7] | DsBytes[8] << 8);
    public byte RunningScript => DsBytes[11];
    public ushort Vector(int k) => (ushort)(DsBytes[12 + 2 * k] | DsBytes[13 + 2 * k] << 8);
    public bool Demo => DsBytes[25] != 0;

    public static PodTraceDump Read(string file)
    {
        var d = new PodTraceDump();
        int globals = 0;
        foreach (var raw in File.ReadLines(file))
        {
            var l = raw.Trim();
            int c = l.IndexOf(':', StringComparison.Ordinal);
            if (l.StartsWith("E ", StringComparison.Ordinal))
            {
                if (E9TraceLine.Parse(l) is { } t)
                    d.Lines.Add(t);
            }
            else if (l.StartsWith("P:", StringComparison.Ordinal))
                d.Positions.Add((d.Lines.Count, Convert.FromHexString(l[2..])));
            else if (l.StartsWith("B:", StringComparison.Ordinal))
                d.DsBytes = Convert.FromHexString(l[2..]);
            else if (l.StartsWith('G') && c > 0)
            {
                int a = int.Parse(l[1..c], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var b = Convert.FromHexString(l[(c + 1)..]);
                b.CopyTo(d.Globals, a - 1); // cell = VM address − 1
                globals += b.Length;
            }
            else if (l.StartsWith('C') && c > 0)
            {
                var p = l.Split(':');
                int n = int.Parse(p[0][1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                if (!d.Records.TryGetValue(n, out var rec))
                    d.Records[n] = rec = [];
                rec.AddRange(Convert.FromHexString(p[2]));
            }
            else if ((l.StartsWith('F') || l.StartsWith('I')) && c > 0)
            {
                int n = int.Parse(l[1..c], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var map = l[0] == 'F' ? d.Effects : d.Items;
                if (!map.TryGetValue(n, out var list))
                    map[n] = list = [];
                list.Add(Convert.FromHexString(l[(c + 1)..]));
            }
            else if (l.StartsWith('U') && l.Length == 3)
                d.Current = int.Parse(l[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
        if (d.DsBytes.Length != 26 || globals != EclMemory.PodGlobalSize)
            throw new InvalidDataException($"{file} has no complete state dump (B: and 1,024 G: bytes)");
        return d;
    }

    /// <summary>DS:A9F3–A9F7 as the program held them before E line <paramref name="n"/>.</summary>
    public byte[] PositionAt(int n)
    {
        byte[] p = Position.ToArray();
        foreach (var (at, pos) in Positions)
        {
            if (at > n)
                break;
            p = pos;
        }
        return p;
    }

    /// <summary>Copies the dump into <paramref name="vm"/>'s memory (globals, modes, position, wall set, party).</summary>
    public void ApplyTo(EclVm vm)
    {
        var m = vm.Memory;
        Globals.CopyTo(m.PodGlobals);
        m.GameMode = GameMode;
        m.PreviousGameMode = PreviousGameMode;
        m.PodWallSet = WallSet;
        SetPosition(m, Position);
        vm.NewGameAlternate = Demo;
        var party = new EclParty();
        foreach (var (n, rec) in Records)
        {
            var c = new EclCharacter(rec.ToArray(), EclProfiles.Pod110.RecordSize);
            if (Effects.TryGetValue(n, out var fx))
                c.Effects.AddRange(fx);
            if (Items.TryGetValue(n, out var it))
                c.Items.AddRange(it);
            party.Members.Add(c);
        }
        party.CurrentIndex = Current >= 0 ? Current : party.Members.Count > 0 ? 0 : -1;
        m.Party = party;
    }

    public static void SetPosition(EclMemory m, ReadOnlySpan<byte> p)
    {
        m.Position.X = p[0];
        m.Position.Y = p[1];
        m.Position.Facing = p[2];
        m.Position.WallAhead = p[3];
        m.Position.EventByte = p[4];
    }
}

/// <summary>
/// Replays PoD v1.10 port-E9 traces in the headless VM (<see cref="EclProfiles.Pod110"/>, scripted host) and aligns
/// the instruction streams: PC, opcode, the six flags, script id (DS:C580) and game mode (DS:880C) before each
/// instruction. Rolls are searched as for Curse and SotSB (the boot's RandSeed is not captured).
/// </summary>
public sealed class PodTraceReplay(string fixturesDir, PorGameDirectory game)
{
    private const int MaxAttempts = 20_000;
    public string FixturesDir { get; } = fixturesDir;
    public PorGameDirectory Game { get; } = game;

    private sealed class RollNeeded(ushort range) : Exception
    {
        public ushort Range { get; } = range;
    }

    /// <summary>DS:880C before each instruction (the trace's last column).</summary>
    private sealed class ModeSink(EclMemory memory) : IEclTraceSink
    {
        private byte _last = memory.GameMode;
        public List<byte> Before { get; } = [];
        public void Step(EclTraceStep step) { Before.Add(_last); _last = memory.GameMode; }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) => _last = memory.GameMode;
    }

    /// <summary>
    /// The program's map reads (CALL 1 / 2, LOADFILES, the step, the switch's A9F7): after an instruction, when
    /// DS:A9F3–A9F7 changed before the next one (a P: line there) and x, y and facing agree with the VM's, the wall
    /// ahead and the event byte are taken from it. A P: line whose square differs is left alone, so a position the VM
    /// got wrong still shows as a divergence.
    /// </summary>
    private sealed class MapReads(EclMemory memory, PodTraceDump dump, Func<int> count) : IEclTraceSink
    {
        public void Step(EclTraceStep step)
        {
            int n = count();
            foreach (var (at, p) in dump.Positions)
            {
                if (at < n)
                    continue;
                if (at > n)
                    break;
                if (p[0] == memory.Position.X && p[1] == memory.Position.Y && p[2] == memory.Position.Facing)
                {
                    memory.Position.WallAhead = p[3];
                    memory.Position.EventByte = p[4];
                }
            }
        }

        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { }
    }

    private sealed class Tee(IEclTraceSink a, IEclTraceSink b) : IEclTraceSink
    {
        public void Step(EclTraceStep step) { a.Step(step); b.Step(step); }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { a.Event(kind, fields); b.Event(kind, fields); }
    }

    private sealed class Attempt
    {
        public required ListTraceSink Sink { get; init; }
        public required ModeSink Modes { get; init; }
        public List<(ushort Range, ushort Value)> Rolls { get; } = [];
        public EclStopReason Stop { get; set; } = EclStopReason.Exit;
        public ushort? RollNeeded { get; set; }
        public List<string> StartDiffs { get; } = [];
        public List<int> Switches { get; } = [];
    }

    /// <summary>
    /// After the VM's first instruction: its global area, game modes and vectors against the dump (taken before the
    /// program's first instruction, after its init), the bytes that instruction wrote left out. A difference is something
    /// the VM's area entry or init did that the program did not.
    /// </summary>
    private sealed class StartCheck(EclVm vm, PodTraceDump dump, Attempt at) : IEclTraceSink
    {
        private bool _done;

        public void Step(EclTraceStep step)
        {
            if (_done)
                return;
            _done = true;
            var m = vm.Memory;
            var written = new HashSet<int>();
            foreach (var w in step.Writes)
            {
                written.Add(w.Address);
                written.Add(w.Address + 1);
            }
            for (int i = 0; i < EclMemory.PodGlobalSize; i++)
                if (m.PodGlobals[i] != dump.Globals[i] && !written.Contains(i + 1))
                    at.StartDiffs.Add($"${i + 1:X4} VM {m.PodGlobals[i]:X2} DOSBox {dump.Globals[i]:X2}");
            if (m.GameMode != dump.GameMode)
                at.StartDiffs.Add($"DS:880C VM {m.GameMode} DOSBox {dump.GameMode}");
            if (vm.CurrentScript != dump.RunningScript)
                at.StartDiffs.Add($"DS:C580 VM {vm.CurrentScript} DOSBox {dump.RunningScript}");
            for (int k = 0; k < 5; k++)
                if (vm.Vectors[k] != dump.Vector(k))
                    at.StartDiffs.Add($"vector {k} VM {vm.Vectors[k]:X4} DOSBox {dump.Vector(k):X4}");
        }

        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { }
    }

    private Attempt Run(PodTraceScenario s, PodTraceDump dump, IReadOnlyList<ushort> rollPrefix)
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var host = new ScriptedEclHost { StopWhenInputMissing = true };
        var sink = new ListTraceSink();
        var modes = new ModeSink(memory);
        var vm = new EclVm(memory, host) { Scripts = Game };
        var at = new Attempt { Sink = sink, Modes = modes };
        vm.Trace = new Tee(new Tee(sink, modes), new Tee(new MapReads(memory, dump, () => sink.Steps.Count), new StartCheck(vm, dump, at)));
        dump.ApplyTo(vm);
        // The event byte the switch reads again (DS:A9F7 := tpov_012a:06bc(x, y)): the one the program held then.
        vm.ScriptSwitchEventByte = _ => dump.PositionAt(sink.Steps.Count)[4];
        int next = 0;
        host.RandomOverride = range =>
        {
            if (next >= rollPrefix.Count)
                throw new RollNeeded(range);
            var v = rollPrefix[next++];
            at.Rolls.Add((range, v));
            return v;
        };
        try
        {
            foreach (var a in s.Actions)
            {
                if (at.Stop is not (EclStopReason.Exit or EclStopReason.NewScript))
                    break;
                switch (a)
                {
                    case AnswersAction ans:
                        foreach (var c in ans.Choices)
                            host.MenuChoices.Enqueue(c);
                        break;
                    case PodStartAction:
                        at.Stop = vm.RunLoadedGame().Reason;
                        break;
                    case PodTurnAction:
                        PodTraceDump.SetPosition(memory, dump.PositionAt(sink.Steps.Count));
                        break;
                    case PodStepAction:
                        // The command loop's turn before the move key (in the overland the arrow sets the facing).
                        PodTraceDump.SetPosition(memory, dump.PositionAt(sink.Steps.Count));
                        // The step tpov_0068:0664: mode 4 with global byte 0x02 = 0xFF clears it and does not step,
                        // else the 3D move (the trace's P: line); mode 3 the overland move unless 0xFF (not cleared);
                        // any other mode clears the byte.
                        at.Stop = vm.RunStepCommand(mem =>
                        {
                            var g = mem.PodGlobals;
                            if (mem.GameMode == 4)
                            {
                                if (g[0x02] == 0xFF)
                                    g[0x02] = 0;
                                else
                                    PodTraceDump.SetPosition(mem, dump.PositionAt(sink.Steps.Count));
                            }
                            else if (mem.GameMode == 3)
                                OverlandStep(mem);
                            else
                                g[0x02] = 0;
                        }).Last.Reason;
                        break;
                    default:
                        throw new ArgumentException($"{a.GetType().Name} is not a PoD trace action");
                }
            }
        }
        catch (RollNeeded n)
        {
            at.RollNeeded = n.Range;
        }
        return at;
    }

    /// <summary>DS:3EAC / DS:3EB5: the x and y steps per facing 0–8 (decoded from the v1.10 image).</summary>
    private static readonly sbyte[] OverlandDx = [0, 1, 1, 1, 0, -1, -1, -1, 0], OverlandDy = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>
    /// The step <c>tpov_0068:0664</c> in game mode 3 (unless global byte 0x02 = 0xFF): the overland move
    /// <c>tpov_0068:0153</c>: global bytes 0x16 / 0x17 ($0017 / $0018) := 0x24 / 0x25 ($0025 / $0026, the overland x,
    /// y), then x += DS:3EAC[facing], y += DS:3EB5[facing], x clamped to 0–37 and y to 0–14 (signed), stored back; the
    /// rest is drawing. A test-side stand-in: the game host does not play PoD yet. The overland position is these two
    /// globals, which is why the trace's <c>P:</c> cells (DS:A9F3/A9F4) stay put in the overland.
    /// </summary>
    internal static void OverlandStep(EclMemory m)
    {
        var g = m.PodGlobals;
        if (g[0x02] == 0xFF)
            return;
        g[0x16] = g[0x24];
        g[0x17] = g[0x25];
        int f = m.Position.Facing;
        int x = (sbyte)g[0x24] + OverlandDx[f], y = (sbyte)g[0x25] + OverlandDy[f];
        g[0x24] = (byte)Math.Clamp(x, 0, 37);
        g[0x25] = (byte)Math.Clamp(y, 0, 14);
    }

    private static bool Same(E9TraceLine t, EclTraceStep st, byte mode) =>
        t.Pc == st.Pc && t.Op == st.Op && t.Flags == E9TraceLine.PackFlags(st.FlagsIn)
        && (t.Script < 0 || t.Script == st.Script) && (t.Disk < 0 || t.Disk == mode);

    private PodTraceDump Dump(PodTraceScenario s) => PodTraceDump.Read(Path.Combine(FixturesDir, s.TraceFile));

    /// <summary>One replay with the given rolls, described at its first difference (for diagnosing a scenario).</summary>
    public string Probe(PodTraceScenario s, params ushort[] rolls)
    {
        var dump = Dump(s);
        var at = Run(s, dump, rolls);
        int n = 0;
        while (n < at.Sink.Steps.Count && n < dump.Lines.Count && Same(dump.Lines[n], at.Sink.Steps[n], at.Modes.Before[n]))
            n++;
        return $"stop {at.Stop}, roll needed {at.RollNeeded}: " + Describe(dump.Lines, at.Sink.Steps, at.Modes.Before, n);
    }

    public CaptureReport Compare(PodTraceScenario s)
    {
        var dump = Dump(s);
        var trace = dump.Lines;
        int attempts = 0;
        (Attempt At, int Matched)? best = null;

        // Matched lines; mismatch = a line differs, or the VM went on past the trace's end (unless the recording
        // stopped inside the last instruction).
        int Matched(Attempt at, out bool mismatch)
        {
            int n = 0;
            mismatch = false;
            foreach (var st in at.Sink.Steps)
            {
                if (n >= trace.Count)
                {
                    mismatch = !s.EndsInProgram;
                    break;
                }
                if (!Same(trace[n], st, at.Modes.Before[n]))
                {
                    mismatch = true;
                    break;
                }
                n++;
            }
            return n;
        }

        bool Search(List<ushort> prefix)
        {
            if (++attempts > MaxAttempts)
                return false;
            var at = Run(s, dump, prefix);
            int n = Matched(at, out bool mismatch);
            if (best is null || n > best.Value.Matched)
                best = (at, n);
            if (mismatch)
                return false;
            if (at.RollNeeded is not { } range)
                return n == trace.Count;
            if (n == trace.Count && s.EndsInProgram)
                return true;
            for (ushort v = 0; v < range; v++)
            {
                prefix.Add(v);
                var probe = Run(s, dump, prefix);
                attempts++;
                Matched(probe, out bool bad);
                if (!bad && Search(prefix))
                    return true;
                prefix.RemoveAt(prefix.Count - 1);
                if (attempts > MaxAttempts)
                    return false;
            }
            return false;
        }

        bool found = Search([]);
        var (bestAt, matched) = best!.Value;
        var rep = new CaptureReport
        {
            Name = s.Name,
            VmSteps = bestAt.Sink.Steps.Count,
            StopReason = bestAt.RollNeeded is { } rn ? $"needs a roll (range {rn})" : bestAt.Stop.ToString(),
            TraceMatched = matched,
            TraceTotal = trace.Count,
            Outcome = found ? CaptureOutcome.Match : CaptureOutcome.Diverged,
        };
        foreach (var d in bestAt.StartDiffs)
            rep.Notes.Add("start state differs: " + d);
        foreach (var (range, value) in bestAt.Rolls)
            rep.Rolls.Add($"{range}→{value}");
        if (attempts > MaxAttempts)
            rep.Notes.Add($"roll search stopped after {MaxAttempts} replays");
        if (!found)
        {
            rep.FirstDivergence = Describe(trace, bestAt.Sink.Steps, bestAt.Modes.Before, matched);
            rep.Divergences.Add(rep.FirstDivergence);
            if (s.Why is not null)
                rep.Notes.Add("expected: " + s.Why);
        }
        return rep;
    }

    private static string Describe(List<E9TraceLine> trace, List<EclTraceStep> steps, List<byte> modes, int n)
    {
        var sb = new StringBuilder();
        static string T(E9TraceLine t) => $"{t.Pc:X4} {t.Op:X2} {t.FlagString} s{t.Script} m{t.Disk}";
        string V(int i) =>
            $"{steps[i].Pc:X4} {steps[i].Op:X2} {JsonlTraceWriter.FlagString(steps[i].FlagsIn)} s{steps[i].Script} m{modes[i]} {EclOpcodes.Pod.Name(steps[i].Op)}";
        if (n < steps.Count && n < trace.Count)
            sb.Append(CultureInfo.InvariantCulture, $"instruction {n}: VM {V(n)}, DOSBox {T(trace[n])}");
        else if (n >= steps.Count)
            sb.Append(CultureInfo.InvariantCulture,
                $"VM stopped after {steps.Count} instructions; DOSBox continues with {(n < trace.Count ? T(trace[n]) : "(end)")}");
        else
            sb.Append(CultureInfo.InvariantCulture, $"trace ends after {trace.Count} instructions; VM continues at {steps[n].Pc:X4}");
        sb.Append("; context:");
        for (int i = Math.Max(0, n - 5); i <= n + 3; i++)
        {
            string t = i < trace.Count ? T(trace[i]) : "-";
            string v = i < steps.Count ? V(i) : "-";
            sb.Append(CultureInfo.InvariantCulture, $"\n    {(i == n ? ">" : " ")}{i,4}  DOSBox {t,-26} VM {v}");
        }
        int k = Math.Min(n, steps.Count - 1);
        if (k >= 0)
        {
            foreach (var h in steps[k].HostCalls)
                sb.Append("\n    VM host call: ").Append(h.Name).Append(' ').Append(string.Join(" ", h.Args));
            foreach (var d in steps[k].Diagnostics)
                sb.Append("\n    VM diagnostic: ").Append(d);
        }
        return sb.ToString();
    }
}

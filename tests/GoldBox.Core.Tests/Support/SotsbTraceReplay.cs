using System.Globalization;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// A forward-step key in SotSB's command loop: vector 0, the program's step, vector 1 (EclVm.RunStepCommand). The
/// square, facing, wall ahead and event byte after the step are the trace's own (the hook's <c>P:</c> lines,
/// DS:89D7–89DB): no map is read. A refused step leaves them as they were.
/// </summary>
public sealed record SotsbStepAction : CaptureAction;

/// <summary>The area entry from the dumped state (EclVm.RunLoadedGame): the menu answers queued before it apply to it.</summary>
public sealed record SotsbStartAction : CaptureAction;

/// <summary>A turn: the program changes the facing (and the wall ahead) only; no vector runs.</summary>
public sealed record SotsbTurnAction : CaptureAction;

/// <summary>The camp key: vector 2, the camp (program code), vector 3 when the rest was interrupted.</summary>
public sealed record SotsbCampAction(bool Interrupted) : CaptureAction;

/// <summary>
/// A SotSB golden trace (tests/fixtures-private/sotsb/dosbox-v1.3, README there). The start state is the first
/// trace file's VM dump (<see cref="SotsbTraceDump"/>), taken by the hook before the first instruction of the boot,
/// after the program's Load and script init; the replay copies it into the VM and runs the area entry
/// (<c>RunLoadedGame</c>), then the actions.
/// </summary>
public sealed record SotsbTraceScenario(
    string Name,
    string Input,
    IReadOnlyList<CaptureAction> Actions,
    IReadOnlyList<string> TraceFiles,
    int? ExpectedMatch = null,
    string? Why = null);

/// <summary>
/// The hook's one-time state dump (tools/dosbox/ecltrace_sotsb.s): "B:" DS bytes, "Maaaa:" the three word areas,
/// "Cnn:oooo:" party records, "Unn" the current member, "Fnn:" effects, "Inn:" items; and the "P:" lines (DS:89D7–
/// 89DB after a change) with the index of the E line they precede.
/// </summary>
public sealed class SotsbTraceDump
{
    public byte[] DsBytes { get; private set; } = [];
    public Dictionary<int, byte[]> Areas { get; } = [];
    public SortedDictionary<int, List<byte>> Records { get; } = [];
    public Dictionary<int, List<byte[]>> Effects { get; } = [];
    public Dictionary<int, List<byte[]>> Items { get; } = [];
    public int Current { get; private set; } = -1;
    public List<E9TraceLine> Lines { get; } = [];
    /// <summary>(index of the E line it precedes, x, y, facing, wall, event).</summary>
    public List<(int At, byte[] Pos)> Positions { get; } = [];

    public byte Disk => DsBytes[0];
    public byte GameMode => DsBytes[1];
    public byte PreviousGameMode => DsBytes[2];
    public bool Demo => DsBytes[3] != 0;
    public bool Loading => DsBytes[4] != 0;
    public ReadOnlySpan<byte> Position => DsBytes.AsSpan(6, 5);
    public byte RunningScript => DsBytes[11];
    public bool MemberMissing => DsBytes[12] != 0;

    public static SotsbTraceDump Read(IEnumerable<string> files)
    {
        var d = new SotsbTraceDump();
        bool first = true;
        foreach (var f in files)
        {
            foreach (var raw in File.ReadLines(f))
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
                else if (!first)
                    continue; // a continuation file's dump would be its own boot's: not used
                else if (l.StartsWith("B:", StringComparison.Ordinal))
                    d.DsBytes = Convert.FromHexString(l[2..]);
                else if (l.StartsWith('M') && c > 0)
                    d.Areas[int.Parse(l[1..c], NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = Convert.FromHexString(l[(c + 1)..]);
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
            first = false;
        }
        if (d.DsBytes.Length < 13 || d.Areas.Count != 80)
            throw new InvalidDataException("the first trace file has no complete state dump (B: and 80 M: lines)");
        return d;
    }

    /// <summary>DS:89D7–89DB as the program held them before E line <paramref name="n"/>.</summary>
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

    /// <summary>Copies the dump into <paramref name="vm"/>'s memory (areas, disk, modes, position, party).</summary>
    public void ApplyTo(EclVm vm)
    {
        var m = vm.Memory;
        static void Fill(Span<ushort> cells, Dictionary<int, byte[]> areas, int baseAddr, int words)
        {
            for (int i = 0; i < words; i += 32)
            {
                var b = areas[baseAddr + i];
                for (int k = 0; k < 32; k++)
                    cells[i + k] = (ushort)(b[2 * k] | (b[2 * k + 1] << 8));
            }
        }
        Fill(m.Cells4900, Areas, 0x4B00, 1024);
        Fill(m.Cells6B00, Areas, 0x7C00, 1024);
        Fill(m.Cells9700, Areas, 0x7A00, 512);
        m.Disk = Disk;
        m.GameMode = GameMode;
        m.PreviousGameMode = PreviousGameMode;
        m.MemberMissing = MemberMissing;
        SetPosition(m, Position);
        vm.NewGameAlternate = Demo;
        var party = new EclParty();
        foreach (var (n, rec) in Records)
        {
            var c = new EclCharacter(rec.ToArray(), EclCharacter.SotsbRecordSize);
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
/// Replays SotSB v1.3 port-E9 traces in the headless VM (<see cref="EclProfiles.Sotsb13"/>, scripted host) and
/// aligns the instruction streams: PC, opcode, the six flags, script id and disk byte before each instruction. Rolls
/// are searched as for Curse (<c>CotabTraceReplay</c>: the boot's RandSeed is not captured).
/// </summary>
public sealed class SotsbTraceReplay(string fixturesDir, PorGameDirectory game)
{
    private const int MaxAttempts = 20_000;
    public string FixturesDir { get; } = fixturesDir;
    public PorGameDirectory Game { get; } = game;

    private sealed class RollNeeded(ushort range) : Exception
    {
        public ushort Range { get; } = range;
    }

    private sealed class DiskSink(EclMemory memory) : IEclTraceSink
    {
        private byte _last = memory.Disk;
        public List<byte> Before { get; } = [];
        public void Step(EclTraceStep step) { Before.Add(_last); _last = memory.Disk; }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) => _last = memory.Disk;
    }

    /// <summary>
    /// The host's map reads (CALL $2DCB's view refresh, LOADFILES, the step): after an instruction, when the program's
    /// DS:89D7–89DB changed before the next one (a P: line there) and x, y and facing agree with the VM's, the wall
    /// ahead and the event byte are taken from it. No map is read; a P: line whose square differs is left alone, so a
    /// position the VM got wrong still shows as a divergence.
    /// </summary>
    private sealed class MapReads(EclMemory memory, SotsbTraceDump dump, Func<int> count) : IEclTraceSink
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
        public required DiskSink Disks { get; init; }
        public List<(ushort Range, ushort Value)> Rolls { get; } = [];
        public EclStopReason Stop { get; set; } = EclStopReason.Exit;
        public ushort? RollNeeded { get; set; }
        public string? Error { get; set; }
        public List<string> StartDiffs { get; } = [];
    }

    /// <summary>
    /// After the VM's first instruction: its three areas, disk and game modes against the dump (taken before the
    /// program's first instruction), the cells that instruction wrote left out. A difference is something the VM's area
    /// entry (or its init) did that the program did not.
    /// </summary>
    private sealed class StartCheck(EclMemory m, SotsbTraceDump dump, Attempt at) : IEclTraceSink
    {
        private bool _done;

        public void Step(EclTraceStep step)
        {
            if (_done)
                return;
            _done = true;
            var written = step.Writes.Select(w => (int)w.Address).ToHashSet();
            void Area(ReadOnlySpan<ushort> cells, int baseAddr, int words)
            {
                for (int i = 0; i < words; i++)
                {
                    var b = dump.Areas[baseAddr + (i & ~31)];
                    int k = i & 31;
                    var want = (ushort)(b[2 * k] | (b[2 * k + 1] << 8));
                    if (cells[i] != want && !written.Contains(baseAddr + i))
                        at.StartDiffs.Add($"${baseAddr + i:X4} VM {cells[i]:X} DOSBox {want:X}");
                }
            }
            Area(m.Cells4900, 0x4B00, 1024);
            Area(m.Cells6B00, 0x7C00, 1024);
            Area(m.Cells9700, 0x7A00, 512);
            if (m.Disk != dump.Disk)
                at.StartDiffs.Add($"disk VM {m.Disk} DOSBox {dump.Disk}");
            if (m.GameMode != dump.GameMode || m.PreviousGameMode != dump.PreviousGameMode)
                at.StartDiffs.Add($"DS:67E7/67E8 VM {m.GameMode}/{m.PreviousGameMode} DOSBox {dump.GameMode}/{dump.PreviousGameMode}");
        }

        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { }
    }

    private sealed class AnyDisk(PorGameDirectory dir) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => dir.LoadBlock(disk, script);
    }

    private Attempt Run(SotsbTraceScenario s, SotsbTraceDump dump, IReadOnlyList<ushort> rollPrefix)
    {
        var memory = new EclMemory(profile: EclProfiles.Sotsb13);
        var host = new ScriptedEclHost { StopWhenInputMissing = true };
        var sink = new ListTraceSink();
        var disks = new DiskSink(memory);
        var vm = new EclVm(memory, host)
        {
            Scripts = new AnyDisk(Game),
            Trace = new Tee(new Tee(sink, disks), new MapReads(memory, dump, () => sink.Steps.Count)),
        };
        var at = new Attempt { Sink = sink, Disks = disks };
        vm.Trace = new Tee(vm.Trace, new StartCheck(memory, dump, at));
        dump.ApplyTo(vm);
        host.NpcFactory = id => LoadNpc(Game, (byte)id);
        // The event byte the switch reads again: the one the program held then (P: lines), no map needed.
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
                    case SotsbStartAction:
                        // A Load (DS:67F0 set in the dump) is the VM's RunLoadedGame; the demo starts with the flag
                        // clear: the area entry alone, so the init's clears of $4C00–$4C1F / $7F79–$7F82 run.
                        at.Stop = (dump.Loading ? vm.RunLoadedGame() : vm.RunAreaEntry()).Reason;
                        break;
                    case SotsbTurnAction:
                        SotsbTraceDump.SetPosition(memory, dump.PositionAt(sink.Steps.Count));
                        break;
                    case SotsbCampAction c:
                        host.CampInterrupted.Enqueue(c.Interrupted);
                        at.Stop = vm.RunCampCommand().Last.Reason;
                        break;
                    case SotsbStepAction:
                        at.Stop = vm.RunStepCommand(mem => SotsbTraceDump.SetPosition(mem, dump.PositionAt(sink.Steps.Count))).Last.Reason;
                        break;
                    default:
                        throw new ArgumentException($"{a.GetType().Name} is not a SotSB trace action");
                }
            }
        }
        catch (RollNeeded n)
        {
            at.RollNeeded = n.Range;
        }
        return at;
    }

    /// <summary>
    /// ADDNPC's monster loader <c>tpov_00f8:22e6</c> as sotsb-party.md §3 reads it: block <paramref name="id"/> of
    /// MON1CHA.DAX (always disk 1's files) as a 0x1B7-byte record with the far pointers 0x161, 0xFB, 0x19D and 0x1A1
    /// zeroed, then the same block of MON1SPC.DAX as 9-byte effects and of MON1ITM.DAX as 0x3F-byte items (links
    /// zeroed). Null when the CHA block is missing (the program halts). A test-side stand-in: no host loader exists yet.
    /// </summary>
    internal static EclCharacter? LoadNpc(PorGameDirectory game, byte id)
    {
        byte[]? Block(string file) =>
            game.Find(file) is { } f && new GoldBox.Data.Dax.DaxFile(File.ReadAllBytes(f), file).Block(id) is { Length: > 0 } b ? b : null;
        if (Block("MON1CHA.DAX") is not { } cha)
            return null;
        var rec = new byte[EclCharacter.SotsbRecordSize];
        cha.AsSpan(0, Math.Min(cha.Length, rec.Length)).CopyTo(rec);
        foreach (int o in (int[])[0x161, 0xFB, 0x19D, 0x1A1])
            rec.AsSpan(o, 4).Clear();
        var c = new EclCharacter(rec, EclCharacter.SotsbRecordSize);
        static IEnumerable<byte[]> Chain(byte[]? block, int size, int link)
        {
            for (int k = 0; block is not null && k < block.Length; k += size)
            {
                var r = new byte[size];
                block.AsSpan(k, Math.Min(size, block.Length - k)).CopyTo(r);
                r.AsSpan(link, 4).Clear();
                yield return r;
            }
        }
        c.Effects.AddRange(Chain(Block("MON1SPC.DAX"), EclCharacter.EffectRecordSize, 5));
        c.Items.AddRange(Chain(Block("MON1ITM.DAX"), 0x3F, 0x2A));
        return c;
    }

    private static bool Same(E9TraceLine t, EclTraceStep st, byte disk) =>
        t.Pc == st.Pc && t.Op == st.Op && t.Flags == E9TraceLine.PackFlags(st.FlagsIn)
        && (t.Script < 0 || t.Script == st.Script) && (t.Disk < 0 || t.Disk == disk);

    /// <summary>One replay with the given rolls, described at its first difference (for diagnosing a scenario).</summary>
    public string Probe(SotsbTraceScenario s, params ushort[] rolls)
    {
        var dump = SotsbTraceDump.Read(s.TraceFiles.Select(f => Path.Combine(FixturesDir, f)));
        var at = Run(s, dump, rolls);
        int n = 0;
        while (n < at.Sink.Steps.Count && n < dump.Lines.Count && Same(dump.Lines[n], at.Sink.Steps[n], at.Disks.Before[n]))
            n++;
        return $"stop {at.Stop}, roll needed {at.RollNeeded}: " + Describe(dump.Lines, at.Sink.Steps, at.Disks.Before, n);
    }

    public CaptureReport Compare(SotsbTraceScenario s)
    {
        var dump = SotsbTraceDump.Read(s.TraceFiles.Select(f => Path.Combine(FixturesDir, f)));
        var trace = dump.Lines;
        int attempts = 0;
        (Attempt At, int Matched)? best = null;

        int Matched(Attempt at, out bool mismatch)
        {
            int n = 0;
            mismatch = false;
            foreach (var st in at.Sink.Steps)
            {
                if (n >= trace.Count || !Same(trace[n], st, at.Disks.Before[n]))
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
            rep.FirstDivergence = Describe(trace, bestAt.Sink.Steps, bestAt.Disks.Before, matched);
            rep.Divergences.Add(rep.FirstDivergence);
            if (s.Why is not null)
                rep.Notes.Add("expected: " + s.Why);
        }
        return rep;
    }

    private static string Describe(List<E9TraceLine> trace, List<EclTraceStep> steps, List<byte> disks, int n)
    {
        var sb = new StringBuilder();
        static string T(E9TraceLine t) => $"{t.Pc:X4} {t.Op:X2} {t.FlagString} s{t.Script} d{t.Disk}";
        string V(int i) =>
            $"{steps[i].Pc:X4} {steps[i].Op:X2} {JsonlTraceWriter.FlagString(steps[i].FlagsIn)} s{steps[i].Script} d{disks[i]} {EclOpcodes.Name(steps[i].Op)}";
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
        if (n < steps.Count)
        {
            foreach (var h in steps[n].HostCalls)
                sb.Append("\n    VM host call: ").Append(h.Name).Append(' ').Append(string.Join(" ", h.Args));
            foreach (var d in steps[n].Diagnostics)
                sb.Append("\n    VM diagnostic: ").Append(d);
        }
        else if (steps.Count > 0)
        {
            foreach (var h in steps[^1].HostCalls)
                sb.Append("\n    VM last host call: ").Append(h.Name).Append(' ').Append(string.Join(" ", h.Args));
            foreach (var d in steps[^1].Diagnostics)
                sb.Append("\n    VM last diagnostic: ").Append(d);
        }
        return sb.ToString();
    }
}

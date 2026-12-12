using System.Globalization;
using System.Text;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Data.Cotab.Dosbox;

/// <summary>
/// A forward-step key in Curse's command loop (cotab-ecl.md section 7): vector 0, then the program's step to
/// (<see cref="X"/>, <see cref="Y"/>, <see cref="Facing"/>) (the square seen on screen after the key; the step itself
/// is program code), then vector 1. A refused step gives the square the party stood on. The wall ahead and the event
/// byte come from the current map (<c>GEO&lt;disk&gt;</c> block $4BC5). <see cref="LeavesMap"/> sets the edge cell
/// $7ED5 before vector 0. The command loop is the engine's (<see cref="EclVm.RunStepCommand"/>). Curse's step
/// (<c>tpov_0099:0b80</c>) and edge rule (<c>:0765</c>, <see cref="EclVm.ForwardKey"/>) are read (cotab-ecl.md section 7); the
/// scenario still gives the square and the edge, as the trace shows them.
/// </summary>
public sealed record CotabStepAction(byte X, byte Y, byte Facing, bool LeavesMap = false) : CaptureAction;

/// <summary>A turn: the program changes the facing only (no vector runs).</summary>
public sealed record CotabTurnAction(byte Facing) : CaptureAction;

/// <summary>
/// The camp key (Encamp) through the engine's command loop (<see cref="EclVm.RunCampCommand"/>): vector 2, the camp
/// (program code: <see cref="Interrupted"/> says whether a rest was interrupted), then vector 3 when it was. A NEWECL
/// there is followed as <c>tpov_003c:3758</c> does: at the next key (cotab-ecl.md section 7).
/// </summary>
public sealed record CotabCampAction(bool Interrupted) : CaptureAction;

/// <summary>A Curse golden trace: the save it starts from, the player's inputs and the E9 trace files.</summary>
/// <param name="Name">Scenario name (the fixture folder).</param>
/// <param name="Input">What the player did, for the report.</param>
/// <param name="Save">Save file: the fixture's <c>saves/</c> first, then the game folder (and its <c>SAVE</c> folder).</param>
/// <param name="Actions">Load, answers, steps and vectors in the order the player gave them.</param>
/// <param name="TraceFiles">Fixture-relative E9 traces, concatenated.</param>
/// <param name="ExpectedMatch">Lines the VM is known to follow (a host-owned opcode ends the replay there, G6), or
/// null when the whole trace must match.</param>
/// <param name="Why">Why the replay stops early, when it does.</param>
/// <param name="Encounters">Run the encounter opcodes (ENCMENU …) in the game-side <see cref="EncounterHost"/>, its
/// menu answers taken from the scenario's <see cref="AnswersAction"/> queue (menu indices), as the PoR replay does.</param>
public sealed record CotabTraceScenario(
    string Name,
    string Input,
    string Save,
    IReadOnlyList<CaptureAction> Actions,
    IReadOnlyList<string> TraceFiles,
    int? ExpectedMatch = null,
    string? Why = null,
    bool Encounters = false);

/// <summary>
/// Replays Curse v1.3 port-E9 traces (<c>tools/dosbox/ecltrace_cotab.s</c>, lines <c>E pppp oo ff ss dd</c>) in the
/// headless VM with the profile <c>ecl-cotab-1.3</c> and the scripted host, and aligns the VM's instruction stream
/// with the trace: PC, opcode, the six flags before each instruction, the running script id and the disk. The boot's
/// RandSeed is not captured, so each roll is searched as for PoR (docs/re/dosbox-trace-method.md "Comparing a
/// headless VM against a capture"). Holds no game data.
/// </summary>
public sealed class CotabTraceReplay(string fixturesDir, PorGameDirectory game)
{
    private const int MaxAttempts = 20_000;
    public string FixturesDir { get; } = fixturesDir;
    public PorGameDirectory Game { get; } = game;
    private static EclProfile P => EclProfiles.Cotab13;

    /// <summary>When set, the chosen replay writes its JSONL trace here.</summary>
    public TextWriter? TraceOut { get; set; }

    /// <summary>
    /// Wires the VM before each run (e.g. GoldBox.Characters <c>CotabVmHooks.Attach</c> for ADDNPC's recalculations,
    /// which this project cannot reference). Null: the recalculations are skipped with a diagnostic.
    /// </summary>
    public Action<EclVm>? ConfigureVm { get; set; }

    private sealed class RollNeeded(ushort range) : Exception
    {
        public ushort Range { get; } = range;
    }

    /// <summary>
    /// The disk byte (DS:5C08) before each step, as the E9 line shows it. <see cref="EclTraceStep.Disk"/> is the disk
    /// the running script came from, which differs between a write to $7F12 and the NEWECL that follows.
    /// </summary>
    private sealed class DiskSink(EclMemory memory) : IEclTraceSink
    {
        private byte _last = memory.Disk;
        public List<byte> Before { get; } = [];
        public void Step(EclTraceStep step) { Before.Add(_last); _last = memory.Disk; }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) => _last = memory.Disk;
    }

    private sealed class Attempt
    {
        public required ListTraceSink Sink { get; init; }
        public required DiskSink Disks { get; init; }
        public List<(ushort Range, ushort Value)> Rolls { get; } = [];
        public List<string> Notes { get; } = [];
        public EclStopReason Stop { get; set; } = EclStopReason.Exit;
        public ushort? RollNeeded { get; set; }
    }

    private sealed class AnyDisk(PorGameDirectory dir) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => dir.LoadBlock(disk, script);
    }

    /// <summary>A save file by name: fixture <c>saves/</c>, the game folder, then its <c>SAVE</c> folder.</summary>
    public string FindSave(string file)
    {
        foreach (var d in new[] { Path.Combine(FixturesDir, "saves"), Game.Root, Path.Combine(Game.Root, "SAVE") })
        {
            var p = Path.Combine(d, file);
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException($"save {file} not in {FixturesDir}/saves or {Game.Root}");
    }

    /// <summary>
    /// Loads a 13,149-byte save into the VM with <see cref="CotabSaveGame.ApplyTo(EclVm, Func{string, byte[]?})"/>,
    /// the member files taken from beside the save, else the game folder, else its <c>SAVE</c> folder. Returns whether
    /// the program's Load reads the map $4BC5 (<see cref="CotabSaveGame.Load"/>).
    /// </summary>
    public static bool ApplySave(EclVm vm, string path, string gameRoot)
    {
        var save = CotabSaveGame.Open(path);
        string saveDir = Path.GetDirectoryName(path)!;
        byte[]? Read(string name) =>
            new[] { saveDir, gameRoot, Path.Combine(gameRoot, "SAVE") }.Select(d => Path.Combine(d, name))
                .FirstOrDefault(File.Exists) is { } f ? File.ReadAllBytes(f) : null;
        return save.ApplyTo(vm, Read).ReadsMap;
    }

    private Core.Explore.AreaMap? Map(EclMemory m) => Game.LoadMap(m.Disk, m.Read(0x4BC5));

    private Attempt Run(CotabTraceScenario s, IReadOnlyList<ushort> rollPrefix, IEclTraceSink? extraSink = null)
    {
        var memory = new EclMemory(profile: P);
        var host = new ScriptedEclHost { StopWhenInputMissing = true };
        var sink = new ListTraceSink();
        var disks = new DiskSink(memory);
        IEclTraceSink all = new Tee(sink, disks);
        IEclHost vmHost = host;
        Core.Game.EncounterHost? encounter = null;
        if (s.Encounters)
            vmHost = encounter = new Core.Game.EncounterHost(memory, host,
                new Core.Game.ScriptedEncounterUi(host.MenuChoices) { StopWhenInputMissing = true },
                new Core.Game.RecordingCombatRunner());
        var vm = new EclVm(memory, vmHost) { Scripts = new AnyDisk(Game), Trace = extraSink is null ? all : new Tee(all, extraSink) };
        if (encounter is not null)
        {
            encounter.Vm = vm;
            encounter.CurrentBlock = () => vm.CurrentScript;
        }
        host.NpcFactory = id => Module.Cotab.CotabNpcLoader.Load(
            name => Game.Find(name) is { } f ? File.ReadAllBytes(f) : null, memory.Disk, (byte)id);
        ConfigureVm?.Invoke(vm);
        var at = new Attempt { Sink = sink, Disks = disks };
        Core.Explore.AreaMap? map = null;
        host.MapLoaded = _ =>
        {
            map = Map(memory) ?? map;
            if (encounter is not null && map is not null)
                encounter.Map = new Core.Game.MapPlanes(map.PlanesArray);
        };
        vm.ScriptSwitchEventByte = afterInit =>
        {
            if (afterInit)
                map = Map(memory) ?? map;
            // No map read yet (a save whose Load skipped the map): the map buffer holds what was there before (rule
            // (b), a test tool's stale buffer); the traces (mapless_35) show an event byte with bit 7 clear there, so 0 is used.
            return map is null ? (byte)0 : (byte)map.Event(memory.Position.X, memory.Position.Y);
        };
        int next = 0;
        host.RandomOverride = range =>
        {
            if (next >= rollPrefix.Count)
                throw new RollNeeded(range);
            var v = rollPrefix[next++];
            at.Rolls.Add((range, v));
            return v;
        };

        EclStopReason Follow(EclRunResult r)
        {
            if (vm.ScriptChanged)
                r = vm.FollowScriptChanges();
            return r.Reason;
        }

        try
        {
            foreach (var a in s.Actions)
            {
                // The game-side host's map (the view distance, CALL $2E10's event byte): the one the replay holds.
                if (encounter is not null && map is not null)
                    encounter.Map = new Core.Game.MapPlanes(map.PlanesArray);
                switch (a)
                {
                    case LoadSaveAction l:
                        map = ApplySave(vm, FindSave(l.SaveFile), Game.Root) ? Map(memory) : null;
                        at.Stop = vm.RunLoadedGame().Reason;
                        break;
                    case AnswersAction ans:
                        foreach (var c in ans.Choices)
                            host.MenuChoices.Enqueue(c);
                        break;
                    case RunVectorAction rv:
                        if (rv.Vector is 0 or 1)
                            vm.CommandRead();
                        at.Stop = Follow(vm.RunVector(rv.Vector));
                        break;
                    case CotabCampAction c:
                        host.CampInterrupted.Enqueue(c.Interrupted);
                        at.Stop = vm.RunCampCommand().Last.Reason;
                        break;
                    case CotabTurnAction t:
                        memory.Position.Facing = t.Facing;
                        if (map is not null)
                            memory.Position.WallAhead = (byte)map.Wall(memory.Position.X, memory.Position.Y, t.Facing);
                        break;
                    case CotabStepAction st:
                    {
                        // The engine's command-loop step (EclVm.RunStepCommand): edge cell, vector 0, no step after a
                        // NEWECL, $4BF0 / $4BF1, the step to the square seen after the key, vector 1.
                        var res = vm.RunStepCommand(mem =>
                        {
                            mem.Position.X = st.X;
                            mem.Position.Y = st.Y;
                            mem.Position.Facing = st.Facing;
                            // The map in memory (none after a Load that skipped it: walls and events read 0, rule (b) stale
                            // buffer of the trace tool).
                            mem.Position.WallAhead = (byte)(map?.Wall(st.X, st.Y, st.Facing) ?? 0);
                            mem.Position.EventByte = (byte)(map?.Event(st.X, st.Y) ?? 0);
                        }, st.LeavesMap); // $7ED5 from the trace (the rule: EclVm.ForwardKey)
                        at.Stop = res.Last.Reason;
                        break;
                    }
                    default:
                        throw new ArgumentException($"{a.GetType().Name} is not a Curse trace action");
                }
                if (at.Stop is not (EclStopReason.Exit or EclStopReason.NewScript))
                    break; // the game waits (or the VM failed): later inputs do not apply
            }
        }
        catch (RollNeeded n)
        {
            at.RollNeeded = n.Range;
        }
        return at;
    }

    private static bool Same(E9TraceLine t, EclTraceStep st, byte disk) =>
        t.Pc == st.Pc && t.Op == st.Op && t.Flags == E9TraceLine.PackFlags(st.FlagsIn)
        && (t.Script < 0 || t.Script == st.Script) && (t.Disk < 0 || t.Disk == disk);

    /// <summary>Replays one scenario and aligns it with its trace.</summary>
    public CaptureReport Compare(CotabTraceScenario s)
    {
        var trace = s.TraceFiles.SelectMany(f => E9TraceLine.ReadFile(Path.Combine(FixturesDir, f))).ToList();
        int attempts = 0;
        (List<ushort> Prefix, Attempt At, int Matched)? best = null;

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
            var at = Run(s, prefix);
            int n = Matched(at, out bool mismatch);
            if (best is null || n > best.Value.Matched)
                best = (new List<ushort>(prefix), at, n);
            if (mismatch)
                return false;
            if (at.RollNeeded is not { } range)
                return n == trace.Count;
            for (ushort v = 0; v < range; v++)
            {
                prefix.Add(v);
                var probe = Run(s, prefix);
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
        var (bestPrefix, bestAt, matched) = best!.Value;
        var rep = new CaptureReport
        {
            Name = s.Name,
            VmSteps = bestAt.Sink.Steps.Count,
            StopReason = bestAt.RollNeeded is { } rn ? $"needs a roll (range {rn})" : bestAt.Stop.ToString(),
            TraceMatched = matched,
            TraceTotal = trace.Count,
            Outcome = found ? CaptureOutcome.Match : CaptureOutcome.Diverged,
        };
        rep.Notes.AddRange(bestAt.Notes);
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
        if (TraceOut is not null)
            Run(s, bestPrefix, new JsonlTraceWriter(TraceOut));
        return rep;
    }

    private static string Describe(List<E9TraceLine> trace, List<EclTraceStep> steps, List<byte> disks, int n)
    {
        var sb = new StringBuilder();
        static string T(E9TraceLine t) => $"{t.Pc:X4} {t.Op:X2} {t.FlagString} s{t.Script} d{t.Disk}";
        string V(EclTraceStep v) =>
            $"{v.Pc:X4} {v.Op:X2} {JsonlTraceWriter.FlagString(v.FlagsIn)} s{v.Script} d{disks[steps.IndexOf(v)]} {EclOpcodes.Name(v.Op)}";
        if (n < steps.Count && n < trace.Count)
            sb.Append(CultureInfo.InvariantCulture, $"instruction {n}: VM {V(steps[n])}, DOSBox {T(trace[n])}");
        else if (n >= steps.Count)
            sb.Append(CultureInfo.InvariantCulture,
                $"VM stopped after {steps.Count} instructions; DOSBox continues with {(n < trace.Count ? T(trace[n]) : "(end)")}");
        else
            sb.Append(CultureInfo.InvariantCulture, $"trace ends after {trace.Count} instructions; VM continues at {steps[n].Pc:X4}");
        sb.Append("; context:");
        for (int i = Math.Max(0, n - 5); i <= n + 3; i++)
        {
            string t = i < trace.Count ? T(trace[i]) : "-";
            string v = i < steps.Count ? V(steps[i]) : "-";
            sb.Append(CultureInfo.InvariantCulture, $"\n    {(i == n ? ">" : " ")}{i,4}  DOSBox {t,-26} VM {v}");
        }
        if (n < steps.Count)
        {
            foreach (var h in steps[n].HostCalls)
                sb.Append("\n    VM host call: ").Append(h.Name).Append(' ').Append(string.Join(" ", h.Args));
            foreach (var d in steps[n].Diagnostics)
                sb.Append("\n    VM diagnostic: ").Append(d);
        }
        return sb.ToString();
    }

    private sealed class Tee(IEclTraceSink a, IEclTraceSink b) : IEclTraceSink
    {
        public void Step(EclTraceStep step) { a.Step(step); b.Step(step); }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields) { a.Event(kind, fields); b.Event(kind, fields); }
    }
}

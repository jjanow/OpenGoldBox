using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// A cover walk of one stitched area (docs/automap.md "Cover walks"): the real area loop, with the automap session's
/// tracker recording as in the Client, is walked by key commands (Up, Left, Right) through every state reachable from
/// the entries, so the area's big map ends up whole; then the Client's own EXPORT PNG writes it.
/// <para>
/// Nothing is written into the game's memory: the walk learns the moves as it makes them (state = script, map, square,
/// facing and the area's cells) and routes over the moves learned to the nearest state with a command not tried yet. A
/// command that leaves the area (another script or key, the party gone, a pair outside the big map) is marked and the
/// entry is loaded again. The host answers every menu with its default and no random encounter is rolled
/// (Random(n) = n − 1); fights are recorded, not fought.
/// </para>
/// </summary>
public sealed class AutomapCover
{
    /// <summary>A way in: a save, the menu answers queued before its entry runs, cells written after it (story flags
    /// that open a gate, e.g. a barricade's guards not yet alerted) and keys pressed then. <paramref name="Prepare"/>
    /// runs after the game's entry (the open delegate calls it), e.g. to run a script's init again for another of its
    /// entries.</summary>
    public sealed record Entry(string Save, IReadOnlyList<ushort>? Menu = null, string Keys = "",
        IReadOnlyList<(ushort Cell, byte Value)>? Cells = null, Action<PorGame>? Prepare = null);

    /// <summary>What a walk found.</summary>
    public sealed record Result(int Area, int States, int Commands, int Reloads, int Visited, int Seen,
        IReadOnlyList<string> Log, IReadOnlyList<string> FaceChanges, bool Complete);

    private readonly Func<ScriptedEclHost, RecordingCombatRunner, Entry, PorGame> _open;
    private readonly AutomapSession _session;
    private readonly ushort[] _extraCells;

    /// <param name="open">Loads an entry's save with a player made of the host and combat runner given, runs the game's
    /// entry, then the entry's <see cref="Entry.Prepare"/>.</param>
    /// <param name="session">The automap session whose tracker records (its state keeps every walk's areas).</param>
    /// <param name="extraCells">Cells besides the profile's pair, turn and level cells that pick the scripts' tables.</param>
    public AutomapCover(Func<ScriptedEclHost, RecordingCombatRunner, Entry, PorGame> open, AutomapSession session,
        params ushort[] extraCells)
    {
        _open = open;
        _session = session;
        _extraCells = extraCells;
    }

    /// <summary>The game walked last (in the area when the walk ends, unless no entry reached it).</summary>
    public PorGame? Game { get; private set; }

    /// <summary>States per small square and area cells (pair left out) at most: bounds the scripts' endless loops
    /// (Curse's destination-0 doors move the pair on every lap); null = no bound.</summary>
    public int? FoldLimit { get; init; }

    /// <summary>Debug: called after every command with a line naming the big squares it first stood on and the pair.</summary>
    public Action<string>? Trace { get; init; }

    /// <summary>Every member's hit points set to 255 at each load, so a damaging square (bad air) does not end the walk.</summary>
    public bool Hardy { get; init; }

    /// <summary>Commands at most.</summary>
    public int MaxCommands { get; init; } = 400_000;

    private static readonly AreaCommand[] Commands = [AreaCommand.Forward, AreaCommand.TurnLeft, AreaCommand.TurnRight];

    private readonly record struct Key(int Script, int Map, int X, int Y, int F, long Cells, long Fold);

    private sealed class Node
    {
        public readonly Key?[] To = new Key?[3];   // null: not tried
        public readonly bool[] Tried = new bool[3];
        public readonly bool[] Leaves = new bool[3];
    }

    /// <summary>Commands after which the pair had moved but the square had not (see the log's "drift" lines).</summary>
    public int Drifts { get; private set; }

    private readonly List<string> _events = [];
    private ScriptedEclHost? _host;
    private RecordingCombatRunner? _combat;

    /// <summary>A move the walk does not make (from square, to square), learnt in a first pass and avoided in the next:
    /// e.g. Curse's doors to destination 0, after which the pair runs on without end. Null: none.</summary>
    public Func<(int X, int Y), (int X, int Y), bool>? Avoid { get; init; }

    private readonly HashSet<(Key, int)> _bad = [];

    /// <summary>
    /// Walks <paramref name="area"/> from <paramref name="entries"/> until nothing is left to try. A pass that finds a
    /// move to avoid (a drift, <see cref="Avoid"/>) has already recorded where it led: the session's automap is cleared
    /// and the walk runs again without those moves (at most three passes).
    /// </summary>
    public Result Walk(int area, IReadOnlyList<Entry> entries)
    {
        var all = new List<string>();
        for (int pass = 1; ; pass++)
        {
            int bad = _bad.Count;
            var r = Pass(area, entries);
            all.AddRange(r.Log.Select(l => $"pass {pass}: {l}"));
            if (_bad.Count == bad || pass == 3)
                return r with { Log = all };
            _session.State.Clear();
            Drifts = 0;
        }
    }

    private Result Pass(int area, IReadOnlyList<Entry> entries)
    {
        var nodes = new Dictionary<Key, Node>();
        var starts = new Key?[entries.Count];
        var folds = new Dictionary<(int, int, int, int, long), HashSet<long>>();
        var faces = new Dictionary<(int, int), int[]>();
        var log = new List<string>();
        var changes = new List<string>();
        int commands = 0, reloads = 0, sinceProgress = 0;
        Key? here = null;

        Key? Load(int i)
        {
            reloads++;
            var e = entries[i];
            _host = new ScriptedEclHost { RandomOverride = r => (ushort)Math.Max(0, r - 1) };
            foreach (var m in e.Menu ?? [])
                _host.MenuChoices.Enqueue(m);
            _combat = new RecordingCombatRunner();
            Game = _open(_host, _combat, e);
            _session.Tracker.State.PairFix = default; // a fresh start: no slip carried over from the last game
            _session.Tracker.Attach(Game.Loop);
            foreach (var (cell, value) in e.Cells ?? [])
                Game.Memory.Write(cell, value);
            if (Hardy && Game.Memory.Party is { } party)
                foreach (var member in party.Members)
                    member[CreatureField.Hp] = 255;
            if (Trace is not null)
            {
                var g = Game;
                void Ev(string name)
                {
                    var pr = g.Vm.Profile.AreaLoop.StitchedPair!;
                    var pp = g.Memory.Position;
                    _events.Add($"  @{name} script {g.Vm.CurrentScript} {pp.X},{pp.Y} f{pp.Facing} pair {g.Memory.Read(pr.X) & 0xFF},{g.Memory.Read(pr.Y) & 0xFF} 3d {g.Loop.InView3D}");
                }
                g.Loop.Redrawn += () => Ev("Redrawn");
                g.Loop.ViewDrawn += () => Ev("ViewDrawn");
                g.Loop.StepEnded += () => Ev("StepEnded");
                g.Vm.ScriptSwitchRedrawn += () => Ev("ScriptSwitchRedrawn");
            }
            foreach (char k in e.Keys)
                Game.Loop.Execute(k switch { 'U' => AreaCommand.Forward, 'L' => AreaCommand.TurnLeft, _ => AreaCommand.TurnRight });
            _session.Tracker.RecordNow();
            var key = KeyHere(area);
            if (key is null)
                log.Add($"entry {i} ({Path.GetFileName(e.Save)}): not in the area");
            starts[i] = key;
            return key;
        }

        bool Allowed(Key k)
        {
            if (FoldLimit is not { } limit)
                return true;
            var group = (k.Script, k.Map, k.X, k.Y, k.Fold);
            if (!folds.TryGetValue(group, out var set))
                folds[group] = set = [];
            long pairCells = k.Cells & 0xFFFF;
            if (set.Contains(pairCells) || set.Count < limit)
            {
                set.Add(pairCells);
                return true;
            }
            return false;
        }

        Node NodeOf(Key k)
        {
            if (!nodes.TryGetValue(k, out var n))
            {
                nodes[k] = n = new Node();
                sinceProgress = 0;
                if (!Allowed(k))
                    for (int c = 0; c < 3; c++)
                        (n.Tried[c], n.Leaves[c]) = (true, true); // folded: not walked on
            }
            return n;
        }

        // A path over learned moves from k to the nearest state with a command not tried: the commands, or null.
        List<int>? Plan(Key from)
        {
            var back = new Dictionary<Key, (Key From, int C)>();
            var q = new Queue<Key>();
            q.Enqueue(from);
            back[from] = (from, -1);
            while (q.Count > 0)
            {
                var k = q.Dequeue();
                var n = NodeOf(k);
                if (Array.IndexOf(n.Tried, false) >= 0)
                {
                    var path = new List<int>();
                    for (var at = k; !at.Equals(from); at = back[at].From)
                        path.Add(back[at].C);
                    path.Reverse();
                    return path;
                }
                for (int c = 0; c < 3; c++)
                    if (n.To[c] is { } t && !n.Leaves[c] && back.TryAdd(t, (k, c)))
                        q.Enqueue(t);
            }
            return null;
        }

        void CheckFaces()
        {
            if (_session.Tracker.StitchedParty is not var (a, bx, by, _) || a != area
                || _session.State.Stitched(area) is not { } r)
                return;
            int[] f = [(int)r.Face(bx, by, 0), (int)r.Face(bx, by, 2), (int)r.Face(bx, by, 4), (int)r.Face(bx, by, 6)];
            if (!faces.TryGetValue((bx, by), out var was))
                faces[(bx, by)] = f;
            else if (!was.SequenceEqual(f) && changes.Count < 200)
            {
                var p = Game!.Memory.Position;
                changes.Add($"{bx},{by}: faces {string.Join("", was)} -> {string.Join("", f)} (stood on from {p.X},{p.Y} script {Game.Vm.CurrentScript})");
                faces[(bx, by)] = f;
            }
        }

        bool complete = false;
        while (commands < MaxCommands && sinceProgress < 50_000)
        {
            if (here is null)
            {
                // Pick an entry: one not loaded yet, else one from which something is left to try.
                int pick = -1;
                for (int i = 0; i < entries.Count && pick < 0; i++)
                    if (starts[i] is null && !log.Exists(l => l.StartsWith($"entry {i} ", StringComparison.Ordinal)))
                        pick = i;
                for (int i = 0; i < entries.Count && pick < 0; i++)
                    if (starts[i] is { } s && Plan(s) is not null)
                        pick = i;
                if (pick < 0)
                {
                    complete = true;
                    break;
                }
                here = Load(pick);
                if (here is { } h0)
                {
                    NodeOf(h0);
                    CheckFaces();
                }
                continue;
            }
            var plan = Plan(here.Value);
            if (plan is null)
            {
                here = null;
                continue;
            }
            // Walk the plan, then try the first untried command there.
            var node = NodeOf(here.Value);
            bool diverged = false;
            foreach (int c in plan)
            {
                var expect = node.To[c];
                var (next, _) = Do(here.Value, node, c);
                commands++;
                sinceProgress++;
                if (next is null)
                {
                    here = null;
                    diverged = true;
                    break;
                }
                here = next;
                node = NodeOf(next.Value);
                if (!next.Equals(expect))
                {
                    diverged = true;
                    break;
                }
            }
            if (diverged || here is null)
                continue;
            int untried = Array.IndexOf(node.Tried, false);
            var (to, leaves) = Do(here.Value, node, untried);
            commands++;
            sinceProgress = 0;
            here = to;
            if (to is { } t2)
                NodeOf(t2);
            _ = leaves;
        }

        (Key? To, bool Leaves) Do(Key from, Node n, int c)
        {
            var cmd = Commands[c];
            if (_bad.Contains((from, c)))
            {
                n.Tried[c] = n.Leaves[c] = true;
                return (from, false);
            }
            int fights = _combat!.Calls.Count, calls = _host!.Calls.Count;
            bool[]? before = Trace is null ? null : VisitedNow(area);
            _events.Clear();
            Game!.Loop.Execute(cmd);
            if (before is not null && VisitedNow(area) is var after)
            {
                var fresh = Enumerable.Range(0, after.Length).Where(i => after[i] && !before[i])
                    .Select(i => $"{i % AutomapStitchedRecord.Size},{i / AutomapStitchedRecord.Size}").ToList();
                if (fresh.Count > 0 || cmd == AreaCommand.Forward)
                {
                    var rules = Game.Vm.Profile.AreaLoop.StitchedPair!;
                    var p = Game.Memory.Position;
                    Trace!($"{from.X},{from.Y} f{from.F} pair {from.Cells & 0xFF},{(from.Cells >> 8) & 0xFF} cells {from.Fold:X} {cmd} -> {p.X},{p.Y} f{p.Facing} " +
                           $"pair {Game.Memory.Read(rules.X) & 0xFF},{Game.Memory.Read(rules.Y) & 0xFF} script {Game.Vm.CurrentScript}: new {string.Join(" ", fresh)}");
                    if (Game.Vm.CurrentScript != from.Script || (p.X == from.X && p.Y == from.Y && cmd == AreaCommand.Forward))
                        _events.ForEach(Trace);
                }
            }
            var to = Game.Loop.Defeated ? null : KeyHere(area);
            bool drift = false;
            // The square kept but the pair moved (an event put the party back on its old square after the step routine
            // counted the step, e.g. block 80's remorhaz): the pair is a square off from here on. Not walked on.
            if (to is { } d && cmd == AreaCommand.Forward && d.X == from.X && d.Y == from.Y && d.Map == from.Map
                && (d.Cells & 0xFFFF) != (from.Cells & 0xFFFF))
            {
                if (log.Count < 400)
                    log.Add($"drift at {from.X},{from.Y} f{from.F} (script {from.Script}): pair {from.Cells & 0xFF},{(from.Cells >> 8) & 0xFF} -> " +
                            $"{d.Cells & 0xFF},{(d.Cells >> 8) & 0xFF} on the same square");
                Drifts++;
                drift = true;
                to = null;
                _bad.Add((from, c));
            }
            else if (to is { } a && Avoid?.Invoke((from.X, from.Y), (a.X, a.Y)) == true)
            {
                if (log.Count < 400)
                    log.Add($"avoided {from.X},{from.Y} f{from.F} {cmd} -> {a.X},{a.Y} (script {from.Script})");
                drift = true;
                to = null;
                _bad.Add((from, c));
            }
            n.Tried[c] = true;
            n.Leaves[c] = to is null;
            n.To[c] = to;
            if (to is { } same && same.Equals(from) && cmd == AreaCommand.Forward && _host.Calls.Count > calls && log.Count < 400)
                log.Add($"bounced at {from.X},{from.Y} f{from.F} (script {from.Script}): {string.Join(" | ", _host.Calls.Skip(calls).Take(12))}");
            if (_combat.Calls.Count > fights && log.Count < 400)
                log.Add($"fight at {from.X},{from.Y} {cmd} (script {from.Script}): {string.Join(", ", _combat.Calls.Skip(fights))}");
            if (to is null && !drift && log.Count < 400)
            {
                var p = Game.Memory.Position;
                log.Add($"left at {from.X},{from.Y} f{from.F} {cmd} (script {from.Script}) -> script {Game.Vm.CurrentScript} {p.X},{p.Y}" +
                        (Game.Loop.Defeated ? " (ended: " + string.Join(" | ", _host.Calls.Skip(calls).TakeLast(8)) + ")" : ""));
            }
            else if (cmd == AreaCommand.Forward)
                CheckFaces();
            return (to, to is null);
        }

        // End inside the area if the last command left it.
        if (Game is null || KeyHere(area) is null)
            for (int i = 0; i < entries.Count && (Game is null || KeyHere(area) is null); i++)
                Load(i);
        _session.Tracker.RecordNow();
        var rec = _session.State.Stitched(area);
        int visited = 0, seen = 0;
        if (rec is not null)
            for (int y = 0; y < AutomapStitchedRecord.Size; y++)
                for (int x = 0; x < AutomapStitchedRecord.Size; x++)
                {
                    visited += rec.Visited(x, y) ? 1 : 0;
                    seen += rec.Seen(x, y) ? 1 : 0;
                }
        return new Result(area, nodes.Count, commands, reloads, visited, seen, log, changes, complete);
    }

    private bool[] VisitedNow(int area)
    {
        var v = new bool[AutomapStitchedRecord.Squares];
        if (_session.State.Stitched(area) is { } r)
            for (int i = 0; i < v.Length; i++)
                v[i] = r.Visited(i % AutomapStitchedRecord.Size, i / AutomapStitchedRecord.Size);
        return v;
    }

    /// <summary>The walk's state now, or null when the party is not on <paramref name="area"/>'s big map.</summary>
    private Key? KeyHere(int area)
    {
        var g = Game!;
        if (!g.Loop.InView3D || g.Loop.Map is not { } map || _session.Tracker.StitchedParty is not { } party || party.Area != area)
            return null;
        var rules = g.Vm.Profile.AreaLoop;
        var m = g.Memory;
        long cells = 0, fold = 0;
        if (rules.StitchedPair is { } pair)
        {
            // The pair as the automap places it (corrected for the scripts' slips, StitchedAnchors).
            var (fx, fy) = _session.Tracker.PairFix;
            cells = StitchPlacement.Wrap((m.Read(pair.X) & 0xFF) + fx) | StitchPlacement.Wrap((m.Read(pair.Y) & 0xFF) + fy) << 8;
            if (pair.Turn is { } t)
                fold = m.Read(t) & 0xFF;
        }
        int shift = 8;
        if (rules.StitchedLevels?.GetValueOrDefault(g.Vm.CurrentScript) is { } level)
        {
            fold |= (long)(m.Read(level.Cell) & 0xFF) << shift;
            shift += 8;
            if (level.SubCell is { } sub)
            {
                fold |= (long)(m.Read(sub) & 0xFF) << shift;
                shift += 8;
            }
        }
        foreach (var c in _extraCells)
        {
            fold |= (long)(m.Read(c) & 0xFF) << shift;
            shift = Math.Min(shift + 8, 56);
        }
        var p = m.Position;
        return new Key(g.Vm.CurrentScript, map.Id, p.X, p.Y, p.Facing, cells | fold << 16, fold);
    }
}

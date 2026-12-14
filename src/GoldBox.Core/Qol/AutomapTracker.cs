using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>
/// Records the squares the party sees into an <see cref="AutomapState"/> as it explores (docs/automap.md "Recording"):
/// it listens to the area loop's own redraw events, which the program's moves raise anyway, so the explore loop is not
/// changed. A step and the redraws of a command (<see cref="AreaLoop.Redrawn"/>), a turn or the area map toggle
/// (<see cref="AreaLoop.ViewDrawn"/>), the end of a step command (<see cref="AreaLoop.StepEnded"/>) and a script switch's redraw (<see cref="EclVm.ScriptSwitchRedrawn"/>) record
/// the party's square, only while the 3D view is up with a map in memory (<see cref="AreaLoop.InView3D"/>). A map load
/// alone records nothing (the position is set after LOADFILES). Runs on the logic thread.
/// </summary>
public sealed class AutomapTracker(AutomapState state, Func<bool> enabled)
{
    private AreaLoop? _loop;
    private EclVm? _vm;

    public AutomapState State => state;

    /// <summary>The loop recorded now, or null.</summary>
    public AreaLoop? Loop => _loop;

    /// <summary>Follows <paramref name="loop"/> (a new game's), leaving the one before. The same loop again does nothing.</summary>
    public void Attach(AreaLoop loop)
    {
        if (ReferenceEquals(loop, _loop))
            return;
        Detach();
        _loop = loop;
        _vm = loop.Vm;
        loop.Redrawn += RecordNow;
        loop.ViewDrawn += RecordNow;
        loop.StepEnded += RecordNow;
        _vm.ScriptSwitchRedrawn += RecordNow;
    }

    public void Detach()
    {
        if (_loop is { } l)
        {
            l.Redrawn -= RecordNow;
            l.ViewDrawn -= RecordNow;
            l.StepEnded -= RecordNow;
        }
        if (_vm is { } vm)
            vm.ScriptSwitchRedrawn -= RecordNow;
        _loop = null;
        _vm = null;
        _last = null;
        _stagedScript = -1;
        _staged.Clear();
    }

    /// <summary>Records the party's square now (also called when the automap opens). In a stitched area the square
    /// goes onto the area's big map (<see cref="AutomapState.RecordStitched"/>), not onto the 16 × 16 map's record.</summary>
    public void RecordNow()
    {
        if (_loop is { } running && state.PairFix.Script != 0 && state.PairFix.Script != running.Vm.CurrentScript)
            state.PairFix = default; // another script: its entry writes the pair afresh
        if (!enabled() || _loop is not { } loop || !loop.InView3D || loop.Map is not { } map)
            return;
        var p = loop.Memory.Position;
        if (StitchedPlace(loop) is var (area, place))
        {
            int pass = loop.Vm.Profile.AreaLoop.StitchedPassWalls?.GetValueOrDefault(loop.Vm.CurrentScript) ?? 0;
            state.RecordStitched(area, map, p.X, p.Y, p.Facing, place, pass);
            return;
        }
        // Curse: in a stitched script nothing goes onto the 16 × 16 map's record (a pair off the big map, or a step
        // command whose pair is not counted yet).
        if (InStitchedScript(loop) && loop.Vm.Profile.AreaLoop.StitchedPair is { Outside: null })
            return;
        state.Record(map, p.X, p.Y, p.Facing, loop.AreaMapKept);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Stitched areas (docs/automap.md "Stitched areas")
    // ---------------------------------------------------------------------------------------------------------------

    private (int Area, int X, int Y, int Rotation, int Bx, int By, StitchPlacement Place)? _last;

    /// <summary>
    /// The stitched area the party is in and how its 16 × 16 map lies on the big map now, or null (not a stitched
    /// script, or the pair is 255: outside the big map). The placement comes from the scripts' pair; an ordinary step
    /// (the square and the pair one square the same way, in the same area and turn) keeps the one before.
    /// </summary>
    public (int Area, StitchPlacement Place)? StitchedPlace(AreaLoop loop)
    {
        var rules = loop.Vm.Profile.AreaLoop;
        if (rules.StitchedScripts is not { } scripts || rules.StitchedPair is not { } pair
            || !scripts.TryGetValue(loop.Vm.CurrentScript, out bool turns) || !InStitchedScript(loop))
            return null;
        // Curse counts the step into the pair in vector 1, after the step's redraw: wait for the command's end.
        if (pair.CountedAfterStep && loop.StepCommandRunning)
            return null;
        if (PairHere(loop, pair) is not var (bx, by))
            return null;
        int area = AreaKey(loop), rot = turns && pair.Turn is { } t ? loop.Memory.Read(t) & 3 : 0;
        var p = loop.Memory.Position;
        int x = p.X, y = p.Y;
        Stage(loop, area);
        (bx, by) = Fixed(loop, x, y, bx, by);
        var place = rules.StitchedOffsets?.TryGetValue(loop.Vm.CurrentScript, out var fixedAt) == true
            ? new StitchPlacement(fixedAt.X, fixedAt.Y, 0) // the map's own place: block 81's escorts write a pair a row off (s170)
            : StitchPlacement.Through(x, y, bx, by, rot);
        if (_last is { } l && l.Area == area && l.Rotation == rot)
        {
            int dx = x - l.X, dy = y - l.Y;
            var (tx, ty) = StitchPlacement.Turn(dx, dy, rot);
            int bdx = StitchPlacement.Wrap(bx - l.Bx), bdy = StitchPlacement.Wrap(by - l.By);
            if (Math.Abs(dx) + Math.Abs(dy) == 1 && bdx == StitchPlacement.Wrap(tx) && bdy == StitchPlacement.Wrap(ty))
                place = l.Place;
        }
        _last = (area, x, y, rot, bx, by, place);
        return (area, place);
    }

    /// <summary>
    /// The pair corrected for the scripts' slips (<see cref="EclAreaLoopRules.StitchedAnchors"/>): on an anchor square
    /// the correction becomes the anchor less the pair; it is added to the pair until the script changes.
    /// </summary>
    private (int X, int Y) Fixed(AreaLoop loop, int x, int y, int bx, int by)
    {
        int script = loop.Vm.CurrentScript;
        var fix = state.PairFix;
        if (fix.Script != script)
            fix = (script, 0, 0);
        if (loop.Vm.Profile.AreaLoop.StitchedAnchors?.GetValueOrDefault(script) is { } anchors)
            foreach (var a in anchors)
                if (a.X == x && a.Y == y && a.When.All(w => (loop.Memory.Read(w.Cell) & 0xFF) == w.Value))
                {
                    var was = fix;
                    fix = (script, Signed(a.Bx - bx), Signed(a.By - by));
                    Anchored(script, fix.Dx - was.Dx, fix.Dy - was.Dy);
                    break;
                }
        state.PairFix = fix;
        return (StitchPlacement.Wrap(bx + fix.Dx), StitchPlacement.Wrap(by + fix.Dy));
    }

    // A stay in a script with anchor squares that has not stood on one yet (a DOS save made after a slip carries no
    // correction, s191): each of its areas as the stay found it, so the first anchor can move what was drawn since.
    private int _stagedScript = -1;
    private bool _anchored;
    private readonly Dictionary<int, AutomapStitchedRecord> _staged = [];

    private void Stage(AreaLoop loop, int area)
    {
        int script = loop.Vm.CurrentScript;
        if (_stagedScript != script)
        {
            _stagedScript = script;
            _staged.Clear();
            // A correction kept from an engine save (its automap section's pairFix) is known already.
            _anchored = state.PairFix.Script == script;
        }
        if (!_anchored && loop.Vm.Profile.AreaLoop.StitchedAnchors?.ContainsKey(script) == true && !_staged.ContainsKey(area))
            _staged[area] = state.CopyStitched(area);
    }

    /// <summary>The first anchor square of a stay: what was drawn before it moves by the change it makes.</summary>
    private void Anchored(int script, int dx, int dy)
    {
        if (_anchored || _stagedScript != script)
            return;
        _anchored = true;
        if (dx != 0 || dy != 0)
            foreach (var (area, before) in _staged)
                state.ShiftSince(area, before, dx, dy);
        _staged.Clear();
    }

    /// <summary>A big-map difference as the shorter way round (−50 to 49).</summary>
    private static int Signed(int d) => (StitchPlacement.Wrap(d) + AutomapStitchedRecord.Size / 2) % AutomapStitchedRecord.Size - AutomapStitchedRecord.Size / 2;

    /// <summary>The correction added to the pair now (<see cref="AutomapState.PairFix"/>): (0, 0) outside a slip.</summary>
    public (int Dx, int Dy) PairFix => _loop is { } l && state.PairFix.Script == l.Vm.CurrentScript ? (state.PairFix.Dx, state.PairFix.Dy) : (0, 0);

    /// <summary>The pair, or null when it is off the big map (SotSB's 255: outside it; Curse: walked off its edge).</summary>
    private static (int X, int Y)? PairHere(AreaLoop loop, StitchedPairCells pair)
    {
        int bx = loop.Memory.Read(pair.X), by = loop.Memory.Read(pair.Y);
        if (bx == pair.Outside || by == pair.Outside || bx >= AutomapStitchedRecord.Size || by >= AutomapStitchedRecord.Size)
            return null;
        return (bx, by);
    }

    /// <summary>In a stitched script, and in one of its parts that lays out a map (<see cref="StitchedLevelCell.Only"/>).</summary>
    private static bool InStitchedScript(AreaLoop loop)
    {
        var rules = loop.Vm.Profile.AreaLoop;
        int script = loop.Vm.CurrentScript;
        if (rules.StitchedScripts?.ContainsKey(script) != true)
            return false;
        return rules.StitchedLevels?.GetValueOrDefault(script) is not { Word: not null, Only: { } only } level
            || only.Contains(loop.Memory.Read(level.Cell) & 0xFF);
    }

    /// <summary>The stitched map's key: the script, or for a script of several big maps script × 1000 + its cell
    /// (<see cref="EclAreaLoopRules.StitchedLevels"/>), or script × 1000 + cell × 10 + its second cell.</summary>
    private static int AreaKey(AreaLoop loop)
    {
        int script = loop.Vm.CurrentScript;
        if (loop.Vm.Profile.AreaLoop.StitchedLevels?.GetValueOrDefault(script) is not { Word: not null } level)
            return script;
        int cell = loop.Memory.Read(level.Cell) & 0xFF;
        return level.SubCell is { } sub
            ? script * 1000 + cell * 10 + (loop.Memory.Read(sub) & 0xFF) % 10
            : script * 1000 + cell;
    }

    /// <summary>The name of a stitched map's key: "AREA 32", "AREA 49 LEVEL 3" (SotSB), "AREA 21 PART 1" (Curse; the
    /// cell's <see cref="StitchedLevelCell"/> word and shown number), "AREA 53 PART 2 LEVEL 1" (Curse, part × level).</summary>
    public static string AreaName(int area, EclAreaLoopRules? rules = null)
    {
        if (area < 1000)
            return $"AREA {area}";
        var level = rules?.StitchedLevels?.GetValueOrDefault(area / 1000) ?? new StitchedLevelCell(0, "LEVEL");
        int key = area % 1000;
        return level.SubCell is null
            ? $"AREA {area / 1000} {level.Word ?? "LEVEL"} {key + level.Shown}"
            : $"AREA {area / 1000} {level.Word ?? "LEVEL"} {key / 10 + level.Shown} {level.SubWord} {key % 10 + level.SubShown}";
    }

    /// <summary>The party on its stitched area's big map (square and facing), or null outside one; the placement of
    /// the last record (<see cref="RecordNow"/> runs first when the screen opens).</summary>
    public (int Area, int X, int Y, int Facing)? StitchedParty
    {
        get
        {
            if (_loop is not { } loop || _last is not { } l || !loop.InView3D)
                return null;
            var rules = loop.Vm.Profile.AreaLoop;
            if (!InStitchedScript(loop) || l.Area != AreaKey(loop) || rules.StitchedPair is not { } pair
                || PairHere(loop, pair) is null)
                return null;
            var p = loop.Memory.Position;
            var (x, y) = l.Place.Big(p.X, p.Y);
            return (l.Area, x, y, l.Place.BigFacing(p.Facing));
        }
    }
}

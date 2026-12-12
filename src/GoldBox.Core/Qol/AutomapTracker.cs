using GoldBox.Core.Ecl;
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
    }

    /// <summary>Records the party's square now (also called when the automap opens). In a stitched area the square
    /// goes onto the area's big map (<see cref="AutomapState.RecordStitched"/>), not onto the 16 × 16 map's record.</summary>
    public void RecordNow()
    {
        if (!enabled() || _loop is not { } loop || !loop.InView3D || loop.Map is not { } map)
            return;
        var p = loop.Memory.Position;
        if (StitchedPlace(loop) is var (area, place))
        {
            state.RecordStitched(area, map, p.X, p.Y, p.Facing, place);
            return;
        }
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
        if (rules.StitchedScripts is not { } scripts || rules.AreaMapOnCell is not { } cell
            || !scripts.TryGetValue(loop.Vm.CurrentScript, out bool turns))
            return null;
        int bx = loop.Memory.Read(cell), by = loop.Memory.Read((ushort)(cell + 1));
        if (bx == 0xFF || by == 0xFF || bx >= AutomapStitchedRecord.Size || by >= AutomapStitchedRecord.Size)
            return null;
        int area = AreaKey(loop), rot = turns ? loop.Memory.Read((ushort)(cell + 2)) & 3 : 0;
        var p = loop.Memory.Position;
        int x = p.X, y = p.Y;
        var place = StitchPlacement.Through(x, y, bx, by, rot);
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

    /// <summary>The stitched map's key: the script, or for a script of several levels script × 1000 + the level.</summary>
    private static int AreaKey(AreaLoop loop)
    {
        int script = loop.Vm.CurrentScript;
        return loop.Vm.Profile.AreaLoop.StitchedLevels is var (scripts, cell) && scripts.Contains(script)
            ? script * 1000 + (loop.Memory.Read(cell) & 0xFF)
            : script;
    }

    /// <summary>The name of a stitched map's key: "AREA 32", "AREA 49 LEVEL 3".</summary>
    public static string AreaName(int area) => area >= 1000 ? $"AREA {area / 1000} LEVEL {area % 1000}" : $"AREA {area}";

    /// <summary>The party on its stitched area's big map (square and facing), or null outside one; the placement of
    /// the last record (<see cref="RecordNow"/> runs first when the screen opens).</summary>
    public (int Area, int X, int Y, int Facing)? StitchedParty
    {
        get
        {
            if (_loop is not { } loop || _last is not { } l || !loop.InView3D)
                return null;
            var rules = loop.Vm.Profile.AreaLoop;
            if (rules.StitchedScripts is not { } scripts || !scripts.ContainsKey(loop.Vm.CurrentScript)
                || l.Area != AreaKey(loop) || rules.AreaMapOnCell is not { } cell || loop.Memory.Read(cell) == 0xFF)
                return null;
            var p = loop.Memory.Position;
            var (x, y) = l.Place.Big(p.X, p.Y);
            return (l.Area, x, y, l.Place.BigFacing(p.Facing));
        }
    }
}

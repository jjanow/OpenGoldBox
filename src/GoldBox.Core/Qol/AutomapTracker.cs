using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>
/// Records the squares the party sees into an <see cref="AutomapState"/> as it explores (docs/automap.md "Recording"):
/// it listens to the area loop's own redraw events, which the program's moves raise anyway, so the explore loop is not
/// changed. A step and the redraws of a command (<see cref="AreaLoop.Redrawn"/>), a turn or the area map toggle
/// (<see cref="AreaLoop.ViewDrawn"/>) and a script switch's redraw (<see cref="EclVm.ScriptSwitchRedrawn"/>) record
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
        _vm.ScriptSwitchRedrawn += RecordNow;
    }

    public void Detach()
    {
        if (_loop is { } l)
        {
            l.Redrawn -= RecordNow;
            l.ViewDrawn -= RecordNow;
        }
        if (_vm is { } vm)
            vm.ScriptSwitchRedrawn -= RecordNow;
        _loop = null;
        _vm = null;
    }

    /// <summary>Records the party's square now (also called when the automap opens).</summary>
    public void RecordNow()
    {
        if (!enabled() || _loop is not { } loop || !loop.InView3D || loop.Map is not { } map)
            return;
        var p = loop.Memory.Position;
        state.Record(map, p.X, p.Y, p.Facing, loop.Memory.Read(AreaLoop.NoAreaMap) == 0);
    }
}

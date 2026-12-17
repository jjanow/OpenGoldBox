using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// A running area loop as the automap and the debug tools see it, the same for every module (<see cref="AreaLoop"/>,
/// <see cref="PodAreaLoop"/>): the map in memory, whether the party walks it in the 3D view, and the moments to look at
/// the party's square. Nothing here runs a rule of the game but <see cref="Land"/>.
/// </summary>
public interface IMapWalk
{
    EclVm Vm { get; }
    EclMemory Memory { get; }

    /// <summary>The map in memory (with the session's door edits), or null.</summary>
    AreaMap? Map { get; }

    /// <summary>The 3D view is up and a map is in memory.</summary>
    bool InView3D { get; }

    /// <summary>The program keeps its own area map where the party is.</summary>
    bool AreaMapKept { get; }

    /// <summary>A step command's vectors are running.</summary>
    bool StepCommandRunning { get; }

    /// <summary>The area loop has ended.</summary>
    bool Ended { get; }

    /// <summary>The party's square may have changed or was drawn: a redraw, a turn, a step command's end, a script switch.</summary>
    event Action? Seen;

    /// <summary>Puts the party on a square of the map in memory (the debug teleport): the position, the wall ahead and the
    /// event byte, then the view redraw; no vector runs and no time passes.</summary>
    void Land(int x, int y, int facing);
}

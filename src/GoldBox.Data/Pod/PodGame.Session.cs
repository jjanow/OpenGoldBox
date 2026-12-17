using GoldBox.Core.Explore;
using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Data.Games;

namespace GoldBox.Data.Pod;

/// <summary>Pools of Darkness as the shell's running adventure (<see cref="IGameSession"/>) on its own area loop.</summary>
public sealed partial class PodGame : IGameSession
{
    public bool Over => Loop.Ended || Quit;
    public bool Stopped => Over;
    public bool RunsOn => !Over && !Loop.ReadsKeys;
    public bool OnOverland => !Loop.InView3D;
    public bool TravelsDiagonally => true;
    public IReadOnlySet<AdventureCommand> OverlandCommands => ShellAdventure.PodOverland;

    public IReadOnlyCollection<Core.Ecl.EclCharacter>? FightMonsters => null;

    /// <summary>DS:A9F2, the area map in the view window.</summary>
    public bool ShowsAreaMap => Memory.PodA9F2 != 0;

    public void Execute(AreaCommand command) => Loop.Execute(command switch
    {
        AreaCommand.Forward => PodCommand.Forward,
        AreaCommand.TurnLeft => PodCommand.TurnLeft,
        AreaCommand.TurnRight => PodCommand.TurnRight,
        AreaCommand.TurnAround => PodCommand.TurnAround,
        AreaCommand.AreaMap => PodCommand.Area,
        AreaCommand.Search => PodCommand.Search,
        AreaCommand.Look => PodCommand.Look,
        AreaCommand.Encamp => PodCommand.Encamp,
        AreaCommand.Pass => PodCommand.Pass,
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "not a map command"),
    });

    public void Travel(int facing) => Loop.Execute(PodCommand.Travel, (byte)facing);

    public void MenuCommand(AreaCommand command)
    {
        if (Over)
            return;
        if ((command == AreaCommand.View ? Hooks.View : Hooks.Cast) is { } hook)
            hook(this);
        else
            Player.Refused(command == AreaCommand.View ? "VIEW" : "CAST");
    }

    /// <summary>PoD's command read leaves the text window.</summary>
    public bool ReadClearsTextWindow(AreaCommand command) => false;

    public bool StatusHeld => false;

    /// <summary>A script's position writes show at the next draw point only (<see cref="Core.Ecl.EclMemory.PodLineHeld"/>).</summary>
    public bool StatusTracksDraws => true;

    /// <summary>The line of <c>tpov_00ec:301c</c>: none on the start menu (mode 0) and the overland (mode 3).</summary>
    public StatusLine1992.Fields? Status(bool camping)
    {
        if (Memory.GameMode == 0)
            return null;
        var (x, y, facing) = Memory.PodLineHeld ?? (Memory.Position.X, Memory.Position.Y, Memory.Position.Facing);
        return StatusLine1992.Pod(Memory.PodGlobals, x, y, facing, Memory.GameMode);
    }

    /// <summary>The running script's area name; none while the module only numbers it ("Script 16").</summary>
    public string? PlaceName => Content is Module.GameModule m && m.AreaDocument(Vm.CurrentScript)?.Name is { } name
        && !name.StartsWith("Script ", StringComparison.OrdinalIgnoreCase) ? name : null;
}

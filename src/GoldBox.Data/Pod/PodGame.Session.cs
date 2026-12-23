using GoldBox.Core.Explore;
using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Core.Game;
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

    public IReadOnlyCollection<Core.Ecl.EclCharacter>? FightMonsters => Vm.PodMonsters;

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

    public IMapWalk Walk => Loop;

    /// <summary>PoD's overland is the outdoor picture itself (38 x 15 squares on the whole window), not a tile map.</summary>
    public (int X, int Y)? OverlandSquare => null;

    public (int X, int Y) Square => OnOverland
        ? (Memory.PodGlobals[PodExplore.OverlandXByte], Memory.PodGlobals[PodExplore.OverlandYByte])
        : (Memory.Position.X, Memory.Position.Y);

    public GameTime Time
    {
        get
        {
            var t = Memory.PodGlobals[PodClock.FirstGlobal..]; // PoR's order (GameClock.Minutes ...)
            return new GameTime(t[GameClock.Years], t[GameClock.Months], t[GameClock.Days], t[GameClock.Hours],
                10 * t[GameClock.TenMinutes] + t[GameClock.Minutes]);
        }
    }

    /// <summary>The player's save sections: <see cref="Save"/>'s caller attaches them, each load hands them back, a new
    /// adventure empties them (<see cref="NewAdventure"/>).</summary>
    public Module.QolSaveSections? Qol { get; set; }

    /// <summary>The player option that keeps the experience training would cut (null: it is cut, on Yes;
    /// <see cref="TrainingVisit"/>).</summary>
    public Func<bool>? KeepTrainingExperience { get; set; }

    /// <summary>The running script's area name; none while the module only numbers it ("Script 16").</summary>
    public string? PlaceName => Content is Module.GameModule m
        ? Module.AreaDocument.PlaceName(m.AreaDocument(Vm.CurrentScript)?.Name) : null;
}

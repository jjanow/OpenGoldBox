using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;

namespace GoldBox.Data.Games;

/// <summary>
/// A running adventure as the shell drives it, the same for every module (backlog step 18b merge step 14): the script
/// machine, the commands of the adventure menu, the map moves and the status panel's fields. The rules behind it are the
/// game's own (<see cref="Por.PorGame"/> for Pool of Radiance, Curse and Silver Blades, <see cref="Pod.PodGame"/> for Pools
/// of Darkness). Commands run on the logic thread.
/// </summary>
public interface IGameSession
{
    IGameContent Content { get; }
    EclVm Vm { get; }
    EclMemory Memory { get; }
    FightKit? Kit { get; }

    /// <summary>The adventure's area loop has ended (the party lost, the story over, the player quit).</summary>
    bool Over { get; }

    /// <summary>No command may run any more.</summary>
    bool Stopped { get; }

    /// <summary>The next command read takes no key: the loop goes on by itself (<see cref="AreaCommand.Pass"/>).</summary>
    bool RunsOn { get; }

    /// <summary>The party is on an overland map: the arrows travel instead of turning.</summary>
    bool OnOverland { get; }

    /// <summary>The overland's moves take the diagonals too.</summary>
    bool TravelsDiagonally { get; }

    /// <summary>The adventure menu's words on the overland.</summary>
    IReadOnlySet<AdventureCommand> OverlandCommands { get; }

    /// <summary>The area map is shown in the view window.</summary>
    bool ShowsAreaMap { get; }

    void Execute(AreaCommand command);

    /// <summary>One overland move towards <paramref name="facing"/> (0 north, clockwise, 8 ways).</summary>
    void Travel(int facing);

    /// <summary>CAST and VIEW from the adventure menu: no script runs and no time passes.</summary>
    void MenuCommand(AreaCommand command);

    /// <summary>The read that ends with <paramref name="command"/> clears the text window.</summary>
    bool ReadClearsTextWindow(AreaCommand command);

    /// <summary>The status line stays as last drawn (a step that was not taken).</summary>
    bool StatusHeld { get; }

    /// <summary><see cref="Status"/> itself gives the line as last drawn while a script moves the party unseen; false: the
    /// screen keeps the last line while a command runs.</summary>
    bool StatusTracksDraws { get; }

    /// <summary>The status panel's fields, or null where none is shown.</summary>
    StatusLine1992.Fields? Status(bool camping);

    /// <summary>Creatures a script has put in the party's list for the coming fight (the party list leaves them out).</summary>
    IReadOnlyCollection<EclCharacter>? FightMonsters { get; }

    /// <summary>The place the party is in, when the module names it.</summary>
    string? PlaceName { get; }
}

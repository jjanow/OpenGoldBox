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

    /// <summary>The party walks as in the 3D view, over a map drawn in tiles (Gateway's overland): the menu has no AREA.</summary>
    bool OnTileMap => false;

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

    /// <summary><see cref="Status"/> itself gives the line as last drawn while a script moves the party unseen; false: the
    /// screen keeps the last line while a command runs.</summary>
    bool StatusTracksDraws { get; }

    /// <summary>The status panel's fields, or null where none is shown.</summary>
    StatusLine1992.Fields? Status(bool camping);

    /// <summary>Creatures a script has put in the party's list for the coming fight (the party list leaves them out).</summary>
    IReadOnlyCollection<EclCharacter>? FightMonsters { get; }

    /// <summary>The place the party is in, when the module names it.</summary>
    string? PlaceName { get; }

    // ---- What the engine's own features read (automap, journal, saves, debug tools; backlog step 18b) ----------------

    /// <summary>The area loop as the automap and the debug tools see it.</summary>
    IMapWalk Walk { get; }

    /// <summary>The module's map <paramref name="id"/> as it was made, or null.</summary>
    AreaMap? LoadMap(int id);

    /// <summary>The party's square on the module's overland tile map (<see cref="IGameContent.Overland"/>); null off it, or
    /// where the module has none (Pools of Darkness's overland is a picture that fills the window, with its own marker).</summary>
    (int X, int Y)? OverlandSquare { get; }

    /// <summary>The party's square as the status line counts it (the overland's on the overland).</summary>
    (int X, int Y) Square { get; }

    /// <summary>The game clock.</summary>
    GameTime Time { get; }

    /// <summary>The player's save sections (the automap, the journal...), attached to each save and handed back by a load.</summary>
    Module.QolSaveSections? Qol { get; }
}

/// <summary>The game clock's reading: years, months and days from 0, as the clock holds them.</summary>
public readonly record struct GameTime(int Years, int Months, int Days, int Hours, int Minutes);

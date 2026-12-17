using GoldBox.Core.Explore;
using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Data.Games;
using GoldBox.Data.Module;

namespace GoldBox.Data.Por;

/// <summary>Pool of Radiance, Curse and Silver Blades as the shell's running adventure (<see cref="IGameSession"/>).</summary>
public sealed partial class PorGame : IGameSession
{
    public bool Over => Loop.Ended;
    public bool Stopped => Loop.Ended || Loop.Defeated;
    public bool RunsOn => !Loop.Ended && !Loop.Defeated && Loop.ReadsNoKey;
    public bool OnOverland => Overland.Commands(Memory);
    public bool TravelsDiagonally => false;
    public IReadOnlySet<AdventureCommand> OverlandCommands => ShellAdventure.PorOverland;
    public IReadOnlyCollection<Core.Ecl.EclCharacter>? FightMonsters => Encounter.State.Monsters;
    public bool ShowsAreaMap => Loop.ShowAreaMap;
    public void Execute(AreaCommand command) => Loop.Execute(command);

    public void Travel(int facing) => Loop.Execute(facing switch
    {
        0 => AreaCommand.TravelNorth,
        2 => AreaCommand.TravelEast,
        4 => AreaCommand.TravelSouth,
        6 => AreaCommand.TravelWest,
        _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "this overland has no diagonal moves"),
    });

    public void MenuCommand(AreaCommand command) => Loop.MenuCommand(command);
    public bool ReadClearsTextWindow(AreaCommand command) => Loop.ReadClearsTextWindow(command);

    /// <summary>Curse and Silver Blades: a step command whose step was not taken draws no line (<see cref="AreaLoop.StepSkipped"/>).</summary>
    public bool StatusHeld => Loop.StepSkipped;
    public bool StatusTracksDraws => false;

    /// <summary>The status line's fields on PoR, Curse and Silver Blades.</summary>
    public StatusLine1992.Fields? Status(bool camping)
    {
        var m = Memory;
        var (px, py) = Overland.StatusPosition(m); // the overland's x, y in modes 2–4 (START 0x34C2)
        (int X, int Y)? at = Loop.AreaMapAllowed ? (px, py) : null;
        int facing = m.Position.Facing;
        if (Vm.Profile.AreaLoop.AreaMapOnCell is { } pair)
        {
            // SotSB tpov_0151:316a (read s169): x,y always, the big-map pair $4CFD / $4CFE unless $4CFD = 255 (then the
            // square); the facing plus $4CFF (doubled in the 3D view, $4BE6 ≠ 0), mod 8. DOSBox-X s169: "49,87 E" in
            // block 81 and "0,15 E" in block 32 with $4BFB = 1 (docs/automap.md "Stitched areas").
            int bx = m.Read(pair);
            at = bx != 0xFF ? (bx & 0xFF, m.Read((ushort)(pair + 1)) & 0xFF) : (px, py);
            int turn = m.Read((ushort)(pair + 2)) & 0xFF;
            facing = (facing + (m.Read(m.Profile.Cells.ViewFlag) != 0 ? turn * 2 : turn)) & 0xFF;
            if (facing > 7)
                facing -= 8;
        }
        var (hours, minutes) = GameClock.HoursMinutes(m);
        var activity = camping ? StatusLine1992.Activity.Camping
            : Loop.SearchOn ? StatusLine1992.Activity.Search
            : StatusLine1992.Activity.None;
        return new StatusLine1992.Fields(at?.X, at?.Y, ShellStatus.FacingName(facing), hours, minutes, activity);
    }

    /// <summary>
    /// The place the party is in, from the module only:
    /// the running script's area; on the overland its <c>overland.name</c>, else its <c>mapNames</c> entry for the map cell
    /// (PoR $49C5, Curse and SotSB $4BC5: 0x36 below the no-area-map cell), then its <c>name</c>. Null: no name.
    /// </summary>
    public string? PlaceName
    {
        get
        {
            if (Content is not GameModule module || module.AreaDocument(Vm.CurrentScript) is not { } a)
                return null;
            int map = Memory.Read((ushort)(Loop.NoAreaMapCell - 0x36)) & 0xFF;
            string? n = OnOverland ? a.Overland?.Name : a.MapNames?.GetValueOrDefault(map);
            return n is { Length: > 0 } ? n : a.Name;
        }
    }
}

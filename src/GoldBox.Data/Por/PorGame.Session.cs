using GoldBox.Core.Explore;
using GoldBox.Core.Shell;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Core.Ecl;

namespace GoldBox.Data.Por;

/// <summary>Pool of Radiance, Curse and Silver Blades as the shell's running adventure (<see cref="IGameSession"/>).</summary>
public sealed partial class PorGame : IGameSession
{
    public bool Over => Loop.Ended;
    public bool Stopped => Loop.Ended || Loop.Defeated;
    public bool RunsOn => !Loop.Ended && !Loop.Defeated && Loop.ReadsNoKey;
    /// <summary>PoR's view modes 2–4, or CoK's game mode 3 (<see cref="AreaLoop.CokOverlandMode"/>, command read
    /// <c>tpov_0092:09ec</c>).</summary>
    public bool OnOverland => Overland.Commands(Memory) || Loop.CokOverlandMode;
    public bool OnTileMap => Loop.InTileMap;
    /// <summary>CoK's overland (game mode 3) takes PgUp / PgDn / End / Home as the diagonals (<c>tpov_0092:09ec</c>).</summary>
    public bool TravelsDiagonally => Loop.CokOverlandMode;
    /// <summary>CoK's mode-3 line has ENCAMP only besides the moves (<c>tpov_0092:09ec</c>, cok-ecl.md section 7.13), as PoD's.</summary>
    public IReadOnlySet<AdventureCommand> OverlandCommands =>
        Loop.Vm.Profile.AreaLoop.OverlandStepGameMode is not null ? ShellAdventure.PodOverland : ShellAdventure.PorOverland;
    public IReadOnlyCollection<EclCharacter>? FightMonsters => Encounter.State.Monsters;
    public bool ShowsAreaMap => Loop.ShowAreaMap;
    public void Execute(AreaCommand command) => Loop.Execute(command);

    public void Travel(int facing) => Loop.Execute(facing switch
    {
        0 => AreaCommand.TravelNorth,
        2 => AreaCommand.TravelEast,
        4 => AreaCommand.TravelSouth,
        6 => AreaCommand.TravelWest,
        1 when Loop.CokOverlandMode => AreaCommand.TravelNorthEast,
        3 when Loop.CokOverlandMode => AreaCommand.TravelSouthEast,
        5 when Loop.CokOverlandMode => AreaCommand.TravelSouthWest,
        7 when Loop.CokOverlandMode => AreaCommand.TravelNorthWest,
        _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "this overland has no diagonal moves"),
    });

    public void MenuCommand(AreaCommand command) => Loop.MenuCommand(command);
    public bool ReadClearsTextWindow(AreaCommand command) => Loop.ReadClearsTextWindow(command);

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
            // Gateway tpov_00fe:30ad: $4CF5 bit 0
            : GoldBox.Core.Ecl.Profiles.EclProfiles.IsGtsf(Vm.Profile) && (m.Cells4900[0x4CF5 - 0x4B00] & 1) != 0 ? StatusLine1992.Activity.InBoat
            : StatusLine1992.Activity.None;
        return new StatusLine1992.Fields(at?.X, at?.Y, ShellStatus.FacingName(facing), hours, minutes, activity);
    }

    public IMapWalk Walk => Loop;

    public AreaMap? LoadMap(int id) => Content.LoadMap(Content.MapDisk(id) ?? Memory.Disk, id);

    /// <summary>The column of the view mode's window (DS:3C76[DS:49FA]; the area's <c>overland.column</c>) + $49C3, and $49C4.</summary>
    public (int X, int Y)? OverlandSquare
    {
        get
        {
            if (!Overland.Shown(Memory) || OverlandColumn is not { } column)
                return null;
            var (x, y) = Overland.Position(Memory);
            return ((sbyte)(column + x), y);
        }
    }

    /// <summary>The overland window's column in the view mode (<see cref="IGameContent.OverlandColumn"/>), or null.</summary>
    public int? OverlandColumn => Content.OverlandColumn(Memory.ViewMode - Overland.FirstMode + PorOverland.FirstScript);

    public (int X, int Y) Square => Overland.StatusPosition(Memory);

    public GameTime Time
    {
        get
        {
            int Cell(int i) => Memory.Read((ushort)((GameClock.First(Memory) ?? GameClock.FirstCell) + i));
            return new GameTime(Cell(GameClock.Years), Cell(GameClock.Months), Cell(GameClock.Days), Cell(GameClock.Hours),
                10 * Cell(GameClock.TenMinutes) + Cell(GameClock.Minutes));
        }
    }

    /// <summary>
    /// The place the party is in, from the module only:
    /// the running script's area; on the overland its <c>overland.name</c>, else its <c>mapNames</c> entry for the map cell
    /// (PoR $49C5, Curse and SotSB $4BC5: 0x36 below the no-area-map cell), then its <c>name</c>. Null: no
    /// name, or only the importer's "Script n" (<see cref="AreaDocument.PlaceName"/>).
    /// </summary>
    public string? PlaceName
    {
        get
        {
            if (Content is not GameModule module || module.AreaDocument(Vm.CurrentScript) is not { } a)
                return null;
            int map = Memory.Read((ushort)(Loop.NoAreaMapCell - 0x36)) & 0xFF;
            string? n = OnOverland ? a.Overland?.Name : a.MapNames?.GetValueOrDefault(map);
            return n is { Length: > 0 } ? n : AreaDocument.PlaceName(a.Name);
        }
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>Death Knights of Krynn v1.10's fight start (<c>tpov_0051:1e41</c>) where it is neither Champions' nor PoD's:
/// PoD's arenas (the 3D one with Champions' marked rooms) and PoD's placement on Champions' records and cells.</summary>
public static partial class FightPlacement
{
    /// <summary>The script cell that puts a river through the outdoor arena (area byte 0xF3; PoD global byte 0x32).</summary>
    public const ushort DkkRiverCell = 0x4BF3;

    /// <summary><c>tpov_0051:10d7</c>: the 3D arena <c>:0892</c> while the view flag is set, else the outdoor one
    /// <c>:107e</c> (<see cref="ArenaBuilder.BuildOutdoorPod"/>, the same code).</summary>
    private static void ArenaDkk(Fight fight, CombatMap map, FightStartArea area)
    {
        fight.State.RoundLimit = Fight.CotabIdleRounds; // DS:C472 = 15
        if (area.ViewMode == 1)
            ArenaBuilder.BuildDungeonDkk(map.Arena, map.Tables,
                area.Map ?? throw new ArgumentException("a 3D fight needs the map", nameof(area)), area.PartyX, area.PartyY, fight.Random);
        else
            ArenaBuilder.BuildOutdoorPod(map.Arena, map.Tables, (fight.Memory.Read(DkkRiverCell) & 0xFF) != 0, fight.Random);
    }
}

public static partial class ArenaBuilder
{
    /// <summary>
    /// <c>tpov_0051:0892</c>: PoD's 3D arena (<see cref="BuildDungeonPod(CombatArena, AreaMap, int, int)"/>: filled with
    /// 0x16 first, the corners <c>:04d8</c> and <c>:06ae</c>), and after each square Champions' features of a marked room
    /// (<c>:008d</c>, <see cref="CotabSquareFeatures"/>; event bit 0x40).
    /// </summary>
    public static void BuildDungeonDkk(CombatArena arena, CombatTables t, AreaMap map, int partyX, int partyY,
        Func<ushort, ushort> random) =>
        BuildDungeonPod(arena, map, partyX, partyY, (dx, dy, cx, cy, north, west, east) =>
            CotabSquareFeatures(arena, t, dx, dy, (map.Event(cx, cy) & 0x40) != 0, north, west, east,
                WallBetween(map, partyY, cx, cy, Facing.South), random));
}

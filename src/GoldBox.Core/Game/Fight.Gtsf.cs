using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>
/// Gateway to the Savage Frontier v1.2's fight where it is not Curse's (units <c>tpov_005e</c>, <c>tpov_0061</c>,
/// <c>tpov_0064</c>, <c>tpov_0097</c>; docs/re/gtsf-fight.md): the cells a script sets before a fight, the end of the fight
/// and the flee.
/// </summary>
public sealed partial class Fight
{
    /// <summary>Gateway's fight cells: $4CF7 the fight is under water; $4CF9 the side a party member left by; $4CFA 1 = no
    /// share, summary or loot after it; $4CFE and $4D00 the arena's centre while $4D01 = 1 (a special fight: it goes on with
    /// no enemy left and ends when anybody gets away); $4D03 the enemies who got away.</summary>
    public const ushort GtsfWaterCell = 0x4CF7, GtsfFledSideCell = 0x4CF9, GtsfNoResultsCell = 0x4CFA, GtsfCentreXCell = 0x4CFE,
        GtsfCentreYCell = 0x4D00, GtsfSpecialCell = 0x4D01, GtsfEnemiesLeftCell = 0x4D03;

    /// <summary>DS:A247: somebody got away in a special fight, so it is over.</summary>
    public bool GtsfOver { get; private set; }

    /// <summary>The direction the creature leaves by, set by the callers of <see cref="IFightMoves.Flee"/>
    /// (<c>tpov_0097:0e8a</c>'s second argument).</summary>
    public int GtsfFleeDirection { get; set; }

    /// <summary>$4CF7: under water no missile flies, and the arena has no water squares of its own.</summary>
    public bool GtsfUnderWater => Gtsf && GtsfCell(GtsfWaterCell) != 0;

    private bool GtsfSpecial => Gtsf && GtsfCell(GtsfSpecialCell) != 0;

    /// <summary>The flee question is not asked in a special fight (<c>tpov_005e:0d52</c>).</summary>
    public bool GtsfFleesUnasked => Gtsf && GtsfCell(GtsfSpecialCell) == 1;

    private ushort GtsfCell(ushort cell) => Memory.Cells4900[cell - 0x4B00];

    private void GtsfSet(ushort cell, int value) => Memory.Cells4900[cell - 0x4B00] = (ushort)value;

    /// <summary>An enemy left the fight alive: $4D03 + 1.</summary>
    internal void GtsfEnemyLeft() =>
        GtsfSet(GtsfEnemiesLeftCell, GtsfCell(GtsfEnemiesLeftCell) + 1);

    /// <summary>The fight start's own cells (<c>tpov_0064:1d4a</c>).</summary>
    internal void GtsfStart()
    {
        GtsfOver = false;
        GtsfSet(GtsfEnemiesLeftCell, 0);
        State.NoMissiles = () => GtsfUnderWater;
    }

    /// <summary><c>tpov_005e:0000</c>, the end of the fight: the water is gone ($4CF7 = 0).</summary>
    private void GtsfEnd() => GtsfSet(GtsfWaterCell, 0);

    /// <summary>DS:A1EE (<c>tpov_012f:0000</c>): the player's own characters still fighting on the party's side.</summary>
    private int GtsfOwnStanding => List.Count(c => c[FightRules.InPlay] != 0 && c[FightRules.Hostile] == 0 && c[CombatRules.Npc] < 0x80);

    /// <summary>The fight cannot go on: no character of the player's or nobody of the party stands, or no enemy does and the
    /// fight is not a special one (<c>tpov_005e:00cd</c>, <c>:0bbc</c>).</summary>
    private bool GtsfSidesDone => GtsfOwnStanding == 0 || State.TeamCount[0] == 0 || (State.TeamCount[1] == 0 && !GtsfSpecial);

    /// <summary><c>tpov_0097:0000</c>: a creature standing in a stinking cloud or a cloudkill neither casts nor uses an item
    /// this round.</summary>
    private void GtsfBeginRound(EclCharacter c)
    {
        bool blocked = Geometry is CombatMap map && map.OnMap(c) && map.ProbeCotab(c, CombatTables.Center) is var p && (p.Has1E || p.Has1C);
        Record(c)[CombatRecord.CastAllowed] = Record(c)[CombatRecord.ItemUseAllowed] = (byte)(blocked ? 0 : 1);
    }

    /// <summary>What <c>tpov_0097:0e8a</c> notes when a creature gets away: the side a party member left by, the end of a
    /// special fight, one more enemy gone.</summary>
    internal void GtsfFled(EclCharacter c, bool before)
    {
        if (before)
        {
            if (c[FightRules.Hostile] == 0)
                GtsfSet(GtsfFledSideCell, GtsfFleeSide(c));
            if (GtsfFleesUnasked)
                GtsfOver = true;
        }
        else if (c[FightRules.Hostile] == 1)
            GtsfEnemyLeft();
    }

    /// <summary><c>tpov_0097:0da9</c>: the side of the arena a step in <see cref="GtsfFleeDirection"/> leaves by; a diagonal
    /// one by where the creature stands.</summary>
    private int GtsfFleeSide(EclCharacter c)
    {
        int dir = GtsfFleeDirection & 7;
        var (x, y) = Map?.Position(c) ?? (0, 0);
        return dir switch
        {
            1 when y != 0 => Facing.East,
            3 when x < 0x30 => Facing.South,
            5 when x == 0 => Facing.West,
            7 when y == 0 => Facing.North,
            _ => dir & 6,
        };
    }
}

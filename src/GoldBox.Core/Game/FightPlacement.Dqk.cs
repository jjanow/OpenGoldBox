using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn's own parts of a fight's start: the records (0x2CC6B) and the five-headed dragon (0x2D554), over
/// Pools' placement (<see cref="PlaceAllPod"/>).
/// </summary>
public static partial class FightPlacement
{
    /// <summary>The kind of ground outdoors (0x2CB2B: [B20F] + 0x1A2, VM $01A2), which the scripts set.</summary>
    public const int DqkWildKindByte = 0x1A1;

    /// <summary>0x2CC6B: a carrier of effect 0xD5 faces east whatever its side; under water everyone of the party's side gets
    /// effect 0x95, the drag of the water, for the fight.</summary>
    private static void InitRecordDqk(Fight fight, EclCharacter c, CombatRecord rec)
    {
        rec[CombatRecord.Facing] = fight.DqkFacing(c, rec[CombatRecord.Facing]);
        if (fight.DqkUnderWater && c[FightRules.Hostile] == 0)
            EffectHandlers.AddEffect(c, Fight.DqkWaterDrag, 0, 0, false);
    }

    /// <summary>The squares of the arena the dragon's body fills (0x2D554).</summary>
    public static readonly (int X, int Y, byte Tile)[] DqkDragonSquares =
        [(29, 16, 0x47), (33, 15, 0x48), (32, 14, 0x49), (31, 15, 0x4A), (30, 15, 0x4B), (32, 15, 0x4C)];

    /// <summary>Where its body and five heads stand, in list order: six creatures (ECL 65 loads monsters 74, 56, 62, 67, 65 and 71, one of each).</summary>
    public static readonly (int X, int Y)[] DqkDragonHeads = [(30, 16), (29, 16), (30, 14), (31, 14), (33, 15), (32, 14)];

    private static void BuildDragonDqk(CombatMap map)
    {
        foreach (var (x, y, tile) in DqkDragonSquares)
            map.Arena[x, y] = tile;
    }

    /// <summary>The dragon's parts have their squares without a search. A seventh enemy would keep the slot's square from the
    /// last fight in the program (no script loads one); here it is not placed, so it leaves the fight.</summary>
    private static bool PlaceHeadDqk(CombatMap map, int slot, int n)
    {
        if (n >= DqkDragonHeads.Length)
            return false;
        map.SetSlotPosition(slot, DqkDragonHeads[n].X, DqkDragonHeads[n].Y);
        return true;
    }
}

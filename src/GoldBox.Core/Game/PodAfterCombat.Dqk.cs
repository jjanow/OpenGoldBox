using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's after-combat step where it leaves Pools' (addresses are offsets in the program file): the
/// effects that end 0x4A8B3, and the share 0x4A51B. The award 0x4A747, the removal 0x4B4D0 and the order of the step 0x4B67C
/// are Pools'.
/// </summary>
public sealed partial class PodAfterCombat
{
    /// <summary>The effects every party member loses after a fight (0x4A8B3: DS:631E, eighteen ids): Pools' with 0xB2, 0xB1 and
    /// 0x95 (the water's drag).</summary>
    public static readonly byte[] DqkEndedEffects =
        [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x1F, 0x33, 0x34, 0x35, 0x78, 0x76, 0x6F, 0x6A, 0xB2, 0xB1, 0x95, 0x4D];

    /// <summary>Which parts of an item's name are still hidden (her byte 0x33).</summary>
    private const int NameFlags = 0x35;

    /// <summary>The type of a creature's own weapon (0x4A51B): a list that starts with one stays with the dead.</summary>
    public const byte DqkOwnWeapon = 0x69;

    /// <summary>
    /// What one beaten creature brings (0x4A51B): nothing from a party member who changed sides. Else its coins, and unless
    /// the fight gives no items its whole item list, in its order before the pool's, when the first item is not of type 0x69;
    /// each counted item but the last asks the list's first item, when that is counted too, to gather its like
    /// (<see cref="Bundle"/>). Returns its experience. <b>Original bug, fixed</b> (<see cref="PodAfterCombatState.KeepPileSlip"/>):
    /// at 0x6A432 (linear) the program asks for the item's name flags (its byte 0x33) where Pools asks for the count, so
    /// identified bundles never join; and it gathers inside one creature's list only.
    /// </summary>
    private int DqkSpoils(EclCharacter c)
    {
        if (!NotParty(c))
            return 0;
        for (int k = 0; k < 3; k++)
            state.Money[k] = unchecked(state.Money[k] + c.Pools.Word(Coins + 2 * k));
        if (G[GNoItems] != 1 && c.Items.Count > 0 && c.Items[0][ItemType] != DqkOwnWeapon)
        {
            var spoils = c.Items.Select(i => (byte[])i.Clone()).ToList();
            state.Items.InsertRange(0, spoils);
            var walk = spoils.ToList();
            for (int i = 0; i < walk.Count; i++)
            {
                var item = walk[i];
                if (!state.Items.Any(x => ReferenceEquals(x, item)))
                    continue; // gathered already
                calls.NameItem(item, c);
                item[Readied] = 0;
                if (i < walk.Count - 1 && state.Items[0][Count] != 0 && item[state.KeepPileSlip ? NameFlags : Count] != 0)
                    Bundle(state.Items[0]);
            }
        }
        return c.Pools.Word(ExperienceValue);
    }
}

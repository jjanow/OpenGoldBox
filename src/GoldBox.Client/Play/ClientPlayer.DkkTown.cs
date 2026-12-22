using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

// Death Knights of Krynn's vault on the running game.
public sealed partial class ClientPlayer
{
    /// <summary>The vault as the game holds it (<c>tpov_005a:2e1d</c>): its money (steel, gems, jewelry) and items.</summary>
    public Func<(uint[] Money, List<byte[]> Items)>? DkkVaultRead { get; set; }

    /// <summary>Keeps the vault the player leaves (<c>tpov_005a:302d</c>); the save writes it.</summary>
    public Action<uint[], IReadOnlyList<byte[]>>? DkkVaultStore { get; set; }

    /// <summary>The bank's name under the picture box while the vault is open (<c>tpov_00cf:2db0</c> mode 7: row 15, column 1,
    /// colour 10), or null.</summary>
    public string? VaultName { get; private set; }

    /// <summary>
    /// COMBAT with $4D00 = 1 (<c>tpov_002f:16ec</c>): the vault loaded into the pool and the treasure list, its menu
    /// (<see cref="VenueScreens.DkkVault"/>), then kept with what is left. Pool and list are emptied after: the program leaves
    /// the vault's money in the pool, which every other screen clears on entry, but a fight's share would count and hand it out
    /// a second time.
    /// </summary>
    public void DkkVault(EncounterState state)
    {
        if (Trade(state) is not { } t)
            return;
        if (DkkVaultRead is not { } read || DkkVaultStore is not { } store)
        {
            Log.Add("vault: no game to keep it; not entered");
            return;
        }
        var (money, items) = read();
        Array.Clear(t.Pool);
        for (int k = 0; k < DkkShop.Kinds.Length && k < money.Length; k++)
            t.Pool[DkkShop.Kinds[k]] = money[k];
        t.Treasure.Clear();
        t.Treasure.AddRange(items);
        OtherLayout();
        Interface = Venue.Shop;
        VaultName = Resources.CombatTexts[CombatMsg.DkkBank];
        VenueDrawn();
        try
        {
            VenueScreens.DkkVault(t);
        }
        finally
        {
            Interface = null;
            VaultName = null;
            VenuePictureOver = false;
            ViewOverlay = null;
            store([.. DkkShop.Kinds.Select(k => t.Pool[k])], [.. t.Treasure]);
            Array.Clear(t.Pool);
            t.Treasure.Clear();
        }
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's vault (<c>tpov_0046:000e</c>, reached by COMBAT with no monsters and global byte 0x30 ($0031) = 1;
/// docs/re/pod-town.md section 4). The vault's money and items live in the treasure buffer while it is open (the pool's
/// three dwords DS:A7BE platinum / gems / jewelry, the item list DS:A7CA), read from the slot's vault by
/// <c>tpov_006e:30b1</c> and written to <c>tmpVault.dat</c> by <c>tpov_006e:3314</c> on the way out (the file:
/// <c>GoldBox.Data.Module.Pod.PodVault</c>). The menu: View, Take (when the vault holds money or items), Pool, Money
/// (when the member has money), Items (when the member has items), Exit. Confirmed in DOSBox-X: a deposit of 75
/// platinum and an item, <c>tmpVault.dat</c> equal (<c>trace_vault_deposit</c>, <c>PodVaultTests</c>).
/// </summary>
public static class PodVaultRules
{
    /// <summary>
    /// Money's deposit ("How much platinum will you deposit?"): <paramref name="amount"/> of money word <paramref name="kind"/>
    /// (0 platinum 0x14B, 1 gems 0x14D, 2 jewelry 0x14F) leaves the member and is added to the vault's dword. Read s176
    /// (PoD <c>tpov_00aa:2a8a</c> pushed 0, menu entry 3): the coin row parser <c>tpov_00b5:0af2</c>, the amount input
    /// <c>tpov_00b5:019b</c> with the member's word as its maximum (a digit that would pass it is not taken: no other
    /// limit), then the drop <c>tpov_00b5:0966</c> in mode 10 (<see cref="PodMoney.Drop"/>: the word and the carried
    /// weight 0x1E1 less the amount, the vault's dword more); the screen repeats while the member holds any money.
    /// </summary>
    public static ushort DepositMoney(EclCharacter c, int kind, ushort amount, uint[] vault)
    {
        ushort held = c.Pools.Word(PodShop.Platinum + 2 * kind);
        if (amount > held)
            amount = held;
        PodMoney.Drop(c, vault, kind, amount, 10);
        return amount;
    }

    /// <summary>
    /// Items' Deposit (PoD <c>tpov_00aa:1067</c>'s entry 3 in mode 10, read s176): the let-go test <c>tpov_00aa:0f54</c>
    /// (<see cref="PodItems.CanLetGo"/>: a readied item is refused with "must be unreadied", a flagged scroll asks;
    /// <paramref name="scrollYes"/> answers it), then a 63-byte copy at the <b>end</b> of the vault's list DS:A7CA with its
    /// link +0x2A cleared, the item off the member (<c>tpov_00ec:18ef</c>), and the page's recount
    /// (<see cref="PodShop.Recount"/>). No limit on the vault's items. The file shows the item with its name field
    /// rebuilt by the naming routine (<c>tpov_00ec:0484</c>), so the bytes before +0x2A are display residue, not compared.
    /// Returns false when refused.
    /// </summary>
    public static bool DepositItem(EclCharacter c, byte[] item, List<byte[]> vaultItems, bool isScroll = false,
        Func<bool>? scrollYes = null)
    {
        switch (PodItems.CanLetGo(item, isScroll))
        {
            case PodItems.LetGo.Refused:
                return false;
            case PodItems.LetGo.Asks when !(scrollYes?.Invoke() ?? false):
                return false;
        }
        c.Items.Remove(item);
        Array.Clear(item, 0x2A, 4);
        vaultItems.Add(item);
        PodShop.Recount(c);
        return true;
    }
}

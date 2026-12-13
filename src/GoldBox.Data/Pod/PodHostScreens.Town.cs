using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>Where the vault's files live for a game (the slot's <c>VAULTx.DAT</c>, <c>tmpVault.dat</c>): read a name, write one.</summary>
public sealed record PodVaultFiles(Func<string, byte[]?> Read, Action<string, byte[]> Write);

public static partial class PodHostScreens
{
    /// <summary>The shop's words (codes 0–6: Buy, View, Take, Pool, Share, Appraise, Exit), <c>Menu.Shop</c> in the catalogue.</summary>
    public static readonly string[] ShopWords = ["BUY", "VIEW", "TAKE", "POOL", "SHARE", "APPRAISE", "EXIT"];

    /// <summary>The vault's words (View, Take, Pool, Money, Items, Exit; pod-town.md section 4).</summary>
    public static readonly string[] VaultWords = ["VIEW", "TAKE", "POOL", "MONEY", "ITEMS", "EXIT"];

    /// <summary>The price class global byte 0x27 (VM $0028).</summary>
    public const int PriceClassGlobal = 0x27;

    /// <summary>An item's name on the lists: PoD's naming routine (<c>tpov_00ec:0484</c>, <see cref="PodItemNames"/>) once
    /// <see cref="AttachItems"/> ran with the program; the item's type byte until then.</summary>
    public static Func<byte[], string> ItemName { get; set; } = it => $"ITEM {it[0x2E]}";

    /// <summary>
    /// The town hooks: SHOP's stock from the program's tables (<see cref="PodShopStock.Ids"/>, when the game folder's
    /// program is known) and its screen (<see cref="Shop"/>), the vault (<see cref="Vault"/>, when its files are known).
    /// A hook already set stays.
    /// </summary>
    public static void AttachTown(PodHooks hooks, PodProgram? program, PodVaultFiles? vault)
    {
        if (program is not null)
            hooks.ShopStock ??= (_, set) => PodShopStock.Ids(program, set);
        hooks.Shop ??= (g, set) => Shop(g, set, program);
        AttachTemple(hooks, program); // the temple and the treasure screen (lane W2)
        AttachItems(hooks, program); // item names and the View page (lane W3)
        if (vault is not null)
            hooks.Vault ??= g => Vault(g, vault);
    }

    /// <summary>
    /// SHOP's screen for set <paramref name="set"/> (the stock on the VM's treasure list): the shop menu (the screen
    /// <c>tpov_0052:071e</c> itself is not ported; its words as the catalogue's <c>Menu.Shop</c>) with Buy = the stock list
    /// (rows <see cref="PodShop.ListRow"/>, prices <see cref="PodShop.Price"/> by the price class $0028) and lane H's
    /// purchase <see cref="PodShop.Buy"/> with the copy step <see cref="PodShop.Copy"/>: the pool's platinum is the
    /// treasure's dword 0 (DS:A7BE); no recount after the payment (the program's: DOSBox-X kept the paid platinum's
    /// weight). View, Take, Pool, Share and Appraise: <see cref="ShopEntry"/>.
    /// </summary>
    public static void Shop(PodGame g, byte set, PodProgram? program = null)
    {
        var p = g.Player;
        var words = Text(g, "Menu.Shop", string.Join(' ', ShopWords)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 7)
            words = ShopWords;
        int[] all = [0, 1, 2, 3, 4, 5, 6];
        // PoD tpov_0052:071e: DS:880C := 1 (the shop), the old mode kept in DS:880D and put back on leaving
        var m = g.Memory;
        m.PreviousGameMode = m.GameMode;
        m.GameMode = 1;
        try
        {
            ShopLoop(g, p, words, all, program);
        }
        finally
        {
            m.GameMode = m.PreviousGameMode;
        }
    }

    private static void ShopLoop(PodGame g, IPodPlayer p, string[] words, int[] all, PodProgram? program)
    {
        while (true)
        {
            int code = Pick(p, words, all);
            if (code == 6)
                return;
            if (code != 0)
            {
                ShopEntry(g, code, program); // View, Take, Pool, Share, Appraise (PodHostScreens.Temple.cs, lane W2)
                continue;
            }
            var stock = g.Vm.PodTreasureItems;
            if (stock.Count == 0 || g.Memory.Party?.Current is not { } who)
                continue;
            int cls = g.Memory.PodGlobals[PriceClassGlobal];
            var rows = stock.Select(it => PodShop.ListRow(ItemName(it), PodShop.Price(it, cls))).ToList();
            rows.Add("EXIT");
            int pick = p.Menu(null, rows, true);
            if (pick < 0 || pick >= stock.Count)
                continue;
            var item = stock[pick];
            var r = PodShop.Buy(who, ref g.Vm.PodTreasureMoney[0], PodShop.Price(item, cls),
                () => PodShop.Copy(who, item, PodShop.Recount));
            if (r == PodShop.BuyResult.Refused)
            {
                p.Print(Text(g, "Msg.ShopOverloaded", "OVERLOADED"), true);
                p.WaitKey();
            }
            else if (r == PodShop.BuyResult.NotEnoughMoney)
                p.Refused("NOT ENOUGH MONEY");
        }
    }

    /// <summary>
    /// COMBAT's vault (global byte 0x30 = 1): the slot's vault read into the treasure buffer (<see cref="PodVault.LoadName"/>,
    /// <see cref="PodVault.Read"/>), the menu (the menu routine <c>tpov_0046:000e</c> itself is only partly ported: its
    /// deposits) with Money = <see cref="PodVaultRules.DepositMoney"/> (platinum, the amount asked) and Items =
    /// <see cref="PodVaultRules.DepositItem"/> (the member's items listed); View, Take and Pool refused; on Exit
    /// <c>tmpVault.dat</c> written (<see cref="PodVault.Write"/>) and the treasure buffer emptied.
    /// </summary>
    public static void Vault(PodGame g, PodVaultFiles files)
    {
        var p = g.Player;
        var vm = g.Vm;
        char slot = g.Slot ?? 'A';
        bool changed = files.Read(PodVault.TempFileName) is not null; // DS:D924 [?] kept as "a temp file exists"
        var (name, _) = PodVault.LoadName(changed, slot);
        byte[]? trailing = null;
        if (files.Read(name) is { } bytes)
        {
            var (money, items, tail) = PodVault.Read(bytes);
            for (int k = 0; k < 3 && k < money.Length; k++)
                vm.PodTreasureMoney[k] = money[k];
            vm.PodTreasureItems.Clear();
            vm.PodTreasureItems.AddRange(items);
            trailing = tail;
        }
        int[] all = [0, 1, 2, 3, 4, 5];
        while (true)
        {
            int code = Pick(p, VaultWords, all);
            if (code == 5)
                break;
            if (g.Memory.Party?.Current is not { } who)
                continue;
            switch (code)
            {
                case 3:
                    p.Print("PLATINUM?", true); // the prompt's text is not in the catalogue [?]
                    int n = Math.Clamp(p.InputNumber(), 0, ushort.MaxValue);
                    PodVaultRules.DepositMoney(who, 0, (ushort)n, vm.PodTreasureMoney);
                    break;
                case 4:
                    if (who.Items.Count == 0)
                        break;
                    var rows = who.Items.Select(ItemName).ToList();
                    rows.Add("EXIT");
                    int i = p.Menu(null, rows, true);
                    if (i >= 0 && i < who.Items.Count)
                    {
                        var it = who.Items[i];
                        if (!PodVaultRules.DepositItem(who, it, vm.PodTreasureItems, PodScrolls.Readable(it),
                                () => p.Menu(null, ["YES", "NO"], false) == 0))
                            p.Refused("DEPOSIT"); // the let-go refusal's text (tpov_00aa:0f54) is not in the catalogue [?]
                    }
                    break;
                default:
                    p.Refused(VaultWords[code]);
                    break;
            }
        }
        files.Write(PodVault.TempFileName, PodVault.Write(vm.PodTreasureMoney, vm.PodTreasureItems, trailing));
        Array.Clear(vm.PodTreasureMoney);
        vm.PodTreasureItems.Clear();
    }
}

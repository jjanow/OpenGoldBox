using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Pod;

/// <summary>Where the vault's files live for a game (the slot's <c>VAULTx.DAT</c>, <c>tmpVault.dat</c>): read a name, write one.</summary>
public sealed record PodVaultFiles(Func<string, byte[]?> Read, Action<string, byte[]> Write);

public static partial class PodHostScreens
{
    /// <summary>The price class global byte 0x27 (VM $0028).</summary>
    public const int PriceClassGlobal = 0x27;

    /// <summary>An item's name on the lists: PoD's naming routine (<c>tpov_00ec:0484</c>, <see cref="PodItemNames"/>) once
    /// <see cref="AttachItems"/> ran with the program; the item's type byte until then.</summary>
    public static Func<byte[], string> ItemName { get; set; } = it => $"ITEM {it[0x2E]}";

    /// <summary>The Items page's rows (PoD <c>tpov_00aa:1067</c>'s names with the ready column " Yes  " / " No   ",
    /// <see cref="PodItemNames.Compose"/>'s column); null: <see cref="ItemName"/>.</summary>
    public static Func<byte[], string>? ItemNameColumn { get; set; }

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
        if (program?.Program.Overlay is not null)
            hooks.KeyWaitWord ??= PodTownScreens.Text(a => program.Program.Ds[a & 0xFFFF], 0x0E34).TrimStart('~'); // WAITKEY's DS:0E34
        AttachTemple(hooks, program); // the temple and the treasure screen (lane W2)
        AttachItems(hooks, program); // item names and the View page (lane W3)
        if (vault is not null)
            hooks.Vault ??= g => Vault(g, vault, program);
    }

    /// <summary>
    /// SHOP's screen for set <paramref name="set"/> (the stock on the VM's treasure list): the shell's shop
    /// (<see cref="ShellShop"/>, backlog step 18b merge step 8) on PoD's rules (PoD <c>tpov_0052:071e</c>: DS:880C := 1 and
    /// back, the pool cleared, the stock named): Buy's rows and purchase (<c>tpov_0052:00d2</c> / <c>:0484</c>:
    /// <see cref="PodShop.BuyRow"/>, <see cref="PodShop.Buy"/> with the copy step <see cref="PodShop.Copy"/>; no recount
    /// after the payment, as the program), View, Take, Pool, Share and Appraise (<see cref="ShopEntry"/>), the program's
    /// lines for a purchase and the money left in the pool.
    /// </summary>
    public static void Shop(PodGame g, byte set, PodProgram? program = null)
    {
        if (g.Memory.Party?.Current is null)
            return;
        var texts = ShopTexts(program);
        var pool = g.Vm.PodTreasureMoney;
        var stock = g.Vm.PodTreasureItems;
        int priceClass = g.Memory.PodGlobals[PriceClassGlobal];
        byte mode = 0;
        ShellShop.Run(g.Player, new ShopVenue
        {
            Enter = () =>
            {
                mode = g.Memory.GameMode;
                g.Memory.PreviousGameMode = mode;
                g.Memory.GameMode = 1;
                g.Player.ClearText();
                Array.Clear(pool);
                foreach (var item in stock)
                    WriteName(item);
            },
            Leave = () => g.Memory.GameMode = mode,
            PoolMoney = () => PodMoney.Holds(pool, false).Money,
            Stock = () => [.. stock.Select(it => PodShop.BuyRow(it, ItemName(it), priceClass))],
            Buy = k =>
            {
                if (g.Memory.Party?.Current is not { } who)
                    return null;
                var item = stock[k];
                ushort price = PodShop.Price(item, priceClass);
                return PodShop.Buy(who, ref pool[0], price, () => PodShop.Copy(who, item, PodShop.Recount)) switch
                {
                    PodShop.BuyResult.Bought => who.Name + (item[0x39] > 0 ? texts.BuysCounted : texts.Buys) + ItemName(item),
                    PodShop.BuyResult.NotEnoughMoney => texts.NotEnough,
                    _ => Text(g, "Msg.ShopOverloaded", "OVERLOADED"),
                };
            },
            View = () => ShopEntry(g, 1, program),
            Take = () => ShopEntry(g, 2, program),
            Pool = () => ShopEntry(g, 3, program),
            Share = () => ShopEntry(g, 4, program),
            Appraise = () => ShopEntry(g, 5, program),
            Ammo = AmmoVenue(g),
            Redraw = g.Player.ClearText,
            MemberKey = code => MemberKey(g, code),
            MoneyLeft = texts.LeftMoney is { Length: > 0 } left ? left : "THERE IS STILL MONEY IN THE POOL.",
            GoBack = texts.GoBack is { Length: > 0 } back ? back : "DO YOU WANT TO GO BACK AND GET IT?",
        });
    }

    /// <summary>
    /// The shop's AMMO on PoD (the 1992 feature, standard; <see cref="AmmoShop"/>): the current member's ammunition
    /// stacks, paid in platinum by the member and the pool as Buy pays (<see cref="PodShop.Buy"/>'s order).
    /// </summary>
    public static AmmoVenue AmmoVenue(PodGame g)
    {
        var pool = g.Vm.PodTreasureMoney;
        EclCharacter? Who() => g.Memory.Party?.Current;
        bool Pay(EclCharacter w, int price)
        {
            ushort member = w.Word(PodShop.Platinum);
            if (member >= price)
            {
                w.SetWord(PodShop.Platinum, (ushort)(member - price));
                return true;
            }
            if (unchecked((int)(pool[0] + member)) < price)
                return false;
            w.SetWord(PodShop.Platinum, 0);
            pool[0] = unchecked(pool[0] - (uint)(price - member));
            return true;
        }
        return new AmmoVenue
        {
            Rows = () => Who() is { } w ? [.. AmmoShop.Listed(w).Select(it => AmmoShop.Row(ItemName(it), it))] : [],
            Buy = (k, choice) =>
            {
                if (Who() is not { } w || AmmoShop.Listed(w) is not { } stacks || k >= stacks.Count)
                    return "";
                return AmmoShop.Said(w.Name, choice, AmmoShop.Buy(stacks[k], choice, price => Pay(w, price)));
            },
            NoWeapons = () => AmmoShop.NoWeapons(Who()?.Name ?? ""),
        };
    }

    /// <summary>The unit <c>tpov_0052</c> in <c>GAME.OVR</c> (its CS strings: the funds labels).</summary>
    public const int Unit0052 = 0x5BFC;

    private static PodShopTexts ShopTexts(PodProgram? program) =>
        program is null
            ? new(" buys ", " buys a ", "NOT ENOUGH MONEY", "", "")
            : PodShopTexts.Read(a => PodTownScreens.Text(d => program.Program.Ds[d & 0xFFFF], a));

    /// <summary>An item's name written into its name field (PoD <c>tpov_00ec:0484</c> leaves it there).</summary>
    private static void WriteName(byte[] item)
    {
        var b = System.Text.Encoding.Latin1.GetBytes(ItemName(item));
        int n = Math.Min(b.Length, 0x28);
        item[0] = (byte)n;
        Array.Copy(b, 0, item, 1, n);
    }

    /// <summary>
    /// COMBAT's vault (global byte 0x30 = 1): the shell's vault (<see cref="ShellVault"/>, backlog step 18b merge step 8)
    /// on PoD's rules (PoD <c>tpov_0046:000e</c>, pod-town.md section 4): DS:880C := 10, the treasure list emptied, the
    /// slot's vault read into the treasure buffer (<see cref="PodVault.LoadName"/>, <see cref="PodVault.Read"/>); View the
    /// View page (Deposit within), Take the shell's take on the vault's pool, Pool <see cref="PodMoney.Pool"/>, Money the
    /// coins deposited (<see cref="PodMoney.Drop"/> in the vault's mode), Items the Items page (Deposit); on Exit
    /// <c>tmpVault.dat</c> written (<see cref="PodVault.Write"/>) and the treasure buffer emptied (the reset
    /// <c>tpov_00ec:3e0e</c>). The game mode is put back afterwards (the ECL's next step sets its own).
    /// </summary>
    public static void Vault(PodGame g, PodVaultFiles files, PodProgram? program = null)
    {
        if (g.Memory.Party?.Current is null)
            return;
        var vm = g.Vm;
        byte mode = g.Memory.GameMode;
        byte[]? trailing = null;
        EclCharacter Current() => g.Memory.Party!.Current!;
        var state = new PodAfterCombatState { Money = vm.PodTreasureMoney, Items = vm.PodTreasureItems };
        var take = new PodAfterCombat(g.Memory.Party!, _ => null, () => g.Memory.PodGlobals, state,
            new AfterCombatPlayer(g, state, AfterCombatTextsOf(program) ?? AfterCombatProgramTexts)).Rules();
        ShellVault.Run(g.Player, new VaultVenue
        {
            Enter = () =>
            {
                g.Memory.GameMode = 10;
                g.Player.ClearText();
                vm.PodTreasureItems.Clear();
                Array.Clear(vm.PodTreasureMoney);
                char slot = g.Slot ?? 'A';
                bool changed = files.Read(PodVault.TempFileName) is not null; // DS:D924 [?] kept as "a temp file exists"
                var (name, _) = PodVault.LoadName(changed, slot);
                if (files.Read(name) is { } bytes)
                {
                    var (money, items, tail) = PodVault.Read(bytes);
                    for (int k = 0; k < 3 && k < money.Length; k++)
                        vm.PodTreasureMoney[k] = money[k];
                    vm.PodTreasureItems.AddRange(items);
                    trailing = tail;
                }
                return true;
            },
            Leave = () =>
            {
                files.Write(PodVault.TempFileName, PodVault.Write(vm.PodTreasureMoney, vm.PodTreasureItems, trailing));
                Array.Clear(vm.PodTreasureMoney);
                vm.PodTreasureItems.Clear();
                g.Memory.GameMode = mode;
            },
            HasTreasure = () => PodMoney.Holds(vm.PodTreasureMoney, false).Money || vm.PodTreasureItems.Count > 0,
            View = () =>
            {
                if (program is not null)
                    PodHostScreens.View(g, program);
                else
                    ItemsPage(g, Current(), program);
            },
            Take = take,
            Pool = () => PodMoney.Pool(g.Memory.Party!.Members, vm.PodTreasureMoney),
            Money = () => DropMoneyEntry(g, Current(), program),
            MemberMoney = () => Enumerable.Range(0, PodMoney.Kinds).Any(k => Current().Word(PodMoney.Coins + 2 * k) > 0),
            Items = () => ItemsPage(g, Current(), program),
            MemberItems = () => Current().Items.Count > 0,
            Redraw = g.Player.ClearText,
            MemberKey = code => MemberKey(g, code),
        });
    }
}

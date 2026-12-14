using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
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

    /// <summary>DS:3196, the vault menu's words (PoD <c>tpov_0046:0164</c>).</summary>
    public const int VaultWordsAt = 0x3196;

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
    /// SHOP's screen for set <paramref name="set"/> (the stock on the VM's treasure list): PoD's menu loop
    /// <c>tpov_0052:071e</c> (<see cref="PodShopLoops.Menu"/>; the words of <c>Menu.Shop</c>, Up / Down pick the member,
    /// Escape is Exit) with Buy <c>tpov_0052:0484</c> (<see cref="PodShopLoops.Buy"/>: the funds lines, the stock list's
    /// 30-column rows, the purchase <see cref="PodShop.Buy"/> with the copy step <see cref="PodShop.Copy"/>; no recount
    /// after the payment, as the program: DOSBox-X kept the paid platinum's weight). View, Take, Pool, Share and
    /// Appraise: <see cref="ShopEntry"/>. The program's texts when its files are known.
    /// </summary>
    public static void Shop(PodGame g, byte set, PodProgram? program = null)
    {
        if (g.Memory.Party?.Current is null)
            return;
        var words = Text(g, "Menu.Shop", string.Join(' ', ShopWords)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 7)
            words = ShopWords;
        var texts = ShopTexts(program);
        PodShopLoops.Menu(new ShopCalls(g, program, words, texts), texts);
    }

    /// <summary>The unit <c>tpov_0052</c> in <c>GAME.OVR</c> (its CS strings: the funds labels).</summary>
    public const int Unit0052 = 0x5BFC;

    private static PodShopTexts ShopTexts(PodProgram? program) =>
        program is null
            ? new("Personal funds:", "Pooled funds:  ", " buys ", " buys a ", "NOT ENOUGH MONEY", "", "")
            : PodShopTexts.Read(a => PodTownScreens.Text(d => program.Program.Ds[d & 0xFFFF], a), at => Cs(program, Unit0052, at));

    /// <summary>An item's name written into its name field (PoD <c>tpov_00ec:0484</c> leaves it there).</summary>
    private static void WriteName(byte[] item)
    {
        var b = System.Text.Encoding.Latin1.GetBytes(ItemName(item));
        int n = Math.Min(b.Length, 0x28);
        item[0] = (byte)n;
        Array.Copy(b, 0, item, 1, n);
    }

    private sealed class ShopCalls(PodGame g, PodProgram? program, string[] words, PodShopTexts texts) : IPodShopCalls
    {
        private readonly List<int> offered = [];
        private IPodPlayer P => g.Player;

        public byte GameMode { get => g.Memory.GameMode; set => g.Memory.GameMode = value; }
        public byte PreviousMode { get => g.Memory.PreviousGameMode; set => g.Memory.PreviousGameMode = value; }
        public byte C578 { get; set; }
        public byte Ae62 { set { } }
        public byte Lit { get; set; }
        public byte Extended { get; private set; }
        public IReadOnlyList<byte[]> Stock => g.Vm.PodTreasureItems;

        public void Clear() => P.ClearText();
        public void Party() { } // the Client draws the party list itself
        public void ClearPool() => Array.Clear(g.Vm.PodTreasureMoney);
        public void Name(byte[] item) => WriteName(item);
        public bool PoolHasMoney() => PodMoney.Holds(g.Vm.PodTreasureMoney, false).Money;

        public void ListInit(byte n)
        {
            offered.Clear();
            for (int i = 0; i <= n; i++)
                offered.Add(i);
        }

        public void Add(byte code) => offered.Add(code);

        public byte Menu()
        {
            var shown = offered.ToList();
            offered.Clear();
            var (answer, ext) = P.MemberKeyMenu(null, shown.Select(c => c < words.Length ? words[c] : c.ToString()).ToList());
            Extended = (byte)(ext ? 1 : 0);
            clicked = ext && answer >= PodMemberKeys.Click ? answer - PodMemberKeys.Click : null; // DS:9CF6 (s185 lane J)
            if (ext)
                return clicked is null ? (byte)answer : PodMemberKeys.Up; // a click: through the Up / Down branch to the member keys
            return (byte)shown[Math.Clamp(answer, 0, shown.Count - 1)];
        }

        /// <summary>The member a click picked with the last menu (DS:9CF6 with DS:C5C5 set), for the member keys.</summary>
        private int? clicked;

        public void MemberKey(byte key)
        {
            if (g.Memory.Party is { } party)
                PodMemberKeys.ApplyCode(party, clicked is { } k ? PodMemberKeys.Click + k : key);
            clicked = null;
        }

        public void Buy() => PodShopLoops.Buy(new BuyCalls(g), texts);
        public void View() => ShopEntry(g, 1, program);
        public void Take() => ShopEntry(g, 2, program);
        public void Pool() => ShopEntry(g, 3, program);
        public void Share() => ShopEntry(g, 4, program);

        public bool Appraise()
        {
            ShopEntry(g, 5, program);
            return false;
        }

        public void Box(string text, byte colour, byte flag) => P.Print(text, flag != 0);

        public bool Yes()
        {
            return YesNo(P, null, 0, YesNoWords(g)); // tpov_0052:08fb: DS:5362, Yes lit
        }

        public void ClearBox() => P.ClearText();
    }

    private sealed class BuyCalls(PodGame g) : IPodBuyCalls
    {
        private IPodPlayer P => g.Player;
        public EclCharacter Current => g.Memory.Party!.Current!;
        public ref uint PoolPlatinum => ref g.Vm.PodTreasureMoney[0];
        public int PriceClass => g.Memory.PodGlobals[PriceClassGlobal];
        public byte Lit { get; set; }
        public byte Extended { get; private set; }
        public byte Redraw { get; set; }
        public IReadOnlyList<byte[]> Stock => g.Vm.PodTreasureItems;

        public void Screen() { }
        public void Text(string text, byte x, byte y, byte colour) => P.Print(text, y == 20);
        public void ListInit(byte n) { }

        public byte List(ref ushort top, ref byte[]? picked)
        {
            var rows = Stock.Select(PodShopLoops.Name).ToList();
            rows.Add("EXIT");
            // tpov_0052:02e9: tpov_0108:1d45(DS:2AC0, DS:3058 "Buy", 1, 1, 0x26, 0x12, ..., exit 1, last 0)
            P.SetListWindow(new PodListWindowSpec(PodHostScreens.Text(g, "PodShop.Buy", "Buy").Trim(), 1, 1, 0x26, 0x12, false));
            int i = P.Menu(AfterCombatProgramTexts?.ListHeading, rows, true); // the prompt DS:2AC0 "items : "
            Redraw = 0;
            if (i < 0 || i >= Stock.Count)
            {
                Extended = 1;
                picked = null;
                return PodShopLoops.Escape;
            }
            Extended = 0;
            picked = Stock[i];
            return 0;
        }

        public void Name(byte[] item) => WriteName(item);

        public bool Copy(byte[] item)
        {
            if (PodShop.Copy(Current, item, PodShop.Recount))
                return false;
            P.Print(PodHostScreens.Text(g, "Msg.ShopOverloaded", "OVERLOADED"), true);
            P.WaitKey();
            return true;
        }

        public void Message(string text)
        {
            P.Print(text, true);
            P.WaitKey();
        }
    }

    /// <summary>
    /// COMBAT's vault (global byte 0x30 = 1): PoD's vault menu <c>tpov_0046:000e</c> (<see cref="PodVaultLoops.Menu"/>,
    /// pod-town.md section 4): DS:880C := 10, the treasure list emptied, the slot's vault read into the treasure buffer
    /// (<see cref="PodVault.LoadName"/>, <see cref="PodVault.Read"/>); the menu (the words of <c>Menu.Vault</c>; Up / Down
    /// pick the member, Escape is Exit): View the View page (<see cref="View"/>, Deposit within), Take the loot's take
    /// <c>tpov_004f:0f77</c> (<see cref="PodAfterCombat.Take"/>), Pool <see cref="PodMoney.Pool"/>, Money the coin drop in
    /// the vault's mode (a deposit, <see cref="PodCoinScreens.DropMoney"/>), Items the Items page (Deposit); on Exit
    /// <c>tmpVault.dat</c> written (<see cref="PodVault.Write"/>) and the treasure buffer emptied (the reset
    /// <c>tpov_00ec:3e0e</c>). The game mode is put back afterwards (the ECL's next step sets its own).
    /// </summary>
    public static void Vault(PodGame g, PodVaultFiles files, PodProgram? program = null)
    {
        if (g.Memory.Party?.Current is null)
            return;
        // the menu's words DS:3196 (tpov_0046:0164 pushes them, read s186 lane R2): mixed case, each word's capital its
        // hotkey; the module text Menu.Vault was never set, so the capitals of VaultWords made every letter a word (VIEW P)
        var words = (program is not null ? PodTownScreens.Text(a => program.Program.Ds[a & 0xFFFF], VaultWordsAt)
            : Text(g, "Menu.Vault", "View Take Pool Money Items Exit")).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 6)
            words = ["View", "Take", "Pool", "Money", "Items", "Exit"];
        byte mode = g.Memory.GameMode;
        PodVaultLoops.Menu(new VaultCalls(g, files, program, words));
        g.Memory.GameMode = mode;
    }

    private sealed class VaultCalls(PodGame g, PodVaultFiles files, PodProgram? program, string[] words) : IPodVaultCalls
    {
        private readonly List<int> offered = [];
        private byte[]? trailing;
        private IPodPlayer P => g.Player;
        private EclVm Vm => g.Vm;

        public byte GameMode { set => g.Memory.GameMode = value; }
        public byte C578 { set { } }
        public byte Ae62 { set { } }
        public byte Lit { get; set; }
        public byte Extended { get; set; }
        public EclCharacter Current => g.Memory.Party!.Current!;
        public bool TreasureHasItems => Vm.PodTreasureItems.Count > 0;
        public bool PoolHasMoney => PodMoney.Holds(Vm.PodTreasureMoney, false).Money;
        public string SavePath => "";

        public void Clear() => P.ClearText();
        public void Party() { } // the Client draws the party list itself
        public bool FolderOk() => true; // tpov_006e:0450 tests the save folder on disk (machine): the host's files always serve

        public void Reset()
        {
            Array.Clear(Vm.PodTreasureMoney);
            Vm.PodTreasureItems.Clear();
        }

        public void FreeFirst() => Vm.PodTreasureItems.RemoveAt(0);
        public void ClearTreasure() => Vm.PodTreasureItems.Clear();

        public void ReadVault()
        {
            char slot = g.Slot ?? 'A';
            bool changed = files.Read(PodVault.TempFileName) is not null; // DS:D924 [?] kept as "a temp file exists"
            var (name, _) = PodVault.LoadName(changed, slot);
            if (files.Read(name) is not { } bytes)
                return;
            var (money, items, tail) = PodVault.Read(bytes);
            for (int k = 0; k < 3 && k < money.Length; k++)
                Vm.PodTreasureMoney[k] = money[k];
            Vm.PodTreasureItems.AddRange(items);
            trailing = tail;
        }

        public void ClearWords() => offered.Clear();
        public void Add(byte code) => offered.Add(code);

        public byte Menu()
        {
            var shown = offered.ToList();
            var (answer, ext) = P.MemberKeyMenu(null, shown.Select(c => c < words.Length ? words[c] : c.ToString()).ToList());
            Extended = (byte)(ext ? 1 : 0);
            clicked = ext && answer >= PodMemberKeys.Click ? answer - PodMemberKeys.Click : null; // DS:9CF6 (s185 lane J)
            if (ext)
                return clicked is null ? (byte)answer : PodMemberKeys.Up; // a click: through the Up / Down branch to the member keys
            return (byte)shown[Math.Clamp(answer, 0, shown.Count - 1)];
        }

        public void MemberLine(bool on) { } // the Client lights the current member itself

        /// <summary>The member a click picked with the last menu (DS:9CF6 with DS:C5C5 set), for the member keys.</summary>
        private int? clicked;

        public void MemberKey(byte key)
        {
            if (g.Memory.Party is { } party)
                PodMemberKeys.ApplyCode(party, clicked is { } k ? PodMemberKeys.Click + k : key);
            clicked = null;
        }

        public void View()
        {
            if (program is not null)
                PodHostScreens.View(g, program);
            else
                ItemsPage(g, Current, program);
        }

        public void Take()
        {
            var state = new PodAfterCombatState
            {
                Money = Vm.PodTreasureMoney,
                Items = Vm.PodTreasureItems,
                TypesText = g.Memory.TypesText ? (byte)1 : (byte)0,
                GameMode = g.Memory.GameMode,
                LootMoney = (byte)(PoolHasMoney ? 1 : 0),
                LootItems = (byte)(TreasureHasItems ? 1 : 0),
            };
            new PodAfterCombat(g.Memory.Party!, _ => null, () => g.Memory.PodGlobals, state, new AfterCombatPlayer(g, state, AfterCombatTextsOf(program) ?? AfterCombatProgramTexts)).Take();
        }

        public void Pool() => PodMoney.Pool(g.Memory.Party!.Members, Vm.PodTreasureMoney);

        public void DropMoney()
        {
            if (program is not null)
                PodCoinScreens.DropMoney(Current, withPage: false, g.Memory.GameMode, CoinTexts(program), new CoinCalls(g, program, Current));
            else
            {
                P.Print("PLATINUM?", true);
                int n = Math.Clamp(P.InputNumber(), 0, ushort.MaxValue);
                PodVaultRules.DepositMoney(Current, 0, (ushort)n, Vm.PodTreasureMoney);
            }
        }

        public void ClearBox() => P.ClearText();
        public void Items() => ItemsPage(g, Current, program);
        public void Write(string name) =>
            files.Write(PodVault.TempFileName, PodVault.Write(Vm.PodTreasureMoney, Vm.PodTreasureItems, trailing));
    }
}

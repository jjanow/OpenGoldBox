using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's Trade item needs from its host (<see cref="PodItemTrade.TradeItem"/>).</summary>
public interface IPodTradeCalls
{
    /// <summary>PoD <c>tpov_00ec:00d9</c>("Trade with Whom?" CS:1A79, 1, 1, var DS:82E2): the member picked, starting
    /// at the last one traded with (null: none).</summary>
    EclCharacter? Pick(EclCharacter? start);

    /// <summary>PoD <c>tpov_00aa:2dd0</c>(target, 0, item), the carry test (<see cref="PodShop.Refuses"/>, no stacking).</summary>
    bool Overloaded(EclCharacter target, byte[] item);

    /// <summary>"Overloaded" (CS:1A8A) on the message row (<c>tpov_00ec:007f</c>).</summary>
    void SayOverloaded();

    /// <summary>PoD <c>tpov_00ec:19de</c>(target, item): a 63-byte copy appended to the target's items.</summary>
    void Give(EclCharacter target, byte[] item);

    /// <summary>PoD <c>tpov_00ec:18ef</c>(member, item): the item taken out of the member's list.</summary>
    void Remove(EclCharacter member, byte[] item);

    /// <summary>PoD <c>tpov_00ec:0ebf</c>(target): the stat recalculation.</summary>
    void Recalculate(EclCharacter target);
}

/// <summary>
/// PoD's Items page's Trade (<c>tpov_00aa:1a95</c>; docs/re/pod-town.md section 21), ported against lane H4's oracle
/// <c>pod_view_oracle.py</c>. The paladin entries are <see cref="PodPaladin"/>.
/// </summary>
public static class PodItemTrade
{
    /// <summary>The "Trade with Whom?" and "Overloaded" strings of <c>tpov_00aa</c>.</summary>
    public const int CsTradeWithWhom = 0x1A79, CsOverloaded = 0x1A8A;

    /// <summary>
    /// PoD <c>tpov_00aa:1a95</c>(item), the Items page's Trade for the member DS:9CEE (<paramref name="member"/>): the
    /// pick from the last member traded with (<paramref name="lastTraded"/>, DS:82E2; none picked → nothing more), which
    /// becomes the picked one; the carry test (refused → "Overloaded"); else the item copied to the target, taken out of
    /// the member's list, and the target's stats recalculated. Returns the new DS:82E2.
    /// </summary>
    public static EclCharacter? TradeItem(EclCharacter member, byte[] item, EclCharacter? lastTraded, IPodTradeCalls calls)
    {
        if (calls.Pick(lastTraded) is not { } target)
            return lastTraded;
        if (calls.Overloaded(target, item))
        {
            calls.SayOverloaded();
            return target;
        }
        calls.Give(target, item);
        calls.Remove(member, item);
        calls.Recalculate(target);
        return target;
    }
}

/// <summary>
/// The texts PoD's Items commands show, each a Pascal string of the program: "Must be readied" DS:17DC, Drop's box
/// DS:178A + name + DS:17B3 and its question DS:13DB, Deposit's box <c>tpov_00aa</c> CS:1047 + name + CS:104D.
/// </summary>
public sealed record PodItemsTexts(string MustBeReadied, string DropHead, string DropTail, string LoseIt, string DepositHead,
    string DepositTail)
{
    public const int DsMustBeReadied = 0x17DC, DsDropHead = 0x178A, DsDropTail = 0x17B3, DsLoseIt = 0x13DB,
        CsDepositHead = 0x1047, CsDepositTail = 0x104D;

    /// <summary>The program's words, for a host without the program.</summary>
    public static PodItemsTexts Plain => new("Must be readied", "Your ", "will be gone forever", "Lose it? ", "Your ",
        "will be left in the vault");

    /// <summary>The texts read through <paramref name="ds"/> (a DS address) and <paramref name="cs"/> (a <c>tpov_00aa</c>
    /// CS offset).</summary>
    public static PodItemsTexts Read(Func<int, string> ds, Func<int, string> cs) => new(ds(DsMustBeReadied), ds(DsDropHead),
        ds(DsDropTail), ds(DsLoseIt), cs(CsDepositHead), cs(CsDepositTail));
}

/// <summary>What PoD's Items commands need from their host (<see cref="PodItemsRules.Command"/>); the names are the
/// oracle's (<c>tools/scripts/pod_view_oracle.py</c>).</summary>
public interface IPodItemsCalls
{
    /// <summary>PoD <c>tpov_00ec:0484</c>(0, 0, 0, 0, item, member): the item's name (no Ready column).</summary>
    string Name(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1845</c>(item): Ready (<see cref="PodReady"/>).</summary>
    void Ready(byte[] item);

    /// <summary>PoD <c>tpov_00ec:1aac</c>(text): a line on the message row.</summary>
    void Message(string text);

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): a scroll.</summary>
    bool IsScroll(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1e0a</c>(var done, item): Use (<see cref="PodUse"/>).</summary>
    void Use(byte[] item, ref bool done);

    /// <summary>Dark Queen 0x5E0A6: the vault has a place for the item (Pools does not ask).</summary>
    bool VaultTakes(byte[] item) => true;

    /// <summary>PoD <c>tpov_00aa:0f54</c>(item): the let-go test (<see cref="PodItems.CanLetGo"/>).</summary>
    bool LetGo(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1a95</c>(item): Trade (<see cref="PodItemTrade.TradeItem"/>).</summary>
    void TradeItem(byte[] item);

    /// <summary>Root <c>047F:0498</c>(text, 1, 21, 38, 22, 14, 0, 1): the text in the box below the list.</summary>
    void Box(string text);

    /// <summary>Root <c>047F:0D1A</c>: a key wait.</summary>
    void Wait();

    /// <summary>PoD <c>tpov_0108:2254</c>(prompt, DS:5363 'N'): yes.</summary>
    bool YesNo(string prompt);

    /// <summary>PoD <c>tpov_00ec:18ef</c>(member, item): the item taken off the member's list.</summary>
    void Remove(EclCharacter member, byte[] item);

    /// <summary>Root <c>0142:0217</c>(1, 21, 38, 22): the box cleared.</summary>
    void ClearBox();

    /// <summary>PoD <c>tpov_00aa:1b54</c>(item): Halve.</summary>
    void Halve(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1c04</c>(item): Join.</summary>
    void Join(byte[] item);

    /// <summary>PoD <c>tpov_00aa:21e2</c>(item): Sell.</summary>
    void Sell(byte[] item);

    /// <summary>PoD <c>tpov_00aa:2564</c>(var redraw, item): Id.</summary>
    void Id(byte[] item);
}

/// <summary>
/// The rules of PoD's View <c>tpov_00aa:0c9d</c> and Items page <c>tpov_00aa:1067</c> (docs/re/pod-town.md section 17),
/// ported against <c>pod_view_oracle.py</c> ("view", "items"): which View key runs which routine and what each Items
/// entry does on the item. The pages and their menus are the shell's (<see cref="Shell.ShellView"/>,
/// <see cref="Shell.ShellItems"/>; backlog step 18b merge step 9); the original's loops went with the merge.
/// </summary>
public static class PodItemsRules
{
    /// <summary>The View key of a shell entry (the word list DS:2D50: 0 Items, 1 Spells, 2 Trade, 3 Deposit, 4 Drop, 5 Lay,
    /// 6 Cure, 7 Exit); Drop is Deposit (3) in the vault (mode 10).</summary>
    public static int ViewKey(ViewEntry e, byte mode) => e switch
    {
        ViewEntry.Items => PodTownScreens.ViewItems,
        ViewEntry.Spells => PodTownScreens.ViewSpells,
        ViewEntry.Trade => PodTownScreens.ViewTrade,
        ViewEntry.Drop => mode == 10 ? PodTownScreens.ViewDeposit : PodTownScreens.ViewDrop,
        ViewEntry.Heal => PodTownScreens.ViewLay,
        ViewEntry.Cure => PodTownScreens.ViewCure,
        _ => PodTownScreens.ViewExit,
    };

    /// <summary>The shell's entry of a View key.</summary>
    public static ViewEntry ViewEntryOf(int key) => key switch
    {
        PodTownScreens.ViewItems => ViewEntry.Items,
        PodTownScreens.ViewSpells => ViewEntry.Spells,
        PodTownScreens.ViewTrade => ViewEntry.Trade,
        PodTownScreens.ViewDeposit or PodTownScreens.ViewDrop => ViewEntry.Drop,
        PodTownScreens.ViewLay => ViewEntry.Heal,
        PodTownScreens.ViewCure => ViewEntry.Cure,
        _ => ViewEntry.Exit,
    };

    /// <summary>The shell's entries of <see cref="PodTownScreens.ViewEntries"/>.</summary>
    public static IReadOnlyList<ViewEntry> ViewEntries(EclCharacter c, byte mode) =>
        [.. PodTownScreens.ViewEntries(c, mode).Select(ViewEntryOf)];

    /// <summary>The Items key of a shell entry (the word list DS:2DA1: 0 Ready, 1 Use, 2 Trade, 3 Deposit, 4 Drop, 5 Halve,
    /// 6 Join, 7 Sell, 8 Id; 9 Exit); Drop is Deposit (3) in the vault.</summary>
    public static int ItemsKey(ItemsEntry e, byte mode) => e switch
    {
        ItemsEntry.Ready => 0,
        ItemsEntry.Use => 1,
        ItemsEntry.Trade => 2,
        ItemsEntry.Drop => mode == 10 ? 3 : 4,
        ItemsEntry.Halve => 5,
        ItemsEntry.Join => 6,
        ItemsEntry.Sell => 7,
        ItemsEntry.Id => 8,
        _ => 9,
    };

    /// <summary>The shell's entry of an Items key.</summary>
    public static ItemsEntry ItemsEntryOf(int key) => key switch
    {
        0 => ItemsEntry.Ready,
        1 => ItemsEntry.Use,
        2 => ItemsEntry.Trade,
        3 or 4 => ItemsEntry.Drop,
        5 => ItemsEntry.Halve,
        6 => ItemsEntry.Join,
        7 => ItemsEntry.Sell,
        8 => ItemsEntry.Id,
        _ => ItemsEntry.Exit,
    };

    /// <summary>The shell's entries of <see cref="PodTownScreens.ItemsEntries"/>.</summary>
    public static IReadOnlyList<ItemsEntry> ItemsEntries(EclCharacter c, byte mode, byte global1, byte global13, bool fightFlag) =>
        [.. PodTownScreens.ItemsEntries(c, mode, global1, global13, fightFlag).Select(ItemsEntryOf)];

    /// <summary>The Items page stays while the count 0x1A6 is above 0 and the list has items (the program loops forever
    /// on a count above 0 with an empty list: docs/re/original-bugs.md "Items page endless loop"; the page is left).</summary>
    public static bool ItemsOpen(EclCharacter c) => c.PoolsRecord[0x1A6] != 0 && c.Items.Count > 0;

    /// <summary>
    /// PoD <c>tpov_00aa:1067</c>'s entry <paramref name="key"/> on a picked item: 0 Ready; 1 Use (not readied: "Must be
    /// readied"; else a scroll, or an item with power +0x3D above 0 and +0x3E below 0x80: Use, done cleared outside a
    /// fight); 2 Trade after the let-go test; 3 in the vault (mode 10) after the let-go test: the item named, "Your … will
    /// be left in the vault" and a key wait, a copy with its link cleared put at the end of the vault's list
    /// (<paramref name="vault"/>, DS:A7CA), the item taken off (outside the vault only the name); 4 Drop after the let-go
    /// test: the box and "Lose it?" (default No), yes takes it off, the box cleared; 5 Halve; 6 Join; 7 Sell after the
    /// let-go test; 8 Id. Returns done.
    /// </summary>
    public static bool Command(EclCharacter member, byte[] item, int key, byte mode, bool done, List<byte[]> vault,
        PodItemsTexts t, IPodItemsCalls calls)
    {
        switch (key)
        {
            case 0:
                calls.Ready(item);
                break;
            case 1:
                if (item[0x34] == 0)
                {
                    calls.Message(t.MustBeReadied);
                    break;
                }
                if (calls.IsScroll(item) || (item[0x3D] > 0 && item[0x3E] < 0x80))
                {
                    calls.Use(item, ref done);
                    if (mode != 5)
                        done = false;
                }
                break;
            case 2:
                if (calls.LetGo(item))
                    calls.TradeItem(item);
                break;
            case 3:
                if (!calls.LetGo(item))
                    break;
                string name = calls.Name(item);
                if (mode != 10 || !calls.VaultTakes(item))
                    break;
                calls.Box(t.DepositHead + name + t.DepositTail);
                calls.Wait();
                vault.AddRange(DqkItems.Copies(member.PoolsRecord.IsDqk ? member.Items : [], item));
                calls.Remove(member, item);
                break;
            case 4:
                if (!calls.LetGo(item))
                    break;
                calls.Box(t.DropHead + calls.Name(item) + t.DropTail);
                if (calls.YesNo(t.LoseIt))
                    calls.Remove(member, item);
                calls.ClearBox();
                break;
            case 5:
                calls.Halve(item);
                break;
            case 6:
                calls.Join(item);
                break;
            case 7:
                if (calls.LetGo(item))
                    calls.Sell(item);
                break;
            case 8:
                calls.Id(item);
                break;
        }
        if (mode == 5 && member.PoolsRecord.IsDqk && DqkItems.Statue(member))
            done = true; // 0x5DAF1's end test 0x0AF69: a member turned to stone has no more to do on the page
        return done;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's Trade item needs from its host (<see cref="PodViewScreens.TradeItem"/>).</summary>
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
/// PoD's View screens (<c>tpov_00aa</c>; docs/re/pod-town.md section 21), ported one by one against lane H4's oracle
/// <c>pod_view_oracle.py</c>. The paladin entries are <see cref="PodPaladin"/>.
/// </summary>
public static class PodViewScreens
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
/// The texts of PoD's Items page (<see cref="PodViewLoops.ItemsPage"/>), each a Pascal string of the program: the title
/// DS:1738, "Ready Item" DS:1761, the list's heading DS:278C and words DS:2DA1, "Must be readied" DS:17DC, Drop's box
/// DS:178A + name + DS:17B3 and its question DS:13DB, Deposit's box <c>tpov_00aa</c> CS:1047 + name + CS:104D.
/// </summary>
public sealed record PodItemsTexts(string Title, string ReadyItem, string Heading, string Words, string MustBeReadied,
    string DropHead, string DropTail, string LoseIt, string DepositHead, string DepositTail)
{
    public const int DsTitle = 0x1738, DsReadyItem = 0x1761, DsHeading = 0x278C, DsWords = 0x2DA1, DsMustBeReadied = 0x17DC,
        DsDropHead = 0x178A, DsDropTail = 0x17B3, DsLoseIt = 0x13DB, CsDepositHead = 0x1047, CsDepositTail = 0x104D;

    /// <summary>The texts read through <paramref name="ds"/> (a DS address) and <paramref name="cs"/> (a <c>tpov_00aa</c>
    /// CS offset).</summary>
    public static PodItemsTexts Read(Func<int, string> ds, Func<int, string> cs) => new(ds(DsTitle), ds(DsReadyItem),
        ds(DsHeading), ds(DsWords), ds(DsMustBeReadied), ds(DsDropHead), ds(DsDropTail), ds(DsLoseIt), cs(CsDepositHead),
        cs(CsDepositTail));
}

/// <summary>What PoD's View loop needs from its host (<see cref="PodViewLoops.View"/>); the names are the oracle's
/// (<c>tools/scripts/pod_view_oracle.py</c>).</summary>
public interface IPodViewCalls
{
    /// <summary>DS:AAE5, the menus' lit word.</summary>
    byte Lit { get; set; }

    /// <summary>PoD <c>tpov_00aa:0041</c>: the character page of DS:9CEE.</summary>
    void Page();

    /// <summary>The words of DS:2D50 added by code (<c>tpov_0108:00ab</c>), then the menu <c>tpov_0108:1009</c>(CS:0C9C "",
    /// DS:2D50, 0, 0): the key (an entry's code, 7 Exit; Escape 0x1B).</summary>
    byte Menu(IReadOnlyList<int> entries);

    /// <summary>PoD <c>tpov_00aa:1067</c>(var done): the Items page.</summary>
    void ItemsPage(ref bool done);

    /// <summary>PoD <c>tpov_00aa:30f3</c>(0, 0, var, var): the memorised spells' list (its answer unused).</summary>
    void Spells();

    /// <summary>PoD <c>tpov_00aa:274e</c>: Trade money (<see cref="PodCoinScreens.TradeMoney"/>).</summary>
    void TradeMoney();

    /// <summary>PoD <c>tpov_00aa:2a8a</c>(1): Deposit / Drop money with the page (<see cref="PodCoinScreens.DropMoney"/>).</summary>
    void DropMoney();

    /// <summary>PoD <c>tpov_00aa:063d</c>: the page's money box.</summary>
    void Money();

    /// <summary>PoD <c>tpov_00aa:3332</c>(member): the paladin's Lay (<see cref="PodPaladin.Lay"/>).</summary>
    void Lay(EclCharacter member);

    /// <summary>PoD <c>tpov_00aa:3455</c>(member): the paladin's Cure (<see cref="PodPaladin.Cure"/>).</summary>
    void Cure(EclCharacter member);

    /// <summary>PoD <c>tpov_0135:00e5</c>: the fight's screen again (on leaving in a fight).</summary>
    void FightScreen();

    /// <summary>PoD <c>tpov_00ec:2ed1</c>: the text area cleared.</summary>
    void Clear();
}

/// <summary>What PoD's Items page needs from its host (<see cref="PodViewLoops.ItemsPage"/>); the names are the oracle's.</summary>
public interface IPodItemsCalls
{
    /// <summary>DS:AAE5, the list's lit word.</summary>
    byte Lit { get; set; }

    /// <summary>The words of DS:2DA1 added by code (<c>tpov_0108:00ab</c>).</summary>
    void Entries(IReadOnlyList<int> entries);

    /// <summary>PoD <c>tpov_00ec:0484</c>(0, 0, column, 0, item, member): the item's name (with the Ready column).</summary>
    string Name(byte[] item, bool column);

    /// <summary>Root <c>0142:01EF</c>: the screen cleared.</summary>
    void Cls();

    /// <summary>PoD <c>tpov_00ec:1c22</c>(1, 1, 1, member): the member's name line.</summary>
    void NameLine(EclCharacter member);

    /// <summary>Root <c>047F:0354</c>(text, x, y, colour, 0).</summary>
    void Text(string text, byte x, byte y, byte colour);

    /// <summary>PoD <c>tpov_0108:1d45</c>(DS:278C, DS:2DA1, 1, 5, 38, 22, the item list, 1, 8, var redraw, var index, var
    /// picked): the key (an entry's code, 9 Exit; Escape 0x1B) and the picked row (null: none). <paramref name="top"/> is
    /// the var index (the caller's local <c>[bp-0xF]</c>, 0 at the page's start, read s187): the lit row the list opens on
    /// and leaves lit, so the list shows again on the row last picked (the list's top row is DS:AAE3).</summary>
    (byte Key, int? Row) List(IReadOnlyList<string> rows, ref bool redraw, ref ushort top);

    /// <summary>PoD <c>tpov_00aa:1845</c>(item): Ready (<see cref="PodReady"/>).</summary>
    void Ready(byte[] item);

    /// <summary>PoD <c>tpov_00ec:1aac</c>(text): a line on the message row.</summary>
    void Message(string text);

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): a scroll.</summary>
    bool IsScroll(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1e0a</c>(var done, item): Use (<see cref="PodUse"/>).</summary>
    void Use(byte[] item, ref bool done);

    /// <summary>PoD <c>tpov_00aa:0f54</c>(item): the let-go test (<see cref="PodItems.CanLetGo"/>).</summary>
    bool LetGo(byte[] item);

    /// <summary>PoD <c>tpov_00aa:1a95</c>(item): Trade (<see cref="PodViewScreens.TradeItem"/>).</summary>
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
    void Id(byte[] item, ref bool redraw);

    /// <summary>PoD <c>tpov_00ec:0ebf</c>(member): the stat pass (the item count 0x1A6 recounted).</summary>
    void Recount(EclCharacter member);
}

/// <summary>
/// PoD's View loop <c>tpov_00aa:0c9d</c> and Items page loop <c>tpov_00aa:1067</c> (docs/re/pod-town.md section 17),
/// ported whole against <c>pod_view_oracle.py</c> ("view", "items"); the routines behind the entries are the host's.
/// </summary>
public static class PodViewLoops
{
    /// <summary>The Items page's list box (1..38 × 5..22, Exit, last word 8).</summary>
    public static readonly PodListBox ItemsBox = new(1, 5, 38, 22, true, 8);

    /// <summary>
    /// PoD <c>tpov_00aa:0c9d</c>(var done) for the member DS:9CEE / DS:82DE (<paramref name="member"/>): done := 0,
    /// DS:82E2 := the member (<paramref name="lastTraded"/>), the page; then until the key is 7 (Exit; Escape counts as
    /// Exit when DS:AAE6 is set, <paramref name="escapeLeaves"/>) or done is set: the entries
    /// (<see cref="PodTownScreens.ViewEntries"/>), the menu with the routine's own lit word (1 at the start, kept between
    /// menus), and the key's entry: 0 the Items page, 1 the spells' list, 2 Trade money, 3 / 4 Deposit / Drop money and
    /// the money box, 5 Lay, 6 Cure; any other key does nothing. The page is drawn again after keys 0..2 unless done.
    /// On leaving: in a fight (mode 5) the fight's screen, then the text area cleared.
    /// </summary>
    public static void View(EclCharacter member, byte mode, bool escapeLeaves, ref bool done,
        ref EclCharacter? lastTraded, IPodViewCalls calls)
    {
        done = false;
        byte key = 0xFF;
        lastTraded = member;
        calls.Page();
        byte lit = 1;
        while (key != 7 && !done)
        {
            calls.Lit = lit;
            key = calls.Menu(PodTownScreens.ViewEntries(member, mode));
            if (escapeLeaves && key == 0x1B)
                key = 7;
            lit = calls.Lit;
            switch (key)
            {
                case 0:
                    calls.ItemsPage(ref done);
                    break;
                case 1:
                    calls.Spells();
                    break;
                case 2:
                    calls.TradeMoney();
                    break;
                case 3:
                case 4:
                    calls.DropMoney();
                    calls.Money();
                    break;
                case 5:
                    calls.Lay(member);
                    break;
                case 6:
                    calls.Cure(member);
                    break;
            }
            if (!done && key < 3)
                calls.Page();
        }
        if (mode == 5)
            calls.FightScreen();
        calls.Clear();
    }

    /// <summary>
    /// PoD <c>tpov_00aa:1067</c>(var done) for the member DS:9CEE (<paramref name="member"/>). Until the key is 9 (Exit;
    /// Escape when <paramref name="escapeLeaves"/>), done is set or the count 0x1A6 is 0: the entries
    /// (<see cref="PodTownScreens.ItemsEntries"/>; <paramref name="fightFlag"/>: the combat record's byte 2), every item
    /// named with the Ready column; the heading drawn on the first pass, after Trade or a Use that leaves done clear, and
    /// whenever DS:A7DD (<paramref name="redrawAll"/>) is set (the screen cleared, the name line, the title at the name's
    /// length + 4 on row 1 in colour 10, "Ready Item" at (1, 3) in 15; the list's redraw set, DS:A7DD cleared); the list
    /// with the routine's own lit word; then on a picked item the key's entry: 0 Ready; 1 Use (not readied: "Must be
    /// readied"; else a scroll, or an item with power +0x3D above 0 and +0x3E below 0x80: Use, done cleared outside a
    /// fight, the heading drawn again unless done); 2 Trade after the let-go test (the heading again either way); 3 in the
    /// vault (mode 10) after the let-go test: the item named, "Your … will be left in the vault" and a key wait, a copy
    /// with its link cleared put at the end of the vault's list (<paramref name="vault"/>, DS:A7CA), the item taken off,
    /// the list redrawn (outside the vault only the name); 4 Drop after the let-go test: the box and "Lose it?" (default
    /// No), yes takes it off and redraws the list, the box cleared; 5 Halve; 6 Join; 7 Sell after the let-go test; 8 Id.
    /// Then the stat pass, and the list redrawn when the count changed.
    /// Original bug fixed (docs/re/original-bugs.md "Items page endless loop"): with a count above 0 and an empty list the
    /// program loops forever; the page is left.
    /// </summary>
    public static void ItemsPage(EclCharacter member, byte mode, byte global1, byte global13, bool fightFlag,
        bool escapeLeaves, ref bool done, ref bool redrawAll, List<byte[]> vault, PodItemsTexts t, IPodItemsCalls calls)
    {
        ushort top = 0;
        bool redraw = true, heading = true;
        byte key = 0xFF, lit = 1;
        while (key != 9 && !done)
        {
            byte count = member.Record[0x1A6];
            if (count == 0)
                return;
            if (member.Items.Count == 0)
                return; // the program loops forever here (an original bug): left
            calls.Entries(PodTownScreens.ItemsEntries(member, mode, global1, global13, fightFlag));
            var rows = member.Items.Select(it => calls.Name(it, true)).ToList();
            if (heading || redrawAll)
            {
                calls.Cls();
                calls.NameLine(member);
                calls.Text(t.Title, (byte)(member.Record[0] + 4), 1, 10);
                calls.Text(t.ReadyItem, 1, 3, 15);
                redraw = true;
                heading = false;
                redrawAll = false;
            }
            calls.Lit = lit;
            var items = member.Items.ToList();
            (key, int? row) = calls.List(rows, ref redraw, ref top);
            lit = calls.Lit;
            if (escapeLeaves && key == 0x1B)
                key = 9;
            if (row is { } r && r >= 0 && r < items.Count)
                Entry(member, items[r], key, mode, ref done, ref redraw, ref heading, vault, t, calls);
            calls.Recount(member);
            if (member.Record[0x1A6] != count)
                redraw = true;
        }
    }

    private static void Entry(EclCharacter member, byte[] item, byte key, byte mode, ref bool done, ref bool redraw,
        ref bool heading, List<byte[]> vault, PodItemsTexts t, IPodItemsCalls calls)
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
                    if (!done)
                        heading = true;
                }
                break;
            case 2:
                if (calls.LetGo(item))
                    calls.TradeItem(item);
                heading = true;
                break;
            case 3:
                if (!calls.LetGo(item))
                    break;
                string name = calls.Name(item, false);
                if (mode != 10)
                    break;
                calls.Box(t.DepositHead + name + t.DepositTail);
                calls.Wait();
                var copy = item.ToArray();
                copy[0x2A] = copy[0x2B] = copy[0x2C] = copy[0x2D] = 0;
                vault.Add(copy);
                calls.Remove(member, item);
                redraw = true;
                break;
            case 4:
                if (!calls.LetGo(item))
                    break;
                calls.Box(t.DropHead + calls.Name(item, false) + t.DropTail);
                if (calls.YesNo(t.LoseIt))
                {
                    calls.Remove(member, item);
                    redraw = true;
                }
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
                calls.Id(item, ref redraw);
                break;
        }
    }
}

using System.Globalization;
using System.Text;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's town screens as Core screen models (docs/re/pod-town.md section 17): the shop menu PoD
/// <c>tpov_0052:071e</c>, Buy's list PoD <c>tpov_0052:00d2</c> with the funds lines PoD <c>tpov_0052:0020</c>, the
/// View menu PoD <c>tpov_00aa:0c9d</c> with its Lay and Cure tests PoD <c>tpov_00aa:3249</c> / <c>:32af</c>, the Items
/// page's entries and rows PoD <c>tpov_00aa:1067</c>, the money Take list PoD <c>tpov_00b5:0b93</c>. The words are the
/// program's (data segment Pascal strings); the menus' widgets (<c>tpov_0108</c>) add " Exit" where the word lists have
/// none. Confirmed against DOSBox-X text cells (PodTownScreenTests, fixtures <c>pod/dosbox-v1.10/town</c>).
/// </summary>
public static class PodTownScreens
{
    /// <summary>DS Pascal strings: the shop menu's words, the View menu's, the Items page's, Buy's heading and word, the
    /// coin names (11 bytes each), the Take list's heading and word.</summary>
    public const int ShopWords = 0x3081, ViewWords = 0x2D50, ItemsWords = 0x2DA1, BuyHeading = 0x2AC0, BuyWords = 0x3058,
        CoinNames = 0x1123, TakeHeading = 0x166B, TakeWords = 0x2B8D;

    /// <summary>The View menu's entries (indices into <see cref="ViewWords"/>).</summary>
    public const int ViewItems = 0, ViewSpells = 1, ViewTrade = 2, ViewDeposit = 3, ViewDrop = 4, ViewLay = 5, ViewCure = 6,
        ViewExit = 7;

    /// <summary>A data-segment Pascal string.</summary>
    public static string Text(Func<int, byte> ds, int at)
    {
        int n = ds(at);
        var b = new byte[n];
        for (int i = 0; i < n; i++)
            b[i] = ds((at + 1 + i) & 0xFFFF);
        return Encoding.Latin1.GetString(b);
    }

    /// <summary>The words of a menu's word string, by index.</summary>
    public static string[] Words(Func<int, byte> ds, int at) => Text(ds, at).Split(' ');

    /// <summary>A horizontal menu's bottom line: the heading, then the entries' words with a space between.</summary>
    public static string MenuLine(string heading, IEnumerable<string> words) => heading + string.Join(" ", words);

    /// <summary>PoD <c>tpov_0052:071e</c>'s menu entries (Buy View Take Pool Share Appraise Exit): all seven while the
    /// pool holds money (<c>tpov_00b5:0e45</c>), else without Take (2) and Share (4).</summary>
    public static IReadOnlyList<int> ShopEntries(bool poolHasMoney) =>
        poolHasMoney ? [0, 1, 2, 3, 4, 5, 6] : [0, 1, 3, 5, 6];

    /// <summary>
    /// PoD <c>tpov_0052:0020</c>: row 20 "Personal funds:" and row 21 "Pooled funds:  " (CS:0000 / CS:0010 of the unit,
    /// <paramref name="personalLabel"/> / <paramref name="pooledLabel"/>), each followed by the amount right-aligned in
    /// 10 columns (root 047F:0FF0): the member's platinum word 0x14B, the pool's platinum dword DS:A7BE (a signed
    /// longint); at column 1, colour 15. The padding routine keeps the first 10 characters of a longer number (a pool of
    /// -2147483643 shows "-214748364"; the oracle's).
    /// </summary>
    public static (string Personal, string Pooled) Funds(string personalLabel, string pooledLabel, ushort platinum, uint pool) =>
        (personalLabel + Right(platinum.ToString(CultureInfo.InvariantCulture), 10),
         pooledLabel + Right(unchecked((int)pool).ToString(CultureInfo.InvariantCulture), 10));

    private static string Right(string s, int width) => s.Length >= width ? s[..width] : new string(' ', width - s.Length) + s;

    /// <summary>
    /// PoD <c>tpov_0052:00d2</c>'s row for a stock item (rows 1.., column 1, the list window 18..38): a value word +0x3A of
    /// 0 is set to 1 in the item first; the price by the class global byte 0x27 (<see cref="PodShop.Price"/>); the row is
    /// <see cref="CotabVenues.ListRow"/> over the item's name as the shop screen built it (PoD <c>tpov_00ec:0484</c>,
    /// no Ready column). The heading line is "items : " + "Buy" + " Exit".
    /// </summary>
    public static string BuyRow(byte[] item, string name, int priceClass)
    {
        if (item[0x3A] == 0 && item[0x3B] == 0)
            item[0x3A] = 1;
        return PodShop.ListRow(name, PodShop.Price(item, priceClass));
    }

    /// <summary>PoD <c>tpov_00aa:3249</c>: Lay on hands is offered: a paladin (class 0xAE = 3), or a paladin level
    /// 0x15B above 0 while the dual class's old classes are active (<c>tpov_0102:0c12</c>); not in a fight (DS:880C =
    /// 5); status 0x1ED = 0; no effect 0x6D (used today) (<c>tpov_00ec:27c1</c>).</summary>
    public static bool CanLay(EclCharacter c, byte mode) =>
        Paladin(c.Record) && mode != 5 && c.Record[0x1ED] == 0 && !c.Effects.Any(e => e[0] == 0x6D);

    /// <summary>PoD <c>tpov_00aa:32af</c>: Cure is offered: the same paladin test, mode and status, and cures left 0xAF
    /// above 0.</summary>
    public static bool CanCure(EclCharacter c, byte mode) =>
        Paladin(c.Record) && mode != 5 && c.Record[0x1ED] == 0 && c.Record[0xAF] > 0;

    private static bool Paladin(byte[] r) => r[0xAE] == 3 || (r[0x15B] > 0 && PodTraining.DualClassActive(r));

    /// <summary>
    /// PoD <c>tpov_00aa:0c9d</c>'s menu entries (the word list DS:2D50: Items Spells Trade Deposit Drop Lay Cure Exit) for
    /// the member DS:82DE: Items with an item; Spells with a memorised spell (0x1E..0xAA AND 0x7F above 0); Trade with
    /// money (a word 0x14B..0x14F above 0), not in a fight, and the member not an NPC who cannot trade (0x147 below 0x80,
    /// or 0x1EE = 0, or status 0x1ED = 1); with money Deposit in the vault (mode 10), else Drop; Lay
    /// (<see cref="CanLay"/>); Cure (<see cref="CanCure"/>); Exit.
    /// </summary>
    public static IReadOnlyList<int> ViewEntries(EclCharacter c, byte mode)
    {
        var r = c.Record;
        var list = new List<int>();
        bool spells = false, money = false;
        for (int k = 0; k <= 0x8C; k++)
            if ((r[0x1E + k] & 0x7F) > 0)
                spells = true;
        for (int k = 0; k <= 2; k++)
            if (c.Word(0x14B + 2 * k) > 0)
                money = true;
        if (c.Items.Count > 0)
            list.Add(ViewItems);
        if (spells)
            list.Add(ViewSpells);
        if ((r[0x147] < 0x80 || r[0x1EE] == 0 || r[0x1ED] == 1) && money && mode != 5)
            list.Add(ViewTrade);
        if (money)
            list.Add(mode == 10 ? ViewDeposit : ViewDrop);
        if (CanLay(c, mode))
            list.Add(ViewLay);
        if (CanCure(c, mode))
            list.Add(ViewCure);
        list.Add(ViewExit);
        return list;
    }

    /// <summary>
    /// PoD <c>tpov_00aa:1067</c>'s entries (the word list DS:2DA1: Ready Use Trade Deposit Drop Halve Join Sell Id; the
    /// widget adds Exit) for the member DS:9CEE while it has items: Ready; Use when 0x1EE ≠ 0, the global byte 1 is 0 and
    /// the mode is 2, 3 or 4, or a fight (5) whose combat record (+0x1E7) byte 2 is set (<paramref name="fightFlag"/>);
    /// Trade unless an NPC who cannot trade (as <see cref="ViewEntries"/>) or in a fight; Deposit in the vault (10),
    /// else Drop; Halve with fewer than 16 items; Join; Sell in a shop (mode 1, global byte 0x13 ≠ 1) unless that NPC;
    /// Id in a shop.
    /// </summary>
    public static IReadOnlyList<int> ItemsEntries(EclCharacter c, byte mode, byte global1, byte global13, bool fightFlag)
    {
        var r = c.Record;
        bool trades = r[0x147] < 0x80 || r[0x1EE] == 0 || r[0x1ED] == 1;
        var list = new List<int> { 0 };
        if (r[0x1EE] != 0 && global1 == 0 && (mode is 2 or 3 or 4 || (mode == 5 && fightFlag)))
            list.Add(1);
        if (trades && mode != 5)
            list.Add(2);
        list.Add(mode == 10 ? 3 : 4);
        if (r[0x1A6] < 0x10)
            list.Add(5);
        list.Add(6);
        if (trades && mode == 1 && global13 != 1)
            list.Add(7);
        if (mode == 1 && global13 != 1)
            list.Add(8);
        return list;
    }

    /// <summary>The Items page's item rows (from row 5, column 1): each item's name with the Ready column (PoD
    /// <c>tpov_00ec:0484</c> with the column flag), in list order.</summary>
    public static IReadOnlyList<string> ItemRows(EclCharacter c, Func<int, string> word, bool detect) =>
        c.Items.Select(it => PodItemNames.Compose(it, word, detect, column: true)).ToList();

    /// <summary>
    /// PoD <c>tpov_00b5:0b93</c>'s list (window rows 2..8 at column 2; heading "select type of coin " DS:166B, word
    /// "Select" DS:2B8D, the widget's Exit): a row per coin kind whose pool dword DS:A7BE + 4k is above 0 (signed),
    /// the coin's name (DS:1123 + 11k), " " and the amount; each new row goes in front, so jewelry comes first.
    /// </summary>
    public static IReadOnlyList<string> TakeRows(uint[] pool, Func<int, string> coinName)
    {
        var rows = new List<string>();
        for (int k = 0; k <= 2; k++)
            if (unchecked((int)pool[k]) > 0)
                rows.Insert(0, coinName(k) + " " + unchecked((int)pool[k]).ToString(CultureInfo.InvariantCulture));
        return rows;
    }
}

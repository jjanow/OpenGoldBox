using System.Text;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The shop's texts (data segment Pascal strings of PoD v1.10, read by the host): the funds labels
/// (<c>tpov_0052</c> CS:0000 / CS:0010), Buy's lines DS:2297 (a counted item) / DS:22C0, "not enough" DS:22E9, and the
/// two lines of the question when the pool still holds money DS:2312 / DS:2363.</summary>
public sealed record PodShopTexts(string Personal, string Pooled, string BuysCounted, string Buys, string NotEnough,
    string LeftMoney, string GoBack)
{
    public const int DsBuysCounted = 0x2297, DsBuys = 0x22C0, DsNotEnough = 0x22E9, DsLeftMoney = 0x2312, DsGoBack = 0x2363;

    /// <summary>The texts read through <paramref name="ds"/> (a DS address) and <paramref name="cs"/> (a <c>tpov_0052</c>
    /// CS offset).</summary>
    public static PodShopTexts Read(Func<int, string> ds, Func<int, string> cs) => new(cs(0x0000), cs(0x0010),
        ds(DsBuysCounted), ds(DsBuys), ds(DsNotEnough), ds(DsLeftMoney), ds(DsGoBack));
}

/// <summary>What PoD's shop menu needs from its host (<see cref="PodShopLoops.Menu"/>); the names are the oracle's
/// (<c>tools/scripts/pod_shop_loops_oracle.py</c>).</summary>
public interface IPodShopCalls
{
    /// <summary>DS:880C, the game mode, and DS:880D, where the shop keeps the old one.</summary>
    byte GameMode { get; set; }
    byte PreviousMode { get; set; }

    /// <summary>DS:C578 (0 while the first clear runs, then 1).</summary>
    byte C578 { get; set; }

    /// <summary>DS:AE62 (cleared at the start).</summary>
    byte Ae62 { set; }

    /// <summary>DS:AAE5, the menu's lit word; DS:AAE6, the menu's extended-key flag (Up / Down / Escape).</summary>
    byte Lit { get; set; }
    byte Extended { get; }

    /// <summary>The stock: the treasure list DS:A7CA.</summary>
    IReadOnlyList<byte[]> Stock { get; }

    /// <summary>PoD <c>tpov_00ec:2ed1</c>: the text area cleared.</summary>
    void Clear();

    /// <summary>PoD <c>tpov_00ec:07c0</c>(DS:9CEE): the party list drawn.</summary>
    void Party();

    /// <summary>Root <c>0670:046E</c>(DS:A7BE, 12): the pool's three dwords cleared.</summary>
    void ClearPool();

    /// <summary>PoD <c>tpov_00ec:0484</c>(0, 0, 0, 0, item, nil): the item's name.</summary>
    void Name(byte[] item);

    /// <summary>PoD <c>tpov_00b5:0e45</c>: the pool holds money (any of its dwords not 0).</summary>
    bool PoolHasMoney();

    /// <summary>PoD <c>tpov_0108:00cb</c>(n): the word table, all of the first n + 1 entries.</summary>
    void ListInit(byte n);

    /// <summary>PoD <c>tpov_0108:00ab</c>(var, code): one entry added.</summary>
    void Add(byte code);

    /// <summary>PoD <c>tpov_0108:1009</c>(DS:278C, DS:3081, 1, 0): the key (an entry's code; Up / Down / Escape with
    /// <see cref="Extended"/>).</summary>
    byte Menu();

    /// <summary>PoD <c>tpov_00aa:2f7b</c>(key): Up / Down pick the member.</summary>
    void MemberKey(byte key);

    /// <summary>PoD <c>tpov_0052:0484</c>: Buy (<see cref="PodShopLoops.Buy"/>).</summary>
    void Buy();

    /// <summary>PoD <c>tpov_00aa:0c9d</c>(var done): the View page (<see cref="PodViewLoops.View"/>).</summary>
    void View();

    /// <summary>PoD <c>tpov_00b5:0b93</c>, <c>:0453</c>, <c>:0567</c>: Take, Pool, Share.</summary>
    void Take();
    void Pool();
    void Share();

    /// <summary>PoD <c>tpov_00b5:0eb7</c>(var flag): Appraise; the flag after.</summary>
    bool Appraise();

    /// <summary>Root <c>047F:0498</c>(text, 1, 17, 38, 22, colour, 0, flag): a text in the box below.</summary>
    void Box(string text, byte colour, byte flag);

    /// <summary>PoD <c>tpov_0108:2254</c>(DS:278C, DS:5362 'Y'): the answer is not DS:5363 ('N').</summary>
    bool Yes();

    /// <summary>Root <c>047F:0F07</c>(1, 17, 38, 22): the box cleared.</summary>
    void ClearBox();
}

/// <summary>What PoD's Buy needs from its host (<see cref="PodShopLoops.Buy"/>); the names are the oracle's.</summary>
public interface IPodBuyCalls
{
    /// <summary>DS:9CEE, the member who buys.</summary>
    EclCharacter Current { get; }

    /// <summary>The pool's platinum dword DS:A7BE.</summary>
    ref uint PoolPlatinum { get; }

    /// <summary>The price class: global byte 0x27.</summary>
    int PriceClass { get; }

    /// <summary>DS:AAE5, the list's lit word; DS:AAE6, its extended-key flag (Exit and Escape); DS:7FF8, the list's
    /// redraw flag.</summary>
    byte Lit { get; set; }
    byte Extended { get; }
    byte Redraw { get; set; }

    /// <summary>The stock: the treasure list DS:A7CA.</summary>
    IReadOnlyList<byte[]> Stock { get; }

    /// <summary>Root <c>0142:00d4</c>(0): the screen's frame.</summary>
    void Screen();

    /// <summary>Root <c>047F:0354</c>(text, x, y, colour, 0).</summary>
    void Text(string text, byte x, byte y, byte colour);

    /// <summary>PoD <c>tpov_0108:00cb</c>(0).</summary>
    void ListInit(byte n);

    /// <summary>PoD <c>tpov_0108:1d45</c>(DS:2AC0 "items : ", DS:3058 "Buy", 1, 1, 38, 18, the stock, 1, 0, var
    /// DS:7FF8, var top, var picked): the key (0x1B for Exit and Escape) and the picked node (in: the lit one).</summary>
    byte List(ref ushort top, ref byte[]? picked);

    /// <summary>PoD <c>tpov_00ec:0484</c>(0, 0, 0, 0, item, nil): the item's name.</summary>
    void Name(byte[] item);

    /// <summary>PoD <c>tpov_0052:035e</c>(var refused, item): the copy step (<see cref="PodShop.Copy"/>); true when
    /// refused (its own message).</summary>
    bool Copy(byte[] item);

    /// <summary>PoD <c>tpov_00ec:007f</c>(text): a line on the message row.</summary>
    void Message(string text);
}

/// <summary>
/// PoD v1.10's shop loops, ported whole (docs/re/pod-town.md section 17): the menu <c>tpov_0052:071e</c> and Buy
/// <c>tpov_0052:0484</c> with its list <c>:00d2</c> and funds lines <c>:0020</c>. Confirmed against
/// <c>tools/scripts/pod_shop_loops_oracle.py</c> (PodShopLoopsProgramTests).
/// </summary>
public static class PodShopLoops
{
    public const byte Escape = 0x1B, KeyUp = 0x48, KeyDown = 0x50;

    /// <summary>
    /// PoD <c>tpov_0052:071e</c>: DS:880D := DS:880C, DS:880C := 1; the text area cleared (DS:C578 0 while it runs), the
    /// party list, the pool cleared, DS:AE62 := 0, the stock named. Each pass: the entries (all seven with money in the
    /// pool, else without Take 2 and Share 4), the menu with the lit word kept between passes; an extended Up / Down
    /// picks the member (no entry), an extended Escape is Exit. 0 Buy, 1 View, 2 Take, 3 Pool, 4 Share, 5 Appraise,
    /// 6 Exit: with money in the pool the two lines and the question (No leaves, Yes clears the box), else leaves.
    /// After Buy, Take and Appraise the text area is cleared, after Pool too when the last Appraise's flag is set
    /// (<b>machine artifact</b>: before any Appraise the program reads the stack's leftover; taken as 0); then the
    /// party list. On leaving DS:880C := DS:880D.
    /// </summary>
    public static void Menu(IPodShopCalls k, PodShopTexts texts)
    {
        k.PreviousMode = k.GameMode;
        k.GameMode = 1;
        k.C578 = 0;
        k.Clear();
        k.C578 = 1;
        k.Party();
        k.ClearPool();
        k.Ae62 = 0;
        bool done = false;
        foreach (var item in k.Stock)
            k.Name(item);
        byte lit = 1;
        bool appraised = false;
        do
        {
            if (k.PoolHasMoney())
                k.ListInit(6);
            else
            {
                for (byte i = 0; ; i++)
                {
                    if (i != 2 && i != 4)
                        k.Add(i);
                    if (i == 6)
                        break;
                }
            }
            k.Lit = lit;
            byte key = k.Menu();
            lit = k.Lit;
            if (k.Extended != 0)
            {
                if (key is KeyUp or KeyDown)
                {
                    k.MemberKey(key);
                    key = 0xFF;
                }
                else if (key == Escape)
                    key = 6;
            }
            switch (key)
            {
                case 0: k.Buy(); break;
                case 1: k.View(); break;
                case 2: k.Take(); break;
                case 3: k.Pool(); break;
                case 4: k.Share(); break;
                case 5: appraised = k.Appraise(); break;
                case 6:
                    if (!k.PoolHasMoney())
                        done = true;
                    else
                    {
                        k.Box(texts.LeftMoney, 10, 1);
                        k.Box(texts.GoBack, 15, 0);
                        if (!k.Yes())
                            done = true;
                        else
                            k.ClearBox();
                    }
                    break;
            }
            if (key is 0 or 2 or 5 || (key == 3 && appraised))
                k.Clear();
            k.Party();
        }
        while (!done);
        k.GameMode = k.PreviousMode;
    }

    /// <summary>
    /// PoD <c>tpov_0052:0484</c>: the frame, DS:7FF8 := 1, the lit node the stock's first, top 0; each pass the funds
    /// lines (<see cref="PodTownScreens.Funds"/>, rows 20 / 21, colour 15), the list <see cref="List"/>; Exit or Escape
    /// (0x1B with DS:AAE6) leaves; else the picked item's price (<see cref="PodShop.Price"/>) is paid by the member, or by
    /// the member and the pool (<see cref="PodShop.Buy"/>), after the copy step took the item; the line
    /// "name buys item" (a counted item DS:2297, else DS:22C0) or "not enough" DS:22E9.
    /// <b>Original bug, fixed</b> (original-bugs.md "Buy with an empty stock"): a word with no node (only from an empty
    /// stock) makes the program buy the item at 0000:0000, again on every pass without a key; the engine leaves.
    /// </summary>
    public static void Buy(IPodBuyCalls k, PodShopTexts texts)
    {
        byte[]? picked = k.Stock.Count > 0 ? k.Stock[0] : null;
        ushort top = 0;
        k.Screen();
        k.Redraw = 1;
        while (true)
        {
            var who = k.Current;
            var (personal, pooled) = PodTownScreens.Funds(texts.Personal, texts.Pooled, who.Word(PodShop.Platinum), k.PoolPlatinum);
            k.Text(personal, 1, 20, 15);
            k.Text(pooled, 1, 21, 15);
            byte key = List(k, ref top, ref picked);
            if (key == Escape && k.Extended != 0)
                return;
            if (picked is not { } item)
                return; // the fix above
            ushort price = PodShop.Price(item, k.PriceClass);
            var r = PodShop.Buy(who, ref k.PoolPlatinum, price, () => !k.Copy(item));
            if (r == PodShop.BuyResult.Bought)
                k.Message(who.Name + (item[0x39] > 0 ? texts.BuysCounted : texts.Buys) + Name(item));
            else if (r == PodShop.BuyResult.NotEnoughMoney)
                k.Message(texts.NotEnough);
        }
    }

    /// <summary>
    /// PoD <c>tpov_0052:00d2</c>: per stock item a value word of 0 set to 1, the 30-column row (<see cref="PodShop.ListRow"/>
    /// over the item's name, the price by the class with its count) written into the item's name field; DS:AAE5 := 0, the
    /// list window; then every item named again.
    /// </summary>
    public static byte List(IPodBuyCalls k, ref ushort top, ref byte[]? picked)
    {
        foreach (var item in k.Stock)
            SetName(item, PodTownScreens.BuyRow(item, Name(item), k.PriceClass));
        k.Lit = 0;
        k.ListInit(0);
        byte key = k.List(ref top, ref picked);
        foreach (var item in k.Stock)
            k.Name(item);
        return key;
    }

    /// <summary>An item's name field (+0, a Pascal string).</summary>
    public static string Name(byte[] item) => Encoding.Latin1.GetString(item, 1, Math.Min((int)item[0], 0x28));

    private static void SetName(byte[] item, string row)
    {
        var b = Encoding.Latin1.GetBytes(row);
        item[0] = (byte)b.Length;
        Array.Copy(b, 0, item, 1, b.Length);
    }
}

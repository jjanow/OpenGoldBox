using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>A list window's place and flags for PoD's <c>tpov_0108:1d45</c> (left, top, right, bottom, the Exit flag, the
/// last word): the coin lists of <see cref="PodCoinScreens"/>.</summary>
public readonly record struct PodListBox(byte Left, byte Top, byte Right, byte Bottom, bool Exit, byte Last);

/// <summary>
/// The texts PoD's coin screens use (each a Pascal string of the program): the coin names DS:1123 + 11k, the parser's
/// labels <c>tpov_00b5</c> CS:0ADF / 0AD9 / 0AE9 (platinum, gems, jewelry, each with its trailing space), "How much "
/// DS:1575, "How many " DS:1523 (Take's gems), the question tails DS:16BD (trade), DS:194D (drop), DS:1976 (deposit),
/// DS:154C (take), Trade's pick prompt DS:1694, the list's heading DS:166B and word DS:2B8D.
/// </summary>
public sealed record PodCoinTexts(IReadOnlyList<string> CoinNames, IReadOnlyList<string> Labels, string HowMuch,
    string HowMany, string TradeTail, string DropTail, string DepositTail, string TakeTail, string TradeTo,
    string Heading, string Word)
{
    /// <summary>The DS and CS addresses of the texts (DS: the data segment; CS: <c>tpov_00b5</c>).</summary>
    public const int DsCoinNames = 0x1123, CoinNameSize = 11, DsHowMuch = 0x1575, DsHowMany = 0x1523,
        DsTradeTail = 0x16BD, DsDropTail = 0x194D, DsDepositTail = 0x1976, DsTakeTail = 0x154C, DsTradeTo = 0x1694,
        DsHeading = 0x166B, DsWord = 0x2B8D;

    /// <summary>The labels' CS offsets in <c>tpov_00b5</c>, by kind (platinum, gems, jewelry).</summary>
    public static readonly int[] CsLabels = [0x0ADF, 0x0AD9, 0x0AE9];

    /// <summary>The texts read through <paramref name="ds"/> (a Pascal string at a DS address) and <paramref name="cs"/>
    /// (one at a <c>tpov_00b5</c> CS offset).</summary>
    public static PodCoinTexts Read(Func<int, string> ds, Func<int, string> cs) => new(
        [.. Enumerable.Range(0, PodMoney.Kinds).Select(k => ds(DsCoinNames + CoinNameSize * k))],
        [.. CsLabels.Select(cs)], ds(DsHowMuch), ds(DsHowMany), ds(DsTradeTail), ds(DsDropTail), ds(DsDepositTail),
        ds(DsTakeTail), ds(DsTradeTo), ds(DsHeading), ds(DsWord));
}

/// <summary>What PoD's coin screens need from their host (<see cref="PodCoinScreens"/>); the names are the oracle's
/// (<c>tools/scripts/pod_view_oracle.py</c>).</summary>
public interface IPodCoinCalls
{
    /// <summary>PoD <c>tpov_00ec:2ed1</c>: the text area cleared (Trade's pass start).</summary>
    void Clear();

    /// <summary>PoD <c>tpov_00ec:3497</c>(prompt, 1, 1, var member): a member picked from <paramref name="start"/>
    /// (null: none).</summary>
    EclCharacter? Pick(string prompt, EclCharacter? start);

    /// <summary>PoD <c>tpov_00aa:0041</c>: the character page of DS:9CEE.</summary>
    void Page();

    /// <summary>PoD <c>tpov_00aa:063d</c>: the page's money box.</summary>
    void Money();

    /// <summary>Root <c>0142:00D4</c>(n): the screen layout (Take's 1).</summary>
    void Screen(byte n);

    /// <summary>PoD <c>tpov_0108:00cb</c>(n): the list widget's state reset.</summary>
    void ListInit(byte n);

    /// <summary>PoD <c>tpov_0108:1d45</c>(DS:166B, DS:2B8D, box, rows, var redraw = 1, var top, var picked): the key and
    /// the picked row (null: none); <paramref name="top"/> is the window's first row, kept or moved by the list.</summary>
    (byte Key, int? Row) List(PodListBox box, IReadOnlyList<string> rows, ref ushort top);

    /// <summary>PoD <c>tpov_00b5:019b</c>(prompt, 10, max): the amount typed (a word, at most <paramref name="max"/>).</summary>
    ushort Number(string prompt, uint max);

    /// <summary>PoD <c>tpov_0108:2363</c>: the list's nodes released.</summary>
    void FreeList();

    /// <summary>PoD <c>tpov_00b5:0368</c>(kind, n, var to, var from): Trade's coins (<see cref="PodMoney.Trade"/>, the
    /// "overloaded" line when refused).</summary>
    void TradeCoins(int kind, ushort n, EclCharacter to, EclCharacter from);

    /// <summary>PoD <c>tpov_00b5:0966</c>(kind, n, member): coins dropped (<see cref="PodMoney.Drop"/>).</summary>
    void DropCoins(int kind, ushort n, EclCharacter member);

    /// <summary>PoD <c>tpov_00b5:09f5</c>(kind, n, member): coins taken from the pool (<see cref="PodMoney.Take"/>).</summary>
    void TakeCoins(int kind, ushort n, EclCharacter member);
}

/// <summary>
/// PoD's coin screens (docs/re/pod-town.md section 22), ported whole against <c>tools/scripts/pod_view_oracle.py</c>
/// ("parse", "tradem", "dropm", "take"): the row parser PoD <c>tpov_00b5:0af2</c>, View's Trade money PoD
/// <c>tpov_00aa:274e</c>, Drop / Deposit money PoD <c>tpov_00aa:2a8a</c> and the pool's Take PoD <c>tpov_00b5:0b93</c>.
/// </summary>
public static class PodCoinScreens
{
    /// <summary>Trade's and Drop's list with the page's money box (20..38 × 9..15), Drop's without it (1..38 × 17..22),
    /// Take's (2..15 × 2..8, no last word).</summary>
    public static readonly PodListBox TradeBox = new(20, 9, 38, 15, true, 1), DropBoxBelow = new(1, 17, 38, 22, true, 1),
        TakeBox = new(2, 2, 15, 8, true, 0);

    private static string Cut(string s, int n) => s.Length > n ? s[..n] : s;

    private static ushort Coin(EclCharacter c, int k) => c.Word(PodMoney.Coins + 2 * k);

    /// <summary>
    /// PoD <c>tpov_00b5:0af2</c>(row, var label): from the second character on, spaces skipped (no bound: the row always
    /// has a letter); 'G' gems (1), 'P' platinum (0), 'J' jewelry (2), case kept, the kind's label copied. Any other
    /// letter answers the routine's unwritten local (unreachable: every row starts with a coin name): null here, the
    /// label kept.
    /// </summary>
    public static int? ParseRow(string row, PodCoinTexts t, ref string label)
    {
        int i = 1;
        while (i < row.Length && row[i - 1] == ' ')
            i++;
        int? kind = (i <= row.Length ? row[i - 1] : '\0') switch
        {
            'G' => 1,
            'P' => 0,
            'J' => 2,
            _ => null,
        };
        if (kind is { } k)
            label = t.Labels[k];
        return kind;
    }

    /// <summary>The rows of Trade (<paramref name="rightAligned"/> false: the name padded to 14, then the amount) and Drop
    /// (true: the amount ending at 18) for the member's words above 0, platinum first (each node goes in front of the
    /// last, from jewelry down); the pad is a byte count, at most 15 spaces; a row is cut to 40.</summary>
    public static List<string> MemberRows(EclCharacter member, PodCoinTexts t, bool rightAligned)
    {
        var rows = new List<string>();
        for (int k = PodMoney.Kinds - 1; k >= 0; k--)
        {
            ushort w = Coin(member, k);
            if (w == 0)
                continue;
            string num = Cut(w.ToString(), 15), name = t.CoinNames[k];
            int pad = (byte)((rightAligned ? 18 - num.Length : 14) - name.Length);
            rows.Insert(0, Cut(Cut(name + new string(' ', Math.Min(pad, 15)) + num, 255), 40));
        }
        return rows;
    }

    /// <summary>The coin of the picked row and its question: <paramref name="head"/> + the parser's label + the tail.</summary>
    private static (int Kind, string Prompt) Ask(string row, PodCoinTexts t, Func<int, string> head, string tail)
    {
        string label = "";
        int kind = ParseRow(row, t, ref label) ?? 0;
        return (kind, Cut(head(kind) + label + tail, 255));
    }

    private static bool HasCoins(EclCharacter c)
    {
        bool any = false;
        for (int k = 0; k < PodMoney.Kinds; k++)
            any |= Coin(c, k) > 0;
        return any;
    }

    /// <summary>
    /// PoD <c>tpov_00aa:274e</c>, View's Trade (money) for the member DS:9CEE (<paramref name="member"/>). A pass clears
    /// the text and picks "trade to?" from DS:82E2 (<paramref name="lastTraded"/>); none ends Trade. Then the page, and,
    /// while the member holds money: the page's money box, DS:82E2 := the pick, the rows (<see cref="MemberRows"/>, left-aligned),
    /// the list (<see cref="TradeBox"/>, the top at 0, list state 0); key 1, or Escape when DS:AAE6
    /// (<paramref name="escapeLeaves"/>), or no row leaves the list; else the coin's question "How much " + label +
    /// "will you trade? " (the maximum the member's word) and the transfer <c>tpov_00b5:0368</c> to the pick; the list's
    /// nodes released. After a transfer the list comes again while the member holds money, else Trade ends; leaving a
    /// list goes back to the pick when the last transfer left money ([bp-0x13c] = 0), else ends. Leaving the first list
    /// before any transfer reads [bp-0x13c] unwritten: <paramref name="doneUnwritten"/> (the host: true, Trade ends, as
    /// PoR's DOSBox-X runs did, docs/re/camp.md "Trade").
    /// </summary>
    public static void TradeMoney(EclCharacter member, ref EclCharacter? lastTraded, bool escapeLeaves, PodCoinTexts t,
        IPodCoinCalls calls, bool doneUnwritten = true)
    {
        bool done = doneUnwritten;
        while (true)
        {
            calls.Clear();
            if (calls.Pick(t.TradeTo, lastTraded) is not { } to)
                return;
            bool leave;
            calls.Page(); // :278c, once a pick; the passes go back to :2790
            do
            {
                calls.Money();
                lastTraded = to;
                var rows = MemberRows(member, t, rightAligned: false);
                ushort top = 0;
                calls.ListInit(0);
                var (key, row) = calls.List(TradeBox, rows, ref top);
                if (key == 1 || (escapeLeaves && key == 0x1B))
                    row = null;
                if (row is not { } r)
                    leave = true;
                else
                {
                    var (kind, prompt) = Ask(rows[r], t, _ => t.HowMuch, t.TradeTail);
                    ushort n = calls.Number(prompt, Coin(member, kind));
                    calls.TradeCoins(kind, n, to, member);
                    done = leave = !HasCoins(member);
                }
                if (rows.Count > 0)
                    calls.FreeList();
            }
            while (!leave);
            if (done)
                return;
        }
    }

    /// <summary>
    /// PoD <c>tpov_00aa:2a8a</c>(<paramref name="withPage"/>), View's Deposit (in the vault, DS:880C = 10) or Drop: a pass
    /// draws the page's money box when the flag is set, the rows (<see cref="MemberRows"/>, the amounts right-aligned), the
    /// list (<see cref="TradeBox"/> with the flag, else <see cref="DropBoxBelow"/>; the top at 0, list state 1); no row or
    /// key 1 ends (Escape is not tested); else "How much " + label + "will you deposit? " (the vault) or the drop's tail,
    /// the maximum the member's word, and <c>tpov_00b5:0966</c>. The passes go on while the member holds money; the
    /// nodes are released after each.
    /// </summary>
    public static void DropMoney(EclCharacter member, bool withPage, byte screen, PodCoinTexts t, IPodCoinCalls calls)
    {
        bool done;
        do
        {
            if (withPage)
                calls.Money();
            var rows = MemberRows(member, t, rightAligned: true);
            ushort top = 0;
            calls.ListInit(1);
            var (key, row) = calls.List(withPage ? TradeBox : DropBoxBelow, rows, ref top);
            if (row is not { } r || key == 1)
                done = true;
            else
            {
                var (kind, prompt) = Ask(rows[r], t, _ => t.HowMuch, screen == 10 ? t.DepositTail : t.DropTail);
                ushort n = calls.Number(prompt, Coin(member, kind));
                calls.DropCoins(kind, n, member);
                done = !HasCoins(member);
            }
            if (rows.Count > 0)
                calls.FreeList();
        }
        while (!done);
    }

    /// <summary>The rows of Take: each kind whose pool dword is above 0 (signed), its name, " " and the amount (signed);
    /// each in front of the last, so jewelry first; cut to 40.</summary>
    public static List<string> PoolRows(uint[] pool, PodCoinTexts t)
    {
        var rows = new List<string>();
        for (int k = 0; k < PodMoney.Kinds; k++)
            if ((int)pool[k] > 0)
                rows.Insert(0, Cut(t.CoinNames[k] + " " + ((int)pool[k]).ToString(), 40));
        return rows;
    }

    /// <summary>
    /// PoD <c>tpov_00b5:0b93</c>, Take from the pool for the member DS:9CEE: the screen layout 1 once, the list's top kept
    /// across passes. A pass lists <see cref="PoolRows"/> (<see cref="TakeBox"/>, list state 1); no row, key 1, or Escape
    /// when DS:AAE6 ends Take (the nodes not released); else "How many " (gems) or "How much " + label + " will you take? ",
    /// the maximum the pool's dword, <c>tpov_00b5:09f5</c>, the nodes released, and DS:AE62 := any pool dword above 0, which
    /// also brings the next pass. Returns DS:AE62 when a pass wrote it, else null (kept).
    /// </summary>
    public static bool? Take(EclCharacter member, uint[] pool, bool escapeLeaves, PodCoinTexts t, IPodCoinCalls calls)
    {
        calls.Screen(1);
        ushort top = 0;
        bool? poolFlag = null;
        bool done;
        do
        {
            var rows = PoolRows(pool, t);
            calls.ListInit(1);
            var (key, row) = calls.List(TakeBox, rows, ref top);
            if (row is not { } r || key == 1 || (escapeLeaves && key == 0x1B))
                done = true;
            else
            {
                var (kind, prompt) = Ask(rows[r], t, k => k == 1 ? t.HowMany : t.HowMuch, t.TakeTail);
                ushort n = calls.Number(prompt, pool[kind]);
                calls.TakeCoins(kind, n, member);
                calls.FreeList();
                poolFlag = false;
                done = true;
                for (int k = 0; k < PodMoney.Kinds; k++)
                    if ((int)pool[k] > 0)
                    {
                        poolFlag = true;
                        done = false;
                    }
            }
        }
        while (!done);
        return poolFlag;
    }
}

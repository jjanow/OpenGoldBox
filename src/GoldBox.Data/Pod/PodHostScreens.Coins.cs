using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

/// <summary>
/// PoD's coin screens on the host (<see cref="PodCoinScreens"/>, docs/re/pod-town.md section 22): View's Trade money
/// PoD <c>tpov_00aa:274e</c>, Deposit / Drop money PoD <c>tpov_00aa:2a8a</c>, the shop's Take PoD <c>tpov_00b5:0b93</c>.
/// The list window is the player's vertical menu (the rows and Exit); the amount is PoD's question <c>tpov_00b5:019b</c>
/// (<see cref="IPodPlayer.InputAmount"/>, <see cref="PodAmountInput"/>: a digit past the maximum puts the maximum in).
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>GAME.OVR file offset of <c>tpov_00b5</c> (the money unit: the parser's labels, "Overloaded").</summary>
    public const int Unit00b5 = 0x285CF;

    /// <summary>The "Overloaded" strings of Trade's and Take's transfers, <c>tpov_00b5</c> CS:035D and CS:09EA.</summary>
    public const int CsTradeOverloaded = 0x035D, CsTakeOverloaded = 0x09EA;

    /// <summary>The coin screens' texts from the program, or the same words without it.</summary>
    public static PodCoinTexts CoinTexts(PodProgram? program)
    {
        if (program is not null && program.Program.Overlay is not null)
        {
            var ds = program.Program.Ds.ToArray();
            return PodCoinTexts.Read(at => PodTownScreens.Text(a => ds[a & 0xFFFF], at), at => Cs(program, Unit00b5, at));
        }
        return new(["Platinum", "Gems", "Jewelry"], ["Platinum ", "Gems ", "Jewelry "], "How much ", "How many ",
            "will you trade? ", "will you drop? ", "will you deposit? ", " will you take? ", "trade to?",
            "select type of coin ", "Select");
    }

    /// <summary>View's Trade money (<see cref="PodCoinScreens.TradeMoney"/>) for <paramref name="who"/>, DS:82E2 as
    /// <see cref="PodGame.LastTraded"/>; leaving the first list before a transfer ends Trade (PoR's DOSBox-X reading).</summary>
    private static void TradeMoneyEntry(PodGame g, EclCharacter who, PodProgram program)
    {
        var members = g.Memory.Party?.Members ?? [];
        var last = g.LastTraded is { } l && members.Contains(l) ? l : who;
        PodCoinScreens.TradeMoney(who, ref last, escapeLeaves: true, CoinTexts(program), new CoinCalls(g, program, who));
        g.LastTraded = last;
    }

    /// <summary>View's Deposit (in the vault) or Drop money (<see cref="PodCoinScreens.DropMoney"/> with the page's box).</summary>
    private static void DropMoneyEntry(PodGame g, EclCharacter who, PodProgram program) =>
        PodCoinScreens.DropMoney(who, withPage: true, g.Memory.GameMode, CoinTexts(program), new CoinCalls(g, program, who));

    /// <summary>The shop's Take (<see cref="PodCoinScreens.Take"/>) for <paramref name="who"/>.</summary>
    private static void TakeEntry(PodGame g, EclCharacter who, PodProgram? program) =>
        PodCoinScreens.Take(who, g.Vm.PodTreasureMoney, escapeLeaves: true, CoinTexts(program), new CoinCalls(g, program, who));

    private sealed class CoinCalls(PodGame g, PodProgram? program, EclCharacter who) : IPodCoinCalls
    {
        private IPodPlayer P => g.Player;

        public void Clear() => P.ClearText();

        public EclCharacter? Pick(string prompt, EclCharacter? start) =>
            PickMember(g, prompt, start, PodPickArgs.Target); // tpov_00aa:2777: (prompt, 1, 1, var)

        public void Page()
        {
            if (program is not null)
                P.Page(PageDraws(g, program, who));
        }

        // the money box is part of the page: the page drawn again with the new amounts
        public void Money() => Page();

        public void Screen(byte n) { }

        public void ListInit(byte n) { }

        public (byte Key, int? Row) List(PodListBox box, IReadOnlyList<string> rows, ref ushort top)
        {
            if (rows.Count == 0)
                return (0x1B, null);
            var t = CoinTexts(program);
            // tpov_0108:1d45(DS:166B, DS:2B8D "Select", the box): tpov_00aa:2963 (0x14, 9, 0x26, 0xF), :2c9c (1, 0x11,
            // 0x26, 0x16), tpov_00b5:0d00 (2, 2, 0xF, 8)
            P.SetListWindow(new PodListWindowSpec(Text(g, "Pick.Select", "Select").Trim(), box.Left, box.Top, box.Right, box.Bottom, false));
            int i = P.Menu(t.Heading, [.. rows, "Exit"], true);
            return i >= 0 && i < rows.Count ? ((byte)0, i) : ((byte)0x1B, null);
        }

        // tpov_00b5:019b(max, prompt, 10): the amount on row 24 (PodAmountInput); the word the caller keeps
        public ushort Number(string prompt, uint max) =>
            (ushort)Math.Clamp(P.InputAmount(prompt, max, 10), 0, ushort.MaxValue);

        public void FreeList() { }

        private void Overloaded(int at)
        {
            P.Print(program is not null && Cs(program, Unit00b5, at) is { Length: > 0 } s ? s : "Overloaded", true);
            P.WaitKey();
        }

        public void TradeCoins(int kind, ushort n, EclCharacter to, EclCharacter from)
        {
            if (!PodMoney.Trade(from, to, kind, n, PodShop.Allowance(to)))
                Overloaded(CsTradeOverloaded);
        }

        public void DropCoins(int kind, ushort n, EclCharacter member) =>
            PodMoney.Drop(member, g.Vm.PodTreasureMoney, kind, n, g.Memory.GameMode);

        public void TakeCoins(int kind, ushort n, EclCharacter member)
        {
            if (!PodMoney.Take(member, g.Vm.PodTreasureMoney, kind, n, PodShop.Allowance(member)))
                Overloaded(CsTakeOverloaded);
        }
    }
}

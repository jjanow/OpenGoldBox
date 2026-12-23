using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The unit <c>tpov_00b5</c> in <c>GAME.OVR</c> (its CS strings: the overloaded messages).</summary>
    public const int Unit00b5 = 0x285CF;

    /// <summary>The overloaded messages of Trade (<c>tpov_00b5:0368</c>) and Take (<c>tpov_00b5:09f5</c>), CS offsets.</summary>
    public const int CsTradeOverloaded = 0x035D, CsTakeOverloaded = 0x09EA;

    /// <summary>The coin names DS:1123 + 11k (platinum, gems, jewelry), the program's when its files are known.</summary>
    public const int DsCoinNames = 0x1123, CoinNameSize = 11;

    /// <summary>The coin names in capitals for the shell's coin lists.</summary>
    public static IReadOnlyList<string> CoinNames(PodProgram? program)
    {
        if (program is not null && program.Program.Overlay is not null)
        {
            var ds = program.Program.Ds.ToArray();
            var names = Enumerable.Range(0, PodMoney.Kinds)
                .Select(k => PodTownScreens.Text(a => ds[a & 0xFFFF], DsCoinNames + CoinNameSize * k).Trim().ToUpperInvariant()).ToList();
            if (names.All(n => n.Length > 0))
                return names;
        }
        return ["PLATINUM", "GEMS", "JEWELRY"];
    }

    /// <summary>The coins' names of the running game: the Dark Queen's money is steel.</summary>
    private static IReadOnlyList<string> CoinNames(PodGame g, PodProgram? program)
    {
        if (!g.IsDqk)
            return CoinNames(program);
        return [Text(g, "PartyMsg.Coin0", "STEEL").Trim().ToUpperInvariant(), "GEMS", "JEWELRY"];
    }

    private static string Overloaded(PodProgram? program, int at) =>
        program is not null && Cs(program, Unit00b5, at) is { Length: > 0 } s ? s : "Overloaded";

    private static Func<int, long> Held(EclCharacter who) => k => who.Pools.Word(PodMoney.Coins + 2 * k);

    /// <summary>View's Trade (money) for <paramref name="who"/> (PoD <c>tpov_00aa:274e</c>'s rule): the shell's money trade
    /// (<see cref="ShellMoney.Trade"/>) with <see cref="PodMoney.Trade"/> (refused: Trade's overloaded message).</summary>
    private static void TradeMoneyEntry(PodGame g, EclCharacter who, PodProgram? program)
    {
        var members = g.Memory.Party?.Members ?? [];
        ShellMoney.Trade(g.Player, CoinNames(g, program), Held(who), (to, k, n) =>
        {
            if (to < 0 || to >= members.Count || ReferenceEquals(members[to], who))
                return "";
            g.LastTraded = members[to];
            return PodMoney.Trade(who, members[to], k, (uint)n, PodShop.Allowance(members[to])) ? null
                : Overloaded(program, CsTradeOverloaded);
        });
    }

    /// <summary>View's Drop, or Deposit in the vault (DS:880C = 10) (PoD <c>tpov_00aa:2a8a</c>'s rule): the shell's coin
    /// list (<see cref="ShellMoney.Move"/>) with <see cref="PodMoney.Drop"/>.</summary>
    private static void DropMoneyEntry(PodGame g, EclCharacter who, PodProgram? program)
    {
        byte mode = g.Memory.GameMode;
        ShellMoney.Move(g.Player, CoinNames(g, program), Held(who), mode == 10 ? "DEPOSIT" : "DROP", (k, n) =>
        {
            PodMoney.Drop(who, g.Vm.PodTreasureMoney, k, (uint)n, mode);
            return null;
        });
    }

    /// <summary>Take from the pool (PoD <c>tpov_00b5:0b93</c>'s rule): the shell's coin list (<see cref="ShellMoney.Move"/>)
    /// on the pool with <see cref="PodMoney.Take"/> (refused: Take's overloaded message).</summary>
    private static void TakeEntry(PodGame g, EclCharacter who, PodProgram? program)
    {
        var pool = g.Vm.PodTreasureMoney;
        ShellMoney.Move(g.Player, CoinNames(g, program), k => unchecked((int)pool[k]), "TAKE", (k, n) =>
            PodMoney.Take(who, pool, k, (uint)n, PodShop.Allowance(who)) ? null : Overloaded(program, CsTakeOverloaded));
    }
}

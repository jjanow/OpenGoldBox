using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>SHARE COINS (<see cref="PartyCoins"/>): the fewest coins of the same worth, shared; never a coin's worth lost.</summary>
public class PartyCoinsTests
{
    private static EclCharacter Member(CreatureLayout layout, params int[] coins)
    {
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        if (coins.Length > 0)
        {
            int at = c.OffsetOf(ReferenceEquals(layout, CreatureLayout.Cok) ? CreatureField.SmallCoins : CreatureField.Money);
            for (int k = 0; k < coins.Length; k++)
                c.SetWord(at + 2 * k, (ushort)coins[k]);
        }
        c.SetWord(CreatureField.Encumbrance, (ushort)(100 + coins.Sum())); // 100 of gear
        return c;
    }

    private static int[] Coins(EclCharacter c) => [.. PartyCoins.CoinsOf(c).Select(k => k.Coins)]; // the best first

    [Fact]
    public void Small_coins_become_platinum_and_the_rest_stays_small()
    {
        // 1234 copper, 55 silver, 7 electrum, 3 gold = 1234 + 550 + 700 + 600 = 3084 = 3 platinum, 8 silver, 4 copper
        List<EclCharacter> party = [Member(CreatureLayout.Por, 1234, 55, 7, 3), Member(CreatureLayout.Por), Member(CreatureLayout.Por)];
        long worth = PartyCoins.Worth(party);
        var r = PartyCoins.Exchange(party, _ => 0);
        Assert.Equal(new CoinExchange(true, 1299, 15), r);
        Assert.Equal(worth, PartyCoins.Worth(party));
        Assert.Equal([1, 0, 0, 3, 2], Coins(party[0]));
        Assert.Equal([1, 0, 0, 3, 1], Coins(party[1]));
        Assert.Equal([1, 0, 0, 2, 1], Coins(party[2]));
        Assert.Equal(106, party[0].Word(CreatureField.Encumbrance));
        // again: nothing changes
        Assert.Equal(new CoinExchange(true, 15, 15), PartyCoins.Exchange(party, _ => 0));
        Assert.Equal([1, 0, 0, 3, 2], Coins(party[0]));
    }

    [Fact]
    public void Champions_changes_to_steel_by_its_own_worth()
    {
        List<EclCharacter> party = [Member(CreatureLayout.Cok, 9, 9, 9, 9, 1), Member(CreatureLayout.Cok)];
        PartyCoins.Exchange(party, _ => 0); // 9 + 45 + 90 + 225 + 50 = 419 = 8 steel, 1 of 10, 1 of 5, 4 of 1
        Assert.Equal([4, 0, 1, 1, 2], Coins(party[0]));
        Assert.Equal([4, 0, 0, 0, 2], Coins(party[1]));
    }

    [Fact]
    public void One_coin_games_only_share()
    {
        List<EclCharacter> pod = [Member(CreatureLayout.Pod), Member(CreatureLayout.Pod)];
        pod[0].SetWord(PodMoney.Coins, 11);
        pod[0].SetWord(PodMoney.Coins + 2, 5); // gems stay
        pod[0].SetWord(PodMoney.Weight, 116);
        Assert.Equal(new CoinExchange(true, 11, 11), PartyCoins.Exchange(pod, _ => 0));
        Assert.Equal((6, 5), (pod[0].Word(PodMoney.Coins), pod[1].Word(PodMoney.Coins)));
        Assert.Equal((5, 111), (pod[0].Word(PodMoney.Coins + 2), pod[0].Word(PodMoney.Weight)));

        List<EclCharacter> dkk = [Member(CreatureLayout.Dkk), Member(CreatureLayout.Dkk)];
        DkkShop.SetCoins(dkk[1], 4, 40);
        PartyCoins.Exchange(dkk, _ => 0);
        Assert.Equal((20, 20), (DkkShop.Coins(dkk[0], 4), DkkShop.Coins(dkk[1], 4)));
    }

    [Fact]
    public void A_full_member_and_an_npc_get_none()
    {
        var full = Member(CreatureLayout.Cotab);
        full.SetWord(CreatureField.Encumbrance, 1500); // the limit with no strength allowance
        var npc = Member(CreatureLayout.Cotab, 500);
        npc[CreatureField.Npc] = 0x80;
        List<EclCharacter> party = [Member(CreatureLayout.Cotab, 0, 0, 0, 0, 100), full, npc];
        Assert.True(PartyCoins.Exchange(party, _ => 0).Done);
        Assert.Equal([100, 0, 0, 0, 0], Coins(party[0]));
        Assert.Equal([0, 0, 0, 0, 0], Coins(full));
        Assert.Equal([0, 0, 0, 0, 500], Coins(npc));
    }

    /// <summary>Random purses in every layout: the worth never changes, the coins never grow in number, the weight follows.</summary>
    [Fact]
    public void The_worth_never_changes()
    {
        var rng = new Random(235);
        foreach (var layout in new[] { CreatureLayout.Por, CreatureLayout.Cotab, CreatureLayout.Sotsb, CreatureLayout.Cok })
            for (int i = 0; i < 300; i++)
            {
                int top = rng.Next(3) switch { 0 => 20, 1 => 3000, _ => 12000 };
                var party = Enumerable.Range(0, rng.Next(1, 9))
                    .Select(_ => Member(layout, [.. Enumerable.Range(0, 5).Select(_ => rng.Next(top))])).ToList();
                long worth = PartyCoins.Worth(party);
                var r = PartyCoins.Exchange(party, _ => rng.Next(2) * 500);
                Assert.Equal(worth, PartyCoins.Worth(party));
                Assert.True(r.After <= r.Before);
                Assert.Equal(r.After, party.Sum(c => Coins(c).Sum()));
                Assert.All(party, c => Assert.Equal(100 + Coins(c).Sum(), c.Word(CreatureField.Encumbrance)));
            }
        Assert.Equal(default, PartyCoins.Exchange([Member(CreatureLayout.Por)], _ => 0));
    }
}

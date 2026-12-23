using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What <see cref="PartyCoins.Exchange"/> did: the coins the party carried before and after (gems and jewellery
/// not counted).</summary>
public readonly record struct CoinExchange(bool Done, long Before, long After);

/// <summary>
/// Ours (no program has it): the party's coins changed to the fewest coins of the same worth and shared out, so copper and
/// silver stop weighing the party down. The worth is the game's own table (<see cref="Money.CoinValue"/>, Champions'
/// <see cref="CokShop.CoinWorth"/>); Death Knights and Pools of Darkness have one coin, which is only shared. What does not
/// make a coin of the best kind stays in smaller ones, so the worth never changes. Shared as the games' Share: the members
/// it counts (NPC byte 0 or 0xB3), evenly, none above what he can carry while another has room. Gems, jewellery and the
/// pool are left alone; the weight word follows the coins.
/// </summary>
public static class PartyCoins
{
    private readonly record struct Kind(int Offset, int Index, int Worth);

    /// <summary>The members who take part (<see cref="ShopRules.Share"/>'s count).</summary>
    public static List<EclCharacter> Members(IEnumerable<EclCharacter> party) =>
        [.. party.Where(c => c[CreatureField.Npc] is 0 or 0xB3)];

    /// <summary>The record's coin words, the best kind first.</summary>
    private static List<Kind> Kinds(EclCharacter c)
    {
        if (ReferenceEquals(c.Layout, CreatureLayout.Pod))
            return [new(PodMoney.Coins, 0, 1)];
        if (ReferenceEquals(c.Layout, CreatureLayout.Dqk))
            return [new(c.OffsetOf(CreatureField.Steel), 0, 1)]; // one coin, as Pools
        if (DkkShop.Is(c))
            return [new(DkkShop.CoinField(c, 4), 4, 1)];
        // Champions: the five words at +0xEB (CokShop's sum), the steel last; the others' money field
        var (at, worth) = KrynnRecord.IsKrynn(c) ? (c.OffsetOf(CreatureField.SmallCoins), CokShop.CoinWorth)
            : (c.OffsetOf(CreatureField.Money), Money.CoinValue);
        return [.. Enumerable.Range(0, 5).Reverse().Select(k => new Kind(at + 2 * k, k, worth[k]))];
    }

    /// <summary>The member's coins by the game's kind number, the best kind first (gems and jewellery not among them).</summary>
    public static List<(int Kind, int Coins)> CoinsOf(EclCharacter c) =>
        [.. Kinds(c).Select(k => (k.Index, (int)c.Word(k.Offset)))];

    /// <summary>The worth of the members' coins in the game's smallest unit.</summary>
    public static long Worth(IEnumerable<EclCharacter> party) =>
        Members(party).Sum(c => Kinds(c).Sum(k => (long)c.Word(k.Offset) * k.Worth));

    /// <summary>
    /// Changes and shares. Nothing is written when no coin is carried or the result would not fit the coin words.
    /// <paramref name="allowance"/>: the strength allowance (<see cref="Carrying.StrengthAllowance"/>).
    /// </summary>
    public static CoinExchange Exchange(IEnumerable<EclCharacter> party, Func<EclCharacter, int> allowance)
    {
        var members = Members(party);
        if (members.Count == 0 || members.Any(c => !ReferenceEquals(c.Layout, members[0].Layout)))
            return default; // one game's records only: the coin words and their worth are the first member's
        var kinds = Kinds(members[0]);
        long before = members.Sum(c => kinds.Sum(k => (long)c.Word(k.Offset)));
        if (before == 0)
            return default;
        long worth = Worth(members), after = 0;
        var left = new long[kinds.Count];
        for (int k = 0; k < kinds.Count; k++)
        {
            left[k] = worth / kinds[k].Worth;
            worth %= kinds[k].Worth;
            after += left[k];
        }
        int n = members.Count;
        if (worth != 0 || left.Any(v => v > (long)n * ushort.MaxValue))
            return new(false, before, before);

        // the weight without the coins, and how many coins each may still take
        var bare = members.Select(c => Math.Max(0, c.Word(CreatureField.Encumbrance) - kinds.Sum(k => c.Word(k.Offset)))).ToArray();
        var room = members.Select((c, i) => Math.Max(0L, Money.CarryLimit(allowance(c)) - bare[i])).ToArray();
        var got = new long[n, kinds.Count];
        for (int k = 0; k < kinds.Count; k++)
        {
            // evenly while there is room; a coin nobody has room for goes round all the same (the party carried it before)
            Deal(k, i => Math.Min(room[i], ushort.MaxValue - got[i, k]));
            Deal(k, i => ushort.MaxValue - got[i, k]);
        }
        void Deal(int k, Func<int, long> takes)
        {
            while (left[k] > 0)
            {
                var open = Enumerable.Range(0, n).Where(i => takes(i) > 0).ToList();
                if (open.Count == 0)
                    return;
                long each = Math.Max(1, left[k] / open.Count);
                foreach (int i in open)
                {
                    long give = Math.Min(Math.Min(each, takes(i)), left[k]);
                    got[i, k] += give;
                    room[i] = Math.Max(0, room[i] - give);
                    left[k] -= give;
                }
            }
        }

        for (int i = 0; i < n; i++)
        {
            long coins = 0;
            for (int k = 0; k < kinds.Count; k++)
            {
                members[i].SetWord(kinds[k].Offset, (ushort)got[i, k]);
                coins += got[i, k];
            }
            members[i].SetWord(CreatureField.Encumbrance, (ushort)Math.Min(ushort.MaxValue, bare[i] + coins));
        }
        return new(true, before, after);
    }
}

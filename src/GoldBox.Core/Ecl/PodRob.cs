namespace GoldBox.Core.Ecl;

/// <summary>
/// PoD ROB (0x28, handler <c>tpov_0040:1556</c>; pod-ecl.md section 3.1, docs/re/pod-town.md section 5) per robbed member:
/// the money routine <c>tpov_0055:1314</c> and the item routine <c>tpov_0055:1399</c>. Confirmed under emulation:
/// <c>tools/scripts/pod_shop_oracle.py</c> rob cases, <c>PodShopProgramTests</c>.
/// </summary>
public static class PodRob
{
    /// <summary>
    /// PoD <c>tpov_0055:1314</c>: the three money words 0x14B, 0x14D, 0x14F := Trunc(word × (100 − pct) / 100.0) in Turbo
    /// Pascal's Real (the handler divides by 100.0 with <c>root:9340</c>; <c>root:9352</c> is Trunc: CH = 0 into
    /// <c>root:92cc</c>, Round is <c>root:935a</c>): the same arithmetic as Curse's, <see cref="EclPartyRules.RobMoney"/>.
    /// </summary>
    public static void Money(EclCharacter m, byte pct)
    {
        bool dqk = m.Record.Length == DqkRecord.Size;
        int money = dqk ? m.OffsetOf(CreatureField.Steel) : PodRecord.Money;
        for (int k = 0; k < 3; k++)
            if (dqk) // 0x4150F: whole numbers, not Turbo Pascal's Real
                m.SetWord(money + 2 * k, (ushort)(m.Word(money + 2 * k) * (100 - pct) / 100));
            else
                m.SetWord(money + 2 * k, EclPartyRules.RobMoney(m.Word(money + 2 * k), pct));
    }

    /// <summary>
    /// PoD <c>tpov_0055:1399</c>, pushed (member, chance): for each item in list order the chance (a byte parameter, so
    /// it starts again from the operand for every member) is first lowered in place: word +0x37 ≥ 256 → chance &lt; 91
    /// ? 0 : chance − 90; else above 24 → chance &lt; 51 ? 0 : chance − 50; the lowering carries over to the member's
    /// later items (as in PoR, Curse and SotSB: ported as is). Then one d100 (<c>tpov_00e2:1374</c> pushed (1, 100),
    /// <paramref name="d100"/>); roll ≤ chance takes the item: a readied one (+0x34 ≠ 0) goes through the unready
    /// <c>tpov_00aa:1845</c> first (<paramref name="unready"/>, on the member it is taken from: original bug fixed, see
    /// the remarks), then the removal <c>tpov_00ec:18ef</c>. Returns the items taken.
    /// </summary>
    /// <remarks>
    /// <c>tpov_00aa:1845</c> takes only the item and works on the current character DS:9CEE (its hands, readied slots
    /// and the item handler <c>tpov_00aa:1675</c>): when ROB robs the whole party a non-current member's readied item
    /// is unreadied on the current character (docs/re/original-bugs.md, as SotSB's).
    /// </remarks>
    public static List<byte[]> Items(EclCharacter m, byte chance, Func<int> d100, Action<EclCharacter, byte[]> unready)
    {
        var taken = new List<byte[]>();
        foreach (var it in Game.DqkBundles.Listed(m))
        {
            int w = it.Length > PodRecord.ItemWeight + 1 ? it[PodRecord.ItemWeight] | it[PodRecord.ItemWeight + 1] << 8 : 0;
            if (w >= 256)
                chance = chance < 91 ? (byte)0 : (byte)(chance - 90);
            else if (w > 24)
                chance = chance < 51 ? (byte)0 : (byte)(chance - 50);
            if (d100() <= chance)
            {
                if (it.Length > 0x34 && it[0x34] != 0)
                    unready(m, it);
                Game.DqkBundles.Remove(m, it);
                taken.Add(it);
            }
        }
        return taken;
    }
}

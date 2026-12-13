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

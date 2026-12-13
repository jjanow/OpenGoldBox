namespace GoldBox.Core.Game;

/// <summary>The texts of PoD's Drop (unit <c>tpov_0075</c> constants; the name goes between the two parts).</summary>
public enum PodDropText
{
    /// <summary>CS:2365 name CS:236B.</summary>
    Question,
    /// <summary>CS:2376.</summary>
    Sure,
    /// <summary>CS:2385 name CS:238F (record 0x1EE = 0).</summary>
    Dumped,
    /// <summary>name CS:239A.</summary>
    Farewell,
    /// <summary>name CS:23AE (either question answered otherwise).</summary>
    Relief,
}

/// <summary>What PoD's Drop <c>tpov_0075:23ca</c> calls.</summary>
public interface IPodDropCalls
{
    bool HasCurrent { get; }

    /// <summary>The current character's "in play" byte 0x1EE.</summary>
    byte InPlay { get; }

    /// <summary>PoD <c>tpov_00aa @3594</c>.</summary>
    bool Gate();

    /// <summary>PoD <c>tpov_0108 @2254</c>(text, the No key DS:5363): true for the Yes key DS:5362.</summary>
    bool Ask(PodDropText text);

    /// <summary>PoD <c>tpov_00ec @1aac</c>: the bottom-line message.</summary>
    void Say(PodDropText text);

    /// <summary>PoD <c>tpov_006e @09f2</c>(record): the roster files erased.</summary>
    void Erase();

    /// <summary>PoD <c>tpov_0075:3770</c>(0, 1): <see cref="PodPartyList.Remove"/> (count down, icon freed).</summary>
    void RemoveCurrent();

    /// <summary>PoD <c>tpov_00ec @07c0</c>: the party list redraw.</summary>
    void PartyRedraw();
}

/// <summary>
/// Pools of Darkness's Drop, PoD <c>tpov_0075:23ca</c> (docs/re/pod-start-menu.md section 1.1): after the gate, with a
/// current character, two questions; both Yes: the farewell (worded by record 0x1EE), the roster files erased and the
/// character taken out of the party; otherwise the relief message. The party list is redrawn whenever the gate passed.
/// Confirmed by <c>tools/scripts/pod_add_oracle.py</c>'s Drop cases (<c>PodAddTests</c>).
/// </summary>
public static class PodDrop
{
    public static void Run(IPodDropCalls calls)
    {
        if (!calls.Gate())
            return;
        if (calls.HasCurrent)
        {
            if (calls.Ask(PodDropText.Question) && calls.Ask(PodDropText.Sure))
            {
                calls.Say(calls.InPlay == 0 ? PodDropText.Dumped : PodDropText.Farewell);
                calls.Erase();
                calls.RemoveCurrent();
            }
            else
                calls.Say(PodDropText.Relief);
        }
        calls.PartyRedraw();
    }
}

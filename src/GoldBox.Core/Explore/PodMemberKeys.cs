using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The command line's member keys <c>tpov_00aa:2f7b</c>(scan) (PoD; docs/re/pod-explore.md section 11), reached when
/// the menu did not take the key (DS:AAE6 ≠ 0): with a mouse (DS:C5C4), its pick on (DS:C5C5) and a clicked member
/// (DS:9CF6) that member becomes current and the click is cleared; else, with a party, scan 48h (Up) makes the
/// previous list member current (the first wraps to the last) and 50h (Down) the next (the last wraps to the first);
/// any other key does nothing. Confirmed under emulation (<c>pod_startup_oracle.py</c> "members").
/// </summary>
public static class PodMemberKeys
{
    // PoD tpov_00aa:2f7b the member keys (Apply)

    /// <summary>The scan codes the routine takes.</summary>
    public const byte Up = 0x48, Down = 0x50;

    /// <param name="clicked">DS:9CF6: the member the mouse picked (list index), when the mouse pick applies.</param>
    public static void Apply(EclParty party, byte scan, int? clicked = null)
    {
        if (clicked is { } k)
        {
            party.CurrentIndex = k;
            return;
        }
        int n = party.Members.Count;
        if (n == 0)
            return;
        int cur = party.CurrentIndex;
        if (scan == Up)
            party.CurrentIndex = cur == 0 ? n - 1 : cur - 1;
        else if (scan == Down)
            party.CurrentIndex = cur == n - 1 ? 0 : cur + 1;
    }
}

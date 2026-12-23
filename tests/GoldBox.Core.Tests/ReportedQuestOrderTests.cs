using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Orders of events players reported as dead ends, run headless in the original scripts: each has a way on, so none
/// has an entry in the patch table (POD-B1, POD-B7, COK-B2).
/// </summary>
public sealed class ReportedQuestOrderTests
{
    private static byte[] Block(GoldBox.Data.Por.PorGameDirectory dir, int script) =>
        Enumerable.Range(1, 9).Select(d => dir.LoadBlock(d, script)).First(b => b is not null)!;

    private static PatchRig Pod() => new(EclProfiles.Pod110, "pod", 83, Block(PodData.Open(), 83), repaired: false);

    /// <summary>
    /// POD-B1: the rebel leader never met ($025E = 0), refused (2), or freed her people with her (3). Only the last
    /// opens the queen's servant's quests; the others end in her fight, and slipping away from it leaves the party
    /// on the map, whose way out to the overland asks for nothing of hers.
    /// </summary>
    [PodTheory]
    [InlineData(0)]
    [InlineData(2)]
    public void Without_the_rebel_leader_the_party_can_slip_away_and_leave(int leader)
    {
        var rig = Pod();
        rig[0x025E] = (ushort)leader;
        rig[0x0261] = 64; // her people freed without her
        rig.Host.MenuChoices.Enqueue(2); // fight
        rig.Host.MenuChoices.Enqueue(0); // slip away
        Assert.Equal(EclStopReason.Exit, rig.RunAt(0x80E3).Reason);
        Assert.Equal(4, rig[0x021D] & 4);
        Assert.Equal((9, 4), (rig[0x0034], rig[0x0035]));

        Assert.Equal(0, rig[0x01E8]); // the pool's own map: the script sets 0 as the party arrives
        rig.Host.MenuChoices.Enqueue(0); // leave: yes
        Assert.Equal(EclStopReason.NewScript, rig.RunAt(0x8773).Reason);
        Assert.Equal(80, rig.Vm.PendingScript);
    }

    /// <summary>
    /// POD-B7: reporting with both favours done ($0221 bits 16 and 32) goes on to the third one; only a party that
    /// fought her before ($021D bit 4) finds her hostile, and that is the state above, with its way out.
    /// </summary>
    [PodTheory]
    [InlineData(0, 9)]
    [InlineData(4, 34)]
    public void Reporting_both_favours_goes_on_unless_the_party_fought_her(int fought, int scene)
    {
        var rig = Pod();
        rig[0x025E] = 3;
        rig[0x0221] = 48;
        rig[0x021D] = (ushort)fought;
        rig.RunAt(0x96F1);
        Assert.Equal(scene, rig[0x021A]);
    }

    /// <summary>
    /// COK-B2: both keeps cleared before any order. Each return to the outpost gives the next order, and the one
    /// after the keeps comes without the knight's own step ($4C2F).
    /// </summary>
    [CokFact]
    public void Both_keeps_cleared_before_the_order_still_lead_to_the_next_one()
    {
        var rig = new PatchRig(EclProfiles.Cok12, "cok", 17, Block(CokData.Open(), 17), repaired: false);
        rig[0x4C26] = 1;
        rig[0x4C5C] = 1;
        rig[0x4C7B] = 255; // as scripts 50 and 49 leave them after their last fights
        rig[0x4C7D] = 255;
        var orders = new List<int>();
        for (int visit = 0; visit < 4; visit++)
        {
            rig[0x4BF2] = 1; // back from another script
            rig.RunAt(0x8014);
            orders.Add(rig[0x4C29]);
        }
        Assert.Equal([1, 3, 19, 23], orders);
        Assert.Equal((1, 0), (rig[0x4C32], rig[0x4C2F]));
    }
}

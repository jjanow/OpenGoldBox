using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Patches;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's script fault, shown without its repair and gone with it (GSF-B2).</summary>
public sealed class GtsfScriptPatchTests
{
    private const int Fighters = 0x4C3E, Captains = 0x4C3F, Count = 0x7F79;

    private static PatchRig Rig(bool repaired, int fighters, int captains)
    {
        var rig = new PatchRig(EclProfiles.Gtsf12, "gtsf", 15, GtsfData.Open().LoadBlock(3, 15)!, repaired);
        rig[Fighters] = (ushort)fighters;
        rig[Captains] = (ushort)captains;
        return rig;
    }

    /// <summary>The fight's load-up at $97A4 and the smaller one at $995A: how many captains it asks for.</summary>
    [GtsfTheory]
    [InlineData(0x97A4)]
    [InlineData(0x995A)]
    public void Six_guard_posts_leave_no_captain(int address)
    {
        string? Loaded(bool repaired, int fighters, int captains)
        {
            var rig = Rig(repaired, fighters, captains);
            rig.RunAt(address);
            return rig.Host.Calls.FirstOrDefault(c => c.StartsWith("LoadMonster 36", StringComparison.Ordinal));
        }
        Assert.NotNull(Loaded(false, 25, 6)); // the fault: -1 captains
        Assert.Null(Loaded(true, 25, 6));
        Assert.Null(Loaded(true, 21, 5));
        foreach (int k in new[] { 0, 1, 4 })
            Assert.Equal(Loaded(false, 4 * k, k), Loaded(true, 4 * k, k));
        Assert.NotNull(Loaded(true, 16, 4));
    }

    /// <summary>Every load of both fights: as the program's for all counts it gets right, and never none or more than a fight's start.</summary>
    [GtsfTheory]
    [InlineData(0x97A4)]
    [InlineData(0x995A)]
    public void The_rest_of_the_fight_is_left_alone(int address)
    {
        string[] Loads(bool repaired, int fighters, int captains)
        {
            var rig = Rig(repaired, fighters, captains);
            rig.RunAt(address);
            return [.. rig.Host.Calls.Where(c => c.StartsWith("LoadMonster ", StringComparison.Ordinal))];
        }
        foreach (var (f, c) in new[] { (0, 0), (4, 1), (16, 4), (21, 5), (25, 5) })
            Assert.Equal(Loads(false, f, c), Loads(true, f, c));
        Assert.Equal(2, Loads(true, 0, 0).Length);
        Assert.Single(Loads(true, 21, 5)); // one fighter
        Assert.Empty(Loads(true, 25, 6));  // the script itself holds the fallen fighters at 22
    }

    /// <summary>What the script says and does for every number of fallen: as before up to 27, and past it as for 27.</summary>
    [GtsfTheory]
    [InlineData(0x8A22)]
    [InlineData(0x8DD3)]
    [InlineData(0x96BC)]
    public void The_count_of_guards_never_wraps(int address)
    {
        string Said(bool repaired, int fallen)
        {
            var rig = Rig(repaired, fallen, 0);
            rig.RunAt(address, 12);
            return string.Join('\n', rig.Host.Calls);
        }
        string none = Said(false, 27);
        for (int fallen = 0; fallen <= 27; fallen++)
            Assert.Equal(Said(false, fallen), Said(true, fallen));
        Assert.Equal(none, Said(true, 31));
        Assert.NotEqual(none, Said(false, 31));
        Assert.NotEqual(none, Said(true, 0));
    }
}

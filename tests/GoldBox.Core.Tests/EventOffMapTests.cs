using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>The event accessor off the map (PoR 0x2EE71, SotSB <c>tpov_017e:079a</c>, read s173): 0 in a block that
/// does not wrap, else the wall accessor's edge rule (past 15 → 0, below 0 → 15).</summary>
public class EventOffMapTests
{
    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    private static EncounterHost Host(int block)
    {
        var m = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty() };
        var planes = new byte[MapPlanes.Size];
        planes[512 + 3 * 16 + 0] = 0x21;   // event byte of (0, 3)
        planes[512 + 15 * 16 + 4] = 0x42;  // event byte of (4, 15)
        return new EncounterHost(m, new ScriptedEclHost(), new ScriptedEncounterUi(), new RecordingCombatRunner(), new NoData())
        {
            Map = new MapPlanes(planes), CurrentBlock = () => block, NoWrapOffMap = b => b is 0 or 0x50,
        };
    }

    [Theory]
    [InlineData(16, 3, 0x21)]   // x past 15 reads column 0
    [InlineData(4, 255, 0x42)]  // y below 0 (a signed byte) reads row 15
    [InlineData(0, 3, 0x21)]    // on the map
    public void A_wrapping_block_reads_across_the_edge(int x, int y, int want)
    {
        var h = Host(20);
        h.Memory.Position.X = (byte)x;
        h.Memory.Position.Y = (byte)y;
        Assert.Equal(want, h.EventByteHere());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0x50)]
    public void A_block_that_does_not_wrap_reads_0_off_the_map(int block)
    {
        var h = Host(block);
        h.Memory.Position.X = 16;
        h.Memory.Position.Y = 3;
        Assert.Equal(0, h.EventByteHere());
    }
}

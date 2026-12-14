using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>PoD's position line <c>tpov_00ec:301c</c> (<see cref="PodPositionLine"/>): the parts as the program builds
/// them (s185); the drawn row is checked against DOSBox-X in the Client's <c>PodAfterCombatScreenTests</c>.</summary>
public sealed class PodPositionLineTests
{
    [Fact]
    public void The_line_follows_the_program()
    {
        var g = new byte[1024];
        g[7] = 0; g[5] = 1; g[6] = 0;
        Assert.Equal("0,5 W 00:01", PodPositionLine.Text(g, 0, 5, 6, 4));
        Assert.Null(PodPositionLine.Text(g, 0, 5, 6, 3)); // game mode 3: nothing
        g[7] = 13; g[5] = 7; g[6] = 4;
        Assert.Equal("12,3 NE 13:47 camping", PodPositionLine.Text(g, 12, 3, 1, 2));
        g[0x18] = 1;
        Assert.Equal("12,3 NE 13:47 search", PodPositionLine.Text(g, 12, 3, 1, 4));
        g[0x19] = 1; // no square
        Assert.Equal("NE 13:47 search", PodPositionLine.Text(g, 12, 3, 1, 4));
    }
}

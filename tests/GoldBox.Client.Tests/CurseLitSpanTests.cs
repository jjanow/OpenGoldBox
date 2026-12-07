using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's list window lit span (<c>tpov_0104:0a65</c> with <c>:09d3</c> / <c>:0a1f</c>, read s131): from the first to the
/// last non-space character; a row of spaces only lights one cell at its length (none at length 2). DOSBox-X s131: the
/// camp Display's " " head entry is one white cell at (1, 4).
/// </summary>
public sealed class CurseLitSpanTests
{
    [Theory]
    [InlineData("BLESS", 0, 5)]
    [InlineData(" BLESS", 1, 5)]
    [InlineData("  CURE LIGHT  ", 2, 10)]
    [InlineData(" ", 0, 1)]
    [InlineData("  ", 1, 0)]
    [InlineData("   ", 2, 1)]
    [InlineData("      ", 5, 1)]
    public void The_lit_span_is_the_programs(string row, int start, int length) =>
        Assert.Equal((start, length), Chrome.CurseLitSpan(row));
}

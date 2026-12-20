using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's defeat screen (<c>tpov_004f:145f</c>) as a full-screen page (s214): the screen cleared, the defeat line wrapped in
/// the program's window (rows 5.., columns 2..37), the key line on row 13; before, the lines went to the text window
/// under the fight's last picture and the party panel.
/// </summary>
public sealed class PodDefeatPageTests
{
    [Fact]
    public void Defeat_page_clears_the_screen_wraps_the_line_and_puts_the_key_line_on_row_13()
    {
        var d = PodHostScreens.DefeatPage("The monsters rejoice for the party has been destroyed.", "Press any key to continue");
        Assert.True(d[0].Clear);
        var lines = d.Skip(1).ToList();
        Assert.Equal(["The monsters rejoice for the party", "has been destroyed.", "Press any key to continue"],
            lines.Select(x => x.Text));
        Assert.All(lines, x => Assert.Equal(2, x.Col));
        Assert.All(lines, x => Assert.True(x.Col + x.Text!.Length <= 0x26));
        Assert.Equal([5, 6, 13], lines.Select(x => x.Row));
        Assert.All(lines, x => Assert.Equal(10, x.Colour));
    }
}

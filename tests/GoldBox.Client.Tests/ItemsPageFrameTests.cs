using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>The combat Items page uses the shell's one frame (rows 0, 2, 23) on every game (s210).</summary>
public class ItemsPageFrameTests
{
    [Theory]
    [InlineData(EclCharacter.SotsbRecordSize)]
    [InlineData(0x1A6)]
    public void The_items_page_frame_is_the_shells_on_every_game(int size)
    {
        var c = new EclCharacter(null, size) { Name = "Ann" };
        var page = ItemsPages.Build(new CombatText(), c, new List<byte[]>(), _ => "", 0, false);
        Assert.Equal([0, 2, 23], page.FrameRows);
    }
}

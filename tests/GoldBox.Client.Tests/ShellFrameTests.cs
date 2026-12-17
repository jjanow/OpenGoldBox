using GoldBox.Client.Screens;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>The shell's one window frame (backlog step 18b merge step 13).</summary>
public class ShellFrameTests
{
    private static bool Is(IndexedFrame f, int col, int row, ShellFrame.Piece piece)
    {
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                if (f[col * 8 + x, row * 8 + y] != ShellFrame.Pixel(piece, x, y))
                    return false;
        return true;
    }

    private static bool Blank(IndexedFrame f, int col, int row) =>
        Enumerable.Range(0, 64).All(i => f[col * 8 + i % 8, row * 8 + i / 8] == 0);

    [Fact]
    public void The_main_screen_has_studs_where_its_bars_meet()
    {
        var f = new IndexedFrame(320, 200);
        ShellFrame.MainScreen(f, viewBox: true);
        foreach (var (c, r) in new[] { (0, 0), (39, 0), (0, 23), (39, 23), (16, 0), (0, 16), (16, 16), (39, 16), (2, 2), (14, 14) })
            Assert.True(Is(f, c, r, ShellFrame.Piece.Corner), $"({c}, {r})");
        Assert.True(Is(f, 8, 16, ShellFrame.Piece.Horizontal));
        Assert.True(Is(f, 16, 8, ShellFrame.Piece.Vertical));
        Assert.True(Is(f, 2, 8, ShellFrame.Piece.Vertical)); // the view's box
        Assert.True(Blank(f, 5, 5)); // the view
        Assert.True(Blank(f, 20, 5)); // the party list
        Assert.True(Blank(f, 5, 18)); // the text window
    }

    [Fact]
    public void A_picture_over_the_whole_window_has_no_divider()
    {
        var f = new IndexedFrame(320, 200);
        ShellFrame.WideScreen(f);
        Assert.True(Is(f, 16, 0, ShellFrame.Piece.Horizontal));
        Assert.True(Blank(f, 16, 8));
        Assert.True(Is(f, 16, 16, ShellFrame.Piece.Horizontal));
        ShellFrame.MainScreen(f, viewBox: false);
        Assert.True(Blank(f, 2, 8));
    }
}

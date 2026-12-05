using GoldBox.Client.Screens;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

/// <summary>Curse's stone frame cells (CotabFrame, root:1330 / 1466 / 16c7's draw order) and its inverse lit entry.</summary>
public class CotabFrameTests
{
    // Each table holds its own index pattern so a pick shows which table and cell it came from.
    private static int[] T(int n, int tag) => [.. Enumerable.Range(0, n).Select(i => (i + tag) % 10)];

    private static readonly WindowFrameDocument Doc = new()
    {
        Top = T(40, 0), Divider = T(40, 1), Bottom = T(40, 2), Left = T(24, 3), Middle = T(17, 4), Right = T(24, 5),
        ViewTop = T(15, 6), ViewBottom = T(15, 7), ViewLeft = T(15, 8), ViewRight = T(15, 9),
        FightLeft = T(23, 1), FightMiddle = T(23, 2), FightRight = T(23, 3),
    };

    private static int S(int c, int r, Chrome.FramePiece p) => CotabFrame.Symbol(Doc, c, r, p) - 0x11E;

    [Fact]
    public void The_full_window_takes_the_columns_over_row_0_and_row_23_over_the_columns()
    {
        Assert.Equal(Doc.Left[0], S(0, 0, Chrome.FramePiece.Horizontal));
        Assert.Equal(Doc.Right[0], S(39, 0, Chrome.FramePiece.Corner));
        Assert.Equal(Doc.Top[5], S(5, 0, Chrome.FramePiece.Horizontal));
        Assert.Equal(Doc.Bottom[0], S(0, 23, Chrome.FramePiece.Vertical));
        Assert.Equal(Doc.Left[7], S(0, 7, Chrome.FramePiece.Vertical));
    }

    [Fact]
    public void The_3D_layout_s_divider_and_middle_column_go_over_the_frame()
    {
        Assert.Equal(Doc.Divider[0], S(0, 16, Chrome.FramePiece.Corner));
        Assert.Equal(Doc.Divider[39], S(39, 16, Chrome.FramePiece.Corner));
        Assert.Equal(Doc.Divider[20], S(20, 16, Chrome.FramePiece.Horizontal));
        Assert.Equal(Doc.Middle[0], S(16, 0, Chrome.FramePiece.Corner));
        Assert.Equal(Doc.Middle[16], S(16, 16, Chrome.FramePiece.Corner));
        Assert.Equal(Doc.Middle[5], S(16, 5, Chrome.FramePiece.Vertical));
        Assert.Equal(Doc.Top[16], S(16, 0, Chrome.FramePiece.Horizontal)); // a layout without column 16
    }

    [Fact]
    public void The_view_box_takes_symbol_0x114_and_its_columns_over_its_rows()
    {
        CotabFrame.InViewBox = true;
        try
        {
            Assert.Equal(0x114 + Doc.ViewLeft[2], CotabFrame.Symbol(Doc, 2, 2, Chrome.FramePiece.Horizontal));
            Assert.Equal(0x114 + Doc.ViewRight[14], CotabFrame.Symbol(Doc, 14, 14, Chrome.FramePiece.Horizontal));
            Assert.Equal(0x114 + Doc.ViewTop[7], CotabFrame.Symbol(Doc, 7, 2, Chrome.FramePiece.Horizontal));
            Assert.Equal(0x114 + Doc.ViewBottom[7], CotabFrame.Symbol(Doc, 7, 14, Chrome.FramePiece.Horizontal));
        }
        finally
        {
            CotabFrame.InViewBox = false;
        }
    }

    [Fact]
    public void The_fight_frame_uses_its_own_columns_and_the_bottom_table_on_row_22()
    {
        CotabFrame.InFight = true;
        try
        {
            Assert.Equal(Doc.FightLeft[0], S(0, 0, Chrome.FramePiece.Horizontal));
            Assert.Equal(Doc.FightMiddle[9], S(22, 9, Chrome.FramePiece.Vertical));
            Assert.Equal(Doc.FightRight[3], S(39, 3, Chrome.FramePiece.Vertical));
            Assert.Equal(Doc.Bottom[22], S(22, 22, Chrome.FramePiece.Corner));
            Assert.Equal(Doc.Top[30], S(30, 0, Chrome.FramePiece.Horizontal));
        }
        finally
        {
            CotabFrame.InFight = false;
        }
    }
}

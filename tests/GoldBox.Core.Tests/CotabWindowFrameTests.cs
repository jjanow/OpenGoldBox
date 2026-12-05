using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>Curse's stone window frame tables (docs/re/cotab-frame.md) located in START.EXE.</summary>
public class CotabWindowFrameTests
{
    [CotabFact]
    public void The_frame_tables_are_found_in_the_program()
    {
        var dir = new CotabGameDirectory(CotabData.Dir!);
        var doc = Data.Cotab.CotabWindowFrame.Read(Data.Cotab.CotabProgram.Open(dir)!.Program);
        Assert.NotNull(doc);
        // root:1330 / 1466 / 16c7: Top, Divider, Bottom, Left, Middle, Right, view box ×4, fight columns ×3.
        Assert.Equal([0x0B50, 0x0B78, 0x0BA0, 0x0BE2, 0x0BFA, 0x0C0B, 0x0BC6, 0x0BD3, 0x0C21, 0x0C2E, 0x0C3D, 0x0C54, 0x0C6B],
            doc!.Source!);
        Assert.Equal([0, 6, 1, 1, 1, 1, 1, 1, 6, 1], doc.Top[..10]);
        Assert.Equal(2, doc.Top[39]);
        Assert.Equal([1, 8, 6], doc.Bottom[..3]);
        Assert.Equal(3, doc.Bottom[39]);
        Assert.Equal([0, 2, 9, 5], doc.Left[..4]);
        Assert.Equal([0, 7, 5], doc.Middle[..3]);
        Assert.Equal(17, doc.Middle.Length);
        Assert.Equal(0, doc.ViewTop[2]);    // DS:0BC8
        Assert.Equal(0, doc.ViewLeft[2]);   // DS:0C23
        Assert.Equal(23, doc.FightLeft.Length);
        Assert.Equal(doc.Source, dir.WindowFrame()!.Source);
    }
}

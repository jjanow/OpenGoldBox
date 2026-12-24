using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>A page of Gateway's ending on the screen (<see cref="GtsfEnding"/>): the frame with the bar on row 19, the
/// pictures, the text; row 24 is the key prompt's.</summary>
public static class GtsfEndView
{
    /// <param name="text">A line's text by its key, null when the module lacks it.</param>
    public static void Draw(IndexedFrame f, TextFont font, ViewPictures pictures, GtsfEndPage page, Func<string, string?> text)
    {
        f.Clear(0);
        ShellFrame.Across(f, 0, 0, 39);
        ShellFrame.Down(f, 0, 0, 23);
        ShellFrame.Down(f, 39, 0, 23);
        ShellFrame.Across(f, GtsfEnding.BarRow, 0, 39);
        foreach (var (col, row) in ((int, int)[])[(0, 0), (39, 0), (0, GtsfEnding.BarRow), (39, GtsfEnding.BarRow)])
            ShellFrame.Cell(f, col, row, ShellFrame.Piece.Corner);
        foreach (var p in page.Pictures)
            pictures.DrawBig(f, p.Column * 8, p.Row * 8, p.Id, GtsfEnding.Disk, p.SeeThrough);
        for (int i = 0; i < page.Lines.Count; i++)
            if (text(GtsfEnding.Key(page.Lines[i])) is { } s)
                Chrome.Text(f, font, 1, GtsfEnding.TextRow + i, s.Length > 38 ? s[..38] : s, GtsfEnding.TextColour);
    }
}

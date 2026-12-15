using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Game;

/// <summary>One drawing step of PoD's front end: a text at (column, row) in a colour, or a cleared rectangle (Text null,
/// the rectangle's corners in Col / Row / Col2 / Row2), or the whole-screen clear root 0142:01C7 (Clear), or PoD
/// <c>root:14f4</c> (Frame: CLEARBOX (0, 0)..(38, 22) by <c>root:1637</c>, then the outer frame <c>root:14e6</c>).</summary>
public readonly record struct PodPageDraw(int Col, int Row, int Colour, string? Text, int Col2 = 0, int Row2 = 0, bool Clear = false,
    bool Frame = false)
{
    /// <summary>PoD <c>root:14f4</c>: the screen above row 23 cleared and the outer frame drawn.</summary>
    public static PodPageDraw OuterFrame => new(0, 0, 0, null, Frame: true);

    public override string ToString() => Clear ? "cls" : Frame ? "frame" : Text is null ? $"clear,{Col},{Row},{Col2},{Row2}" : $"draw,{Col},{Row},{Colour},{Text}";

    /// <summary>PoD <c>tpov_00ec:1c22</c>(record, col, row, suffix): the name in its colour (<see cref="PodSheet.NameColour"/>);
    /// with the flag <paramref name="ecSuffix"/> after it.</summary>
    public static void Name(List<PodPageDraw> d, EclCharacter c, int col, int row, bool suffix, byte mode, string ecSuffix)
    {
        var r = c.Record;
        int colour = PodSheet.NameColour(c, mode);
        string name = System.Text.Encoding.Latin1.GetString(r, 1, r[0]);
        d.Add(new(col, row, colour, name));
        if (suffix)
            d.Add(new((byte)(col + r[0]), row, colour, ecSuffix));
    }

    /// <summary>The engine's page cells (<see cref="ShellSheetPage"/>) as drawing steps: the outer frame, then the texts.</summary>
    public static List<PodPageDraw> Of(IEnumerable<ShellCell> cells) =>
        [OuterFrame, .. cells.Select(x => new PodPageDraw(x.Col, x.Row, x.Colour, x.Text))];
}

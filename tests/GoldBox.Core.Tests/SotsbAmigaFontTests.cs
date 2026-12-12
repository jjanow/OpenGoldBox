using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>SotSB Amiga's own text glyphs (<c>SECRET.FON</c>, s173) drawn through the game font
/// (<see cref="TextFont.AmigaOwnGlyphs"/>): characters take them, the readable QoL font still wins.</summary>
public class SotsbAmigaFontTests
{
    private static int Lit(IndexedFrame f) => Enumerable.Range(0, 64).Count(i => f[i % 8, i / 8] != 0);

    [Fact]
    public void Characters_take_the_amiga_glyphs_and_the_readable_font_still_wins()
    {
        var font = new TextFont(new byte[177 * 8]);              // a blank DOS font
        var f = new IndexedFrame(8, 8);
        font.Draw(f, 0, 0, "A", 15);
        Assert.Equal(0, Lit(f));
        var own = new byte[768];
        own[(0x41 - 0x20) * 8] = 0xFF;                            // 'A': its top row lit
        font.AmigaOwnGlyphs = own;
        f = new IndexedFrame(8, 8);
        font.Draw(f, 0, 0, "A", 15);
        Assert.Equal(8, Lit(f));
        Assert.All(Enumerable.Range(0, 8), x => Assert.Equal(15, f[x, 0]));
        font.Readable = ReadableFont.Instance;                    // QoL FONT: READABLE draws its own 'A'
        f = new IndexedFrame(8, 8);
        font.Draw(f, 0, 0, "A", 15);
        Assert.NotEqual(15, f[7, 0]);                             // column 7 of a readable glyph is always empty
    }
}

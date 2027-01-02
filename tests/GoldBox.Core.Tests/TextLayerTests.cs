using GoldBox.Core.Explore;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>The text noted beside a frame's pixels (docs/clear-letters.md): it follows whatever is drawn over it.</summary>
public class TextLayerTests
{
    /// <summary>A font whose every glyph has the left half of its cell set.</summary>
    private static TextFont Font()
    {
        var g = new byte[177 * 8];
        Array.Fill(g, (byte)0xF0);
        g.AsSpan(' ' * 8, 8).Clear();
        return new TextFont(g);
    }

    private static IndexedFrame Frame(byte ground = 3)
    {
        var f = new IndexedFrame(320, 200) { Text = new TextLayer() };
        f.Clear(ground);
        return f;
    }

    private static string Shown(IndexedFrame f) => string.Concat(f.Text!.Resolve(f, out _).Select(c => c.Char));

    [Fact]
    public void A_layer_changes_no_pixel_and_gives_the_ground_back_without_the_text()
    {
        var with = Frame();
        var without = new IndexedFrame(320, 200);
        without.Clear(3);
        Font().Draw(with, 8, 8, "AB c", 15);
        Font().Draw(without, 8, 8, "AB c", 15);
        Assert.Equal(without.Pixels, with.Pixels);
        var cells = with.Text!.Resolve(with, out var clean);
        Assert.Equal("ABc", string.Concat(cells.Select(c => c.Char)));
        Assert.All(clean, p => Assert.Equal(3, p));
    }

    [Fact]
    public void A_hotkey_drawn_over_its_word_leaves_nothing_behind()
    {
        var f = Frame();
        Font().Draw(f, 0, 0, "SAVE", 10);
        Font().Draw(f, 0, 0, "S", 15);
        var cells = f.Text!.Resolve(f, out var clean);
        Assert.Equal([15, 10, 10, 10], cells.Select(c => (int)c.Colour));
        Assert.All(clean, p => Assert.Equal(3, p));
        // The lit bar over it: its own ground comes back.
        Font().Draw(f, 0, 0, "SAVE", 0, 15);
        Assert.All(f.Text.Resolve(f, out clean), c => Assert.True(c.Ground));
        Assert.Equal(15, clean[0]);
    }

    [Fact]
    public void What_is_covered_is_hidden_and_shows_again_with_its_pixels()
    {
        var f = Frame();
        Font().Draw(f, 0, 0, "ABCD", 15);
        var page = (byte[])f.Pixels.Clone();
        f[9, 2] = 7; // a picture touches the B
        Assert.Equal("ACD", Shown(f));
        f.Clear(0);
        Assert.Equal("", Shown(f));
        page.CopyTo(f.Pixels, 0);
        Assert.Equal("ABCD", Shown(f));
    }

    [Fact]
    public void Swapped_colours_take_the_text_along()
    {
        var f = Frame();
        Font().Draw(f, 0, 0, "AB", 15);
        f.Remap(c => c == 15 ? (byte)7 : c == 3 ? (byte)8 : c);
        var cells = f.Text!.Resolve(f, out var clean);
        Assert.Equal([7, 7], cells.Select(c => (int)c.Colour));
        Assert.All(clean, p => Assert.Equal(8, p));
    }

    [Fact]
    public void Rows_put_back_bring_their_text_in_their_new_colours()
    {
        var f = Frame(8);
        Font().Draw(f, 0, 192, "MOVE", 10);
        Font().Draw(f, 0, 8, "ABOVE", 10);
        var rows = f.Keep(192, 8, c => c switch { 0 => 8, 8 => 0, _ => c });
        f.Clear(0);
        Font().Draw(f, 0, 192, "OTHER", 15);
        for (int again = 0; again < 2; again++)
        {
            f.PutBack(rows);
            var cells = f.Text!.Resolve(f, out var clean);
            Assert.Equal("MOVE", string.Concat(cells.Select(c => c.Char)));
            Assert.All(cells, c => Assert.Equal(10, c.Colour));
            Assert.All(clean, p => Assert.Equal(0, p));
            f.Remap(c => c == 10 ? (byte)7 : c); // a later swap leaves the kept rows alone
        }
        rows.Blank();
        f.PutBack(rows);
        Assert.Equal("", Shown(f));
        Assert.All(f.Pixels, p => Assert.Equal(0, p));
    }

    [Fact]
    public void Picture_glyphs_and_text_over_the_edge_stay_pixels()
    {
        var f = Frame();
        Font().Draw(f, 0, 0, "A" + TextFont.RawGlyph(1), 15);
        Font().Draw(f, 316, 0, "B", 15);
        Assert.Equal("A", Shown(f));
    }

    [Fact]
    public void A_german_font_shows_its_umlauts_and_keeps_its_capitals()
    {
        var g = new byte[64 * 8];
        Array.Fill(g, (byte)0xF0);
        new byte[] { 0x0C, 0x0C, 0x3F, 0x3F, 0x0C, 0x0C, 0, 0 }.CopyTo(g, '$' * 8); // the plus only the German font has there
        var f = Frame();
        new TextFont(g).Draw(f, 0, 0, "F+LLEN#*" + TextFont.Plus, 15);
        Assert.Equal("FÜLLENÄÖ+", Shown(f));
        Assert.All(f.Text!.Resolve(f, out _), c => Assert.True(c.KeepCase));
    }
}

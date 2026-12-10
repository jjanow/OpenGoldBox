using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's frame (SotsbFrame, sotsb-start-menu.md §6): rows across, columns capped next to rows, the divider's caps on
/// the edge columns, the view box's own symbols, the credits page without caps; the symbols read from START.EXE and
/// carried by the import.
/// </summary>
public class SotsbFrameTests
{
    private static readonly LineFrameDocument Doc = new()
    {
        Across = 0x137, Down = 0x135, CapTop = 0x134, CapBottom = 0x136,
        ViewAcross = 0x13B, ViewDown = 0x139, ViewCapTop = 0x138, ViewCapBottom = 0x13A,
    };

    private static int[] Column(IndexedFrame f, int col, int row0, int row1) =>
        [.. Enumerable.Range(row0, row1 - row0 + 1).Select(r => SotsbFrame.SymbolAt(f, col, r))];

    [Fact]
    public void The_full_window_caps_its_columns_under_and_over_its_rows()
    {
        var f = new IndexedFrame(320, 200);
        SotsbFrame.Box(f, Doc, 0, 0, 39, 23); // root:19d0
        Assert.Equal(0x137, SotsbFrame.SymbolAt(f, 0, 0));
        Assert.Equal(0x137, SotsbFrame.SymbolAt(f, 39, 23));
        Assert.Equal(0x137, SotsbFrame.SymbolAt(f, 20, 0));
        Assert.Equal([0x134, 0x135, 0x135], Column(f, 0, 1, 3));
        Assert.Equal([0x135, 0x136], Column(f, 39, 21, 22));
    }

    [Fact]
    public void The_3D_layout_caps_the_edges_at_its_divider_and_column_16_at_its_ends()
    {
        var f = new IndexedFrame(320, 200);
        // ExploreScreen's 3D layout order: the window, the divider, column 16, the view box, the joints.
        SotsbFrame.Box(f, Doc, 0, 0, 39, 23);
        SotsbFrame.Across(f, Doc, 16, 1, 38);
        SotsbFrame.Down(f, Doc, 16, 1, 15);
        SotsbFrame.Box(f, Doc, 2, 2, 14, 14);
        foreach (var (c, r) in new[] { (16, 0), (0, 16), (16, 16), (39, 16) })
            SotsbFrame.Joint(f, Doc, c, r);
        // root:1a90(16): caps at rows 15 and 17 of columns 0 and 39.
        Assert.Equal([0x135, 0x136, 0x137, 0x134, 0x135], Column(f, 0, 14, 18));
        Assert.Equal([0x135, 0x136, 0x137, 0x134, 0x135], Column(f, 39, 14, 18));
        // root:1c69: column 16 rows 1..15, capped at both ends.
        Assert.Equal([0x137, 0x134, 0x135], Column(f, 16, 0, 2));
        Assert.Equal([0x135, 0x136, 0x137], Column(f, 16, 14, 16));
        // The view box: rows 2 and 14 across (corners included), columns 3..13 with their own caps.
        Assert.Equal([0x13B, 0x138, 0x139], Column(f, 2, 2, 4));
        Assert.Equal([0x139, 0x13A, 0x13B], Column(f, 14, 12, 14));
        Assert.Equal(0x13B, SotsbFrame.SymbolAt(f, 8, 14));
    }

    [Fact]
    public void The_fight_frame_caps_its_three_columns_between_rows_0_and_22()
    {
        var f = new IndexedFrame(320, 200);
        SotsbFrame.Across(f, Doc, 0, 0, 39);
        SotsbFrame.Across(f, Doc, 22, 0, 39);
        foreach (int c in (int[])[0, 22, 39])
            SotsbFrame.Down(f, Doc, c, 0, 22);
        foreach (int c in (int[])[0, 22, 39])
        {
            Assert.Equal([0x137, 0x134, 0x135], Column(f, c, 0, 2));
            Assert.Equal([0x135, 0x136, 0x137], Column(f, c, 20, 22));
        }
        Assert.Equal(0, SotsbFrame.SymbolAt(f, 0, 23)); // root:1dbd clears row 23
    }

    [Fact]
    public void The_credits_page_has_no_caps()
    {
        var f = new IndexedFrame(320, 200);
        SotsbFrame.NoCaps = true;
        try
        {
            SotsbFrame.Across(f, Doc, 1, 0, 39);
            SotsbFrame.Across(f, Doc, 23, 0, 39);
            SotsbFrame.Down(f, Doc, 0, 2, 22);
        }
        finally
        {
            SotsbFrame.NoCaps = false;
        }
        Assert.All(Column(f, 0, 2, 22), s => Assert.Equal(0x135, s));
        Assert.Equal(0, SotsbFrame.SymbolAt(f, 0, 0));
    }

    [Fact]
    public void A_cell_overdrawn_since_no_longer_counts_as_frame()
    {
        SotsbFrame.Symbols = SymbolSetWithFrame();
        try
        {
            var g = new IndexedFrame(320, 200);
            SotsbFrame.Across(g, Doc, 16, 0, 39);
            Assert.Equal(0x137, SotsbFrame.SymbolAt(g, 5, 16));
            g.Clear(0);
            Assert.Equal(0, SotsbFrame.SymbolAt(g, 5, 16));
            SotsbFrame.Down(g, Doc, 0, 15, 17); // no row stands any more: no caps
            Assert.Equal([0x135, 0x135, 0x135], Column(g, 0, 15, 17));
        }
        finally
        {
            SotsbFrame.Symbols = null;
        }
    }

    // A symbol set whose block 4 (from 256) holds tiles 52..59 in distinct colours.
    private static SymbolSet SymbolSetWithFrame()
    {
        var s = new SymbolSet([1, 46, 116, 186, 256], 45);
        var px = new byte[60 * SymbolSet.TilePixels];
        for (int t = 52; t < 60; t++)
            for (int i = 0; i < SymbolSet.TilePixels; i++)
                px[t * SymbolSet.TilePixels + i] = (byte)(1 + (t + i) % 7);
        s.SetBlock(4, px);
        return s;
    }

    [SotsbFact]
    public void The_symbols_are_read_from_the_program_and_carried_by_the_import()
    {
        var dir = new SotsbGameDirectory(SotsbData.Dir!);
        var doc = dir.LineFrame();
        Assert.NotNull(doc);
        Assert.Equal((0x137, 0x135, 0x134, 0x136), (doc!.Across, doc.Down, doc.CapTop, doc.CapBottom));
        Assert.Equal((0x13B, 0x139, 0x138, 0x13A), (doc.ViewAcross, doc.ViewDown, doc.ViewCapTop, doc.ViewCapBottom));
        Assert.Equal([0x1A9F, 0x1C81], doc.Source!); // root:1a90's divider loop, root:1c69's column 16
        // The tiles: 8X8D1 block 202 (symbol block 4 from 256) holds them.
        var art = GoldBox.Data.Por.PorViewArt.Load(dir);
        Assert.Equal(SymbolSet.TilePixels, art.Symbols.Tile(0x13B).Length);
        var module = TestImportCache.Import("sotsb-module", SotsbData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir;
        Assert.Equal(doc, GameModule.OpenContent(module).LineFrame() with { Source = doc.Source });
    }
}

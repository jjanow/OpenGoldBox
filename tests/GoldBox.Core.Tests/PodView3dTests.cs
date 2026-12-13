using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's 3D view (docs/re/pod-view3d.md): the tables from the player's GAME.EXE / GAME.OVR, the wall sets and tiles,
/// and the composer and backdrop against the program itself (private fixtures <c>pod/program-v1.10/view3d.json</c>
/// from <c>tools/scripts/pod_view3d_oracle.py</c>, PoD <c>tpov_012a:0737</c> / <c>tpov_012a:0000</c>, and
/// <c>backdrop.json</c> from <c>pod_backdrop_oracle.py</c>, PoD <c>tpov_012a:019d</c>, run under emulation).
/// </summary>
public sealed class PodView3dTests
{
    private static readonly Lazy<PodViewTables> Tables = new(() => PodView.Tables(PodProgram.Open(PodData.Dir!)!)!);

    private static string? Fixture(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>The piece table at DS:0D64 (PoR's values), the symbol blocks (DS:3EA0 / 3EA6) and the backdrop's set (PoD <c>tpov_012a:0175</c>).</summary>
    [PodFact]
    public void The_view_tables_are_read_from_the_program()
    {
        var t = Tables.Value;
        Assert.Equal([0, 2, 6, 10, 22, 38, 54, 110, 132, 154], t.Layout.Start);
        Assert.Equal([5, 4, 6, 4, 2, 7, 2, 0, 9, 5], t.Layout.Column);
        Assert.Equal([0, 256, 296], t.Symbols.Bases);
        Assert.Equal([255, 275, 307], t.Symbols.Limits);
        Assert.Equal([0, 4], Enumerable.Range(0, 256).Where(t.InSkySet));
        Assert.Null(t.Symbols.Resolve(0));
        Assert.Equal((0, 255), t.Symbols.Resolve(255));
        Assert.Equal((1, 0x10), t.Symbols.Resolve(PodView3D.AreaMapArrows));
        Assert.Equal((2, 0), t.Symbols.Resolve(296));
        Assert.Null(t.Symbols.Resolve(308));
        Assert.Equal(7, t.ExploreCommands!.Count); // DS:2F3A, pushed by the explore loop PoD tpov_0068:0259
    }

    /// <summary>
    /// Every symbol PoD's Draw3DView <c>tpov_012a:0737</c> and area map <c>tpov_012a:0000</c> put (in order, masked flag and
    /// block kind included) equals <see cref="PodView3D.Compose"/> / <see cref="PodView3D.ComposeAreaMap"/>, on 400 cases
    /// (scripts 0 and 80 read 0 off the map, the others wrap); the backdrop runs once per 3D view, never for the area map.
    /// </summary>
    [PodFact]
    public void The_composer_draws_what_the_program_draws()
    {
        var path = Fixture("view3d.json");
        Assert.NotNull(path); // tests/fixtures-private is part of this repository
        var root = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        var buffers = root.GetProperty("buffers").EnumerateArray().Select(b => Convert.FromHexString(b.GetString()!)).ToArray();
        var layout = Tables.Value.Layout;
        var noRebase = new SymbolSet([1, 46, 116, 186, 256], 255);
        int cases = 0, puts = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            var planes = new byte[AreaMap.PlanesLength];
            Convert.FromHexString(c.GetProperty("planes").GetString()!).CopyTo(planes, 0);
            int script = c.GetProperty("script").GetInt32();
            var map = new AreaMap(planes) { Bounded = script is 0 or 80 };
            var walls = new WallBuffer();
            walls.Load(1, 1, buffers[c.GetProperty("buffer").GetInt32()], noRebase);
            int x = c.GetProperty("x").GetInt32(), y = c.GetProperty("y").GetInt32(), f = c.GetProperty("facing").GetInt32();
            bool areaMap = c.GetProperty("areaMap").GetInt32() != 0;
            var expected = areaMap ? PodView3D.ComposeAreaMap(map, x, y, f) : PodView3D.Compose(map, x, y, f, layout, walls);
            var got = c.GetProperty("puts").EnumerateArray().Select(p => p.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
            Assert.Equal(expected.Count, got.Count);
            for (int i = 0; i < got.Count; i++)
            {
                Assert.Equal(areaMap ? 0 : 1, got[i][0]); // masked flag
                Assert.Equal(1, got[i][1]);
                Assert.Equal((expected[i].Column, expected[i].Row, expected[i].Symbol), (got[i][4] - 2, got[i][3] - 2, got[i][2]));
            }
            Assert.Equal(areaMap ? 0 : 1, c.GetProperty("backdrop").GetInt32());
            cases++;
            puts += got.Count;
        }
        Assert.Equal(400, cases);
        Assert.True(puts > 30000);
    }

    /// <summary>
    /// PoD's backdrop <c>tpov_012a:019d</c> on 300 random states: the fills (colour cells, rows, first row), which picture
    /// it (re)loads and draws, and DS:C615 / C612 / C613 afterwards equal <see cref="PodBackdrop.Redraw"/>.
    /// </summary>
    [PodFact]
    public void The_backdrop_chooses_what_the_program_chooses()
    {
        var path = Fixture("backdrop.json");
        Assert.NotNull(path);
        var t = Tables.Value;
        int cases = 0;
        foreach (var c in JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("cases").EnumerateArray())
        {
            int I(string k) => c.GetProperty(k).GetInt32();
            var b = new PodBackdrop
            {
                SkyKind = I("kind"), PaletteDue = I("c612") != 0, BackColours = I("c613") != 0,
                BackBlock = I("back") != 0 ? 99 : null,
            };
            var d = b.Redraw(I("event"), t.InSkySet(I("b39")), I("b7"), I("b3a"), I("set"));
            var log = c.GetProperty("log").EnumerateArray().Select(e => e.EnumerateArray().ToArray()).ToList();
            var fills = c.GetProperty("fills").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            // the three fills: colour, rows, cells 11, first row, column 2
            for (int k = 0; k < 3; k++)
            {
                Assert.Equal("fill", log[k][0].GetString());
                var (cell, rows, top) = PodBackdrop.Fills[k];
                Assert.Equal([fills[cell], rows, 11, top, 2], log[k].Skip(1).Select(v => v.GetInt32()));
            }
            var loads = log.Where(e => e[0].GetString() == "load").ToList();
            if (d.Loaded)
            {
                var l = Assert.Single(loads);
                Assert.Equal(d.Sky ? "skygrnd" : "back1", l[1].GetString());
                Assert.Equal(d.Block, l[2].GetInt32());
                Assert.Equal(0, l[3].GetInt32()); // flags 0: no mask
                if (d.Sky)
                    Assert.Equal(IndexedFrame.MaskColour, l[4].GetInt32());
                var pal = Assert.Single(log, e => e[0].GetString() == "palette");
                Assert.Equal(d.Sky ? 0xC61E : 0xC91E, pal[1].GetInt32());
                Assert.Equal([PodBackdrop.FirstColour, PodBackdrop.ColourCount], pal.Skip(2).Select(v => v.GetInt32()));
            }
            else
                Assert.Empty(loads);
            Assert.Equal(d.Sky && d.Loaded ? 1 : 0, log.Count(e => e[0].GetString() == "free"));
            var draw = Assert.Single(log, e => e[0].GetString() == "draw");
            // the picture drawn: the block loaded now, else the oracle's made-up pointers (0x66 SKYGRND, 0x77 BACK1)
            Assert.Equal(d.Loaded ? d.Block : d.Sky ? 0x66 : 0x77, draw[1].GetInt32());
            Assert.Equal([0, 0, 2, 2], draw.Skip(2).Select(v => v.GetInt32()));
            var after = c.GetProperty("after");
            Assert.Equal(after.GetProperty("kind").GetInt32(), b.SkyKind);
            Assert.Equal(after.GetProperty("c612").GetInt32() != 0, b.PaletteDue);
            Assert.Equal(after.GetProperty("c613").GetInt32() != 0, b.BackColours);
            cases++;
        }
        Assert.Equal(300, cases);
    }

    /// <summary>
    /// Every WALLDEF1 set loads (three 780-byte blocks) with its 8X8D1 tiles (256 of 8 × 8) and BACK1 picture; the
    /// area-map block 8X8D0 202 holds the 20 symbols 0x100..0x113 the area map draws; BORDERS 0..3 load as block 2.
    /// </summary>
    [PodFact]
    public void Every_wall_set_loads_with_its_tiles_and_backdrop()
    {
        var dir = PodData.Dir!;
        var sets = PodArtFiles.Open(dir, "WALLDEF1")!.Entries.Select(e => (int)e.Id).ToList();
        Assert.Equal(6, sets.Count);
        var t = Tables.Value;
        foreach (var set in sets)
        {
            var art = PodViewArt.FromGameDirectory(dir);
            Assert.True(art.LoadWallSet(set));
            Assert.Empty(art.Diagnostics);
            Assert.All(art.Walls.SetIds, id => Assert.Equal(set, id));
            Assert.Equal(256, art.Blocks[0]!.Items.Count);
            Assert.Equal((88, 88), (art.Back!.Width, art.Back.Height));
            Assert.Equal((PodBackdrop.FirstColour, PodBackdrop.ColourCount), (art.Back.Colours.First, art.Back.Colours.Count));
            foreach (var s in art.Walls.Data)
                if (s != 0)
                    Assert.Equal(64, art.Tile(t.Symbols, s).Length);
        }
        var a = PodViewArt.FromGameDirectory(dir);
        a.LoadAreaMapTiles();
        for (int s = PodView3D.AreaMapSquares; s < PodView3D.AreaMapArrows + 4; s++)
            Assert.Equal(64, a.Tile(t.Symbols, s).Length);
        for (int k = 1; k <= 4; k++)
        {
            a.LoadSky(k);
            Assert.Equal((88, 88), (a.Sky!.Width, a.Sky.Height));
        }
        foreach (var style in new[] { 0, 1, 2, 3, 4 })
        {
            a.LoadBorders(style);
            Assert.Equal(11, a.Blocks[2]!.Items.Count);
        }
        Assert.Empty(a.Diagnostics);
    }

    /// <summary>
    /// The view against DOSBox-X (VGA, private frames <c>pod/dosbox-v1.10/view/</c>, recipe in that folder's README):
    /// the <c>temple</c> save (map 16 at (4, 14), wall set 1, global bytes 7 / 0x39 / 0x3A = 0, so SKYGRND 1) facing
    /// N, E, S, W, and the area map (A) facing N. The view's 88 × 88 pixels at (24, 24), through the DAC as the program
    /// leaves it, equal the emulator's RGB pixel for pixel.
    /// </summary>
    [PodTheory]
    [InlineData("temple_n", 0, false, 0, 0, 0, 0)]
    [InlineData("temple_e", 2, false, 0, 0, 0, 0)]
    [InlineData("temple_s", 4, false, 0, 0, 0, 0)]
    [InlineData("temple_w", 6, false, 0, 0, 0, 0)]
    [InlineData("temple_area", 0, true, 0, 0, 0, 0)]
    [InlineData("view_night", 0, false, 0, 14, 0, 0)]   // global byte 7 = 14: SKYGRND 2
    [InlineData("view_kind3", 0, false, 0, 0, 0, 1)]    // global byte 0x3A = 1: SKYGRND 3
    [InlineData("view_kind4", 0, false, 0, 0, 1, 0)]    // global byte 0x39 = 1, not in the set: SKYGRND 4
    [InlineData("view_indoor", 0, false, 0x80, 0, 0, 0)] // event byte DS:A9F7 = 0x80: BACK1 1
    public void The_view_matches_dosbox(string frame, int facing, bool areaMap, int eventByte, int g7, int g39, int g3A)
    {
        var dir = PodData.Dir!;
        var (diff, frameOut, pal) = Compare(frame, () => PodViewArt.FromGameDirectory(dir), Tables.Value, facing, areaMap, eventByte, g7, g39, g3A);
        if (diff > 0 && Environment.GetEnvironmentVariable("GOLDBOX_POD_VIEW_PNG") is { Length: > 0 } dump)
            File.WriteAllBytes(Path.Combine(dump, frame + "_client.png"), IndexedPng.Encode(320, 200, frameOut.Pixels, pal.Rgb8()));
        // the comparison sees a wrong view: the next facing differs in many pixels (the area map in the arrow only)
        Assert.True(Compare(frame, () => PodViewArt.FromGameDirectory(dir), Tables.Value, (facing + 2) % 8, areaMap, eventByte, g7, g39, g3A).Diff
            > (areaMap ? 4 : 500));
        Assert.Equal(0, diff);
    }

    /// <summary>
    /// The module path: <c>goldbox-import pod</c> writes <c>rules/view.json</c> with PoD's fields (the same tables), and the
    /// view drawn from the module's art blocks (<c>GameModule.ArtData</c>) equals DOSBox-X's <c>temple_n</c> and <c>view_indoor</c>.
    /// </summary>
    [PodFact]
    public void The_module_draws_the_same_view()
    {
        var (outDir, _) = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => GoldBox.Data.Module.Pod.PodImporter.Import(g, o));
        var module = GameModule.OpenContent(outDir);
        var t = PodViewImport.Read(module);
        Assert.NotNull(t);
        Assert.Equal(Tables.Value.Layout.Start, t.Layout.Start);
        Assert.Equal(Tables.Value.Layout.Row, t.Layout.Row);
        Assert.Equal(Tables.Value.Symbols.Bases, t.Symbols.Bases);
        Assert.Equal(Tables.Value.Symbols.Limits, t.Symbols.Limits);
        Assert.Equal(Tables.Value.SkySet, t.SkySet);
        Assert.Equal(Tables.Value.ExploreCommands, t.ExploreCommands);
        // the frame lists and the colour-cycling table travel in the same file
        var program = PodProgram.Open(PodData.Dir!)!;
        var layouts = PodViewImport.FrameLayouts(module)!;
        foreach (var (name, layout) in PodFrames.Layouts(program)!)
            Assert.Equal(layout.Pieces, layouts[name].Pieces);
        Assert.Equal(PodPictures.ColourCycles(program, 0x85), PodViewImport.ColourCycles(module, 0x85));
        Assert.Equal(4, PodViewImport.ColourCycles(module, 0x85).Count);
        Assert.Empty(PodViewImport.ColourCycles(module, 148));
        Assert.Equal(0, Compare("temple_n", () => PodViewImport.Art(module), t, 0, false, 0, 0, 0, 0).Diff);
        Assert.Equal(0, Compare("view_indoor", () => PodViewImport.Art(module), t, 0, false, 0x80, 0, 0, 0).Diff);
    }

    /// <summary>The view drawn at (24, 24) on map 16 at (4, 14) with wall set 1, against a stored DOSBox-X frame: the pixels that differ.</summary>
    private static (int Diff, IndexedFrame F, VgaPalette P) Compare(string frame, Func<PodViewArt> art, PodViewTables tables,
        int facing, bool areaMap, int eventByte, int g7, int g39, int g3A)
    {
        var png = Fixture(Path.Combine("..", "dosbox-v1.10", "view", frame + ".png"));
        Assert.NotNull(png);
        var bytes = File.ReadAllBytes(png);
        var (w, h, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        Assert.Equal((320, 200), (w, h));
        // the GEO block's 2-byte prefix is ignored (survey-pod.md section 2)
        var map = new AreaMap(PodArtFiles.Open(PodData.Dir!, "GEO1")!.Block(16)!.AsSpan(2), 16);
        var screen = new PodViewScreen(art(), tables);
        screen.Art.LoadAreaMapTiles();
        Assert.True(screen.LoadWallSet(1));
        var f = new IndexedFrame(320, 200);
        screen.Redraw(f, 24, 24, map, 4, 14, facing, areaMap, eventByte, g7, g39, g3A);
        Assert.Empty(screen.Art.Diagnostics);
        int diff = 0;
        for (int y = 24; y < 24 + 88; y++)
            for (int x = 24; x < 24 + 88; x++)
            {
                var (r, g, b) = screen.Palette.Colour(f[x, y]);
                int k = px[y * 320 + x];
                if ((r, g, b) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                    diff++;
            }
        return (diff, f, screen.Palette);
    }
}

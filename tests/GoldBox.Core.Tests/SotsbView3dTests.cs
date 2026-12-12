using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's 3D view (docs/re/sotsb-view3d.md): the tables found in the expanded START.EXE image, the wall sets and tiles
/// from its WALLDEF / 8X8D files, and the composer against the program itself (the private fixture
/// <c>sotsb/program-v1.30/view3d.json</c>, <c>tools/scripts/sotsb_view3d_oracle.py</c>: Draw3DView
/// <c>tpov_017e:0815</c> and the area map <c>tpov_017e:0000</c> on random maps and wall buffers under emulation).
/// </summary>
public sealed class SotsbView3dTests
{
    private static readonly Lazy<SotsbProgram> Blades = new(() => SotsbProgram.Open(SotsbData.Open())!);

    [SotsbFact]
    public void The_view_tables_are_found_in_the_expanded_image()
    {
        var p = Blades.Value;
        var (layout, at) = PorStartExe.FindLayout(p.Program.Image);
        Assert.Equal(0x0AD8, at - p.Program.DataSegment);
        var v = Assert.IsType<PorViewTables>(p.ViewTables());
        Assert.Equal(layout.Start, v.Layout.Start);
        // The redraw tpov_0174:0034 reads DS:0AA8[area word 0x1FA / 0x1FC]: the same 16 colours as Curse's DS:0A8A.
        Assert.Equal(p.Program.Ds.Slice(0x0AA8, 16).ToArray(), v.SkyColours);
        // The command line from GAME.OVR (tpov_00d6:088e): seven words.
        Assert.Equal(7, v.ExploreCommands!.Count);
        // The raw file is EXEPACKed over the table: PoR's search on the file does not find it.
        Assert.Throws<FormatException>(() => new PorStartExe(File.ReadAllBytes(Path.Combine(SotsbData.Dir!, "START.EXE"))));
    }

    [SotsbFact]
    public void The_view_tables_are_curses()
    {
        if (CotabData.Dir is not { } d)
            return;
        var curse = CotabProgramImport.ViewTables(new CotabGameDirectory(d))!;
        var v = Blades.Value.ViewTables()!;
        Assert.Equal(curse.Layout.Start, v.Layout.Start);
        Assert.Equal(curse.Layout.Width, v.Layout.Width);
        Assert.Equal(curse.Layout.Height, v.Layout.Height);
        Assert.Equal(curse.Layout.Column, v.Layout.Column);
        Assert.Equal(curse.Layout.Row, v.Layout.Row);
        Assert.Equal(curse.SkyColours, v.SkyColours);
    }

    /// <summary>
    /// The symbol bases DS:1A7C and the rebasing threshold DS:1A86 the wall-set loader <c>tpov_017e:101b</c> reads are
    /// the ones <see cref="SymbolSet.FromCounts"/> derives from the tile counts (common block 203, a wall block).
    /// </summary>
    [SotsbFact]
    public void The_symbol_bases_follow_from_the_tile_counts()
    {
        var ds = Blades.Value.Program.Ds.ToArray();
        var bases = Enumerable.Range(0, 5).Select(i => (int)BitConverter.ToUInt16(ds, 0x1A7C + 2 * i)).ToArray();
        var art = PorViewArt.Load(new SotsbContent(SotsbData.Dir!));
        Assert.Equal(bases, art.Symbols.Bases);
        Assert.Equal(ds[0x1A86], art.Symbols.RebaseThreshold);
        Assert.Equal(256, bases[4]);
    }

    /// <summary>
    /// The wall sets as the scripts' LOADPIECES fill the slots (geo.py refs; a k-block set fills k slots from its own,
    /// the third operand goes to slot 3): every symbol of the loaded walls has a tile. Set 7 (two blocks) draws some
    /// walls with slot 3's tiles (symbols 186..255): those are set 19's in script 34 (7, 8, 19), so it is checked with
    /// 19 in slot 3; with the 127 of script 32 (7, 8, 127) they show whatever slot 3 holds (read; `PorViewArt` keeps an emptied slot's tiles, sotsb-view3d.md). Set 13 (script 96:
    /// 13, 14, 127 with the two-flag rule) likewise: checked after set 3, whose third block stays in slot 3.
    /// </summary>
    [SotsbFact]
    public void Every_wall_set_loads_with_tiles_for_all_its_symbols()
    {
        var dir = new SotsbContent(SotsbData.Dir!);
        var sets = Enumerable.Range(1, 3).SelectMany(d => dir.Dax($"WALLDEF{d}.DAX")!.Entries.Select(e => (Disk: d, Id: (int)e.Id))).ToList();
        Assert.Equal(10, sets.Count);
        (int Disk, (int Slot, int Id)[] Loads)[] combos =
        [
            (1, [(1, 10), (3, 19)]), (1, [(1, 21)]), (1, [(1, 7), (3, 19)]), (2, [(1, 1)]), (2, [(1, 6)]),
            (2, [(1, 15), (3, 9)]), (3, [(1, 3)]), (3, [(1, 3), (1, 13)]),
        ];
        Assert.Equal(sets.Select(s => s.Id).Order(), combos.SelectMany(c => c.Loads.Select(l => l.Id)).Distinct().Order());
        foreach (var (disk, loads) in combos)
        {
            var art = PorViewArt.Load(dir);
            foreach (var (slot, id) in loads)
            {
                art.LoadWallSet(disk, slot, id);
                Assert.Equal(id, art.Walls.SetIds[slot - 1]);
            }
            Assert.Empty(art.Diagnostics);
            for (int slot = 0; slot < 3; slot++)
                if (art.Walls.SetIds[slot] is not null)
                    foreach (var s in art.Walls.Data.Slice(slot * WallBuffer.SlotSize, WallBuffer.SlotSize))
                        if (s != 0)
                            Assert.False(art.Symbols.Tile(s).IsEmpty, $"disk {disk} sets {string.Join(",", loads)}: symbol {s} has no tile");
        }
        // The area-map block: every symbol the area map draws (arrows 256..259, squares 260..275) has a tile.
        var a = PorViewArt.Load(dir);
        for (int s = 256; s < 276; s++)
            Assert.False(a.Symbols.Tile(s).IsEmpty, $"area-map symbol {s} has no tile");
        Assert.Equal("8X8D5", PorViewArt.FontFile(GameProfiles.Sotsb));
    }

    /// <summary>
    /// Save B (script 16, the camp at 5,5 E; dosbox-v1.3 README) on the host with SotSB's own art: the map, the three-block
    /// wall set 21 and its tiles are in, and the 3D view draws walls over the SKY backdrop. With
    /// <c>GOLDBOX_SOTSB_VIEW_PNG</c> set, the 88×88 view is written there (EGA palette) for a look.
    /// </summary>
    [SotsbFact]
    public void Save_B_draws_its_3d_view()
    {
        string? saves = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && saves is null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "dosbox-v1.3", "saves")))
                saves = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "dosbox-v1.3", "saves");
        Assert.NotNull(saves); // tests/fixtures-private is part of this repository
        var content = new SotsbContent(SotsbData.Dir!);
        var art = PorViewArt.Load(content);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadSotsbSave(content, art, Path.Combine(saves, "SAVGAMB.DAT"), player, 1);
        Assert.NotNull(g.Loop.Map);
        Assert.Empty(art.Diagnostics);
        Assert.All(art.Walls.SetIds, id => Assert.Equal(21, id));
        var p = g.Memory.Position;
        Assert.NotEmpty(View3D.Compose(g.Loop.Map!, p.X, p.Y, p.Facing, art.Layout, art.Walls));
        var f = new IndexedFrame(88, 88);
        g.DrawView(f, 0, 0, areaMap: false);
        Assert.True(f.Pixels.Distinct().Count() > 3);
        // The SKY path: the bottom row is SKY 252's cobblestones (several colours), not PoR's flat ground fill.
        Assert.True(Enumerable.Range(0, 88).Select(x => f[x, 87]).Distinct().Count() > 1);
        if (Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_VIEW_PNG") is { Length: > 0 } png)
            File.WriteAllBytes(png, IndexedPng.Encode(88, 88, f.Pixels, IndexedPng.EgaPalette));
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    // ---- the composer against the program ----------------------------------------------------------------------

    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "view3d.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture sotsb/program-v1.30/view3d.json";
            else if (CotabData.Dir is null && !SotsbData.Present)
                Skip = "needs SotSB's (or Curse's) files for the view tables: set " + SotsbData.EnvVar;
        }
    }

    private static ViewLayout Layout() =>
        SotsbData.Present ? Blades.Value.ViewTables()!.Layout : CotabProgramImport.ViewTables(new CotabGameDirectory(CotabData.Dir!))!.Layout;

    /// <summary>
    /// Every symbol Draw3DView and the area map put (in order, with the masked / unmasked flag) equals
    /// <see cref="View3D.Compose"/> / <see cref="View3D.ComposeAreaMap"/> with SotSB's tables, on 400 cases (scripts 0
    /// and 80 read 0 off the map, the others wrap).
    /// </summary>
    [OracleFact]
    public void The_composer_draws_what_the_program_draws()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Fixture!)).RootElement;
        var buffers = root.GetProperty("buffers").EnumerateArray().Select(b => Convert.FromHexString(b.GetString()!)).ToArray();
        var layout = Layout();
        var symbols = SymbolSet.FromCounts(45, 70);
        int cases = 0, puts = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            var planes = new byte[AreaMap.PlanesLength];
            Convert.FromHexString(c.GetProperty("planes").GetString()!).CopyTo(planes, 0);
            int script = c.GetProperty("script").GetInt32();
            var map = new AreaMap(planes) { Bounded = script is 0 or 80 };
            var walls = new WallBuffer();
            walls.Load(1, 1, buffers[c.GetProperty("buffer").GetInt32()], symbols); // slot 1: no rebasing
            int x = c.GetProperty("x").GetInt32(), y = c.GetProperty("y").GetInt32(), f = c.GetProperty("facing").GetInt32();
            bool areaMap = c.GetProperty("areaMap").GetInt32() != 0;
            var expected = areaMap
                ? View3D.ComposeAreaMap(map, x, y, f, symbols.Bases[4])
                : View3D.Compose(map, x, y, f, layout, walls);
            var got = c.GetProperty("puts").EnumerateArray().Select(p => p.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
            Assert.Equal(expected.Count, got.Count);
            for (int i = 0; i < got.Count; i++)
            {
                Assert.Equal(areaMap ? 0 : 1, got[i][0]);
                Assert.Equal((expected[i].Column, expected[i].Row, expected[i].Symbol), (got[i][4] - 2, got[i][3] - 2, got[i][2]));
            }
            cases++;
            puts += got.Count;
        }
        Assert.Equal(400, cases);
        Assert.True(puts > 30000);
    }
}

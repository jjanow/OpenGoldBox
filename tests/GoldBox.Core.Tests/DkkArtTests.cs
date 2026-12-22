using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' DOS art import, wall sets, 3D view, backdrops and picture files (step 5 G5 / G8, s231; docs/re/dkk-view3d.md),
/// from the player's folder (<c>GOLDBOX_DKK_DIR</c>; skipped without) and from a module of it.
/// </summary>
public sealed class DkkArtTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("dkk-art-module", DkkData.Dir!, importer: DkkArtImport.ArtOnly));

    private static string? Fixture(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private sealed class DkkViewOracleFactAttribute : FactAttribute
    {
        public DkkViewOracleFactAttribute()
        {
            if (!DkkData.Present)
                Skip = DkkData.SkipReason;
            else if (Fixture("view3d.json") is null)
                Skip = "needs the private fixture dkk/program-v1.10/view3d.json (tools/scripts/dkk_view3d_oracle.py)";
        }
    }

    private static PorPlayer Player() => new(new ScriptedEclHost { StopWhenInputMissing = true },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());

    private sealed class NoUi : IAreaUi
    {
        public Doors.DoorAction? ChooseDoorAction(Doors.DoorBarrier barrier, IReadOnlyList<Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    /// <summary>A game at a new game's state on map <paramref name="map"/>, wall set <paramref name="set"/> in the program's slot 0.</summary>
    private static PorGame Game(IGameContent content, int map, int set, int x, int y, int facing)
    {
        var g = PorGame.CokNewGame(content, PorViewArt.Load(content), new EclParty(), Player(), 1);
        g.Memory.Disk = (byte)content.MapDisk(map)!.Value;
        g.AreaHost.LoadMap(map);
        g.AreaHost.LoadWallSet(0, set);
        (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing) = ((byte)x, (byte)y, (byte)facing);
        return g;
    }

    private static string Hash(byte[] b) => Convert.ToHexStringLower(SHA256.HashData(b))[..16];

    [DkkFact]
    public void Every_art_block_is_imported_and_rebuilds()
    {
        var (dir, report) = Module.Value;
        var module = GameModule.OpenContent(dir);
        var game = DkkData.Open();
        int blocks = 0;
        foreach (var path in Directory.EnumerateFiles(game.Root, "*.DAX"))
        {
            var name = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
            if (PorImporter.IsNotArt(name) || DkkArtImport.Skipped.Contains(name))
                continue;
            var f = game.Dax(name + ".DAX")!;
            foreach (var e in f.Entries)
            {
                var b = f.Decode(e);
                Assert.True(module.ArtData(name, e.Id)?.AsSpan().SequenceEqual(b), $"{name} {e.Id}");
                if (!name.StartsWith("WALLDEF", StringComparison.Ordinal) && (name, e.Id) != ("8X8D1", PorViewArt.FontBlock))
                    Assert.True(module.Picture(name, e.Id) is { Count: > 0 }, $"{name} {e.Id} is no picture");
                blocks++;
            }
        }
        Assert.Equal(blocks, report.Pictures + report.ArtData);
        Assert.Equal(8, report.ArtData); // the seven WALLDEF blocks and the font
        Assert.False(Directory.Exists(Path.Combine(dir, "art", "dos", "sound")));
        Assert.Contains(report.Notes, n => n.StartsWith("SOUND.DAX not imported", StringComparison.Ordinal));
    }

    [DkkFact]
    public void Fixed_files_hold_the_blocks_the_program_opens_there()
    {
        var game = DkkData.Open();
        for (int set = 1; set <= 7; set++)
        {
            int d = DkkPictures.WallFile(set)!.Value;
            Assert.Equal(3 * WallBuffer.SlotSize, game.ArtData($"WALLDEF{d}", set)!.Length);
            Assert.Equal(256, Assert.Single(game.Picture($"8X8D{d}", set)!).Items.Count);
            var back = Assert.Single(game.Picture($"BACK{d}", set)!);
            Assert.Equal((88, 88), (back.Width, back.Height));
        }
        Assert.Null(DkkPictures.WallFile(8));
        for (int id = 0; id < 256; id++)
        {
            if (DkkPictures.PicDisk(id, 0) is not 0 and var p)
                Assert.NotNull(game.Picture($"PIC{p}", id));
            if (DkkPictures.SpriteDisk(id, 0) is not 0 and var s)
                Assert.NotNull(game.Picture($"SPRIT{s}", id));
        }
        // The files the disk byte never reaches (4-7) hold nothing else.
        for (int d = 4; d <= 7; d++)
            foreach (var e in game.Dax($"PIC{d}.DAX")!.Entries)
                Assert.Equal(d, DkkPictures.PicDisk(e.Id, 0));
        Assert.NotNull(game.Picture("BIGPIC1", DkkPictures.OverlandPicture));
        Assert.Equal(8, Assert.Single(game.Picture("8X8D1", DkkPictures.MarkerBlock)!).Width);
    }

    [DkkFact]
    public void The_view_tables_come_from_the_program_and_the_module()
    {
        foreach (var t in new[] { DkkView.Read(DkkData.Open()), GameModule.OpenContent(Module.Value.Dir).ViewTables() })
        {
            Assert.NotNull(t);
            Assert.Equal([0, 2, 6, 10, 22, 38, 54, 110, 132, 154], t.Layout.Start);
            Assert.Equal([5, 4, 6, 4, 2, 7, 2, 0, 9, 5], t.Layout.Column);
            Assert.Equal([0, 15, 4, 11, 13, 2, 9, 14, 0, 15, 4, 11, 13, 2, 9, 14], t.SkyColours);
            Assert.Equal(7, t.ExploreCommands?.Count);
        }
    }

    /// <summary>
    /// The symbols the program's <c>tpov_00f7:0691</c> puts (3D view and area map, 400 cases on made-up maps and walls), and the
    /// pictures its backdrop draws, against <see cref="View3D.Compose"/>, <see cref="DkkPictures.ComposeAreaMap"/> and
    /// <see cref="DkkPictures.Backdrop"/> (tools/scripts/dkk_view3d_oracle.py).
    /// </summary>
    [DkkViewOracleFact]
    public void The_view_draws_what_the_program_draws()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Fixture("view3d.json")!)).RootElement;
        var buffers = root.GetProperty("buffers").EnumerateArray().Select(b => Convert.FromHexString(b.GetString()!)).ToArray();
        var layout = DkkView.Read(DkkData.Open())!.Layout;
        var symbols = new SymbolSet(DkkPictures.SymbolBases, 256, DkkPictures.SymbolLimits);
        int cases = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            int Int(string n) => c.GetProperty(n).GetInt32();
            var planes = new byte[AreaMap.PlanesLength];
            Convert.FromHexString(c.GetProperty("planes").GetString()!).CopyTo(planes, 0);
            var map = new AreaMap(planes) { Bounded = Int("script") is 0 or 80 };
            var walls = new WallBuffer();
            walls.Load(1, 1, buffers[Int("buffer")], symbols);
            bool areaMap = Int("areaMap") != 0;
            var expected = areaMap ? DkkPictures.ComposeAreaMap(map, Int("x"), Int("y"), Int("facing"))
                : View3D.Compose(map, Int("x"), Int("y"), Int("facing"), layout, walls);
            var got = c.GetProperty("puts").EnumerateArray().Select(p => p.EnumerateArray().Select(v => v.GetInt32()).ToArray())
                .Select(p => (p[0], new ViewSymbol(p[3] - 2, p[2] - 2, p[1]))).ToList();
            Assert.Equal(expected.Select(s => (areaMap ? 0 : 1, s)), got);

            var draws = c.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == "draw").Select(l => l[1].GetString()).ToList();
            bool back = c.GetProperty("loaded").EnumerateArray().Any(l => l.GetString() == "back");
            var pictures = areaMap ? [] : DkkPictures.Backdrop(Int("event"), Int("hour"), back ? 1 : null)
                .Select(b => b.File == "BACK1" ? "back" : b.Block == DkkPictures.NightSky ? "night" : "sky").ToList();
            Assert.Equal(pictures, draws);
            cases++;
        }
        Assert.Equal(400, cases);
    }

    /// <summary>
    /// Which set's walls each slot of the buffer holds, the save words, the tile and BACK files, after every load of a list
    /// (<c>tpov_00f7:0ec5</c>, <c>tpov_0184:002f</c>, <c>tpov_00f7:0e4e</c>), and the picture block and item of every symbol
    /// (<c>tpov_0184:01f5</c>). With <see cref="The_view_draws_what_the_program_draws"/>: the slot and picture of every cell of the view.
    /// </summary>
    [DkkViewOracleFact]
    public void Wall_slots_and_symbol_pictures_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Fixture("view3d.json")!)).RootElement;
        var game = DkkData.Open();
        int loads = 0;
        foreach (var c in root.GetProperty("slots").EnumerateArray())
        {
            var art = PorViewArt.Load(game);
            foreach (var step in c.GetProperty("steps").EnumerateArray())
            {
                int slot = step.GetProperty("slot").GetInt32(), set = step.GetProperty("set").GetInt32();
                int? back = art.DkkBackSet;
                art.LoadWallSet(c.GetProperty("disk").GetInt32(), slot, set);
                Assert.Equal(step.GetProperty("words").EnumerateArray().Select(w => (int)w.GetInt16()),
                    art.DkkWallSlots.SelectMany(w => new[] { (int)(short)w.Set, (short)w.Slot }));
                int k = 0;
                foreach (var piece in step.GetProperty("pieces").EnumerateArray())
                {
                    int from = piece[0].GetInt32(), part = piece[1].GetInt32() - 1;
                    var want = from == 0 ? new byte[WallBuffer.SlotSize]
                        : game.ArtData($"WALLDEF{DkkPictures.WallFile(from)}", from)!.AsSpan(part * WallBuffer.SlotSize, WallBuffer.SlotSize).ToArray();
                    Assert.True(art.Walls.Data.Slice(k++ * WallBuffer.SlotSize, WallBuffer.SlotSize).SequenceEqual(want), $"set {set} in {slot}, piece {k}");
                }
                var log = step.GetProperty("log").EnumerateArray().Select(l => (l[1].GetString()!, l[2].GetInt32())).ToList();
                if (log.Count == 0)
                {
                    Assert.Equal(back, art.DkkBackSet); // a slot over 3
                    continue;
                }
                Assert.Equal(($"WALLDEF{DkkPictures.WallFile(set)}", set), log[0]);
                if (slot == 0) // the only tiles a wall symbol reaches
                {
                    var (file, block) = log[1];
                    var tiles = Assert.Single(game.Picture(file, block)!).Items;
                    var fresh = PorViewArt.Load(game);
                    fresh.LoadWallSet(1, 0, block);
                    Assert.Equal(256, tiles.Count);
                    Assert.Equal(($"8X8D{DkkPictures.WallFile(set)}", set), (file, block));
                    for (int n = 1; n < 256; n++)
                        Assert.True(art.Symbols.Tile(n).SequenceEqual(fresh.Symbols.Tile(n)), $"set {set}, symbol {n}");
                }
                var picture = Assert.Single(DkkPictures.Backdrop(0x80, 0, art.DkkBackSet));
                Assert.Equal((picture.File, picture.Block), log[2]);
                loads++;
            }
        }
        Assert.True(loads > 80, $"{loads} loads");

        var symbols = new SymbolSet(DkkPictures.SymbolBases, 256, DkkPictures.SymbolLimits);
        int symbol = 0;
        foreach (var t in root.GetProperty("tiles").EnumerateArray())
        {
            int block = symbols.BlockOf(symbol);
            Assert.Equal(t.ValueKind == JsonValueKind.Null ? null : (t[0].GetInt32(), t[1].GetInt32()),
                block < 0 ? ((int, int)?)null : (block, symbol - DkkPictures.SymbolBases[block]));
            symbol++;
        }
        Assert.Equal(321, symbol);
    }

    [Fact]
    public void A_symbol_up_to_255_is_block_0s_and_the_area_maps_follow()
    {
        var s = new SymbolSet(DkkPictures.SymbolBases, 256, DkkPictures.SymbolLimits);
        s.SetBlock(0, [.. Enumerable.Range(0, 256 * 64).Select(i => (byte)(i / 64))]);
        s.SetBlock(4, [.. Enumerable.Range(0, 45 * 64).Select(i => (byte)(i / 64))]);
        Assert.Equal(255, s.Tile(255)[0]);
        Assert.Equal(46, s.Tile(46)[0]);
        Assert.Equal(DkkPictures.AreaMapSquares - 256, s.Tile(DkkPictures.AreaMapSquares)[0]);
        Assert.Equal(44, s.Tile(300)[0]);
        Assert.True(s.Tile(0).IsEmpty);
        Assert.True(s.Tile(301).IsEmpty);
    }

    [DkkFact]
    public void Slot_0_takes_the_whole_set_and_an_emptied_slot_keeps_the_walls()
    {
        var art = PorViewArt.Load(DkkData.Open());
        Assert.Equal([(0, 1), (0xFFFF, 0xFFFF), (0xFFFF, 0xFFFF), (0xFFFF, 0xFFFF)], art.DkkWallSlots.Select(w => ((int)w.Set, (int)w.Slot)));
        art.LoadWallSet(1, 0, 7); // WALLDEF5 although the disk is 1
        art.LoadWallSet(1, 3, null);
        Assert.Equal((7, 0), art.DkkWallSlots[0]);
        Assert.Equal([7, 7, 7], art.Walls.SetIds.Select(i => i ?? -1));
        Assert.Equal(DkkData.Open().ArtData("WALLDEF5", 7)!, art.Walls.Data.ToArray());
        Assert.Equal(7, art.DkkBackSet);
        Assert.Empty(art.Diagnostics);
        art.LoadWallSet(1, 4, 1);
        Assert.Equal(7, art.DkkBackSet); // a slot over 3 does nothing
        art.LoadWallSet(1, 0, 9);
        Assert.Single(art.Diagnostics);
    }

    /// <summary>
    /// The drawn view, by hash, from the folder and from the module. The first two equal DOSBox-X's screen on all 7,744 pixels
    /// (s231, v1.10 played from the new game: 6,8 E under the open sky at 00:17, then 6,9 S in the temple).
    /// </summary>
    [DkkTheory]
    [InlineData(36, 1, 6, 8, 2, 0, false, "ee7fc8466c9591a8")]
    [InlineData(36, 1, 6, 9, 4, 0, false, "ed5b314e8a848495")]
    [InlineData(36, 1, 6, 8, 2, 20, false, "03b870c22473046b")]
    [InlineData(36, 1, 6, 8, 2, 0, true, "f8148fc40eb37cb2")]
    [InlineData(65, 7, 3, 7, 0, 0, false, "8e671c63137d117a")]
    public void The_view_is_the_same_from_the_folder_and_the_module(int map, int set, int x, int y, int facing, int hour, bool areaMap, string hash)
    {
        foreach (var content in new IGameContent[] { DkkData.Open(), GameModule.OpenContent(Module.Value.Dir) })
        {
            var g = Game(content, map, set, x, y, facing);
            g.Memory.StoreRaw((ushort)(GameClock.First(g.Memory)!.Value + GameClock.Hours), (ushort)hour);
            Assert.Equal(hash, Hash(g.RenderView(areaMap).Pixels));
        }
    }

    [DkkFact]
    public void The_overland_marker_stands_on_the_big_picture_70()
    {
        var g = Game(DkkData.Open(), 36, 1, 6, 8, 2);
        g.Memory.StoreRaw(CokOverland.CellX, 31);
        g.Memory.StoreRaw(CokOverland.CellY, 12);
        Assert.Equal((32, 13), CokOverland.MarkerCell(g.Memory, DkkPictures.OverlandPicture));
        Assert.Null(CokOverland.MarkerCell(g.Memory, CokOverland.MapPicture));
    }
}

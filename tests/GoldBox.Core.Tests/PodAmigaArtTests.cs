using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness Amiga v1.0's art (docs/re/pod-amiga-art.md): Curse's libraries with five-plane, 32-colour tiles
/// (PoD h0:4024e), the picture palette rule (PoD h0:1c5e8) and the import in DOS layout (<see cref="PodAmigaArtImport"/>).
/// </summary>
public sealed class PodAmigaArtTests
{
    private static (string Dir, PorImportReport Report) Module() =>
        TestImportCache.Import("pod-amiga-art-sound", PodData.Dir!, null,
            (game, outDir) =>
            {
                var r = PodImporter.Import(game, outDir);
                PodAmigaArtImport.Import(PodAmigaData.Dir!, outDir);
                PodAmigaSoundImport.Import(PodAmigaData.Dir!, outDir);
                return r;
            });

    private static byte[] Tile(int height, int rowBytes, int mode, params byte[] payload) =>
        [(byte)(height >> 8), (byte)height, 0, 0, 0, 0, (byte)rowBytes, (byte)mode, .. payload];

    [Fact]
    public void A_mode_with_high_nibble_E_has_five_planes_as_PoDs_drawer_h0_4024e()
    {
        // PoD h0:4024e: mode & 0xF0 == 0xE0 → 5 planes. Planar 8×1: plane 0 = 0x01 (pixel 7), plane 4 = 0x80 (pixel 0).
        var planar = CotabAmigaTile.Parse(Tile(1, 1, 0xE0, 0x01, 0, 0, 0, 0x80));
        Assert.True(planar.FivePlanes);
        Assert.Equal(5, planar.PlaneCount);
        Assert.Equal(new byte[] { 16, 0, 0, 0, 0, 0, 0, 1 }, planar.Decode());
        // Masked: the mask (1 = hole) first, then five planes.
        var masked = CotabAmigaTile.Parse(Tile(1, 1, 0xE1, 0x0F, 0xFF, 0, 0, 0, 0xFF));
        Assert.Equal(new byte[] { 17, 17, 17, 17, 255, 255, 255, 255 }, masked.Decode());
        // PackBits (h0:4011a): a row unpacks to the five plane rows in turn, whatever bit 7 says.
        var packed = CotabAmigaTile.Parse(Tile(1, 1, 0xE2, 0x04, 0xFF, 0, 0, 0, 0x80));
        Assert.Equal(new byte[] { 17, 1, 1, 1, 1, 1, 1, 1 }, packed.Decode());
        // Curse's / SotSB's modes keep four planes (mode 0x00 planar: 4 plane bytes).
        var curse = CotabAmigaTile.Parse(Tile(1, 1, 0x00, 0x80, 0, 0, 0x01));
        Assert.Equal(4, curse.PlaneCount);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0, 0, 8 }, curse.Decode());
    }

    [Fact]
    public void A_five_plane_palette_entry_holds_32_colours()
    {
        var pal = CotabAmigaTile.Parse(Tile(0, 0, 0xE8, [.. Enumerable.Repeat((byte)0xFF, 96)]));
        Assert.Equal(96, pal.PaletteRgb().Length);
        Assert.All(pal.PaletteRgb(), b => Assert.Equal(255, b));
        var curse = CotabAmigaTile.Parse(Tile(0, 0, 0x08, [.. Enumerable.Repeat((byte)0xFF, 96)]));
        Assert.Equal(48, curse.PaletteRgb().Length);
    }

    [Fact]
    public void A_picture_takes_pens_1_to_3_and_19_to_31_from_its_own_palette()
    {
        // PoD h0:1c5e8: d2 = 1, 2, 3, then 0x13 … 0x1F (the loop at h0:1c632).
        Assert.Equal([1, 2, 3, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31], PodAmigaArt.PicturePens);
    }

    [Fact]
    public void Best_takes_dos_for_every_category()
    {
        var best = PodAmigaArtImport.BestDefaults();
        Assert.Equal(["combatGround", "icon", "picture", "sprite", "wall"], best.Keys.Order(StringComparer.Ordinal));
        Assert.All(best.Values, v => Assert.Equal("dos", v));
    }

    [PodAmigaFact]
    public void Every_tile_of_the_nineteen_libraries_decodes()
    {
        var dir = PodAmigaData.Dir!;
        Assert.True(PodAmigaArt.IsPod(dir));
        Assert.False(CotabAmigaArt.IsSotsb(dir));
        var files = CotabAmigaArt.Files(dir);
        Assert.Equal(19, files.Count);
        var game = CotabAmigaArt.GamePalette(dir)!;
        Assert.Equal(96, game.Length);
        int tiles = 0, palettes = 0;
        foreach (var f in files)
            foreach (var it in CotabAmigaArt.Walk(Path.GetFileName(f), CotabAmigaLibrary.Read(File.ReadAllBytes(f)), game, "ALWAYS.TLB/0", PodAmigaArt.PicturePens))
            {
                Assert.True(it.Tile.FivePlanes, it.Path);
                if (it.Tile.Kind == CotabAmigaTileKind.Palette)
                {
                    Assert.Equal(96, it.Tile.PaletteRgb().Length);
                    palettes++;
                    continue;
                }
                var px = it.Tile.Decode();
                Assert.All(px, p => Assert.True(p < 32 || p == CotabAmigaTile.Transparent));
                tiles++;
            }
        Assert.Equal(2599, tiles);
        Assert.Equal(142, palettes);
    }

    [PodAmigaFact]
    public void The_game_palette_holds_the_combat_colours_in_pens_19_to_31()
    {
        // Icons and combat grounds use pens 19–31 and show in the game palette (ALWAYS.TLB 0): the DUNGCOM / WILDCOM
        // palette entries equal it there (they differ only in pens 6 and 16).
        var dir = PodAmigaData.Dir!;
        var game = CotabAmigaArt.GamePalette(dir)!;
        foreach (var name in new[] { "DUNGCOM.TLB", "WILDCOM.TLB" })
        {
            var f = CotabAmigaArt.Files(dir).Single(p => Path.GetFileName(p).Equals(name, StringComparison.OrdinalIgnoreCase));
            var own = CotabAmigaArt.Walk(name, CotabAmigaLibrary.Read(File.ReadAllBytes(f)), game, "game")
                .Where(i => i.Tile.Kind == CotabAmigaTileKind.Palette).Select(i => i.Tile.PaletteRgb()).ToList();
            Assert.NotEmpty(own);
            foreach (var p in own)
                for (int k = 0; k < 32; k++)
                    if (k is not 6 and not 16)
                        Assert.True(p.AsSpan(3 * k, 3).SequenceEqual(game.AsSpan(3 * k, 3)), $"{name} pen {k}");
        }
    }

    [PodAmigaFact(dos: true)]
    public void The_import_writes_pod_sound_json_and_it_reads_back()
    {
        var (dir, _) = Module();
        var path = Path.Combine(dir, SotsbAmigaSoundDocument.PodRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var doc = ModuleJson.Read<SotsbAmigaSoundDocument>(path);
        Assert.Equal(SotsbAmigaSoundDocument.DriverPod10, doc.Driver);
        var (samples, music) = doc.ToImages();
        var (wantSamples, wantMusic) = PodAmigaSoundImport.Read(PodAmigaData.Dir!);
        Assert.Equal(wantMusic.Tracks.Length, music.Tracks.Length);
        Assert.All(wantMusic.Tracks.Zip(music.Tracks), p => Assert.Equal(p.First, p.Second));
        Assert.Equal(wantMusic.ExpTable, music.ExpTable);
        Assert.Equal(wantSamples.Samples.Count, samples.Samples.Count);
    }

    [PodAmigaFact(dos: true)]
    public void The_import_writes_551_documents_in_dos_layout_and_round_trips()
    {
        var (dir, _) = Module();
        var module = GameModule.OpenContent(dir);
        var check = PodAmigaArtImport.Check(PodAmigaData.Dir!, module);
        Assert.Empty(check.Mismatches);
        Assert.Equal(551, check.Checked["AMIGA ART"]);
        var (_, skipped, _) = PodAmigaArtImport.Build(PodAmigaData.Dir!, dir);
        // Left to DOS: the PIC ids whose Amiga frame count differs (43: 3 v 6, 44: 6 v 8, 47: 3 v 4, 137: 5 v 8).
        Assert.Equal(["PIC.TLB 43", "PIC.TLB 44", "PIC.TLB 47", "PIC.TLB 137"], skipped.Select(s => s[..s.IndexOf(':')]));
        // A sprite: DOS's three 88×88 frames, the tile at minus its offsets, the rest see-through.
        var spritePath = Path.Combine(dir, "art", "amiga", "sprit", "1", "5.json");
        var sprite = ModuleJson.Read<ArtDocument>(spritePath);
        Assert.Equal("dos", sprite.Layout);
        Assert.Equal(PodAmigaArtImport.Format, sprite.Format);
        Assert.Equal(3, sprite.Frames!.Count);
        var (w, h, px) = IndexedPng.Decode(File.ReadAllBytes(Path.Combine(dir, "art", "amiga", "sprit", "1", "5", "2.png")));
        Assert.Equal((88, 88), (w, h));
        Assert.Contains(px, p => p == PodAmigaArtImport.Hole);
        Assert.Contains(px, p => p < 32);
    }

    [Fact]
    public void Member_pens_follow_the_amiga_programs_ega_table_both_ways()
    {
        // The table at file offset 0x4FD16 of "Pools of Darkness": EGA colour c → pen EgaPens[c]; 8 is the see-through.
        for (int c = 0; c < 16; c++)
            if (c != 8)
                Assert.Equal((byte)c, PodAmigaArtBlocks.Ega(PodAmigaArtBlocks.EgaPens[c]));
        Assert.Null(PodAmigaArtBlocks.Ega(4)); // pen 4 is EGA 8's: never the see-through colour
        Assert.Null(PodAmigaArtBlocks.Ega(16));
        // after the recolour: EGA colours → the range's pens, the see-through 8 and range colours kept
        Assert.Equal(new byte[] { 96 + 17, 8, 96 + 15, 120 }, PodAmigaArtBlocks.MemberPens([1, 8, 15, 120], 96));
        // a member icon's pens go to EGA colours, a hole to 8, a pen outside the table into the range
        Assert.Equal(new byte[] { 1, 8, 96 + 16, 0 }, PodAmigaArtBlocks.Pixels("CBODY", [17, PodAmigaArtImport.Hole, 16, 0], 96));
        // a wall tile's hole is 13, a ground's (drawn whole) pen 0
        Assert.Equal(new byte[] { 13, 32 + 5 }, PodAmigaArtBlocks.Pixels("8x8d", [PodAmigaArtImport.Hole, 5], 32));
        Assert.Equal(new byte[] { 32, 32 + 31 }, PodAmigaArtBlocks.Pixels("dungcom", [PodAmigaArtImport.Hole, 31], 32));
    }

    [PodAmigaFact(dos: true)]
    public void Pens_6_and_16_are_the_libraries_grey_and_a_grounds_own()
    {
        var (dir, _) = Module();
        byte[] Pal(string rel) => IndexedPng.Palette(File.ReadAllBytes(Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar))))!;
        var game = CotabAmigaArt.GamePalette(PodAmigaData.Dir!)!;
        var wall = Pal("art/amiga/8x8d/1/1.png");
        Assert.Equal(PodAmigaArtImport.Pen6, wall[18..21]);
        Assert.Equal(game[48..51], wall[48..51]); // pen 16: ALWAYS.TLB 0's outside the grounds
        // DUNGCOM 2's own pen 16 (665533), not the game palette's (775555)
        Assert.Equal(new byte[] { 0x66, 0x55, 0x33 }, Pal("art/amiga/dungcom/0/2.png")[48..51]);
    }

    [PodAmigaFact(dos: true)]
    public void The_client_blocks_are_dos_blocks_with_the_amiga_pixels_in_the_dos_range()
    {
        var (dir, _) = Module();
        var module = GameModule.OpenContent(dir);
        var choice = GoldBox.Data.Por.PorArtChoice.Amiga;
        var art = new PodAmigaArtBlocks(module, () => choice);
        // a wall set: 8X8D1 1, the DOS still's size, items and range (32..143), pen p → 32 + p, hole → 13
        var dos = GoldBox.Data.Pod.PodStill.TryDecode(module.ArtData("8X8D1", 1)!)!;
        var wall = GoldBox.Data.Pod.PodStill.TryDecode(art.Block("8X8D1", 1)!)!;
        Assert.True(art.IsAmiga("8x8d1", 1));
        Assert.Equal((dos.Width, dos.Height, dos.Items.Count, dos.Colours.First, dos.Colours.Count),
            (wall.Width, wall.Height, wall.Items.Count, wall.Colours.First, wall.Colours.Count));
        var (_, _, pens) = IndexedPng.Decode(File.ReadAllBytes(Path.Combine(dir, "art", "amiga", "8x8d", "1", "1.png")));
        var flat = wall.Items.SelectMany(x => x).ToArray();
        Assert.All(pens.Zip(flat), p => Assert.Equal(p.First == PodAmigaArtImport.Hole ? 13 : 32 + p.First, p.Second));
        var pal = IndexedPng.Palette(File.ReadAllBytes(Path.Combine(dir, "art", "amiga", "8x8d", "1", "1.png")))!;
        Assert.Equal(pal[..96].Select(v => (byte)(v >> 2)), wall.Colours.Rgb6[..96]);
        Assert.Equal(dos.Colours.Rgb6[96..], wall.Colours.Rgb6[96..]);
        // an encounter picture: DOS's frames, delays and base frame, every frame in 32..63
        var pic = GoldBox.Data.Pod.PodAnimation.TryDecode(art.Block("PIC1", 26)!)!;
        var dosPic = GoldBox.Data.Pod.PodAnimation.TryDecode(module.ArtData("PIC1", 26)!)!;
        Assert.Equal(dosPic.Frames.Select(f => f.Delay), pic.Frames.Select(f => f.Delay));
        Assert.Equal(dosPic.BaseFrame, pic.BaseFrame);
        for (int i = 0; i < pic.Frames.Count; i++)
            Assert.All(pic.Compose(i), v => Assert.InRange(v, 32, 63));
        // member icons: EGA colours (recoloured later) and the see-through 8
        var body = GoldBox.Data.Pod.PodStill.TryDecode(art.Block("CBODY", 0)!)!;
        Assert.All(body.Items[0], v => Assert.True(v < 16));
        // left to DOS: the 16-colour area map tiles, the sprites, a PIC the import skipped
        Assert.Equal(module.ArtData("8X8D0", 202), art.Block("8X8D0", 202));
        Assert.False(art.IsAmiga("SPRIT1", 5));
        Assert.False(art.IsAmiga("PIC1", 43));
        // Original DOS and Best (DOS for PoD: the manifest names no Amiga default) give the DOS blocks
        foreach (var c in new[] { GoldBox.Data.Por.PorArtChoice.Dos, GoldBox.Data.Por.PorArtChoice.Best })
        {
            var other = new PodAmigaArtBlocks(module, () => c);
            Assert.Equal(module.ArtData("8X8D1", 1), other.Block("8X8D1", 1));
            Assert.False(other.IsAmiga("CPIC1", 1));
            Assert.False(module.AmigaChosen("cpic", c));
        }
        Assert.True(module.AmigaChosen("cpic", GoldBox.Data.Por.PorArtChoice.Amiga));
    }
}

using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// Secret of the Silver Blades Amiga v1.0's art (docs/re/sotsb-amiga-art.md): Curse's GLIB / TILE formats with the
/// LZ77 compression 5, read by <see cref="CotabAmigaLibrary"/>, and imported by <see cref="CotabAmigaArtImport"/> with
/// SotSB's profile (<c>goldbox-import sotsb … --amiga</c>).
/// </summary>
public class SotsbAmigaArtTests
{
    private static (string Dir, PorImportReport Report) Module() =>
        TestImportCache.Import("sotsb-amiga-art", SotsbData.Dir!, null,
            (game, outDir) => SotsbImporter.Import(game, outDir, SotsbAmigaData.Dir));

    [Fact]
    public void The_LZ77_tokens_decode_as_the_programs_h0_454f2()
    {
        // 1100 0000: 4 literals; 0x03 0x00: copy 3 from distance 4; 0x03 0x08: 1 literal, then 3 from distance 4;
        // 1101 0010: 2 literals; 1000 0001, 0x00 0x00: copy 3 from distance 2; 111x: end.
        byte[] src = [0xC0, 1, 2, 3, 4, 0x03, 0x00, 0x03, 0x08, 9, 0xD2, 7, 8, 0x81, 0x00, 0x00, 0xE0];
        var dst = new byte[17];
        CotabAmigaLibrary.Lz.Unpack(src, dst);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 1, 2, 3, 9, 1, 2, 3, 7, 8, 7, 8, 7, 0 }, dst);
        // The output is made in 0x2000-byte chunks, each its own token run ending in 111x.
        var big = new byte[0x2004];
        var two = new List<byte>();
        for (int i = 0; i < 0x2000 / 64; i++)
            two.AddRange([0xCF, .. Enumerable.Repeat((byte)5, 64)]);
        two.AddRange([0xE0, 0xC0, 6, 6, 6, 6, 0xE0]);
        CotabAmigaLibrary.Lz.Unpack([.. two], big);
        Assert.All(big.Take(0x2000), b => Assert.Equal(5, b));
        Assert.Equal(new byte[] { 6, 6, 6, 6 }, big[0x2000..]);
        Assert.Throws<DaxFormatException>(() => CotabAmigaLibrary.Lz.Unpack([0xC0, 1], new byte[4]));
    }

    [SotsbAmigaFact]
    public void Every_library_decodes_and_the_compressed_ones_use_compression_5()
    {
        var dir = SotsbAmigaData.Dir!;
        int tiles = 0;
        var compressed = new List<string>();
        foreach (var f in CotabAmigaArt.Files(dir))
        {
            var lib = CotabAmigaLibrary.Read(File.ReadAllBytes(f));
            if (lib.Compression != 0)
                compressed.Add(Path.GetFileName(f));
            Assert.Contains(lib.Compression, new[] { 0, 5 });
            foreach (var it in CotabAmigaArt.Walk(Path.GetFileName(f), lib, CotabAmigaArt.GamePalette(dir)!, "game", CotabAmigaArt.SotsbPicturePens))
            {
                if (it.Tile.Kind != CotabAmigaTileKind.Palette)
                    Assert.Equal(it.Tile.Width * it.Tile.Height, it.Tile.Decode().Length);
                tiles++;
            }
        }
        Assert.Equal(13, CotabAmigaArt.Files(dir).Count);
        Assert.Equal(2072, tiles);
        Assert.Equal(["ALWAYS.TLB", "TITLE.TLB"], compressed.Order(StringComparer.Ordinal));
        Assert.True(CotabAmigaArt.IsSotsb(dir));
        Assert.Same(CotabAmigaArtImport.Sotsb, CotabAmigaArtImport.For(dir));
    }

    [SotsbAmigaFact]
    public void The_game_palette_has_Curses_EGA_order()
    {
        var rgb = CotabAmigaArt.GamePalette(SotsbAmigaData.Dir!)!;
        Assert.Equal([0, 15, 4, 12, 14, 10, 9, 1, 8, 7, 13, 6, 2, 3, 5, 11], CotabAmigaArtImport.EgaOrder(rgb));
    }

    [Fact]
    public void The_sprite_draw_column_is_8_at_every_distance()
    {
        // h0:2fb06 draws tile distance - 1 at text column 8, row 3 (Curse's h0:2cdc0: 7, 7, 8).
        Assert.Equal([8, 8, 8], new[] { 1, 2, 3 }.Select(CotabAmigaArtImport.Sotsb.SpriteColumn));
        Assert.Equal([7, 7, 8], new[] { 1, 2, 3 }.Select(CotabAmigaArtImport.Cotab.SpriteColumn));
        // The row term (FS-UAE s160, Curse's the same s161): frame row = tile row − row offset − 8 Y.
        Assert.Equal((0, 36), CotabAmigaArtImport.SpriteOffset(8, 24, -44, 2, 1, column: true));
    }

    [SotsbAmigaFact(dos: true)]
    public void The_import_writes_the_Amiga_pictures_in_DOS_shape_and_the_round_trip_holds()
    {
        var (dir, report) = Module();
        Assert.Contains(report.Notes, n => n.StartsWith("Amiga art: 415 pictures under art/amiga; 11 left to DOS", StringComparison.Ordinal));
        Assert.Contains(report.Notes, n => n.Contains("PIC.TLB 59: its shape (4 × 88×88) is not DOS pic 59's", StringComparison.Ordinal));
        var module = GameModule.Open(dir);
        var check = CotabAmigaArtImport.Check(SotsbAmigaData.Dir!, module);
        Assert.Empty(check.Mismatches);
        Assert.Equal(415, check.Checked["AMIGA ART"]);

        var art = module.Modules.Main.Manifest.Art!;
        Assert.Equal(["dos", "amiga"], art.Variants);
        Assert.Equal(["combatGround", "icon", "picture", "sprite", "title", "wall"], art.Defaults.Keys.Order(StringComparer.Ordinal));
        Assert.All(art.Defaults.Values, v => Assert.Equal("amiga", v)); // sprites too (section 4, FS-UAE s160)
        Assert.Contains(report.Inputs, i => i.File == "amiga/DISK2/PIC.TLB");
        // No fight palette on SotSB's Amiga: no palettes document.
        Assert.False(File.Exists(Path.Combine(dir, CotabAmigaPalettesDocument.RelativePath)));
        Assert.Null(module.CotabAmigaPalettes());

        int Count(string c) => Directory.EnumerateFiles(Path.Combine(dir, "art", "amiga", c), "*.json", SearchOption.AllDirectories).Count();
        Assert.Equal(20, Count("8x8d"));
        Assert.Equal(28, Count("pic"));
        Assert.Equal(8, Count("bigpic"));
        Assert.Equal(106, Count("cpic"));
        Assert.Equal(3, Count("sky"));
        Assert.Equal(34, Count("sprit"));
        // Placed as the Amiga draws them, 2 pixels fall outside DOS's frames (SPRIT 38).
        Assert.Single(report.Notes, n => n.Contains("amiga sprite clipped", StringComparison.Ordinal));
        Assert.Equal(5, Count("title"));
    }

    /// <summary>
    /// The title pictures (TITLE.TLB, s170): each page of the Amiga title h0:21be4 composed from the module's blocks the
    /// Client's way (block 3 at cell (2, 5), block 4 at (5, 5) over block 2) equals the FS-UAE frame of that page colour
    /// for colour (tests/fixtures-private/sotsb/amiga-v1.0/title); page 5 inside the tile's rectangle only (around it
    /// the Amiga keeps its credits page's stone frame, which is not imported).
    /// </summary>
    [SotsbAmigaFact(dos: true)]
    public void The_title_pages_equal_the_FS_UAE_frames()
    {
        var module = GameModule.Open(Module().Dir);
        AmigaTitleFrames.AssertPages(module, "sotsb/amiga-v1.0/title", (2, 5), (5, 5), page5: (32, 14, 256, 161));
    }

    [SotsbAmigaFact(dos: true)]
    public void The_cache_key_covers_the_Amiga_art_libraries()
    {
        var plain = PorModuleCache.SotsbSourceKey(SotsbData.Dir!);
        var amiga = PorModuleCache.SotsbSourceKey(SotsbData.Dir!, SotsbAmigaData.Dir);
        Assert.NotEqual(plain, amiga);
        Assert.Equal(amiga, PorModuleCache.SotsbSourceKey(SotsbData.Dir!, SotsbAmigaData.Dir));
        Assert.Contains(CotabAmigaArtImport.InputFiles(SotsbAmigaData.Dir!), p => Path.GetFileName(p) == "ALWAYS.TLB");
        Assert.Contains(CotabAmigaArtImport.InputFiles(SotsbAmigaData.Dir!), p => Path.GetFileName(p) == "TITLE.TLB"); // s170
    }

    [SotsbAmigaFact(dos: true)]
    public void A_picture_carries_the_game_palette_with_its_own_five_pens()
    {
        var (dir, _) = Module();
        var game = CotabAmigaArt.GamePalette(SotsbAmigaData.Dir!)!;
        var order = CotabAmigaArtImport.EgaOrder(game);
        var lib = CotabAmigaLibrary.Read(File.ReadAllBytes(CotabAmigaArt.Files(SotsbAmigaData.Dir!).Single(p => Path.GetFileName(p).Equals("PIC.TLB", StringComparison.OrdinalIgnoreCase))));
        var own = CotabAmigaTile.Parse(lib.ById(72)!.Library!.Items.First().Data).PaletteRgb();
        var doc = ModuleJson.Read<ArtDocument>(Path.Combine(dir, "art", "amiga", "pic", "0", "72.json"));
        var png = Path.Combine(dir, PorArtCodec.FramePath("art/amiga/pic/0/72", doc.Animation, 0));
        var pal = IndexedPng.Palette(File.ReadAllBytes(png))!;
        for (int i = 0; i < 16; i++)
        {
            var want = (CotabAmigaArt.SotsbPicturePens.Contains(i) ? own : game).AsSpan(3 * i, 3).ToArray();
            Assert.Equal(want, pal.AsSpan(3 * order[i], 3).ToArray());
        }
    }

    [SotsbAmigaFact(dos: true)]
    public void The_cropped_sky_tiles_sit_at_their_offsets_in_DOSs_frames()
    {
        var (dir, _) = Module();
        var p = Path.Combine(dir, "art", "amiga", "sky", "0", "251.json");
        var doc = ModuleJson.Read<ArtDocument>(p);
        var f = PorArtCodec.ReadFrames(doc, p)!.Single();
        Assert.Equal((24, 24), (f.Width, f.Height));
        // The 24×15 tile has row offset -5: rows 0-4 and 20-23 are DOS's see-through 13.
        Assert.All(f.Items[0].Take(5 * 24).Concat(f.Items[0].Skip(20 * 24)), b => Assert.Equal(13, b));
        Assert.Contains(f.Items[0].Skip(5 * 24).Take(15 * 24), b => b != 13);
    }

    [SotsbAmigaFact(dos: true)]
    public void The_import_carries_secret_fons_own_glyphs()
    {
        // SECRET.FON (DISK1, 768 bytes: 0x20-0x7F) has its own glyphs where CURSE.FON has DOS's (sotsb-amiga-art.md
        // section 1, s173): the module keeps its bytes for the Client's Amiga text.
        var (dir, report) = Module();
        var module = GameModule.Open(dir);
        var fon = File.ReadAllBytes(CotabAmigaArtImport.SotsbFont(SotsbAmigaData.Dir!)!.Value.Path);
        Assert.Equal("SECRET.FON", Path.GetFileName(CotabAmigaArtImport.SotsbFont(SotsbAmigaData.Dir!)!.Value.Path).ToUpperInvariant());
        Assert.Equal(fon, module.SotsbAmigaFont());
        Assert.Contains(report.Inputs, i => i.File == "amiga/DISK1/SECRET.FON");
    }
}

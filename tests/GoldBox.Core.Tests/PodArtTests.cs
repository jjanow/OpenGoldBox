using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness VGA art (docs/re/pod-art.md): the frame packing, the still / animation / font codecs, and with
/// <c>GOLDBOX_POD_DIR</c> every block of every art file decoded and encoded back, and the module import round trip.
/// </summary>
public class PodArtTests
{
    [Fact]
    public void Frame_packing_repeats_257_minus_c()
    {
        Assert.Equal(new byte[127], PodRle.Decode([0x82, 0x00], 127));
        Assert.Equal(new byte[] { 5, 5 }, PodRle.Decode([0xFF, 0x05], 2));
        Assert.Equal(new byte[] { 1, 2, 3 }, PodRle.Decode([0x02, 1, 2, 3], 3));
        Assert.Null(PodRle.Decode([0x82, 0x00], 126));
    }

    [Fact]
    public void Frame_packing_splits_off_a_last_literal_byte()
    {
        Assert.Equal(new byte[] { 0x01, 7, 8, 0x00, 9 }, PodRle.Encode([7, 8, 9]));
        Assert.Equal(new byte[] { 0x00, 7, 0xFF, 4 }, PodRle.Encode([7, 4, 4]));
        var px = new byte[300];
        for (int i = 0; i < px.Length; i++)
            px[i] = (byte)(i % 3 == 0 ? 1 : i);
        Assert.Equal(px, PodRle.Decode(PodRle.Encode(px), px.Length));
        Assert.Equal(new byte[] { 0x82, 0, 0x82, 0, 0xFE, 0 }, PodRle.Encode(new byte[257]));
    }

    [Fact]
    public void Still_block_round_trips_and_wall_tiles_carry_a_32_byte_tail()
    {
        var c = new PodColours(32, 112, new byte[336], new byte[56], new byte[32]);
        var s = new PodStill(8, 8, 0, 0, c, [new byte[64], Enumerable.Range(0, 64).Select(i => (byte)i).ToArray()]);
        var b = s.Encode();
        Assert.Equal(10 + 336 + 56 + 32 + 128, b.Length);
        var back = PodStill.TryDecode(b)!;
        Assert.Equal(b, back.Encode());
        Assert.Equal(4, PodStill.TailLength(144, 112));
    }

    [Fact]
    public void Font_bit_7_is_the_left_pixel()
    {
        var g = PodFont.Decode([0x80, 0, 0, 0, 0, 0, 0, 0x01])!;
        Assert.Equal(1, g[0][0]);
        Assert.Equal(1, g[0][63]);
        Assert.Equal(2, g[0].Sum(p => p));
    }

    [Fact]
    public void Ega_fallback_is_a_nibble_per_colour()
    {
        var c = new PodColours(0, 4, new byte[12], [0x01, 0xEF], new byte[4]);
        Assert.Equal(new byte[] { 0, 1, 14, 15 }, c.EgaFallback());
        Assert.Equal(c.Remap, PodColours.RemapOf([0, 1, 14, 15]));
    }

    /// <summary>Per file: block count, and how many are stills / animations / the font / raw.</summary>
    private static readonly (string Name, int Blocks, int Stills, int Animations)[] Files =
    [
        ("8X8D0", 2, 1, 0), ("8X8D1", 6, 6, 0), ("BACK1", 6, 6, 0), ("BIGPIC1", 7, 7, 0), ("BORDERS", 4, 4, 0),
        ("CBODY", 128, 128, 0), ("CHEAD", 28, 28, 0), ("COMSPR", 44, 44, 0), ("CPIC1", 244, 244, 0), ("CURSOR", 1, 1, 0),
        ("DUNGCOM", 6, 6, 0), ("PIC1", 49, 0, 49), ("SKYGRND", 4, 4, 0), ("SPRIT1", 29, 0, 29), ("TITLE", 3, 3, 0),
        ("WALLDEF1", 6, 0, 0), ("WILDCOM", 3, 3, 0),
    ];

    [PodFact]
    public void Every_art_block_decodes_and_encodes_back_to_its_bytes()
    {
        Assert.Equal(570, Files.Sum(f => f.Blocks));
        foreach (var (name, blocks, stills, animations) in Files)
        {
            var dax = PodArtFiles.Open(PodData.Dir!, name)!;
            Assert.Equal(blocks, dax.Entries.Count);
            int s = 0, a = 0;
            foreach (var e in dax.Entries)
            {
                var b = dax.Decode(e);
                if (PodArtFiles.IsData(name))
                    Assert.Equal(2340, b.Length);
                else if (PodArtFiles.IsFont(name, e.Id))
                {
                    var g = PodFont.Decode(b)!;
                    Assert.Equal(177, g.Count);
                    Assert.Equal(b, PodFont.Encode(g));
                }
                else if (PodArtFiles.IsAnimation(name))
                {
                    var p = PodAnimation.TryDecode(b);
                    Assert.True(p is not null, $"{name} {e.Id}");
                    Assert.Equal((88, 88, 32, 224), (p!.Width, p.Height, p.Colours.First, p.Colours.Count));
                    Assert.Equal(b, p.Encode());
                    a++;
                }
                else
                {
                    var p = PodStill.TryDecode(b);
                    Assert.True(p is not null, $"{name} {e.Id}");
                    Assert.Equal(b, p!.Encode());
                    Assert.True(p.Colours.Rgb6.All(v => v <= 63));
                    s++;
                }
            }
            Assert.Equal((name, stills, animations), (name, s, a));
        }
    }

    [PodFact]
    public void Palette_ranges_per_family()
    {
        (int, int) Range(string name) =>
            PodStill.TryDecode(PodArtFiles.Open(PodData.Dir!, name)!.Decode(PodArtFiles.Open(PodData.Dir!, name)!.Entries[0]))!
                is { Colours: var c } ? (c.First, c.First + c.Count - 1) : default;
        Assert.Equal((144, 255), Range("CPIC1"));
        Assert.Equal((96, 143), Range("CBODY"));
        Assert.Equal((64, 95), Range("COMSPR"));
        Assert.Equal((144, 175), Range("BACK1"));
        Assert.Equal((32, 143), Range("8X8D1"));
        Assert.Equal((0, 255), Range("TITLE"));
        Assert.Equal((32, 255), Range("BIGPIC1"));
    }

    [PodFact]
    public void Import_writes_every_block_and_the_module_rebuilds_each()
    {
        var dir = TestTemp.Create("test-");
        var r = PodArtImport.Import(PodData.Dir!, dir);
        Assert.Empty(r.Notes);
        Assert.Equal((485, 78, 1, 6), (r.Stills, r.Animations, r.Fonts, r.Raw));
        Assert.Equal(17, r.Files.Count);

        int checkedBlocks = 0;
        foreach (var (name, _, _, _) in Files)
        {
            var dax = PodArtFiles.Open(PodData.Dir!, name)!;
            foreach (var e in dax.Entries)
            {
                var (container, bank) = ArtDocument.SplitName(name);
                var json = Path.Combine(dir, ArtDocument.PathOf("dos", container, bank, e.Id) + ".json");
                var doc = (ArtDocument)System.Text.Json.JsonSerializer.Deserialize(File.ReadAllText(json), typeof(ArtDocument),
                    ModuleSchemas.Strict)!;
                Assert.Equal(name + ".DAX", doc.Source!.Container);
                Assert.Equal(dax.Decode(e), PodArtImport.Block(doc, json));
                checkedBlocks++;
            }
        }
        Assert.Equal(570, checkedBlocks);

        var pic = ModuleJson.Read<ArtDocument>(Path.Combine(dir, "art/dos/pic/1/2.json"));
        Assert.Equal([32, 255], pic.PaletteRange!);
        Assert.Equal(224, pic.EgaFallback!.Length);
        Assert.Equal("xor", pic.Delta);
        Assert.True(File.Exists(Path.Combine(dir, "art/dos/pic/1/2/0.png")));
        var png = File.ReadAllBytes(Path.Combine(dir, "art/dos/cpic/1/1.png"));
        var pal = IndexedPng.Palette(png)!;
        Assert.Equal(768, pal.Length);
        Assert.Equal(IndexedPng.EgaPalette, pal[..48]);
        // Straight from the block's bytes (header 10, 112 colours from 144, remap 56, tail 4, then the pixels).
        var raw = PodArtFiles.Open(PodData.Dir!, "CPIC1")!.Block(1)!;
        for (int i = 0; i < 3 * 112; i++)
            Assert.Equal(raw[10 + i] << 2 | raw[10 + i] >> 4, pal[144 * 3 + i]);
        var (w, h, px) = IndexedPng.Decode(png);
        Assert.Equal((48, 24), (w, h));
        Assert.Equal(raw.AsSpan(10 + 336 + 56 + 4).ToArray(), px);
        // The shared art reader rebuilds PoD documents through PodArtImport and gives no EGA frames for them.
        var cpic = ModuleJson.Read<ArtDocument>(Path.Combine(dir, "art/dos/cpic/1/1.json"));
        Assert.Equal(raw, GoldBox.Data.Module.Por.PorArtCodec.Block(cpic, Path.Combine(dir, "art/dos/cpic/1/1.json")));
        Assert.Null(GoldBox.Data.Module.Por.PorArtCodec.ReadFrames(cpic, Path.Combine(dir, "art/dos/cpic/1/1.json")));
    }

    [PodFact]
    public void The_folder_holds_927_dax_blocks_in_25_files()
    {
        var files = Directory.EnumerateFiles(PodData.Dir!).Where(f => f.EndsWith(".DAX", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(25, files.Count);
        Assert.Equal(927, files.Sum(f => GoldBox.Data.Dax.DaxFile.Open(f).Entries.Count));
    }
}

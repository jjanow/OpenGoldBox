using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;

namespace GoldBox.Core.Tests;

/// <summary>Curse of the Azure Bonds Amiga v1.0's art libraries (docs/re/cotab-amiga-art.md): container and pictures.</summary>
public class CotabAmigaArtTests
{
    /// <summary>Amiga game palette (ALWAYS.TLB entry 0) index → the EGA colour it shows (§5).</summary>
    private static readonly int[] AmigaToEga = [0, 15, 4, 12, 14, 10, 9, 1, 8, 7, 13, 6, 2, 3, 5, 11];

    private static byte[] Tile(int height, int rowBytes, int mode, params byte[] payload) =>
        [0, (byte)height, 0, 0, 0, 0, (byte)rowBytes, (byte)mode, .. payload];

    [Fact]
    public void A_sparse_tile_skips_copies_repeats_and_masks_per_byte_column()
    {
        // One row of 3 bytes: skip 1, mask 1 (0xF0), then end. Then a row: repeat 2, copy 1, end.
        byte[] ctl = [0x01, 0x41, 0xF0, 0x00, 0x82, 0xC1, 0x00, 0x00]; // padded to even
        int planeLen = 4; // masked byte, repeat byte, copied byte, pad
        var planes = new List<byte>();
        for (int k = 0; k < 4; k++)
            planes.AddRange(k == 0 ? [0xFF, 0xAA, 0x0F, 0] : k == 1 ? [0x00, 0xFF, 0xF0, 0] : [0, 0, 0, 0]);
        byte[] payload = [0, (byte)ctl.Length, 0, (byte)planeLen, .. ctl, .. planes];
        var t = CotabAmigaTile.Parse(Tile(2, 3, 3, payload));
        Assert.Equal(CotabAmigaTileKind.Sparse, t.Kind);
        var px = t.Decode();
        const byte T = CotabAmigaTile.Transparent;
        // Row 0: bytes 0 and 2 clear, byte 1 only its left nibble drawn (colour 1 from plane 0).
        Assert.Equal(Enumerable.Repeat(T, 8), px[..8]);
        Assert.Equal([1, 1, 1, 1, T, T, T, T], px[8..16]);
        Assert.Equal(Enumerable.Repeat(T, 8), px[16..24]);
        // Row 1: 0xAA (plane 0) | 0xFF (plane 1) twice, then 0x0F | 0xF0.
        Assert.Equal([3, 2, 3, 2, 3, 2, 3, 2], px[24..32]);
        Assert.Equal([2, 2, 2, 2, 1, 1, 1, 1], px[40..48]);
    }

    [Fact]
    public void PackBits_rows_are_chunky_nibbles_or_with_bit_7_plane_rows()
    {
        // Two 8-px rows, row bytes 1: chunky rows of 4 bytes. Row 0: a run of 0x12 (0x80 would be 129).
        byte[] chunky = [0xFD, 0x12, 0x03, 0x00, 0x00, 0xF0, 0x0F];
        var px = CotabAmigaTile.Parse(Tile(2, 1, 2, chunky)).Decode();
        Assert.Equal([1, 2, 1, 2, 1, 2, 1, 2], px[..8]);
        Assert.Equal([0, 0, 0, 0, 15, 0, 0, 15], px[8..]);
        // Bit 7: a row is plane 0..3 rows in turn.
        byte[] planar = [0x03, 0xFF, 0x0F, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, 0x80];
        px = CotabAmigaTile.Parse(Tile(2, 1, 0x82, planar)).Decode();
        Assert.Equal([1, 1, 1, 1, 3, 3, 3, 3], px[..8]);
        Assert.Equal([8, 0, 0, 0, 0, 0, 0, 0], px[8..]);
        // The 0x80 control repeats 129 times.
        var row = new byte[200];
        Assert.Equal(2, CotabAmigaTile.UnpackBits([0x80, 7], 0, row, 4));
        Assert.Equal(129, row.Count(b => b == 7));
    }

    [Fact]
    public void A_masked_tile_reads_its_stored_mask_as_holes()
    {
        byte[] payload = [0x0F, 0xFF, 0x00, 0x00, 0x00]; // mask (1 = hole), then planes 0..3
        var px = CotabAmigaTile.Parse(Tile(1, 1, 1, payload)).Decode();
        Assert.Equal([1, 1, 1, 1, .. Enumerable.Repeat(CotabAmigaTile.Transparent, 4)], px);
    }

    [Fact]
    public void An_unpacked_library_reads_its_index_and_entries()
    {
        // Two entries: the index (one pair: id 0x78 -> entry 1) and an 8-byte palette tile without colours.
        byte[] index = [0, 1, 0, 0x78, 0, 1];
        byte[] tile = [0, 0, 0, 0, 0, 0, 0, 8];
        int first = 16 + 4 * 3;
        var lib = new List<byte>("GLIB"u8.ToArray());
        int size = first + index.Length + tile.Length;
        lib.AddRange([0, 0, 0, (byte)size, 0, 2, 0, 1, .. "TILE"u8.ToArray()]);
        foreach (int o in new[] { first, first + index.Length, size })
            lib.AddRange([0, 0, 0, (byte)o]);
        lib.AddRange(index);
        lib.AddRange(tile);
        var l = CotabAmigaLibrary.Read(lib.ToArray());
        Assert.Equal("TILE", l.Type);
        Assert.True(l.HasIndex);
        Assert.Equal([(0x78, 1)], l.Index);
        Assert.Equal(0x78, l.Items.Single().Id);
        Assert.Same(l.Entries[1], l.ById(0x78));
        Assert.Null(l.ById(1));
    }

    [CotabAmigaArtFact]
    public void Every_library_on_both_disks_reads_and_every_picture_decodes()
    {
        var dir = CotabAmigaArtFactAttribute.Dir!;
        var files = CotabAmigaArt.Files(dir);
        var pal = CotabAmigaArt.GamePalette(dir)!;
        var counts = new Dictionary<string, int>();
        int pictures = 0;
        foreach (var f in files)
        {
            var key = $"{Path.GetFileName(Path.GetDirectoryName(f))}/{Path.GetFileName(f)}";
            var items = CotabAmigaArt.Walk(Path.GetFileName(f), CotabAmigaLibrary.Read(File.ReadAllBytes(f)), pal, "game").ToList();
            counts[key] = items.Count;
            foreach (var it in items.Where(i => i.Tile.Kind != CotabAmigaTileKind.Palette))
            {
                Assert.Equal(it.Tile.Width * it.Tile.Height, it.Tile.Decode().Length);
                pictures++;
            }
        }
        Assert.Equal(new Dictionary<string, int>
        {
            ["DISKA/8X8D.TLB"] = 65, ["DISKA/ALWAYS.TLB"] = 109, ["DISKA/COMSPR.TLB"] = 26, ["DISKA/SKY.TLB"] = 3,
            ["DISKB/8X8D.TLB"] = 1260, ["DISKB/BIGPIC.TLB"] = 15, ["DISKB/BODY.TLB"] = 26, ["DISKB/CBODY.TLB"] = 128,
            ["DISKB/CHEAD.TLB"] = 56, ["DISKB/CPIC.TLB"] = 132, ["DISKB/DUNGCOM.TLB"] = 25, ["DISKB/HEAD.TLB"] = 35,
            ["DISKB/PIC.TLB"] = 119, ["DISKB/RANDCOM.TLB"] = 6, ["DISKB/SPRIT.TLB"] = 120, ["DISKB/TILES.TLB"] = 48,
            ["DISKB/TITLE.TLB"] = 6, ["DISKB/WILDCOM.TLB"] = 34,
        }, counts);
        Assert.Equal(2209, pictures);
    }

    [CotabAmigaArtFact]
    public void The_LZW_libraries_unpack_to_their_stated_sizes_with_DOS_block_ids()
    {
        var pic = Find("PIC.TLB");
        Assert.Equal("GLIB", pic.Type);
        Assert.Equal(44, pic.Index.Count);
        var p7 = pic.ById(7)!.Library!;
        Assert.Equal(3, p7.Compression);
        Assert.Equal("TILE", p7.Type);
        Assert.Equal(8, p7.Entries.Count);
        var frames = p7.Items.Select(e => CotabAmigaTile.Parse(e.Data)).ToList();
        Assert.Equal(CotabAmigaTileKind.PackBits, frames[0].Kind);
        Assert.All(frames.Skip(1), f => Assert.Equal(CotabAmigaTileKind.Sparse, f.Kind));
        Assert.All(frames, f => Assert.Equal((88, 88), (f.Width, f.Height)));
        // The wall sets: 18 nested LZW libraries of 70 masked 8×8 tiles, by DOS block id.
        var walls = Find("8X8D.TLB", "DISKB");
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 16, 141, 142, 171, 172], walls.Index.Select(p => p.Id));
        Assert.All(walls.Items, e => Assert.Equal(70, e.Library!.Entries.Count));
    }

    [CotabAmigaArtFact(dos: true)]
    public void Combat_icons_match_DOS_pixel_for_pixel_through_the_palette_map()
    {
        var cbody = Find("CBODY.TLB");
        var dos = DaxFile.Open(Path.Combine(CotabAmigaArtFactAttribute.DosDir!, "CBODY.DAX"));
        int compared = 0;
        foreach (var (id, entry) in cbody.Index)
        {
            var t = CotabAmigaTile.Parse(cbody.Entries[entry].Data);
            var px = t.Decode();
            var d = DaxPicture.Decode(dos.Block(id)!);
            Assert.Equal((d.Width, d.Height), (t.Width, t.Height));
            for (int i = 0; i < px.Length; i++)
                if (px[i] != CotabAmigaTile.Transparent)
                {
                    Assert.Equal(d.Items[0][i], AmigaToEga[px[i]]);
                    compared++;
                }
        }
        Assert.True(compared > 128 * 100, $"only {compared} pixels compared");
    }

    private static CotabAmigaLibrary Find(string name, string? disk = null)
    {
        var f = CotabAmigaArt.Files(CotabAmigaArtFactAttribute.Dir!)
            .First(p => Path.GetFileName(p) == name && (disk is null || Path.GetFileName(Path.GetDirectoryName(p)) == disk));
        return CotabAmigaLibrary.Read(File.ReadAllBytes(f));
    }
}

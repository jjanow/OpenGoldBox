using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Champions of Krynn Amiga v1.0's art (docs/re/cok-amiga-art.md): the unpackers against the program's own under
/// emulation, the picture layouts and the import (<see cref="CokAmigaArtImport"/>).</summary>
public sealed class CokAmigaArtTests
{
    private static (string Dir, PorImportReport Report) Module() =>
        TestImportCache.Import("cok-amiga-art", CokData.Dir!, null, (game, outDir) => CokImporter.Import(game, outDir, CokAmigaData.Dir));

    [Fact]
    public void Unpack_follows_the_programs_codes()
    {
        // h28:9dc: 0x02 copies three, 0xFE repeats twice, 0x7F repeats 129 times.
        Assert.Equal(new byte[] { 1, 2, 3, 9, 9 }, CokAmigaArt.Unpack([2, 1, 2, 3, 0xFE, 9], 5));
        Assert.Equal(Enumerable.Repeat((byte)7, 129), CokAmigaArt.Unpack([0x7F, 7], 129));
        // 0xFF keeps the case before it: a run of one after a run, a 256-byte literal after a literal (its first byte counts).
        Assert.Equal(new byte[] { 9, 9, 4, 5 }, CokAmigaArt.Unpack([0xFE, 9, 0xFF, 4, 0, 5], 4));
        Assert.Equal(new byte[] { 6, 0 }, CokAmigaArt.Unpack([0, 6, 0xFF, 0], 2));
        Assert.Throws<DaxFormatException>(() => CokAmigaArt.Unpack([0, 6], 2));
        // h88:c: the standard ByteRun1 (257 − c, 0x80 nothing).
        Assert.Equal(new byte[] { 9, 9, 5 }, CokAmigaArt.UnpackRow([0xFF, 9, 0x80, 0, 5], 3));
        Assert.Throws<DaxFormatException>(() => CokAmigaArt.UnpackRow([0xFF, 9], 3));
    }

    [CokAmigaFact]
    public void Every_block_unpacks_as_the_programs_own_routines_do()
    {
        // tools/scripts/cok_amiga_art_oracle.py: h28:9dc and h88:c under emulation, length and hash of every output.
        string? path = null;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "amiga-v1.0", "art-unpack.json") is var p && File.Exists(p))
                path = p;
        if (path is null)
            return; // the public copy has no private fixtures
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var file in json.RootElement.GetProperty("rows").EnumerateArray().GroupBy(r => r[0].GetString()!))
        {
            var bytes = File.ReadAllBytes(CokAmigaArt.Files(CokAmigaData.Dir!).First(f =>
                (Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f)).Equals(file.Key, StringComparison.OrdinalIgnoreCase)));
            string Hash(byte[] d) => Convert.ToHexStringLower(SHA256.HashData(d))[..16];
            var blocks = CokAmigaArt.IsSequence(file.Key) ? null : CokAmigaArt.Blocks(bytes).ToDictionary(b => b.Id, b => b.Data);
            foreach (var r in file)
            {
                int id = r[1].GetInt32(), frame = r[2].GetInt32(), size = r[3].GetInt32();
                byte[]? got;
                if (blocks is not null)
                {
                    got = blocks[id];
                    if (got is null)
                    {
                        Assert.Equal(201, id); // the blanked block: neither fills its size
                        continue;
                    }
                }
                else
                    got = CokAmigaArt.PackedParts(bytes, id)[frame + 1];
                Assert.Equal(size, got.Length);
                Assert.True(r[4].GetString() == Hash(got), $"{file.Key} {id} frame {frame}");
                n++;
            }
        }
        Assert.Equal(560, n);
    }

    [CokAmigaFact]
    public void Every_picture_decodes()
    {
        int pictures = 0, blank = 0;
        foreach (var f in CokAmigaArtImport.InputFiles(CokAmigaData.Dir!).Where(f => f.EndsWith(".daa", StringComparison.OrdinalIgnoreCase)))
            foreach (var (id, p) in CokAmigaArt.Read(f, File.ReadAllBytes(f)))
            {
                if (p is null)
                {
                    Assert.Equal(201, id);
                    blank++;
                    continue;
                }
                pictures++;
                Assert.Equal(p.Frames.Count, p.Delays.Count);
                Assert.All(p.Frames.SelectMany(x => x), x => Assert.Equal(p.Width * p.Height, x.Length));
                if (CokAmigaArt.IsSequence(f))
                    Assert.Equal((88, 88), (p.Width, p.Height));
                if (p.Palette is { } pal)
                    Assert.Equal(96, pal.Length);
                else
                    Assert.StartsWith("8X8D", Path.GetFileName(f), StringComparison.OrdinalIgnoreCase);
            }
        Assert.Equal(1, blank);
        Assert.True(pictures > 200, $"{pictures}");
        var title = CokAmigaArt.ReadIlbm(File.ReadAllBytes(CokAmigaArtImport.InputFiles(CokAmigaData.Dir!).Single(f => f.EndsWith("scrn2.lbm", StringComparison.OrdinalIgnoreCase))));
        Assert.Equal((320, 200), (title.Width, title.Height));
    }

    [CokAmigaFact(dos: true)]
    public void The_import_matches_dos_ids_and_round_trips()
    {
        var (dir, report) = Module();
        var module = GameModule.OpenContent(dir);
        var check = CokAmigaArtImport.Check(CokAmigaData.Dir!, module);
        Assert.Empty(check.Mismatches);
        Assert.Equal(417, check.Total); // 416 pictures and the one wall layout
        Assert.True(File.Exists(Path.Combine(dir, CokAmigaArtImport.Done)));
        var (blocks, dosOnly, amigaOnly) = CokAmigaArtImport.Build(CokAmigaData.Dir!, dir);
        Assert.Equal(["CPIC 57: not on the Amiga disks", "CPIC 185: not on the Amiga disks"], dosOnly.Take(2));
        // The party icon sheets start at id 1; the small sheet's last two heads are blank.
        Assert.Equal(["CHEAD 0", "CHEAD 12", "CHEAD 13", "CHEAD 64", "CHEAD 128", "CHEAD 140", "CHEAD 141", "CHEAD 192", "CBODY 0", "CBODY 64", "CBODY 128", "CBODY 192"],
            dosOnly.Skip(2).Select(d => d.Split(':')[0]));
        Assert.Equal([26, 27, 28, 154, 155, 156], amigaOnly.Where(a => a.StartsWith("COMSPR", StringComparison.Ordinal)).Select(a => int.Parse(a.Split(' ')[1].TrimEnd(':'))));
        Assert.Equal(7, amigaOnly.Count);
        // The ids whose pictures differ between the Amiga's two game disks: one document per DOS bank, file 1's for bank 1 and
        // file 2's for bank 3, CPIC / SPRIT 48's DOS bank 2 on the Amiga's disk Two.
        string Source(string c, int bank, int id) => blocks.Single(b => b.Container == c && b.Bank == bank && b.Id == id).Source;
        Assert.Equal(("CPIC1.DAA", "CPIC2.DAA"), (Source("cpic", 2, 48), Source("cpic", 3, 48)));
        Assert.Equal(("CPIC1.DAA", "CPIC2.DAA", "CPIC2.DAA"), (Source("cpic", 1, 19), Source("cpic", 2, 19), Source("cpic", 3, 19)));
        Assert.Equal(("SPRIT1.DAA", "SPRIT2.DAA"), (Source("sprit", 2, 48), Source("sprit", 3, 48)));
        Assert.Contains(report.Notes, n => n.StartsWith("Amiga art: 416 pictures", StringComparison.Ordinal));
    }

    [CokAmigaFact(dos: true)]
    public void Best_and_Amiga_draw_the_amiga_pictures_and_dos_the_rest()
    {
        var module = GameModule.OpenContent(Module().Dir);
        Assert.All(module.Modules.Main.Manifest.Art!.Defaults.Values, v => Assert.Equal("amiga", v));
        foreach (var choice in new[] { PorArtChoice.Best, PorArtChoice.Amiga })
        {
            foreach (var (file, id) in new[] { ("8X8D1", 11), ("SKY", 250), ("PIC1", 59), ("BIGPIC1", 119), ("HEAD2", 68), ("CPIC2", 48), ("COMSPR", 1), ("SPRIT1", 1), ("DUNGCOM", 1), ("WILDCOM", 1), ("RANDCOM", 1), ("TITLE", 2) })
                Assert.True(module.Art(file, id, choice) is { Variant: "amiga", DosLayout: true }, $"{file} {id} {choice}");
            Assert.Equal("dos", module.Art("CPIC1", 57, choice)!.Variant);
            Assert.Equal("dos", module.Art("CBODY", 0, choice)!.Variant);
            Assert.Equal("amiga", module.Art("CBODY", 1, choice)!.Variant);
        }
        Assert.Equal("dos", module.Art("PIC1", 59, PorArtChoice.Dos)!.Variant);
        // The camp fire moves on the Amiga only (docs/re/cok-amiga-art.md section 5).
        Assert.Equal(4, module.Art("PIC1", 59, PorArtChoice.Best)!.Frames.Count);
        Assert.Single(module.Art("PIC1", 59, PorArtChoice.Dos)!.Frames);
        // Walls and sky use DOS's colours (no palette run of their own); the rest 32 colours.
        Assert.Equal(IndexedPng.EgaPalette, module.Art("8X8D1", 11, PorArtChoice.Best)!.PaletteRgb);
        Assert.Equal(96, module.Art("CPIC2", 48, PorArtChoice.Best)!.PaletteRgb.Length);
    }

    /// <summary>The Amiga rearranged the tiles of wall set 17 (8X8D 171, 172): its own layout goes with them, also when the art is
    /// switched with the set loaded. Walls 0 to 2 then look as on DOS; walls 3 and 4 have
    /// places the Amiga drew itself (docs/re/cok-amiga-art.md).</summary>
    [CokAmigaFact(dos: true)]
    public void Wall_set_17_takes_the_layout_of_the_tiles_drawn()
    {
        var module = GameModule.OpenContent(Module().Dir);
        Assert.Equal([(3, 17)], CokAmigaArtImport.Layouts(CokAmigaData.Dir!, module.Modules.Main.Root).Select(l => (l.Bank, l.Id)));
        var dos = module.WallLayout(3, 17, PorArtChoice.Dos)!;
        var amiga = module.WallLayout(3, 17, PorArtChoice.Best)!;
        Assert.Equal(module.ArtData("WALLDEF3", 17), dos);
        Assert.Equal(amiga, module.WallLayout(3, 17, PorArtChoice.Amiga));
        var differ = Enumerable.Range(0, dos.Length).Where(i => dos[i] != amiga[i]).ToList();
        Assert.Equal((1560, 36), (dos.Length, differ.Count));
        Assert.All(differ, i => Assert.InRange(i, 0, 779));
        Assert.Equal(module.ArtData("WALLDEF3", 16), module.WallLayout(3, 16, PorArtChoice.Best));

        var art = PorViewArt.Load(module);
        art.LoadWallSet(3, 2, 17);
        var asDos = art.Walls.Data.ToArray();
        art.UseArt(PorArtChoice.Best, null); // no palette: the tiles stay DOS's, and so does the layout
        Assert.Equal(asDos, art.Walls.Data.ToArray());
        art.UseArt(PorArtChoice.Best, _ => 32);
        var asAmiga = art.Walls.Data.ToArray();
        Assert.Equal(differ.Select(i => i + 780), Enumerable.Range(0, asDos.Length).Where(i => asDos[i] != asAmiga[i]));
        var fresh = PorViewArt.Load(module);
        fresh.UseArt(PorArtChoice.Best, _ => 32);
        fresh.LoadWallSet(3, 2, 17);
        Assert.Equal(fresh.Walls.Data.ToArray(), asAmiga);
        art.UseArt(PorArtChoice.Dos, null);
        Assert.Equal(asDos, art.Walls.Data.ToArray());
    }

    [CokAmigaFact(dos: true)]
    public void See_through_pens_stand_where_dos_has_them()
    {
        var module = GameModule.OpenContent(Module().Dir);
        byte Corner(string file, int id) => module.Art(file, id, PorArtChoice.Amiga)!.Frames[0].Items[0][0];
        Assert.Equal(0, Corner("COMSPR", 1));
        Assert.Equal(0, Corner("SPRIT1", 1));
        var sky = module.Art("SKY", 251, PorArtChoice.Amiga)!.Frames[0].Items[0];
        Assert.Contains((byte)13, sky);
        // A missile's black is drawn: pen 8, black in its palette, which the monster icons share.
        var missile = module.Art("COMSPR", 1, PorArtChoice.Amiga)!.PaletteRgb;
        Assert.Equal(new byte[] { 0, 0, 0 }, missile[24..27]);
        Assert.Equal(missile, module.Art("CPIC2", 48, PorArtChoice.Amiga)!.PaletteRgb);
    }

    [Theory]
    [InlineData("cbody", 1, "CHARS.LBM", 1)]
    [InlineData("cbody", 31 + 0x80, "CHARS.LBM", 62)]
    [InlineData("cbody", 5 + 0x40, "CHART.LBM", 5)]
    [InlineData("chead", 1, "CHARS.LBM", 63)]
    [InlineData("chead", 13 + 0xC0, "CHART.LBM", 75)]
    public void A_party_icon_block_is_the_cell_the_program_counts(string container, int id, string sheet, int cell)
    {
        Assert.Equal((sheet, cell), CokAmigaArtImport.PartyCell(container, id));
        Assert.Null(CokAmigaArtImport.PartyCell(container, id & 0xC0));
    }

    /// <summary>The Client keeps a run of the screen palette for each palette of a fight and has six: all fights share three
    /// (the ground, the icons with the missiles, the party).</summary>
    [CokAmigaFact(dos: true)]
    public void All_fights_together_use_three_palettes()
    {
        string[] fight = ["dungcom", "wildcom", "randcom", "cpic", "comspr", "chead", "cbody"];
        var palettes = CokAmigaArtImport.Build(CokAmigaData.Dir!, Module().Dir).Blocks.Where(b => fight.Contains(b.Container))
            .Select(b => (b.Container, Key: Convert.ToHexString(b.Palette))).ToList();
        Assert.Equal(fight.Length, palettes.Select(p => p.Container).Distinct().Count());
        Assert.Equal(3, palettes.Select(p => p.Key).Distinct().Count());
    }

    /// <summary>The cells are DOS's drawings with a black outline: the pens under every DOS colour that is drawn are the same but for
    /// a few touched-up pixels, and no other id fits better.</summary>
    [CokAmigaFact(dos: true)]
    public void Every_party_icon_cell_is_the_dos_drawing_of_its_id()
    {
        var module = GameModule.OpenContent(Module().Dir);
        // Pixels both draw in one colour (DOS's 8 is the Amiga's 0), the best of a shift of one row either way.
        static int Score(DaxPicture a, DaxPicture d) => Enumerable.Range(-1, 3).Max(dy =>
        {
            int n = 0;
            for (int y = 0; y < d.Height; y++)
                for (int x = 0; x < 24; x++)
                    if (y + dy is >= 0 and < 24 && d.Items[0][y * 24 + x] is not 0 and var v)
                        n += a.Items[0][(y + dy) * 24 + x] == 16 + (v == 8 ? 0 : v) ? 1 : -1;
            return n;
        });
        foreach (var size in new[] { 0, 64 })
        {
            var ids = Enumerable.Range(1, 31).Select(i => i + size).ToList();
            var amiga = ids.Select(i => module.Art("CBODY", i, PorArtChoice.Amiga)!.Frames[0]).ToList();
            foreach (var (id, a) in ids.Zip(amiga))
            {
                int own = Score(a, module.Art("CBODY", id, PorArtChoice.Dos)!.Frames[0]);
                Assert.True(ids.All(i => i == id || Score(a, module.Art("CBODY", i, PorArtChoice.Dos)!.Frames[0]) <= own), $"CBODY {id}");
            }
        }
    }

    [Fact]
    public void Best_takes_the_amiga_for_every_category()
    {
        Assert.Equal(["combatGround", "icon", "picture", "portrait", "sprite", "title", "wall"], CokAmigaArtImport.BestDefaults().Keys);
        Assert.Equal("icon", CokAmigaArtImport.Category("CPIC"));
        foreach (var c in new[] { "CURSOR", "WALLDEF" })
            Assert.Null(CokAmigaArtImport.Category(c));
    }

    [Fact]
    public void A_folder_without_the_disks_is_refused_by_name()
    {
        var dir = Directory.CreateTempSubdirectory("gb-cok-amiga-").FullName;
        try
        {
            Assert.Contains("CPIC2.DAA", CokAmigaArtImport.Missing(dir));
            Assert.Contains("SCRN2.LBM", CokAmigaArtImport.Missing(dir));
            var e = Assert.Throws<FileNotFoundException>(() => CokAmigaArtImport.Import(dir, dir));
            Assert.Contains("PIC1.DAA", e.Message);
            Assert.False(File.Exists(Path.Combine(dir, CokAmigaArtImport.Done)));
        }
        finally
        {
            Directory.Delete(dir);
        }
        Assert.Empty(CokAmigaArtImport.InputFiles(Path.Combine(dir, "gone")));
    }

    [CokFact]
    public void Without_an_amiga_folder_every_setting_draws_dos()
    {
        var (dir, _) = TestImportCache.Import("cok-dos-art", CokData.Dir!, null, (game, outDir) => CokImporter.Import(game, outDir));
        var module = GameModule.OpenContent(dir);
        Assert.Equal(["dos"], module.Modules.Main.Manifest.Art!.Variants);
        foreach (var choice in Enum.GetValues<PorArtChoice>())
            Assert.Equal("dos", module.Art("PIC1", 59, choice)!.Variant);
    }

    [CokAmigaFact(dos: true)]
    public void The_cache_key_takes_the_amiga_files_in()
    {
        Assert.NotEqual(PorModuleCache.CokSourceKey(CokData.Dir!), PorModuleCache.CokSourceKey(CokData.Dir!, CokAmigaData.Dir));
    }
}

using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights of Krynn Amiga v1.0's art (docs/re/dkk-amiga-art.md): the layouts and pens, and the import
/// (<see cref="DkkAmigaArtImport"/>) over the DOS art. The unpackers are Champions' (<see cref="CokAmigaArtTests"/>).</summary>
public sealed class DkkAmigaArtTests(DkkAmigaArtTests.Fixture fixture) : IClassFixture<DkkAmigaArtTests.Fixture>
{
    /// <summary>A folder with the DOS pictures as an import writes them and the Amiga art over them, removed at the end.</summary>
    public sealed class Fixture : IDisposable
    {
        public string? Root { get; }
        public CokAmigaArtReport? Report { get; }

        public Fixture()
        {
            if (DkkAmigaData.Dir is null || DkkAmigaData.DosDir is null)
                return;
            Root = Directory.CreateTempSubdirectory("gb-dkk-amiga-").FullName;
            try
            {
                foreach (var path in Directory.EnumerateFiles(DkkAmigaData.DosDir, "*.DAX").Order(StringComparer.Ordinal))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    bool wall = name.StartsWith("WALLDEF", StringComparison.Ordinal);
                    if (!wall && DkkAmigaArtImport.Category(ArtDocument.SplitName(name).Container) is null)
                        continue;
                    var dax = DaxFile.Open(path);
                    foreach (var e in dax.Entries.DistinctBy(e => e.Id))
                        PorArtCodec.Write(Root, "dos", name, e.Id, dax.Decode(e), tryPicture: !wall);
                }
                Report = DkkAmigaArtImport.Import(DkkAmigaData.Dir, Root);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (Root is not null)
                Directory.Delete(Root, recursive: true);
        }
    }

    private string Root => fixture.Root!;

    private List<CokAmigaArtImport.Block> Blocks => field ??= DkkAmigaArtImport.Build(DkkAmigaData.Dir!, Root).Blocks;

    private IReadOnlyList<DaxPicture> Dos(string container, int id) 
    {
        var path = Directory.EnumerateFiles(Path.Combine(Root, "art", "dos", container), id + ".json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).First();
        return PorArtCodec.ReadFrames(ModuleJson.Read<ArtDocument>(path), path)!;
    }

    private CokAmigaArtImport.Block Amiga(string container, int id) => Blocks.First(b => b.Container == container && b.Id == id);

    [DkkAmigaFact]
    public void Every_picture_decodes_and_the_two_disks_agree()
    {
        var seen = new Dictionary<(string, int), CokAmigaPicture>();
        int twice = 0;
        foreach (var f in DkkAmigaArtImport.InputFiles(DkkAmigaData.Dir!).Where(f => f.EndsWith(".daa", StringComparison.OrdinalIgnoreCase)))
            foreach (var (id, p) in DkkAmigaArt.Read(f, File.ReadAllBytes(f)))
            {
                Assert.True(p is not null, $"{f} {id}");
                Assert.Equal(96, p.Palette!.Length);
                Assert.Equal(p.Frames.Count, p.Delays.Count);
                Assert.All(p.Frames.SelectMany(x => x), x => Assert.Equal(p.Width * p.Height, x.Length));
                var key = (ArtDocument.SplitName(Path.GetFileNameWithoutExtension(f).ToUpperInvariant()).Container, id);
                if (seen.TryAdd(key, p))
                    continue;
                twice++;
                Assert.Equal(seen[key].Palette, p.Palette);
                Assert.Equal(seen[key].Delays, p.Delays);
                Assert.Equal(seen[key].Frames.SelectMany(x => x).SelectMany(x => x), p.Frames.SelectMany(x => x).SelectMany(x => x));
            }
        Assert.Equal(5, twice); // PIC 5, 24, 60, 78, 96
    }

    [DkkAmigaFact(dos: true)]
    public void The_import_matches_dos_ids_and_round_trips()
    {
        var check = DkkAmigaArtImport.Check(DkkAmigaData.Dir!, Root);
        Assert.Empty(check.Mismatches);
        Assert.Equal(fixture.Report!.Pictures, check.Total);
        Assert.True(File.Exists(Path.Combine(Root, DkkAmigaArtImport.Done)));
        Assert.Equal((42, 4, 106, 44), (Blocks.Count(b => b.Container == "pic"), Blocks.Count(b => b.Container == "bigpic"),
            Blocks.Count(b => b.Container == "cpic"), Blocks.Count(b => b.Container == "comspr")));
        Assert.Equal((15, 7, 2, 4), (Blocks.Count(b => b.Container == "sprit"), Blocks.Count(b => b.Container == "back"),
            Blocks.Count(b => b.Container == "skygrnd"), Blocks.Count(b => b.Container == "title")));
    }

    [DkkAmigaFact(dos: true)]
    public void What_is_left_out_is_listed()
    {
        var report = fixture.Report!;
        static IEnumerable<string> Labels(IEnumerable<string> l) => l.Select(d => d.Split(':')[0]);
        // The party sheets start at id 1; the small sheet's last two heads are blank.
        Assert.Equal(["SPRIT 72", "CHEAD 0", "CHEAD 12", "CHEAD 13", "CHEAD 64", "CHEAD 128", "CHEAD 140", "CHEAD 141", "CHEAD 192", "CBODY 0", "CBODY 64", "CBODY 128", "CBODY 192"],
            Labels(report.DosOnly).Where(l => !l.StartsWith("8X8D", StringComparison.Ordinal)));
        // The font, and wall sets 1 to 7 while the module keeps them as data blocks (255 tiles counted, 256 there).
        Assert.Contains("8X8D 201 bank 1: not on the Amiga disks", report.DosOnly);
        Assert.Equal(7, report.DosOnly.Count(l => l.Contains("a data block in the module", StringComparison.Ordinal))
            + Blocks.Count(b => b is { Container: "8x8d", Id: < 200 }));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 201], report.DosOnly.Where(l => l.StartsWith("8X8D", StringComparison.Ordinal)).Select(l => int.Parse(l.Split(' ')[1]))
            .Union(Blocks.Where(b => b is { Container: "8x8d", Id: < 200 }).Select(b => b.Id)).Order());
        Assert.Equal([(202, 1, 45), (203, 1, 45), (204, 1, 1)], Blocks.Where(b => b is { Container: "8x8d", Id: > 200 }).OrderBy(b => b.Id)
            .Select(b => (b.Id, b.Bank, b.Frames[0].Items.Count)));
        Assert.Equal(["WILDCOM 1 items 38 to 44", "BACK1.DAA 2", "BACK1.DAA 5", "BACK1.DAA 7", "BACK1.DAA 12"], Labels(report.AmigaOnly));
        Assert.Equal(18, report.Inputs.Count);
    }

    /// <summary>The walls and skies are DOS's pictures in DOS's colours; BACK 6 has its sky over other ground.</summary>
    [DkkAmigaFact(dos: true)]
    public void Backdrops_are_the_dos_pictures()
    {
        foreach (var b in Blocks.Where(b => b.Container is "back" or "skygrnd"))
        {
            var dos = Dos(b.Container, b.Id)[0].Items[0];
            var amiga = b.Frames[0].Items[0];
            Assert.Equal(IndexedPng.EgaPalette, b.Palette);
            int differ = dos.Zip(amiga).Count(p => p.First != p.Second);
            if (b is { Container: "back", Id: 6 })
                Assert.True(dos.Take(dos.Length / 3).SequenceEqual(amiga.Take(dos.Length / 3)) && differ > 0, $"{differ}");
            else
                Assert.True(differ == 0, $"{b.Container} {b.Id}: {differ}");
        }
    }

    /// <summary>DOS's wall set n is the Amiga's blocks n, n + 20, n + 40 and n + 60, but for seven pixels in the last
    /// byte of the 256th tile, which DOS's count of 255 leaves out.</summary>
    [DkkAmigaFact(dos: true)]
    public void Wall_tiles_are_the_dos_tiles()
    {
        var amiga = DkkAmigaArtImport.InputFiles(DkkAmigaData.Dir!).First(f => Path.GetFileName(f).Equals("8X8D1.DAA", StringComparison.OrdinalIgnoreCase));
        var sheets = DkkAmigaArt.Read(amiga, File.ReadAllBytes(amiga)).ToDictionary(b => b.Item1, b => b.Item2!);
        int differ = 0, sets = 0;
        foreach (var path in Directory.EnumerateFiles(DkkAmigaData.DosDir!, "8X8D*.DAX"))
        {
            var dax = DaxFile.Open(path);
            foreach (var e in dax.Entries.Where(e => e.Id is >= 1 and <= 7))
            {
                sets++;
                var block = dax.Decode(e);
                var tiles = Enumerable.Range(0, 4).SelectMany(k => DkkAmigaArt.Tiles(sheets[e.Id + 20 * k], 8)).ToList();
                Assert.Equal(256, tiles.Count);
                Assert.Equal(256 * 32, block.Length - 17); // the count byte says 255
                for (int i = 0; i < 256 * 64; i++)
                {
                    int two = block[17 + i / 2], dos = i % 2 == 0 ? two >> 4 : two & 15;
                    byte pen = tiles[i / 64][i % 64];
                    if ((pen == DkkAmigaArt.Hole ? 13 : DkkAmigaArt.Ega(pen)) != dos)
                        differ++;
                }
            }
        }
        Assert.Equal((7, 7), (sets, differ));
    }

    [DkkAmigaFact(dos: true)]
    public void See_through_pens_stand_where_dos_has_them()
    {
        foreach (var (container, id) in new[] { ("comspr", 1), ("cpic", 1), ("sprit", 1) })
            Assert.Equal(0, Blocks.Where(b => b.Container == container && b.Id >= id).MinBy(b => b.Id)!.Frames[0].Items[0][0]);
        // A figure's black is drawn, at 16.
        foreach (var b in Blocks.Where(b => b.Container is "cpic" or "comspr"))
            Assert.Equal(new byte[] { 0, 0, 0 }, b.Palette[48..51]);
    }

    /// <summary>The Client has six palette runs for a fight: the ground with the icons' colours, the icons and the party's make at most three.</summary>
    [DkkAmigaFact(dos: true)]
    public void All_fights_together_use_at_most_three_palettes()
    {
        string[] fight = ["dungcom", "wildcom", "cpic", "comspr", "chead", "cbody"];
        var of = Blocks.Where(b => fight.Contains(b.Container)).ToList();
        Assert.Equal(fight.Length, of.Select(b => b.Container).Distinct().Count());
        Assert.InRange(of.Select(b => Convert.ToHexString(b.Palette)).Distinct().Count(), 1, 3);
    }

    /// <summary>Eight animations have another number of frames than DOS's; the delays stored as "at once" become DOS's.</summary>
    [DkkAmigaFact(dos: true)]
    public void Animations_keep_the_amiga_frames_with_delays_after_them()
    {
        var differ = Blocks.Where(b => b.Container == "pic" && b.Frames.Count != Dos("pic", b.Id).Count)
            .OrderBy(b => b.Id).Select(b => (b.Id, b.Frames.Count, Dos("pic", b.Id).Count));
        Assert.Equal([(7, 6, 7), (9, 6, 8), (16, 3, 4), (24, 3, 4), (26, 4, 3), (29, 6, 4), (30, 3, 4), (76, 6, 7)], differ);
        Assert.Equal([20u, 10u, 1u], Amiga("pic", 96).Frames.Select(f => f.Delay!.Value).Select((d, i) => i == 2 ? 1u : d));
        foreach (var b in Blocks.Where(b => b.Container == "pic" && b.Id != 96 && b.Frames.Count > 1))
            Assert.All(b.Frames, f => Assert.Contains(Dos("pic", b.Id), d => d.Delay == f.Delay));
    }

    /// <summary>A sprite's later distances are whole pictures: read as changes to the first they would hold the first's outline.</summary>
    [DkkAmigaFact(dos: true)]
    public void Sprites_get_smaller_with_distance()
    {
        foreach (var b in Blocks.Where(b => b.Container == "sprit" && b.Frames.Count == 3))
        {
            var drawn = b.Frames.Select(f => f.Items[0].Count(p => p != 0)).ToList();
            Assert.True(drawn[0] != drawn[1] && drawn.Min() < drawn.Max() * 3 / 4, $"SPRIT {b.Id}: {string.Join(", ", drawn)}");
        }
        Assert.Single(Amiga("sprit", 98).Frames); // the door
    }

    /// <summary>The import takes a file two disks have from the first: the copies are the same.</summary>
    [DkkAmigaFact]
    public void Files_on_both_disks_are_the_same()
    {
        var names = DkkAmigaArtImport.InputFiles(DkkAmigaData.Dir!).Select(p => Path.GetFileName(p).ToUpperInvariant()).ToHashSet();
        var copies = CokAmigaArt.Files(DkkAmigaData.Dir!).Where(p => names.Contains(Path.GetFileName(p).ToUpperInvariant()))
            .GroupBy(p => Path.GetFileName(p).ToUpperInvariant()).Where(g => g.Count() > 1).ToList();
        Assert.NotEmpty(copies);
        Assert.All(copies, g => Assert.Single(g.Select(p => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))).Distinct()));
    }

    /// <summary>The program masks the party sheets by pen 16 (h69:1156): no body, attack or head uses a pen that is neither that nor an EGA colour.</summary>
    [DkkAmigaFact]
    public void Party_cells_use_the_ega_pens_only()
    {
        foreach (var name in new[] { "CHARS.LBM", "CHART.LBM" })
        {
            var sheet = CokAmigaArt.ReadIlbm(File.ReadAllBytes(DkkAmigaArtImport.InputFiles(DkkAmigaData.Dir!).Single(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))));
            for (int cell = 0; cell < 75; cell++)
                for (int i = 0; i < 24 * 24; i++)
                    if ((cell / 12 * 24 + i / 24) is var y && y < sheet.Height && sheet.Frames[0][0][y * sheet.Width + cell % 12 * 24 + i % 24] is var pen)
                        Assert.True(pen == DkkAmigaArt.Hole || DkkAmigaArt.Ega(pen) is not null, $"{name} cell {cell + 1}: pen {pen}");
        }
    }

    /// <summary>Every body and attack fits the DOS drawing of its own id at least as well as any other's of its size and pose.</summary>
    [DkkAmigaFact(dos: true)]
    public void Every_party_body_is_the_dos_drawing_of_its_id()
    {
        // Pixels both draw in one colour (DOS's 8 is black on the Amiga), the best of a shift of one row either way.
        static int Score(DaxPicture a, DaxPicture d) => Enumerable.Range(-1, 3).Max(dy =>
        {
            int n = 0;
            for (int y = 0; y < d.Height; y++)
                for (int x = 0; x < 24; x++)
                    if (y + dy is >= 0 and < 24 && d.Items[0][y * 24 + x] is not 0 and var v)
                        n += a.Items[0][(y + dy) * 24 + x] == 16 + (v == 8 ? 0 : v) ? 1 : -1;
            return n;
        });
        foreach (int size in new[] { 0, 64, 128, 192 })
        {
            var ids = Blocks.Where(b => b.Container == "cbody" && b.Id / 64 == size / 64).Select(b => b.Id).ToList();
            Assert.Equal(31, ids.Count);
            foreach (int id in ids)
            {
                var a = Amiga("cbody", id).Frames[0];
                int own = Score(a, Dos("cbody", id)[0]);
                Assert.True(ids.All(i => i == id || Score(a, Dos("cbody", i)[0]) <= own), $"CBODY {id}");
            }
        }
    }

    [Fact]
    public void Best_takes_the_amiga_for_every_category()
    {
        Assert.Equal(["combatGround", "icon", "picture", "sprite", "title", "wall"], DkkAmigaArtImport.BestDefaults().Keys);
        Assert.All(DkkAmigaArtImport.BestDefaults().Values, v => Assert.Equal("amiga", v));
        Assert.Equal("icon", DkkAmigaArtImport.Category("CPIC"));
        Assert.Null(DkkAmigaArtImport.Category("WALLDEF"));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(17, 8)]
    [InlineData(31, 3)]
    [InlineData(1, null)]
    [InlineData(16, null)]
    public void Pens_from_17_are_the_ega_colours(byte pen, int? ega) => Assert.Equal(ega, DkkAmigaArt.Ega(pen));

    [Fact]
    public void A_folder_without_the_disks_is_refused_by_name()
    {
        var dir = Directory.CreateTempSubdirectory("gb-dkk-amiga-").FullName;
        try
        {
            var e = Assert.Throws<FileNotFoundException>(() => DkkAmigaArtImport.Import(dir, dir));
            Assert.Contains("PIC1.DAA", e.Message);
            Assert.False(File.Exists(Path.Combine(dir, DkkAmigaArtImport.Done)));
        }
        finally
        {
            Directory.Delete(dir);
        }
    }
}

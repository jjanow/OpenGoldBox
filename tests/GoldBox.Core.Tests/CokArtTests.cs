using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's DOS art import (step 4 G5, s218; docs/re/survey-cok.md section 4 "Art (s218)"): every block of every art family
/// under <c>art/dos/&lt;container&gt;/&lt;digit&gt;/</c>, TILES and the sound files left out, rebuilt block for block
/// (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokArtTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)));

    private const int ArtBlocks = 534; // 537 entries less three ids listed twice (PIC1 34, SPRIT2 14, SPRIT3 35)

    [CokFact]
    public void CoK_imports_every_art_block_per_family()
    {
        var (dir, report) = Module.Value;
        (string Container, int Bank, int Count)[] expected =
        [
            ("8x8d", 1, 8), ("8x8d", 2, 9), ("8x8d", 3, 9), ("bigpic", 1, 4), ("bigpic", 2, 2), ("bigpic", 3, 3),
            ("body", 2, 1), ("body", 3, 1), ("head", 2, 2), ("head", 3, 2), ("cbody", 0, 128), ("chead", 0, 56),
            ("comspr", 0, 26), ("cpic", 1, 52), ("cpic", 2, 60), ("cpic", 3, 44), ("cursor", 0, 1), ("dungcom", 0, 1),
            ("pic", 1, 17), ("pic", 2, 26), ("pic", 3, 24), ("randcom", 0, 1), ("sky", 0, 3), ("sprit", 1, 5),
            ("sprit", 2, 17), ("sprit", 3, 12), ("title", 0, 4), ("walldef", 1, 3), ("walldef", 2, 5), ("walldef", 3, 7),
            ("wildcom", 0, 1),
        ];
        var dos = Path.Combine(dir, "art", "dos");
        foreach (var (c, b, n) in expected)
        {
            var folder = Path.Combine(dos, c, b.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.True(Directory.Exists(folder), folder);
            Assert.True(n == Directory.GetFiles(folder, "*.json").Length, $"{c}/{b}: {Directory.GetFiles(folder, "*.json").Length} blocks, expected {n}");
        }
        Assert.Equal(ArtBlocks, expected.Sum(e => e.Count));
        Assert.Equal(expected.Select(e => e.Container).Distinct().Order(), Directory.GetDirectories(dos).Select(Path.GetFileName).Order());
        Assert.Equal(ArtBlocks, report.Pictures + report.ArtData);
        Assert.Equal(16, report.ArtData); // the 15 WALLDEF blocks and the font (8X8D1 201); every other block is a picture
        Assert.Contains(report.Notes, n => n.Contains("TILES.DAX not imported"));
        Assert.Equal(3, report.Notes.Count(n => n.Contains("twice: the first kept")));
        Assert.Equal(["dos"], ModuleManifest.Load(dir).Art!.Variants);
    }

    [CokFact]
    public void CoK_art_round_trips_and_banks_repeated_ids()
    {
        var (dir, _) = Module.Value;
        var module = GameModule.OpenContent(dir);
        var rt = PorRoundTrip.Check(new CokGameDirectory(CokData.Dir!), module);
        Assert.Empty(rt.Mismatches);
        Assert.Equal(ArtBlocks, rt.Checked["ART"]);
        Assert.Equal(ArtBlocks - 16, rt.Checked["ART (engine)"]);
        Assert.Contains("tile", EclProfiles.Cok12.BankedKinds);
        Assert.Contains("picture", EclProfiles.Cok12.BankedKinds);
        Assert.Contains("sprite", EclProfiles.Cok12.BankedKinds);
        // 8X8D repeats ids 11 and 23 on disks 1 and 3: both kept, under their own digit.
        Assert.NotNull(module.ArtData("8X8D1", 11));
        Assert.NotNull(module.ArtData("8X8D3", 11));
        Assert.NotEqual(module.ArtData("8X8D1", 11), module.ArtData("8X8D3", 11));
    }
}

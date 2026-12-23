using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen's art in the module (docs/re/dqk-art.md): every part of the <c>.TLB</c> files, under Pools'
/// names and formats (<c>GOLDBOX_DQK_DIR</c>; skipped without).</summary>
public sealed class DqkArtImportTests : IDisposable
{
    private readonly string _out = Directory.CreateTempSubdirectory("goldbox-dqk-art-").FullName;

    public void Dispose() => Directory.Delete(_out, true);

    [Fact]
    public void Parts_and_colours_encode_back()
    {
        var picture = new DqkPicture(DqkArtKind.Planar, 8, 2, -3, 4, [.. Enumerable.Range(0, 16).Select(i => (byte)i)],
            [.. Enumerable.Range(0, 16).Select(i => i == 5)]);
        var back = DqkPicture.Decode(picture.Encode())!;
        Assert.Equal((8, 2, -3, 4, DqkArtKind.Keyed), (back.Width, back.Height, back.X, back.Y, back.Kind));
        Assert.Equal(picture.Clear, back.Clear);
        Assert.Equal(picture.Pixels.Select((p, i) => i == 5 ? (byte)0xFF : p), back.Pixels);
        Assert.Throws<FormatException>(() => (picture with { Pixels = [.. picture.Pixels.Select(_ => (byte)0xFF)] }).Encode());

        var colours = new DqkColours(32, [1, 2, 3, 4, 5, 6, 7, 8, 255], [new DqkCycle(1, 12, 33, 2)], [4, 15, 7]);
        var c = DqkColours.Decode(colours.Encode());
        Assert.Equal((32, 3), (c.First, c.Count));
        Assert.Equal(colours.Rgb, c.Rgb);
        Assert.Equal(colours.Ega, c.Ega);
        Assert.Equal(colours.Cycles, c.Cycles);

        var lib = new HlibFile(HlibFile.Build("TILE", [colours.Encode(), picture.Encode()]));
        Assert.Equal(("TILE", 2), (lib.Kind, lib.Ids.Count));
        Assert.Equal(picture.Encode(), lib.Entry(1));
    }

    [Fact]
    public void A_list_part_names_its_rows()
    {
        // Height, y, x, a width nobody reads, the kind; rows of part, count, y, x.
        byte[] part = [16, 0, 0, 0, 0, 0, 1, 0x19, 7, 2, 8, 0, 0xFF, 0xFF, 6, 2, 0, 0, 3, 0];
        Assert.Equal([new DqkPartRow(7, -1, 8), new DqkPartRow(6, 3, 0)], DqkPartRow.Decode(part));
        Assert.Throws<InvalidDataException>(() => DqkPartRow.Decode(part[..^1]));
    }

    [DqkFact]
    public void Every_part_shows_in_the_module_where_the_program_puts_it()
    {
        var report = new PorImportReport();
        var written = DqkArtImport.Write(DqkData.Open(), report, r => Path.Combine(_out, r));
        Assert.Empty(report.Warnings);
        Assert.Equal(20, report.Inputs.Count);
        Assert.Equal(new Dictionary<string, int>
        {
            ["8x8d"] = 18, ["always"] = 1, ["back"] = 20, ["bigpic"] = 3, ["cbody"] = 98, ["comspr"] = 46, ["cpic"] = 194,
            ["dungcom"] = 6, ["final"] = 3, ["frame"] = 1, ["gen"] = 1, ["pic"] = 67, ["sprit"] = 32, ["title"] = 10,
            ["topview"] = 1, ["wildcom"] = 4,
        }, written.ToDictionary());

        new ModuleManifest { FormatVersion = ModuleManifest.CurrentFormatVersion, Id = "dqk", Title = "t", Kind = "game", Game = "dqk",
            Rules = "dqk", Vm = "ecl-dqk-1.1" }.Save(_out);
        var module = GameModule.OpenContent(_out);
        var check = DqkArtImport.Check(DqkData.Open(), module);
        Assert.Empty(check.Mismatches);
        // 1,850 pictures, 7 lists and the font.
        Assert.Equal(1858, check.Total);

        // Pools' readers take the blocks as they are.
        var talking = PodAnimation.TryDecode(module.ArtData("PIC1", 135)!)!;
        Assert.Equal((104, 104, -8, -8, 6, 0, 5), (talking.Width, talking.Height, talking.X, talking.Y, talking.Frames.Count,
            talking.BaseFrame, talking.LoopFrame));
        Assert.All(talking.Frames, f => Assert.Equal(5, f.Delay));
        var mended = PodAnimation.TryDecode(module.ArtData("PIC1", 14)!)!;
        Assert.Equal((96, 104, -8, -8), (mended.Width, mended.Height, mended.X, mended.Y));
        Assert.Null(module.ArtSidecar("PIC1", 14)!.Transparent); // with part 3 in its place the frames leave no gap
        var sprite = PodAnimation.TryDecode(module.ArtData("SPRIT1", 39)!)!;
        Assert.Equal((88, 88, 3), (sprite.Width, sprite.Height, sprite.Frames.Count));
        Assert.Contains(sprite.Compose(2), p => p != module.ArtSidecar("SPRIT1", 39)!.Transparent);
        var icon = PodStill.TryDecode(module.ArtData("CPIC1", 87)!)!;
        Assert.Equal((144, 112), (icon.Colours.First, icon.Colours.Count));
        Assert.Equal(32, PodStill.TryDecode(module.ArtData("DUNGCOM", 6)!)!.Items.Count);
        Assert.Equal(1152, module.ArtData("8X8D0", 201)!.Length);
        var map = module.ArtSidecar("BIGPIC1", 240)!;
        Assert.Equal((7, 8), (map.Cycles!.Count, map.PaletteBits));
        Assert.Equal(new ArtCycle { From = 203, To = 205, Rate = 20 }, map.Cycles[0]);
        Assert.Equal(4, module.ArtSidecar("FRAME", 0)!.PaletteSets!.Count);
        Assert.Equal(48, new HlibFile(module.ArtData("8X8D1", 17)!).Ids.Count);

        // One block of each category, whole (pixels, places, colours, frames).
        (string File, int Id)[] sample =
        [
            ("PIC1", 10), ("SPRIT1", 39), ("CPIC1", 87), ("CBODY", 1), ("COMSPR", 1), ("BIGPIC1", 240), ("BACK1", 10), ("TITLE", 1), ("8X8D1", 17),
            ("DUNGCOM", 6), ("FRAME", 0), ("FINAL", 1), ("WILDCOM", 1),
        ];
        var sums = string.Join(' ', sample.Select(p => module.ArtData(p.File, p.Id) is { } b
            ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b))[..8] : "none"));
        Assert.True(sums == "DBF3E6D5 7C86A852 33A553DF 812F3EC5 9754CC69 6BC00CB1 2B6EDAE1 F2BA2C2E EF607242 34A651A6 084A23D2 8DDA8554 A67BA9DD", sums);
    }
}

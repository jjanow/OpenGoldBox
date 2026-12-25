using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's art (docs/re/gtsf-art.md): five-plane blocks, their colours, and the module's copy.</summary>
public class GtsfArtTests
{
    private static byte[] Block(byte flag, byte[] maps, byte[] rows, int h = 1, int w8 = 1) =>
        [(byte)h, 0, (byte)w8, 0, 2, 0, 3, 0, 1, flag, .. maps, .. rows];

    [Fact]
    public void Five_planes_give_indices_up_to_31_and_encode_back()
    {
        var maps = new byte[24];
        maps[0] = 0x0F; maps[1] = 0x0C; maps[2] = 0x04; // colour 16: gold
        maps[6] = 0xF1; maps[7] = 0x20; maps[8] = 0x03; // colour 18: 1, 0, 3; colour 26: 15, 2, 0
        var b = Block(0x0C, maps, [0b1000_0001, 0b0100_0001, 0b0010_0001, 0b0001_0001, 0b0000_1001]);
        var p = DaxPicture.DecodePlanes(b, 0, out int end);
        Assert.Equal(b.Length, end);
        Assert.Equal(new byte[] { 1, 2, 4, 8, 16, 0, 0, 31 }, p.Items[0]);
        Assert.Equal((2, 3), (p.X, p.Y));
        Assert.Equal(b, p.Encode());
        var own = p.OwnColours!;
        Assert.Equal(new byte[] { 243, 195, 65 }, own[..3]);
        Assert.Equal(new byte[] { 4 << 2, 0, 12 << 2 }, own[6..9]);
        Assert.Equal(new byte[] { 243, 8 << 2, 0 }, own[30..33]);
    }

    [Fact]
    public void A_block_without_the_flag_is_the_plain_one()
    {
        byte[] b = Block(0x31, [1, 2, 3, 4, 5, 6, 7], [0x12, 0x34, 0x56, 0x78]);
        var p = DaxPicture.DecodePlanes(b, 0, out _);
        Assert.Null(p.Flag);
        Assert.Null(p.OwnColours);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, p.Items[0]);
        Assert.Equal(b, p.Encode());
    }

    [Fact]
    public void Only_the_own_colours_move_on_the_screen() =>
        Assert.Equal(new byte[] { 0, 15, 64, 79 }, PorArtImage.OnScreen([0, 15, 16, 31], 64));

    [GtsfFact]
    public void Every_art_block_of_the_folder_comes_back_from_the_module()
    {
        var game = GtsfData.Open();
        var module = GoldBox.Data.Module.GameModule.OpenContent(TestImportCache.Import("gtsf-module", game.Root, importer: (g, o) => GoldBox.Data.Module.Gtsf.GtsfImporter.Import(g, o)).Dir);
        int pictures = 0, five = 0;
        foreach (var path in Directory.EnumerateFiles(game.Root, "*.DAX"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (GoldBox.Data.Module.Por.PorImporter.IsNotArt(name) || name.StartsWith("WALLDEF", StringComparison.Ordinal))
                continue;
            var dax = game.Dax(name + ".DAX")!;
            foreach (var e in dax.Entries)
            {
                Assert.Equal(dax.Decode(e), module.ArtData(name, e.Id));
                if (module.Picture(name, e.Id) is null)
                    continue;
                pictures++;
                if (module.Art(name, e.Id, PorArtChoice.Dos)!.OwnRgb is { Length: 48 })
                    five++;
            }
        }
        Assert.True(five > 250, $"{five} of {pictures} pictures bring colours");
    }
}

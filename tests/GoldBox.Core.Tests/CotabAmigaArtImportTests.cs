using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse of the Azure Bonds Amiga v1.0's art in a module (<see cref="CotabAmigaArtImport"/>, docs/module-format.md §10
/// "Curse Amiga art"): laid out as the DOS blocks, EGA colour order, banks where the DOS files differ.
/// </summary>
public class CotabAmigaArtImportTests
{
    private static (string Dir, GoldBox.Data.Module.Por.PorImportReport Report) Module() =>
        TestImportCache.Import("cotab-amiga-art", CotabAmigaArtFactAttribute.DosDir!, null,
            (game, outDir) => CotabImporter.Import(game, outDir, CotabAmigaArtFactAttribute.Dir));

    [Fact]
    public void The_EGA_order_is_the_nearest_colour_and_must_be_one_to_one()
    {
        // EGA colours themselves map to themselves.
        Assert.Equal(Enumerable.Range(0, 16), CotabAmigaArtImport.EgaOrder(IndexedPng.EgaPalette));
        var twice = (byte[])IndexedPng.EgaPalette.Clone();
        Array.Copy(twice, 0, twice, 3, 3); // colour 1 = colour 0
        Assert.Throws<FormatException>(() => CotabAmigaArtImport.EgaOrder(twice));
        // The ordered palette puts Amiga colour i at the EGA colour it stands for.
        var pal = CotabAmigaArtImport.EgaOrderedPalette(IndexedPng.EgaPalette, [.. Enumerable.Range(0, 16).Reverse()]);
        Assert.Equal(IndexedPng.EgaPalette.AsSpan(0, 3).ToArray(), pal.AsSpan(45, 3).ToArray());
    }

    [CotabAmigaArtFact]
    public void The_game_palette_stands_for_the_EGA_colours_in_the_specs_order()
    {
        var rgb = CotabAmigaArt.GamePalette(CotabAmigaArtFactAttribute.Dir!)!;
        Assert.Equal([0, 15, 4, 12, 14, 10, 9, 1, 8, 7, 13, 6, 2, 3, 5, 11], CotabAmigaArtImport.EgaOrder(rgb));
    }

    [CotabAmigaArtFact(dos: true)]
    public void The_import_writes_the_Amiga_pictures_in_DOS_shape_and_the_round_trip_holds()
    {
        var (dir, report) = Module();
        Assert.Contains(report.Notes, n => n.StartsWith("Amiga art: 478 pictures under art/amiga; 3 left to DOS", StringComparison.Ordinal));
        Assert.Contains(report.Notes, n => n.Contains("8X8D.TLB 202: its shape (20 × 8×8) is not DOS 8x8d 202's", StringComparison.Ordinal));
        var module = GameModule.Open(dir);
        var check = CotabAmigaArtImport.Check(CotabAmigaArtFactAttribute.Dir!, module);
        Assert.Empty(check.Mismatches);
        Assert.Equal(478, check.Checked["AMIGA ART"]);

        var art = module.Modules.Main.Manifest.Art!;
        Assert.Equal(["dos", "amiga"], art.Variants);
        Assert.Equal(["combatGround", "icon", "picture", "portrait", "wall"], art.Defaults.Keys.Order(StringComparer.Ordinal));
        Assert.All(art.Defaults.Values, v => Assert.Equal("amiga", v));
        Assert.Contains(report.Inputs, i => i.File == "amiga/DISKB/PIC.TLB");

        int Count(string c) => Directory.EnumerateFiles(Path.Combine(dir, "art", "amiga", c), "*.json", SearchOption.AllDirectories).Count();
        Assert.Equal(19, Count("8x8d"));
        Assert.Equal(44, Count("pic"));
        Assert.Equal(132, Count("cpic"));
        Assert.Equal(128, Count("cbody"));
        Assert.Equal(3, Count("sky"));
        Assert.False(Directory.Exists(Path.Combine(dir, "art", "amiga", "sprit")));
        Assert.False(Directory.Exists(Path.Combine(dir, "art", "amiga", "title")));
    }

    [CotabAmigaArtFact(dos: true)]
    public void Best_draws_the_Amiga_picture_laid_out_as_DOS_with_the_Amiga_colours()
    {
        var module = GameModule.Open(Module().Dir);
        var dos = module.Art("PIC1", 1, PorArtChoice.Dos)!;
        var best = module.Art("PIC1", 1, PorArtChoice.Best)!;
        Assert.Equal("dos", dos.Variant);
        Assert.Equal("amiga", best.Variant);
        Assert.True(best.DosLayout);
        Assert.True(best.LaidOutAsDos);
        Assert.Equal(dos.Frames.Count, best.Frames.Count);
        Assert.All(dos.Frames.Zip(best.Frames), p =>
        {
            Assert.Equal((p.First.Width, p.First.Height, p.First.X, p.First.Y, p.First.Items.Count, p.First.Delay),
                (p.Second.Width, p.Second.Height, p.Second.X, p.Second.Y, p.Second.Items.Count, p.Second.Delay));
        });
        // EGA order: colour 6 (brown) is the Amiga's warmer brown, colour 0 black on both.
        Assert.Equal(new byte[] { 0, 0, 0 }, best.PaletteRgb[..3]);
        Assert.Equal(new byte[] { 204, 102, 0 }, best.PaletteRgb[18..21]);

        // The wall tiles keep DOS's see-through 13 where DOS has it.
        var wd = module.Art("8X8D2", 3, PorArtChoice.Dos)!.Frames[0];
        var wa = module.Art("8X8D2", 3, PorArtChoice.Amiga)!.Frames[0];
        Assert.Equal(wd.Items.Count, wa.Items.Count);
        int holes = 0, same = 0;
        for (int k = 0; k < wd.Items.Count; k++)
            for (int i = 0; i < wd.Items[k].Length; i++)
                if (wd.Items[k][i] == 13)
                {
                    holes++;
                    if (wa.Items[k][i] == 13)
                        same++;
                }
        // Set 3's tiles are DOS's drawings but for a few redrawn pixels (re/cotab-amiga-art.md §5: 1217 of 1221 exact).
        Assert.True(holes > 0);
        Assert.InRange(same, holes * 99 / 100, holes);

        // Sprites and the title stay DOS under every setting.
        Assert.Equal("dos", module.Art("SPRIT1", 3, PorArtChoice.Amiga)?.Variant ?? "dos");
        Assert.Equal("dos", module.Art("TITLE", 1, PorArtChoice.Amiga)!.Variant);
    }

    [CotabAmigaArtFact(dos: true)]
    public void A_block_the_DOS_files_hold_twice_goes_to_the_banks_its_picture_matches()
    {
        var module = GameModule.Open(Module().Dir);
        // HEAD / BODY 49: Amiga 449 is DOS file 4's, 549 file 5's.
        Assert.Equal("HEAD.TLB", Source(module, "head", 4, 49).Container);
        Assert.Equal(449, Source(module, "head", 4, 49).Block);
        Assert.Equal(549, Source(module, "head", 5, 49).Block);
        Assert.Equal(549, Source(module, "body", 5, 49).Block);
        Assert.True(module.Art("HEAD4", 49, PorArtChoice.Best)!.DosLayout);
        // CPIC 8 and 136: the Amiga's is CPIC2's; CPIC1 keeps DOS's own picture.
        Assert.Equal("amiga", module.Art("CPIC2", 8, PorArtChoice.Best)!.Variant);
        Assert.Equal("dos", module.Art("CPIC1", 8, PorArtChoice.Best)!.Variant);
        Assert.Equal("dos", module.Art("CPIC1", 136, PorArtChoice.Amiga)!.Variant);
        // A block in one DOS file is bank 0: every bank's request finds it.
        Assert.Equal("amiga", module.Art("PIC3", 1, PorArtChoice.Best)!.Variant);
    }

    private static SourceRef Source(GameModule module, string container, int bank, int id)
    {
        var p = module.Modules.File(ArtDocument.PathOf("amiga", container, bank, id) + ".json")!;
        var doc = ModuleJson.Read<ArtDocument>(p);
        Assert.Equal("dos", doc.Layout);
        return doc.Source!;
    }
}

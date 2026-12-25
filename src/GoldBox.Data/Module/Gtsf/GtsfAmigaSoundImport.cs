using GoldBox.Core.Sound;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier Amiga v1.0's sound (docs/re/sound.md section 17): Curse's players and samples (<c>Sounds.glb</c> is
/// Curse's file byte for byte), its own three songs <c>GateWay.slb</c> and the program's note tables.
/// </summary>
public static class GtsfAmigaSoundImport
{
    /// <summary>The files read (by name, any case, up to three folders deep).</summary>
    public static readonly string[] InputFiles = [GtsfAmigaArtImport.Program, "SOUNDS.GLB", "GATEWAY.SLB"];

    /// <summary>The A4 load <c>h0:41972</c>, the table reads <c>h0:3fbb4</c> / 3fbd6 / 3fbfc / 3ff04.</summary>
    private static readonly CotabAmigaSoundImport.ProgramLayout Layout = new(GtsfAmigaArtImport.Program, 0x41972,
    [
        (-0x4672, CotabAmigaSoundImage.WaveA, 0x3FBB4, [0x48, 0x6C, 0xB9, 0x8E]),                      // pea -$4672(a4)
        (-0x4660, CotabAmigaSoundImage.WaveB, 0x3FBD6, [0x48, 0x6C, 0xB9, 0xA0]),                      // pea -$4660(a4)
        (-0x462A, CotabAmigaSoundImage.WaveC, 0x3FBFC, [0x48, 0x6C, 0xB9, 0xD6]),                      // pea -$462a(a4)
        (-0x468C, 24, 0x3FF04, [0x41, 0xEC, 0xB9, 0x74]),                                              // lea -$468c(a4),a0
    ]);

    public static CotabAmigaSoundImage Read(string amigaDir)
    {
        byte[] Need(string name) => File.ReadAllBytes(CotabAmigaSoundImport.Find(amigaDir, name)
            ?? throw new FileNotFoundException($"Gateway Amiga: {name} not found in {amigaDir}"));
        var (waves, periods) = CotabAmigaSoundImport.ProgramTables(Need(InputFiles[0]), Layout);
        var (count, songs) = CotabAmigaSoundImport.Library(Need(InputFiles[2]));
        var image = new CotabAmigaSoundImage(CotabAmigaSoundImport.Samples(Need(InputFiles[1])), count, songs, waves, periods);
        image.Validate();
        return image;
    }

    /// <summary>The module's document: Curse's, whose player plays it.</summary>
    public static CotabAmigaSoundDocument Document(string amigaDir) =>
        CotabAmigaSoundDocument.From(Read(amigaDir)) with { Source = new SourceRef { Container = "SOUNDS.GLB, GATEWAY.SLB, GateWay" } };
}

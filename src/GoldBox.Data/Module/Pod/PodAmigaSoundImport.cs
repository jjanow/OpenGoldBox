using GoldBox.Core.Sound;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Reads Pools of Darkness Amiga v1.0's sound from the player's unpacked disks (docs/re/sound.md section 12): disk 1's
/// <c>SOUNDS.GLB</c> (the samples of Curse's sample player, words 3–13), <c>pod.mx</c> (SotSB's MX player's format:
/// eight tracks, nine instruments) and, from the program <c>Pools of Darkness</c>, the hardware tone's wave and period
/// tables (<see cref="Layout"/>) and the MX player's pitch table (PoD <c>h0:4b930</c>, read by <c>h0:4b8ea</c>, SotSB's
/// <c>h0:4a9c2</c>). PoD has no song library (no <c>.SLB</c>): the sample image carries no songs. The program is checked
/// at the instructions that address the tables.
/// </summary>
public static class PodAmigaSoundImport
{
    /// <summary>The files read (by name, any case, up to three folders deep).</summary>
    public static readonly string[] InputFiles = ["Pools of Darkness", "SOUNDS.GLB", "pod.mx"];

    /// <summary>
    /// PoD's program: the A4 load <c>h0:4a4ce</c>; the hardware tone's waves read at <c>h0:470e4</c> / 47106 / 4712c
    /// and its periods at <c>h0:47434</c> (SotSB's h0:46c42 / 46c64 / 46c8a / 46f92, the A4 offsets moved by +0x46A).
    /// </summary>
    public static readonly CotabAmigaSoundImport.ProgramLayout Layout = new("Pools of Darkness", 0x4A4CE,
    [
        (-0x418E, CotabAmigaSoundImage.WaveA, 0x470E4, [0x48, 0x6C, 0xBE, 0x72]),                      // pea -$418e(a4)
        (-0x417C, CotabAmigaSoundImage.WaveB, 0x47106, [0x48, 0x6C, 0xBE, 0x84]),                      // pea -$417c(a4)
        (-0x4146, CotabAmigaSoundImage.WaveC, 0x4712C, [0x48, 0x6C, 0xBE, 0xBA]),                      // pea -$4146(a4)
        (-0x41A8, 24, 0x47434, [0x41, 0xEC, 0xBE, 0x58]),                                              // lea -$41a8(a4),a0
    ]);

    /// <summary>The pitch routine <c>h0:4b8ea</c> up to its <c>lea $4b930(pc), a0</c> (SotSB's h0:4a9c2 byte for byte).</summary>
    private static readonly byte[] ExpCode = [0x2F, 0x02, 0x32, 0x00, 0xE0, 0x49, 0xD2, 0x41, 0x41, 0xFA, 0x00, 0x3C];
    private const int ExpCodeAt = 0x4B8EA, ExpTableAt = 0x4B930;

    public static (CotabAmigaSoundImage Samples, SotsbMxImage Music) Read(string amigaDir)
    {
        string Need(string name) => CotabAmigaSoundImport.Find(amigaDir, name)
            ?? throw new FileNotFoundException($"PoD Amiga: {name} not found in {amigaDir}");
        byte[] program = File.ReadAllBytes(Need("Pools of Darkness"));
        var (waves, periods) = CotabAmigaSoundImport.ProgramTables(program, Layout);
        var samples = new CotabAmigaSoundImage(CotabAmigaSoundImport.Samples(File.ReadAllBytes(Need("SOUNDS.GLB"))), 0,
            [0, 0], waves, periods);
        samples.Validate();
        var music = SotsbAmigaSoundImport.Mx(File.ReadAllBytes(Need("pod.mx")), ExpTable(program));
        music.Validate();
        return (samples, music);
    }

    /// <summary>The 257 words at <c>h0:4b930</c>, after checking the routine that reads them.</summary>
    public static ushort[] ExpTable(byte[] program)
    {
        var hunks = AmigaHunks.Parse(program);
        if (hunks.Count < 1 || hunks[0].Type != AmigaHunks.Code || hunks[0].DataOffset is not { } code
            || ExpTableAt + 2 * 257 > hunks[0].Size
            || !program.AsSpan(code + ExpCodeAt, ExpCode.Length).SequenceEqual(ExpCode))
            throw new FormatException("Pools of Darkness: not the Amiga v1.0 program (the MX player's pitch routine h0:4b8ea)");
        var t = new ushort[257];
        for (int i = 0; i < t.Length; i++)
            t[i] = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(program.AsSpan(code + ExpTableAt + 2 * i));
        return t;
    }

    /// <summary>Writes <c>audio/amiga/pod-sound.json</c> into <paramref name="moduleRoot"/>.</summary>
    public static string Import(string amigaDir, string moduleRoot)
    {
        var (samples, music) = Read(amigaDir);
        var doc = SotsbAmigaSoundDocument.From(samples, music) with
        {
            Driver = SotsbAmigaSoundDocument.DriverPod10,
            Source = new SourceRef { Container = "SOUNDS.GLB, pod.mx, Pools of Darkness" },
        };
        var path = Path.Combine(moduleRoot, SotsbAmigaSoundDocument.PodRelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, doc);
        return SotsbAmigaSoundDocument.PodRelativePath;
    }
}

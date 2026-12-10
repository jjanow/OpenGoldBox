using System.Buffers.Binary;
using GoldBox.Core.Sound;
using GoldBox.Data.Dax;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Reads Curse of the Azure Bonds Amiga v1.0's sound data from the player's unpacked disks (docs/re/sound.md §8):
/// <c>SOUNDS.GLB</c> (disk A's <c>DISKA</c>), <c>CURSE.SLB</c> and, from the program <c>Curse</c>, the waveforms and
/// the period table its note routine reads. The program is checked at the instructions that address them.
/// </summary>
public static class CotabAmigaSoundImport
{
    /// <summary>The files read (by name, any case, up to three folders deep).</summary>
    public static readonly string[] InputFiles = ["Curse", "SOUNDS.GLB", "CURSE.SLB"];

    /// <summary>The data hunk's A4 offset: the start-up's <c>lea h1+0x7FFE, a4</c>.</summary>
    private const int A4 = 0x7FFE;

    /// <summary>
    /// Where a program keeps the note routine's tables (the waveforms A, B, C and the period table, as A4
    /// displacements) with the instruction that addresses each (hunk 0 offset, bytes), and its start-up's A4 load
    /// (<c>lea $00007FFE, a4</c> before relocation). SotSB's program carries Curse's tables (s160).
    /// </summary>
    public sealed record ProgramLayout(string Program, int A4LoadAt, (int Disp, int Length, int Code, byte[] Bytes)[] Tables);

    /// <summary>Curse's <c>Curse</c>: the A4 load <c>h0:43c50</c>, the table reads <c>h0:422c6</c> / 422ec / 4230e / 4261c.</summary>
    public static readonly ProgramLayout Cotab = new("Curse", 0x43C50,
    [
        (-0x50E0, CotabAmigaSoundImage.WaveA, 0x422C6, [0x48, 0x6C, 0xAF, 0x20]),                      // pea -$50e0(a4)
        (-0x50CE, CotabAmigaSoundImage.WaveB, 0x422EC, [0x48, 0x6C, 0xAF, 0x32]),                      // pea -$50ce(a4)
        (-0x5098, CotabAmigaSoundImage.WaveC, 0x4230E, [0x48, 0x6C, 0xAF, 0x68]),                      // pea -$5098(a4)
        (-0x50FA, 24, 0x4261C, [0x41, 0xEC, 0xAF, 0x06]),                                              // lea -$50fa(a4),a0
    ]);

    /// <summary>SotSB's <c>Secret</c>: the A4 load <c>h0:49502</c>, the table reads <c>h0:46c42</c> / 46c64 / 46c8a / 46f92.</summary>
    public static readonly ProgramLayout Sotsb = new("Secret", 0x49502,
    [
        (-0x45F8, CotabAmigaSoundImage.WaveA, 0x46C42, [0x48, 0x6C, 0xBA, 0x08]),                      // pea -$45f8(a4)
        (-0x45E6, CotabAmigaSoundImage.WaveB, 0x46C64, [0x48, 0x6C, 0xBA, 0x1A]),                      // pea -$45e6(a4)
        (-0x45B0, CotabAmigaSoundImage.WaveC, 0x46C8A, [0x48, 0x6C, 0xBA, 0x50]),                      // pea -$45b0(a4)
        (-0x4612, 24, 0x46F92, [0x41, 0xEC, 0xB9, 0xEE]),                                              // lea -$4612(a4),a0
    ]);

    private static readonly byte[] A4Load = [0x49, 0xF9, 0x00, 0x00, 0x7F, 0xFE];

    /// <summary>The paths of the three inputs in <paramref name="dir"/>, or null for a missing one.</summary>
    public static string? Find(string dir, string name) =>
        Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive })
                .Where(p => string.Equals(Path.GetFileName(p), name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Length).FirstOrDefault()
            : null;

    /// <summary>Reads the image from <paramref name="amigaDir"/>; a missing file or another program fails.</summary>
    public static CotabAmigaSoundImage Read(string amigaDir)
    {
        string Need(string name) => Find(amigaDir, name)
            ?? throw new FileNotFoundException($"Curse Amiga: {name} not found in {amigaDir}");
        var image = FromFiles(File.ReadAllBytes(Need("Curse")), File.ReadAllBytes(Need("SOUNDS.GLB")),
            File.ReadAllBytes(Need("CURSE.SLB")));
        image.Validate();
        return image;
    }

    public static CotabAmigaSoundImage FromFiles(byte[] program, byte[] sounds, byte[] library)
    {
        var (waves, periods) = ProgramTables(program);
        var (count, songs) = Library(library);
        return new CotabAmigaSoundImage(Samples(sounds), count, songs, waves, periods);
    }

    /// <summary>
    /// <c>SOUNDS.GLB</c>: "GLIB", the size, a word count at 8, the type "DIG8" at 12, count + 1 offsets at 16; each entry
    /// a rate word, a length long and that many signed bytes (docs/re/sound.md §8.2).
    /// </summary>
    public static IReadOnlyList<CotabAmigaSample> Samples(ReadOnlySpan<byte> d)
    {
        if (d.Length < 16 || !d[..4].SequenceEqual("GLIB"u8) || !d[12..16].SequenceEqual("DIG8"u8))
            throw new FormatException("SOUNDS.GLB: not a GLIB of DIG8 sounds");
        int n = BinaryPrimitives.ReadUInt16BigEndian(d[8..]);
        var list = new List<CotabAmigaSample>();
        for (int i = 0; i < n; i++)
        {
            int o = (int)BinaryPrimitives.ReadUInt32BigEndian(d[(16 + 4 * i)..]);
            if (o + 6 > d.Length)
                throw new FormatException($"SOUNDS.GLB: entry {i} past the end");
            int rate = BinaryPrimitives.ReadUInt16BigEndian(d[o..]);
            int len = (int)BinaryPrimitives.ReadUInt32BigEndian(d[(o + 2)..]);
            if (o + 6 + len > d.Length)
                throw new FormatException($"SOUNDS.GLB: entry {i}'s samples past the end");
            list.Add(new CotabAmigaSample(rate, System.Runtime.InteropServices.MemoryMarshal.Cast<byte, sbyte>(d.Slice(o + 6, len)).ToArray()));
        }
        return list;
    }

    /// <summary><c>CURSE.SLB</c>: "SLBR", the size, the song count byte at 8; the rest from 10 is the library (<c>h0:3a9b6</c>).</summary>
    public static (int Count, byte[] Songs) Library(ReadOnlySpan<byte> d)
    {
        if (d.Length < 10 || !d[..4].SequenceEqual("SLBR"u8))
            throw new FormatException("CURSE.SLB: not a song library");
        int count = d[8];
        int table = 2 * (count + 1);
        if (d.Length < 10 + table)
            throw new FormatException("CURSE.SLB: no offset table");
        int size = BinaryPrimitives.ReadUInt16BigEndian(d[(10 + 2 * count)..]);
        if (10 + table + size > d.Length)
            throw new FormatException("CURSE.SLB: the songs run past the file");
        return (count, d.Slice(10, table + size).ToArray());
    }

    /// <summary>The waveforms and period table from the data hunk, after checking the code that addresses them.</summary>
    public static (sbyte[][] Waves, ushort[] Periods) ProgramTables(byte[] program) => ProgramTables(program, Cotab);

    /// <summary>The waveforms and period table of <paramref name="layout"/>'s program, after checking its code.</summary>
    public static (sbyte[][] Waves, ushort[] Periods) ProgramTables(byte[] program, ProgramLayout layout)
    {
        string name = layout.Program;
        var hunks = AmigaHunks.Parse(program);
        if (hunks.Count < 2 || hunks[0].Type != AmigaHunks.Code || hunks[1].Type != AmigaHunks.Data
            || hunks[0].DataOffset is not { } code || hunks[1].DataOffset is not { } data)
            throw new FormatException($"{name}: not the Amiga v1.0 program (hunks)");
        bool At(int offset, byte[] bytes) =>
            offset + bytes.Length <= hunks[0].Size && program.AsSpan(code + offset, bytes.Length).SequenceEqual(bytes);
        if (!At(layout.A4LoadAt, A4Load))
            throw new FormatException($"{name}: not the Amiga v1.0 program (the A4 load)");
        var waves = new sbyte[3][];
        ushort[]? periods = null;
        for (int i = 0; i < layout.Tables.Length; i++)
        {
            var (disp, length, at, bytes) = layout.Tables[i];
            if (!At(at, bytes))
                throw new FormatException($"{name}: not the Amiga v1.0 program (the table read at 0x{at:X})");
            int o = data + A4 + disp;
            if (A4 + disp + length > hunks[1].Size)
                throw new FormatException($"{name}: a sound table lies outside the data hunk");
            if (i < 3)
                waves[i] = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, sbyte>(program.AsSpan(o, length)).ToArray();
            else
                periods = Enumerable.Range(0, 12).Select(k => BinaryPrimitives.ReadUInt16BigEndian(program.AsSpan(o + 2 * k))).ToArray();
        }
        return (waves, periods!);
    }
}

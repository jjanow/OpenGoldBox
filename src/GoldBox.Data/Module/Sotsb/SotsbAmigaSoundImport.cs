using System.Buffers.Binary;
using System.Runtime.InteropServices;
using GoldBox.Core.Sound;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Reads Secret of the Silver Blades Amiga v1.0's sound from the player's unpacked disks (docs/re/sound.md §10): disk 1's
/// <c>sounds.glb</c> (Curse's samples, byte for byte), <c>SECRET.SLB</c> (Curse's song library format, one song) and,
/// from the program <c>Secret</c>, the note routine's tables Curse's player reads (<see cref="CotabAmigaSoundImport.Sotsb"/>);
/// <c>SECRET.MX</c> (the MX player's tracks and instruments) and the MX player's pitch table (<c>h0:4aa08</c>). The
/// program is checked at the instructions that address them.
/// </summary>
public static class SotsbAmigaSoundImport
{
    /// <summary>The files read (by name, any case, up to three folders deep).</summary>
    public static readonly string[] InputFiles = ["Secret", "sounds.glb", "SECRET.SLB", "SECRET.MX"];

    /// <summary>The pitch routine <c>h0:4a9c2</c> up to its <c>lea $4aa08(pc), a0</c>.</summary>
    private static readonly byte[] ExpCode = [0x2F, 0x02, 0x32, 0x00, 0xE0, 0x49, 0xD2, 0x41, 0x41, 0xFA, 0x00, 0x3C];
    private const int ExpCodeAt = 0x4A9C2, ExpTableAt = 0x4AA08;

    public static (CotabAmigaSoundImage Samples, SotsbMxImage Music) Read(string amigaDir)
    {
        string Need(string name) => CotabAmigaSoundImport.Find(amigaDir, name)
            ?? throw new FileNotFoundException($"SotSB Amiga: {name} not found in {amigaDir}");
        byte[] program = File.ReadAllBytes(Need("Secret"));
        var (waves, periods) = CotabAmigaSoundImport.ProgramTables(program, CotabAmigaSoundImport.Sotsb);
        var (count, songs) = CotabAmigaSoundImport.Library(File.ReadAllBytes(Need("SECRET.SLB")));
        var samples = new CotabAmigaSoundImage(CotabAmigaSoundImport.Samples(File.ReadAllBytes(Need("sounds.glb"))), count,
            songs, waves, periods);
        samples.Validate();
        var music = Mx(File.ReadAllBytes(Need("SECRET.MX")), ExpTable(program));
        music.Validate();
        return (samples, music);
    }

    /// <summary>The 257 words at <c>h0:4aa08</c>, after checking the routine that reads them.</summary>
    public static ushort[] ExpTable(byte[] program)
    {
        var hunks = AmigaHunks.Parse(program);
        if (hunks.Count < 1 || hunks[0].Type != AmigaHunks.Code || hunks[0].DataOffset is not { } code
            || ExpTableAt + 2 * 257 > hunks[0].Size
            || !program.AsSpan(code + ExpCodeAt, ExpCode.Length).SequenceEqual(ExpCode))
            throw new FormatException("Secret: not the Amiga v1.0 program (the MX player's pitch routine h0:4a9c2)");
        var t = new ushort[257];
        for (int i = 0; i < t.Length; i++)
            t[i] = BinaryPrimitives.ReadUInt16BigEndian(program.AsSpan(code + ExpTableAt + 2 * i));
        return t;
    }

    /// <summary>
    /// <c>SECRET.MX</c> as the load <c>h0:4c094</c> reads it (docs/re/sound.md §10.2): "MXTX", the tempo word, the flags
    /// word (bit 15: 0x100 bytes skipped), the track count, each track's event count (a long) and its 6-byte events;
    /// the instrument count, each instrument's 20-byte header (slot, fine, level, block count, the two lengths, the
    /// attack and release pair counts), its two envelope tables (4 bytes a pair) and its blocks (the lengths doubled
    /// after each).
    /// </summary>
    public static SotsbMxImage Mx(ReadOnlySpan<byte> d, ushort[] expTable)
    {
        int p = 0;
        ReadOnlySpan<byte> Take(ReadOnlySpan<byte> all, int n)
        {
            if (n < 0 || p + n > all.Length)
                throw new FormatException("SECRET.MX: runs past its end");
            var s = all.Slice(p, n);
            p += n;
            return s;
        }
        if (d.Length < 10 || !d[..4].SequenceEqual("MXTX"u8))
            throw new FormatException("SECRET.MX: not an MXTX file");
        p = 4;
        int tempo = BinaryPrimitives.ReadUInt16BigEndian(Take(d, 2));
        int flags = BinaryPrimitives.ReadUInt16BigEndian(Take(d, 2));
        if ((flags & 0x8000) != 0)
            Take(d, 0x100);
        int count = BinaryPrimitives.ReadUInt16BigEndian(Take(d, 2));
        var tracks = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            long events = BinaryPrimitives.ReadUInt32BigEndian(Take(d, 4));
            tracks[i] = Take(d, checked((int)(events * 6))).ToArray();
        }
        int n = BinaryPrimitives.ReadUInt16BigEndian(Take(d, 2));
        var instruments = new List<SotsbMxInstrument>();
        for (int i = 0; i < n; i++)
        {
            var h = Take(d, 20);
            int slot = BinaryPrimitives.ReadUInt16BigEndian(h);
            short fine = BinaryPrimitives.ReadInt16BigEndian(h[2..]);
            ushort level = BinaryPrimitives.ReadUInt16BigEndian(h[4..]);
            int blocks = BinaryPrimitives.ReadUInt16BigEndian(h[6..]);
            long la = BinaryPrimitives.ReadUInt32BigEndian(h[8..]), lb = BinaryPrimitives.ReadUInt32BigEndian(h[12..]);
            int n1 = BinaryPrimitives.ReadUInt16BigEndian(h[16..]), n2 = BinaryPrimitives.ReadUInt16BigEndian(h[18..]);
            ushort[] Words(ReadOnlySpan<byte> s)
            {
                var w = new ushort[s.Length / 2];
                for (int k = 0; k < w.Length; k++)
                    w[k] = BinaryPrimitives.ReadUInt16BigEndian(s[(2 * k)..]);
                return w;
            }
            var attack = Words(Take(d, 4 * n1));
            var release = Words(Take(d, 4 * n2));
            var list = new SotsbMxBlock[blocks];
            for (int k = 0; k < blocks; k++)
            {
                var data = MemoryMarshal.Cast<byte, sbyte>(Take(d, checked((int)(la + lb)))).ToArray();
                list[k] = new SotsbMxBlock((int)la, (int)lb, data);
                la *= 2;
                lb *= 2;
            }
            instruments.Add(new SotsbMxInstrument(slot, fine, level, attack, release, list));
        }
        return new SotsbMxImage(tempo, flags, tracks, instruments, expTable);
    }
}

using GoldBox.Data.Dax;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// <c>audio/dos/podSound.json</c>: PoD DOS's sound data as imported (docs/re/sound.md section 11): MUSIC.DAX's blocks
/// (0 the music driver, the same bytes as SOUND.COM, kept for the round trip; 1..8 the songs, <c>GLBR</c> part files,
/// written as they are) and ZOUNDS.DAX's digitised effects (blocks 1..11; every byte stored + 0x80, written back as the
/// IFF <c>8SVX</c> files they are, or as signed 8-bit samples when a block has no header). Every block's bytes come back
/// with <see cref="PodSound.Restore"/>. Nothing plays them yet (presentation, not chased: s193).
/// </summary>
public sealed record PodSoundDocument
{
    public const string RelativePath = "audio/dos/podSound.json";
    /// <summary>MUSIC.DAX block 0 (format <c>com</c>), or null.</summary>
    public PodSoundFile? Driver { get; init; }
    public List<PodSoundFile> Songs { get; init; } = [];
    public List<PodSoundFile> Effects { get; init; } = [];
}

/// <summary>One imported block: its source, the module file and its format (<c>com</c>, <c>glbr</c>: the block's bytes;
/// <c>8svx</c>, <c>pcm-s8</c>: the block's bytes XOR 0x80).</summary>
public sealed record PodSoundFile
{
    public required string Container { get; init; }
    public required int Block { get; init; }
    public required string File { get; init; }
    public required string Format { get; init; }
    public required int Bytes { get; init; }
    /// <summary>The rate the program plays the block at (Gateway's table); null: Pools' one rate.</summary>
    public int? Rate { get; init; }
}

/// <summary>PoD DOS's music and effects data (raw blocks; docs/re/sound.md section 11).</summary>
public static class PodSound
{
    /// <summary>MUSIC.DAX block 0: the music driver (the same bytes as SOUND.COM).</summary>
    public const int DriverBlock = 0;

    /// <summary>The ZOUNDS.DAX byte transform: each stored byte is the file's byte + 0x80 (mod 256).</summary>
    public static byte[] Unbias(byte[] b) => [.. b.Select(x => (byte)(x ^ 0x80))];

    /// <summary>Whether <paramref name="b"/> is an IFF <c>FORM</c> of type <c>8SVX</c> whose length fits the block.</summary>
    public static bool Is8Svx(byte[] b) =>
        b.Length >= 12 && b[0] == 'F' && b[1] == 'O' && b[2] == 'R' && b[3] == 'M' && b[8] == '8' && b[9] == 'S' && b[10] == 'V'
        && b[11] == 'X' && System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(4)) + 8 <= b.Length;

    /// <summary>The DAX block's bytes from a module file's (<paramref name="f"/>'s format).</summary>
    public static byte[] Restore(PodSoundFile f, byte[] file) => f.Format is "8svx" or "pcm-s8" ? Unbias(file) : file;

    internal static void Import(string gameDir, string moduleDir, PodProgramImportResult result, Func<string, string> output,
        Func<int, int?>? rate = null)
    {
        string? Find(string name) => Directory.Exists(gameDir)
            ? Directory.EnumerateFiles(gameDir).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
            : null;
        PodSoundFile? driver = null;
        var songs = new List<PodSoundFile>();
        var effects = new List<PodSoundFile>();
        if (Find("MUSIC.DAX") is { } music)
        {
            result.Read.Add("MUSIC.DAX");
            var dax = DaxFile.Open(music);
            if (dax.Entries.FirstOrDefault(e => e.Id == DriverBlock) is { } d)
            {
                var b = dax.Decode(d);
                const string rel = "audio/dos/music/driver0.com";
                File.WriteAllBytes(output(rel), b);
                driver = new PodSoundFile { Container = "MUSIC.DAX", Block = d.Id, File = rel, Format = "com", Bytes = b.Length };
            }
            foreach (var e in dax.Entries.Where(e => e.Id != DriverBlock).OrderBy(e => e.Id))
            {
                var b = dax.Decode(e);
                var rel = $"audio/dos/music/song{e.Id}.glbr";
                File.WriteAllBytes(output(rel), b);
                songs.Add(new PodSoundFile { Container = "MUSIC.DAX", Block = e.Id, File = rel, Format = "glbr", Bytes = b.Length });
                if (b.Length < 4 || b[0] != 'G' || b[1] != 'L' || b[2] != 'B' || b[3] != 'R')
                    result.Notes.Add($"MUSIC.DAX block {e.Id}: no GLBR header");
            }
        }
        else
            result.Notes.Add("no MUSIC.DAX: no songs");
        if (Find("ZOUNDS.DAX") is { } zounds)
        {
            result.Read.Add("ZOUNDS.DAX");
            var dax = DaxFile.Open(zounds);
            foreach (var e in dax.Entries.OrderBy(e => e.Id))
            {
                var b = Unbias(dax.Decode(e));
                bool iff = Is8Svx(b);
                var rel = $"audio/dos/effects/effect{e.Id}.{(iff ? "8svx" : "raw")}";
                File.WriteAllBytes(output(rel), b);
                effects.Add(new PodSoundFile
                    { Container = "ZOUNDS.DAX", Block = e.Id, File = rel, Format = iff ? "8svx" : "pcm-s8", Bytes = b.Length, Rate = rate?.Invoke(e.Id) });
            }
        }
        else
            result.Notes.Add("no ZOUNDS.DAX: no effects");
        if (driver is not null || songs.Count + effects.Count > 0)
            ModuleJson.Write(output(PodSoundDocument.RelativePath), new PodSoundDocument { Driver = driver, Songs = songs, Effects = effects });
    }
}

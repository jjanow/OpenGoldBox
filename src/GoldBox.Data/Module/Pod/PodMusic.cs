using GoldBox.Core.Sound;
using GoldBox.Data.Dax;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness's music (docs/re/sound.md section 11.2): its driver (MUSIC.DAX block 0, the same bytes as
/// <c>SOUND.COM</c>) is another build of SotSB's title-music driver, played by <see cref="SotsbMusicDriver"/> with
/// <see cref="PodMusicCode"/>; each song is its own <c>GLBR</c> file (blocks 1..8). The driver's tables and constants
/// are found by its own code (PoD addresses: CS offsets, block offset = CS − 0x100), as <c>SotsbSound.MusicFrom</c>
/// finds SotSB's.
/// </summary>
public static class PodMusic
{
    private const int X = -1;

    private static readonly (string Name, int[] Code, int[] Operands)[] Code =
    [
        // PoD CS:0105 entry: mov ax,cs; add ax,DSPARA; mov ds,ax
        ("data segment", [0x8C, 0xC8, 0x05, X, X, 0x8E, 0xD8], [3]),
        // PoD CS:266E (the Tandy's note, CS:2569 case 1, after its cmp of the voice with 3: Gateway's build has it in di): mov ax,[bp+6]; mov bx,12; cwd;
        // idiv bx; shl dx,1; mov bx,dx; mov si,[bx+TANDY]; jmp; ... mov si,[bx+SPEAKER]
        ("pitches", [0x8B, 0x46, 0x06, 0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0xD1, 0xE2,
            0x8B, 0xDA, 0x8B, 0xB7, X, X, 0xEB, 0x11, 0x8B, 0x46, 0x06, 0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0xD1, 0xE2,
            0x8B, 0xDA, 0x8B, 0xB7, X, X], [15, 34]),
        // PoD CS:065D (duration): mov si,WHOLE; mov cl,[bp+4]; and cl,7; shr si,cl
        ("whole note", [0xBE, X, X, 0x8A, 0x4E, 0x04, 0x80, 0xE1, 0x07, 0xD3, 0xEE], [1]),
        // PoD CS:033F: push bp; mov bp,sp; mov ax,TICKS; jmp $+2; pop bp; ret
        ("tempo ticks", [0x55, 0x8B, 0xEC, 0xB8, X, X, 0xEB, 0x00, 0x5D, 0xC3], [4]),
        // PoD CS:064C: call 033F; mov bx,STEP; cwd; idiv bx; push ax
        ("tempo step", [0xE8, X, X, 0xBB, X, X, 0x99, 0xF7, 0xFB, 0x50], [4]),
        // PoD CS:0304: mov dx,43h; mov al,36h; out dx,al; mov dx,40h; mov al,LO; out dx,al; mov dx,40h; mov al,HI
        ("timer", [0xBA, 0x43, 0x00, 0xB0, 0x36, 0xEE, 0xBA, 0x40, 0x00, 0xB0, X, 0xEE, 0xBA, 0x40, 0x00, 0xB0, X, 0xEE], [10, 16]),
        // PoD CS:03A0 (function 0): add dx,LIBRARY; adc ax,0
        ("song library", [0x81, 0xC2, X, X, 0x15, 0x00, 0x00], [2]),
    ];

    // The AdLib output's tables (SotSB's, read by PoD's code; optional: without them PoD has no AdLib).
    private static readonly (string Name, int[] Code, int[] Operands)[] AdLibCode =
    [
        // PoD CS:10EE: cmp byte [MELODIC],0; jz; mov al,[si+SLOTS]; jmp; jmp; mov al,[si+SLOTS+9]; jmp
        ("slots", [0x80, 0x3E, X, X, 0x00, 0x74, 0x08, 0x8A, 0x84, X, X, 0xEB, 0x08, 0xEB, 0x06, 0x8A, 0x84, X, X, 0xEB, 0x00],
            [2, 9, 17]),
        // PoD CS:14E6: mov bx,[bp-8]; shl bx,1; mov ax,[bx+FNUMS]; mov bx,[bp-8]; shl bx,1; push ax; mov ax,[bx+STEPS];
        // imul word [bp+0Ah]
        ("F-numbers", [0x8B, 0x5E, 0xF8, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x8B, 0x5E, 0xF8, 0xD1, 0xE3, 0x50, 0x8B, 0x87, X, X,
            0xF7, 0x6E, 0x0A], [7, 17]),
        // PoD CS:12AE: mov bx,si; shl bx,1; mov ax,[bx+OPERATORS]; add ax,0E0h (si = 1..18: SotSB's table from its
        // second word)
        ("operators", [0x8B, 0xDE, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x05, 0xE0, 0x00], [6]),
    ];

    private static SotsbAdLibTables? AdLibFrom(byte[] driver, int ds)
    {
        var w = new List<int[]>();
        foreach (var (_, code, operands) in AdLibCode)
        {
            int at = Find(driver, code);
            if (at < 0)
                return null;
            w.Add([.. operands.Select(o => driver[at + o] | driver[at + o + 1] << 8)]);
        }
        if (w[0][2] != w[0][1] + 9)
            return null;
        int ops = w[2][0] + 2;
        bool InRange(int offset, int size) => ds + offset >= 0 && ds + offset + size <= driver.Length;
        if (!InRange(w[0][0], 1) || !InRange(w[0][1], 18) || !InRange(w[1][0], 24) || !InRange(w[1][1], 24) || !InRange(ops, 36))
            return null;
        int[] Words(int offset, int n) =>
            [.. Enumerable.Range(0, n).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
        var tables = new SotsbAdLibTables(Words(w[1][0], 12), Words(w[1][1], 12), driver.AsSpan(ds + w[0][1], 18).ToArray(),
            Words(ops, 18), driver[ds + w[0][0]] != 0);
        try
        {
            tables.Validate();
        }
        catch (FormatException)
        {
            return null;
        }
        return tables;
    }

    // The cards' tables (SotSB's, at the same DS offsets in v1.10, read by PoD's code; each optional).
    // PoD CS:1E7B: mov bx,0Ch; cwd; idiv bx; shl dx,1; mov bx,dx; mov ax,[bx+FREQS]; mov [bp-6],ax; mov ax,[bp+4]; mov dx,6; mul
    private static readonly int[] CmsFreqCode = [0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0xD1, 0xE2, 0x8B, 0xDA, 0x8B, 0x87, X, X,
        0x89, 0x46, 0xFA, 0x8B, 0x46, 0x04, 0xBA, 0x06, 0x00, 0xF7];
    // PoD CS:1E96: mov al,[bx+...]; cbw; mov bx,[bp+4]; shl bx,1; imul word [bx+STEPS]
    private static readonly int[] CmsStepCode = [0x8A, 0x87, X, X, 0x98, 0x8B, 0x5E, 0x04, 0xD1, 0xE3, 0xF7, 0xAF, X, X];
    // PoD CS:1940: mov bx,[bp-4]; shl bx,1; mov ax,[bx+FREQS]; mov cl,[bp-2]; shl ax,cl
    private static readonly int[] SidCode = [0x8B, 0x5E, 0xFC, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x8A, 0x4E, 0xFE, 0xD3, 0xE0];
    // PoD CS:0E1A: mov bx,0Ch; cwd; idiv bx; shl dx,1; mov bx,dx; mov ax,[bx+PERIODS]; push ax; mov ax,[bp+6]; mov bx,0Ch;
    // cwd; idiv bx; add al,0FEh
    private static readonly int[] CovoxCode = [0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0xD1, 0xE2, 0x8B, 0xDA, 0x8B, 0x87, X, X,
        0x50, 0x8B, 0x46, 0x06, 0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0x04, 0xFE];

    private static int[]? TableAt(byte[] driver, int ds, int[] code, int operand)
    {
        int at = Find(driver, code);
        if (at < 0)
            return null;
        int offset = driver[at + operand] | driver[at + operand + 1] << 8;
        return ds + offset < 0 || ds + offset + 24 > driver.Length ? null
            : [.. Enumerable.Range(0, 12).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
    }

    internal static int Find(byte[] code, int[] pattern)
    {
        for (int i = 0; i + pattern.Length <= code.Length; i++)
        {
            int k = 0;
            while (k < pattern.Length && (pattern[k] < 0 || code[i + k] == pattern[k]))
                k++;
            if (k == pattern.Length)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// The image of one song: <paramref name="song"/> (a MUSIC.DAX song block, <c>GLBR</c> then <c>SLBR</c>) with the
    /// tables and constants of <paramref name="driver"/> (block 0). Null when a piece is not found.
    /// </summary>
    public static SotsbMusicImage? MusicFrom(byte[] driver, byte[] song)
    {
        var w = new List<int[]>();
        foreach (var (_, code, operands) in Code)
        {
            int at = Find(driver, code);
            if (at < 0)
                return null;
            w.Add([.. operands.Select(o => driver[at + o] | (code[o + 1] < 0 ? driver[at + o + 1] << 8 : 0))]);
        }
        int ds = w[0][0] * 16 - 0x100;
        int[]? Table(int offset) => ds + offset < 0 || ds + offset + 24 > driver.Length ? null
            : [.. Enumerable.Range(0, 12).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
        int library = w[6][0];
        if (Table(w[1][1]) is not { } speaker || Table(w[1][0]) is not { } tandy || song.Length < 12
            || !song.AsSpan(0, 4).SequenceEqual("GLBR"u8) || library + 10 > song.Length
            || !song.AsSpan(library, 4).SequenceEqual("SLBR"u8))
            return null;
        var pod = new PodMusicCode(w[3][0], w[4][0]);
        var image = new SotsbMusicImage(song, library, speaker, tandy, w[2][0], pod.TempoTicks / Math.Max(1, pod.TempoStep),
            w[5][0] | w[5][1] << 8, AdLibFrom(driver, ds),
            TableAt(driver, ds, CmsFreqCode, 12) is { } cf && TableAt(driver, ds, CmsStepCode, 12) is { } cs ? new SotsbCmsTables(cf, cs) : null,
            TableAt(driver, ds, SidCode, 7) is { } sf ? new SotsbSidTables(sf) : null,
            TableAt(driver, ds, CovoxCode, 12) is { } cp ? new SotsbCovoxTables(cp) : null, pod);
        try
        {
            image.Validate();
        }
        catch (FormatException)
        {
            return null;
        }
        return image;
    }

    /// <summary>The image of song block <paramref name="block"/> (1..8) of <c>MUSIC.DAX</c> in <paramref name="gameDir"/>.</summary>
    public static SotsbMusicImage? FromGame(string gameDir, int block)
    {
        var file = Directory.EnumerateFiles(gameDir)
            .FirstOrDefault(f => Path.GetFileName(f).Equals("MUSIC.DAX", StringComparison.OrdinalIgnoreCase));
        if (file is null)
            return null;
        var dax = DaxFile.Open(file);
        return dax.Block(PodSound.DriverBlock) is { } d && dax.Block(block) is { } s ? MusicFrom(d, s) : null;
    }

    /// <summary>
    /// The image of song <paramref name="block"/> from an imported module (<c>audio/dos/podSound.json</c>: the
    /// driver <c>driver0.com</c> and <c>songN.glbr</c>, stored as the DAX blocks). Null when missing or not read.
    /// </summary>
    public static SotsbMusicImage? FromModule(string moduleDir, int block)
    {
        var doc = Document(moduleDir);
        if (doc?.Driver is not { } d || doc.Songs.FirstOrDefault(f => f.Block == block) is not { } s)
            return null;
        return MusicFrom(File.ReadAllBytes(PathOf(moduleDir, d.File)), File.ReadAllBytes(PathOf(moduleDir, s.File)));
    }

    /// <summary>
    /// The PoD effect <paramref name="effect"/> (2..12: ZOUNDS.DAX block effect − 1, PoD root:6c90) from an imported
    /// module: the stored file (unbiased) made the DAX block again (<see cref="PodSound.Restore"/>), then
    /// <see cref="PodEffect.From"/>. Null for other numbers or a missing file.
    /// </summary>
    public static PodEffect? EffectFromModule(string moduleDir, int effect)
    {
        return effect is < 2 or > 12 ? null : BlockFromModule(moduleDir, effect - 1)?.Effect;
    }

    /// <summary>ZOUNDS.DAX block <paramref name="block"/> from an imported module, with the rate stored for it; null when missing.</summary>
    public static (PodEffect Effect, int? Rate)? BlockFromModule(string moduleDir, int block)
    {
        if (Document(moduleDir)?.Effects.FirstOrDefault(f => f.Block == block) is not { } e)
            return null;
        var path = PathOf(moduleDir, e.File);
        return File.Exists(path) ? (PodEffect.From(PodSound.Restore(e, File.ReadAllBytes(path))), e.Rate) : null;
    }

    private static PodSoundDocument? Document(string moduleDir)
    {
        var path = PathOf(moduleDir, PodSoundDocument.RelativePath);
        return File.Exists(path) ? ModuleJson.Read<PodSoundDocument>(path) : null;
    }

    private static string PathOf(string moduleDir, string rel) => Path.Combine(moduleDir, rel.Replace('/', Path.DirectorySeparatorChar));
}

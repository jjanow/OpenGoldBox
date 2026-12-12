using GoldBox.Core.Sound;
using GoldBox.Data.Por;
using GoldBox.Data.Dax;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades' sound effects from the player's START.EXE (docs/re/sound.md section 9): PoR's PC-speaker /
/// Tandy driver with SotSB's own tunes, found by the same code (<see cref="PorSoundDriver"/>; in v1.3 its data starts
/// at CS:0118 of segment 0x07E4), and the cue table found by its shape in the data segment (DS:19C4 in v1.3). The sound
/// unit around the driver is Curse's (timer resident, no auto-stop), so the sound carries
/// <see cref="PcSoundCommandUnit.Cotab13"/>. The title music in <c>SOUND.DAX</c> (its own driver) is read by <see cref="MusicFrom"/>.
/// Nothing from the program is in our code.
/// </summary>
public static class SotsbSound
{
    /// <summary>The driver, the cue table's data-segment offset and its words, or null when either is missing.</summary>
    public static (PorSound Sound, int CueTable)? FromProgram(byte[] startExe)
    {
        var (image, cs, ip) = PorProgram.LoadImage(startExe);
        if (PorSoundDriver.Read(image) is not { } driver || PorProgram.FindDataSegment(image, cs, ip) is not { } ds)
            return null;
        var dseg = image.AsSpan(ds);
        if (PorSoundDriver.CueTable(dseg) is not { } at || PorSound.CueWordsAt(dseg, at) is not { } words)
            return null;
        return (new PorSound(driver, words, PcSoundCommandUnit.Cotab13), at);
    }

    /// <summary><c>audio/dos/pcsound.json</c> for <paramref name="sound"/>, with the cue words in the file itself.</summary>
    public static PcSoundDocument Document(PorSound sound, int cueTable) =>
        PcSoundDocument.From(sound.Driver, cueTable, sound.CueWords, sound.Unit);

    /// <summary>
    /// The importer's step: reads START.EXE from <paramref name="gameDir"/> and writes <c>audio/dos/pcsound.json</c>
    /// under <paramref name="moduleDir"/>. Returns a note for the import report when nothing was written, else null.
    /// </summary>
    public static string? Write(string gameDir, string moduleDir)
    {
        var exe = Directory.EnumerateFiles(gameDir)
            .FirstOrDefault(f => Path.GetFileName(f).Equals("START.EXE", StringComparison.OrdinalIgnoreCase));
        if (exe is null)
            return "START.EXE not found: audio/dos/pcsound.json not written";
        if (FromProgram(File.ReadAllBytes(exe)) is not var (sound, cueTable))
            return "the sound driver or its cue table was not found in START.EXE: audio/dos/pcsound.json not written";
        var path = Path.Combine(moduleDir, PcSoundDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, Document(sound, cueTable));
        return null;
    }

    // The music driver's code (SOUND.DAX block 1, docs/re/sound.md section 9.5), each with the offset of the operand the port
    // reads; -1 matches any byte (the operands). Block offset 0 is the driver's CS:0100.
    private const int X = -1;
    private static readonly (string Name, int[] Code, int Operand)[] MusicCode =
    [
        // entry: mov ax,cs; add ax,DSPARA; mov ds,ax
        ("data segment", [0x8C, 0xC8, 0x05, X, X, 0x8E, 0xD8], 3),
        // speaker note: jl; mov ax,[bp+6]; mov bx,12; cwd; idiv bx; mov bx,dx; shl bx,1; mov si,[bx+TABLE]
        ("speaker pitches", [0x7C, 0x4E, 0x8B, 0x46, 0x06, 0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0x8B, 0xDA, 0xD1, 0xE3, 0x8B, 0xB7, X, X], 17),
        // Tandy note: cmp di,3; jge; mov ax,[bp+6]; ... mov si,[bx+TABLE]
        ("Tandy pitches", [0x83, 0xFF, 0x03, 0x7D, 0x13, 0x8B, 0x46, 0x06, 0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0x8B, 0xDA, 0xD1, 0xE3, 0x8B, 0xB7, X, X], 20),
        // duration: mov word [bp-2],WHOLE; mov cx,si; and cl,7
        ("whole note", [0xC7, 0x46, 0xFE, X, X, 0x8B, 0xCE, 0x80, 0xE1, 0x07], 3),
        // tempo: push bp; mov bp,sp; mov ax,DIVISOR; pop bp; ret
        ("tempo", [0x55, 0x8B, 0xEC, 0xB8, X, X, 0x5D, 0xC3], 4),
        // timer: mov al,36h; out 43h,al; mov al,LO; out 40h,al; mov al,HI; out 40h,al (the first: the install)
        ("timer", [0xB0, 0x36, 0xE6, 0x43, 0xB0, X, 0xE6, 0x40, 0xB0, X, 0xE6, 0x40], 5),
        // init: mov ax,[bp-4]; add ax,LIBRARY; adc dx,0
        ("song library", [0x8B, 0x46, 0xFC, 0x05, X, X, 0x83, 0xD2, 0x00], 4),
    ];

    // The AdLib output's tables (docs/re/sound.md section 9.5), optional: a driver without them has no AdLib.
    private static readonly (string Name, int[] Code, int[] Operands)[] AdLibCode =
    [
        // 1034: cmp byte [MELODIC],0; jz; mov bx,[bp+4]; mov al,[bx+SLOTS]; jmp; ...; mov al,[bx+SLOTS+9]; pop bp; ret
        ("slots", [0x80, 0x3E, X, X, 0x00, 0x74, 0x09, 0x8B, 0x5E, 0x04, 0x8A, 0x87, X, X, 0xEB, 0x07, 0x8B, 0x5E, 0x04,
            0x8A, 0x87, X, X, 0x5D, 0xC3], [2, 12, 21]),
        // 12B7: mov bx,[bp-0A]; shl bx,1; mov ax,[bx+FNUMS]; ...; mov ax,[bx+STEPS]; mul word [bp+0A]
        ("F-numbers", [0x8B, 0x5E, 0xF6, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x8B, 0x5E, 0xF6, 0xD1, 0xE3, 0x50, 0x8B, 0x87, X, X,
            0xF7, 0x66, 0x0A], [7, 17]),
        // 11DB: dec bx; shl bx,1; mov ax,[bx+OPERATORS]; add ax,0E0h
        ("operators", [0x4B, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x05, 0xE0], [5]),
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
        bool InRange(int offset, int size) => ds + offset >= 0 && ds + offset + size <= driver.Length;
        if (!InRange(w[0][0], 1) || !InRange(w[0][1], 18) || !InRange(w[1][0], 24) || !InRange(w[1][1], 24)
            || !InRange(w[2][0], 36))
            return null;
        int[] Words(int offset, int n) =>
            [.. Enumerable.Range(0, n).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
        var tables = new SotsbAdLibTables(Words(w[1][0], 12), Words(w[1][1], 12), driver.AsSpan(ds + w[0][1], 18).ToArray(),
            Words(w[2][0], 18), driver[ds + w[0][0]] != 0);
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

    // The CMS, Innovation and Covox outputs' tables (s170), each optional: a driver without one has no such output.
    // 1D2E: mov bx,0Ch; cwd; idiv bx; mov bx,dx; shl bx,1; mov ax,[bx+FREQS]; mov [bp-8],ax; mov ax,[bp+4]; mov dx,6;
    // mul dx; mov bx,ax; mov al,[bx+...]; cbw; mov bx,[bp+4]; shl bx,1; mul word [bx+STEPS]
    private static readonly int[] CmsCode = [0xBB, 0x0C, 0x00, 0x99, 0xF7, 0xFB, 0x8B, 0xDA, 0xD1, 0xE3, 0x8B, 0x87, X, X,
        0x89, 0x46, 0xF8, 0x8B, 0x46, 0x04, 0xBA, 0x06, 0x00, 0xF7, 0xE2, 0x8B, 0xD8, 0x8A, 0x87, X, X, 0x98, 0x8B, 0x5E,
        0x04, 0xD1, 0xE3, 0xF7, 0xA7, X, X];
    // 17EA: mov bx,[bp-8]; shl bx,1; mov ax,[bx+FREQS]; mov cl,[bp-0Ah]; shl ax,cl
    private static readonly int[] SidCode = [0x8B, 0x5E, 0xF8, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x8A, 0x4E, 0xF6, 0xD3, 0xE0];
    // 0D80: mov bx,dx; shl bx,1; mov ax,[bx+PERIODS]; push ax; mov ax,[bp+6]; mov bx,0Ch; cwd; idiv bx; mov cl,al;
    // add cl,0FEh
    private static readonly int[] CovoxCode = [0x8B, 0xDA, 0xD1, 0xE3, 0x8B, 0x87, X, X, 0x50, 0x8B, 0x46, 0x06, 0xBB, 0x0C,
        0x00, 0x99, 0xF7, 0xFB, 0x8A, 0xC8, 0x80, 0xC1, 0xFE];

    private static int[]? TableAt(byte[] driver, int ds, int[] code, int operand)
    {
        int at = Find(driver, code);
        if (at < 0)
            return null;
        int offset = driver[at + operand] | driver[at + operand + 1] << 8;
        if (ds + offset < 0 || ds + offset + 24 > driver.Length)
            return null;
        return [.. Enumerable.Range(0, 12).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
    }

    private static SotsbCmsTables? CmsFrom(byte[] driver, int ds) =>
        TableAt(driver, ds, CmsCode, 12) is { } f && TableAt(driver, ds, CmsCode, 39) is { } s ? new SotsbCmsTables(f, s) : null;

    private static SotsbSidTables? SidFrom(byte[] driver, int ds) =>
        TableAt(driver, ds, SidCode, 7) is { } f ? new SotsbSidTables(f) : null;

    private static SotsbCovoxTables? CovoxFrom(byte[] driver, int ds) =>
        TableAt(driver, ds, CovoxCode, 6) is { } p ? new SotsbCovoxTables(p) : null;

    private static int Find(byte[] code, int[] pattern)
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
    /// The title music from <c>SOUND.DAX</c>'s two blocks (docs/re/sound.md section 9.5): the song file whole, and the
    /// driver's tables and constants found by its code. Null when a piece is missing or the song file is not a
    /// <c>GLBR</c> library followed by an <c>SLBR</c> one.
    /// </summary>
    public static SotsbMusicImage? MusicFrom(byte[] driver, byte[] song)
    {
        var at = new int[MusicCode.Length];
        for (int i = 0; i < MusicCode.Length; i++)
            if ((at[i] = Find(driver, MusicCode[i].Code)) < 0)
                return null;
        int Word(int n) => driver[at[n] + MusicCode[n].Operand] | driver[at[n] + MusicCode[n].Operand + 1] << 8;
        int ds = Word(0) * 16 - 0x100; // the data segment's block offset
        int[]? Table(int offset)
        {
            if (ds + offset < 0 || ds + offset + 24 > driver.Length)
                return null;
            return [.. Enumerable.Range(0, 12).Select(k => driver[ds + offset + 2 * k] | driver[ds + offset + 2 * k + 1] << 8)];
        }
        var t = at[5] + MusicCode[5].Operand;
        int library = Word(6);
        if (Table(Word(1)) is not { } speaker || Table(Word(2)) is not { } tandy || song.Length < 12
            || !song.AsSpan(0, 4).SequenceEqual("GLBR"u8) || library + 10 > song.Length
            || !song.AsSpan(library, 4).SequenceEqual("SLBR"u8))
            return null;
        var image = new SotsbMusicImage(song, library, speaker, tandy, Word(3), Word(4), driver[t] | driver[t + 4] << 8,
            AdLibFrom(driver, ds), CmsFrom(driver, ds), SidFrom(driver, ds), CovoxFrom(driver, ds));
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

    /// <summary>
    /// The importer's step for the title music: reads <c>SOUND.DAX</c> from <paramref name="gameDir"/> and writes
    /// <c>audio/dos/music.json</c> under <paramref name="moduleDir"/>. Returns a note for the import report when nothing
    /// was written, else null.
    /// </summary>
    public static string? WriteMusic(string gameDir, string moduleDir)
    {
        var file = Directory.EnumerateFiles(gameDir)
            .FirstOrDefault(f => Path.GetFileName(f).Equals("SOUND.DAX", StringComparison.OrdinalIgnoreCase));
        if (file is null)
            return "SOUND.DAX not found: audio/dos/music.json not written";
        var dax = DaxFile.Open(file);
        if (dax.Block(1) is not { } driver || dax.Block(2) is not { } song || MusicFrom(driver, song) is not { } image)
            return "SOUND.DAX's music driver or song was not read: audio/dos/music.json not written";
        var path = Path.Combine(moduleDir, MusicDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, MusicDocument.From(image));
        return null;
    }
}

using GoldBox.Data.Dax;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// <c>audio/dos/cokSound.json</c>: Champions of Krynn DOS's title music as imported (docs/re/sound.md section 13):
/// MIDI.DAX's five device drivers (block = the sound byte DS:577A + 1, the set-up's choice) and SOUND.DAX's song (one
/// block, a MIDI-like event list behind a 125-byte header of per-device voice maps), each written as it is. Every
/// block's bytes come back unchanged. Played by <see cref="GoldBox.Core.Sound.CokMusicPlayer"/> (section 13.7).
/// </summary>
public sealed record CokSoundDocument
{
    public const string RelativePath = "audio/dos/cokSound.json";
    /// <summary>The music interrupt's PIT divisor (root:6610 + 0x30E): 1193182 / 21845 = about 54.6 ticks a second; every
    /// tick calls the driver once.</summary>
    public int TimerDivisor { get; init; } = CokSound.TimerDivisor;
    public List<CokMusicDriver> Drivers { get; init; } = [];
    public List<CokSongFile> Songs { get; init; } = [];
}

/// <summary>One MIDI.DAX driver block: the device it serves (the KRYNN.CFG letter and the set-up's menu line), its
/// file and the six jump-table targets (slot 0 the far entry, dispatching on AH; 1 start; 2..5 stop).</summary>
public sealed record CokMusicDriver
{
    public required string Container { get; init; }
    public required int Block { get; init; }
    public required string Device { get; init; }
    /// <summary>The KRYNN.CFG sound letter (root:26c7).</summary>
    public required string Letter { get; init; }
    /// <summary>The sound byte DS:577A the letter gives (the block is this + 1).</summary>
    public required int SoundByte { get; init; }
    public required string File { get; init; }
    public required int Bytes { get; init; }
    public required List<int> Entries { get; init; }
}

/// <summary>One SOUND.DAX song block: its file, the header fields the drivers read and the event list's totals.</summary>
public sealed record CokSongFile
{
    public required string Container { get; init; }
    public required int Block { get; init; }
    public required string File { get; init; }
    public required string Format { get; init; }
    public required int Bytes { get; init; }
    public required CokSongHeader Header { get; init; }
    public required int Events { get; init; }
    public required int Ticks { get; init; }
    /// <summary>The end mark's byte: 0x80 loops to the first event, anything else stops.</summary>
    public required bool Loops { get; init; }
}

/// <summary>
/// A SOUND.DAX song's header as the five drivers read it at start (function 1). Bytes 0x4D..0x7C are read by none of
/// them (all five read in full, section 13.4).
/// </summary>
public sealed record CokSongHeader
{
    /// <summary>+0x00, word: the first event's offset (also the loop point).</summary>
    public required int Start { get; init; }
    /// <summary>+0x02, 16 bytes (Roland): 1 = the MIDI channel is sent to the MPU-401, else its events are skipped.</summary>
    public required List<int> RolandChannels { get; init; }
    /// <summary>+0x12, 16 bytes (Roland): each channel's volume, sent as controller 7 at start.</summary>
    public required List<int> RolandVolumes { get; init; }
    /// <summary>+0x22, 9 bytes (AdLib): each OPL voice's MIDI channel (9: the rhythm channel, no program changes).</summary>
    public required List<int> AdLibVoices { get; init; }
    /// <summary>+0x2B, 12 bytes (C/MS): each voice's MIDI channel (0xFF unused, 9 rhythm).</summary>
    public required List<int> CmsVoices { get; init; }
    /// <summary>+0x37, 12 bytes (C/MS): each voice's octave offset, added to (note − 9) / 12.</summary>
    public required List<int> CmsOctaves { get; init; }
    /// <summary>+0x43, 4 bytes (Tandy): each SN76489 voice's MIDI channel.</summary>
    public required List<int> TandyVoices { get; init; }
    /// <summary>+0x47, 4 signed bytes (Tandy): each voice's transposition in semitones.</summary>
    public required List<int> TandyTranspose { get; init; }
    /// <summary>+0x4B (PC speaker): the one MIDI channel it plays.</summary>
    public required int SpeakerChannel { get; init; }
    /// <summary>+0x4C, signed (PC speaker): the transposition in semitones.</summary>
    public required int SpeakerTranspose { get; init; }
}

/// <summary>
/// SOUND.DAX's song format, as the MIDI.DAX drivers read it (docs/re/sound.md section 13.3): the header, then events of
/// a status byte (bit 7; a data byte instead repeats the last status) with its data bytes (2 for 8x, 9x, Ax, Bx, Ex;
/// 1 for Cx, Dx), each followed by a delay byte in ticks (0: the next event at once). 0xFC ends the list; its next byte
/// 0x80 restarts at <see cref="CokSongHeader.Start"/>, anything else stops.
/// </summary>
public static class CokSong
{
    public const int HeaderBytes = 0x7D;
    public const byte End = 0xFC;
    public const byte Loop = 0x80;

    /// <summary>The data bytes after a status's high nibble.</summary>
    public static int DataBytes(int status) => (status & 0xF0) is 0xC0 or 0xD0 ? 1 : 2;

    public static CokSongHeader Header(byte[] b)
    {
        if (b.Length < HeaderBytes)
            throw new FormatException($"song of {b.Length} bytes: shorter than its {HeaderBytes}-byte header");
        List<int> U(int at, int n) => [.. b.AsSpan(at, n).ToArray().Select(x => (int)x)];
        List<int> S(int at, int n) => [.. b.AsSpan(at, n).ToArray().Select(x => (int)(sbyte)x)];
        return new CokSongHeader
        {
            Start = b[0] | b[1] << 8,
            RolandChannels = U(0x02, 16),
            RolandVolumes = U(0x12, 16),
            AdLibVoices = U(0x22, 9),
            CmsVoices = U(0x2B, 12),
            CmsOctaves = S(0x37, 12),
            TandyVoices = U(0x43, 4),
            TandyTranspose = S(0x47, 4),
            SpeakerChannel = b[0x4B],
            SpeakerTranspose = (sbyte)b[0x4C],
        };
    }

    /// <summary>Walks the event list from the header's start: (events, ticks, loops, the end mark's end offset).
    /// Throws when the list runs past the block or starts with a data byte.</summary>
    public static (int Events, int Ticks, bool Loops, int EndOffset) Walk(byte[] b)
    {
        int at = Header(b).Start, events = 0, ticks = 0, status = -1;
        byte Next() => at < b.Length ? b[at++] : throw new FormatException($"song runs past its {b.Length} bytes");
        while (true)
        {
            int x = Next();
            if ((x & 0x80) != 0)
            {
                if (x == End)
                    return (events, ticks, Next() == Loop, at);
                status = x;
            }
            else
            {
                if (status < 0)
                    throw new FormatException($"song: data byte {x:X2} at 0x{at - 1:X} before any status");
                at--;
            }
            for (int i = DataBytes(status); i > 0; i--)
                Next();
            events++;
            ticks += Next();
        }
    }
}

/// <summary>CoK DOS's title music data (raw blocks; docs/re/sound.md section 13).</summary>
public static class CokSound
{
    /// <summary>The music interrupt's PIT divisor (0x5555).</summary>
    public const int TimerDivisor = 0x5555;

    /// <summary>The set-up's menu, the KRYNN.CFG letter, the sound byte DS:577A and the device (root:26c7; menu text
    /// root:1dbb; ports read in each driver). Sound byte 5 (Silent, any other letter) loads no driver.</summary>
    public static readonly (string Letter, int SoundByte, string Device)[] Devices =
    [
        ("C", 0, "C/MS (Creative Music System, ports 220h-223h)"),
        ("R", 1, "Roland LAPC (MPU-401, ports 330h-331h)"),
        ("A", 2, "AdLib (OPL2, port 388h)"),
        ("T", 3, "Tandy 1000 (SN76489, port C0h)"),
        ("P", 4, "PC speaker (PIT channel 2, ports 42h, 43h, 61h)"),
    ];

    /// <summary>The six jump-table targets of a driver block (each slot <c>E9 rel16</c>), or null when a slot is not a
    /// near jump.</summary>
    public static List<int>? Entries(byte[] driver)
    {
        if (driver.Length < 18)
            return null;
        var list = new List<int>();
        for (int k = 0; k < 6; k++)
        {
            if (driver[3 * k] != 0xE9)
                return null;
            list.Add((3 * k + 3 + (driver[3 * k + 1] | driver[3 * k + 2] << 8)) & 0xFFFF);
        }
        return list;
    }

    /// <summary>
    /// The importer's step: MIDI.DAX's blocks under <c>audio/dos/music/driver&lt;n&gt;.bin</c>, SOUND.DAX's under
    /// <c>audio/dos/music/song&lt;n&gt;.bin</c>, and the document. Returns false when neither file is there.
    /// </summary>
    internal static bool Import(DaxImport im)
    {
        var drivers = new List<CokMusicDriver>();
        var songs = new List<CokSongFile>();
        if (im.Dax("MIDI.DAX") is { } midi)
        {
            foreach (var e in midi.Entries.OrderBy(e => e.Id))
            {
                var b = midi.Decode(e);
                var rel = $"audio/dos/music/driver{e.Id}.bin";
                WriteFile(im.Out(rel), b);
                var dev = e.Id is >= 1 and <= 5 ? Devices[e.Id - 1] : ("?", -1, "[?] no set-up choice loads it");
                var entries = Entries(b);
                if (entries is null)
                    im.Report.Notes.Add($"MIDI.DAX block {e.Id}: no six-slot jump table");
                drivers.Add(new CokMusicDriver
                {
                    Container = "MIDI.DAX", Block = e.Id, Device = dev.Item3, Letter = dev.Item1, SoundByte = dev.Item2,
                    File = rel, Bytes = b.Length, Entries = entries ?? [],
                });
            }
        }
        else
            im.Report.Notes.Add("no MIDI.DAX: no music drivers");
        if (im.Dax("SOUND.DAX") is { } sound)
        {
            foreach (var e in sound.Entries.OrderBy(e => e.Id))
            {
                var b = sound.Decode(e);
                var rel = $"audio/dos/music/song{e.Id}.bin";
                WriteFile(im.Out(rel), b);
                try
                {
                    var (events, ticks, loops, end) = CokSong.Walk(b);
                    if (end != b.Length)
                        im.Report.Notes.Add($"SOUND.DAX block {e.Id}: {b.Length - end} bytes after the end mark");
                    songs.Add(new CokSongFile
                    {
                        Container = "SOUND.DAX", Block = e.Id, File = rel, Format = "cok-song", Bytes = b.Length,
                        Header = CokSong.Header(b), Events = events, Ticks = ticks, Loops = loops,
                    });
                }
                catch (FormatException ex)
                {
                    im.Report.Notes.Add($"SOUND.DAX block {e.Id}: {ex.Message}; written, not indexed");
                }
            }
        }
        else
            im.Report.Notes.Add("no SOUND.DAX: no title song");
        if (drivers.Count + songs.Count == 0)
            return false;
        ModuleJson.Write(im.Out(CokSoundDocument.RelativePath), new CokSoundDocument { Drivers = drivers, Songs = songs });
        return true;
    }

    /// <summary>The importer's step for the sound effects: START.EXE's speaker / Tandy driver and cue words
    /// (docs/re/sound.md section 13.5) as <c>audio/dos/pcsound.json</c>, read as SotSB's (the same unit).</summary>
    internal static bool ImportEffects(DaxImport im, string gameDir, string outDir)
    {
        if (Sotsb.SotsbSound.Write(gameDir, outDir) is not { } note)
            return true;
        im.Report.Notes.Add(note);
        return false;
    }

    /// <summary>The title song and its drivers from an imported module's files (<paramref name="file"/> gives a relative
    /// path's bytes, or null), or null without a document or its song. A driver whose file is missing is left out.</summary>
    public static GoldBox.Core.Sound.CokMusicImage? MusicFrom(CokSoundDocument doc, Func<string, byte[]?> file)
    {
        if (doc.Songs.FirstOrDefault(s => s.Block == 1) is not { } song || file(song.File) is not { Length: > CokSong.HeaderBytes } data)
            return null;
        return Music(data, doc.TimerDivisor, doc.Drivers.Select(d => (d.SoundByte, file(d.File))));
    }

    /// <summary>The same from the game folder's own MIDI.DAX and SOUND.DAX, or null without them.</summary>
    public static GoldBox.Core.Sound.CokMusicImage? MusicFrom(GoldBox.Data.Por.DaxGameDirectory game)
    {
        if (game.Find("MIDI.DAX") is not { } midi || game.Find("SOUND.DAX") is not { } sound
            || DaxFile.Open(sound).Block(1) is not { Length: > CokSong.HeaderBytes } song)
            return null;
        var drivers = DaxFile.Open(midi);
        return Music(song, TimerDivisor, Devices.Select(d => (d.SoundByte, drivers.Block(d.SoundByte + 1))));
    }

    // A song without an end mark (a hand-made one) is refused: the walk throws a FormatException, as the import's.
    private static GoldBox.Core.Sound.CokMusicImage? Music(byte[] song, int divisor, IEnumerable<(int SoundByte, byte[]? Block)> blocks) =>
        CokSong.Walk(song) is { Ticks: 0, Loops: true } ? null : new(song, blocks.Where(b => b.Block is not null && Enum.IsDefined((GoldBox.Core.Sound.CokMusicDevice)b.SoundByte))
            .DistinctBy(b => b.SoundByte)
            .ToDictionary(b => (GoldBox.Core.Sound.CokMusicDevice)b.SoundByte, b => b.Block!), divisor);

    private static void WriteFile(string path, byte[] b)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, b);
    }
}

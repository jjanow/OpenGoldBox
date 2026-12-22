using System.Buffers.Binary;
using System.Text;
using GoldBox.Core.Sound;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// Reads Champions of Krynn Amiga v1.0's sound from the player's unpacked disks (docs/re/sound.md section 14): the program
/// <c>game</c> (the sound words' names, hunk 43), and disk one's <c>Sound</c> drawer (<c>periodTable</c>, the library
/// <c>soundData</c>, the song <c>krynn</c> and the loose sounds, all IFF). A name is looked up as the program ends up doing:
/// the library first (word 2 loads all of it), then the file of that name.
/// </summary>
public static class CokAmigaSoundImport
{
    public const string Program = "game", Library = "soundData", Tables = "periodTable";

    /// <summary>Hunk 43's words' names: 22 strings, words 2–23.</summary>
    private const int Unit = 43, Player = 94, NamesAt = 0x13A;

    // The routines this port was read from: data init, opening, sound words, the interrupt player.
    private static readonly (int Hunk, int At, byte[] Code)[] Checks =
    [
        (Unit, 0x1BC, [0x2F, 0x0C, 0x28, 0x7A, 0xFF, 0xF8]),
        (Unit, 0x584, [0x2F, 0x0C, 0x28, 0x7A, 0xFC, 0x30]),
        (Unit, 0x190E, [0x2F, 0x0C, 0x28, 0x7A, 0xE8, 0xA6]),
        (Player, 0x16, [0x48, 0xE7, 0x00, 0x04, 0x2A, 0x49]),
    ];

    /// <summary>Reads the image from <paramref name="amigaDir"/> (the three disks as subfolders, or their files in one
    /// folder); a missing file or another program fails.</summary>
    public static CokAmigaSoundImage Read(string amigaDir) => FromFiles(Files(amigaDir));

    internal static Func<string, byte[]?> Files(string amigaDir) => name =>
    {
        // the loose sounds have short names ("dead", "gate"): the Sound drawer's file wins over any other of that name
        var library = CotabAmigaSoundImport.Find(amigaDir, Library);
        if (library is not null && !name.Equals(Program, StringComparison.OrdinalIgnoreCase)
            && CotabAmigaSoundImport.Find(Path.GetDirectoryName(library)!, name) is { } beside)
            return File.ReadAllBytes(beside);
        return CotabAmigaSoundImport.Find(amigaDir, name) is { } p ? File.ReadAllBytes(p) : null;
    };

    /// <summary>The image from the files by name (null: not there).</summary>
    public static CokAmigaSoundImage FromFiles(Func<string, byte[]?> file)
    {
        byte[] Need(string name) => file(name) ?? throw new FileNotFoundException($"Champions Amiga: {name} not found");
        return Build(file, WordNames(Need(Program)), [CokAmigaSoundImage.SongName]);
    }

    /// <summary>The image of <paramref name="words"/>' sounds and <paramref name="songs"/> (Death Knights' player and files
    /// are the same: <see cref="Dkk.DkkAmigaSoundImport"/>).</summary>
    internal static CokAmigaSoundImage Build(Func<string, byte[]?> file, string[] words, IReadOnlyList<string> songs)
    {
        byte[] Need(string name) => file(name) ?? throw new FileNotFoundException($"Amiga sound: {name} not found");
        var tables = Need(Tables);
        if (tables.Length < 0x280)
            throw new FormatException("Amiga sound: periodTable is too short");
        var b = new Builder(LibraryEntries(Need(Library)), file);
        var read = songs.Select(n => (Name: n, Song: b.Song(n))).ToList();
        foreach (var w in words.Where(w => w.Length > 0 && !songs.Contains(w)))
            b.Sound(w);
        var image = new CokAmigaSoundImage(
            [.. Enumerable.Range(0, 128).Select(i => BinaryPrimitives.ReadUInt32BigEndian(tables.AsSpan(4 * i)))],
            [.. Enumerable.Range(0, 64).Select(i => BinaryPrimitives.ReadUInt16BigEndian(tables.AsSpan(0x200 + 2 * i)))],
            b.Samples, b.Envelopes, b.Instruments, read[0].Song, words)
        { FirstSong = read[0].Name, MoreSongs = [.. read.Skip(1)], Count = words.Length };
        image.Validate();
        return image;
    }

    /// <summary>The names of sound words 0–23 ("" for 0 and 1), after checking the program is the one read.</summary>
    public static string[] WordNames(byte[] program)
    {
        var hunks = AmigaHunks.Parse(program);
        foreach (var (hunk, at, code) in Checks)
            if (hunks.Count <= hunk || hunks[hunk].DataOffset is not { } d || at + code.Length > hunks[hunk].Size
                || !program.AsSpan(d + at, code.Length).SequenceEqual(code))
                throw new FormatException($"game: not Champions of Krynn's Amiga v1.0 program (h{hunk}:{at:x})");
        var names = new string[CokAmigaSoundImage.WordCount];
        names[0] = names[1] = "";
        var unit = program.AsSpan(hunks[Unit].DataOffset!.Value, hunks[Unit].Size);
        int p = NamesAt;
        for (int w = 2; w < names.Length; w++)
        {
            names[w] = Text(unit[p..]);
            p += names[w].Length + 1;
        }
        return names;
    }

    // soundData: NAME and FORM chunks in turn, without pad bytes (h43:113e's library branch).
    private static Dictionary<string, byte[]> LibraryEntries(byte[] d)
    {
        var entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        string? name = null;
        foreach (var (id, data) in Chunks(d, 0, pad: false))
        {
            if (id == "NAME")
                name = Text(data);
            else if (id == "FORM" && name is not null)
            {
                entries.TryAdd(name, data);
                name = null;
            }
        }
        return entries;
    }

    private sealed class Builder(Dictionary<string, byte[]> library, Func<string, byte[]?> file)
    {
        public readonly List<CokAmigaSample> Samples = [];
        public readonly List<CokAmigaEnvelope> Envelopes = [];
        public readonly List<CokAmigaInstrument> Instruments = [];

        /// <summary>The FORM's contents (from its type on).</summary>
        private byte[] Form(string name)
        {
            if (library.TryGetValue(name, out var entry))
                return entry;
            var d = file(name) ?? throw new FileNotFoundException($"Amiga sound: the sound {name} not found");
            return Chunks(d, 0, pad: false).FirstOrDefault(c => c.Id == "FORM").Data
                ?? throw new FormatException($"Amiga sound: {name} is not an IFF file");
        }

        private static string Type(byte[] form) => form.Length >= 4 ? Encoding.ASCII.GetString(form, 0, 4) : "";

        private static FormatException Bad(string name, string what) => new($"Amiga sound: {name}: {what}");

        /// <summary>A word's sound: a sample or an instrument.</summary>
        public void Sound(string name)
        {
            if (Type(Form(name)) == "INST")
                Instrument(name);
            else
                Sample(name);
        }

        public int Sample(string name)
        {
            int at = Samples.FindIndex(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                return at;
            var form = Form(name);
            if (Type(form) != "8SVX")
                throw Bad(name, "not a sample");
            byte[]? header = null, body = null;
            foreach (var (id, data) in Chunks(form, 4, pad: true))
                if (id == "VHDR")
                    header = data;
                else if (id == "BODY")
                    body = data;
            if (header is not { Length: >= 20 } h || body is null)
                throw Bad(name, "no VHDR or BODY");
            int Long(int o) => BinaryPrimitives.ReadInt32BigEndian(h.AsSpan(o));
            Samples.Add(new CokAmigaSample(name, Long(0), Long(4), Long(8), BinaryPrimitives.ReadUInt16BigEndian(h.AsSpan(12)),
                h[14], Long(16), (sbyte[])(Array)body));
            return Samples.Count - 1;
        }

        private int Envelope(string name)
        {
            int at = Envelopes.FindIndex(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                return at;
            var form = Form(name);
            if (Type(form) != "ENVL")
                throw Bad(name, "not an envelope");
            Envelopes.Add(new CokAmigaEnvelope(name, form[4..]));
            return Envelopes.Count - 1;
        }

        public int Instrument(string name)
        {
            int at = Instruments.FindIndex(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                return at;
            var form = Form(name);
            if (Type(form) != "INST")
                throw Bad(name, "not an instrument");
            int period = -1, volume = -1, sample = -1;
            foreach (var (id, data) in Chunks(form, 4, pad: false))
                if (id == "PTCH")
                    period = Envelope(Text(data));
                else if (id == "VLUM")
                    volume = Envelope(Text(data));
                else if (id == "SAMP")
                    sample = Sample(Text(data));
            Instruments.Add(new CokAmigaInstrument(name, period, volume, sample));
            return Instruments.Count - 1;
        }

        public CokAmigaSong Song(string name)
        {
            var form = Form(name);
            if (Type(form) != "SMUS")
                throw Bad(name, "not a song");
            int tempo = 0;
            var instruments = new List<int>();
            var tracks = new List<byte[]>();
            foreach (var (id, data) in Chunks(form, 4, pad: true))
                if (id == "SHDR" && data.Length >= 4)
                    tempo = BinaryPrimitives.ReadUInt16BigEndian(data) / 0x44; // h43:a50
                else if (id == "INS1" && data.Length > 4)
                    instruments.Add(Instrument(Text(data.AsSpan(4))));         // after the register, type and two bytes
                else if (id == "TRAK")
                    tracks.Add(data);
            return new CokAmigaSong(tempo, [.. instruments], [.. tracks]);
        }
    }

    private static string Text(ReadOnlySpan<byte> d) =>
        Encoding.ASCII.GetString(d[..(d.IndexOf((byte)0) is var n && n < 0 ? d.Length : n)]);

    // IFF chunks from start on. The program's readers skip a pad byte when an odd number of bytes is left (the 8SVX and
    // SMUS readers), or have none (the library, the instruments); fewer than 8 bytes end the list.
    private static IEnumerable<(string Id, byte[] Data)> Chunks(byte[] d, int start, bool pad)
    {
        for (int p = start; d.Length - p >= 8;)
        {
            if (pad && ((d.Length - p) & 1) != 0)
            {
                p++;
                if (d.Length - p < 8)
                    yield break;
            }
            string id = Encoding.ASCII.GetString(d, p, 4);
            int n = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(p + 4));
            p += 8;
            if (n < 0 || n > d.Length - p)
                throw new FormatException($"Amiga sound: the chunk {id} runs past its file");
            yield return (id, d[p..(p + n)]);
            p += n;
        }
    }

    /// <summary>Writes <c>audio/amiga/cok-sound.json</c> into <paramref name="moduleRoot"/>.</summary>
    public static string Import(string amigaDir, string moduleRoot)
    {
        var doc = CokAmigaSoundDocument.From(Read(amigaDir));
        var path = Path.Combine(moduleRoot, CokAmigaSoundDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ModuleJson.Write(path, doc);
        return CokAmigaSoundDocument.RelativePath;
    }

    /// <summary>
    /// <see cref="Import"/> into the Client's cached module when it has no Amiga sound yet; null when done or there already,
    /// else why not (the module then plays the DOS sound). Never for a <c>--module</c>, which is read as it is.
    /// </summary>
    public static string? AddToCache(string amigaDir, string moduleRoot)
    {
        var path = Path.Combine(moduleRoot, CokAmigaSoundDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(path))
            return null;
        try
        {
            Import(amigaDir, moduleRoot);
            return null;
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or DaxFormatException)
        {
            return e.Message;
        }
    }
}

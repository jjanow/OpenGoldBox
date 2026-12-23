using GoldBox.Data.Dqk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dqk;

/// <summary>
/// The Dark Queen's art → module (docs/re/dqk-art.md): the nineteen <c>.TLB</c> libraries and the font under Pools of
/// Darkness' container names and in its formats, so <see cref="GameModule.ArtData"/> gives blocks
/// <see cref="GoldBox.Data.Pod.PodStill"/> and <see cref="GoldBox.Data.Pod.PodAnimation"/> read. Pictures put together from parts are written as they show.
/// Libraries whose parts have their own sizes and are chosen one by one (walls, frame, cursors, the ending) are
/// <see cref="FormatParts"/>: one PNG a part; <see cref="GameModule.ArtData"/> gives those as an HLIB library again.
/// </summary>
public static class DqkArtImport
{
    public const string FormatParts = "vga-parts";

    /// <summary>The frame time of every picture animation, in tenths of a second (0xCDB8: 50 hundredths).</summary>
    public const int FrameDelay = 5;

    private enum Shape { Parts, Sheet, Icons, Animation, Sprite, Screen }

    private sealed record Library(string File, string Container, int Bank, Shape Shape);

    private static readonly IReadOnlyList<Library> Libraries =
    [
        new("ALWAYS", "always", 0, Shape.Parts),
        new("TITLE", "title", 0, Shape.Screen),
        new("8X8DB", "8x8d", 1, Shape.Parts),
        new("8X8DC", "8x8d", 1, Shape.Parts),
        new("BACK", "back", 1, Shape.Sheet),
        new("BIGPIC", "bigpic", 1, Shape.Sheet),
        new("COMSPR", "comspr", 0, Shape.Icons),
        new("CPIC", "cpic", 1, Shape.Icons),
        new("CBODY", "cbody", 0, Shape.Icons),
        new("DUNGCOM", "dungcom", 0, Shape.Sheet),
        new("WILDCOM", "wildcom", 0, Shape.Sheet),
        new("PICA", "pic", 1, Shape.Animation),
        new("PICB", "pic", 1, Shape.Animation),
        new("PICC", "pic", 1, Shape.Animation),
        new("SPRIT", "sprit", 1, Shape.Sprite),
        new("TOPVIEW", "topview", 0, Shape.Sheet),
        new("FINAL", "final", 0, Shape.Parts),
        new("FRAME", "frame", 0, Shape.Parts),
        new("GEN", "gen", 0, Shape.Sheet),
    ];

    /// <summary>The frame an animation goes on from after its last, where that is not the first (0x5B0F-0x5B51).</summary>
    private static readonly IReadOnlyDictionary<int, int> LoopFrames = new Dictionary<int, int> { [14] = 5, [70] = 1, [135] = 5, [161] = 3 };

    /// <summary>Hot spots the files have wrong (docs/re/original-bugs.md): part 3 of PIC 14 misses the (8, 8) of its other
    /// frames; SPRIT 39's far frame has 0xFF20 for 0xFFE0, right of the view.</summary>
    private static readonly IReadOnlyDictionary<(string File, int Id, int Part), (int X, int Y)> Slips =
        new Dictionary<(string, int, int), (int, int)> { [("PICA", 14, 3)] = (8, 8), [("SPRIT", 39, 3)] = (-32, -39) };

    private const string FontFile = "GAME.FON";
    private const int ViewSize = 88, ScreenWidth = 320, ScreenHeight = 200;

    /// <summary>Writes the art; a missing file is a warning. Returns the documents written per container.</summary>
    public static SortedDictionary<string, int> Write(DqkFiles files, PorImportReport report, Func<string, string> output)
    {
        var written = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var palettes = new Palettes(files);
        void Input(string name)
        {
            if (DqkFiles.Find(files.Root, name) is { } path)
                report.Inputs.Add(new ModuleInput { File = name, Sha256 = PorImporter.Sha256(path) });
            else
                report.Warnings.Add($"{name} is missing: no art from it");
        }
        void Claim(string rel, string container)
        {
            if (!paths.Add(rel))
                throw new FormatException($"two pictures would both be {rel}");
            written[container] = written.GetValueOrDefault(container) + 1;
        }

        foreach (var lib in Libraries)
        {
            Input(lib.File + ".TLB");
            foreach (var set in Sets(files, lib))
            {
                try
                {
                    foreach (var (id, doc, frames, palette) in Documents(lib, set, palettes))
                    {
                        var rel = ArtDocument.PathOf("dos", lib.Container, lib.Bank, id);
                        Claim(rel, lib.Container);
                        Save(output, rel, doc, frames, palette);
                    }
                }
                catch (Exception e) when (e is InvalidDataException or FormatException)
                {
                    report.Warnings.Add($"{lib.File}.TLB {set.Id}: {e.Message}: left out");
                }
            }
        }

        Input(FontFile);
        if (files.Read(FontFile) is { } font)
        {
            var rel = ArtDocument.PathOf("dos", "8x8d", 0, GoldBox.Data.Pod.PodFont.Block);
            Claim(rel, "8x8d");
            if (PodArtImport.Write(output(""), rel, GoldBox.Data.Pod.PodFont.Container, GoldBox.Data.Pod.PodFont.Block, font) != PodArtImport.FormatFont)
                report.Warnings.Add($"{FontFile} is not a font of 8-byte glyphs: kept as bytes");
        }
        report.Notes.Add("art: " + string.Join(", ", written.Select(kv => $"{kv.Key} {kv.Value}")));
        report.Notes.Add("art: places mended in FRAME 21, PIC 14 and SPRIT 39 (docs/re/original-bugs.md)");
        report.Notes.Add("art: CPIC.TLB lists the icons 87 and 215 twice: the program finds the first, the second is left out");
        return written;
    }

    /// <summary>A picture library: its colours (null: none of its own) and its parts by number.</summary>
    private sealed record PartSet(string File, int Id, DqkColours? Colours, IReadOnlyDictionary<int, byte[]> Parts, IReadOnlyList<DqkColours> Others)
    {
        /// <summary>Part <paramref name="n"/> as a picture; a list part put together.</summary>
        public DqkPicture Picture(int n)
        {
            var part = Parts[n];
            if (DqkPicture.Decode(part) is { } p)
                return Slips.TryGetValue((File, Id, n), out var at) ? p with { X = at.X, Y = at.Y } : p;
            int hotX = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(part.AsSpan(4)),
                hotY = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(part.AsSpan(2));
            // FRAME 21: the eighth piece of the bar is three pixels off (docs/re/original-bugs.md).
            var rows = DqkPartRow.Decode(part).Select(r => n == 21 && r is { X: 3, Y: 0x30 } ? r with { X = 0 } : r).ToList();
            if (rows.Any(r => r.Part == n || !Parts.TryGetValue(r.Part, out var q) || DqkPicture.KindOf(q) == DqkArtKind.List))
                throw new InvalidDataException($"list part {n} names no picture");
            var c = Canvas.Around(rows.Select(r => (Picture(r.Part), r.X, r.Y)));
            return new DqkPicture(DqkArtKind.List, c.Width, c.Height, hotX - c.X, hotY - c.Y, c.Pixels, c.Clear);
        }
    }

    private static IEnumerable<PartSet> Sets(DqkFiles files, Library lib)
    {
        if (files.Library(lib.File + ".TLB") is not { } file)
            yield break;
        PartSet Set(int id, HlibFile f)
        {
            var parts = f.Ids.ToDictionary(i => i, i => f.Entry(i)!);
            var colours = parts.Where(p => DqkPicture.KindOf(p.Value) == DqkArtKind.Colours).OrderBy(p => p.Key)
                .Select(p => (p.Key, C: DqkColours.Decode(p.Value))).ToList();
            foreach (var (n, _) in colours)
                parts.Remove(n);
            bool own = colours is [(0, { Count: > 0 }), ..];
            return new PartSet(lib.File, id, own ? colours[0].C : f.Unlisted is { } c ? DqkColours.Decode(c) : null, parts, [.. colours.Where(c => c.Key > 0).Select(c => c.C)]);
        }
        if (file.Kind == "TILE")
        {
            yield return Set(0, file);
            yield break;
        }
        foreach (int id in file.Ids)
            yield return Set(id, new HlibFile(file.Entry(id)!));
    }

    /// <summary>The screen colours around a picture's own: 0-15 (<c>ALWAYS</c>) and 16-31 (<c>FRAME</c>) are always loaded;
    /// the icons' files own 64-255 between them, and the fight grounds hold the same there.</summary>
    private sealed class Palettes
    {
        public DqkColours Text { get; }
        private readonly byte[] _screen = new byte[768];
        private readonly byte[] _fight;

        public Palettes(DqkFiles files)
        {
            DqkColours? First(string name) => Sets(files, Libraries.First(l => l.File == name)).FirstOrDefault()?.Colours;
            Text = First("ALWAYS") ?? new DqkColours(0, IndexedPng.EgaPalette[..48], [], [.. Enumerable.Range(0, 16).Select(i => (byte)i)]);
            Put(_screen, Text);
            if (First("FRAME") is { } frame)
                Put(_screen, frame);
            _fight = (byte[])_screen.Clone();
            foreach (var name in (string[])["COMSPR", "CBODY", "CPIC"])
                if (First(name) is { } icons)
                    Put(_fight, icons);
        }

        public byte[] Fight => _fight;

        private static void Put(byte[] palette, DqkColours c) => c.Rgb.CopyTo(palette, c.First * 3);

        public byte[] Screen(DqkColours c)
        {
            var p = (byte[])_screen.Clone();
            Put(p, c);
            return p;
        }
    }

    private static IEnumerable<(int Id, ArtDocument Doc, List<(string? Name, Canvas Frame)> Frames, byte[] Palette)> Documents(
        Library lib, PartSet set, Palettes palettes)
    {
        var source = new SourceRef { Container = lib.File + ".TLB", Block = set.Id };
        var pictures = set.Parts.Keys.Order().Select(n => (N: n, P: set.Picture(n))).ToList();
        var colours = set.Colours ?? palettes.Text;
        var palette = lib.Shape == Shape.Icons ? palettes.Fight : palettes.Screen(colours);
        switch (lib.Shape)
        {
            case Shape.Icons: // pose 0 is the id, pose 1 the id + 128, as in Pools
                foreach (var (n, p) in pictures)
                {
                    var icon = Canvas.Of(p);
                    var doc = Document(colours, PodArtImport.FormatStill, source with { Block = n }, [icon]);
                    yield return (n, doc with { Frames = [icon.Still(1)] }, [(null, icon)], palette);
                }
                break;
            case Shape.Sheet:
                var (_, first) = pictures[0];
                if (pictures.Any(p => (p.P.Width, p.P.Height, p.P.X, p.P.Y) != (first.Width, first.Height, first.X, first.Y)))
                    throw new InvalidDataException("the parts are not of one size and place");
                var sheet = new Canvas(-first.X, -first.Y, first.Width, first.Height * pictures.Count,
                    [.. pictures.SelectMany(p => p.P.Pixels)], [.. pictures.SelectMany(p => p.P.Clear ?? new bool[p.P.Pixels.Length])]);
                yield return (set.Id, Document(colours, PodArtImport.FormatStill, source, [sheet]) with { Frames = [sheet.Still(pictures.Count)] },
                    [(null, sheet)], palette);
                break;
            case Shape.Screen: // drawn over the screen before it (docs/re/dqk-art.md section 5)
                var screen = new Canvas(0, 0, ScreenWidth, ScreenHeight);
                foreach (var (_, p) in pictures)
                    screen.Draw(p, 0, 0);
                yield return (set.Id, Document(colours, PodArtImport.FormatStill, source, [screen]) with { Frames = [screen.Still(1)] },
                    [(null, screen)], palette);
                break;
            case Shape.Animation or Shape.Sprite:
                List<Canvas> frames;
                if (lib.Shape == Shape.Sprite)
                {
                    frames = [.. pictures.Select(_ => new Canvas(0, 0, ViewSize, ViewSize))];
                    for (int i = 0; i < frames.Count; i++)
                        frames[i].Draw(pictures[i].P, 0, 0);
                }
                else // every frame is its part over the first
                {
                    var box = Canvas.Around(pictures.Select(p => (p.P, 0, 0)));
                    frames = [.. pictures.Select(_ => new Canvas(box.X, box.Y, box.Width, box.Height))];
                    for (int i = 0; i < frames.Count; i++)
                    {
                        frames[i].Draw(pictures[0].P, 0, 0);
                        if (i > 0)
                            frames[i].Draw(pictures[i].P, 0, 0);
                    }
                }
                yield return (set.Id, Document(colours, PodArtImport.FormatAnimation, source, frames) with
                {
                    Animation = true,
                    Frames = [.. frames.Select(f => f.Still(1) with { Delay = lib.Shape == Shape.Sprite ? 0u : FrameDelay })],
                    BaseFrame = 0,
                    LoopFrame = lib.Shape == Shape.Animation ? LoopFrames.GetValueOrDefault(set.Id) : 0,
                }, [.. frames.Select((f, i) => ((string?)Number(i), f))], palette);
                break;
            default:
                var parts = pictures.Select(p => Canvas.Of(p.P)).ToList();
                yield return (set.Id, Document(colours, FormatParts, source, parts) with
                {
                    Animation = true,
                    Frames = [.. parts.Select((f, i) => f.Still(1) with { Part = pictures[i].N })],
                    PaletteSets = set.Others.Count > 0 ? [.. set.Others.Select(o => o.Rgb)] : null,
                }, [.. parts.Select((f, i) => ((string?)Number(pictures[i].N), f))], palette);
                break;
        }
    }

    private static string Number(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The sidecar without its frames; gives every see-through pixel of <paramref name="frames"/> the colour that
    /// stands for it: 255, or the highest one no frame shows.</summary>
    private static ArtDocument Document(DqkColours c, string format, SourceRef source, IReadOnlyList<Canvas> frames)
    {
        int? key = null;
        if (frames.Any(f => f.Clear.Contains(true)))
        {
            var used = new bool[256];
            foreach (var f in frames)
                for (int i = 0; i < f.Pixels.Length; i++)
                    used[f.Pixels[i]] |= !f.Clear[i];
            key = Array.LastIndexOf(used, false);
            if (key < 0)
                throw new FormatException("no colour is free to stand for see-through pixels");
            foreach (var f in frames)
                for (int i = 0; i < f.Pixels.Length; i++)
                    if (f.Clear[i])
                        f.Pixels[i] = (byte)key;
        }
        // Pools' remap holds two colours a byte: an odd range takes one more (TITLE 7's 129).
        bool pad = c.Count % 2 != 0 && format != FormatParts;
        return new ArtDocument
        {
            Format = format,
            PaletteRange = [c.First, c.First + c.Count - (pad ? 0 : 1)],
            PaletteBits = 8,
            EgaFallback = [.. c.Ega.Select(v => (int)v), .. pad ? [0] : (int[])[]],
            Transparent = key,
            Cycles = c.Cycles.Count == 0 ? null
                : [.. c.Cycles.Select(r => new ArtCycle { From = r.First, To = r.First + r.Count - 1, Rate = r.Speed, Down = (r.Flag & 1) != 0 })],
            Source = source,
        };
    }

    private static void Save(Func<string, string> output, string rel, ArtDocument doc, List<(string? Name, Canvas Frame)> frames, byte[] palette)
    {
        foreach (var (name, f) in frames)
        {
            var path = output(name is null ? rel + ".png" : $"{rel}/{name}.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, IndexedPng.Encode(f.Width, f.Height, f.Pixels, palette, doc.Transparent ?? -1));
        }
        ModuleJson.Write(output(rel + ".json"), doc);
    }

    /// <summary>A <see cref="FormatParts"/> document as an HLIB library: part 0 its colours, then each picture under its
    /// number, the other colour sets in the numbers between them.</summary>
    public static byte[] Block(ArtDocument doc, string jsonPath)
    {
        var rel = jsonPath[..^".json".Length];
        if (doc.Frames is not { Count: > 0 } frames || doc.PaletteRange is not { } range || doc.EgaFallback is not { } ega)
            throw new FormatException($"{jsonPath}: not a library of parts");
        int first = range[0], count = range[1] - first + 1;
        byte[] remap = [.. ega.Select(v => (byte)v)];
        byte[] Colours(byte[] rgb, IReadOnlyList<DqkCycle> cycles) => new DqkColours(first, rgb, cycles, remap).Encode();
        var parts = new byte[frames.Max(f => f.Part ?? 0) + 1][];
        byte[]? palette = null;
        foreach (var f in frames)
        {
            var png = File.ReadAllBytes($"{rel}/{Number(f.Part ?? 0)}.png");
            palette ??= IndexedPng.Palette(png);
            var (w, h, px) = IndexedPng.Decode(png);
            if ((w, h) != (f.Width, f.Height))
                throw new FormatException($"{jsonPath}: part {f.Part} is {w}×{h}, the sidecar says {f.Width}×{f.Height}");
            var clear = doc.Transparent is { } key && px.Contains((byte)key) ? Array.ConvertAll(px, p => p == key) : null;
            parts[f.Part ?? 0] = new DqkPicture(DqkArtKind.Planar, w, h, -f.X, -f.Y, px, clear).Encode();
        }
        parts[0] = Colours(palette!.AsSpan(first * 3, count * 3).ToArray(),
            [.. (doc.Cycles ?? []).Select(c => new DqkCycle((byte)(c.Down ? 1 : 0), (byte)c.Rate, (byte)c.From, (byte)(c.To - c.From + 1)))]);
        var sets = new Queue<byte[]>(doc.PaletteSets ?? []);
        for (int i = 1; i < parts.Length; i++)
            parts[i] ??= sets.TryDequeue(out var rgb) ? Colours(rgb, []) : throw new FormatException($"{jsonPath}: part {i} is missing");
        return HlibFile.Build("TILE", parts);
    }

    /// <summary>Checks the module's art against the files: every part of every library shows, pixel for pixel, where the
    /// program puts it, in its own colours.</summary>
    public static RoundTripReport Check(DqkFiles files, GameModule module)
    {
        var r = new RoundTripReport();
        foreach (var lib in Libraries)
            foreach (var set in Sets(files, lib))
                foreach (int n in set.Parts.Keys.Order())
                {
                    r.Count(lib.File);
                    var p = set.Picture(n);
                    if (Fault(module, lib, set, n, p) is { } fault)
                        r.Mismatches.Add($"{lib.File}.TLB {set.Id} part {n}: {fault}");
                }
        r.Count(FontFile);
        if (files.Read(FontFile) is not { } font || module.ArtData(GoldBox.Data.Pod.PodFont.Container, GoldBox.Data.Pod.PodFont.Block) is not { } back
            || !back.AsSpan().SequenceEqual(font))
            r.Mismatches.Add($"{FontFile}: differs from the original");
        return r;
    }

    private static string? Fault(GameModule module, Library lib, PartSet set, int n, DqkPicture p)
    {
        int id = lib.Shape == Shape.Icons ? n : set.Id, index = set.Parts.Keys.Order().ToList().IndexOf(n);
        var name = lib.Bank == 0 ? lib.Container : lib.Container + Number(lib.Bank);
        if (module.ArtSidecar(name, id) is not { Frames: { } frames } doc || module.ArtData(name, id) is not { } block)
            return "not in the module";
        byte[] px;
        ArtFrame f;
        byte[]? rgb = null;
        switch (doc.Format)
        {
            case PodArtImport.FormatStill when GoldBox.Data.Pod.PodStill.TryDecode(block) is { } s:
                f = frames[0];
                px = s.Items[lib.Shape == Shape.Sheet ? index : 0];
                rgb = s.Colours.Rgb6;
                break;
            case PodArtImport.FormatAnimation when GoldBox.Data.Pod.PodAnimation.TryDecode(block) is { } a:
                f = frames[index];
                px = a.Compose(index);
                rgb = a.Colours.Rgb6;
                break;
            case FormatParts:
                f = frames.First(x => x.Part == n);
                var library = new HlibFile(block);
                var q = DqkPicture.Decode(library.Entry(n)!)!;
                px = q.Clear is { } cut ? [.. q.Pixels.Select((v, i) => cut[i] ? (byte)doc.Transparent! : v)] : q.Pixels;
                if (!library.Entry(0)!.AsSpan(8).SequenceEqual((set.Colours ?? throw new InvalidDataException("no colours")).Encode().AsSpan(8)))
                    return "other colours";
                break;
            default:
                return $"format {doc.Format} does not read";
        }
        if (rgb is not null && set.Colours is { } c && !c.Rgb.Select(v => (byte)(v >> 2)).SequenceEqual(rgb.Take(c.Rgb.Length)))
            return "other colours";
        for (int y = 0; y < p.Height; y++)
            for (int x = 0; x < p.Width; x++)
            {
                int at = y * p.Width + x, tx = x - p.X - f.X, ty = y - p.Y - f.Y;
                bool clear = p.Clear?[at] == true;
                if (clear && lib.Shape is Shape.Animation or Shape.Screen)
                    continue; // what is under it shows
                if (tx < 0 || ty < 0 || tx >= f.Width || ty >= f.Height || px[ty * f.Width + tx] != (clear ? doc.Transparent : p.Pixels[at]))
                {
                    if (lib.Shape == Shape.Screen && Later(set, n, x - p.X, y - p.Y))
                        continue;
                    return $"pixel ({x}, {y}) differs";
                }
            }
        return null;
    }

    /// <summary>Whether a later part of a title covers the place.</summary>
    private static bool Later(PartSet set, int n, int x, int y) => set.Parts.Keys.Where(k => k > n).Any(k =>
    {
        var p = set.Picture(k);
        int px = x + p.X, py = y + p.Y;
        return px >= 0 && py >= 0 && px < p.Width && py < p.Height && p.Clear?[py * p.Width + px] != true;
    });

    /// <summary>Pixels at a place from where the program draws the picture, with what stays see-through.</summary>
    private sealed record Canvas(int X, int Y, int Width, int Height, byte[] Pixels, bool[] Clear)
    {
        public Canvas(int x, int y, int width, int height)
            : this(x, y, width, height, new byte[width * height], Enumerable.Repeat(true, width * height).ToArray())
        {
        }

        public static Canvas Of(DqkPicture p) =>
            new(-p.X, -p.Y, p.Width, p.Height, (byte[])p.Pixels.Clone(), (bool[]?)p.Clear?.Clone() ?? new bool[p.Pixels.Length]);

        /// <summary>The pictures drawn one after the other at their places, on the smallest canvas that holds them.</summary>
        public static Canvas Around(IEnumerable<(DqkPicture P, int X, int Y)> pictures)
        {
            var all = pictures.ToList();
            int left = all.Min(a => a.X - a.P.X), top = all.Min(a => a.Y - a.P.Y);
            var c = new Canvas(left, top, all.Max(a => a.X - a.P.X + a.P.Width) - left, all.Max(a => a.Y - a.P.Y + a.P.Height) - top);
            foreach (var (p, x, y) in all)
                c.Draw(p, x, y);
            return c;
        }

        public void Draw(DqkPicture p, int x, int y)
        {
            for (int i = 0; i < p.Pixels.Length; i++)
            {
                int tx = x - p.X - X + i % p.Width, ty = y - p.Y - Y + i / p.Width;
                if (p.Clear?[i] == true || tx < 0 || ty < 0 || tx >= Width || ty >= Height)
                    continue;
                Pixels[ty * Width + tx] = p.Pixels[i];
                Clear[ty * Width + tx] = false;
            }
        }

        public ArtFrame Still(int items) => new() { Width = Width, Height = Height / items, Items = items, X = X, Y = Y };
    }
}

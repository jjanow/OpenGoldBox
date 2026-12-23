using GoldBox.Data.Pod;

namespace GoldBox.Data.Module.Pod;

/// <summary>What <see cref="PodArtImport.Import"/> wrote.</summary>
public sealed class PodArtReport
{
    /// <summary>Still pictures (<c>vga-still</c>).</summary>
    public int Stills { get; set; }
    /// <summary>PIC / SPRIT animations (<c>vga-animation</c>).</summary>
    public int Animations { get; set; }
    /// <summary>The font block (<c>font</c>).</summary>
    public int Fonts { get; set; }
    /// <summary>Blocks kept as bytes (<c>raw</c>): WALLDEF records and anything that did not encode back the same.</summary>
    public int Raw { get; set; }
    /// <summary>The DAX files read (upper case), for the manifest's inputs.</summary>
    public SortedSet<string> Files { get; } = new(StringComparer.Ordinal);
    public List<string> Notes { get; } = [];
    public int Blocks => Stills + Animations + Fonts + Raw;
}

/// <summary>
/// Pools of Darkness DOS art → module (docs/module-format.md section 10, docs/re/pod-art.md section 6):
/// <c>art/dos/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;.png</c> + <c>.json</c> for every block of every art file, container
/// and bank split from the file name as for PoR (<see cref="ArtDocument.SplitName"/>: <c>PIC1</c> → <c>pic/1</c>, <c>CHEAD</c> →
/// <c>chead/0</c>), the way <see cref="GameModule"/> looks art up. Pictures are
/// 8-bit indexed PNG with a 256-entry palette (the block's colours at their screen entries), the sidecar names the
/// range it owns, the EGA remap and the skipped tail; animations are one PNG per stored frame (XOR deltas against the
/// base frame). A block is written as a picture only when it encodes back to its exact bytes; otherwise it is raw.
/// </summary>
public static class PodArtImport
{
    public const string FormatStill = "vga-still";
    public const string FormatAnimation = "vga-animation";
    public const string FormatFont = "font";

    private static readonly byte[] FontPalette = [0, 0, 0, 0xFF, 0xFF, 0xFF];

    /// <summary>
    /// Writes the art of the PoD folder <paramref name="gameDir"/> into the module folder <paramref name="moduleDir"/>
    /// (which may already hold other parts of the module) under <c>art/&lt;variant&gt;/</c>.
    /// </summary>
    public static PodArtReport Import(string gameDir, string moduleDir, string variant = "dos")
    {
        var report = new PodArtReport();
        var written = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in PodArtFiles.Names)
        {
            if (PodArtFiles.Open(gameDir, name) is not { } dax)
            {
                report.Notes.Add($"{name}.DAX not found: no art from it");
                continue;
            }
            report.Files.Add(name + ".DAX");
            var (container, bank) = ArtDocument.SplitName(name);
            foreach (var e in dax.Entries)
            {
                var rel = ArtDocument.PathOf(variant, container, bank, e.Id);
                if (written.TryGetValue(rel, out var other))
                    throw new FormatException($"{name} block {e.Id} and {other} would both be {rel}");
                written[rel] = $"{name} block {e.Id}";
                switch (Write(moduleDir, rel, name, e.Id, dax.Decode(e)))
                {
                    case FormatStill: report.Stills++; break;
                    case FormatAnimation: report.Animations++; break;
                    case FormatFont: report.Fonts++; break;
                    default:
                        report.Raw++;
                        if (!PodArtFiles.IsData(name))
                            report.Notes.Add($"{name} block {e.Id} kept raw: it does not decode and encode back the same");
                        break;
                }
            }
        }
        return report;
    }

    /// <summary>Writes one block at <paramref name="rel"/> (no extension); returns its format, or null when kept raw.</summary>
    public static string? Write(string moduleDir, string rel, string name, int id, byte[] block)
    {
        string Out(string r) => Path.Combine(moduleDir, r.Replace('/', Path.DirectorySeparatorChar));
        var source = new SourceRef { Container = name + ".DAX", Block = id };
        void Png(string r, int w, int h, byte[] px, byte[] pal)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Out(r))!);
            File.WriteAllBytes(Out(r), IndexedPng.Encode(w, h, px, pal));
        }

        if (PodArtFiles.IsData(name))
        {
            ModuleJson.Write(Out(rel + ".json"), new ArtDocument { Raw = block, Source = source });
            return null;
        }
        if (PodArtFiles.IsFont(name, id))
        {
            if (PodFont.Decode(block) is { } glyphs && PodFont.Encode(glyphs).AsSpan().SequenceEqual(block))
            {
                Png(rel + ".png", 8, 8 * glyphs.Count, [.. glyphs.SelectMany(g => g)], FontPalette);
                ModuleJson.Write(Out(rel + ".json"), new ArtDocument
                {
                    Format = FormatFont,
                    Frames = [new ArtFrame { Width = 8, Height = 8, Items = glyphs.Count }],
                    Source = source,
                });
                return FormatFont;
            }
        }
        else if (PodArtFiles.IsAnimation(name))
        {
            if (PodAnimation.TryDecode(block) is { } a && a.Colours.Valid && a.Encode().AsSpan().SequenceEqual(block))
            {
                var pal = a.Colours.ScreenPalette(IndexedPng.EgaPalette);
                for (int i = 0; i < a.Frames.Count; i++)
                    Png(FramePath(rel, true, i), a.Width, a.Height, a.Frames[i].Pixels, pal);
                ModuleJson.Write(Out(rel + ".json"), new ArtDocument
                {
                    Animation = true,
                    Format = FormatAnimation,
                    Frames = [.. a.Frames.Select(f => new ArtFrame
                    {
                        Width = a.Width, Height = a.Height, Items = 1, X = a.X, Y = a.Y, Delay = (uint)f.Delay,
                    })],
                    PaletteRange = [a.Colours.First, a.Colours.First + a.Colours.Count - 1],
                    EgaFallback = [.. a.Colours.EgaFallback().Select(v => (int)v)],
                    PaletteTail = a.Colours.Tail,
                    Delta = "xor",
                    BaseFrame = a.BaseFrame,
                    LoopFrame = a.LoopFrame,
                    Source = source,
                });
                return FormatAnimation;
            }
        }
        else if (PodStill.TryDecode(block) is { } s && s.Colours.Valid && s.Items.Count > 0 && s.Width > 0 && s.Height > 0
                 && s.Encode().AsSpan().SequenceEqual(block))
        {
            Png(rel + ".png", s.Width, s.Height * s.Items.Count, [.. s.Items.SelectMany(x => x)],
                s.Colours.ScreenPalette(IndexedPng.EgaPalette));
            ModuleJson.Write(Out(rel + ".json"), new ArtDocument
            {
                Format = FormatStill,
                Frames = [new ArtFrame { Width = s.Width, Height = s.Height, Items = s.Items.Count, X = s.X, Y = s.Y }],
                PaletteRange = [s.Colours.First, s.Colours.First + s.Colours.Count - 1],
                EgaFallback = [.. s.Colours.EgaFallback().Select(v => (int)v)],
                PaletteTail = s.Colours.Tail,
                Source = source,
            });
            return FormatStill;
        }
        ModuleJson.Write(Out(rel + ".json"), new ArtDocument { Raw = block, Source = source });
        return null;
    }

    /// <summary>The PNG of frame <paramref name="frame"/>: <c>&lt;id&gt;.png</c>, or <c>&lt;id&gt;/&lt;frame&gt;.png</c> in an animation.</summary>
    public static string FramePath(string rel, bool animation, int frame) =>
        animation ? $"{rel}/{frame.ToString(System.Globalization.CultureInfo.InvariantCulture)}.png" : rel + ".png";

    /// <summary>The still picture of a <c>vga-still</c> document whose JSON is at <paramref name="jsonPath"/>.</summary>
    public static PodStill ReadStill(ArtDocument doc, string jsonPath)
    {
        var f = doc.Frames![0];
        var colours = Colours(doc, jsonPath, out var png);
        var items = new List<byte[]>(f.Items);
        if (f.Items > 0 && f.Width > 0 && f.Height > 0)
        {
            var (w, h, px) = IndexedPng.Decode(png!);
            if (w != f.Width || h != f.Height * f.Items)
                throw new FormatException($"{jsonPath}: the PNG is {w}×{h}, the sidecar says {f.Width}×{f.Height}×{f.Items}");
            for (int k = 0; k < f.Items; k++)
                items.Add(px.AsSpan(k * f.Width * f.Height, f.Width * f.Height).ToArray());
        }
        return new PodStill(f.Width, f.Height, f.X, f.Y, colours, items);
    }

    /// <summary>The animation of a <c>vga-animation</c> document whose JSON is at <paramref name="jsonPath"/>.</summary>
    public static PodAnimation ReadAnimation(ArtDocument doc, string jsonPath)
    {
        var rel = jsonPath[..^".json".Length];
        var colours = Colours(doc, jsonPath, out _);
        var frames = new List<PodAnimationFrame>(doc.Frames!.Count);
        for (int i = 0; i < doc.Frames.Count; i++)
        {
            var f = doc.Frames[i];
            var (w, h, px) = IndexedPng.Decode(File.ReadAllBytes(FramePath(rel, true, i)));
            if (w != f.Width || h != f.Height)
                throw new FormatException($"{jsonPath}: frame {i} PNG is {w}×{h}, the sidecar says {f.Width}×{f.Height}");
            frames.Add(new PodAnimationFrame((int)(f.Delay ?? 0), px));
        }
        if (doc.Delta is null) // whole frames (the Dark Queen's): a PoD block holds deltas
        {
            var whole = frames[doc.BaseFrame ?? 0].Pixels;
            for (int i = 0; i < frames.Count; i++)
                if (i != (doc.BaseFrame ?? 0))
                    frames[i] = frames[i] with { Pixels = [.. frames[i].Pixels.Zip(whole, (a, b) => (byte)(a ^ b))] };
        }
        var f0 = doc.Frames[0];
        return new PodAnimation(f0.Width, f0.Height, f0.X, f0.Y, colours, doc.BaseFrame ?? 0, doc.LoopFrame ?? 0, frames);
    }

    /// <summary>The original block bytes of a PoD art document (round trip).</summary>
    public static byte[] Block(ArtDocument doc, string jsonPath)
    {
        if (doc.Raw is { } raw)
            return raw;
        var rel = jsonPath[..^".json".Length];
        return doc.Format switch
        {
            FormatStill => ReadStill(doc, jsonPath).Encode(),
            FormatAnimation => ReadAnimation(doc, jsonPath).Encode(),
            FormatFont => FontBlock(doc, rel),
            Dqk.DqkArtImport.FormatParts => Dqk.DqkArtImport.Block(doc, jsonPath),
            _ => throw new FormatException($"{jsonPath}: not a PoD art document (format {doc.Format ?? "null"})"),
        };
    }

    private static byte[] FontBlock(ArtDocument doc, string rel)
    {
        var (w, h, px) = IndexedPng.Decode(File.ReadAllBytes(rel + ".png"));
        int n = doc.Frames![0].Items;
        if (w != 8 || h != 8 * n)
            throw new FormatException($"{rel}.png: the font PNG is {w}×{h}, not 8×{8 * n}");
        return PodFont.Encode([.. Enumerable.Range(0, n).Select(g => px.AsSpan(g * 64, 64).ToArray())]);
    }

    private static PodColours Colours(ArtDocument doc, string jsonPath, out byte[]? firstPng)
    {
        var rel = jsonPath[..^".json".Length];
        var range = doc.PaletteRange ?? throw new FormatException($"{jsonPath}: no paletteRange");
        int first = range[0], count = range[1] - range[0] + 1;
        var path = doc.Animation ? FramePath(rel, true, 0) : rel + ".png";
        firstPng = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var rgb = firstPng is null ? null
            : doc.PaletteBits == 8 ? [.. IndexedPng.Palette(firstPng).AsSpan(first * 3, count * 3).ToArray().Select(v => (byte)(v >> 2))]
            : PodColours.Rgb6From(IndexedPng.Palette(firstPng), first, count);
        if (rgb is null)
            throw new FormatException($"{jsonPath}: the PNG palette does not hold 6-bit colours {first}–{range[1]}");
        var ega = doc.EgaFallback ?? throw new FormatException($"{jsonPath}: no egaFallback");
        return new PodColours(first, count, rgb, PodColours.RemapOf(ega),
            doc.PaletteTail ?? new byte[doc.Animation ? 4 : PodStill.TailLength(first, count)]);
    }
}

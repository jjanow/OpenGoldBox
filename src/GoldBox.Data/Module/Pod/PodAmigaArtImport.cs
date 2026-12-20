using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness Amiga v1.0's art into a PoD module (docs/re/pod-amiga-art.md section 5): every picture of the
/// Amiga libraries that DOS (v1.10, VGA) has a block of the same id for, written as <c>art/amiga/&lt;container&gt;/
/// &lt;bank&gt;/&lt;id&gt;</c> in DOS's layout (the DOS block's frames, sizes, items, positions, delays, base and loop
/// frame), with the Amiga's own pixels and palette:
/// <list type="bullet">
/// <item><c>format</c> <see cref="Format"/>: 8-bit indexed PNGs whose 33 palette entries are the 32 Amiga pens and
/// index <see cref="Hole"/>, see-through (tRNS), where a masked or sparse tile leaves the screen alone or a sprite tile
/// does not reach; every frame of an animation whole (no XOR delta).</item>
/// <item>The palette is the game palette (<c>ALWAYS.TLB</c> 0, 32 colours); a PIC, BIGPIC or SPRIT picture takes
/// pens 1–3 and 19–31 from its own palette entry (PoD <c>h0:1c57e</c> + <c>h0:1c5e8</c>,
/// <see cref="PodAmigaArt.PicturePens"/>). The 3D view, the icons and the combat grounds show in the game palette
/// (the view's <c>h0:3b374</c> clears the picture palette; the libraries' own palette entries are not set). Pens 6 and
/// 16 are a presentation choice (s193, <see cref="SetPens6And16"/>): who sets them in play is not found
/// (pod-amiga-art.md section 2).</item>
/// <item>Sprites: SPRIT tile k (cropped) is DOS frame k, placed at minus its column and row offsets in DOS's 88 × 88
/// frame (the draw <c>h0:2da52</c> puts tile k at text cell (3, 3) less the offsets; 86 of 87 tiles fit DOS's frame
/// there exactly by mask).</item>
/// </list>
/// A library picture whose tile count or size differs from DOS's block is left to DOS (named in the report).
/// </summary>
public static class PodAmigaArtImport
{
    public const string Variant = PorAmigaArt.Variant;
    public const string DosLayout = "dos";
    /// <summary>The documents' <c>format</c>: 32-colour indexed frames, whole, hole at <see cref="Hole"/>.</summary>
    public const string Format = "amiga-32";
    /// <summary>The PNG index of a see-through pixel (after the 32 pens).</summary>
    public const byte Hole = 32;

    internal enum Shape { Still, Animation, Sprite }

    /// <summary>The libraries the import reads: file, DOS container and bank, art category, shape, own palette pens.</summary>
    internal static readonly (string File, string Container, int Bank, string Category, Shape Shape, bool Own)[] Libraries =
    [
        ("8X8D.TLB", "8x8d", 1, "wall", Shape.Still, false),
        ("8X8DA.TLB", "8x8d", 0, "wall", Shape.Still, false),
        ("BACK.TLB", "back", 1, "wall", Shape.Still, false),
        ("SKYGRND.TLB", "skygrnd", 0, "wall", Shape.Still, false),
        ("PIC.TLB", "pic", 1, "picture", Shape.Animation, true),
        ("BIGPIC.TLB", "bigpic", 1, "picture", Shape.Still, true),
        ("CPIC.TLB", "cpic", 1, "icon", Shape.Still, false),
        ("CHEAD.TLB", "chead", 0, "icon", Shape.Still, false),
        ("CBODY.TLB", "cbody", 0, "icon", Shape.Still, false),
        ("COMSPR.TLB", "comspr", 0, "icon", Shape.Still, false),
        ("SPRIT.TLB", "sprit", 1, "sprite", Shape.Sprite, true),
        ("DUNGCOM.TLB", "dungcom", 0, "combatGround", Shape.Still, false),
        ("WILDCOM.TLB", "wildcom", 0, "combatGround", Shape.Still, false),
    ];

    /// <summary>The art category of a container (any case), or null.</summary>
    public static string? Category(string container) =>
        Libraries.FirstOrDefault(l => l.Container.Equals(container, StringComparison.OrdinalIgnoreCase)).Category;

    /// <summary>
    /// The variant "Best" uses per category (s141's rule, the better-looking set; pod-amiga-art.md section 4): DOS's VGA
    /// for every category. The Amiga's pictures are DOS's drawings (one Amiga pen per VGA colour on 92–100 % of the
    /// pixels) cut down to 32 colours (pictures: 84 VGA colours on average, Amiga 20).
    /// </summary>
    public static Dictionary<string, string> BestDefaults() =>
        Libraries.Select(l => l.Category).Distinct().Order(StringComparer.Ordinal).ToDictionary(c => c, _ => "dos");

    /// <summary>One block the import writes: where, its frames (whole, Amiga pens, <see cref="Hole"/>) and palette.</summary>
    public sealed record Block(string Container, int Bank, int Id, string Source, ArtDocument Dos, IReadOnlyList<byte[]> Frames, byte[] Palette);

    /// <summary>The blocks the import writes for the module at <paramref name="moduleRoot"/> (its DOS art the template), and what it leaves out.</summary>
    public static (List<Block> Blocks, List<string> Skipped, List<string> Files) Build(string amigaDir, string moduleRoot)
    {
        var files = CotabAmigaArt.Files(amigaDir);
        var always = files.FirstOrDefault(p => Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"PoD Amiga: ALWAYS.TLB (disk 1) not found in {amigaDir}");
        var game = CotabAmigaTile.Parse(CotabAmigaLibrary.Read(File.ReadAllBytes(always)).Entries[0].Data).PaletteRgb();
        if (game.Length < 96)
            throw new FormatException("PoD Amiga: ALWAYS.TLB entry 0 is not the 32-colour game palette");
        var blocks = new List<Block>();
        var skipped = new List<string>();
        var read = new List<string> { always };
        foreach (var lib in Libraries)
            foreach (var path in files.Where(p => Path.GetFileName(p).Equals(lib.File, StringComparison.OrdinalIgnoreCase)))
            {
                read.Add(path);
                var library = CotabAmigaLibrary.Read(File.ReadAllBytes(path));
                var seen = new HashSet<int>();
                foreach (var (id, entry) in library.Index)
                {
                    if (!seen.Add(id) || entry >= library.Entries.Count)
                        continue;
                    var e = library.Entries[entry];
                    var tiles = Tiles(e, library.Type);
                    if (tiles.Count == 0)
                        continue;
                    string where = $"{lib.File} {id}";
                    var dosRel = ArtDocument.PathOf("dos", lib.Container, lib.Bank, id) + ".json";
                    var dosPath = Path.Combine(moduleRoot, dosRel.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(dosPath) || ModuleJson.Read<ArtDocument>(dosPath) is not { Frames: { Count: > 0 } dosFrames } dos)
                    {
                        skipped.Add($"{where}: no DOS block");
                        continue;
                    }
                    var palette = (byte[])game.Clone();
                    var own = OwnPalette(e, library.Type) is { Length: >= 96 } o ? o : null;
                    if (lib.Own && own is not null)
                        foreach (int k in PodAmigaArt.PicturePens)
                            own.AsSpan(3 * k, 3).CopyTo(palette.AsSpan(3 * k));
                    SetPens6And16(palette, lib.Category == "combatGround" ? own : null);
                    var frames = lib.Shape switch
                    {
                        Shape.Still => Still(tiles, dosFrames),
                        Shape.Animation => Animation(tiles, dosFrames),
                        _ => Sprite(tiles, dosFrames),
                    };
                    if (frames is null)
                    {
                        skipped.Add($"{where}: {tiles.Count} tiles ({tiles[0].Width}×{tiles[0].Height}), DOS {dosFrames.Count} frames of {dosFrames[0].Items} items ({dosFrames[0].Width}×{dosFrames[0].Height})");
                        continue;
                    }
                    blocks.Add(new Block(lib.Container, lib.Bank, id, lib.File, dos, frames, palette));
                }
            }
        return (blocks, skipped, read);
    }

    /// <summary>The grey every in-game library's palette has in pen 6 (<c>ALWAYS.TLB</c> 0 has 0x88 there).</summary>
    public static readonly byte[] Pen6 = [0xAA, 0xAA, 0xAA];

    /// <summary>
    /// Pens 6 and 16, a presentation choice (s193; who sets them in play is not found, pod-amiga-art.md section 2): pen 6
    /// is <see cref="Pen6"/>, the grey every in-game library carries; pen 16 is a combat ground's own (its library
    /// entry's palette: a ground colour per set, as Curse's ground pen 8), else <c>ALWAYS.TLB</c> 0's.
    /// </summary>
    internal static void SetPens6And16(byte[] palette, byte[]? groundOwn)
    {
        Pen6.CopyTo(palette.AsSpan(3 * 6));
        if (groundOwn is { Length: >= 96 })
            groundOwn.AsSpan(3 * 16, 3).CopyTo(palette.AsSpan(3 * 16));
    }

    /// <summary>A still: the id's tiles are the DOS frame's items (same size, same count), stacked top to bottom.</summary>
    private static List<byte[]>? Still(List<CotabAmigaTile> tiles, List<ArtFrame> dos)
    {
        if (dos.Count != 1 || dos[0].Items != tiles.Count || tiles.Any(t => t.Width != dos[0].Width || t.Height != dos[0].Height))
            return null;
        return [[.. tiles.SelectMany(t => Pens(t.Decode()))]];
    }

    /// <summary>A PIC: tile k is DOS frame k, whole (PoD's Amiga PIC tiles are all full frames, no overlays).</summary>
    private static List<byte[]>? Animation(List<CotabAmigaTile> tiles, List<ArtFrame> dos)
    {
        if (dos.Count != tiles.Count || tiles.Zip(dos).Any(p => p.First.Width != p.Second.Width || p.First.Height != p.Second.Height || p.Second.Items != 1))
            return null;
        return [.. tiles.Select(t => Pens(t.Decode()))];
    }

    /// <summary>A sprite: tile k placed in DOS frame k at minus its column and row offsets, the rest <see cref="Hole"/>.</summary>
    private static List<byte[]>? Sprite(List<CotabAmigaTile> tiles, List<ArtFrame> dos)
    {
        if (dos.Count != tiles.Count)
            return null;
        var o = new List<byte[]>();
        for (int k = 0; k < tiles.Count; k++)
        {
            var (t, d) = (tiles[k], dos[k]);
            int ox = -t.ColumnOffset, oy = -t.RowOffset;
            if (d.Items != 1 || ox < 0 || oy < 0 || ox + t.Width > d.Width || oy + t.Height > d.Height)
                return null;
            var px = Pens(t.Decode());
            var frame = new byte[d.Width * d.Height];
            Array.Fill(frame, Hole);
            for (int y = 0; y < t.Height; y++)
                for (int x = 0; x < t.Width; x++)
                    if (px[y * t.Width + x] != Hole)
                        frame[(y + oy) * d.Width + x + ox] = px[y * t.Width + x];
            o.Add(frame);
        }
        return o;
    }

    /// <summary>The tile's pens, a hole as <see cref="Hole"/>.</summary>
    private static byte[] Pens(byte[] px)
    {
        for (int i = 0; i < px.Length; i++)
            if (px[i] == CotabAmigaTile.Transparent)
                px[i] = Hole;
        return px;
    }

    private static List<CotabAmigaTile> Tiles(CotabAmigaLibraryEntry e, string type)
    {
        if (e.Library is { } child)
            return [.. child.Items.SelectMany(x => Tiles(x, child.Type))];
        if (type != "TILE")
            return [];
        var t = CotabAmigaTile.Parse(e.Data);
        return t.Kind == CotabAmigaTileKind.Palette ? [] : [t];
    }

    private static byte[]? OwnPalette(CotabAmigaLibraryEntry e, string type)
    {
        if (e.Library is { } child)
            return child.Items.Select(x => OwnPalette(x, child.Type)).FirstOrDefault(p => p is not null);
        if (type != "TILE")
            return null;
        var t = CotabAmigaTile.Parse(e.Data);
        return t.Kind == CotabAmigaTileKind.Palette ? t.PaletteRgb() : null;
    }

    /// <summary>The 33-entry PNG palette: the 32 pens, then the hole (magenta, see-through).</summary>
    private static byte[] PngPalette(byte[] pens)
    {
        var p = new byte[99];
        pens.AsSpan(0, 96).CopyTo(p);
        p[96] = 0xFF;
        p[98] = 0xFF;
        return p;
    }

    /// <summary>Writes the Amiga art into <paramref name="moduleRoot"/> (a PoD module whose DOS art is written).</summary>
    public static CotabAmigaArtReport Import(string amigaDir, string moduleRoot)
    {
        if (!PodAmigaArt.IsPod(amigaDir))
            throw new FormatException($"{amigaDir}: not Pools of Darkness Amiga's disks (no pod.mx / pod.fon)");
        var report = new CotabAmigaArtReport();
        var (blocks, skipped, files) = Build(amigaDir, moduleRoot);
        report.Skipped.AddRange(skipped);
        foreach (var f in files.Distinct().Order(StringComparer.Ordinal))
            report.Inputs.Add(new ModuleInput
            {
                File = "amiga/" + Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f),
                Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))),
            });
        foreach (var b in blocks)
        {
            Write(moduleRoot, b);
            report.Pictures++;
        }
        return report;
    }

    private static void Write(string moduleRoot, Block b)
    {
        var rel = ArtDocument.PathOf(Variant, b.Container, b.Bank, b.Id);
        string Out(string r) => Path.Combine(moduleRoot, r.Replace('/', Path.DirectorySeparatorChar));
        var dos = b.Dos;
        var pal = PngPalette(b.Palette);
        for (int i = 0; i < b.Frames.Count; i++)
        {
            var f = dos.Frames![i];
            var png = Out(PodArtImport.FramePath(rel, dos.Animation, i));
            Directory.CreateDirectory(Path.GetDirectoryName(png)!);
            File.WriteAllBytes(png, IndexedPng.Encode(f.Width, f.Height * f.Items, b.Frames[i], pal, Hole));
        }
        ModuleJson.Write(Out(rel + ".json"), new ArtDocument
        {
            Animation = dos.Animation,
            Frames = [.. dos.Frames!.Select(f => new ArtFrame { Width = f.Width, Height = f.Height, Items = f.Items, X = f.X, Y = f.Y, Delay = f.Delay })],
            Layout = DosLayout,
            Format = Format,
            PaletteRange = [0, 31],
            BaseFrame = dos.BaseFrame,
            LoopFrame = dos.LoopFrame,
            Source = new SourceRef { Container = b.Source, Block = b.Id },
        });
    }

    /// <summary>
    /// Round trip: every block the import would write is in the module with the same frames (pixel for pixel) and
    /// palette, and nothing else is under <c>art/amiga</c>.
    /// </summary>
    public static RoundTripReport Check(string amigaDir, GameModule module)
    {
        var r = new RoundTripReport();
        var root = module.Modules.Main.Root;
        var (blocks, _, _) = Build(amigaDir, root);
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in blocks)
        {
            r.Count("AMIGA ART");
            var rel = ArtDocument.PathOf(Variant, b.Container, b.Bank, b.Id);
            expected.Add(rel + ".json");
            var path = Path.Combine(root, (rel + ".json").Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                r.Mismatches.Add($"amiga {b.Container} {b.Bank} {b.Id}: missing in the module");
                continue;
            }
            var doc = ModuleJson.Read<ArtDocument>(path);
            bool same = doc.Layout == DosLayout && doc.Format == Format && doc.Frames is { } fr && fr.Count == b.Frames.Count;
            var want = PngPalette(b.Palette);
            for (int i = 0; same && i < b.Frames.Count; i++)
            {
                var png = File.ReadAllBytes(Path.Combine(root, PodArtImport.FramePath(rel, doc.Animation, i).Replace('/', Path.DirectorySeparatorChar)));
                var (w, h, px) = IndexedPng.Decode(png);
                same = w == doc.Frames![i].Width && h == doc.Frames[i].Height * doc.Frames[i].Items
                       && px.AsSpan().SequenceEqual(b.Frames[i]) && IndexedPng.Palette(png) is { } pal && pal.AsSpan(0, 99).SequenceEqual(want);
            }
            if (!same)
                r.Mismatches.Add($"amiga {b.Container} {b.Bank} {b.Id}: frames or palette differ from the Amiga library");
        }
        var amigaRoot = Path.Combine(root, "art", Variant);
        if (Directory.Exists(amigaRoot))
            foreach (var f in Directory.EnumerateFiles(amigaRoot, "*.json", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/');
                if (!expected.Contains(rel))
                    r.Mismatches.Add($"{rel}: not an Amiga block the import writes");
            }
        return r;
    }
}

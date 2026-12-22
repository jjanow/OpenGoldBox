using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights of Krynn Amiga v1.0's art into a module (docs/re/dkk-amiga-art.md), as Champions of Krynn's import does it
/// (<see cref="CokAmigaArtImport"/>, whose documents, party cells and round trip it uses): every DOS picture block with an
/// Amiga picture gets <c>art/amiga/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;</c> in DOS layout.
/// <para>
/// Pens: 0 is black, 16 see-through, 17 to 31 the EGA colours, 1 to 15 the picture's own. The walls, backdrops and party
/// icons use the EGA pens only, so their documents have DOS's colour numbers; the others keep the 32 colours, with the
/// see-through pen moved to DOS's 0 in the icons and sprites.
/// </para>
/// All ids are alone in their container (no two banks differ), so every document is bank 0 but the wall tiles', which keep
/// DOS's bank.
/// </summary>
public static class DkkAmigaArtImport
{
    public const string Variant = CokAmigaArtImport.Variant;

    /// <summary>Written last into the module's folder: the art under <c>art/amiga</c> is whole.</summary>
    public const string Done = CokAmigaArtImport.Done;

    /// <summary>How a family's pens become a document's: DOS's colour numbers; the picture's 32 colours as they are; the same with
    /// the see-through pen at 0 and black at 16 (icons); a sprite's (black at 13, which the drawers turn black).</summary>
    private enum Pens { Ega, Own, Icon, Sprite }

    private sealed record Family(string Container, string Category, Pens Pens);

    private static readonly Family[] Families =
    [
        new("8x8d", "wall", Pens.Ega),
        new("back", "wall", Pens.Ega),
        new("skygrnd", "wall", Pens.Ega),
        new("pic", "picture", Pens.Own),
        new("bigpic", "picture", Pens.Own),
        new("cpic", "icon", Pens.Icon),
        new("comspr", "icon", Pens.Icon),
        new("sprit", "sprite", Pens.Sprite),
        new("dungcom", "combatGround", Pens.Own),
        new("wildcom", "combatGround", Pens.Own),
        new("title", "title", Pens.Own),
        new("chead", "icon", Pens.Ega),
        new("cbody", "icon", Pens.Ega),
    ];

    private const string SmallSheet = "CHARS.LBM", LargeSheet = "CHART.LBM", Backdrops = "BACK1.DAA", WallFile = "WALLDEF1.DAX";

    /// <summary>The title files by DOS TITLE block: the publisher's page, the picture and its two overlays.</summary>
    private static readonly (int Id, string File)[] TitleFiles = [(1, "TITLE0.LBM"), (2, "TITLE1.LBM"), (3, "TITLE1A.LBM"), (4, "TITLE1B.LBM")];

    /// <summary>
    /// The Amiga's BACK1 block that is a DOS backdrop's picture (compared pixel for pixel; BACK 6 has DOS's sky over ground in
    /// other colours). The Amiga program shows other blocks for wall sets 2, 3, 4 and 6 (<c>h14:1274</c>) and another
    /// night sky (12): not taken over, the module keeps DOS's choice of picture.
    /// </summary>
    private static readonly Dictionary<(string Container, int Id), int> BackdropOf = new()
    {
        [("back", 1)] = 1, [("back", 2)] = 3, [("back", 3)] = 4, [("back", 4)] = 6, [("back", 5)] = 8, [("back", 6)] = 9, [("back", 7)] = 10,
        [("skygrnd", 1)] = 11, [("skygrnd", 2)] = 0,
    };

    private static readonly string[] Files =
    [
        "8X8D1.DAA", Backdrops, "BIGPIC1.DAA", "BIGPIC2.DAA", "COMSPR.DAA", "CPIC1.DAA", "DUNGCOM.DAA", "PIC1.DAA", "PIC2.DAA", "SPRIT1.DAA",
        "WILDCOM.DAA", SmallSheet, LargeSheet, .. TitleFiles.Select(t => t.File), WallFile,
    ];

    /// <summary>The art category of a container (any case), or null where DOS alone draws.</summary>
    public static string? Category(string container) =>
        Families.FirstOrDefault(f => f.Container.Equals(container, StringComparison.OrdinalIgnoreCase))?.Category;

    /// <summary>The variant "Best" uses per category (docs/re/dkk-amiga-art.md section 6: the Amiga for every one).</summary>
    public static Dictionary<string, string> BestDefaults() =>
        Families.Select(f => f.Category).Distinct().Order(StringComparer.Ordinal).ToDictionary(c => c, _ => Variant);

    /// <summary>The files the import reads under <paramref name="amigaDir"/>, sorted by name, one per name (the two disks' common
    /// files are the same). These are the cache key's inputs.</summary>
    public static IReadOnlyList<string> InputFiles(string amigaDir) =>
        [.. CokAmigaArt.Files(amigaDir).Where(p => Files.Contains(Path.GetFileName(p).ToUpperInvariant()))
            .DistinctBy(p => Path.GetFileName(p).ToUpperInvariant()).OrderBy(p => Path.GetFileName(p).ToUpperInvariant(), StringComparer.Ordinal)];

    /// <summary>The names of the files a whole set has that <paramref name="amigaDir"/> lacks.</summary>
    public static IReadOnlyList<string> Missing(string amigaDir)
    {
        var have = InputFiles(amigaDir).Select(p => Path.GetFileName(p).ToUpperInvariant()).ToHashSet();
        return [.. Files.Where(n => !have.Contains(n))];
    }

    /// <summary>
    /// The documents for the module at <paramref name="moduleRoot"/> (its DOS art decides ids, banks and shapes), the DOS blocks
    /// left without one and the Amiga blocks not used, each with the reason.
    /// </summary>
    public static (List<CokAmigaArtImport.Block> Blocks, List<string> DosOnly, List<string> AmigaOnly) Build(string amigaDir, string moduleRoot)
    {
        if (Missing(amigaDir) is { Count: > 0 } missing)
            throw new FileNotFoundException($"Death Knights of Krynn Amiga: {string.Join(", ", missing)} not found in {amigaDir}");
        var pictures = new Dictionary<(string Container, int Id), (string File, CokAmigaPicture Picture)>();
        var sheets = new Dictionary<string, CokAmigaPicture>();
        foreach (var path in InputFiles(amigaDir))
        {
            var name = Path.GetFileName(path).ToUpperInvariant();
            if (name == WallFile)
                continue; // Layouts
            var bytes = File.ReadAllBytes(path);
            if (name is SmallSheet or LargeSheet)
                sheets[name] = EgaSheet(CokAmigaArt.ReadIlbm(bytes));
            else if (TitleFiles.FirstOrDefault(t => t.File == name) is { File: not null } title)
                pictures[("title", title.Id)] = (name, CokAmigaArt.ReadIlbm(bytes));
            else
                foreach (var (id, picture) in DkkAmigaArt.Read(name, bytes))
                    // PIC 5, 24, 60, 78 and 96 are on both disks, the same (DkkAmigaArtTests).
                    pictures.TryAdd((ArtDocument.SplitName(Path.GetFileNameWithoutExtension(name)).Container.ToLowerInvariant(), id),
                        (name, picture ?? throw new DaxFormatException($"{name} {id}: does not unpack")));
        }

        var blocks = new List<CokAmigaArtImport.Block>();
        List<string> dosOnly = [], amigaOnly = [];
        var used = new HashSet<(string, int)>();
        foreach (var family in Families)
            foreach (var (id, banks) in CokAmigaArtImport.DosBlocks(moduleRoot, family.Container))
            {
                var label = $"{family.Container.ToUpperInvariant()} {id}";
                var (dosBank, dos) = banks.First();
                if (family.Container is "chead" or "cbody")
                {
                    if (CokAmigaArtImport.PartyCell(family.Container, id) is var (sheet, cell) && CokAmigaArtImport.Cell(sheets[sheet], cell) is { } part)
                        blocks.Add(new(family.Container, 0, id, sheet, false, [part], [.. IndexedPng.EgaPalette, .. IndexedPng.EgaPalette]));
                    else
                        dosOnly.Add($"{label}: no cell on the Amiga sheets");
                    continue;
                }
                List<(string, int)> keys = family.Container switch
                {
                    "8x8d" when id < 200 => [.. Enumerable.Range(0, 4).Select(k => ("8x8d", id + 20 * k))], // 256 tiles in four blocks
                    "back" or "skygrnd" => [("back", BackdropOf.GetValueOrDefault((family.Container, id), -1))],
                    _ => [(family.Container, id)],
                };
                if (!keys.All(pictures.ContainsKey))
                {
                    dosOnly.Add($"{label}: not on the Amiga disks");
                    continue;
                }
                used.UnionWith(keys);
                var found = keys.Select(k => pictures[k]).ToList();
                var picture = found[0].Picture;
                var frames = family.Container switch
                {
                    "pic" => Animation(picture, dos),
                    "sprit" => Sprite(picture, dos),
                    _ => Still(family, found.Select(f => f.Picture), dos[0]),
                };
                if (frames is null)
                    dosOnly.Add($"{label}: the Amiga picture has another shape");
                else
                    blocks.Add(new(family.Container, family.Container == "8x8d" ? dosBank : 0, id, found[0].File, family.Container is "pic" or "sprit",
                        frames, Palette(family.Pens, picture)));
                if (family.Container is "wildcom" && frames is not null && picture.Items > dos[0].Items.Count)
                    amigaOnly.Add($"{label} items {dos[0].Items.Count} to {picture.Items - 1}: DOS has fewer");
            }
        // DOS's wall sets 1 to 7 count 255 tiles and hold 256: where the module keeps such a block raw there is no picture to overlay.
        foreach (var (id, bank) in RawWalls(moduleRoot))
        {
            if (!pictures.ContainsKey(("8x8d", id)))
            {
                dosOnly.Add($"8X8D {id} bank {bank}: not on the Amiga disks"); // 201, the font
                continue;
            }
            dosOnly.Add($"8X8D {id} bank {bank}: a data block in the module, DOS's tiles are drawn (the Amiga's are the same)");
            used.UnionWith(Enumerable.Range(0, 4).Select(k => ("8x8d", id + 20 * k)));
        }
        amigaOnly.AddRange(pictures.Where(p => !used.Contains(p.Key)).OrderBy(p => p.Key).Select(p => $"{p.Value.File} {p.Key.Id}: no DOS block"));
        return (blocks, dosOnly, amigaOnly);
    }

    private static IEnumerable<(int Id, int Bank)> RawWalls(string root) =>
        from bank in Enumerable.Range(0, 10)
        let dir = Path.GetDirectoryName(Path.Combine(root, ArtDocument.PathOf("dos", "8x8d", bank, 0).Replace('/', Path.DirectorySeparatorChar)))!
        where Directory.Exists(dir)
        from path in Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal)
        where int.TryParse(Path.GetFileNameWithoutExtension(path), out _) && ModuleJson.Read<ArtDocument>(path).Raw is not null
        select (int.Parse(Path.GetFileNameWithoutExtension(path)), bank);

    /// <summary>
    /// A still in DOS's shape, or null when it does not go in. Icons take DOS's size: CPIC 0's last column is empty and 45,
    /// 49 (and their attack pictures) are a row lower than DOS's. A title overlay keeps its 88 rows (its lettering stands four
    /// rows lower than DOS's in 80), the wild ground its first 38 items.
    /// </summary>
    private static List<DaxPicture>? Still(Family family, IEnumerable<CokAmigaPicture> pictures, DaxPicture dos)
    {
        var items = new List<byte[]>();
        int w = dos.Width, h = dos.Height;
        foreach (var p in pictures)
            if (family.Container == "8x8d" && p.Height == h)
                items.AddRange(DkkAmigaArt.Tiles(p, w));
            else if (family.Container == "title" && p.Width == w && p.Height >= h)
            {
                h = p.Height;
                items.AddRange(p.Frames[0]);
            }
            else if (family.Pens == Pens.Icon)
                foreach (var px in p.Frames[0])
                    items.Add(Resize(px, p.Width, w, h) ?? []);
            else if (p.Width == w && p.Height == h)
                items.AddRange(p.Frames[0]);
        if (items.Count < dos.Items.Count || items.Any(i => i.Length != w * h))
            return null;
        var o = items.Take(dos.Items.Count).Select(px => Move(px, family.Pens)).ToList();
        return o.Contains(null) ? null : [DaxPicture.Create(w, h, dos.X, dos.Y, o!)];
    }

    /// <summary>The picture at another size, see-through where it does not reach; null when a drawn pixel would be cut off.</summary>
    private static byte[]? Resize(byte[] px, int from, int w, int h)
    {
        var o = Enumerable.Repeat(DkkAmigaArt.Hole, w * h).ToArray();
        for (int i = 0; i < px.Length; i++)
            if (i % from < w && i / from < h)
                o[i / from * w + i % from] = px[i];
            else if (px[i] != DkkAmigaArt.Hole)
                return null;
        return o;
    }

    /// <summary>
    /// An animation with the Amiga's own frames (eight pictures have another number than DOS's), the later ones as changes to the
    /// first. Delays: the Amiga program waits a frame's delay before it shows that frame (<c>h10:7fc</c>), DOS after, so
    /// each is moved one frame back; a stored 1 means at once (every picture but 96), which on the Amiga lasts as long as the
    /// unpacking and drawing takes, so those frames take the delay of the DOS frame they are most like.
    /// </summary>
    private static List<DaxPicture>? Animation(CokAmigaPicture a, IReadOnlyList<DaxPicture> dos)
    {
        if (a.Width != dos[0].Width || a.Height != dos[0].Height || a.Items != 1 || dos[0].Items.Count != 1)
            return null;
        var whole = dos.Select((d, i) => i == 0 ? d
            : DaxPicture.Create(d.Width, d.Height, d.X, d.Y, [[.. d.Items[0].Zip(dos[0].Items[0], (x, y) => (byte)(x ^ y))]], delay: d.Delay)).ToList();
        var first = a.Frames[0][0];
        var o = new List<DaxPicture>();
        for (int f = 0; f < a.Frames.Count; f++)
        {
            var px = a.Frames[f][0];
            uint delay = (uint)a.Delays[(f + 1) % a.Frames.Count];
            if (delay <= 1 && a.Frames.Count > 1)
                delay = whole.MaxBy(d => Likeness(a, f, d))!.Delay ?? delay;
            o.Add(DaxPicture.Create(a.Width, a.Height, dos[0].X, dos[0].Y, [f == 0 ? px : [.. px.Zip(first, (x, y) => (byte)(x ^ y))]], delay: delay));
        }
        return o;
    }

    /// <summary>
    /// A sprite's distances as whole windows of 88 x 88 at the view's corner (DOS crops them to a cell). The door (98) is one
    /// picture on DOS and three on the Amiga: each DOS frame gets the Amiga frame most like it.
    /// </summary>
    private static List<DaxPicture>? Sprite(CokAmigaPicture a, IReadOnlyList<DaxPicture> dos)
    {
        if (a.Items != 1 || a.Frames.Count < dos.Count)
            return null;
        return [.. dos.Select((d, i) =>
        {
            int f = a.Frames.Count == dos.Count ? i : Enumerable.Range(0, a.Frames.Count).MaxBy(k => Likeness(a, k, d));
            return DaxPicture.Create(a.Width, a.Height, 0, 0, [Move(a.Frames[f][0], Pens.Sprite)!], delay: d.Delay);
        })];
    }

    private static double Likeness(CokAmigaPicture a, int frame, DaxPicture dos) =>
        CokAmigaArtImport.Likeness(a with { Frames = [a.Frames[frame]] }, [dos]);

    /// <summary>The pens in a document's numbers; null when an EGA family uses a pen that is no EGA colour.</summary>
    private static byte[]? Move(byte[] px, Pens pens)
    {
        const byte hole = DkkAmigaArt.Hole, outline = 13;
        if (pens == Pens.Own)
            return px;
        var o = new byte[px.Length];
        for (int i = 0; i < px.Length; i++)
            switch (pens)
            {
                case Pens.Icon:
                    o[i] = px[i] switch { hole => 0, 0 => hole, var v => v };
                    break;
                case Pens.Sprite:
                    o[i] = px[i] switch { hole => 0, 0 => outline, outline => hole, var v => v };
                    break;
                default: // DOS's see-through colour is 13 in the wall tiles
                    if (px[i] == hole)
                        o[i] = 13;
                    else if (DkkAmigaArt.Ega(px[i]) is { } c)
                        o[i] = c;
                    else
                        return null;
                    break;
            }
        return o;
    }

    /// <summary>The colours under <see cref="Move"/>'s numbers.</summary>
    private static byte[] Palette(Pens pens, CokAmigaPicture a)
    {
        if (pens == Pens.Ega)
            return IndexedPng.EgaPalette;
        var p = (byte[])a.Palette!.Clone();
        void Copy(int from, int to) => a.Palette.AsSpan(3 * from, 3).CopyTo(p.AsSpan(3 * to));
        if (pens == Pens.Icon)
            Copy(0, 16);
        else if (pens == Pens.Sprite)
        {
            Copy(13, 16);
            Copy(0, 13);
        }
        return p;
    }

    /// <summary>A party sheet in EGA colours, 16 where nothing is drawn (the rest as <see cref="CokAmigaArtImport.Cell"/> takes it).
    /// The program builds the mask from pen 16 (<c>h69:1156</c> calls <c>h25:6f6</c>), so pen 0 is drawn, black.
    /// The heads and weapons use EGA pens only; other pens belong to the whole figures, which DOS lacks.</summary>
    private static CokAmigaPicture EgaSheet(CokAmigaPicture sheet) =>
        sheet with { Frames = [[[.. sheet.Frames[0][0].Select(p => DkkAmigaArt.Ega(p) ?? DkkAmigaArt.Hole)]]] };

    /// <summary>The Amiga's wall layouts that differ from DOS's: none (all seven records are DOS's byte for byte).</summary>
    private static List<string> DifferentWalls(string amigaDir, string moduleRoot)
    {
        var walls = DaxFile.Open(InputFiles(amigaDir).Single(p => Path.GetFileName(p).Equals(WallFile, StringComparison.OrdinalIgnoreCase)));
        var root = Path.Combine(moduleRoot, "art", "dos", CokAmigaArtImport.WallContainer);
        return Directory.Exists(root)
            ? [.. Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
                .Where(p => int.TryParse(Path.GetFileNameWithoutExtension(p), out int id) && ModuleJson.Read<ArtDocument>(p).Raw is { } raw
                    && !raw.AsSpan().SequenceEqual(walls.Block(id)))
                .Select(p => $"WALLDEF {Path.GetFileNameWithoutExtension(p)}: the Amiga's layout differs from DOS's, DOS's is used")]
            : [];
    }

    /// <summary>Writes the Amiga art into <paramref name="moduleRoot"/> (a Death Knights module whose DOS art is written), the
    /// <see cref="Done"/> marker last.</summary>
    public static CokAmigaArtReport Import(string amigaDir, string moduleRoot)
    {
        var report = new CokAmigaArtReport();
        var (blocks, dosOnly, amigaOnly) = Build(amigaDir, moduleRoot);
        report.DosOnly.AddRange(dosOnly);
        report.AmigaOnly.AddRange(amigaOnly);
        report.AmigaOnly.AddRange(DifferentWalls(amigaDir, moduleRoot));
        foreach (var f in InputFiles(amigaDir))
            report.Inputs.Add(new ModuleInput
            {
                File = "amiga/" + Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f),
                Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))),
            });
        foreach (var b in blocks)
            CokAmigaArtImport.Write(moduleRoot, b);
        report.Pictures = blocks.Count;
        File.WriteAllText(Path.Combine(moduleRoot, Done), $"{report.Pictures}\n");
        return report;
    }

    /// <summary>Round trip: the module has exactly the documents the import would write, and the marker.</summary>
    public static RoundTripReport Check(string amigaDir, string moduleRoot) =>
        CokAmigaArtImport.Check(moduleRoot, Build(amigaDir, moduleRoot).Blocks, []);
}

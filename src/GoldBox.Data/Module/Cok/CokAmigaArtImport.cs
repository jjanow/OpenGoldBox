using GoldBox.Data.Dax;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>What the Champions of Krynn Amiga art import wrote and left out.</summary>
public sealed class CokAmigaArtReport
{
    /// <summary>Documents written (one per container, bank and id).</summary>
    public int Pictures { get; set; }
    /// <summary>DOS blocks with no Amiga picture (DOS draws them), each with the reason.</summary>
    public List<string> DosOnly { get; } = [];
    /// <summary>Amiga blocks not written, each with the reason.</summary>
    public List<string> AmigaOnly { get; } = [];
    public List<ModuleInput> Inputs { get; } = [];
}

/// <summary>
/// Champions of Krynn Amiga v1.0's art into a module (docs/re/cok-amiga-art.md; docs/module-format.md section 10): every
/// DOS picture block with an Amiga picture of the same id gets <c>art/amiga/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;</c> laid out as
/// DOS's (<see cref="ArtDocument.Layout"/> <c>dos</c>), with the picture's own 32 colours as the PNG palette (16 for the wall
/// tiles and the sky, which only use the EGA colours). Pens 0–15 are the EGA colours in DOS's order on every
/// picture, so only the see-through pen is moved (<see cref="Family.Hole"/>).
/// <para>
/// Banks: the Amiga's two game disks regroup DOS's three (its files 1 and 2). One Amiga picture for an id is bank 0, which
/// serves every DOS bank; where the two disks hold different ones, each DOS bank gets the copy that matches its own picture
/// best (<see cref="Likeness"/>), or, where the DOS banks do not differ, file 1's for bank 1 and file 2's for the others.
/// </para>
/// Party icons: the cells of the sheets charS / charT under DOS's CHEAD / CBODY ids (<see cref="PartyCell"/>). Left to DOS: the
/// ids with no cell, the cursor and the font.
/// <para>
/// The Amiga rearranged the tiles of one wall set (WALLDEF 17's 171 and 172), so a wall layout (WALLDEF, data) that differs
/// from DOS's comes along as a raw document under <c>art/amiga/walldef</c>: the view uses it with the Amiga tiles
/// (<see cref="GameModule.WallLayout"/>).
/// </para>
/// </summary>
public static class CokAmigaArtImport
{
    public const string Variant = PorAmigaArt.Variant;
    public const string DosLayout = Cotab.CotabAmigaArtImport.DosLayout;

    /// <summary>Written last into the module's folder: the art under <c>art/amiga</c> is whole.</summary>
    public const string Done = ".amiga-art.done";

    /// <summary>How a family's pictures are named, chosen and drawn.</summary>
    /// <param name="Category">The art category ("Best" picks a variant per category).</param>
    /// <param name="Hole">The Amiga's see-through pen and the index DOS leaves see-through there; they trade places. Null: none
    /// to move (no hole, or DOS's own index).</param>
    /// <param name="Colours">Colours in the PNG palette: 32, or 16 where the pictures use only the EGA pens.</param>
    internal sealed record Family(string Container, string Category, (byte Amiga, byte Dos)? Hole = null, int Colours = 32);

    internal static readonly Family[] Families =
    [
        new("8x8d", "wall", Colours: 16),
        new("sky", "wall", (0, 13), 16),
        new("pic", "picture"),
        new("bigpic", "picture"),
        new("head", "portrait"),
        new("body", "portrait"),
        new("cpic", "icon"),
        new("comspr", "icon", (8, 0)),
        new("sprit", "sprite", (13, 0)),
        new("dungcom", "combatGround"),
        new("wildcom", "combatGround"),
        new("randcom", "combatGround"),
        new("title", "title"),
        new("chead", "icon"),
        new("cbody", "icon"),
    ];

    /// <summary>The party icon sheets: 24 × 24 cells, 12 a row, for icon size 1 and the others (h66:e5a).</summary>
    private const string SmallSheet = "CHARS.LBM", LargeSheet = "CHART.LBM";

    /// <summary>In a party icon's document a drawn pixel is its pen + this (the 16 colours stand twice in the palette), so a drawn
    /// black is not the see-through 0.</summary>
    public const int DrawnPen = 16;

    /// <summary>
    /// The sheet and cell (from 1) that the program draws for a DOS party icon block (its id: the record's head or weapon,
    /// + 0x40 for the large size, + 0x80 for the attack pose), as the builder h66:e5a counts them: 31 weapons, 31 weapons
    /// attacking, then 13 heads, one for both poses (whole figures follow them on the sheet). Null for id 0, which the program raises to 1 in the record.
    /// </summary>
    public static (string Sheet, int Cell)? PartyCell(string container, int id)
    {
        int n = id & 0x3F;
        if (n == 0 || n > (container == "chead" ? 13 : 31))
            return null;
        return ((id & 0x40) != 0 ? LargeSheet : SmallSheet, n + (container == "chead" ? 62 : (id & 0x80) != 0 ? 31 : 0));
    }

    /// <summary>A cell as a document's picture (0 see-through, else pen + <see cref="DrawnPen"/>), or null when it is
    /// empty. The sheet's fifth plane is the see-through mask (h66:d2a copies it inverted).</summary>
    internal static DaxPicture? Cell(CokAmigaPicture sheet, int cell)
    {
        const int size = 24, across = 12;
        int x0 = (cell - 1) % across * size, y0 = (cell - 1) / across * size;
        if (x0 + size > sheet.Width || y0 + size > sheet.Height)
            return null;
        var px = new byte[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (sheet.Frames[0][0][(y0 + y) * sheet.Width + x0 + x] is < 16 and var pen)
                    px[y * size + x] = (byte)(pen + DrawnPen);
        return px.All(v => v == 0) ? null : DaxPicture.Create(size, size, 0, 0, [px], delay: null);
    }

    /// <summary>SKY 252 is DOS's picture pen for pen, 13 see-through on both.</summary>
    private const int SkyAsDos = 252;

    /// <summary>The title files by DOS TITLE block (the publisher's page, the title, its two overlays).</summary>
    private static readonly (int Id, string File)[] TitleFiles = [(1, "SCRN1B.LBM"), (2, "SCRN2.LBM"), (3, "TEXT1.LBM"), (4, "TEXT2.LBM")];

    /// <summary>The Amiga's wall layouts: plain DAX as DOS's, its two game disks' own numbers.</summary>
    private static readonly string[] WallFiles = ["WALLDEF1.DAX", "WALLDEF2.DAX"];

    /// <summary>The wall layouts' container.</summary>
    public const string WallContainer = "walldef";

    /// <summary>The art category of a container (DAX name without disk digit, any case), or null where DOS alone draws.</summary>
    public static string? Category(string container) =>
        Families.FirstOrDefault(f => f.Container.Equals(container, StringComparison.OrdinalIgnoreCase))?.Category;

    /// <summary>The variant "Best" uses per category (docs/re/cok-amiga-art.md section 6: the Amiga for every one).</summary>
    public static Dictionary<string, string> BestDefaults() =>
        Families.Select(f => f.Category).Distinct().Order(StringComparer.Ordinal).ToDictionary(c => c, _ => Variant);

    /// <summary>
    /// The files the import reads under <paramref name="amigaDir"/> (sorted), one per name: the common files are the same on
    /// every disk, and 8X8D0 is 8X8D1 again. These are the cache key's inputs.
    /// </summary>
    public static IReadOnlyList<string> InputFiles(string amigaDir) =>
        [.. CokAmigaArt.Files(amigaDir).Where(p => Wanted(Path.GetFileName(p)))
            .DistinctBy(p => Path.GetFileName(p).ToUpperInvariant()).OrderBy(p => Path.GetFileName(p).ToUpperInvariant(), StringComparer.Ordinal)];

    private static bool Wanted(string name) =>
        TitleFiles.Any(t => t.File.Equals(name, StringComparison.OrdinalIgnoreCase))
        || name.Equals(SmallSheet, StringComparison.OrdinalIgnoreCase) || name.Equals(LargeSheet, StringComparison.OrdinalIgnoreCase)
        || (name.EndsWith(".DAA", StringComparison.OrdinalIgnoreCase) && !name.Equals("8X8D0.DAA", StringComparison.OrdinalIgnoreCase)
            && Category(ArtDocument.SplitName(Path.GetFileNameWithoutExtension(name)).Container) is not null and not "title")
        || WallFiles.Any(w => w.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The names of the files a whole set has that <paramref name="amigaDir"/> lacks.</summary>
    public static IReadOnlyList<string> Missing(string amigaDir)
    {
        var have = InputFiles(amigaDir).Select(p => Path.GetFileName(p).ToUpperInvariant()).ToHashSet();
        string[] banked = ["8X8D", "BIGPIC", "BODY", "CPIC", "HEAD", "PIC", "SPRIT"];
        return [.. banked.SelectMany(b => new[] { b + "1.DAA", b + "2.DAA" })
            .Concat(["COMSPR.DAA", "DUNGCOM.DAA", "RANDCOM.DAA", "SKY.DAA", "WILDCOM.DAA", SmallSheet, LargeSheet]).Concat(TitleFiles.Select(t => t.File)).Concat(WallFiles)
            .Where(n => !have.Contains(n))];
    }

    /// <summary>One document the import writes, in DOS layout.</summary>
    public sealed record Block(string Container, int Bank, int Id, string Source, bool Animation, IReadOnlyList<DaxPicture> Frames, byte[] Palette);

    /// <summary>One Amiga picture of an id, with the file it came from and that file's digit (0: none).</summary>
    private sealed record Copy(string File, int Digit, CokAmigaPicture Picture);

    /// <summary>
    /// The documents for the module at <paramref name="moduleRoot"/> (its DOS art decides ids, banks and shapes), the DOS
    /// blocks left without one and the Amiga blocks not used.
    /// </summary>
    public static (List<Block> Blocks, List<string> DosOnly, List<string> AmigaOnly) Build(string amigaDir, string moduleRoot)
    {
        if (Missing(amigaDir) is { Count: > 0 } missing)
            throw new FileNotFoundException($"Champions of Krynn Amiga: {string.Join(", ", missing)} not found in {amigaDir}");
        var copies = new Dictionary<(string Container, int Id), List<Copy>>();
        var sheets = new Dictionary<string, CokAmigaPicture>();
        var amigaOnly = new List<string>();
        foreach (var path in InputFiles(amigaDir))
        {
            var name = Path.GetFileName(path).ToUpperInvariant();
            if (WallFiles.Contains(name))
                continue; // Layouts
            var bytes = File.ReadAllBytes(path);
            if (TitleFiles.FirstOrDefault(t => t.File == name) is { File: not null } title)
            {
                copies[("title", title.Id)] = [new Copy(name, 0, CokAmigaArt.ReadIlbm(bytes))];
                continue;
            }
            if (name is SmallSheet or LargeSheet)
            {
                sheets[name] = CokAmigaArt.ReadIlbm(bytes);
                continue;
            }
            var (container, digit) = ArtDocument.SplitName(Path.GetFileNameWithoutExtension(name));
            foreach (var (id, picture) in CokAmigaArt.Read(name, bytes))
            {
                var key = (container.ToLowerInvariant(), id);
                if (picture is null)
                    amigaOnly.Add($"{name} {id}: does not unpack (a blanked block)");
                else if (copies.TryGetValue(key, out var list))
                    list.Add(new Copy(name, digit, picture));
                else
                    copies[key] = [new Copy(name, digit, picture)];
            }
        }
        var blocks = new List<Block>();
        var dosOnly = new List<string>();
        foreach (var family in Families)
        {
            var dos = DosBlocks(moduleRoot, family.Container);
            foreach (var (id, banks) in dos)
            {
                if (family.Container is "chead" or "cbody")
                {
                    if (PartyCell(family.Container, id) is var (sheet, cell) && Cell(sheets[sheet], cell) is { } part)
                        blocks.Add(new Block(family.Container, 0, id, sheet, false, [part], [.. IndexedPng.EgaPalette, .. IndexedPng.EgaPalette]));
                    else
                        dosOnly.Add($"{family.Container.ToUpperInvariant()} {id}: no cell on the Amiga sheets");
                    continue;
                }
                if (!copies.Remove((family.Container, id), out var found))
                {
                    dosOnly.Add($"{family.Container.ToUpperInvariant()} {id}: not on the Amiga disks");
                    continue;
                }
                var chosen = Choose(found, banks);
                // The walls keep a document per bank (the DOS module has no bank-0 walls).
                if (chosen.Values.Distinct().Count() == 1 && family.Container != "8x8d")
                    chosen = new() { [0] = chosen.Values.First() };
                foreach (var (bank, copy) in chosen)
                    if (Fit(family, id, copy.Picture, banks.TryGetValue(bank, out var own) ? own : banks.Values.First()) is { } frames)
                        blocks.Add(new Block(family.Container, bank, id, copy.File, family.Container is "pic" or "sprit", frames, Palette(family, copy.Picture)));
                    else
                        dosOnly.Add($"{family.Container.ToUpperInvariant()} {id} bank {bank}: the Amiga picture has another shape");
            }
        }
        amigaOnly.AddRange(copies.OrderBy(c => c.Key).Select(c => $"{c.Value[0].File} {c.Key.Id}: no DOS block"));
        return (blocks, dosOnly, amigaOnly);
    }

    /// <summary>One wall layout the import writes: the Amiga's record where it differs from DOS's.</summary>
    public sealed record Layout(int Bank, int Id, string Source, byte[] Record);

    /// <summary>The Amiga's wall layouts that differ from the DOS record of the same id and size (WALLDEF 17 alone).</summary>
    public static List<Layout> Layouts(string amigaDir, string moduleRoot)
    {
        var o = new List<Layout>();
        var files = InputFiles(amigaDir).Where(p => WallFiles.Contains(Path.GetFileName(p).ToUpperInvariant()))
            .Select(p => (Name: Path.GetFileName(p).ToUpperInvariant(), Dax: DaxFile.Open(p))).ToList();
        for (int bank = 0; bank < 10; bank++)
        {
            var dir = Path.GetDirectoryName(Path.Combine(moduleRoot, ArtDocument.PathOf("dos", WallContainer, bank, 0).Replace('/', Path.DirectorySeparatorChar)))!;
            if (!Directory.Exists(dir))
                continue;
            foreach (var path in Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal))
                if (int.TryParse(Path.GetFileNameWithoutExtension(path), out int id) && ModuleJson.Read<ArtDocument>(path).Raw is { } dos)
                {
                    var records = files.Select(f => (f.Name, Record: f.Dax.Block(id))).Where(r => r.Record?.Length == dos.Length).ToList();
                    if (records.Count > 0 && !records.Any(r => r.Record!.AsSpan().SequenceEqual(dos)))
                        o.Add(new Layout(bank, id, records[0].Name, records[0].Record!));
                }
        }
        return o;
    }

    /// <summary>The copy each DOS bank gets (see the class summary).</summary>
    private static SortedDictionary<int, Copy> Choose(List<Copy> copies, SortedDictionary<int, IReadOnlyList<DaxPicture>> banks)
    {
        var o = new SortedDictionary<int, Copy>();
        bool one = copies.Skip(1).All(c => Same(c.Picture, copies[0].Picture));
        bool banksDiffer = banks.Values.Skip(1).Any(b => !Same(b, banks.Values.First()));
        foreach (var (bank, frames) in banks)
            o[bank] = one ? copies[0]
                : banksDiffer ? copies.MaxBy(c => Likeness(c.Picture, frames))!
                : copies.FirstOrDefault(c => c.Digit == (bank <= 1 ? 1 : 2)) ?? copies[0];
        return o;
    }

    internal static bool Same(CokAmigaPicture a, CokAmigaPicture b) =>
        a.Width == b.Width && a.Height == b.Height && a.Frames.Count == b.Frames.Count && a.Items == b.Items
        && (a.Palette ?? []).AsSpan().SequenceEqual(b.Palette ?? [])
        && a.Frames.SelectMany(f => f).Zip(b.Frames.SelectMany(f => f)).All(p => p.First.AsSpan().SequenceEqual(p.Second));

    private static bool Same(IReadOnlyList<DaxPicture> a, IReadOnlyList<DaxPicture> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Width == p.Second.Width && p.First.Height == p.Second.Height
            && p.First.X == p.Second.X && p.First.Y == p.Second.Y && p.First.Items.Count == p.Second.Items.Count
            && p.First.Items.Zip(p.Second.Items).All(q => q.First.AsSpan().SequenceEqual(q.Second)));

    /// <summary>
    /// How well an Amiga picture's first frame fits a DOS one: the share of pixels whose Amiga pen stands on that pen's
    /// commonest DOS colour (1 for the same drawing in other colours). A DOS sprite frame is laid at its text cell first.
    /// </summary>
    public static double Likeness(CokAmigaPicture amiga, IReadOnlyList<DaxPicture> dos)
    {
        var d = dos[0];
        int n = Math.Min(amiga.Items, d.Items.Count), total = 0, on = 0;
        int ox = d.Width < amiga.Width ? 8 * d.X : 0, oy = d.Height < amiga.Height ? 8 * d.Y : 0;
        var counts = new int[32, 16];
        for (int k = 0; k < n; k++)
            for (int y = 0; y < amiga.Height; y++)
                for (int x = 0; x < amiga.Width; x++, total++)
                {
                    int dx = x - ox, dy = y - oy;
                    int c = dx >= 0 && dy >= 0 && dx < d.Width && dy < d.Height ? d.Items[k][dy * d.Width + dx] & 15 : 0;
                    counts[amiga.Frames[0][k][y * amiga.Width + x], c]++;
                }
        for (int p = 0; p < 32; p++)
            on += Enumerable.Range(0, 16).Max(c => counts[p, c]);
        return total == 0 ? 0 : (double)on / total;
    }

    /// <summary>
    /// The picture as DOS frames, or null when its size or item count is not DOS's. An animation keeps the Amiga's own frames
    /// and delays (four pictures have another number than DOS's); its later frames become XOR deltas. A sprite's
    /// frames stay whole windows of 88 × 88 at the view's corner, where DOS crops them to a cell. The last title overlay has a
    /// row more than DOS's, left out.
    /// </summary>
    private static List<DaxPicture>? Fit(Family family, int id, CokAmigaPicture a, IReadOnlyList<DaxPicture> dos)
    {
        var d = dos[0];
        bool sprite = family.Container == "sprit", pic = family.Container == "pic", title = family.Container == "title";
        if (sprite ? a.Frames.Count < dos.Count || a.Items != 1
            : a.Width != d.Width || a.Items != d.Items.Count || (title ? a.Height < d.Height : a.Height != d.Height) || (!pic && dos.Count != 1))
            return null;
        var hole = family.Container == "sky" && id == SkyAsDos ? null : family.Hole;
        var frames = new List<DaxPicture>();
        for (int f = 0; f < a.Frames.Count; f++)
        {
            int h = title ? d.Height : a.Height;
            var items = a.Frames[f].Select(px => Move(px[..(a.Width * h)], hole)).ToList();
            if (pic && f > 0)
                for (int i = 0; i < items[0].Length; i++)
                    items[0][i] ^= frames[0].Items[0][i];
            frames.Add(DaxPicture.Create(a.Width, h, sprite ? 0 : d.X, sprite ? 0 : d.Y, items, delay: pic || sprite ? (uint)a.Delays[f] : null));
        }
        return frames;
    }

    /// <summary>The Amiga's see-through pen and DOS's see-through index trade places.</summary>
    private static byte[] Move(byte[] px, (byte Amiga, byte Dos)? hole)
    {
        if (hole is var (a, d))
            for (int i = 0; i < px.Length; i++)
                px[i] = px[i] == a ? d : px[i] == d ? a : px[i];
        return px;
    }

    /// <summary>
    /// The PNG's colours: the picture's own. A missile's black moves from pen 0 to pen 8 with the hole, so pen 8 is black
    /// there; the monster icons never use pen 8 and take the same, so both families share one palette in a fight. (A sprite's
    /// black moves to 13, which every drawer turns black as it does DOS's outline.)
    /// </summary>
    private static byte[] Palette(Family family, CokAmigaPicture a)
    {
        if (family.Colours == 16)
            return IndexedPng.EgaPalette;
        var p = (byte[])a.Palette!.Clone();
        if (family.Container is "cpic" or "comspr")
            p.AsSpan(0, 3).CopyTo(p.AsSpan(3 * 8));
        return p;
    }

    /// <summary>The DOS picture blocks of a container in the module being written: id → bank → frames.</summary>
    internal static SortedDictionary<int, SortedDictionary<int, IReadOnlyList<DaxPicture>>> DosBlocks(string root, string container)
    {
        var o = new SortedDictionary<int, SortedDictionary<int, IReadOnlyList<DaxPicture>>>();
        for (int bank = 0; bank < 10; bank++)
        {
            var dir = Path.GetDirectoryName(Path.Combine(root, ArtDocument.PathOf("dos", container, bank, 0).Replace('/', Path.DirectorySeparatorChar)))!;
            if (!Directory.Exists(dir))
                continue;
            foreach (var path in Directory.EnumerateFiles(dir, "*.json"))
                if (int.TryParse(Path.GetFileNameWithoutExtension(path), out int id)
                    && ModuleJson.Read<ArtDocument>(path) is { Frames.Count: > 0 } doc && PorArtCodec.ReadFrames(doc, path) is { } frames)
                {
                    if (!o.TryGetValue(id, out var banks))
                        o[id] = banks = [];
                    banks[bank] = frames;
                }
        }
        return o;
    }

    /// <summary>Writes the Amiga art into <paramref name="moduleRoot"/> (a CoK module whose DOS art is written), the
    /// <see cref="Done"/> marker last.</summary>
    public static CokAmigaArtReport Import(string amigaDir, string moduleRoot)
    {
        var report = new CokAmigaArtReport();
        var (blocks, dosOnly, amigaOnly) = Build(amigaDir, moduleRoot);
        report.DosOnly.AddRange(dosOnly);
        report.AmigaOnly.AddRange(amigaOnly);
        foreach (var f in InputFiles(amigaDir))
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
        foreach (var l in Layouts(amigaDir, moduleRoot))
            ModuleJson.Write(Path.Combine(moduleRoot, (ArtDocument.PathOf(Variant, WallContainer, l.Bank, l.Id) + ".json").Replace('/', Path.DirectorySeparatorChar)),
                new ArtDocument { Raw = l.Record, Source = new SourceRef { Container = l.Source, Block = l.Id } });
        File.WriteAllText(Path.Combine(moduleRoot, Done), $"{report.Pictures}\n");
        return report;
    }

    internal static void Write(string moduleRoot, Block b)
    {
        var rel = ArtDocument.PathOf(Variant, b.Container, b.Bank, b.Id);
        string Out(string r) => Path.Combine(moduleRoot, r.Replace('/', Path.DirectorySeparatorChar));
        for (int i = 0; i < b.Frames.Count; i++)
        {
            var f = b.Frames[i];
            var png = Out(PorArtCodec.FramePath(rel, b.Animation, i));
            Directory.CreateDirectory(Path.GetDirectoryName(png)!);
            File.WriteAllBytes(png, IndexedPng.Encode(f.Width, f.Height * f.Items.Count, [.. f.Items.SelectMany(x => x)], b.Palette));
        }
        ModuleJson.Write(Out(rel + ".json"), new ArtDocument
        {
            Animation = b.Animation,
            Frames = [.. b.Frames.Select(f => new ArtFrame
            {
                Width = f.Width, Height = f.Height, Items = f.Items.Count, X = f.X, Y = f.Y, Delay = b.Animation ? f.Delay : null,
            })],
            Layout = DosLayout,
            Source = new SourceRef { Container = b.Source, Block = b.Id },
        });
    }

    /// <summary>Round trip: every document the import would write is in the module with the same frames and colours, nothing
    /// else is under <c>art/amiga</c>, and the marker is there.</summary>
    public static RoundTripReport Check(string amigaDir, GameModule module)
    {
        var root = module.Modules.Main.Root;
        return Check(root, Build(amigaDir, root).Blocks, Layouts(amigaDir, root));
    }

    /// <summary>The same for the given documents (Death Knights of Krynn's import writes its own).</summary>
    internal static RoundTripReport Check(string root, IEnumerable<Block> blocks, IEnumerable<Layout> layouts)
    {
        var r = new RoundTripReport();
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in blocks)
        {
            r.Count("AMIGA ART");
            var rel = ArtDocument.PathOf(Variant, b.Container, b.Bank, b.Id) + ".json";
            expected.Add(rel);
            var path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                r.Mismatches.Add($"amiga {b.Container} {b.Bank} {b.Id}: missing in the module");
                continue;
            }
            var doc = ModuleJson.Read<ArtDocument>(path);
            var png = Path.Combine(root, PorArtCodec.FramePath(rel[..^5], doc.Animation, 0).Replace('/', Path.DirectorySeparatorChar));
            if (doc.Layout != DosLayout || PorArtCodec.ReadFrames(doc, path) is not { } got || !Same(got, b.Frames)
                || !(IndexedPng.Palette(File.ReadAllBytes(png)) ?? []).AsSpan().SequenceEqual(b.Palette))
                r.Mismatches.Add($"amiga {b.Container} {b.Bank} {b.Id}: frames or palette differ from the Amiga file");
        }
        foreach (var l in layouts)
        {
            r.Count("AMIGA WALLS");
            var rel = ArtDocument.PathOf(Variant, WallContainer, l.Bank, l.Id) + ".json";
            expected.Add(rel);
            var path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path) || ModuleJson.Read<ArtDocument>(path).Raw is not { } raw || !raw.AsSpan().SequenceEqual(l.Record))
                r.Mismatches.Add($"amiga {WallContainer} {l.Bank} {l.Id}: missing or not the Amiga's record");
        }
        var amigaRoot = Path.Combine(root, "art", Variant);
        if (Directory.Exists(amigaRoot))
            foreach (var f in Directory.EnumerateFiles(amigaRoot, "*.json", SearchOption.AllDirectories))
                if (Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/') is var rel && !expected.Contains(rel))
                    r.Mismatches.Add($"{rel}: not a picture the import writes");
        if (!File.Exists(Path.Combine(root, Done)))
            r.Mismatches.Add($"{Done}: missing");
        return r;
    }
}

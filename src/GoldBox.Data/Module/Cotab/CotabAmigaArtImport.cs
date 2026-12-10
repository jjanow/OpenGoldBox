using GoldBox.Data.Dax;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>What the Curse Amiga art import wrote and left out.</summary>
public sealed class CotabAmigaArtReport
{
    /// <summary>Documents written (one per container, bank and id).</summary>
    public int Pictures { get; set; }
    /// <summary>Amiga pictures not written, each with the reason (DOS draws them).</summary>
    public List<string> Skipped { get; } = [];
    /// <summary>Sprites written with pixels outside DOS's frame left out (<see cref="CotabAmigaArtImport.SpriteOffset"/>).</summary>
    public List<string> Clipped { get; } = [];
    public List<ModuleInput> Inputs { get; } = [];
}

/// <summary>
/// Curse of the Azure Bonds Amiga v1.0's art into a module (docs/module-format.md §10 "Curse Amiga art";
/// docs/re/cotab-amiga-art.md): the pictures of the <c>*.TLB</c> libraries the DOS art has, written as
/// <c>art/amiga/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;</c> in the shape of the DOS document of the same block
/// (<see cref="ArtDocument.Layout"/> <c>dos</c>): the same frames, sizes, item counts and positions, the pixels in EGA
/// colour order (Amiga index i becomes the EGA colour the game palette's colour i stands for, §5), a hole becomes the
/// index the DOS art leaves see-through there (13 on walls and the sky, 0 on combat icons), and a PIC animation's later
/// frames, overlays on the first on the Amiga, become DOS's XOR deltas. Each PNG's palette is the game palette
/// (<c>ALWAYS.TLB</c> entry 0) put in that order. A picture whose shape differs from DOS's is left out (DOS draws it).
/// <para>
/// Banks: the Amiga has one copy of a block; where the DOS files hold different pictures under one id (HEAD/BODY 49,
/// CPIC 8 and 136), the Amiga copy goes only to the banks whose DOS picture it matches best, else to bank 0 (every
/// bank, as PoR's overlay). Amiga ids 449 and 549 are DOS HEAD/BODY 49 of files 4 and 5.
/// </para>
/// <para>
/// SPRIT (s142): each cropped tile placed in the DOS frame where the Amiga draws it (<see cref="SpriteOffset"/>).
/// Not imported: TITLE (other sizes than DOS's, and the introduction draws DOS's), BIGPIC 122's ten extra parts and
/// the interface library <c>ALWAYS.TLB</c> (no DOS asset; the Client draws Curse's DOS frame). The palettes: the program
/// sets only <c>ALWAYS.TLB</c> 0 (every picture's) and 87 (fights), <see cref="Palettes"/>.
/// </para>
/// </summary>
public static class CotabAmigaArtImport
{
    public const string Variant = PorAmigaArt.Variant;
    public const string DosLayout = "dos";

    /// <summary>How a library's pictures become DOS blocks.</summary>
    private enum Shape
    {
        /// <summary>Each index id is a DOS block; its tiles are the block's frames (or one frame's items).</summary>
        ById,
        /// <summary>No index: all tiles are the items of DOS block 1 (the combat grounds).</summary>
        AllInBlock1,
        /// <summary>No index: tile k is DOS block <c>First + k</c> (SKY 250–252).</summary>
        ByPosition,
        /// <summary>
        /// Like <see cref="ById"/>, the tiles one per distance, each placed in the DOS frame of the same distance where the
        /// Amiga draws it (<see cref="SpriteOffset"/>; s142).
        /// </summary>
        Sprite,
    }

    /// <summary>The libraries read: file, DOS container, art category, the DOS see-through index (-1: none), shape.</summary>
    private static readonly (string File, string Container, string Category, int Hole, Shape Shape)[] Libraries =
    [
        ("8X8D.TLB", "8x8d", "wall", 13, Shape.ById),
        ("SKY.TLB", "sky", "wall", 13, Shape.ByPosition),
        ("TILES.TLB", "tiles", "wall", -1, Shape.ById),
        ("PIC.TLB", "pic", "picture", -1, Shape.ById),
        ("BIGPIC.TLB", "bigpic", "picture", -1, Shape.ById),
        ("HEAD.TLB", "head", "portrait", -1, Shape.ById),
        ("BODY.TLB", "body", "portrait", -1, Shape.ById),
        ("CPIC.TLB", "cpic", "icon", 0, Shape.ById),
        ("CHEAD.TLB", "chead", "icon", 0, Shape.ById),
        ("CBODY.TLB", "cbody", "icon", 0, Shape.ById),
        ("COMSPR.TLB", "comspr", "icon", 0, Shape.ById),
        ("SPRIT.TLB", "sprit", "sprite", 0, Shape.Sprite),
        ("DUNGCOM.TLB", "dungcom", "combatGround", -1, Shape.AllInBlock1),
        ("WILDCOM.TLB", "wildcom", "combatGround", -1, Shape.AllInBlock1),
        ("RANDCOM.TLB", "randcom", "combatGround", -1, Shape.AllInBlock1),
    ];

    private const int SkyFirst = 250;

    /// <summary>The art category of a Curse container (DAX name without disk digit, any case), or null.</summary>
    public static string? Category(string container) =>
        Libraries.FirstOrDefault(l => l.Container.Equals(container, StringComparison.OrdinalIgnoreCase)).Category;

    /// <summary>
    /// The variant "Best" uses per category (reference.md §4.3, s141: Amiga for every category the import writes; the
    /// pictures are the DOS drawings, nearly all pixel for pixel, in the Amiga's warmer palette; DOS fills the gaps).
    /// </summary>
    public static Dictionary<string, string> BestDefaults() =>
        Libraries.Select(l => l.Category).Distinct().Order(StringComparer.Ordinal).ToDictionary(c => c, _ => Variant);

    /// <summary>The <c>*.TLB</c> files the import reads under <paramref name="amigaDir"/> (sorted): the cache key's inputs.</summary>
    public static IReadOnlyList<string> InputFiles(string amigaDir) =>
        [.. CotabAmigaArt.Files(amigaDir).Where(p => Libraries.Any(l => l.File.Equals(Path.GetFileName(p), StringComparison.OrdinalIgnoreCase))
                                                     || Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)];

    /// <summary>
    /// Amiga game-palette index → the EGA colour it stands for, by nearest colour; must be a permutation
    /// (cotab-amiga-art.md §5: <c>0 15 4 12 14 10 9 1 8 7 13 6 2 3 5 11</c>).
    /// </summary>
    public static int[] EgaOrder(ReadOnlySpan<byte> rgb)
    {
        var ega = IndexedPng.EgaPalette;
        var map = new int[16];
        for (int i = 0; i < 16; i++)
        {
            int best = 0, bestD = int.MaxValue;
            for (int e = 0; e < 16; e++)
            {
                int d = 0;
                for (int c = 0; c < 3; c++)
                {
                    int v = rgb[3 * i + c] - ega[3 * e + c];
                    d += v * v;
                }
                if (d < bestD)
                    (best, bestD) = (e, d);
            }
            map[i] = best;
        }
        if (map.Distinct().Count() != 16)
            throw new FormatException("Curse Amiga: the game palette does not map one to one onto the EGA colours");
        return map;
    }

    /// <summary>The game palette's colours put in EGA order (entry e = the Amiga colour that stands for EGA colour e).</summary>
    public static byte[] EgaOrderedPalette(ReadOnlySpan<byte> rgb, int[] order)
    {
        var o = new byte[48];
        for (int i = 0; i < 16; i++)
            rgb.Slice(3 * i, 3).CopyTo(o.AsSpan(3 * order[i]));
        return o;
    }

    /// <summary>One block the import writes: where, and its frames in DOS layout.</summary>
    public sealed record Block(string Container, int Bank, int Id, string Source, int AmigaId, bool Animation, IReadOnlyList<DaxPicture> Frames);

    /// <summary>
    /// The blocks the import writes for the module at <paramref name="moduleRoot"/> (its DOS art is the template), and
    /// what it leaves out.
    /// </summary>
    public static (List<Block> Blocks, byte[] Palette, List<string> Skipped, List<string> Files) Build(string amigaDir, string moduleRoot) =>
        Build(amigaDir, moduleRoot, []);

    private static (List<Block> Blocks, byte[] Palette, List<string> Skipped, List<string> Files) Build(string amigaDir, string moduleRoot,
        List<string> clipped)
    {
        var files = CotabAmigaArt.Files(amigaDir);
        var always = files.FirstOrDefault(p => Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Curse Amiga: ALWAYS.TLB (disk 1) not found in {amigaDir}");
        var gameRgb = CotabAmigaTile.Parse(CotabAmigaLibrary.Read(File.ReadAllBytes(always)).Entries[0].Data).PaletteRgb();
        if (gameRgb.Length < 48)
            throw new FormatException("Curse Amiga: ALWAYS.TLB entry 0 is not the 16-colour game palette");
        var order = EgaOrder(gameRgb);
        var palette = EgaOrderedPalette(gameRgb, order);
        var blocks = new List<Block>();
        var skipped = new List<string>();
        var read = new List<string> { always };
        var dos = new DosArt(moduleRoot);
        foreach (var lib in Libraries)
            foreach (var path in files.Where(p => Path.GetFileName(p).Equals(lib.File, StringComparison.OrdinalIgnoreCase)))
            {
                read.Add(path);
                var library = CotabAmigaLibrary.Read(File.ReadAllBytes(path));
                var groups = Pictures(library, lib.Shape);
                for (int g = 0; g < groups.Count; g++)
                {
                    var (amigaId, tiles) = groups[g];
                    if (lib.Shape == Shape.Sprite)
                    {
                        var spx = tiles.Select(t => SpritePixels(t.Decode(), order)).ToList();
                        Place(blocks, skipped, dos, lib.Container, amigaId, lib.File, amigaId, spx, tiles,
                            (d, _) => FitSprite(d, spx, tiles, amigaId, clipped));
                        continue;
                    }
                    var px = tiles.Select(t => Remap(t.Decode(), order, lib.Hole)).ToList();
                    if (lib.Shape == Shape.ByPosition)
                        Place(blocks, skipped, dos, lib.Container, SkyFirst + g, lib.File, g, [px[0]], [tiles[0]]);
                    else if (lib.Shape == Shape.AllInBlock1)
                        Place(blocks, skipped, dos, lib.Container, 1, lib.File, 1, px, tiles);
                    else
                        Place(blocks, skipped, dos, lib.Container, amigaId, lib.File, amigaId, px, tiles);
                }
            }
        return (blocks, palette, skipped, read);
    }

    /// <summary>The library's pictures (palettes left out), grouped as the shape reads them: (id, tiles).</summary>
    private static List<(int Id, List<CotabAmigaTile> Tiles)> Pictures(CotabAmigaLibrary lib, Shape shape)
    {
        var o = new List<(int, List<CotabAmigaTile>)>();
        if (shape is Shape.ById or Shape.Sprite)
        {
            // Each id of the index, once (an id listed twice keeps its first entry, as the reader's ById); an entry
            // listed under two ids (HEAD 449 and 50) is a picture under each.
            var seen = new HashSet<int>();
            foreach (var (id, entry) in lib.Index)
                if (seen.Add(id) && entry < lib.Entries.Count && Tiles(lib.Entries[entry], lib.Type) is { Count: > 0 } tiles)
                    o.Add((id, tiles));
            return o;
        }
        var all = lib.Items.SelectMany(e => Tiles(e, lib.Type)).ToList();
        if (shape == Shape.ByPosition)
            o.AddRange(all.Select((t, k) => (k, new List<CotabAmigaTile> { t })));
        else if (all.Count > 0)
            o.Add((1, all));
        return o;
    }

    /// <summary>An entry's pictures in order: the tile itself, or a nested library's, depth first; palettes left out.</summary>
    private static List<CotabAmigaTile> Tiles(CotabAmigaLibraryEntry e, string type)
    {
        if (e.Library is { } child)
            return [.. child.Items.SelectMany(x => Tiles(x, child.Type))];
        if (type != "TILE")
            return [];
        var t = CotabAmigaTile.Parse(e.Data);
        return t.Kind == CotabAmigaTileKind.Palette ? [] : [t];
    }

    /// <summary>Amiga indices to EGA order; a hole (<see cref="CotabAmigaTile.Transparent"/>) to <paramref name="hole"/> (0 when none).</summary>
    private static byte[] Remap(byte[] px, int[] order, int hole)
    {
        var o = new byte[px.Length];
        for (int i = 0; i < px.Length; i++)
            o[i] = px[i] == CotabAmigaTile.Transparent ? (byte)Math.Max(hole, 0) : (byte)order[px[i]];
        return o;
    }

    /// <summary>
    /// A sprite tile's pixels as DOS's sprite art holds them: a hole becomes 0 (see-through: DOS's mask colour), black
    /// (EGA 0, drawn: the Amiga masks pixel by pixel) becomes 13, the outline colour DOS's loader draws black
    /// (GAME.OVR 0x2E4CE); the Amiga sprites use no EGA 13, so nothing is lost.
    /// </summary>
    private static byte[] SpritePixels(byte[] px, int[] order)
    {
        var o = new byte[px.Length];
        for (int i = 0; i < px.Length; i++)
            o[i] = px[i] == CotabAmigaTile.Transparent ? (byte)0 : order[px[i]] == 0 ? (byte)13 : (byte)order[px[i]];
        return o;
    }

    /// <summary>
    /// Where the Amiga puts a sprite tile's top-left in the DOS frame of the same distance (docs/re/cotab-amiga-art.md
    /// §6, s142): the sprite draw <c>h0:2cdc0(distance, set)</c> draws tile distance − 1 through <c>h0:1c968</c> at text
    /// row 3 and column 5 + distance (+1 at distance 1: 7, 7, 8), and the picture drawer <c>h0:3bc1e</c> subtracts the
    /// tile's row and column offsets; DOS draws the frame at its cells (X, Y) of the view box. So a tile pixel (x, y) is
    /// DOS frame pixel (x + column × 8 − ColumnOffset − 24 − 8X, y − RowOffset − 8 (Y − 1)).
    /// </summary>
    public static (int Dx, int Dy) SpriteOffset(int distance, int columnOffset, int rowOffset, int frameX, int frameY)
    {
        int column = 5 + distance + (distance == 1 ? 1 : 0);
        return (column * 8 - columnOffset - 24 - 8 * frameX, -rowOffset - 8 * (frameY - 1));
    }

    /// <summary>
    /// The Amiga sprite tiles in the DOS block's frames (sizes, cells, delays), each at <see cref="SpriteOffset"/>; pixels
    /// that fall outside DOS's frame are left out and counted in <paramref name="clipped"/>. Null when the Amiga has fewer
    /// tiles than DOS has frames.
    /// </summary>
    private static List<DaxPicture>? FitSprite(IReadOnlyList<DaxPicture> dos, List<byte[]> px, List<CotabAmigaTile> tiles,
        int amigaId, List<string> clipped)
    {
        if (tiles.Count < dos.Count || dos.Any(d => d.Items.Count != 1))
            return null;
        var o = new List<DaxPicture>();
        int lost = 0;
        for (int k = 0; k < dos.Count; k++)
        {
            var d = dos[k];
            var t = tiles[k];
            var (dx, dy) = SpriteOffset(k + 1, t.ColumnOffset, t.RowOffset, d.X, d.Y);
            var frame = new byte[d.Width * d.Height];
            for (int y = 0; y < t.Height; y++)
                for (int x = 0; x < t.Width; x++)
                {
                    byte v = px[k][y * t.Width + x];
                    if (v == 0)
                        continue;
                    int fx = x + dx, fy = y + dy;
                    if (fx < 0 || fy < 0 || fx >= d.Width || fy >= d.Height)
                    {
                        lost++;
                        continue;
                    }
                    frame[fy * d.Width + fx] = v;
                }
            o.Add(DaxPicture.Create(d.Width, d.Height, d.X, d.Y, [frame], delay: d.Delay));
        }
        if (lost > 0)
            clipped.Add($"SPRIT.TLB {amigaId}: {lost} pixel(s) outside DOS's frame left out");
        return o;
    }

    /// <summary>
    /// Fits one Amiga picture (tiles in EGA order) to the DOS block <paramref name="container"/> <paramref name="id"/> and
    /// adds it for the banks it belongs to (see the class summary), or records why not.
    /// </summary>
    private static void Place(List<Block> blocks, List<string> skipped, DosArt dos, string container, int id, string file,
        int amigaId, List<byte[]> px, List<CotabAmigaTile> tiles,
        Func<IReadOnlyList<DaxPicture>, bool, List<DaxPicture>?>? fit = null)
    {
        var banks = dos.Banks(container, id);
        if (banks.Count == 0 && id >= 100 && dos.Banks(container, id % 100).Contains(id / 100))
        {
            // HEAD/BODY 449, 549: DOS block 49 of files 4 and 5 (the DOS files hold two pictures under one id).
            banks = [id / 100];
            id %= 100;
        }
        if (banks.Count == 0)
        {
            skipped.Add($"{file} {amigaId}: no DOS block {container} {id}");
            return;
        }
        var template = dos.Frames(container, banks[0], id)!.Value;
        var (anim, frames) = dos.Animation(container, banks[0], id);
        if ((fit is null ? Fit(template.Frames, anim, px, tiles) : fit(template.Frames, anim)) is not { } fitted)
        {
            skipped.Add($"{file} {amigaId}: its shape ({tiles.Count} × {string.Join(", ", tiles.Select(t => $"{t.Width}×{t.Height}").Distinct())}) " +
                        $"is not DOS {container} {id}'s ({frames})");
            return;
        }
        // The DOS copies of this id: one picture (bank 0 serves them all) or several (the best-matching banks only).
        var distinct = banks.GroupBy(b => dos.Key(container, b, id)).ToList();
        string source = file + (amigaId != id ? $" {amigaId}" : "");
        if (distinct.Count == 1 && !(id != amigaId && amigaId >= 100))
        {
            blocks.Add(new Block(container, 0, id, file, amigaId, anim, fitted));
            return;
        }
        var scored = distinct.Select(gr => (Banks: gr.ToList(), Score: Match(fitted[0], dos.Frames(container, gr.First(), id)!.Value.Frames[0])))
            .OrderByDescending(s => s.Score).ToList();
        foreach (int b in scored[0].Banks)
            blocks.Add(new Block(container, b, id, file, amigaId, anim, fitted));
        foreach (var s in scored.Skip(1))
            skipped.Add($"{source}: DOS {container} {id} of bank(s) {string.Join(", ", s.Banks)} is another picture (match {s.Score:0.000} vs {scored[0].Score:0.000}); DOS stays there");
    }

    /// <summary>The share of <paramref name="a"/>'s pixels equal to <paramref name="b"/>'s (frame 0, item by item).</summary>
    private static double Match(DaxPicture a, DaxPicture b)
    {
        if (a.Width != b.Width || a.Height != b.Height || a.Items.Count != b.Items.Count)
            return 0;
        long n = 0, m = 0;
        for (int k = 0; k < a.Items.Count; k++)
            for (int i = 0; i < a.Items[k].Length; i++, n++)
                if (a.Items[k][i] == b.Items[k][i])
                    m++;
        return n == 0 ? 0 : (double)m / n;
    }

    /// <summary>
    /// The Amiga tiles in the DOS block's shape, or null: one frame of N items (N tiles of the item size), or N frames
    /// (an animation: frame 0 the first tile, later frames the first with tile k laid over it, stored as DOS's XOR delta
    /// against frame 0), or a single picture (BIGPIC: the first tile; 122's extra parts are left out).
    /// </summary>
    private static List<DaxPicture>? Fit(IReadOnlyList<DaxPicture> dos, bool anim, List<byte[]> px, List<CotabAmigaTile> tiles)
    {
        if (dos.Count == 1 && !anim)
        {
            var d = dos[0];
            int n = d.Items.Count == 1 ? 1 : px.Count;
            if (n != d.Items.Count || tiles.Take(n).Any(t => t.Width != d.Width || t.Height != d.Height))
                return null;
            return [DaxPicture.Create(d.Width, d.Height, d.X, d.Y, px.Take(n))];
        }
        if (!anim || tiles.Count != dos.Count)
            return null;
        var b = dos[0];
        if (tiles[0].Width != b.Width || tiles[0].Height != b.Height || b.Items.Count != 1)
            return null;
        var baseRow = px[0];
        var o = new List<DaxPicture> { DaxPicture.Create(b.Width, b.Height, b.X, b.Y, [baseRow], delay: b.Delay) };
        for (int k = 1; k < tiles.Count; k++)
        {
            var d = dos[k];
            var t = tiles[k];
            if (d.Width != b.Width || d.Height != b.Height || d.Items.Count != 1 || t.Width > b.Width || t.Height > b.Height)
                return null;
            var raw = t.Decode();
            var delta = new byte[baseRow.Length];
            for (int y = 0; y < t.Height; y++)
                for (int x = 0; x < t.Width; x++)
                {
                    int i = y * b.Width + x;
                    byte v = raw[y * t.Width + x] == CotabAmigaTile.Transparent ? baseRow[i] : px[k][y * t.Width + x];
                    delta[i] = (byte)(baseRow[i] ^ v);
                }
            o.Add(DaxPicture.Create(d.Width, d.Height, d.X, d.Y, [delta], delay: d.Delay));
        }
        return o;
    }

    /// <summary>The DOS documents of the module being written (the template).</summary>
    private sealed class DosArt(string root)
    {
        private readonly Dictionary<(string, int, int), (ArtDocument Doc, IReadOnlyList<DaxPicture> Frames)?> _cache = [];

        private string Json(string c, int bank, int id) =>
            Path.Combine(root, ArtDocument.PathOf("dos", c, bank, id).Replace('/', Path.DirectorySeparatorChar) + ".json");

        public List<int> Banks(string c, int id) =>
            [.. Enumerable.Range(0, 10).Where(b => File.Exists(Json(c, b, id)) && Frames(c, b, id) is not null)];

        public (ArtDocument Doc, IReadOnlyList<DaxPicture> Frames)? Frames(string c, int bank, int id)
        {
            if (!_cache.TryGetValue((c, bank, id), out var v))
            {
                var p = Json(c, bank, id);
                v = File.Exists(p) && ModuleJson.Read<ArtDocument>(p) is { Frames: not null } doc && PorArtCodec.ReadFrames(doc, p) is { } f
                    ? (doc, f) : null;
                _cache[(c, bank, id)] = v;
            }
            return v;
        }

        public (bool Animation, string Shape) Animation(string c, int bank, int id) =>
            Frames(c, bank, id) is var (doc, f)
                ? (doc.Animation, string.Join(", ", f.Select(x => $"{x.Items.Count} × {x.Width}×{x.Height}")))
                : (false, "none");

        /// <summary>The block's pixels as a comparable key.</summary>
        public string Key(string c, int bank, int id) =>
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                Frames(c, bank, id)!.Value.Frames.SelectMany(f => f.Items.SelectMany(x => x)).ToArray()));
    }

    /// <summary><c>ALWAYS.TLB</c>'s palette entry the program sets for a fight (<c>h0:35476</c>: entry 87).</summary>
    public const int FightPaletteEntry = 87;

    /// <summary>
    /// The game palette (entry 0) and the fight palette (entry <see cref="FightPaletteEntry"/>) of <c>ALWAYS.TLB</c>, both
    /// in EGA order (the game palette's order, <see cref="EgaOrder"/>): <see cref="CotabAmigaPalettesDocument"/>.
    /// </summary>
    public static CotabAmigaPalettesDocument Palettes(string amigaDir)
    {
        var always = CotabAmigaArt.Files(amigaDir).FirstOrDefault(p => Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Curse Amiga: ALWAYS.TLB (disk 1) not found in {amigaDir}");
        var lib = CotabAmigaLibrary.Read(File.ReadAllBytes(always));
        var game = CotabAmigaTile.Parse(lib.Entries[0].Data).PaletteRgb();
        var fightTile = lib.Entries.Count > FightPaletteEntry ? CotabAmigaTile.Parse(lib.Entries[FightPaletteEntry].Data) : null;
        if (game.Length < 48 || fightTile is not { Kind: CotabAmigaTileKind.Palette } || fightTile.PaletteRgb() is not { Length: >= 48 } fight)
            throw new FormatException("Curse Amiga: ALWAYS.TLB entries 0 and 87 are not the game and fight palettes");
        var order = EgaOrder(game);
        return new CotabAmigaPalettesDocument
        {
            Game = [.. EgaOrderedPalette(game, order).Take(48).Select(b => (int)b)],
            Fight = [.. EgaOrderedPalette(fight, order).Take(48).Select(b => (int)b)],
        };
    }

    /// <summary>Writes the Amiga art into <paramref name="moduleRoot"/> (a Curse module whose DOS art is written).</summary>
    public static CotabAmigaArtReport Import(string amigaDir, string moduleRoot)
    {
        var report = new CotabAmigaArtReport();
        var (blocks, palette, skipped, files) = Build(amigaDir, moduleRoot, report.Clipped);
        report.Skipped.AddRange(skipped);
        foreach (var f in files.Distinct().Order(StringComparer.Ordinal))
            report.Inputs.Add(new ModuleInput
            {
                File = "amiga/" + Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f),
                Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))),
            });
        foreach (var b in blocks)
        {
            Write(moduleRoot, b, palette);
            report.Pictures++;
        }
        var palettesPath = Path.Combine(moduleRoot, CotabAmigaPalettesDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(palettesPath)!);
        ModuleJson.Write(palettesPath, Palettes(amigaDir));
        return report;
    }

    private static void Write(string moduleRoot, Block b, byte[] palette)
    {
        var rel = ArtDocument.PathOf(Variant, b.Container, b.Bank, b.Id);
        string Out(string r) => Path.Combine(moduleRoot, r.Replace('/', Path.DirectorySeparatorChar));
        for (int i = 0; i < b.Frames.Count; i++)
        {
            var f = b.Frames[i];
            var png = Out(PorArtCodec.FramePath(rel, b.Animation, i));
            Directory.CreateDirectory(Path.GetDirectoryName(png)!);
            File.WriteAllBytes(png, IndexedPng.Encode(f.Width, f.Height * f.Items.Count, [.. f.Items.SelectMany(x => x)], palette));
        }
        ModuleJson.Write(Out(rel + ".json"), new ArtDocument
        {
            Animation = b.Animation,
            Frames = [.. b.Frames.Select(f => new ArtFrame
            {
                Width = f.Width, Height = f.Height, Items = f.Items.Count, X = f.X, Y = f.Y,
                Delay = b.Animation ? f.Delay : null,
            })],
            Layout = DosLayout,
            Source = new SourceRef { Container = b.Source, Block = b.AmigaId },
        });
    }

    /// <summary>
    /// Round trip: every block the import would write is in the module with the same frames and palette, and nothing
    /// else is under <c>art/amiga</c>.
    /// </summary>
    public static RoundTripReport Check(string amigaDir, GameModule module)
    {
        var r = new RoundTripReport();
        var root = module.Modules.Main.Root;
        var (blocks, palette, _, _) = Build(amigaDir, root);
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
            var got = PorArtCodec.ReadFrames(doc, path);
            bool same = doc.Layout == DosLayout && got is not null && got.Count == b.Frames.Count
                        && got.Zip(b.Frames).All(p => p.First.Width == p.Second.Width && p.First.Height == p.Second.Height
                                                      && p.First.X == p.Second.X && p.First.Y == p.Second.Y
                                                      && p.First.Items.Count == p.Second.Items.Count
                                                      && p.First.Items.Zip(p.Second.Items).All(q => q.First.AsSpan().SequenceEqual(q.Second)));
            var png = Path.Combine(root, PorArtCodec.FramePath(rel[..^5], doc.Animation, 0).Replace('/', Path.DirectorySeparatorChar));
            if (!same || IndexedPng.Palette(File.ReadAllBytes(png)) is not { } pal || !pal.AsSpan(0, 48).SequenceEqual(palette))
                r.Mismatches.Add($"amiga {b.Container} {b.Bank} {b.Id}: frames or palette differ from the Amiga library");
        }
        expected.Add(CotabAmigaPalettesDocument.RelativePath);
        var palettesPath = Path.Combine(root, CotabAmigaPalettesDocument.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var want = Palettes(amigaDir);
        if (!File.Exists(palettesPath) || ModuleJson.Read<CotabAmigaPalettesDocument>(palettesPath) is not { } gotPal
            || !gotPal.Game.SequenceEqual(want.Game) || !gotPal.Fight.SequenceEqual(want.Fight))
            r.Mismatches.Add($"{CotabAmigaPalettesDocument.RelativePath}: missing or not ALWAYS.TLB's entries 0 and 87");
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

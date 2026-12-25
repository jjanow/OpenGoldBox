using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier Amiga v1.0's art into a module (docs/re/gtsf-art.md section 3): the pictures of its
/// <c>*.TLB</c> libraries (Curse's format, <see cref="CotabAmigaLibrary"/>, with five planes) written as
/// <c>art/amiga/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;</c> in the shape of the DOS document of the same block, each PNG with the 32
/// colours the program loads for it. A picture DOS has no block for, or of another shape, is left out: DOS draws there.
/// <para>
/// Pens: the libraries use the same 32 colours as the DOS VGA art under other numbers. <see cref="Order"/> puts them in DOS's
/// numbers, so the drawers' rules for black, see-through and the party's colours hold; what pens 0, 8, 13 and 19 stand for
/// depends on the library. The title's pages keep the pens' numbers: nothing recolours them.
/// </para>
/// </summary>
public static class GtsfAmigaArtImport
{
    public const string Variant = CotabAmigaArtImport.Variant;

    /// <summary>The program, whose data hunk holds every palette but the PIC pictures' own.</summary>
    public const string Program = "GateWay";

    /// <summary>Which pens stand for black, blue and the see-through colour (<see cref="Order"/>).</summary>
    private enum Pens { Portrait, Wall, Scene, Tiles, DungeonGround, WildGround, Icon }

    private sealed record Library(string File, string Container, string Category, Pens Pens, CotabAmigaArtImport.Shape Shape);

    private static readonly Library[] Libraries =
    [
        new("WALLS.TLB", "8x8d", "wall", Pens.Wall, CotabAmigaArtImport.Shape.ById),
        new("SKY.TLB", "sky", "wall", Pens.Wall, CotabAmigaArtImport.Shape.ByPosition),
        new("PIC.TLB", "pic", "picture", Pens.Portrait, CotabAmigaArtImport.Shape.ById),
        new("BIGPIC.TLB", "bigpic", "picture", Pens.Scene, CotabAmigaArtImport.Shape.ById),
        new("HEAD.TLB", "head", "portrait", Pens.Portrait, CotabAmigaArtImport.Shape.ById),
        new("BODY.TLB", "body", "portrait", Pens.Portrait, CotabAmigaArtImport.Shape.ById),
        new("CPIC.TLB", "cpic", "icon", Pens.Icon, CotabAmigaArtImport.Shape.ById),
        new("CHEAD.TLB", "chead", "icon", Pens.Icon, CotabAmigaArtImport.Shape.ById),
        new("CBODY.TLB", "cbody", "icon", Pens.Icon, CotabAmigaArtImport.Shape.ById),
        new("COMSPR.TLB", "comspr", "icon", Pens.Icon, CotabAmigaArtImport.Shape.ById),
        new("DUNGCOM.TLB", "dungcom", "combatGround", Pens.DungeonGround, CotabAmigaArtImport.Shape.AllInBlock1),
        new("WILDCOM.TLB", "wildcom", "combatGround", Pens.WildGround, CotabAmigaArtImport.Shape.AllInBlock1),
        new("RANDCOM.TLB", "randcom", "combatGround", Pens.DungeonGround, CotabAmigaArtImport.Shape.AllInBlock1),
        new("TITLE.TLB", "title", "title", Pens.Scene, CotabAmigaArtImport.Shape.Title),
    ];

    /// <summary>The see-through colour of DOS's walls and skies, and the ground documents' colour for the wilderness's ground.</summary>
    public const byte WallHole = 13, WildGroundColour = 13;

    private const byte Black = 0, Blue = 1, Magenta = 13;

    /// <summary>DOS's number for each pen whose meaning is the same in every library (−1: 0, 13 and 19, <see cref="Order"/>).</summary>
    private static readonly int[] Common =
        [-1, 16, 17, 3, 4, 18, 6, 2, 8, 9, 10, 19, 12, -1, 14, 15, 5, 11, 7, -1, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31];

    private static int[] Order(Pens pens)
    {
        var (p0, p13, p19) = pens switch
        {
            Pens.Portrait => (Blue, Magenta, Black),
            Pens.Scene or Pens.Tiles => (Black, Blue, Magenta),
            Pens.DungeonGround => (Black, Blue, (byte)8), // colour 0 is the ground here, 8 black (tpov_0138:0000's swap already made)
            Pens.WildGround => (WildGroundColour, Blue, (byte)8),
            Pens.Icon => (Black, Blue, (byte)8), // no icon uses pen 0
            _ => (Blue, Blue, Black),
        };
        var o = (int[])Common.Clone();
        (o[0], o[13], o[19]) = (p0, p13, p19);
        return o;
    }

    private static int Hole(Pens pens) => pens is Pens.Wall ? WallHole : pens is Pens.Icon ? 0 : -1;

    // ---- the program's palettes --------------------------------------------------------------------------------------

    /// <summary>
    /// The data hunk's palettes, as A4 displacements (32 colours of 3 bytes, a gun in each byte's high nibble). The routine
    /// <c>h0:c670</c> picks a head's or body's by its number.
    /// </summary>
    private const int Fight = -0x7494, PortraitLow = -0x7434, PortraitHigh = -0x73D4, View = -0x7374, Overland = -0x7314, TitlePage = -0x5E52;

    private static int SceneAt(int id) => id switch
    {
        122 => -0x71F4, 123 => -0x7194, 124 => -0x7134, 125 => -0x70D4, >= 126 => -0x72B4, _ => -0x7254,
    };

    /// <summary>The overland's tile blocks (the script's LOADFILES with $4BE7 = 0 names them); the others are walls.</summary>
    private static bool IsTiles(int id) => id is 18 or >= 50 and < 100;

    private const int A4 = 0x7FFE, A4LoadAt = 0x41972;

    /// <summary>The program's data hunk, after checking that it is the v1.0 program.</summary>
    private static byte[] DataHunk(byte[] program)
    {
        var hunks = AmigaHunks.Parse(program);
        byte[] load = [0x49, 0xF9, 0x00, 0x00, 0x7F, 0xFE];
        if (hunks.Count < 2 || hunks[0] is not { Type: AmigaHunks.Code, DataOffset: { } code } || hunks[1] is not { Type: AmigaHunks.Data, DataOffset: { } data }
            || A4LoadAt + load.Length > hunks[0].Size || !program.AsSpan(code + A4LoadAt, load.Length).SequenceEqual(load))
            throw new FormatException($"{Program}: not the Amiga v1.0 program");
        return program.AsSpan(data, hunks[1].Size).ToArray();
    }

    private static byte[] Rgb(byte[] data, int displacement) =>
        [.. data.AsSpan(A4 + displacement, 96).ToArray().Select(b => (byte)((b >> 4) * 17))];

    /// <summary>The pens' colours at DOS's numbers. The numbers no pen has are black.</summary>
    private static byte[] Ordered(byte[] rgb, int[] order)
    {
        var o = new byte[96];
        // Two pens may share a number (black 8 and 19, blue 0 and 13): the pen whose meaning is fixed is written last.
        foreach (int pen in Enumerable.Range(0, 32).OrderBy(p => p is 0 or 13 or 19 ? 0 : 1))
            rgb.AsSpan(3 * pen, 3).CopyTo(o.AsSpan(3 * order[pen]));
        return o;
    }

    private static readonly byte[] FightBlue = [0, 0, 0xAA], DungeonGroundRgb = [0x33, 0x33, 0x33], WildGroundRgb = [0xCC, 0x77, 0x33];

    /// <summary>
    /// The fight's palette. The program writes pens 0 and 13 itself at a fight's start (<c>h0:28</c>): pen 0 the ground, dark
    /// grey in a dungeon, brown in the wilderness and blue under water, pen 13 blue in the wilderness and magenta elsewhere.
    /// Blue is what DOS draws for pen 13 in every icon. One palette serves both grounds, at colours 0 and 13.
    /// </summary>
    private static byte[] FightColours(byte[] data, Pens pens)
    {
        var o = Ordered(Rgb(data, Fight), Order(pens));
        FightBlue.CopyTo(o, 3 * Blue);
        (pens == Pens.Icon ? [0, 0, 0] : DungeonGroundRgb).CopyTo(o, 0);
        (pens == Pens.Icon ? [0xFF, 0x55, 0xFF] : WildGroundRgb).CopyTo(o, 3 * WildGroundColour);
        return o;
    }

    // ---- files -------------------------------------------------------------------------------------------------------

    /// <summary>The art category of a DOS container (any case), or null where DOS alone draws.</summary>
    public static string? Category(string container) =>
        Libraries.FirstOrDefault(l => l.Container.Equals(container, StringComparison.OrdinalIgnoreCase))?.Category;

    /// <summary>"Best" is the DOS art in every category: the same drawings, with sixteen colours more of its own.</summary>
    public static Dictionary<string, string> BestDefaults() =>
        Libraries.Select(l => l.Category).Distinct().Order(StringComparer.Ordinal).ToDictionary(c => c, _ => "dos");

    /// <summary>The program and the libraries the import reads under <paramref name="amigaDir"/>: the cache key's inputs. <c>WALLS.TLB</c>
    /// is on two disks with different blocks.</summary>
    public static IReadOnlyList<string> InputFiles(string amigaDir) =>
        [.. CotabAmigaArt.Files(amigaDir).Where(p => Libraries.Any(l => l.File.Equals(Path.GetFileName(p), StringComparison.OrdinalIgnoreCase)))
            .Append(CotabAmigaSoundImport.Find(amigaDir, Program)).OfType<string>()];

    /// <summary>The names of the files a whole set has that <paramref name="amigaDir"/> lacks.</summary>
    public static IReadOnlyList<string> Missing(string amigaDir)
    {
        var have = InputFiles(amigaDir).Select(p => Path.GetFileName(p).ToUpperInvariant()).ToHashSet();
        return [.. Libraries.Select(l => l.File).Prepend(Program).Where(n => !have.Contains(n.ToUpperInvariant()))];
    }

    // ---- the import --------------------------------------------------------------------------------------------------

    /// <summary>The documents for the module at <paramref name="moduleRoot"/> (its DOS art is the template) and what is left out.</summary>
    public static (List<CotabAmigaArtImport.Block> Blocks, List<string> Skipped) Build(string amigaDir, string moduleRoot)
    {
        if (Missing(amigaDir) is { Count: > 0 } missing)
            throw new FileNotFoundException($"Gateway Amiga: {string.Join(", ", missing)} not found in {amigaDir}");
        var files = InputFiles(amigaDir);
        var data = DataHunk(File.ReadAllBytes(files.Single(p => Path.GetFileName(p).Equals(Program, StringComparison.OrdinalIgnoreCase))));
        var blocks = new List<CotabAmigaArtImport.Block>();
        var skipped = new List<string>();
        var dos = new CotabAmigaArtImport.DosArt(moduleRoot);
        foreach (var lib in Libraries)
            foreach (var path in files.Where(p => Path.GetFileName(p).Equals(lib.File, StringComparison.OrdinalIgnoreCase)))
            {
                var library = CotabAmigaLibrary.Read(File.ReadAllBytes(path));
                if (lib.Shape == CotabAmigaArtImport.Shape.Title)
                    Title(blocks, skipped, dos, lib, library, data);
                else
                    foreach (var (amigaId, tiles, own) in CotabAmigaArtImport.Pictures(library, lib.Shape))
                        Picture(blocks, skipped, dos, lib, amigaId, tiles, own, data);
            }
        return (blocks, skipped);
    }

    private static void Picture(List<CotabAmigaArtImport.Block> blocks, List<string> skipped, CotabAmigaArtImport.DosArt dos, Library lib,
        int amigaId, List<CotabAmigaTile> tiles, byte[]? own, byte[] data)
    {
        int id = lib.Shape switch
        {
            CotabAmigaArtImport.Shape.ByPosition => CotabAmigaArtImport.SkyFirst + amigaId,
            CotabAmigaArtImport.Shape.AllInBlock1 => 1,
            _ => amigaId,
        };
        var pens = lib.Pens == Pens.Wall && lib.Container == "8x8d" && IsTiles(id) ? Pens.Tiles : lib.Pens;
        var order = Order(pens);
        int hole = Hole(pens);
        byte[]? palette = pens switch
        {
            Pens.Icon or Pens.DungeonGround or Pens.WildGround => FightColours(data, pens),
            Pens.Wall => Ordered(Rgb(data, View), order),
            Pens.Tiles => Ordered(Rgb(data, Overland), order),
            Pens.Scene => Ordered(Rgb(data, SceneAt(id)), order),
            _ when lib.Container == "pic" => own is { Length: >= 96 } ? Ordered(own, order) : null,
            _ => Ordered(Rgb(data, id < 50 ? PortraitLow : PortraitHigh), order),
        };
        if (palette is null)
        {
            skipped.Add($"{lib.File} {amigaId}: no palette of 32 colours");
            return;
        }
        List<byte[]> px;
        if (lib.Container == "8x8d")
        {
            px = Walls(dos, id, tiles, order, hole);
            tiles = [.. px.Select(_ => tiles[0])]; // for their size
        }
        else
            px = [.. tiles.Select(t => CotabAmigaArtImport.Remap(t.Decode(), order, hole))];
        CotabAmigaArtImport.Place(blocks, skipped, dos, lib.Container, id, lib.File, amigaId, px, tiles,
            lib.Shape == CotabAmigaArtImport.Shape.ByPosition ? (d, _) => CotabAmigaArtImport.FitPlaced(d, px[0], tiles[0], hole) : null, palette);
    }

    /// <summary>
    /// A wall block's tiles in DOS's count, with DOS's tile where the Amiga has none: the wide sets 15, 30, 31 and 36 hold 213 entries
    /// for DOS's 210 and entry 209 is empty, and the common block 202 has 20 for DOS's 40.
    /// </summary>
    private static List<byte[]> Walls(CotabAmigaArtImport.DosArt dos, int id, List<CotabAmigaTile> tiles, int[] order, int hole)
    {
        if (dos.Banks("8x8d", id) is not [var bank, ..] || dos.Frames("8x8d", bank, id) is not var (_, frames) || frames is not [var d])
            return [.. tiles.Select(t => CotabAmigaArtImport.Remap(t.Decode(), order, hole))];
        var o = new List<byte[]>();
        for (int i = 0; i < d.Items.Count; i++)
            o.Add(i < tiles.Count && tiles[i] is { Payload.Length: > 0 } t && t.Width == d.Width && t.Height == d.Height
                ? CotabAmigaArtImport.Remap(t.Decode(), order, hole) : d.Items[i]);
        return o;
    }

    /// <summary>
    /// The title's five pages (<c>h0:1ed3e</c>), each with the colours the program has when it shows it: the title palette and the bytes it
    /// writes into it before the page (from the offset, high nibbles count). The painting is in two halves, tiles 4 and 5.
    /// </summary>
    private static readonly (int[] Tiles, int At, byte?[] Colours)[] TitlePages =
    [
        ([1], 0, []),
        ([2], 0x39, [0xD0, 0, 0, 0xC0, 0xC0, 0xC0]),
        ([3], 0x38, [0x60, 0xC0, 0xC0, 0xC0, 0xF0, 0x40, 0, 0x80, 0x30, 0]),
        ([4, 5], 0x36, [0xF0, null, 0, 0xD0, 0, 0, 0x50, 0, 0x50, 0x90, null, 0xA0, 0x70, 0, 0, 0xA0, 0x80, 0xA0]),
        ([6], 0x36, [0, null, 0x60]),
    ];

    private static void Title(List<CotabAmigaArtImport.Block> blocks, List<string> skipped, CotabAmigaArtImport.DosArt dos, Library lib,
        CotabAmigaLibrary library, byte[] data)
    {
        var tiles = CotabAmigaArtImport.Pictures(library, lib.Shape).SelectMany(g => g.Tiles).ToList();
        data = (byte[])data.Clone(); // the program's own copy, changed from page to page
        foreach (var (id, (parts, at, colours)) in TitlePages.Index().Select(p => (p.Index + 1, p.Item)))
        {
            foreach (var (i, value) in colours.Index())
                data[A4 + TitlePage + at + i] = value ?? data[A4 + TitlePage + at + i];
            if (dos.Banks(lib.Container, id).Count == 0 || parts[^1] > tiles.Count)
            {
                skipped.Add($"{lib.File} {id}: no DOS block or no tile for it");
                continue;
            }
            byte[]? page = null;
            foreach (int part in parts)
                page = CotabAmigaArtImport.Screen(page, tiles[part - 1], 0, 0);
            blocks.Add(new(lib.Container, 0, id, lib.File, parts[0], false,
                [DaxPicture.Create(CotabAmigaArtImport.ScreenWidth, CotabAmigaArtImport.ScreenHeight, 0, 0, [page!])], Rgb(data, TitlePage)));
        }
    }

    /// <summary>Writes the Amiga art into <paramref name="moduleRoot"/> (a Gateway module whose DOS art is written).</summary>
    public static CotabAmigaArtReport Import(string amigaDir, string moduleRoot)
    {
        var report = new CotabAmigaArtReport();
        var (blocks, skipped) = Build(amigaDir, moduleRoot);
        report.Skipped.AddRange(skipped);
        foreach (var f in InputFiles(amigaDir))
            report.Inputs.Add(new ModuleInput
            {
                File = "amiga/" + Path.GetFileName(Path.GetDirectoryName(f)) + "/" + Path.GetFileName(f),
                Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f))),
            });
        foreach (var b in blocks)
            CotabAmigaArtImport.Write(moduleRoot, b, b.Palette!);
        report.Pictures = blocks.Count;
        return report;
    }

    /// <summary>Round trip: the module has exactly the documents the import would write, with the same pixels and colours.</summary>
    public static RoundTripReport Check(string amigaDir, GameModule module)
    {
        var root = module.Modules.Main.Root;
        return CotabAmigaArtImport.CheckBlocks(root, Build(amigaDir, root).Blocks);
    }
}

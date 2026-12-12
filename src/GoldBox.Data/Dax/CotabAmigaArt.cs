namespace GoldBox.Data.Dax;

/// <summary>One picture of a Curse Amiga library: where it sits, its tile and the palette to show it with.</summary>
/// <param name="Path">Entry positions from the file down, joined by '/' (e.g. "PIC.TLB/2/0").</param>
/// <param name="Ids">The index ids on the way down, joined by '/' ("-" where a level has no index).</param>
/// <param name="PaletteSource">The path of the palette entry used, or the default's name.</param>
public sealed record CotabAmigaArtItem(string Library, string Path, string Ids, CotabAmigaTile Tile, byte[] Palette, string PaletteSource);

/// <summary>
/// Walks Curse of the Azure Bonds Amiga v1.0's art libraries (docs/re/cotab-amiga-art.md): every <c>*.TLB</c> under
/// a folder (disk 1's <c>DISKA</c>, disk 2's <c>DISKB</c>), nested libraries unpacked. A palette entry (mode 8)
/// colours the pictures after it in its library and nested ones; others take the default, <c>ALWAYS.TLB</c>'s first
/// entry (the game palette). This is the dump's choice; the program itself (read s142, cotab-amiga-art.md "Which palette
/// is set") loads palettes only through h0:3bf62: ALWAYS.TLB 0 at start-up and after a fight, ALWAYS.TLB 87 for a fight,
/// so every picture shows under the game palette (fights under 87) and the libraries' own palette entries are never set.
/// </summary>
public static class CotabAmigaArt
{
    /// <summary>The <c>*.TLB</c> files under <paramref name="dir"/> (three folders deep), ordered by disk folder then name.</summary>
    public static IReadOnlyList<string> Files(string dir) =>
        Directory.Exists(dir)
            ? [.. Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive })
                .Where(p => p.EndsWith(".TLB", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => Path.GetFileName(Path.GetDirectoryName(p)), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)]
            : [];

    /// <summary>The game palette: <c>ALWAYS.TLB</c> entry 0 when found under <paramref name="dir"/>, else null.</summary>
    public static byte[]? GamePalette(string dir)
    {
        var always = Files(dir).FirstOrDefault(p => Path.GetFileName(p).Equals("ALWAYS.TLB", StringComparison.OrdinalIgnoreCase));
        if (always is null)
            return null;
        var lib = CotabAmigaLibrary.Read(File.ReadAllBytes(always));
        return CotabAmigaTile.Parse(lib.Entries[0].Data).PaletteRgb();
    }

    /// <summary>
    /// The pens a Secret of the Silver Blades Amiga picture's own palette entry sets (docs/re/sotsb-amiga-art.md §2):
    /// <c>h0:1c954</c> copies the game palette and takes only colours 3, 10, 11, 12 and 14 from the picture's entry 0.
    /// </summary>
    public static readonly int[] SotsbPicturePens = [3, 10, 11, 12, 14];

    /// <summary>
    /// True when <paramref name="dir"/> holds Secret of the Silver Blades Amiga's disks (its <c>SECRET.SLB</c> or
    /// <c>SECRET.FON</c>), not Curse's.
    /// </summary>
    public static bool IsSotsb(string dir) =>
        Directory.Exists(dir) && Directory.EnumerateFiles(dir, "SECRET.*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive })
            .Any(p => Path.GetExtension(p).Equals(".SLB", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(p).Equals(".FON", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Every picture and palette entry of <paramref name="lib"/>, depth first. A palette entry colours the pictures after
    /// it: all its colours, or with <paramref name="pens"/> only those (SotSB's pictures, <see cref="SotsbPicturePens"/>).
    /// </summary>
    public static IEnumerable<CotabAmigaArtItem> Walk(string name, CotabAmigaLibrary lib, byte[] palette, string paletteSource, IReadOnlyList<int>? pens = null)
    {
        var items = new List<CotabAmigaArtItem>();
        Walk(name, name, name, lib, palette, paletteSource, pens, items);
        return items;
    }

    private static void Walk(string file, string path, string ids, CotabAmigaLibrary lib, byte[] pal, string palSrc, IReadOnlyList<int>? pens, List<CotabAmigaArtItem> items)
    {
        foreach (var e in lib.Items)
        {
            string p = $"{path}/{e.Position}", i = $"{ids}/{(e.Id is { } id ? id.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")}";
            if (e.Library is { } child)
            {
                Walk(file, p, i, child, pal, palSrc, pens, items);
                continue;
            }
            if (lib.Type != "TILE")
                continue;
            var tile = CotabAmigaTile.Parse(e.Data);
            if (tile.Kind == CotabAmigaTileKind.Palette)
            {
                var colours = tile.PaletteRgb();
                if (colours.Length > 0)
                {
                    pal = (byte[])pal.Clone();
                    if (pens is null)
                        colours.CopyTo(pal, 0);
                    else
                        foreach (int k in pens)
                            if (3 * k + 3 <= colours.Length)
                                colours.AsSpan(3 * k, 3).CopyTo(pal.AsSpan(3 * k));
                    palSrc = p;
                }
            }
            items.Add(new CotabAmigaArtItem(file, p, i, tile, pal, palSrc));
        }
    }
}

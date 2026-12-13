namespace GoldBox.Data.Dax;

/// <summary>
/// Pools of Darkness Amiga v1.0's art (docs/re/pod-amiga-art.md): Curse's GLIB / TILE libraries (read by
/// <see cref="CotabAmigaLibrary"/>, <see cref="CotabAmigaTile"/>, <see cref="CotabAmigaArt"/>) with five planes and 32
/// colours (<see cref="CotabAmigaTile.FivePlanes"/>).
/// </summary>
public static class PodAmigaArt
{
    /// <summary>
    /// The pens a PoD Amiga picture's own palette entry sets (pod-amiga-art.md section 2): PoD's <c>h0:1c5e8</c> copies the
    /// game palette (<c>ALWAYS.TLB</c> 0) and takes colours 1, 2, 3 and 19–31 from the picture's entry 0 (the loop at
    /// <c>h0:1c632</c>: d2 = 1, 2, 3, then 0x13 … 0x1F).
    /// </summary>
    public static readonly int[] PicturePens = [1, 2, 3, .. Enumerable.Range(19, 13)];

    /// <summary>True when <paramref name="dir"/> holds Pools of Darkness Amiga's disks (its <c>pod.mx</c> or <c>pod.fon</c>).</summary>
    public static bool IsPod(string dir) =>
        Directory.Exists(dir) && Directory.EnumerateFiles(dir, "POD.*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, MatchCasing = MatchCasing.CaseInsensitive })
            .Any(p => Path.GetExtension(p).Equals(".MX", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(p).Equals(".FON", StringComparison.OrdinalIgnoreCase));
}

using System.Globalization;
using System.Text;
using System.Text.Json;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;

namespace GoldBox.Tools;

/// <summary>
/// cotab-amiga-art: dumps every picture of Curse of the Azure Bonds Amiga v1.0's <c>*.TLB</c> libraries
/// (docs/re/cotab-amiga-art.md) as indexed PNGs, with an inventory (inventory.json, inventory.md).
/// <code>
///   cotab-amiga-art DIR OUT
/// </code>
/// DIR holds the unpacked disks (DISKA and DISKB, any depth up to three). Each PNG is OUT/LIB/PATH.png (PATH the
/// entry positions joined by '-'); holes of masked and sparse pictures are clear (palette entry 16, tRNS).
/// </summary>
public static class ArtCommands
{
    public static int CotabAmigaArt(string[] a)
    {
        if (a.Length < 2)
        {
            Console.Error.WriteLine("usage: cotab-amiga-art DIR OUT");
            return 2;
        }
        string dir = a[0], outDir = a[1];
        var files = Data.Dax.CotabAmigaArt.Files(dir);
        if (files.Count == 0)
            throw new IOException($"no .TLB files under {dir}");
        var game = Data.Dax.CotabAmigaArt.GamePalette(dir) ?? IndexedPng.EgaPalette;
        string gameSrc = Data.Dax.CotabAmigaArt.GamePalette(dir) is null ? "ega" : "ALWAYS.TLB/0";
        Directory.CreateDirectory(outDir);
        bool sotsb = Data.Dax.CotabAmigaArt.IsSotsb(dir), pod = PodAmigaArt.IsPod(dir);
        int colours = game.Length / 3; // 16, or 32 on PoD's five planes (docs/re/pod-amiga-art.md)
        var rows = new List<Dictionary<string, object?>>();
        var md = new StringBuilder(pod ? "# Pools of Darkness Amiga v1.0 art inventory\n\n" : sotsb ? "# Secret of the Silver Blades Amiga v1.0 art inventory\n\n" : "# Curse Amiga v1.0 art inventory\n\n");
        int pngs = 0, failed = 0;
        foreach (var f in files)
        {
            string name = Path.GetFileName(f).ToUpperInvariant();
            string disk = Path.GetFileName(Path.GetDirectoryName(f)) ?? "";
            string key = $"{disk}/{name}";
            var lib = CotabAmigaLibrary.Read(File.ReadAllBytes(f));
            var items = Data.Dax.CotabAmigaArt.Walk(name, lib, game, gameSrc, pod ? PodAmigaArt.PicturePens : sotsb ? Data.Dax.CotabAmigaArt.SotsbPicturePens : null).ToList();
            md.Append(CultureInfo.InvariantCulture, $"## {key}\n\ntype {lib.Type}, {lib.Entries.Count} entries{(lib.HasIndex ? " (index first)" : "")}, {items.Count} tiles\n\n");
            md.Append("| path | ids | size | offset | mode | palette |\n|---|---|---|---|---|---|\n");
            string libOut = Path.Combine(outDir, disk, Path.GetFileNameWithoutExtension(name));
            Directory.CreateDirectory(libOut);
            foreach (var it in items)
            {
                var t = it.Tile;
                string? png = null, error = null;
                if (t.Kind != CotabAmigaTileKind.Palette)
                {
                    try
                    {
                        var px = t.Decode();
                        for (int i = 0; i < px.Length; i++)
                            if (px[i] == CotabAmigaTile.Transparent) px[i] = (byte)colours;
                        var pal = new byte[(colours + 1) * 3];
                        it.Palette.AsSpan(0, Math.Min(it.Palette.Length, 3 * colours)).CopyTo(pal);
                        pal[3 * colours] = 0xFF; pal[3 * colours + 2] = 0xFF;
                        png = Path.Combine(libOut, it.Path[(it.Path.IndexOf('/') + 1)..].Replace('/', '-') + ".png");
                        File.WriteAllBytes(png, IndexedPng.Encode(t.Width, t.Height, px, pal, colours));
                        pngs++;
                    }
                    catch (DaxFormatException e)
                    {
                        error = e.Message;
                        failed++;
                    }
                }
                rows.Add(new()
                {
                    ["disk"] = disk, ["library"] = name, ["path"] = it.Path, ["ids"] = it.Ids,
                    ["width"] = t.Width, ["height"] = t.Height, ["rowOffset"] = t.RowOffset, ["columnOffset"] = t.ColumnOffset,
                    ["mode"] = t.Mode, ["kind"] = t.Kind.ToString(), ["bytes"] = t.Payload.Length + CotabAmigaTile.HeaderSize,
                    ["palette"] = it.PaletteSource,
                    ["rgb"] = t.Kind == CotabAmigaTileKind.Palette ? Convert.ToHexString(t.PaletteRgb()) : null,
                    ["png"] = png is null ? null : Path.GetRelativePath(outDir, png), ["error"] = error,
                });
                md.Append(CultureInfo.InvariantCulture,
                    $"| {it.Path} | {it.Ids} | {t.Width}×{t.Height} | {t.RowOffset},{t.ColumnOffset} | {t.Mode:X2} {t.Kind} | {it.PaletteSource} |{(error is null ? "" : " " + error)}\n");
            }
            md.Append('\n');
        }
        File.WriteAllText(Path.Combine(outDir, "inventory.json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(outDir, "inventory.md"), md.ToString());
        Console.WriteLine($"{files.Count} libraries, {rows.Count} tiles, {pngs} PNGs, {failed} not decoded");
        return failed == 0 ? 0 : 1;
    }
}

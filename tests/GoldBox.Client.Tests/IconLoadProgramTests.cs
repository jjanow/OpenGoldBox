using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The icon loader 0x31C34 against the program itself: the private fixture <c>program-v1.3/icon_load.json</c>
/// (<c>tools/scripts/por_iconload_oracle.py</c>) loads every CPIC&lt;d&gt;, COMSPR, ICON, CHEAD and CBODY block below
/// 0x80 (CHEAD / CBODY with the size letters S and T) into an icon slot under emulation, the picture read, its mask
/// and the recolour START 0x649C run. Each slot's pose and attack pose (block + 0x80) must equal, as EGA planes
/// with colour 0 see-through (the mask from the block as read, the recolour after it), what the engine draws:
/// <see cref="CombatArt.Monster"/> for CPIC (13 → 8), <see cref="CombatArt.Sprite"/> for COMSPR,
/// <see cref="PorOverlandArt.MarkerPicture"/> for ICON (13 → 0, kept opaque), and the plain picture for CHEAD /
/// CBODY (T: block + 0x40, the party-icon rule of <c>CombatArt.Party</c>).
/// </summary>
public class IconLoadProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "icon_load.json") : null;
    private static readonly string? Game = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { Length: > 0 } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_) || Game is null)
                Skip = "needs the private fixture program-v1.3/icon_load.json and GOLDBOX_POR_DIR";
        }
    }

    private static string Hash(byte[] b) => Convert.ToHexStringLower(SHA1.HashData(b))[..16];

    /// <summary>EGA planes of one item (bit 7 = the left pixel, planes 0..3 per byte group), see-through where the
    /// block's own pixel is 0 (mask set, planes cleared), as START 0x4751 builds them.</summary>
    private static (string Data, string Mask) Planes(byte[] px, byte[] read, int w8, int h)
    {
        int groups = h * w8;
        var data = new byte[groups * 4];
        var m = new byte[groups];
        for (int g = 0; g < groups; g++)
        {
            for (int i = 0; i < 8; i++)
            {
                int v = px[g * 8 + i], bit = 0x80 >> i;
                if (read[g * 8 + i] == 0)
                    m[g] |= (byte)bit;
                for (int d = 0; d < 4; d++)
                    if ((v & 1 << d) != 0)
                        data[g * 4 + d] |= (byte)bit;
            }
            for (int d = 0; d < 4; d++)
                data[g * 4 + d] &= (byte)~m[g];
        }
        return (Hash(data), Hash(m));
    }

    [OracleFact]
    public void Icon_loader_matches_the_program()
    {
        var dir = new PorGameDirectory(Game!);
        var art = new CombatArt(dir);
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString()!;
            int block = c.GetProperty("block").GetInt32(), disk = c.GetProperty("disk").GetInt32();
            foreach (var (pose, rec) in new[] { (0, c.GetProperty("pose")), (0x80, c.GetProperty("attack")) })
            {
                string where = $"{name} {block} +{pose:X}";
                string file = name switch { "CPIC" => $"CPIC{disk}", "CHEADS" or "CHEADT" => "CHEAD", "CBODYS" or "CBODYT" => "CBODY", _ => name };
                int id = block + pose + (name.EndsWith('T') && file is "CHEAD" or "CBODY" ? 0x40 : 0);
                if (dir.Picture(file, id) is not [{ Items.Count: 1 } pic])
                {
                    if (rec.ValueKind != JsonValueKind.Null)
                        fails.Add($"{where}: the engine has no single picture");
                    continue;
                }
                byte[] read = pic.Items[0];
                byte[]? px = name switch
                {
                    "CPIC" => art.Monster(block, pose != 0, disk)?.Pixels,
                    "COMSPR" => art.Sprite(block + pose)?.Pixels,
                    "ICON" => PorOverlandArt.MarkerPicture(read, 0).Pixels,
                    _ => read,
                };
                if (px is null || rec.ValueKind == JsonValueKind.Null)
                {
                    fails.Add($"{where}: picture missing ({px is null} / {rec.ValueKind})");
                    continue;
                }
                int w8 = rec.GetProperty("w").GetInt32(), h = rec.GetProperty("h").GetInt32();
                if (w8 * 8 != pic.Width || h != pic.Height || rec.GetProperty("n").GetInt32() != 1)
                {
                    fails.Add($"{where}: size");
                    continue;
                }
                var (data, mask) = Planes(px, read, w8, h);
                if (data != rec.GetProperty("data").GetString())
                    fails.Add($"{where}: planes differ");
                if (!rec.TryGetProperty("mask", out var pm) || pm.GetString() != mask)
                    fails.Add($"{where}: mask differs");
                n++;
            }
        }
        Assert.True(n >= 400, $"{n} pictures");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }
}

using GoldBox.Client.Play;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The encounter picture window run against the program: the fixture <c>program-v1.3/view_pictures.json.gz</c>
/// (private, from <c>tools/scripts/por_viewpic_oracle.py</c>) holds real PIC / SPRIT blocks loaded by the program's
/// picture loader 0x2E170 and drawn by the frame draw 0x2E0CE (both flags) or the sprite renderer 0x2E7D6, with the
/// 88 × 88 window the program left on the EGA page. <see cref="ViewPictures.Draw"/>, from the module built from the
/// same files, over the same background, must give the same window.
/// </summary>
public class ViewPictureProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "view_pictures.json.gz") : null;

    private static string? Game => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/view_pictures.json.gz";
            else if (Game is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    [OracleFact]
    public void Picture_frames_and_sprites_match_the_program_window()
    {
        using var doc = DrawProgramTests.Load(File_!);
        var pictures = new ViewPictures(PorModule.Open(PorModuleCache.Ensure(Game!,
            Path.Combine(Path.GetTempPath(), "goldbox-tests", "client-module-cache"))));
        var fails = new List<string>();
        int n = 0, sprites = 0, nil = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            int kind = k.GetProperty("kind").GetInt32(), disk = k.GetProperty("disk").GetInt32();
            int block = k.GetProperty("block").GetInt32(), entry = k.GetProperty("entry").GetInt32();
            var f = DrawProgramTests.Background(320, 200, k.GetProperty("seed").GetInt32());
            ViewPicture v;
            int frame = 0;
            if (kind == 0)
            {
                v = new ViewPicture(ViewPictureKind.Picture, block, null, 0, disk);
                frame = entry - 1;
            }
            else
            {
                sprites++;
                v = new ViewPicture(ViewPictureKind.Sprite, block, null, entry - 1, disk);
                if (entry > k.GetProperty("frames").GetInt32())
                    nil++;
            }
            pictures.Draw(f, 24, 24, v, frame);
            var window = new byte[88 * 88];
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    window[y * 88 + x] = f[24 + x, 24 + y];
            string tag = $"{(kind == 0 ? "PIC" : "SPRIT")}{disk} {block} entry {entry}" + (kind == 0 ? $" flag {k.GetProperty("flag")}" : "");
            string d = DrawProgramTests.Diff(DrawProgramTests.Hex(k.GetProperty("window").GetString()!), window, 88);
            if (d != "")
                fails.Add($"{tag}: {d}");
            if (k.GetProperty("outside_changed").GetArrayLength() != 0)
                fails.Add($"{tag}: the program drew outside the window");
        }
        Assert.True(sprites > 50 && n - sprites > 50 && nil > 0, $"{sprites} sprites, {nil} nil entries of {n}");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(15)));
    }
}

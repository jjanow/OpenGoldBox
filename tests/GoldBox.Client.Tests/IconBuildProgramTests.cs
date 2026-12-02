using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party icon build GAME.OVR 0x1E468 (with the head merge 0x1E315 and the recolour START 0x649C), the editor's
/// copy into slot 12 (0x1CF3D) and its preview (0x1CE5E → START 0x6C72, 0x31F68, 0x53B1, 0x6192) run against the
/// program: the fixture <c>program-v1.3/icon_build.json.gz</c> (private, from <c>tools/scripts/por_iconbuild_oracle.py</c>,
/// the player's CHEAD / CBODY / COMSPR served to the program's own loader) holds the pictures and the EGA band the
/// program made for random icon bytes. <see cref="CombatArt.Party"/> and <see cref="PartyMenuScreen.DrawIconPair"/>,
/// from the module built from the same files, must give the same pixels, and the program's see-through mask must be
/// the pixels the engine leaves out (<see cref="CombatPicture.Clear"/>).
/// </summary>
public class IconBuildProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "icon_build.json.gz") : null;

    private static string? Game => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/icon_build.json.gz";
            else if (Game is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    private static CombatArt Art() => new(PorModule.Open(PorModuleCache.Ensure(Game!,
        Path.Combine(Path.GetTempPath(), "goldbox-tests", "client-module-cache"))));

    private static EclCharacter Record(byte[] icon, bool identity)
    {
        var c = new EclCharacter();
        icon.CopyTo(c.Record, c.OffsetOf(CombatArt.IconHead));
        if (identity)   // colour bytes that map every pair to itself: the picture before the recolour
            new byte[] { 0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7 }.CopyTo(c.Record, c.OffsetOf(CombatArt.IconColours));
        return c;
    }

    private static void Compare(List<string> fails, string tag, JsonElement pose, CombatPicture? pic)
    {
        if (pic is null)
        {
            fails.Add($"{tag}: no engine picture");
            return;
        }
        var want = DrawProgramTests.Hex(pose.GetProperty("px").GetString()!);
        if (pose.GetProperty("w").GetInt32() != pic.Width || pose.GetProperty("h").GetInt32() != pic.Height)
        {
            fails.Add($"{tag}: size {pic.Width}x{pic.Height}, program {pose.GetProperty("w")}x{pose.GetProperty("h")}");
            return;
        }
        string d = DrawProgramTests.Diff(want, pic.Pixels, pic.Width);
        if (d != "")
            fails.Add($"{tag}: {d}");
        string mask = pose.GetProperty("mask").GetString()!;
        for (int i = 0; i < mask.Length; i++)
            if ((mask[i] == '1') != (pic.Clear?[i] ?? pic.Pixels[i] == 0))
            {
                fails.Add($"{tag}: pixel {i % pic.Width},{i / pic.Width} see-through {mask[i]} in the program, engine index {pic.Pixels[i]}");
                break;
            }
    }

    [OracleFact]
    public void The_icon_build_the_slot_12_copy_and_the_editor_preview_match_the_program()
    {
        using var doc = DrawProgramTests.Load(File_!);
        var art = Art();
        var fails = new List<string>();
        int n = 0, recoloured = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var icon = Convert.FromHexString(k.GetProperty("icon").GetString()!);
            bool flag = k.GetProperty("flag").GetInt32() != 0;
            string tag = $"icon {Convert.ToHexString(icon)} flag {flag}";
            var built = k.GetProperty("built").EnumerateArray().ToArray();
            for (int pose = 0; pose < 2; pose++)
                Compare(fails, $"{tag} build pose {pose}", built[pose], art.Party(Record(icon, identity: !flag), pose == 1));
            if (k.GetProperty("slot11_after").GetInt32() != 0)
                fails.Add($"{tag}: slot 11 left loaded");
            if (flag)
            {
                recoloured++;
                continue;   // the editor builds with 0 (0x1D222); a slot built with 1 is recoloured twice by the copy
            }
            var copied = k.GetProperty("copied").EnumerateArray().ToArray();
            for (int pose = 0; pose < 2; pose++)
                Compare(fails, $"{tag} slot 12 pose {pose}", copied[pose], art.Party(Record(icon, identity: false), pose == 1));
            int y = k.GetProperty("y").GetInt32();
            var f = DrawProgramTests.Background(320, 200, k.GetProperty("seed").GetInt32());
            PartyMenuScreen.DrawIconPair(f, art, Record(icon, identity: false), y);
            var band = new byte[96 * 24];
            for (int r = 0; r < 24; r++)
                for (int c = 0; c < 96; c++)
                    band[r * 96 + c] = f[32 + c, y + r];
            string d = DrawProgramTests.Diff(DrawProgramTests.Hex(k.GetProperty("band").GetString()!), band, 96);
            if (d != "")
                fails.Add($"{tag} preview: {d}");
        }
        Assert.True(recoloured > 50 && n - recoloured > 50, $"{recoloured} of {n} recoloured");
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(15)));
    }
}

using GoldBox.Client.Play;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework;

namespace GoldBox.Client.Tests;

/// <summary>Champions of Krynn's Amiga art in the Client (docs/re/cok-amiga-art.md): palettes of 32 colours on the shared
/// screen, the AMIGA FOLDER check and the library scan.</summary>
public sealed class CokAmigaArtClientTests
{
    private static byte[] Wide(int k) => [.. Enumerable.Range(0, 96).Select(i => (byte)(i * 2 + k))];

    [Fact]
    public void A_palette_of_32_colours_gets_a_run_of_32_from_the_top()
    {
        var p = new ScreenPalette();
        int narrow = p.Base([.. Wide(1).Take(48)]);
        int a = p.Base(Wide(1)), b = p.Base(Wide(2));
        Assert.Equal((16, 224, 192), (narrow, a, b));
        Assert.Equal(a, p.Base(Wide(1)));
        for (int i = 0; i < 32; i++)
            Assert.Equal(new Color(Wide(2)[3 * i], Wide(2)[3 * i + 1], Wide(2)[3 * i + 2]), p.Colours[b + i]);
        Assert.Equal(32, p.Base([.. Wide(3).Take(48)]));
    }

    [Fact]
    public void A_full_screen_palette_gives_up_the_run_unused_longest_but_never_a_pinned_one()
    {
        var p = new ScreenPalette();
        int fight = p.PinnedBase(Wide(0));
        var runs = Enumerable.Range(1, 5).Select(k => p.Base(Wide(k))).ToList();
        Assert.Equal(6, runs.Append(fight).Distinct().Count());
        Assert.All(runs, r => Assert.True(r >= ScreenPalette.WideFloor));
        p.Base(Wide(1)); // shown again: 2 is the oldest now
        Assert.Equal(runs[1], p.Base(Wide(9)));
        for (int k = 20; k < 60; k++)
            Assert.NotEqual(fight, p.Base(Wide(k)));
        Assert.Equal(fight, p.Base(Wide(0)));
        Assert.Equal(new Color(Wide(0)[0], Wide(0)[1], Wide(0)[2]), p.Colours[fight]);
    }

    private static GameModule Module() => GameModule.OpenContent(
        TestImportCache.Import("cok-amiga-art", CokData.Dir!, null, (game, outDir) => CokImporter.Import(game, outDir, CokAmigaData.Dir)).Dir);

    [CokAmigaFact(dos: true)]
    public void A_fight_takes_two_runs_and_keeps_the_grounds_black()
    {
        var palette = new ScreenPalette();
        var art = new ClientArt(Module(), null, palette, PorArtChoice.Best);
        var ground = art.Combat.Dungeon[0];
        Assert.All(ground.Pixels, v => Assert.True(v >= ScreenPalette.WideFloor)); // colour 0 too: the fight's 0 / 8 swap passes it by
        var icon = art.Combat.Monster(48, false, 2)!;
        var missile = art.Combat.Sprite(1)!;
        int Run(CombatPicture p) => p.Pixels.Where(v => v != 0).Min() / 32;
        Assert.Equal(Run(icon), Run(missile));
        Assert.NotEqual(Run(icon), Run(ground));
        Assert.Contains((byte)0, icon.Pixels);
        // Under Original DOS nothing leaves the EGA colours.
        art.Set(PorArtChoice.Dos);
        Assert.All(art.Combat.Dungeon[0].Pixels, v => Assert.True(v < 16));
        Assert.All(art.Combat.Monster(48, false, 2)!.Pixels, v => Assert.True(v < 16));
    }

    [CokAmigaFact(dos: true)]
    public void A_party_icon_is_the_amigas_with_its_black_drawn_and_the_members_colours()
    {
        var palette = new ScreenPalette();
        var art = new ClientArt(Module(), null, palette, PorArtChoice.Best);
        var c = new GoldBox.Core.Ecl.EclCharacter(null, GameProfiles.Cok.RecordSize, GoldBox.Core.Ecl.CreatureLayout.Cok);
        c[CombatArt.IconHead] = 1;
        c[CombatArt.IconBody] = 1;
        c[CombatArt.IconSize] = 1;
        c[CombatArt.IconColours] = 0x04; // pen 1 red, pen 9 black
        var icon = art.Combat.Party(c, false)!;
        int run = icon.Pixels.Min();
        Assert.True(run >= ScreenPalette.WideFloor);
        Assert.Contains(icon.Pixels.Zip(icon.Clear!), p => p.First == run && !p.Second); // the outline
        Assert.Contains((byte)(run + 4), icon.Pixels);
        Assert.DoesNotContain((byte)(run + 1), icon.Pixels);
        Assert.NotEqual(icon.Pixels, art.Combat.Party(c, true)!.Pixels);
        // No weapon (id 0) has no cell: DOS draws the whole member.
        c[CombatArt.IconBody] = 0;
        Assert.All(art.Combat.Party(c, false)!.Pixels, v => Assert.True(v < 16));
        art.Set(PorArtChoice.Dos);
        c[CombatArt.IconBody] = 1;
        Assert.All(art.Combat.Party(c, false)!.Pixels, v => Assert.True(v < 16));
    }

    [CokAmigaFact(dos: true)]
    public void The_camp_fire_moves_on_the_amiga_only()
    {
        var art = new ClientArt(Module(), null, new ScreenPalette(), PorArtChoice.Best);
        var fire = new ViewPicture(ViewPictureKind.Picture, 59, null, 0, 1);
        Assert.Equal(4, art.Pictures.Delays(fire).Count);
        art.Set(PorArtChoice.Dos);
        Assert.Empty(art.Pictures.Delays(fire));
    }

    [CokAmigaFact]
    public void The_amiga_folder_is_recognised_and_scanned_as_one_set()
    {
        var dir = CokAmigaData.Dir!;
        Assert.Null(SettingToggle.LooksLikeCokAmiga(dir));
        Assert.Null(SettingToggle.LooksLikeAmiga(dir));
        Assert.Equal(GameProfiles.Cok.Id, GameLibraryScan.AmigaGame(dir));
        var scan = GameLibraryScan.Scan(dir);
        Assert.Equal((GameProfiles.Cok.Id, true), (Assert.Single(scan.Found).Id, scan.Found[0].Amiga));
        Assert.Empty(scan.NotMatched);
    }
}

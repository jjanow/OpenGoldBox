using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework;

namespace GoldBox.Client.Tests;

/// <summary>Gateway's Amiga disks in the Client: the folder is told apart, the art draws and switches, the sounds go out as the program's words.</summary>
public class GtsfAmigaClientTests
{
    private static IGameContent Content() => GameModule.OpenContent(
        TestImportCache.Import("gtsf-amiga-module", GtsfData.Dir!, importer: (g, o) => GtsfImporter.Import(g, o, GtsfAmigaData.Dir)).Dir);

    [GtsfAmigaFact]
    public void The_disks_are_recognized_and_only_as_gateways()
    {
        var dir = GtsfAmigaData.Dir!;
        Assert.Null(SettingToggle.LooksLikeGtsfAmiga(dir));
        Assert.Null(SettingToggle.LooksLikeAmiga(dir));
        Assert.NotNull(SettingToggle.LooksLikeCotabAmiga(dir));
        Assert.NotNull(SettingToggle.LooksLikeSotsbAmiga(dir));
        Assert.NotNull(SettingToggle.LooksLikePodAmiga(dir));
        Assert.Equal(GameProfiles.Gtsf.Id, GameLibraryScan.AmigaGame(dir));
        var scan = GameLibraryScan.Scan(dir);
        Assert.Equal(new FoundGame(GameProfiles.Gtsf.Id, GameProfiles.Gtsf.Title, Path.GetFullPath(dir), Amiga: true), Assert.Single(scan.Found));
        Assert.Empty(scan.NotMatched);
    }

    [Fact]
    public void A_folder_without_them_says_what_is_missing()
    {
        var dir = Directory.CreateTempSubdirectory("gb-gtsf-amiga-").FullName;
        try
        {
            Assert.Equal("NO GATEWAY HERE", SettingToggle.LooksLikeGtsfAmiga(dir));
            Assert.Equal("NO GATEWAY TO THE SAVAGE FRONTIER HERE", SettingToggle.LooksLikeGtsfAmiga(Path.Combine(dir, "none")));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Every_sound_goes_to_the_amigas_dispatcher()
    {
        var words = new List<int>();
        var sound = new GtsfClientSound(null, "", amigaSeam: words.Add);
        var dos = new List<string>();
        sound.Sent = dos.Add;
        Assert.True(sound.StartTitle());
        sound.StopTitle();
        sound.Cue(SoundCue.Step);
        sound.Cue(SoundCue.GateOn);
        sound.Script(music: false, 11);
        sound.Script(music: true, 1);
        Assert.Equal([13, 255, CotabAmigaSound.Word(SoundCue.Step)!.Value, 11, 13], words);
        Assert.Empty(dos);
    }

    /// <summary>The title page in the Amiga's own 32 colours; then every kind of art under every setting, back and forth: the runs
    /// never run out, and the picture run is always there for a DOS picture among the Amiga's.</summary>
    [GtsfAmigaFact]
    public void The_art_switches_back_and_forth_without_running_out_of_colours()
    {
        var content = Content();
        var palette = new ScreenPalette();
        var art = new ClientArt(content, PorViewArt.Load(content), palette, PorArtChoice.Dos);
        for (int round = 0; round < 6; round++)
        {
            art.Set(round % 2 == 0 ? PorArtChoice.Amiga : PorArtChoice.Dos);
            for (int id = 0; id < 128; id++)
            {
                art.Combat.Monster(id, false);
                art.Combat.Sprite(id);
            }
            foreach (var b in art.GtsfTitleBlocks())
                Assert.InRange(b!.OwnRgb is { } own ? palette.PictureRun(own) : palette.Base(b.PaletteRgb), 0, 255 - 15);
        }
        art.Set(PorArtChoice.Amiga);
        var title = new GtsfTitleScreen(art.GtsfTitleBlocks(), palette.PictureRun, palette.Base, () => { }, () => false, () => { });
        var f = new IndexedFrame(320, 200);
        title.Draw(f, new ActionInput(InputBindings.Defaults()));
        var page = art.GtsfTitleBlocks()[0]!;
        int pen = page.Frames[0].Items[0][2 * page.Frames[0].Width + 2];
        Assert.Equal(new Color(page.PaletteRgb[3 * pen], page.PaletteRgb[3 * pen + 1], page.PaletteRgb[3 * pen + 2]), palette.Colours[f[2, 2]]);
    }

    [GtsfAmigaFact]
    public void The_fights_ground_is_grey_inside_brown_outside_and_blue_under_water()
    {
        var content = Content();
        var palette = new ScreenPalette();
        var art = new ClientArt(content, PorViewArt.Load(content), palette, PorArtChoice.Amiga).Combat;
        int pen0 = art.AmigaPen0!.Value;
        Color grey = new(0x33, 0x33, 0x33), brown = new(0xCC, 0x77, 0x33);
        HashSet<Color> Shown(CombatPicture? p) => [.. p!.Pixels.Select(v => palette.Colours[v])];
        int bare = Enumerable.Range(0, art.Rare.Count).First(i => art.Rare[i].Pixels.Contains((byte)pen0));
        Assert.Contains(grey, Shown(art.Ground(CombatArt.RareFirstTile + bare, dungeon: true)));
        Assert.Contains(brown, Shown(art.Ground(CombatArt.RareFirstTile + bare, dungeon: false)));
        Assert.DoesNotContain(grey, Shown(art.Ground(CombatArt.RareFirstTile + bare, dungeon: false)));
        Assert.Contains(brown, Shown(art.Ground(22, dungeon: false)));
        var f = new IndexedFrame(320, 200);
        (f[20, 20], f[21, 20], f[319, 20]) = ((byte)pen0, (byte)(pen0 + GtsfAmigaArtImport.WildGroundColour), (byte)pen0);
        CombatScreen.BlueGround(f, pen0);
        Assert.Equal((1, 1, pen0), (f[20, 20], f[21, 20], f[319, 20]));
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's end game <c>tpov_00ac:111c</c>, its encounter draw <c>tpov_004c:0580</c>, the camp's DS:72A5 keep and
/// reload and the redraw's modes 2 / 6 (docs/re/cotab-ecl.md §5b).
/// </summary>
public class CotabPicturesMoreTests
{
    private static EclMemory Memory() => new(profile: EclProfiles.Cotab13) { Party = new EclParty() };

    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    /// <summary>
    /// Curse's CLEARBOX <c>tpov_003c:2d38</c> draws the 3D layout (root:1466): no big picture stays (script 80's town
    /// entry CLEARBOX / PICTURE 80, and ECL2 block 4's dream PICTURE 120 … CLEARBOX), and the loaded PIC set's first
    /// frame goes at (3, 3); a set freed by the big-picture load draws nothing (DOSBox-X s116: the town screen).
    /// </summary>
    [Fact]
    public void Clearbox_draws_the_3d_layout_and_the_loaded_pic()
    {
        var m = Memory();
        CotabPictures.Load(m, CotabPictures.Overland);
        CotabPictures.Draw(m);
        Assert.NotNull(m.BigPictureShown);
        Assert.Null(CotabPictures.ClearBox(m)); // the overland's load freed the PIC set
        Assert.Null(m.BigPictureShown);
        CotabPictures.PicLoaded(m, 12);
        Assert.Equal((CotabPictures.PicFile, (byte)12), CotabPictures.ClearBox(m));
        CotabPictures.PicLoaded(m, 3, CotabPictures.SpriteFile); // a sprite set: its first frame, as any set's
        Assert.Equal((CotabPictures.SpriteFile, (byte)3), CotabPictures.ClearBox(m));
        CotabPictures.Freed(m);
        Assert.Null(CotabPictures.ClearBox(m));
    }

    [Fact]
    public void End_game_steps_follow_the_program()
    {
        // The program's steps: the spirit's page wait (standard since s207, not the program's) taken out.
        var all = CotabEndGame.Steps(gameSpeed: 4);
        Assert.Single(all, s => ReferenceEquals(s, CotabEndGame.PageWait));
        var steps = all.Where(s => !ReferenceEquals(s, CotabEndGame.PageWait)).ToList();
        Assert.Equal(34, steps.Count); // 24 texts (6 pages), 4 key lines, 3 animations, the close-up, the big picture, the bursts
        var texts = steps.OfType<CotabEndText>().ToList();
        Assert.Equal(24, texts.Count);
        Assert.Equal(6, texts.Count(t => t.ClearFirst));
        Assert.Equal((ushort)0x0C87, texts[0].Offset);
        Assert.Equal((ushort)0x10F4, texts[^1].Offset);
        Assert.Equal([0x4A, 0x4B, 0x4D], steps.OfType<CotabEndAnimation>().Select(a => (int)a.Pic));
        Assert.Equal([1, 1, 12], steps.OfType<CotabEndAnimation>().Select(a => a.Loops)); // byte((10 − 4) × 2)
        Assert.True(steps.OfType<CotabEndAnimation>().Last().AreaFlag);
        Assert.Equal([false, true, true, true], steps.OfType<CotabEndKey>().Select(k => k.ClearRow));
        Assert.IsType<CotabEndBursts>(steps[^1]);
        int big = steps.FindIndex(s => s is CotabEndBigPicture);
        Assert.Equal(CotabEndGame.FinalBigPicture, ((CotabEndBigPicture)steps[big]).Id);
        Assert.IsType<CotabEndKey>(steps[big - 1]); // the fourth page's key line, then BIGPIC 122
        Assert.Equal(0, CotabEndGame.SpiritLoops(10));
        Assert.Equal(254, CotabEndGame.SpiritLoops(11)); // byte(−2)
    }

    [Fact]
    public void End_game_leaves_big_picture_122_and_no_pic_set_and_the_old_mode()
    {
        var m = Memory();
        m.GameMode = 4;
        CotabPictures.PicLoaded(m, 9);
        CotabEndGame.Run(m);
        Assert.Equal(4, m.GameMode); // DS:4FD3 := DS:4FD4
        Assert.Equal(0xFF, m.LoadedPicture);
        Assert.Equal(CotabEndGame.FinalBigPicture, m.BigPicture);
        Assert.Equal(new BigPictureDraw(CotabEndGame.FinalBigPicture, m.Disk), m.BigPictureShown);
    }

    [Fact]
    public void End_game_finish_sets_the_cells_and_heals_the_party()
    {
        // tpov_003c:30fe after 111c
        var m = Memory();
        var c = new EclCharacter(new byte[0x1A6], 0x1A6);
        c.Record[0x78] = 40;
        c.Record[0x1A4] = 3;
        c.Record[0x195] = 5;
        m.Party!.Members.Add(c);
        CotabEndGame.Finish(m);
        Assert.Equal(255, m.Read(CotabStartMenu.EndGameCell));
        Assert.Equal(255, m.Read(CotabStartMenu.HallCell) & 0xFF);
        Assert.Equal((40, 0, 1), (c.Record[0x1A4], c.Record[0x195], c.Record[0x196]));
    }

    [CotabFact]
    public void End_game_texts_are_the_units_strings()
    {
        var ovr = File.ReadAllBytes(Path.Combine(CotabData.Dir!, "GAME.OVR"));
        foreach (var t in CotabEndGame.Steps(1).OfType<CotabEndText>())
        {
            var text = CotabEndGame.Text(ovr, t.Offset);
            Assert.False(string.IsNullOrEmpty(text));
            Assert.All(text!, ch => Assert.InRange(ch, ' ', '~'));
        }
    }

    [Fact]
    public void Pic_load_skips_the_loaded_set_and_0xff()
    {
        var m = Memory();
        CotabPictures.PicLoaded(m, 0xFF);
        Assert.Equal(0xFF, m.LoadedPicture);
        Assert.Equal("", m.LoadedPictureName);
        CotabPictures.PicLoaded(m, 5, CotabPictures.SpriteFile);
        Assert.Equal((5, "SPRIT"), (m.LoadedPicture, m.LoadedPictureName));
        CotabPictures.PicLoaded(m, 5);
        Assert.Equal((5, "PIC"), (m.LoadedPicture, m.LoadedPictureName));
        CotabPictures.Load(m, 0x79);
        Assert.Equal((0xFF, ""), (m.LoadedPicture, m.LoadedPictureName));
    }

    [Fact]
    public void Camp_keeps_a_pic_and_loads_it_back_but_not_a_sprite()
    {
        // tpov_009d:242b: DS:729B := DS:7292, DS:72A5 := DS:72A4, mode 2's PIC 29; at the end only a "PIC…" name reloads
        var m = Memory();
        CotabPictures.PicLoaded(m, 9);
        var kept = CotabPictures.CampEnter(m);
        Assert.Equal(CotabPictures.CampPicture, m.LoadedPicture);
        CotabPictures.CampLeave(m, kept);
        Assert.Equal(9, m.LoadedPicture);

        var s = Memory();
        CotabPictures.PicLoaded(s, 12, CotabPictures.SpriteFile);
        kept = CotabPictures.CampEnter(s);
        CotabPictures.CampLeave(s, kept);
        Assert.Equal(CotabPictures.CampPicture, s.LoadedPicture); // the sprite set is not loaded back

        var none = Memory(); // nothing loaded (0xFF, ""): PIC 29 stays
        kept = CotabPictures.CampEnter(none);
        CotabPictures.CampLeave(none, kept);
        Assert.Equal(CotabPictures.CampPicture, none.LoadedPicture);

        var big = Memory(); // PIC 80 kept and loaded back: the overland redraws leave the screen alone again
        CotabPictures.PicLoaded(big, CotabPictures.KeepsScreen);
        kept = CotabPictures.CampEnter(big);
        CotabPictures.CampLeave(big, kept);
        Assert.Equal(CotabPictures.KeepsScreen, big.LoadedPicture);
    }

    [Fact]
    public void Redraw_mode_6_loads_pic_1_and_mode_2_pic_29()
    {
        var m = Memory();
        m.GameMode = 6;
        CotabPictures.InterfaceRedraw(m, outdoors: true, leftArea: false);
        Assert.Equal(CotabPictures.LootPicture, m.LoadedPicture);
        m.GameMode = 2;
        CotabPictures.InterfaceRedraw(m, outdoors: true, leftArea: false);
        Assert.Equal(CotabPictures.CampPicture, m.LoadedPicture);
    }

    private static (EclMemory, ScriptedEncounterUi, EncounterHost) Host(bool outdoors)
    {
        var m = Memory();
        var ui = new ScriptedEncounterUi();
        var host = new EncounterHost(m, new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NoData());
        m.Write(m.Profile.Cells.ViewFlag, (ushort)(outdoors ? 0 : 1));
        m.GameMode = (byte)(outdoors ? 3 : 4); // DS:4FD3 as the area loop leaves it
        m.Write(0x7EE1, 255); // no head
        return (m, ui, host);
    }

    [Fact]
    public void Encounter_outdoors_loads_and_draws_no_sprite_over_the_big_picture()
    {
        var (m, ui, host) = Host(outdoors: true);
        Assert.Equal(3, m.GameMode);
        CotabPictures.Load(m, CotabPictures.Overland);
        CotabPictures.Draw(m);
        host.SetupMonster(7, 3, 20);
        Assert.False(m.EncounterSpriteUp);
        Assert.Equal(0xFF, m.LoadedPicture);
        Assert.Empty(ui.Calls);
        Assert.Equal(new BigPictureDraw(CotabPictures.Overland, m.Disk), m.BigPictureShown);
        host.SetupMonster(7, 0, 20); // distance 0 outdoors: no close-up either (DS:4FD3 ≠ 4)
        Assert.False(m.CloseUpUp);
        Assert.Empty(ui.Calls);
    }

    [Fact]
    public void Encounter_in_3d_loads_the_sprite_set_then_the_close_up()
    {
        var (m, ui, host) = Host(outdoors: false);
        Assert.Equal(4, m.GameMode);
        host.SetupMonster(7, 3, 20);
        Assert.True(m.EncounterSpriteUp);
        Assert.Equal((7, "SPRIT"), (m.LoadedPicture, m.LoadedPictureName));
        Assert.Single(ui.Calls);
        Assert.StartsWith("ShowEncounter 7 20 ", ui.Calls[0]); // the sprite (tpov_0110:074d at $6DC1 + 1)
        host.SetupMonster(7, 0, 20);
        Assert.True(m.CloseUpUp);
        Assert.Equal((20, "PIC"), (m.LoadedPicture, m.LoadedPictureName));
        Assert.Equal("ShowEncounter 7 20 0", ui.Calls[^1]);
    }
}

using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's picture routines (survey-sotsb.md §11b): PICTURE <c>tpov_0050:08a8</c>, the view redraw
/// <c>tpov_0174:0034</c>, the interface redraw <c>tpov_0151:3031</c> and CLEARBOX <c>tpov_0050:318c</c>.</summary>
public class SotsbPicturesTests
{
    private static EclMemory Memory() => new(profile: EclProfiles.Sotsb13) { Party = new EclParty() };

    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    private static (EncounterHost Host, ScriptedEncounterUi Ui) Host(EclMemory m)
    {
        var ui = new ScriptedEncounterUi();
        m.Write(0x7EE1, 255); // no head
        return (new EncounterHost(m, new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NoData()), ui);
    }

    [Theory]
    [InlineData(0x6F, false)] // a PIC (Curse would also take 0x70–0x77 as PICs)
    [InlineData(0x70, true)]
    [InlineData(0x77, true)]
    public void Picture_sends_ids_from_0x70_to_the_big_picture_routines(byte v, bool big)
    {
        var m = Memory();
        var (host, _) = Host(m);
        host.Picture(v);
        Assert.Equal(big, m.BigPictureShown is { } b && b.Id == v);
        Assert.Equal(big ? 0xFF : v, m.LoadedPicture);
        Assert.Equal(big, m.BigPictureCovers);
        Assert.True(m.PictureShown);
        Assert.True(m.PictureArmed);
    }

    /// <summary>The interface redraw's end (SotSB <c>tpov_0151:3031</c>, CoK <c>tpov_00e6:2c17</c>).</summary>
    [Theory]
    [InlineData(3, 0, 0, true)]
    [InlineData(4, 0, 0, true)]
    [InlineData(3, 1, 0, false)]
    [InlineData(4, 1, 0, false)]
    [InlineData(3, 0, SotsbPictures.KeepsScreen, false)]
    [InlineData(4, 0, SotsbPictures.KeepsScreen, true)]
    public void The_view_is_redrawn_only_without_4C38(int mode, ushort guard, byte picture, bool redraws)
    {
        foreach (var profile in new[] { EclProfiles.Sotsb13, EclProfiles.Cok12 })
        {
            var m = new EclMemory(profile: profile) { Party = new EclParty(), LoadedPicture = picture };
            m.Write(SotsbPictures.GuardCell, guard);
            Assert.Equal(redraws, SotsbPictures.RedrawsView(m, mode));
        }
        var curse = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty(), LoadedPicture = picture };
        curse.Write(SotsbPictures.GuardCell, guard);
        Assert.True(SotsbPictures.RedrawsView(curse, mode));
    }

    [Fact]
    public void Big_picture_121_leaves_the_party_list_flag_alone()
    {
        var m = Memory();
        var (host, ui) = Host(m);
        host.Picture(SotsbPictures.Overland);
        Assert.Equal((byte?)SotsbPictures.Overland, m.BigPictureShown?.Id);
        Assert.False(m.BigPictureCovers); // tpov_00dd:0000 is empty
        Assert.False(m.BigPictureRedraw);
        Assert.Equal(["RestoreView"], ui.Calls);
    }

    [Fact]
    public void Picture_255_draws_the_big_picture_again_only_with_4C38_clear()
    {
        var m = Memory();
        var (host, _) = Host(m);
        m.Write(m.Profile.Cells.ViewFlag, 0);
        host.Picture(0x7B);
        host.Picture(5); // a PIC over it
        m.BigPictureShown = null;
        host.Picture(255);
        Assert.Equal((byte?)0x7B, m.BigPictureShown?.Id); // outdoors: tpov_0178:0910 again
        Assert.False(m.PictureShown);
        host.Picture(5);
        m.BigPictureShown = null;
        m.Write(SotsbPictures.GuardCell, 1); // $4C38 set: the 3D branch
        host.Picture(255);
        Assert.Null(m.BigPictureShown);
        Assert.False(m.BigPictureRedraw);
    }

    [Fact]
    public void Pic_9_keeps_the_screen_in_the_view_redraw()
    {
        var m = Memory();
        m.BigPicture = 0x75;
        m.LoadedPicture = SotsbPictures.KeepsScreen;
        m.BigPictureRedraw = true;
        Assert.False(SotsbPictures.ViewRedraw(m, leftArea: false, null)); // DS:8DB6 := 0 first
        Assert.Null(m.BigPictureShown);
        m.LoadedPicture = 0x50; // Curse's keep-screen PIC is an ordinary one here
        m.BigPictureRedraw = true;
        Assert.True(SotsbPictures.ViewRedraw(m, leftArea: false, null));
        Assert.Equal((byte?)0x75, m.BigPictureShown?.Id);
    }

    [Fact]
    public void The_interface_redraw_loads_sotsbs_camp_and_loot_pictures()
    {
        var m = Memory();
        m.GameMode = 2;
        SotsbPictures.InterfaceRedraw(m, false);
        Assert.Equal(SotsbPictures.CampPicture, m.LoadedPicture);
        m.GameMode = 6;
        SotsbPictures.InterfaceRedraw(m, false);
        Assert.Equal(SotsbPictures.LootPicture, m.LoadedPicture);
        // mode 4 outdoors: the layout, then the view redraw with DS:8DB6 = 1 draws the big picture again
        m.GameMode = 4;
        m.BigPicture = 0x72;
        m.EntryLayoutDue = true;
        SotsbPictures.InterfaceRedraw(m, false);
        Assert.Equal((byte?)0x72, m.BigPictureShown?.Id);
        Assert.False(m.EntryLayoutDue);
        m.Write(SotsbPictures.GuardCell, 1); // no view redraw: the layout alone
        SotsbPictures.InterfaceRedraw(m, false);
        Assert.Null(m.BigPictureShown);
    }

    [Fact]
    public void Clearbox_clears_the_cover_flag_and_skips_the_frame_in_the_demo()
    {
        var m = Memory();
        CotabPictures.PicLoaded(m, 7);
        m.BigPictureCovers = true;
        m.BigPictureShown = new BigPictureDraw(0x72, 1);
        Assert.Equal((CotabPictures.PicFile, (byte)7), SotsbPictures.ClearBox(m, demo: false));
        Assert.False(m.BigPictureCovers);
        Assert.Null(m.BigPictureShown);
        Assert.Null(SotsbPictures.ClearBox(m, demo: true));
    }

    [Fact]
    public void The_party_list_skips_in_mode_3_with_4C38_clear_and_under_a_big_picture()
    {
        var m = Memory();
        m.GameMode = 3;
        Assert.False(SotsbPictures.PartyListDrawn(m));
        m.Write(SotsbPictures.GuardCell, 1);
        Assert.True(SotsbPictures.PartyListDrawn(m));
        m.BigPictureCovers = true;
        Assert.False(SotsbPictures.PartyListDrawn(m));
    }

    [Fact]
    public void Combat_clears_the_cover_flag()
    {
        var m = Memory();
        var (host, _) = Host(m);
        m.BigPictureCovers = true;
        host.Combat();
        Assert.False(m.BigPictureCovers);
    }
}

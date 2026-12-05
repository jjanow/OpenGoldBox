using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>Curse's picture stores and big-picture routines (docs/re/cotab-ecl.md §5b).</summary>
public class CotabPicturesTests
{
    private static EclMemory Memory() => new(profile: EclProfiles.Cotab13) { Party = new EclParty() };

    [Fact]
    public void Start_values_are_none()
    {
        var m = Memory();
        Assert.Equal(0xFF, m.LoadedPicture);
        Assert.Equal(0xFF, m.BigPicture);
        Assert.Null(m.BigPictureShown);
    }

    [Fact]
    public void Load_frees_the_pic_set_and_reads_only_a_new_id()
    {
        var m = Memory();
        m.LoadedPicture = 29;
        CotabPictures.Load(m, 0x79);
        Assert.Equal(0xFF, m.LoadedPicture); // tpov_0110:0556
        Assert.Equal(0x79, m.BigPicture);
        Assert.Null(m.BigPictureShown); // loading draws nothing
        CotabPictures.FreeForFight(m); // tpov_005d:1c6e
        Assert.Equal(0xFF, m.BigPicture);
    }

    [Fact]
    public void Outdoor_redraw_draws_the_big_picture_unless_pic_80_is_loaded()
    {
        var m = Memory();
        m.GameMode = 3;
        CotabPictures.Load(m, 0x79);
        CotabPictures.InterfaceRedraw(m, outdoors: true, leftArea: false);
        Assert.Equal(new BigPictureDraw(0x79, m.Disk), m.BigPictureShown);
        Assert.False(m.BigPictureRedraw); // tpov_010d:00ba clears DS:759A

        var keep = Memory();
        keep.GameMode = 3;
        CotabPictures.Load(keep, 0x79);
        keep.LoadedPicture = CotabPictures.KeepsScreen;
        CotabPictures.InterfaceRedraw(keep, outdoors: true, leftArea: false);
        Assert.Null(keep.BigPictureShown);
        Assert.False(CotabPictures.MarkerBlinks(keep));

        // the party left the area (DS:4FE0): nothing drawn
        var left = Memory();
        left.GameMode = 3;
        CotabPictures.Load(left, 0x79);
        CotabPictures.InterfaceRedraw(left, outdoors: true, leftArea: true);
        Assert.Null(left.BigPictureShown);
    }

    [Fact]
    public void Other_modes_put_the_big_picture_away_and_the_3d_view_is_drawn_over_it()
    {
        var m = Memory();
        m.BigPictureShown = new BigPictureDraw(0x79, 1);
        m.GameMode = 4;
        m.EntryLayoutDue = true;
        CotabPictures.InterfaceRedraw(m, outdoors: false, leftArea: false);
        Assert.Null(m.BigPictureShown);
        Assert.False(m.EntryLayoutDue);   // tpov_00ed:2afa, DS:8B88 := 0 in mode 4
        Assert.False(m.BigPictureRedraw); // its view redraw cleared DS:759A
        // The 3D view redraw tpov_0116:0820 draws the 88 x 88 view alone: the picture stays around it (DOSBox-X s117,
        // a test save whose vector 0 is PICTURE 120 in script 1, then a step and a turn).
        m.BigPictureShown = new BigPictureDraw(0x78, 2);
        m.BigPictureRedraw = true;
        bool drawn = false;
        Assert.True(CotabPictures.ViewRedraw(m, outdoors: false, leftArea: false, () => drawn = true));
        Assert.True(drawn);
        Assert.Equal(new BigPictureDraw(0x78, 2, ViewOver: true), m.BigPictureShown);
        Assert.False(m.BigPictureRedraw);
        // CLEARBOX draws the whole 3D layout: nothing of the picture stays; DS:8B88 := 0.
        m.EntryLayoutDue = true;
        CotabPictures.ClearBox(m);
        Assert.Null(m.BigPictureShown);
        Assert.False(m.EntryLayoutDue);
    }

    [Fact]
    public void Marker_blinks_on_50_off_30_after_30()
    {
        // tpov_0104:03d8: drawn and erased at once, then drawn at 30, erased at 80, drawn at 110 …
        Assert.False(CotabPictures.MarkerOn(0));
        Assert.False(CotabPictures.MarkerOn(29));
        Assert.True(CotabPictures.MarkerOn(30));
        Assert.True(CotabPictures.MarkerOn(79));
        Assert.False(CotabPictures.MarkerOn(80));
        Assert.False(CotabPictures.MarkerOn(109));
        Assert.True(CotabPictures.MarkerOn(110));
        Assert.False(CotabPictures.MarkerOn(160));
    }

    [Fact]
    public void Marker_place_reads_the_index_cell()
    {
        var m = Memory();
        m.Write(CotabPictures.MarkerIndexCell, 2);
        Assert.Equal((21, 11), CotabPictures.MarkerCell(m, [4, 12, 21], [15, 8, 11]));
        m.Write(CotabPictures.MarkerIndexCell, 3);
        Assert.Null(CotabPictures.MarkerCell(m, [4, 12, 21], [15, 8, 11]));
        m.GameMode = 3;
        m.BigPicture = CotabPictures.Overland;
        Assert.True(CotabPictures.MarkerBlinks(m));
    }

    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    [Fact]
    public void Picture_from_0x78_loads_and_draws_the_big_picture_and_255_draws_it_again_outdoors()
    {
        // tpov_003c:0873
        var m = Memory();
        var ui = new ScriptedEncounterUi();
        var host = new EncounterHost(m, new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NoData());
        m.Write(m.Profile.Cells.ViewFlag, 0); // outdoors
        m.Write(0x7EE1, 255); // no head
        m.GameMode = 3;
        host.Picture(0x7B);
        Assert.Equal(new BigPictureDraw(0x7B, m.Disk), m.BigPictureShown);
        Assert.Equal(0xFF, m.LoadedPicture);
        Assert.True(m.PictureShown);
        host.Picture(9); // a PIC over it at (3, 3); DS:72A4 := 9
        Assert.Equal(9, m.LoadedPicture);
        Assert.Equal(new BigPictureDraw(0x7B, m.Disk), m.BigPictureShown);
        m.BigPictureShown = null;
        host.Picture(255); // DS:759A := 1, tpov_010d:00ba draws the big picture again
        Assert.Equal(new BigPictureDraw(0x7B, m.Disk), m.BigPictureShown);
        Assert.False(m.PictureShown);
        Assert.True(m.PictureArmed);
        Assert.Equal(["RestoreView", "ShowPicture 9 -", "RestoreView"], ui.Calls);
    }

    [CotabFact]
    public void The_marker_tables_are_found_in_the_program()
    {
        var doc = Data.Cotab.CotabProgram.Open(new CotabGameDirectory(CotabData.Dir!))!.OverlandPicture();
        Assert.NotNull(doc);
        Assert.Equal(0x0A4A, doc!.Source!.Columns); // tpov_0109:0005
        Assert.Equal(0x0A6A, doc.Source.Rows);
        Assert.Equal(32, doc.Columns.Length);
        Assert.Equal((4, 15), (doc.Columns[0], doc.Rows[0])); // DOSBox-X s112: the marker at cell (4, 15) for index 0
    }
}

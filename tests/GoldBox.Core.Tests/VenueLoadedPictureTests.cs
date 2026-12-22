using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>Which picture a shop, temple or vault finds loaded: PoD's slot 0 (tpov_00ec:2ed1 modes 1 and 10) and Curse's
/// PIC 80 (tpov_00ed:2a29 mode 1).</summary>
public class VenueLoadedPictureTests
{
    [Fact]
    public void Pools_picture_stays_loaded_when_it_leaves_the_screen() // PoD tpov_0040:07db, :11fd's end
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        var f = m.PodView;
        Assert.Null(f.LoadedPicture);
        PodViewRedraw.Picture(m, false, f, 148);
        Assert.Equal(148, f.LoadedPicture);
        f.PictureDropped(); // the vault's COMBAT ended
        Assert.False(f.PictureShown);
        Assert.Equal(148, f.LoadedPicture);
        PodViewRedraw.Picture(m, false, f, 0xFF);
        Assert.Equal(148, f.LoadedPicture);
    }

    [Fact]
    public void Pools_picture_is_freed_by_an_outdoor_picture_and_a_new_script() // PoD tpov_0111:096e's callers
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        var f = m.PodView;
        PodViewRedraw.Picture(m, false, f, 148);
        PodViewRedraw.Picture(m, false, f, 0xF1);
        Assert.Null(f.LoadedPicture);
        PodViewRedraw.Picture(m, false, f, 145);
        f.ScriptInitialised();
        Assert.Null(f.LoadedPicture);
    }

    [Fact]
    public void Curses_town_picture_80_is_drawn_in_the_venue() // Curse tpov_00ed:2a29
    {
        var m = new EclMemory(profile: EclProfiles.Cotab13);
        CotabPictures.PicLoaded(m, 80);
        Assert.True(EncounterHost.VenueDrawsPicture(m));
        CotabPictures.PicLoaded(m, 35); // any other: the last head + body
        Assert.False(EncounterHost.VenueDrawsPicture(m));
        Assert.False(EncounterHost.VenueDrawsPicture(new EclMemory(profile: EclProfiles.Por13)));
    }
}

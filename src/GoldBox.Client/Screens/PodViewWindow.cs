using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Screens;

/// <summary>
/// The view window of a VGA module (Pools of Darkness): the 3D view, the area map, the camp, treasure and script pictures,
/// the outdoor pictures and the overland map with the party's marker (<see cref="PodClientView"/>).
/// </summary>
public sealed class PodViewWindow(PodGame game, ClientPlayer player, PodClientView? view, TextFont font) : ViewWindow
{
    private const int CampPicture = GoldBox.Core.Game.PodCampMenu.CampPicture;

    private EclMemory M => game.Memory;

    public override TextFont Font => font;

    /// <summary>The overland proper: game mode 3 with global byte 0x23 ($0024) = 1.</summary>
    private bool OnOverland => M.GameMode == 3 && M.PodGlobals[PodExplore.OverlandCommandsByte] == 1;

    /// <summary>
    /// The outdoor picture on the screen: the script's while it is up, else on the overland the map DS:7D08[$003A]
    /// (<see cref="PodViewRedraw.OutdoorPictures"/>; a $003A past the table is the program data after it: machine artifact, s193; none).
    /// </summary>
    private int? Outdoor
    {
        get
        {
            if (player.OutdoorPicture is { } v)
                return v;
            if (!OnOverland)
                return null;
            int k = M.PodGlobals[PodViewRedraw.OutdoorPictureByte];
            return k < PodViewRedraw.OutdoorPictures.Length ? PodViewRedraw.OutdoorPictures[k] : null;
        }
    }

    /// <summary>The picture in the view window: a flow's, else the camp's while camping, else in the shop and temple (mode 1)
    /// and the vault (mode 10) the picture still loaded (PoD <c>tpov_00ec:2ed1</c>: a second visit from the same script's
    /// menu, whose picture COMBAT's end took off the screen).</summary>
    private int? Picture => player.ModulePicture ?? M.GameMode switch
    {
        2 => CampPicture,
        1 or 10 => M.PodView.LoadedPicture,
        _ => null,
    };

    public override bool NoAdventure => M.GameMode == 0;
    public override bool Wide => Picture is null && Outdoor is not null;
    public override bool ViewBox => true;

    public override bool StatusShown =>
        !NoAdventure && (player.ModulePicture is null || player.ModulePictureByScript) && player.OutdoorPicture is null;

    public override void Update(PlayerRequest? pending)
    {
        if (!M.PodView.PictureShown)
            player.ScriptPicturesGone(); // DS:C584 cleared (the script init, EXIT, COMBAT, the area loop)
    }

    public override void Draw(IndexedFrame f, PlayerRequest? pending)
    {
        if (view is null)
            return;
        if (Picture is { } picture)
            view.DrawPicture(f, picture, game);
        else if (Outdoor is { } outdoor)
        {
            view.DrawOutdoor(f, outdoor, game, OnOverland);
            if (M.PodView.OutdoorPictureUp || OnOverland)
                return;
            PartyList(f);
        }
        else if (game.Loop.InView3D)
        {
            view.PictureDown();
            view.Draw(f, game);
        }
        // else modes 1, 6 and 10 with no picture: the window stays empty
    }
}

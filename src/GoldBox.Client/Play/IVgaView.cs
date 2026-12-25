using GoldBox.Core.Explore;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>What the view window of a VGA game draws (<see cref="Screens.PodViewWindow"/>): Pools of Darkness' <see cref="PodClientView"/> or
/// The Dark Queen's <see cref="DqkClientView"/>.</summary>
public interface IVgaView
{
    /// <summary>The screen's colours.</summary>
    VgaPalette Colours { get; }

    /// <summary>A picture in the window in place of the 3D view.</summary>
    void DrawPicture(IndexedFrame f, int block, PodGame? game = null);

    /// <summary>The data hold that picture: a script asks for some that were never shipped (Pools' spectre in the temple of Tyr,
    /// PIC 107), and the 3D view stays.</summary>
    bool HasPicture(int block) => true;

    /// <summary>A picture over the whole window, with the party's marker when it is the overland's map.</summary>
    void DrawOutdoor(IndexedFrame f, int v, PodGame game, bool marker);

    /// <summary>The 3D view, or the area map.</summary>
    void Draw(IndexedFrame f, PodGame game);

    /// <summary>An encounter's sprite over the 3D view, its <paramref name="frame"/> counted from 1.</summary>
    void DrawSprite(IndexedFrame f, int sprite, int frame) { }

    /// <summary>The picture taken down: the next <see cref="Draw"/> puts the view's colours back.</summary>
    void PictureDown();

    /// <summary>A fight's or the icon editor's colours over whatever is shown.</summary>
    void LoadIconColours(PodColours c);

    /// <summary>The overland's map picture (null: a 3D area).</summary>
    int? OverlandPicture(PodGame game);
}

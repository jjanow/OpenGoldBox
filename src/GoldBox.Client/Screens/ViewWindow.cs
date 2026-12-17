using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// What a module shows in the main screen's view window: the 3D view, the area map, the overland, the pictures. The frame,
/// the party list, the status panel, the text window and the menus around it are the shell's (<see cref="ExploreScreen"/>),
/// the same for every module; the window's pictures are content, drawn by the art the module holds
/// (<see cref="PorViewWindow"/>: the 16-colour games' art and their Amiga versions; <see cref="PodViewWindow"/>: VGA).
/// </summary>
public abstract class ViewWindow
{
    /// <summary>The view's top left pixel in the window, and its size.</summary>
    public const int X = 24, Y = 24, Size = 88;

    /// <summary>The module's text font.</summary>
    public abstract TextFont Font { get; }

    /// <summary>The party list at column <c>17</c> and the status line, for a wide picture that keeps them (set by the screen).</summary>
    public Action<IndexedFrame> PartyList { get; set; } = _ => { };
    public Action<IndexedFrame> StatusLine { get; set; } = _ => { };

    /// <summary>No adventure runs yet (the module's start menu): the party list alone, as in the training hall.</summary>
    public virtual bool NoAdventure => false;

    /// <summary>One picture fills the whole upper window: no party list, no status panel.</summary>
    public abstract bool Wide { get; }

    /// <summary>The view has its box (an overland map fills the window without one).</summary>
    public abstract bool ViewBox { get; }

    /// <summary>The status panel is shown.</summary>
    public abstract bool StatusShown { get; }

    /// <summary>Steps the pictures' animation; called on every update outside a fight.</summary>
    public virtual void Update(PlayerRequest? pending) { }

    /// <summary>A menu that animates the picture opened.</summary>
    public virtual void MenuOpened() { }

    /// <summary>The window's content inside the shell's frame (<see cref="Wide"/>: the whole upper window).</summary>
    public abstract void Draw(IndexedFrame f, PlayerRequest? pending);

    /// <summary>The picture now loaded at the view's place over whatever is there; false when there is none.</summary>
    public virtual bool DrawPicture(IndexedFrame f) => false;

    /// <summary>The picture's frame shown (0-based).</summary>
    public virtual int PictureFrame => 0;

    /// <summary>A script's special glyph in the module's own font (PROTECT's runes); false: the text font draws it.</summary>
    public virtual bool DrawGlyph(IndexedFrame f, int col, int row, char glyph) => false;

    /// <summary>The move a click on the window stands for (overland), or null for the 3D view's zones.</summary>
    public virtual GameAction? Travel(int x, int y) => null;

    /// <summary>
    /// A click on the 3D view: the left third turns left, the right third right, the middle steps forward, its bottom
    /// third turns around; null outside the view.
    /// </summary>
    public static GameAction? ViewClick(int x, int y)
    {
        int vx = x - X, vy = y - Y;
        if (vx < 0 || vy < 0 || vx >= Size || vy >= Size)
            return null;
        if (vx < 29) return GameAction.TurnLeft;
        if (vx >= 59) return GameAction.TurnRight;
        return vy >= 59 ? GameAction.TurnAround : GameAction.Forward;
    }
}

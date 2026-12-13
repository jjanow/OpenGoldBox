using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// PoD's VGA 3D view in the Client (docs/re/pod-view3d.md, wired s176 per docs/re/pod-explore.md "Host wiring"): lane B's
/// <see cref="PodViewScreen"/> from the module's <c>rules/view.json</c> and art, drawn as
/// <see cref="Screens.PodExploreScreen.ViewDrawer"/> at (24, 24) in 3D. The wall set follows DS:A9F8
/// (<see cref="PodGame.WallSet"/>, loaded when it changes: LOADFILES' load), the window frame's BORDERS global byte 0x39,
/// the area map DS:A9F2. The frame's indices are DAC colours: the Client's palette shows the screen's DAC
/// (<see cref="ScreenPalette.LoadVga"/>, kept in step each frame). PoD's empty <c>skyColours</c> never reaches the EGA
/// backdrop rule: the generic view path does not run for PoD.
/// </summary>
public sealed class PodClientView
{
    /// <summary>The view's top-left pixel (the program's 3D screen).</summary>
    public const int X = 24, Y = 24;

    public PodViewScreen Screen { get; }
    private readonly PodFrame.Layout? _frame;
    private readonly ScreenPalette? _palette;
    private int _wallSet = -1, _borders = -1;

    private PodClientView(PodViewScreen screen, PodFrame.Layout? frame, ScreenPalette? palette)
    {
        Screen = screen;
        _frame = frame;
        _palette = palette;
        Screen.Art.LoadAreaMapTiles();
        palette?.LoadVga(Screen.Palette);
    }

    /// <summary>The view of a PoD module, or null when its view tables are missing.</summary>
    public static PodClientView? Open(GameModule module, ScreenPalette? palette)
    {
        if (PodViewImport.Read(module) is not { } tables)
            return null;
        var frames = PodViewImport.FrameLayouts(module);
        return new PodClientView(new PodViewScreen(PodViewImport.Art(module), tables),
            frames is not null && frames.TryGetValue("view", out var l) ? l : null, palette);
    }

    /// <summary>
    /// A still's colours into the screen's DAC (the fight's pictures, <see cref="PodCombatDrawer"/>; the program's combat
    /// buffer DS:CF1E), never into the 3D screen's DS:D21E. COMBAT PoD <c>tpov_0040:11fd</c> sets DS:D91E (at
    /// <c>:121b</c>), so the first redraw after the fight puts the view's colours 32..179 back
    /// (<see cref="PodViewScreen.Redraw"/>, PoD <c>tpov_010e:007d</c>); without it the 3D view came back in the
    /// fight's colours (s183, fixed s184).
    /// </summary>
    public void LoadColours(PodColours c)
    {
        Screen.Palette.Load(c.First, c.Rgb6);
        Screen.ViewColoursDue = true;
        _palette?.SyncVga();
    }

    /// <summary>The redraw <c>tpov_010e:0000</c> (PoD) in 3D: the frame, then the view (or the area map).</summary>
    public void Draw(IndexedFrame f, PodGame game)
    {
        var m = game.Memory;
        var g = m.PodGlobals;
        if (g[0x39] != _borders)
        {
            _borders = g[0x39];
            Screen.LoadBorders(_borders);
        }
        if (game.WallSet != _wallSet && game.WallSet > 0)
        {
            _wallSet = game.WallSet;
            Screen.LoadWallSet(_wallSet);
        }
        if (_frame is { } layout && Screen.Art.Blocks[2] is { Items.Count: > 0 } borders)
            foreach (var p in layout.Pieces)
                if (p.Piece >= 0 && p.Piece < borders.Items.Count)
                    VgaDraw.Picture(f, 8 * p.Column, 8 * p.Row, 8, 8, borders.Items[p.Piece]);
        if (game.Map is { } map)
        {
            var pos = m.Position;
            Screen.Redraw(f, X, Y, map, pos.X, pos.Y, pos.Facing, m.PodA9F2 != 0, pos.EventByte, g[7], g[0x39], g[0x3A]);
        }
        _palette?.SyncVga();
    }
}

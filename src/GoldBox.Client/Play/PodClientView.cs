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
    private readonly PodFrame.Layout? _frame, _outer;
    private readonly ScreenPalette? _palette;
    private readonly Func<string, int, byte[]?>? _block;
    private int _wallSet = -1, _borders = -1;
    private int? _pictureBlock;
    private byte[]? _picture;

    private PodClientView(PodViewScreen screen, PodFrame.Layout? frame, PodFrame.Layout? outer, ScreenPalette? palette,
        Func<string, int, byte[]?>? block)
    {
        Screen = screen;
        _frame = frame;
        _outer = outer;
        _palette = palette;
        _block = block;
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
            frames is not null && frames.TryGetValue("view", out var l) ? l : null,
            frames is not null && frames.TryGetValue("clearOuter", out var o) ? o : null, palette, module.ArtData);
    }

    /// <summary>PoD <c>root:14f4</c>: CLEARBOX (0, 0)..(38, 22), then the outer frame <c>root:14e6</c> (BORDERS' pieces).</summary>
    public void DrawOuterFrame(IndexedFrame f)
    {
        f.FillRect(0, 0, 39 * 8, 23 * 8, 0);
        if (_outer is { } layout)
            DrawPieces(f, layout);
    }

    private void DrawPieces(IndexedFrame f, PodFrame.Layout layout)
    {
        if (Screen.Art.Blocks[2] is not { Items.Count: > 0 } borders)
            return;
        foreach (var p in layout.Pieces)
            if (p.Piece >= 0 && p.Piece < borders.Items.Count)
                VgaDraw.Picture(f, 8 * p.Column, 8 * p.Row, 8, 8, borders.Items[p.Piece]);
    }

    /// <summary>
    /// A picture in the view window instead of the 3D view: the frame, then PIC block <paramref name="block"/>'s frame 0 at
    /// (24, 24) (PoD <c>tpov_0111:01f1</c>("PIC", block, 0) and <c>tpov_0111:00a8</c>(0, 1, 3, 3)). Its colours go to the
    /// DAC when it is first shown (<see cref="LoadColours"/>: DS:D91E := 1, so the next 3D redraw puts the view's back).
    /// </summary>
    public void DrawPicture(IndexedFrame f, int block, PodGame? game = null)
    {
        if (game is not null && game.Memory.PodGlobals[0x39] != _borders)
        {
            _borders = game.Memory.PodGlobals[0x39];
            Screen.LoadBorders(_borders); // BORDERS as the 3D redraw keeps it (the frame around the picture)
        }
        if (_pictureBlock != block)
        {
            _pictureBlock = block;
            _picture = null;
            if (_block?.Invoke("PIC1", block) is { } b && PodAnimation.TryDecode(b) is { Frames.Count: > 0 } a)
            {
                _picture = a.Compose(0);
                _pictureSize = (a.Width, a.Height);
                LoadColours(a.Colours);
            }
        }
        if (_frame is { } layout)
            DrawPieces(f, layout);
        if (_picture is { } px)
            VgaDraw.Picture(f, X, Y, _pictureSize.W, _pictureSize.H, px);
        _palette?.SyncVga();
    }

    private (int W, int H) _pictureSize;

    /// <summary>The picture taken down: the next <see cref="Draw"/> is the 3D view (its colours back, DS:D91E).</summary>
    public void PictureDown() => _pictureBlock = null;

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
        if (_frame is { } layout)
            DrawPieces(f, layout);
        if (game.Map is { } map)
        {
            var pos = m.Position;
            Screen.Redraw(f, X, Y, map, pos.X, pos.Y, pos.Facing, m.PodA9F2 != 0, pos.EventByte, g[7], g[0x39], g[0x3A]);
        }
        _palette?.SyncVga();
    }
}

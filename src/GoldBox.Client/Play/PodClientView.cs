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
    private readonly PodFrame.Layout? _frame, _outer, _text;
    private readonly ScreenPalette? _palette;
    private readonly Func<string, int, byte[]?>? _block;
    private int _wallSet = -1, _borders = -1;
    private int? _pictureBlock;
    private byte[]? _picture;

    private PodClientView(PodViewScreen screen, PodFrame.Layout? frame, PodFrame.Layout? outer, PodFrame.Layout? text,
        ScreenPalette? palette, Func<string, int, byte[]?>? block, Func<int, IReadOnlyList<VgaColourCycle>>? cycles = null)
    {
        _cyclesOf = cycles;
        Screen = screen;
        _frame = frame;
        _outer = outer;
        _text = text;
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
            frames is not null && frames.TryGetValue("clearOuter", out var o) ? o : null,
            frames is not null && frames.TryGetValue("text", out var t) ? t : null, palette, module.ArtData,
            id => PodViewImport.ColourCycles(module, id));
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
                StartCycling(block, Screen.Palette.Clone());
            }
        }
        if (_frame is { } layout)
            DrawPieces(f, layout);
        if (_picture is { } px)
            VgaDraw.Picture(f, X, Y, _pictureSize.W, _pictureSize.H, px);
        // The shell's ANIM (Alter, backlog step 18b merge step 3): animation off keeps the picture's colours still.
        if (game is null || game.Memory.CotabAnimationOn != 0)
            Cycle();
        _palette?.SyncVga();
    }

    private (int W, int H) _pictureSize;

    /// <summary>
    /// Modes 1 and 10 with no picture loaded (PoD <c>tpov_00ec:2ed1</c>, read s187): <c>root:153b</c> (<c>root:1557</c>:
    /// (1, 1)..(38, 22) cleared, the frame) and <c>tpov_0111:00a8</c>(0, 1, 3, 3), which draws nothing while slot 0 holds
    /// no picture: the frame and an empty view window. Slot 0 is emptied by <c>tpov_0111:096e</c> (the slot tables DS:AA35 /
    /// DS:AA5D zeroed; called by the script loop <c>tpov_0040:2960</c>, COMBAT <c>:11fd</c>, <c>tpov_003d:00fc</c>,
    /// <c>tpov_0065:1c1e</c>, <c>tpov_0068:0664</c>, <c>tpov_0111:0b1c</c>), the paths on which the Client drops its
    /// picture; that the two agree on every path is by reading only [?]. (2ed1 skips 153b while DS:C578 = 0, the shop's
    /// first clear, and the window then keeps what was on it [?]: the Client draws the cleared window.)
    /// </summary>
    public void DrawFrame(IndexedFrame f, PodGame? game = null)
    {
        if (game is not null && game.Memory.PodGlobals[0x39] != _borders)
        {
            _borders = game.Memory.PodGlobals[0x39];
            Screen.LoadBorders(_borders);
        }
        if (_frame is { } layout)
            DrawPieces(f, layout);
    }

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
        _outdoorInDac = -1;
        _cycles = [];
    }

    // ---- Colour cycling (PoD tpov_0111:0000, the wait loop tpov_0108:1240, tpov_0111:0bd8) -------------------------

    private readonly Func<int, IReadOnlyList<VgaColourCycle>>? _cyclesOf;
    private IReadOnlyList<VgaColourCycle> _cycles = [];
    private VgaPalette? _cycled; // DS:CC1E, the picture's colours the ranges turn in
    private readonly long[] _lastTurn = new long[4];
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>Root <c>539d</c>'s clock: hundredths of a second.</summary>
    private static long Hundredths => Clock.ElapsedMilliseconds / 10;

    /// <summary>PoD <c>tpov_0111:0000</c>(id): the picture's ranges (DS:0CB0 + 12k into DS:AA09; none: DS:AA08 := 0),
    /// turning in <paramref name="colours"/> (DS:CC1E).</summary>
    private void StartCycling(int id, VgaPalette colours)
    {
        _cycles = _cyclesOf?.Invoke(id) ?? [];
        _cycled = colours;
        Array.Fill(_lastTurn, Hundredths); // [?] the times the wait loop starts from
    }

    /// <summary>
    /// The wait loop's turn (PoD <c>tpov_0108:1240</c>..<c>:1309</c>): each range whose rate is not 0 and whose last turn
    /// is more than its rate ago turns once (<c>tpov_0111:0bd8</c>(i), <see cref="PodColourCycling.Rotate"/> in DS:CC1E,
    /// then into the DAC). The × 5 while a song plays (DS:92C0 = 2) only offsets the music driver's 4 × fast DOS clock
    /// (<see cref="PodColourCycling.Due"/>): a machine artifact, so the Client's real-time clock runs without it (s187).
    /// </summary>
    private void Cycle()
    {
        if (_cycled is not { } pic)
            return;
        long now = Hundredths;
        for (int i = 0; i < _cycles.Count && i < _lastTurn.Length; i++)
        {
            var c = _cycles[i];
            if (c.Count <= 0 || !PodColourCycling.Due(c, now - _lastTurn[i], false))
                continue;
            PodColourCycling.Rotate(pic, c);
            Screen.Palette.CopyFrom(pic, c.First, c.Count);
            _lastTurn[i] = now;
        }
    }

    // ---- The outdoor picture (PoD tpov_0111:0b1c / :0baf) --------------------------------------------------------

    /// <summary>The outdoor picture every PoD redraw outside the 3D view and outdoor ECL PICTURE draw: BIGPIC1.</summary>
    public const string OutdoorFile = "BIGPIC1";

    private int _outdoorBlock = -1, _outdoorInDac = -1, _outdoorColoursOf = -1;
    private VgaPalette? _outdoorColours;
    private PodStill? _outdoor;
    private byte[]? _marker;
    private bool _markerRead;
    private readonly PodOverlandMarker _markerDraw = new();

    /// <summary>
    /// The outdoor picture <paramref name="v"/> (0xF0..0xFE) on the full screen, as PoD <c>tpov_0111:0b1c</c>(v) loads it and
    /// <c>tpov_0111:0baf</c> draws it: <c>0b1c</c> frees the pictures (<c>:096e</c>), loads block v of <c>"bigpic1"</c>
    /// (CS:0B14; <c>root:1f82</c>(name, v, 0, 0, DS:AAD7); DS:AADB := v, the copy kept while DS:AADB = v) and puts its
    /// colours 32..255 into the DAC (<c>root:3acd</c>(DS:CC1E, 0xE0, 0x20), <c>root:3b54</c>(DS:D51E, 0xE0, 0x20); the kept
    /// copy: <c>root:3b54</c>(DS:CC1E, 0xE0, 0x20)); <c>0baf</c>: the frame <c>root:1557</c> (CLEARBOX (1, 1)..(38, 22),
    /// the outer frame and row 16's bar), then the picture at cell (1, 1) (<c>root:2b1b</c>(DS:AAD7, 1, 1)). The overland
    /// (game mode 3, global byte 0x23 = 1) then puts the party marker on it (<c>tpov_00ff:0000</c>,
    /// <see cref="PodOverlandMarker"/>). <c>tpov_0111:0000</c>(v) sets up the picture's colour cycling (<see cref="Cycle"/>); the
    /// loading line around a new block's load (<c>root:5754</c>: CS:0F4E at (0, 24) in 10, then <c>root:578d</c> blanks row
    /// 24) is a load-time artifact, not drawn.
    /// </summary>
    public void DrawOutdoor(IndexedFrame f, int v, PodGame game, bool marker)
    {
        var g = game.Memory.PodGlobals;
        if (g[0x39] != _borders)
        {
            _borders = g[0x39];
            Screen.LoadBorders(_borders);
        }
        if (_outdoorBlock != v)
        {
            _outdoorBlock = v;
            _outdoorInDac = -1;
            _outdoor = _block?.Invoke(OutdoorFile, v) is { } b ? PodStill.TryDecode(b) : null;
        }
        if (_outdoor is { } still && _outdoorInDac != v)
        {
            // :0b1c: a new block's colours, or the kept copy DS:CC1E (its turned ranges as they were) while DS:AADB = v
            bool kept = _outdoorColours is not null && _outdoorColoursOf == v;
            LoadColours(still.Colours); // the 3D redraw puts the view's colours back afterwards (DS:D91E)
            if (kept)
                Screen.Palette.CopyFrom(_outdoorColours!, still.Colours.First, still.Colours.Count);
            else
            {
                _outdoorColours = Screen.Palette.Clone();
                _outdoorColoursOf = v;
            }
            StartCycling(v, _outdoorColours!);
            _outdoorInDac = v;
        }
        _pictureBlock = null; // :096e: the head picture freed (DS:AAD5 := 0xFF)
        if (_text is { } layout)
            DrawPieces(f, layout);
        if (_outdoor is { Items.Count: > 0 } pic)
            VgaDraw.Picture(f, 8, 8, pic.Width, pic.Height, pic.Items[0]);
        if (marker && Marker() is { } m)
            _markerDraw.Draw(f, game.Memory, m);
        Cycle();
        _palette?.SyncVga();
    }

    /// <summary>The marker <c>cursor</c> block 1 (DS:C5A1, loaded by the start-up <c>tpov_0079:01d1</c>).</summary>
    private byte[]? Marker()
    {
        if (!_markerRead)
        {
            _markerRead = true;
            _marker = _block?.Invoke("CURSOR", 1) is { } b && PodStill.TryDecode(b) is { Items.Count: > 0 } s ? s.Items[0] : null;
        }
        return _marker;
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
        _outdoorInDac = -1; // the view's colours are back in the DAC after this redraw
        _cycles = [];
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

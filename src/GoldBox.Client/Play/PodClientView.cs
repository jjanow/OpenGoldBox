using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// PoD's VGA 3D view in the Client (docs/re/pod-view3d.md, wired s176 per docs/re/pod-explore.md "Host wiring"): lane B's
/// <see cref="PodViewScreen"/> from the module's <c>rules/view.json</c> and art, drawn as
/// <see cref="Screens.PodViewWindow"/> at (24, 24) in 3D. The wall set follows DS:A9F8
/// (<see cref="PodGame.WallSet"/>, loaded when it changes: LOADFILES' load), the window frame's BORDERS global byte 0x39,
/// the area map DS:A9F2. The frame's indices are DAC colours: the Client's palette shows the screen's DAC
/// (<see cref="ScreenPalette.LoadVga"/>, kept in step each frame). PoD's empty <c>skyColours</c> never reaches the EGA
/// backdrop rule: the generic view path does not run for PoD.
/// </summary>
public sealed class PodClientView : IVgaView
{
    /// <summary>The view's top-left pixel (the program's 3D screen).</summary>
    public const int X = 24, Y = 24;

    public PodViewScreen Screen { get; }

    public VgaPalette Colours => Screen.Palette;

    /// <summary>DS:7D08[$003A] (<see cref="PodViewRedraw.OutdoorPictures"/>; a $003A past the table is the program data after it: machine
    /// artifact, s193; none).</summary>
    public int? OverlandPicture(PodGame game)
    {
        int k = game.Memory.PodGlobals[PodViewRedraw.OutdoorPictureByte];
        return k < PodViewRedraw.OutdoorPictures.Length ? PodViewRedraw.OutdoorPictures[k] : null;
    }

    private readonly ScreenPalette? _palette;
    private readonly Func<string, int, byte[]?>? _block;
    private int _wallSet = -1, _borders = -1;
    private int? _pictureBlock;
    private byte[]? _picture;

    private PodClientView(PodViewScreen screen, ScreenPalette? palette, Func<string, int, byte[]?>? block, Func<string, int, IReadOnlyList<VgaColourCycle>>? cycles = null)
    {
        _cyclesOf = cycles;
        Screen = screen;
        _palette = palette;
        _block = block;
        Screen.Art.LoadAreaMapTiles();
        palette?.LoadVga(Screen.Palette);
    }

    /// <summary>The view of a PoD module, or null when its view tables are missing. Its blocks come from
    /// <paramref name="block"/> (the art choice's, <see cref="PodAmigaArtBlocks"/>), else the module's DOS art. The DOS
    /// program's colour cycles name DOS's DAC colours, so a block <paramref name="amiga"/> says is Amiga art does not
    /// cycle (the Amiga program's own cycling is drawing only and not modelled; docs/re/pod-amiga-art.md section 7).</summary>
    public static PodClientView? Open(GameModule module, ScreenPalette? palette, Func<string, int, byte[]?>? block = null,
        Func<string, int, bool>? amiga = null)
    {
        if (PodViewImport.Read(module) is not { } tables)
            return null;
        block ??= module.ArtData;
        return new PodClientView(new PodViewScreen(new PodViewArt(block), tables), palette, block,
            (file, id) => amiga?.Invoke(file, id) == true ? [] : PodViewImport.ColourCycles(module, id));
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
                StartCycling("PIC1", block, Screen.Palette.Clone());
            }
        }
        if (_picture is { } px)
            VgaDraw.Picture(f, X, Y, _pictureSize.W, _pictureSize.H, px);
        // The shell's ANIM (Alter, backlog step 18b merge step 3): animation off keeps the picture's colours still.
        if (game is null || game.Memory.CotabAnimationOn != 0)
            Cycle();
        _palette?.SyncVga();
    }

    public bool HasPicture(int block) => block == _pictureBlock ? _picture is not null : _block?.Invoke("PIC1", block) is not null;

    private readonly Dictionary<int, (byte[][] Frames, PodColours Colours)?> _sprites = [];

    /// <summary>The first colour a sprite puts into the DAC (PoD <c>tpov_0111:0262</c>: 176..255; the rest stays the view's).</summary>
    private const int SpriteColours = 176;

    /// <summary>An encounter's sprite over the 3D view (PoD <c>tpov_0111:01f1</c>("SPRIT", block, 1) and <c>:0a91</c>(frame)); the next
    /// redraw puts the view's colours back.</summary>
    public void DrawSprite(IndexedFrame f, int sprite, int frame)
    {
        if (!_sprites.TryGetValue(sprite, out var s))
            _sprites[sprite] = s = _block?.Invoke("SPRIT1", sprite) is { } b && PodAnimation.TryDecode(b) is { Width: 88, Height: 88 } a
                ? ([.. Enumerable.Range(0, a.Frames.Count).Select(k => PodSprite.Prepare(a.Compose(k)))], a.Colours) : null;
        if (s is not var (frames, colours) || frame < 1 || frame > Math.Min(3, frames.Length))
            return;
        int skip = Math.Max(0, SpriteColours - colours.First);
        if (skip < colours.Count)
            Screen.ShowPictureColours(colours.First + skip, colours.Rgb6.AsSpan(3 * skip));
        PodSprite.Draw(f, X, Y, frames, frame);
        _palette?.SyncVga();
    }

    private (int W, int H) _pictureSize;

    /// <summary>The picture taken down: the next <see cref="Draw"/> is the 3D view (its colours back, DS:D91E).</summary>
    public void PictureDown() => _pictureBlock = null;

    /// <summary>
    /// A still's colours into the screen's DAC (the fight's pictures, <see cref="LoadIconColours"/>; the program's combat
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

    /// <summary>The colours of a combat still (a fight, the icon editor's page) over whatever is shown: a picture that comes
    /// back afterwards (the camp's) loads its own again, as the 3D view does.</summary>
    public void LoadIconColours(PodColours c)
    {
        LoadColours(c);
        PictureDown();
    }

    // ---- Colour cycling (PoD tpov_0111:0000, the wait loop tpov_0108:1240, tpov_0111:0bd8) -------------------------

    private readonly Func<string, int, IReadOnlyList<VgaColourCycle>>? _cyclesOf;
    private IReadOnlyList<VgaColourCycle> _cycles = [];
    private VgaPalette? _cycled; // DS:CC1E, the picture's colours the ranges turn in
    private readonly long[] _lastTurn = new long[4];
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>Root <c>539d</c>'s clock: hundredths of a second.</summary>
    private static long Hundredths => Clock.ElapsedMilliseconds / 10;

    /// <summary>PoD <c>tpov_0111:0000</c>(id): the picture's ranges (DS:0CB0 + 12k into DS:AA09; none: DS:AA08 := 0),
    /// turning in <paramref name="colours"/> (DS:CC1E).</summary>
    private void StartCycling(string file, int id, VgaPalette colours)
    {
        _cycles = _cyclesOf?.Invoke(file, id) ?? [];
        _cycled = colours;
        Array.Fill(_lastTurn, Hundredths); // the times the wait loop starts from (timing: presentation, s193)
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
            StartCycling(OutdoorFile, v, _outdoorColours!);
            _outdoorInDac = v;
        }
        _pictureBlock = null; // :096e: the head picture freed (DS:AAD5 := 0xFF)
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
        if (game.Map is { } map)
        {
            var pos = m.Position;
            Screen.Redraw(f, X, Y, map, pos.X, pos.Y, pos.Facing, m.PodA9F2 != 0, pos.EventByte, g[7], g[0x39], g[0x3A]);
        }
        _palette?.SyncVga();
    }
}

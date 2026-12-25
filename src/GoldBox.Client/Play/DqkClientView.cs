using GoldBox.Core.Explore;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The Dark Queen's view window (docs/re/dqk-art.md): the 3D view and area map (<see cref="DqkViewScreen"/>), pictures with their frames
/// and colour cycles, the encounters' sprites, the outdoor pictures and overland maps, and her frame around the window with
/// the three moons.
/// </summary>
public sealed class DqkClientView : IVgaView
{
    public const int X = PodClientView.X, Y = PodClientView.Y;

    /// <summary>The game bytes the program reads: the hour, the overland's picture, and the moons' phases (0x13004).</summary>
    private const int Hour = 7, OverlandByte = 0x3D, Moons = 0x1F9;

    /// <summary>FRAME: the window's frame with sockets for the moons, and each moon's first phase; ALWAYS: the party on the overland.</summary>
    private const int WindowFrame = 12, FirstMoon = 0x1D, Marker = 29;

    /// <summary>The part of the window's frame inside the shell's own.</summary>
    private const int FrameFrom = 8, FrameTo = 128;

    private const int View = View3D.Cells * 8;

    /// <summary>A picture's frame step: 50 hundredths of a second.</summary>
    private const int FrameTime = 500;

    private readonly GameModule _module;
    private readonly DqkViewScreen _view;
    private readonly ScreenPalette? _palette;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    private DqkClientView(GameModule module, DqkViewScreen view, ScreenPalette? palette)
    {
        (_module, _view, _palette) = (module, view, palette);
        LoadFrameColours();
        palette?.LoadVga(Colours);
    }

    /// <summary>The view of a Dark Queen module, or null when its view tables are missing.</summary>
    public static DqkClientView? Open(GameModule module, ScreenPalette? palette) =>
        DqkViewScreen.Open(module) is { } v ? new DqkClientView(module, v, palette) : null;

    public VgaPalette Colours => _view.Colours;

    public int? OverlandPicture(PodGame game) => game.Memory.PodGlobals[OverlandByte] is >= 0xF0 and < 0xFF and var v ? v : null;

    // ---- The 3D view ---------------------------------------------------------------------------------------------------

    public void Draw(IndexedFrame f, PodGame game)
    {
        var g = game.Memory.PodGlobals;
        if (_shown is not null)
            Lost();
        if (game.Map is { } map)
        {
            var p = game.Memory.Position;
            if (game.Memory.PodA9F2 != 0)
                _view.DrawAreaMap(f, X, Y, map, p.X, p.Y, p.Facing);
            else
                _view.Draw(f, X, Y, map, p.X, p.Y, p.Facing, p.EventByte, g[Hour]);
        }
        Frame(f, game);
        _palette?.SyncVga();
    }

    private void Lost()
    {
        _shown = null;
        _cycles.Start(null, 0);
        _view.ColoursLost();
    }

    private readonly Dictionary<int, PodAnimation?> _sprites = [];
    private int _spriteKey = 0xFF;

    public void DrawSprite(IndexedFrame f, int sprite, int frame)
    {
        if (!_sprites.TryGetValue(sprite, out var a))
        {
            _sprites[sprite] = a = _module.ArtData("SPRIT1", sprite) is { } b ? PodAnimation.TryDecode(b) : null;
            _spriteKey = _module.ArtSidecar("SPRIT1", sprite)?.Transparent ?? 0xFF;
        }
        if (a is null || frame < 1 || frame > a.Frames.Count)
            return;
        Colours.Load(a.Colours.First, a.Colours.Rgb6);
        VgaDraw.PictureIn(f, X, Y, View, View, X, Y, a.Width, a.Height, a.Compose(frame - 1), _spriteKey);
        _palette?.SyncVga();
    }

    // ---- Pictures ------------------------------------------------------------------------------------------------------

    /// <summary>What is loaded over the view's colours: a picture's file and number, or a fight's.</summary>
    private (string File, int Id)? _shown;

    private PodAnimation? _picture;
    private byte[][] _frames = [];
    private int _loop, _x, _y;
    private long _since;
    private PodStill? _outdoor;

    public bool HasPicture(int block) => _shown == ("PIC1", block) ? _picture is not null : _module.ArtData("PIC1", block) is not null;

    public void DrawPicture(IndexedFrame f, int block, PodGame? game = null)
    {
        if (_shown != ("PIC1", block))
        {
            Show("PIC1", block);
            _picture = _module.ArtData("PIC1", block) is { } b ? PodAnimation.TryDecode(b) : null;
            _frames = _picture is { } a ? [.. Enumerable.Range(0, a.Frames.Count).Select(a.Compose)] : [];
            var first = _module.ArtSidecar("PIC1", block)?.Frames is { Count: > 0 } sides ? sides[0] : null;
            (_loop, _x, _y) = (_picture?.LoopFrame ?? 0, first?.X ?? 0, first?.Y ?? 0);
            _since = _clock.ElapsedMilliseconds;
            if (_picture is { } p)
                Colours.Load(p.Colours.First, p.Colours.Rgb6);
        }
        Frame(f, game);
        bool moves = game is null || game.Memory.CotabAnimationOn != 0;
        if (_picture is { } pic && _frames.Length > 0)
        {
            int k = 0;
            if (moves)
            {
                k = (int)Math.Min(int.MaxValue, (_clock.ElapsedMilliseconds - _since) / FrameTime);
                if (k >= _frames.Length)
                    k = _loop < _frames.Length ? _loop + (k - _frames.Length) % (_frames.Length - _loop) : 0;
            }
            VgaDraw.Picture(f, X + _x, Y + _y, pic.Width, pic.Height, _frames[k]);
        }
        if (moves)
            Cycle();
        _palette?.SyncVga();
    }

    public void PictureDown()
    {
        if (_shown is not null)
            Lost();
    }

    public void LoadIconColours(PodColours c)
    {
        Colours.Load(c.First, c.Rgb6);
        _cycles.Start(null, 0);
        _shown = ("", -1);
        _palette?.SyncVga();
    }

    public void DrawOutdoor(IndexedFrame f, int v, PodGame game, bool marker)
    {
        if (_shown != ("BIGPIC1", v))
        {
            Show("BIGPIC1", v);
            _outdoor = _module.ArtData("BIGPIC1", v) is { } b ? PodStill.TryDecode(b) : null;
            if (_outdoor is { } o)
                Colours.Load(o.Colours.First, o.Colours.Rgb6);
        }
        if (_outdoor is { Items.Count: > 0 } pic)
            VgaDraw.Picture(f, 8, 8, pic.Width, pic.Height, pic.Items[0]);
        if (marker)
        {
            var (c, r) = PodOverlandMarker.CellOf(game.Memory);
            Part(f, "ALWAYS", Marker, 8 * c, 8 * r, (0, 0, f.Width, f.Height));
        }
        Cycle();
        _palette?.SyncVga();
    }

    private void Show(string file, int id)
    {
        _shown = (file, id);
        _view.ColoursLost();
        _cycles.Start(_module.ArtSidecar(file, id)?.Cycles, _clock.Elapsed.TotalMilliseconds);
    }

    // ---- Colour cycles (0x1000:676e, dqk-art.md section 2) -------------------------------------------------------------

    private readonly DqkColourCycles _cycles = new();

    private void Cycle() => _cycles.Turn(Colours, _clock.Elapsed.TotalMilliseconds);

    // ---- The frame and its moons ---------------------------------------------------------------------------------------

    private readonly Dictionary<string, Dictionary<int, DqkPicture>> _libraries = [];

    private Dictionary<int, DqkPicture> Library(string file)
    {
        if (_libraries.TryGetValue(file, out var parts))
            return parts;
        _libraries[file] = parts = [];
        if (_module.ArtData(file, 0) is { } b)
        {
            var library = new HlibFile(b);
            foreach (int n in library.Ids)
                if (library.Entry(n) is { } part && DqkPicture.KindOf(part) != DqkArtKind.Colours && DqkPicture.Decode(part) is { } p)
                    parts[n] = p;
        }
        return parts;
    }

    private void LoadFrameColours()
    {
        if (_module.ArtData("FRAME", 0) is not { } b || new HlibFile(b).Entry(0) is not { } part || DqkPicture.KindOf(part) != DqkArtKind.Colours)
            return;
        var c = DqkColours.Decode(part);
        Colours.Load(c.First, [.. c.Rgb.Select(v => (byte)(v >> 2))]);
    }

    private void Part(IndexedFrame f, string file, int n, int x, int y, (int X0, int Y0, int X1, int Y1) box, (int X0, int Y0, int X1, int Y1)? hole = null)
    {
        if (!Library(file).TryGetValue(n, out var p))
            return;
        for (int r = 0; r < p.Height; r++)
            for (int c = 0; c < p.Width; c++)
            {
                int sx = x - p.X + c, sy = y - p.Y + r, i = r * p.Width + c;
                if (p.Clear?[i] == true || sx < box.X0 || sy < box.Y0 || sx >= box.X1 || sy >= box.Y1
                    || hole is var (hx0, hy0, hx1, hy1) && sx >= hx0 && sx < hx1 && sy >= hy0 && sy < hy1)
                    continue;
                f[sx, sy] = p.Pixels[i];
            }
    }

    private void Frame(IndexedFrame f, PodGame? game)
    {
        var box = (FrameFrom, FrameFrom, FrameTo, FrameTo);
        Part(f, "FRAME", WindowFrame, 0, 0, box, (X, Y, X + View, Y + View));
        if (game is null)
            return;
        for (int m = 0; m < 3; m++)
            Part(f, "FRAME", FirstMoon + 4 * m + game.Memory.PodGlobals[Moons + m] % 4, 0, 0, box);
    }
}

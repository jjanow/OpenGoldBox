using GoldBox.Core.Explore;
using GoldBox.Core.Sound;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;
using GoldBox.Client.Screens;

namespace GoldBox.Client.Play;

/// <summary>
/// The Dark Queen's titles and credits (0x38705, docs/re/dqk-art.md section 5): eight screens of eight seconds, each a picture with
/// another over it, their colours turning. In the program the space bar shows the next screen and any other key ends them; here any
/// key or button ends them.
/// </summary>
public sealed class DqkTitleMovie(GameModule module, ScreenPalette? palette, Action closed) : IMovie
{
    public const int Screens = 8;

    /// <summary>How long a screen stands: 800 hundredths of a second.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(8);

    /// <summary>The see-through colour of the pictures drawn over another.</summary>
    private const byte Clear = 0xFF;

    private readonly DqkColourCycles _cycles = new();
    private TimeSpan _clock;
    private bool _ended;
    private int _shown = -1;
    private byte[]? _pixels;
    private VgaPalette _dac = new();

    /// <summary>The TITLE parts of screen <paramref name="screen"/> (from 0): the one below, the one over it.</summary>
    public static (int Below, int Over) Parts(int screen) => screen < 3 ? (1, screen + 2) : (5, screen + 3);

    internal static (byte[] Pixels, VgaPalette Dac)? Page(GameModule module, int screen)
    {
        var (below, over) = Parts(screen);
        var bottom = TitlePagesMovie.Load(module.Origin, below);
        if (TitlePagesMovie.Load(module.Origin, over) is not { } top)
            return bottom;
        if (bottom is not { } first)
            return top;

        // Each layer supplies only its own range of colours.
        var range = module.ArtSidecar("TITLE", over)?.PaletteRange;
        int from = range?[0] ?? 0, to = range?[1] ?? 255;
        first.Dac.Load(from, top.Dac.Rgb6.Slice(3 * from, 3 * (to - from + 1)));
        for (int i = 0; i < top.Pixels.Length; i++)
            if (top.Pixels[i] != Clear)
                first.Pixels[i] = top.Pixels[i];
        return first;
    }

    public bool Done => _ended || _clock >= Screens * Length;

    public void Advance(TimeSpan elapsed) => _clock += elapsed;
    public void Key() => _ended = true;
    public void Closed() => closed();

    public void Draw(IndexedFrame frame)
    {
        if (Done)
            return;
        int screen = (int)(_clock / Length);
        if (screen != _shown)
        {
            _shown = screen;
            var (_, over) = Parts(screen);
            if (Page(module, screen) is { } page)
                (_pixels, _dac) = page;
            else
                _pixels = null;
            _cycles.Start(module.ArtSidecar("TITLE", over)?.Cycles, _clock.TotalMilliseconds);
        }
        if (_pixels is not { } p)
            return;
        _cycles.Turn(_dac, _clock.TotalMilliseconds);
        palette?.LoadVga(_dac);
        p.AsSpan(0, Math.Min(p.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
    }
}

/// <summary>
/// The Dark Queen's ending (0x3878B, docs/re/dqk-art.md section 5): three scenes from FINAL, each step the scene with one part over it, to
/// her last song.
/// </summary>
public sealed class DqkEndingMovie : IMovie
{
    /// <summary>One step: a part (1: the scene alone) and how long it stands, in <see cref="Unit"/>s.</summary>
    public readonly record struct Step(int Library, int Part, int Units);

    /// <summary>36 hundredths of a second.</summary>
    public static readonly TimeSpan Unit = TimeSpan.FromMilliseconds(360);

    /// <summary>The steps. Where the program draws two parts before it waits, the scene is drawn anew with each: the second one shows.</summary>
    public static IReadOnlyList<Step> Steps { get; } =
    [
        new(1, 1, 1), .. Enumerable.Range(2, 15).Select(p => new Step(1, p, 1)), new(1, 16, 1),
        new(3, 1, 2), .. Enumerable.Range(2, 5).Select(p => new Step(3, p, 2)), new(3, 5, 1), new(3, 7, 2),
        .. Enumerable.Range(0, 3).SelectMany(_ => new Step[] { new(3, 16, 1), new(3, 17, 1) }), new(3, 16, 3),
        .. Enumerable.Range(0, 6).SelectMany(_ => new Step[] { new(2, 1, 1), new(2, 2, 1), new(2, 3, 1) }),
        .. new[] { 4, 3, 1, 1, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 12 }.Select(p => new Step(2, p, 1)),
        new(2, 13, 2), new(2, 14, 2), new(2, 13, 1), new(2, 14, 2),
    ];

    private const int X = 8, Y = 8, Columns = 40, Rows = 17;

    private readonly Dictionary<int, HlibFile> _libraries;
    private readonly ScreenPalette? _palette;
    private readonly Action _closed;
    private readonly DqkClientSound? _sound;
    private readonly VgaPalette _dac = new();
    private readonly byte[] _pixels = new byte[320 * 200];
    private TimeSpan _clock;
    private int _shown = -1;
    private bool _started;

    private DqkEndingMovie(Dictionary<int, HlibFile> libraries, ScreenPalette? palette, Action closed, DqkClientSound? sound) =>
        (_libraries, _palette, _closed, _sound) = (libraries, palette, closed, sound);

    /// <summary>The ending of a module, or null when it lacks the pictures.</summary>
    public static DqkEndingMovie? Open(GameModule module, ScreenPalette? palette, Action closed, DqkClientSound? sound)
    {
        var libraries = new Dictionary<int, HlibFile>();
        foreach (int n in new[] { 1, 2, 3 })
        {
            if (module.ArtData("FINAL", n) is not { } data || !HlibFile.IsHlib(data))
                return null;
            libraries[n] = new HlibFile(data);
        }
        return new DqkEndingMovie(libraries, palette, closed, sound);
    }

    public bool Done => Now is null;

    private int? Now
    {
        get
        {
            var at = TimeSpan.Zero;
            for (int i = 0; i < Steps.Count; i++)
                if (_clock < (at += Steps[i].Units * Unit))
                    return i;
            return null;
        }
    }

    public void Advance(TimeSpan elapsed)
    {
        if (!_started)
            _sound?.Play(DqkSoundUnit.EndSong);
        _started = true;
        _clock += elapsed;
    }

    /// <summary>No key ends it, as in the program.</summary>
    public void Key() { }

    public void Closed() => _closed();

    public void Draw(IndexedFrame frame)
    {
        if (Now is { } now && now != _shown)
        {
            var (library, part, _) = Steps[now];
            var parts = _libraries[library];
            if (_shown < 0 || Steps[_shown].Library != library)
                if (parts.Entry(0) is { } c && DqkPicture.KindOf(c) == DqkArtKind.Colours)
                {
                    var colours = DqkColours.Decode(c);
                    _dac.Load(colours.First, [.. colours.Rgb.Select(v => (byte)(v >> 2))]);
                }
            _shown = now;
            Put(parts, 1);
            if (part != 1)
                Put(parts, part);
        }
        _palette?.LoadVga(_dac);
        _pixels.AsSpan(0, Math.Min(_pixels.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
        Chrome.Box(frame, 0, 0, Columns - 1, Rows - 1);
    }

    private void Put(HlibFile parts, int n)
    {
        if (parts.Entry(n) is not { } data || DqkPicture.Decode(data) is not { } p)
            return;
        for (int r = 0; r < p.Height; r++)
            for (int c = 0; c < p.Width; c++)
            {
                int sx = X - p.X + c, sy = Y - p.Y + r, i = r * p.Width + c;
                if (p.Clear?[i] != true && sx is >= 0 and < 320 && sy is >= 0 and < 200)
                    _pixels[sy * 320 + sx] = p.Pixels[i];
            }
    }
}

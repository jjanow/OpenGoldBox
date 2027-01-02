using System.Reflection;
using StbTrueTypeSharp;

namespace GoldBox.Client.Text;

/// <summary>A glyph's picture at one size: coverage 0–255, and where it stands from the pen and the baseline (pixels).</summary>
public sealed record GlyphPicture(int Width, int Height, int Left, int Top, byte[] Coverage);

/// <summary>
/// The clear letters' typeface: Atkinson Hyperlegible Regular (Braille Institute, SIL Open Font License 1.1, <c>OFL.txt</c> beside
/// it), built into the program. Widths for the layout, and glyph pictures at any size, wider or narrower as asked.
/// </summary>
public sealed unsafe class ClearFont
{
    private static readonly Lazy<ClearFont> Shared = new(() => new ClearFont());

    public static ClearFont Instance => Shared.Value;

    private readonly StbTrueType.stbtt_fontinfo _info;
    private readonly float _perEm;
    private readonly Dictionary<char, float> _advances = [];

    private ClearFont()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClearLetters.ttf")
            ?? throw new InvalidOperationException("the clear letters' typeface is not built in");
        var data = new byte[s.Length];
        s.ReadExactly(data);
        _info = StbTrueType.CreateFont(data, 0) ?? throw new InvalidOperationException("the clear letters' typeface can't be read");
        _perEm = StbTrueType.stbtt_ScaleForMappingEmToPixels(_info, 1);
    }

    public bool Has(char c) => StbTrueType.stbtt_FindGlyphIndex(_info, c) != 0;

    /// <summary>The width of <paramref name="c"/> in ems.</summary>
    public float Advance(char c)
    {
        if (_advances.TryGetValue(c, out float a))
            return a;
        int advance, left;
        StbTrueType.stbtt_GetCodepointHMetrics(_info, c, &advance, &left);
        return _advances[c] = advance * _perEm;
    }

    /// <summary>The glyph with an em of <paramref name="emX"/> × <paramref name="emY"/> pixels.</summary>
    public GlyphPicture Draw(char c, float emX, float emY)
    {
        float sx = emX * _perEm, sy = emY * _perEm;
        int x0, y0, x1, y1;
        StbTrueType.stbtt_GetCodepointBitmapBox(_info, c, sx, sy, &x0, &y0, &x1, &y1);
        int w = Math.Max(0, x1 - x0), h = Math.Max(0, y1 - y0);
        var px = new byte[w * h];
        if (px.Length > 0)
            fixed (byte* p = px)
                StbTrueType.stbtt_MakeCodepointBitmap(_info, p, w, h, w, sx, sy, c);
        return new GlyphPicture(w, h, x0, y0, px);
    }
}

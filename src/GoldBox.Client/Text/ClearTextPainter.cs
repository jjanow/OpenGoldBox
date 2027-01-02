using GoldBox.Core.Explore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GoldBox.Client.Text;

/// <summary>Draws placed letters (<see cref="ClearLayout"/>) in the window at its own resolution, from a texture of glyph pictures made for this size.</summary>
public sealed class ClearTextPainter(GraphicsDevice device) : IDisposable
{
    private const int Size = 1024;

    private readonly Dictionary<(char Char, int EmX, int EmY), (Rectangle Source, int Left, int Top)> _glyphs = [];
    private Texture2D? _sheet;
    private int _x, _y, _rowHeight;

    /// <summary>The letters over the frame shown at <paramref name="dest"/> (<paramref name="frameWidth"/> × <paramref name="frameHeight"/> frame pixels).</summary>
    public void Draw(SpriteBatch batch, IReadOnlyList<ClearGlyph> glyphs, ClearLayout layout, Rectangle dest, int frameWidth, int frameHeight, ScreenPalette? palette)
    {
        if (glyphs.Count == 0)
            return;
        float sx = dest.Width / (float)frameWidth, sy = dest.Height / (float)frameHeight;
        int emY = Math.Max(1, (int)MathF.Round(ClearLayout.Em * sy * 4)); // quarter pixels
        batch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.PointClamp);
        int shade = Math.Max(1, (int)MathF.Round(sy * 0.6f));
        foreach (var g in glyphs)
        {
            int emX = Math.Max(1, (int)MathF.Round(layout.EmX * g.Narrow * sx * 4));
            var (source, left, top) = Picture(g.Char, emX, emY);
            if (source.Width == 0)
                continue;
            var at = new Vector2(dest.X + MathF.Round(g.X * sx) + left, dest.Y + MathF.Round(g.Baseline * sy) + top);
            if (g.Shadow)
                batch.Draw(_sheet, at + new Vector2(shade, shade), source, Color.Black);
            batch.Draw(_sheet, at, source, palette is null ? FrameTexture.Ega[g.Colour & 15] : palette.Colours[g.Colour]);
        }
        batch.End();
    }

    private (Rectangle Source, int Left, int Top) Picture(char c, int emX, int emY)
    {
        if (_glyphs.TryGetValue((c, emX, emY), out var known))
            return known;
        var p = ClearFont.Instance.Draw(c, emX / 4f, emY / 4f);
        if (_x + p.Width + 1 > Size)
            (_x, _y, _rowHeight) = (0, _y + _rowHeight + 1, 0);
        if (_sheet is null || _y + p.Height + 1 > Size)
        {
            // Full (a window dragged through many sizes): a new sheet. The old one may still be in this frame's batch; it is let go, not disposed.
            _sheet = new Texture2D(device, Size, Size);
            _glyphs.Clear();
            (_x, _y, _rowHeight) = (0, 0, 0);
        }
        var place = new Rectangle(_x, _y, p.Width, p.Height);
        if (p.Coverage.Length > 0)
            _sheet.SetData(0, place, [.. p.Coverage.Select(v => new Color(v, v, v, v))], 0, p.Coverage.Length);
        _x += p.Width + 1;
        _rowHeight = Math.Max(_rowHeight, p.Height);
        return _glyphs[(c, emX, emY)] = (place, p.Left, p.Top);
    }

    public void Dispose() => _sheet?.Dispose();
}

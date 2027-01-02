using GoldBox.Core.Explore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace GoldBox.Client;

/// <summary>
/// Shows a 320×200 <see cref="IndexedFrame"/> of palette indices (EGA, or a <see cref="ScreenPalette"/>): maps them through the palette into a texture that the
/// game draws scaled with point sampling (sharp pixels, the original look), or first through a pixel-art scaler
/// (<see cref="FrameScaling"/>, QoL).
/// </summary>
public sealed class FrameTexture : IDisposable
{
    /// <summary>
    /// The standard EGA hardware palette (the 16 colours of the IBM EGA's default register setting; the DOS game never
    /// reprograms them, por-art-formats.md §3). Not data from the game.
    /// </summary>
    public static readonly Color[] Ega =
    [
        new(0x00, 0x00, 0x00), new(0x00, 0x00, 0xAA), new(0x00, 0xAA, 0x00), new(0x00, 0xAA, 0xAA),
        new(0xAA, 0x00, 0x00), new(0xAA, 0x00, 0xAA), new(0xAA, 0x55, 0x00), new(0xAA, 0xAA, 0xAA),
        new(0x55, 0x55, 0x55), new(0x55, 0x55, 0xFF), new(0x55, 0xFF, 0x55), new(0x55, 0xFF, 0xFF),
        new(0xFF, 0x55, 0x55), new(0xFF, 0x55, 0xFF), new(0xFF, 0xFF, 0x55), new(0xFF, 0xFF, 0xFF),
    ];

    private readonly GraphicsDevice _device;
    private readonly int _width, _height;
    private Texture2D _texture;
    private Color[] _rgba;
    private byte[] _scaled = [];
    private int _factor = 1;

    public FrameTexture(GraphicsDevice device, int width, int height)
    {
        _device = device;
        (_width, _height) = (width, height);
        _texture = new Texture2D(device, width, height);
        _rgba = new Color[width * height];
    }

    public Texture2D Texture => _texture;

    /// <summary>
    /// Copies the frame into the texture: with no <paramref name="palette"/> the indices are EGA colours (low 4 bits);
    /// with one, each byte indexes its 256 colours (<see cref="ScreenPalette"/>: EGA in 0–15, the art's own palettes above).
    /// A pixel-art <paramref name="scaling"/> (<see cref="FrameScaling.Scale2x"/>, <see cref="FrameScaling.Scale3x"/>)
    /// scales the indices first, so the texture is 2 or 3 times the frame; any other value copies them as they are.
    /// </summary>
    /// <param name="pixels">Shown instead of the frame's own pixels (the frame without its text, <see cref="TextLayer.Resolve"/>).</param>
    public void Upload(IndexedFrame frame, ScreenPalette? palette = null, FrameScaling scaling = FrameScaling.Sharp, byte[]? pixels = null)
    {
        ReadOnlySpan<byte> px = pixels ?? frame.Pixels;
        int k = FrameScalers.Factor(scaling);
        if (k != _factor)
        {
            _texture.Dispose();
            _texture = new Texture2D(_device, _width * k, _height * k);
            _rgba = new Color[_width * _height * k * k];
            _factor = k;
        }
        if (k > 1)
        {
            if (_scaled.Length != _rgba.Length)
                _scaled = new byte[_rgba.Length];
            FrameScalers.Apply(scaling, px, _width, _height, _scaled);
            px = _scaled;
        }
        if (palette is null)
            for (int i = 0; i < px.Length; i++)
                _rgba[i] = Ega[px[i] & 15];
        else
        {
            var c = palette.Colours;
            for (int i = 0; i < px.Length; i++)
                _rgba[i] = c[px[i]];
        }
        _texture.SetData(_rgba);
    }

    public void Dispose() => _texture.Dispose();
}

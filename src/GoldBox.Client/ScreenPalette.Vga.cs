using GoldBox.Core.Explore;
using Microsoft.Xna.Framework;

namespace GoldBox.Client;

/// <summary>
/// The VGA games (PoD; later Dark Queen of Krynn and Buck Rogers): their frames hold DAC indices, so a VGA screen keeps
/// a <see cref="ScreenPalette"/> of its own whose 256 colours are the DAC (<see cref="VgaPalette"/>, docs/re/pod-art.md
/// section 7) and uploads frames through it with <see cref="FrameTexture.Upload"/>. The 16-colour runs
/// (<see cref="Base"/>, <see cref="Reserve"/>) are not used with such a palette.
/// </summary>
public sealed partial class ScreenPalette
{
    private int _vgaVersion = -1;
    private VgaPalette? _vga;

    /// <summary>A palette that shows <paramref name="dac"/>: every colour from it; <see cref="SyncVga"/> keeps it current.</summary>
    public static ScreenPalette ForVga(VgaPalette dac)
    {
        var p = new ScreenPalette();
        p.LoadVga(dac);
        return p;
    }

    /// <summary>All 256 colours from <paramref name="dac"/> (8-bit values v·4 + v/16).</summary>
    public void LoadVga(VgaPalette dac)
    {
        var rgb = dac.Rgb8();
        lock (_sync)
        {
            for (int i = 0; i < Size; i++)
                _colours[i] = new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]);
            _next = Size; // no runs left: a VGA palette is the DAC
            _vga = dac;
            _vgaVersion = dac.Version;
        }
    }

    /// <summary>Reloads the colours when the DAC given to <see cref="LoadVga"/> changed since (call once per frame).</summary>
    public void SyncVga()
    {
        if (_vga is { } d && d.Version != _vgaVersion)
            LoadVga(d);
    }
}

using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>The Dark Queen's colour cycles (0x1000:676e, docs/re/dqk-art.md section 2): ranges of a picture's colours that turn by one
/// colour at their own pace.</summary>
public sealed class DqkColourCycles
{
    /// <summary>The cycles' clock: 72 ticks a second.</summary>
    private const double Tick = 1000.0 / 72;

    private IReadOnlyList<ArtCycle> _cycles = [];
    private double[] _turned = [];

    /// <summary>These cycles in the place of those before, from <paramref name="now"/> (milliseconds) on.</summary>
    public void Start(IReadOnlyList<ArtCycle>? cycles, double now)
    {
        _cycles = cycles ?? [];
        _turned = [.. _cycles.Select(_ => now)];
    }

    /// <summary>Turns <paramref name="colours"/> to where they are at <paramref name="now"/>.</summary>
    public void Turn(VgaPalette colours, double now)
    {
        for (int i = 0; i < _cycles.Count; i++)
        {
            var c = _cycles[i];
            int n = c.To - c.From + 1;
            if (n < 2 || c.Rate <= 0)
                continue;
            int steps = (int)((now - _turned[i]) / (c.Rate * Tick));
            if (steps <= 0)
                continue;
            _turned[i] += steps * c.Rate * Tick;
            var old = colours.Rgb6.Slice(3 * c.From, 3 * n).ToArray();
            var turned = new byte[3 * n];
            int by = c.Down ? steps % n : n - steps % n;
            for (int k = 0; k < n; k++)
                old.AsSpan(3 * ((k + by) % n), 3).CopyTo(turned.AsSpan(3 * k));
            colours.Load(c.From, turned);
        }
    }
}

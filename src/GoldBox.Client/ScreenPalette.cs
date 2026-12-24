using Microsoft.Xna.Framework;

namespace GoldBox.Client;

/// <summary>
/// The 256 colours a frame's bytes index: 0–15 are the EGA colours the DOS art and the interface use; every other
/// 16-colour palette an asset brings (the Amiga pictures each carry the program's table for their file,
/// docs/module-format.md §10) gets the next free run of 16 (16–31, 32–47, …), so pictures with different palettes
/// can share one frame. Index 0 of a run is a real colour; see-through pixels are decided before an asset's indices
/// are moved into its run. Safe to call from the logic thread (a wall set loads there).
/// </summary>
public sealed partial class ScreenPalette
{
    public const int Size = 256, RunLength = 16;

    private readonly Color[] _colours = new Color[Size];
    private readonly Dictionary<string, int> _runs = new(StringComparer.Ordinal);
    private readonly object _sync = new();
    private int _next = RunLength;
    private bool _overflow;

    /// <summary>The run palettes share once the others are taken (<see cref="Base"/>).</summary>
    public const int OverflowRun = Size - RunLength;

    public ScreenPalette()
    {
        FrameTexture.Ega.CopyTo(_colours, 0);
        for (int i = RunLength; i < Size; i++)
            _colours[i] = FrameTexture.Ega[i & 15]; // unset runs: as the EGA-only upload (index & 15) showed them
    }

    /// <summary>The colours, index → colour (read every frame).</summary>
    public IReadOnlyList<Color> Colours => _colours;

    /// <summary>
    /// The first index of the run holding <paramref name="rgb"/> (16 RGB triplets; 32 take a run of 32, <see cref="WideLength"/>): 0 for the EGA colours themselves,
    /// else the run given to that palette the first time it was asked for. When 14 runs are taken, every further palette
    /// shares the last run (240–255), which takes the asked palette's colours at each call: SotSB's Amiga pictures carry
    /// some 40 palettes of their own (docs/re/sotsb-amiga-art.md §2), and the picture drawers ask for their palette at
    /// every draw, so the one picture on screen shows its colours (as the Amiga loads the picture's pens into the screen
    /// palette). Throws only when the last run was reserved.
    /// </summary>
    public int Base(byte[] rgb)
    {
        if (rgb.Length < RunLength * 3)
            throw new ArgumentException("a palette of 16 RGB triplets expected", nameof(rgb));
        lock (_sync)
        {
            if (rgb.Length >= WideLength * 3)
                return Wide(rgb, pin: false);
            var key = Convert.ToHexString(rgb, 0, RunLength * 3);
            if (IsEga(rgb))
                return 0;
            if (_runs.TryGetValue(key, out int b))
                return b;
            if (_wide.Count > 0 && _next + RunLength > NarrowEnd)
                throw new InvalidOperationException("screen palette full: the 32-colour runs left no run of 16");
            if (_overflow || _next + RunLength >= Size)
            {
                if (!_overflow && _next + RunLength > Size)
                    throw new InvalidOperationException("screen palette full: more than 15 distinct 16-colour palettes");
                // The shared last run, rewritten for this palette.
                _overflow = true;
                _next = Size;
                for (int i = 0; i < RunLength; i++)
                    _colours[OverflowRun + i] = new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]);
                return OverflowRun;
            }
            b = _next;
            _next += RunLength;
            for (int i = 0; i < RunLength; i++)
                _colours[b + i] = new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]);
            _runs[key] = b;
            return b;
        }
    }

    /// <summary>
    /// A run of 16 of its own under <paramref name="name"/> (the same run for the same name), whose colours
    /// <see cref="SetRun"/> rewrites: for colours that change while shown (the Amiga intro's fades). Throws when all 15
    /// runs are taken.
    /// </summary>
    public int Reserve(string name)
    {
        lock (_sync)
        {
            var key = "reserved:" + name;
            if (_runs.TryGetValue(key, out int b))
                return b;
            if (_next + RunLength > NarrowEnd)
                throw new InvalidOperationException("screen palette full: more than 15 distinct 16-colour palettes");
            b = _next;
            _next += RunLength;
            _runs[key] = b;
            return b;
        }
    }

    /// <summary>Sets the 16 colours of a run from <see cref="Reserve"/> (16 RGB triplets).</summary>
    public void SetRun(int first, byte[] rgb)
    {
        if (rgb.Length < RunLength * 3)
            throw new ArgumentException("a palette of 16 RGB triplets expected", nameof(rgb));
        lock (_sync)
        {
            if (!_runs.Any(kv => kv.Value == first && kv.Key.StartsWith("reserved:", StringComparison.Ordinal)))
                throw new ArgumentException("not a reserved run", nameof(first));
            for (int i = 0; i < RunLength; i++)
                _colours[first + i] = new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]);
        }
    }

    /// <summary>
    /// The one run every five-plane picture of Gateway's shares for its own colours 16–31 (16 RGB triplets), rewritten at each draw: the game has a
    /// palette per encounter picture and the VGA card holds the last drawn one's (docs/re/gtsf-art.md section 2).
    /// </summary>
    public int PictureRun(byte[] rgb)
    {
        int run = Reserve("picture");
        SetRun(run, rgb);
        return run;
    }

    private static bool IsEga(byte[] rgb)
    {
        for (int i = 0; i < RunLength; i++)
            if (FrameTexture.Ega[i] != new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]))
                return false;
        return true;
    }
}

using Microsoft.Xna.Framework;

namespace GoldBox.Client;

/// <summary>
/// Palettes of 32 colours (Champions of Krynn's Amiga pictures, docs/re/cok-amiga-art.md section 4): each takes a run of 32,
/// from the top of the 256 colours down, so a drawer's "run start + pen" works as with 16. The game has some 60 of
/// them and few are on the screen at once: when the runs are taken, a new palette takes the one asked for longest ago (the
/// picture drawers ask at every draw). Runs whose pictures are kept with their indices moved (a fight's) are pinned.
/// </summary>
public sealed partial class ScreenPalette
{
    public const int WideLength = 32;

    /// <summary>Wide runs never go below this index: 16–63 stay for the 16-colour runs.</summary>
    public const int WideFloor = 64;

    private sealed class WideRun(int start)
    {
        public int Start { get; } = start;
        public string Key { get; set; } = "";
        public long Used { get; set; }
        public bool Pinned { get; set; }
    }

    private readonly List<WideRun> _wide = [];
    private long _wideClock;

    /// <summary>The first index the 16-colour runs may not reach.</summary>
    private int NarrowEnd => _wide.Count == 0 ? Size : _wide.Min(w => w.Start);

    /// <summary><see cref="Base"/> for a picture kept with its indices already moved: a run of 32 found or made here is never
    /// given to another palette.</summary>
    public int PinnedBase(byte[] rgb)
    {
        if (rgb.Length < WideLength * 3)
            return Base(rgb);
        lock (_sync)
            return Wide(rgb, pin: true);
    }

    /// <summary>Gives back every run but the reserved ones, when the caller makes every kept picture again (<see cref="Play.ClientArt"/>,
    /// Gateway's); the picture run stays ahead of the others, so that one is always there for the DOS pictures among the Amiga's.</summary>
    public void ForgetArt()
    {
        Reserve("picture");
        lock (_sync)
        {
            foreach (var key in _runs.Keys.Where(k => !k.StartsWith("reserved:", StringComparison.Ordinal)).ToList())
                _runs.Remove(key);
            _wide.Clear();
            _overflow = false;
            _next = _runs.Values.Max() + RunLength;
        }
    }

    private int Wide(byte[] rgb, bool pin)
    {
        var key = Convert.ToHexString(rgb, 0, WideLength * 3);
        var run = _wide.Find(w => w.Key == key);
        if (run is null)
        {
            int next = NarrowEnd - WideLength;
            if (next >= Math.Max(WideFloor, _next))
                _wide.Add(run = new WideRun(next));
            else
                run = _wide.Where(w => !w.Pinned).MinBy(w => w.Used)
                    ?? throw new InvalidOperationException("screen palette full: no run of 32 colours left");
            run.Key = key;
            for (int i = 0; i < WideLength; i++)
                _colours[run.Start + i] = new Color(rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2]);
        }
        run.Used = ++_wideClock;
        run.Pinned |= pin;
        return run.Start;
    }
}

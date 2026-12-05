using System.Diagnostics;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;

namespace GoldBox.Client.Play;

/// <summary>
/// The screen <see cref="CotabFireworks"/> draws on in the Client (Curse's closing fireworks over BIGPIC 122): a copy
/// of the rendered 320 × 200 screen taken once (<see cref="Capture"/>, by the explore screen's big-picture draw), read
/// and written by the burst routines on the game's worker thread, and the written pixels laid over every later frame
/// (<see cref="Overlay"/>). The program's waits become pauses: each Delay (the rocket's 15 ms steps), each spark step
/// (<see cref="CotabFireworks.SparkStepTime"/> [?]) and the empty passes between bursts (<see cref="CotabFireworks.PassTime"/>
/// [?]). A key pressed meanwhile is remembered and taken by the KeyPressed after the next burst, as the program polls only
/// there; any key ends the loop [?] (the Client's key answer carries no code, so an extended key's first 0 is not
/// modelled). The palette flash (1 ms) is not drawn [?].
/// </summary>
public sealed class CotabFireworksSurface(Func<PlayerRequest, object?> ask) : IFireworksScreen
{
    public const int Width = 320, Height = 200;

    private readonly byte[] _pixels = new byte[Width * Height];
    private readonly bool[] _written = new bool[Width * Height];
    private volatile bool _captured;
    private bool _keyWaiting;
    private TimeSpan _owed;

    /// <summary>The flush point of the empty passes: their time is paid in pauses of at least this.</summary>
    public static readonly TimeSpan PassFlush = TimeSpan.FromMilliseconds(50);

    public bool Captured => _captured;

    /// <summary>Takes the screen under the fireworks (once).</summary>
    public void Capture(IndexedFrame f)
    {
        if (_captured)
            return;
        for (int y = 0; y < Math.Min(Height, f.Height); y++)
            for (int x = 0; x < Math.Min(Width, f.Width); x++)
                _pixels[y * Width + x] = f[x, y];
        _captured = true;
    }

    /// <summary>Lays the pixels the fireworks wrote over <paramref name="f"/>.</summary>
    public void Overlay(IndexedFrame f)
    {
        if (!_captured)
            return;
        for (int y = 0; y < Math.Min(Height, f.Height); y++)
            for (int x = 0; x < Math.Min(Width, f.Width); x++)
                if (_written[y * Width + x])
                    f[x, y] = _pixels[y * Width + x];
    }

    /// <summary>Waits (on the worker) until the screen has been taken, at most a few frames.</summary>
    public void WaitForCapture()
    {
        for (int i = 0; i < 20 && !_captured; i++)
            ask(new DelayRequest(TimeSpan.FromMilliseconds(20)));
    }

    /// <summary>[?] Outside the screen the BIOS reads and writes elsewhere in video memory; here a read gives 0 and a write is dropped.</summary>
    public byte GetPixel(int x, int y) => x is >= 0 and < Width && y is >= 0 and < Height ? _pixels[y * Width + x] : (byte)0;

    public void PutPixel(int x, int y, byte colour)
    {
        if (x is < 0 or >= Width || y is < 0 or >= Height)
            return;
        _pixels[y * Width + x] = (byte)(colour & 0x0F); // EGA mode 0Dh keeps 4 bits (bit 7 would XOR; never set here)
        _written[y * Width + x] = true;
    }

    public void Palette(byte register, byte value) { }

    public void Delay(int milliseconds) => Owe(TimeSpan.FromMilliseconds(milliseconds), TimeSpan.Zero);

    public void Pass() => Owe(CotabFireworks.PassTime, PassFlush);

    public void SparkStep() => Owe(CotabFireworks.SparkStepTime, TimeSpan.Zero);

    public bool KeyPressed()
    {
        Pay();
        return _keyWaiting;
    }

    public byte ReadKey()
    {
        _keyWaiting = false;
        return 0x0D;
    }

    private void Owe(TimeSpan t, TimeSpan flush)
    {
        _owed += t;
        if (_owed > flush)
            Pay();
    }

    /// <summary>The time owed as pauses; a key during them is remembered (the pause then runs on to its end).</summary>
    private void Pay()
    {
        if (_owed <= TimeSpan.Zero)
            return;
        var clock = Stopwatch.StartNew();
        var total = _owed;
        _owed = TimeSpan.Zero;
        while (clock.Elapsed < total)
        {
            var left = total - clock.Elapsed;
            if (_keyWaiting)
            {
                ask(new DelayRequest(left) { Chained = true });
                break;
            }
            if (ask(new DelayRequest(left) { ReportInput = true, Chained = true }) is true)
                _keyWaiting = true;
            else
                break;
        }
    }
}

/// <summary>
/// The spirit's frames as the program leaves them: <c>tpov_0110:000a</c> with $4CFF ≠ 0 recolours the frame in place
/// on every draw (<see cref="CotabRecolour.Spirit"/>), so the red grows with each redraw of <c>tpov_00ac:0b79</c>'s loop.
/// The Client recolours once per frame it draws [?] (the program's count of redraws is its CPU's) from its own
/// generator [?] (the program's draws move RandSeed by a CPU-set amount). <see cref="Frozen"/>: the set is freed, the
/// last frame stays on the screen as it was.
/// </summary>
public sealed class CotabRecolouredPicture(int id, TurboPascalRandom random)
{
    private readonly Dictionary<int, byte[]> _frames = [];

    public int Id => id;

    public bool Frozen { get; set; }

    /// <summary>Frame <paramref name="frame"/> (<paramref name="p"/>, the composed DOS frame) recoloured once more.</summary>
    public DaxPicture Draw(int frame, DaxPicture p)
    {
        if (p.Items.Count == 0 || p.Width % 8 != 0)
            return p;
        lock (_frames)
        {
            if (!_frames.TryGetValue(frame, out var px))
                _frames[frame] = px = p.Items[0].ToArray();
            if (!Frozen)
                CotabRecolour.Spirit(px, p.Height, p.Width / 8, random);
            return DaxPicture.Create(p.Width, p.Height, p.X, p.Y, [px.ToArray()], delay: p.Delay);
        }
    }
}

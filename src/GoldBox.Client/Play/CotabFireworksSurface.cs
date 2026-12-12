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
/// (<see cref="Overlay"/>). The program's waits become pauses: each Delay (the rocket's 15 ms steps, the flash's 1 ms)
/// and the machine's time for the empty passes, the burst set-up, the spark steps and every pixel call
/// (<see cref="CotabFireworks.MachineTime"/>: the program's instruction counts at DOSBox-X's 3000 cycles). The pixel
/// calls' time is paid with the next Delay or step, so a frame shows the end of a step, never a half-drawn one (the
/// program's sparks are off the screen for part of each step). A key pressed meanwhile is remembered and taken by the
/// KeyPressed after the next burst, as the program polls only there. Every key ends the loop: ReadKey never answers
/// an extended key's 0 here, which in the program runs one more burst (an original bug: docs/re/original-bugs.md,
/// "An arrow key ends the fireworks a burst late"). The palette flash (1 ms) lasts one drawn frame (<see cref="Palette"/>).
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

    /// <summary>The most a pause's overrun takes off the next pauses (<see cref="Pay"/>).</summary>
    public static readonly TimeSpan MaxCredit = TimeSpan.FromMilliseconds(50);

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
        // The flash: one frame with the register's colour shown as the other, over the whole screen.
        if (System.Threading.Interlocked.Exchange(ref _flash, -1) is >= 0 and var flash)
        {
            byte from = (byte)(flash >> 8), to = (byte)flash;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    if (f[x, y] == from)
                        f[x, y] = to;
        }
    }

    /// <summary>Waits (on the worker) until the screen has been taken, at most a few frames.</summary>
    public void WaitForCapture()
    {
        for (int i = 0; i < 20 && !_captured; i++)
            ask(new DelayRequest(TimeSpan.FromMilliseconds(20)));
    }

    /// <summary>Outside the screen the BIOS would read and write elsewhere in video memory; here a read gives 0 and a
    /// write is dropped. Rule (b), unreachable: y stays on the screen (<c>InRange</c> gates the draws on
    /// 9..64 and a step moves y by at most 2), and x stays inside 0..319 (the
    /// rocket starts at x = 65 with vx 35..54 for 60 steps, about 130..166; the sparks' x speed, at most about ±103 / 32
    /// and losing 1 a step, moves them under 115 pixels).</summary>
    public byte GetPixel(int x, int y)
    {
        _owed += CotabFireworks.MachineTime(CotabFireworks.PixelCallInstructions);
        return x is >= 0 and < Width && y is >= 0 and < Height ? _pixels[y * Width + x] : (byte)0;
    }

    public void PutPixel(int x, int y, byte colour)
    {
        _owed += CotabFireworks.MachineTime(CotabFireworks.PixelCallInstructions);
        if (x is < 0 or >= Width || y is < 0 or >= Height)
            return;
        _pixels[y * Width + x] = (byte)(colour & 0x0F); // EGA mode 0Dh keeps 4 bits (bit 7 would XOR; never set here)
        _written[y * Width + x] = true;
    }

    /// <summary>
    /// The flash <c>:0068</c>: palette register <paramref name="register"/> shows another colour's value for the 1 ms
    /// Delay, then its own again. A picture shorter than a frame lasts one Client update (the s27 rule): a register
    /// set to another colour is kept for the next drawn frame (<see cref="Overlay"/>), whatever the call that puts it
    /// back. The value is the EGA register's (the mode's intensity bit 8 added to colours 8–15).
    /// </summary>
    public void Palette(byte register, byte value)
    {
        _owed += CotabFireworks.MachineTime(CotabFireworks.PixelCallInstructions);
        byte shown = (byte)(value >= 16 ? value - 8 : value);
        if (register < 16 && shown < 16 && shown != register)
            _flash = register << 8 | shown;
    }

    /// <summary>The flash waiting for its frame: register &lt;&lt; 8 | the colour shown, or −1.</summary>
    private volatile int _flash = -1;

    /// <summary>A flash is waiting to be drawn (tests).</summary>
    public bool FlashPending => _flash >= 0;

    public void Delay(int milliseconds) => Owe(TimeSpan.FromMilliseconds(milliseconds), TimeSpan.Zero);

    public void Pass() => Owe(CotabFireworks.MachineTime(CotabFireworks.PassInstructions), PassFlush);

    public void SetUp() => Owe(CotabFireworks.MachineTime(CotabFireworks.SetupInstructions), TimeSpan.Zero);

    public void SparkStep() => Owe(CotabFireworks.MachineTime(CotabFireworks.StepInstructions), TimeSpan.Zero);

    public bool KeyPressed()
    {
        Pay();
        return _keyWaiting;
    }

    /// <summary>Never 0: an extended key ends the loop as any other does (the program's extra burst is not kept).</summary>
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

    /// <summary>
    /// The time owed as pauses; a key during them is remembered (the pause then runs on to its end). A pause ends on
    /// one of the Client's frames, later than asked: what it ran over is taken off the next ones (<see cref="_owed"/>
    /// goes below zero), so the steps keep the program's pace on average instead of a whole frame each (s120: a spark
    /// step took two 60 Hz frames, a burst 3.30 s). No more than <see cref="MaxCredit"/> is carried, so a stall of the
    /// Client is not caught up in a rush.
    /// </summary>
    private void Pay()
    {
        if (_owed <= TimeSpan.Zero)
            return;
        var clock = Stopwatch.StartNew();
        var total = _owed;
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
        _owed = total - clock.Elapsed;
        if (_owed < -MaxCredit)
            _owed = -MaxCredit;
    }
}

/// <summary>
/// The spirit's frames as the program leaves them: <c>tpov_0110:000a</c> with $4CFF ≠ 0 recolours the frame in place
/// on every draw (<see cref="CotabRecolour.Spirit"/>), so the red grows with each redraw of <c>tpov_00ac:0b79</c>'s loop.
/// The Client recolours from its own generator (rule (b) machine artifact: the program's draws move RandSeed by a
/// CPU-set amount), once per
/// draw the program's loop made (<see cref="Stepped"/>, <see cref="NextDraw"/>): the end game's spirit and the menu
/// wait under a script's own $4CFF (<see cref="StartPasses"/>), a pass every <see cref="CotabEndGame.SpiritPassTime"/>;
/// without <see cref="Stepped"/> once per frame the Client draws. <see cref="Frozen"/>: $4CFF is cleared (the menu's key)
/// or the set is freed: no more recolours, each frame keeps the pixels its draws left (the recolour works in place),
/// and a later menu animates the set by its delays from where the passes left it (<see cref="TakeHandoff"/>).
/// </summary>
public sealed class CotabRecolouredPicture(int id, TurboPascalRandom random)
{
    private readonly Dictionary<int, byte[]> _frames = [];

    public int Id => id;

    public bool Frozen { get; set; }

    /// <summary>The frames are recoloured once per <see cref="NextDraw"/>, not once per frame the Client draws.</summary>
    public bool Stepped { get; init; }

    private int _draws;

    /// <summary>The program's loop draws the frame once more (set on the worker; the next Client frame shows it).</summary>
    public void NextDraw() => Interlocked.Increment(ref _draws);

    private static readonly System.Diagnostics.Stopwatch Wall = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>The clock of <see cref="StartPasses"/> (the tests set their own).</summary>
    public Func<TimeSpan> Now { get; set; } = () => Wall.Elapsed;

    private TimeSpan? _pass;
    private TimeSpan _passesFrom;
    private long _passes;

    /// <summary>
    /// The menu wait <c>tpov_0104:03d8</c> opened with $4CFF ≠ 0: every pass of its loop draws the frame through the
    /// recolour (<c>:0522</c>–<c>:054b</c>), and a pass is as long as that draw, <paramref name="pass"/> (DOSBox-X at
    /// 3000 cycles, s125, script 51's PIC 55: a redder picture every 0.82–0.83 s, the first one a pass after the menu
    /// line). One <see cref="NextDraw"/> per pass from now on, until <see cref="Frozen"/>. A second call changes
    /// nothing.
    /// </summary>
    public void StartPasses(TimeSpan pass)
    {
        if (_pass is not null || pass <= TimeSpan.Zero)
            return;
        _passesFrom = Now();
        _passes = 0;
        _pass = pass;
    }

    private readonly Dictionary<int, int> _owed = [];
    private int _passFrame, _nextFrame;

    /// <summary>
    /// The frame the menu wait's passes show, or null (no passes running: the caller's own frame). A pass draws frame
    /// DS:7247 through the recolour and then steps it, wrapping (<c>tpov_0104:0522</c>–<c>:05ac</c>: under $4CFF the
    /// step is taken on every pass, not by the frame's delay), so a set of <paramref name="frames"/> frames shows
    /// one frame a pass, each recoloured only on its own passes. DOSBox-X s127 (PIC 10's three frames under a test
    /// script's $4CFF, 3000 cycles): PICTURE's draw frame 1 (3268 light red), then every 0.82 s frame 1 again (4168),
    /// 2 (3241), 3 (3257), 1 (4885), 2 (4210), 3 (4231), 1 (5480) …
    /// </summary>
    public int? PassFrame(int frames)
    {
        lock (_frames)
        {
            if (!Stepped || _pass is not { } pass || frames < 1 || Frozen)
                return null;
            {
                long due = (Now() - _passesFrom).Ticks / pass.Ticks;
                for (long n = Math.Min(due - _passes, 1000); n > 0; n--)
                {
                    _passFrame = _nextFrame % frames;
                    _owed[_passFrame] = _owed.GetValueOrDefault(_passFrame) + 1;
                    _nextFrame = (_passFrame + 1) % frames;
                }
                _passes = Math.Max(due, _passes);
            }
            return _passFrame;
        }
    }

    private bool _handedOff;

    /// <summary>
    /// Once, after <see cref="Frozen"/> ends a menu wait whose passes ran: the frame the last pass drew (still on the
    /// screen) and the set's index DS:7247, already stepped past it (<c>tpov_0104:058a</c> steps on every pass under
    /// $4CFF). The program keeps one index for both ways of stepping, so a later menu, with $4CFF = 0, draws frame
    /// <c>Next</c> on its first pass and goes on by the frames' delays, each frame with the red its own passes gave it
    /// and no more (DOSBox-X s137, PIC 10's three frames: 5926, 5958, 6455 light red pixels, the same on every turn
    /// round, 0.20–0.24 s apart, the first 0.04 s after the second menu opened). Null otherwise.
    /// </summary>
    public (int Shown, int Next)? TakeHandoff()
    {
        lock (_frames)
        {
            if (!Frozen || _pass is null || _handedOff)
                return null;
            _handedOff = true;
            return (_passFrame, _nextFrame);
        }
    }

    /// <summary>Frame <paramref name="frame"/> (<paramref name="p"/>, the composed DOS frame) recoloured once more
    /// (<see cref="Stepped"/>: once for each draw asked since the last one, or as it stands).</summary>
    public DaxPicture Draw(int frame, DaxPicture p)
    {
        if (p.Items.Count == 0 || p.Width % 8 != 0)
            return p;
        lock (_frames)
        {
            if (!_frames.TryGetValue(frame, out var px))
                _frames[frame] = px = p.Items[0].ToArray();
            int passes = 0;
            if (Stepped && _pass is not null)
            {
                PassFrame(1); // a caller that did not ask for the passes' frame: every pass is this frame's
                _owed.Remove(frame, out passes);
            }
            for (int n = Stepped ? Interlocked.Exchange(ref _draws, 0) + passes : Frozen ? 0 : 1; n > 0; n--)
                CotabRecolour.Spirit(px, p.Height, p.Width / 8, random);
            return DaxPicture.Create(p.Width, p.Height, p.X, p.Y, [px.ToArray()], delay: p.Delay);
        }
    }
}

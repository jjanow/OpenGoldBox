using System.Text;

namespace GoldBox.Core.Game;

/// <summary>The commands of a VACE script (<c>.ACF</c>; docs/re/pod-vace.md section 2): the play loop's opcodes
/// (PoD vace:1f64, table vace:27f3).</summary>
public enum PodVaceOp
{
    Rate = 0,
    End = 1,
    Palette = 2,
    Frame = 3,
    Sequence = 5,
    Song = 8,
    SongStart = 9,
    SongStop = 10,
    FadeClear = 11,
    Nop = 12,
    KeysEnd = 13,
    KeysIgnored = 14,
}

/// <summary>One ACF record: its offset in the file, the opcode and the payload words (little-endian).</summary>
public sealed record PodVaceCommand(int Offset, int Op, ushort[] Words)
{
    public PodVaceOp Kind => (PodVaceOp)Op;
    private int Word(int i) => i < Words.Length ? Words[i] : 0;

    /// <summary>Op 0: the frame rate word (the delay is 3Eh or 105h ticks / rate, PoD vace:225a).</summary>
    public int Rate => Word(0);

    /// <summary>Op 2: the DAC index and its 6-bit red, green, blue (PoD vace:2289).</summary>
    public int PaletteIndex => Word(0) >> 8;
    public byte Red => (byte)(Word(0) & 0xFF);
    public byte Green => (byte)(Word(1) >> 8);
    public byte Blue => (byte)(Word(1) & 0xFF);

    /// <summary>Op 5: the sequence's number, frame count and byte size (the pre-pass, PoD vace:1d60).</summary>
    public int SequenceNumber => Word(0);
    public int SequenceFrames => Word(1);
    public int SequenceBytes => Word(2);

    /// <summary>Op 8: the song number (the first word's high byte) and the song file (each name word high byte first,
    /// spaces trimmed; <c>P1</c> = <c>P1.SMS</c>; PoD vace:1fec).</summary>
    public int SongNumber => Word(0) >> 8;
    public string SongFile
    {
        get
        {
            var sb = new StringBuilder();
            for (int i = 1; i < Words.Length; i++)
                sb.Append((char)(Words[i] >> 8)).Append((char)(Words[i] & 0xFF));
            return sb.ToString().TrimEnd(' ', '\0');
        }
    }
}

/// <summary>A VACE bitmap file's frames (GoldBox.Data's <c>PodVaceBitmaps</c>): each draws its spans over a 320 x 200
/// screen of colour indices (PoD vgadrv:6733).</summary>
public interface IPodVaceFrames
{
    int FrameCount { get; }
    void Draw(int frame, Span<byte> screen);
}


/// <summary>What a <see cref="PodVaceEvent"/> does.</summary>
public enum PodVaceEventKind
{
    /// <summary>Op 2: one DAC entry and VACE's palette table (index, RGB).</summary>
    Palette,
    /// <summary>Op 2 after an op 11: the whole table sent to the DAC again (PoD vace:2289).</summary>
    PaletteReload,
    /// <summary>Op 3: frame <see cref="PodVaceEvent.Value"/> drawn.</summary>
    Frame,
    /// <summary>One step of op 11's fade: the DAC entries <see cref="PodVaceEvent.Indices"/> set to <see cref="PodVaceEvent.Rgb"/>.</summary>
    FadeStep,
    /// <summary>Op 11's clear: the screen filled with colour 0 (PoD vgadrv:41af).</summary>
    Clear,
    /// <summary>Op 9: the song (op 8's) starts; only with sound on.</summary>
    SongStart,
    /// <summary>Op 10 or the end: the song stops; only with sound on.</summary>
    SongStop,
    /// <summary>Op 13 (Value 1) / op 14 (Value 0): a key ends the animation or is ignored.</summary>
    Keys,
    /// <summary>Op 1: VACE ends.</summary>
    End,
}

/// <summary>One timed step of a VACE animation, at <see cref="Time"/> seconds from the script's start.</summary>
public sealed record PodVaceEvent(double Time, PodVaceEventKind Kind, int Value = 0, byte R = 0, byte G = 0, byte B = 0)
{
    public int[]? Indices { get; init; }
    public byte[]? Rgb { get; init; }
}

/// <summary>
/// Pools of Darkness's introduction and ending as VACE plays them (docs/re/pod-vace.md; PoD VACE.EXE's play loop
/// vace:1f64 with VGA.DRV): the script's commands laid out in time, the screen (320 × 200 colour indices) and the DAC
/// (256 × 6-bit RGB) at any moment.
/// <para>
/// Timing (pod-vace.md section 4): ticks of VACE's INT 8 counter (PoD vace:30a1) at 1,193,182 / 65,536 Hz with sound off
/// or / 16,384 with sound on (the music driver's PIT divisor 4000h); op 0's delay is 3Eh or 105h ticks / rate. The
/// first frame is drawn at once; every later frame when the tick count reaches the last draw's count + delay (PoD
/// vace:23c8); after the last sequence's last frame one more delay passes (PoD vace:2652). Op 11 waits the same way,
/// then fades (PoD vgadrv:4944: a retrace, the used colours' read with a retrace before each list position i with i
/// mod 32 &lt; 16, then M steps of one retrace each, M the largest 6-bit distance to colour 0's value) and clears.
/// Mode 13h retraces at 25,175,000 / (800 × 449) Hz. The tick phase against the script's start is set to 0 (VACE
/// installs its counter before it reads the files: a load-time machine artifact). DOSBox-X at 100,000 cycles shows
/// every frame of INTRO within one 70 Hz frame of this model (pod-vace.md section 6); the streaming delays of slower
/// machines are left out ((b) machine artifact).
/// </para>
/// <para>
/// Keys (PoD vace:2829): with op 13 in force a key ends the animation at the next check (the play loop's top and the
/// waits); a key pressed while op 14 holds stays in the BIOS buffer and ends the animation as soon as op 13 comes.
/// </para>
/// </summary>
public sealed class PodVacePlayer
{
    public const double PitHz = 1_193_182.0;
    /// <summary>Mode 13h's vertical refresh: 25.175 MHz / (800 × 449).</summary>
    public const double RetraceHz = 25_175_000.0 / (800 * 449);

    /// <summary>The tick rate of VACE's counter.</summary>
    public static double TickHz(bool sound) => PitHz / (sound ? 16384 : 65536);

    /// <summary>Op 0's delay in ticks (PoD vace:225a; a rate of 0 would divide by zero in VACE and is taken as 1).</summary>
    public static int DelayTicks(int rate, bool sound) => (sound ? 0x105 : 0x3E) / Math.Max(rate, 1);

    private readonly IPodVaceFrames _bitmaps;
    private readonly List<PodVaceEvent> _events = [];
    private readonly byte[] _table = new byte[768];
    private int _next;
    private bool _pendingKey;
    private readonly double _phase;

    public bool Sound { get; }
    public IReadOnlyList<PodVaceEvent> Events => _events;
    /// <summary>The screen: 320 × 200 colour indices.</summary>
    public byte[] Screen { get; } = new byte[320 * 200];
    /// <summary>The DAC: 256 × (R, G, B) 6-bit levels.</summary>
    public byte[] Palette { get; } = new byte[768];
    public double Time { get; private set; }
    public bool Done { get; private set; }
    /// <summary>Op 13 in force: a key ends the animation.</summary>
    public bool KeysEnd { get; private set; }
    /// <summary>The song playing (op 8's number) or null; only with sound on.</summary>
    public int? SongPlaying { get; private set; }
    /// <summary>Op 8's song file and number (P1 / P3: MUSIC.DAX blocks 1 / 3).</summary>
    public (string File, int Number)? Song { get; }
    /// <summary>When the script ends (op 1), in seconds.</summary>
    public double Length { get; }

    /// <param name="tickPhase">Seconds from the counter's last tick to the first frame (0: on a tick; the machine's in
    /// VACE, a load-time artifact).</param>
    public PodVacePlayer(IReadOnlyList<PodVaceCommand> script, IPodVaceFrames bitmaps, bool sound, double tickPhase = 0)
    {
        _bitmaps = bitmaps;
        Sound = sound;
        _phase = tickPhase;
        Song = SongOf(script);
        Length = Build(script);
    }

    /// <summary>The pre-pass's sequences (PoD vace:1d60: op 5 records before the first op 1), in order: (frames, bytes).</summary>
    public static IReadOnlyList<(int Frames, int Bytes)> Sequences(IEnumerable<PodVaceCommand> script)
    {
        var r = new List<(int, int)>();
        foreach (var c in script)
        {
            if (c.Kind == PodVaceOp.End)
                break;
            if (c.Kind == PodVaceOp.Sequence)
                r.Add((c.SequenceFrames, c.SequenceBytes));
        }
        return r;
    }

    /// <summary>Op 8's song: (file, number), or null.</summary>
    public static (string File, int Number)? SongOf(IEnumerable<PodVaceCommand> script) =>
        script.FirstOrDefault(c => c.Kind == PodVaceOp.Song) is { } s ? (s.SongFile, s.SongNumber) : null;

    private double Build(IReadOnlyList<PodVaceCommand> script)
    {
        double tick = 1 / TickHz(Sound);
        var seqs = Sequences(script);
        int total = seqs.Sum(s => s.Frames), lastFrame = total - 1;
        var pal = new byte[768];
        var dac = new byte[768];
        var scr = new byte[Screen.Length];
        bool reload = false;
        double t = 0;
        long last = 0;
        int delay = 0, frame = 0;
        long TickAt(double s) => (long)Math.Floor((s + _phase) / tick + 1e-9);
        double TickTime(long k) => k * tick - _phase;
        double Retrace(double s) => (Math.Floor(s * RetraceHz + 1e-9) + 1) / RetraceHz;

        foreach (var c in script)
        {
            switch (c.Kind)
            {
                case PodVaceOp.Rate:
                    delay = DelayTicks(c.Rate, Sound);
                    break;
                case PodVaceOp.Palette:
                    if (reload)
                    {
                        Array.Copy(pal, dac, 768);
                        _events.Add(new PodVaceEvent(t, PodVaceEventKind.PaletteReload));
                        reload = false;
                    }
                    pal[3 * c.PaletteIndex] = dac[3 * c.PaletteIndex] = c.Red;
                    pal[3 * c.PaletteIndex + 1] = dac[3 * c.PaletteIndex + 1] = c.Green;
                    pal[3 * c.PaletteIndex + 2] = dac[3 * c.PaletteIndex + 2] = c.Blue;
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.Palette, c.PaletteIndex, c.Red, c.Green, c.Blue));
                    break;
                case PodVaceOp.Frame:
                    if (frame > lastFrame || frame >= _bitmaps.FrameCount)
                        break;
                    if (frame > 0)
                        t = Math.Max(t, TickTime(last + delay));
                    last = TickAt(t);
                    _bitmaps.Draw(frame, scr);
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.Frame, frame));
                    if (frame == lastFrame)
                        t = Math.Max(t, TickTime(last + delay));
                    frame++;
                    break;
                case PodVaceOp.FadeClear:
                    t = Math.Max(t, TickTime(last + delay));
                    t = Fade(t, scr, dac, Retrace);
                    Array.Clear(scr);
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.Clear));
                    reload = true;
                    break;
                case PodVaceOp.SongStart:
                    if (Sound && Song is { } s)
                        _events.Add(new PodVaceEvent(t, PodVaceEventKind.SongStart, s.Number));
                    break;
                case PodVaceOp.SongStop:
                    if (Sound)
                        _events.Add(new PodVaceEvent(t, PodVaceEventKind.SongStop));
                    break;
                case PodVaceOp.KeysEnd:
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.Keys, 1));
                    break;
                case PodVaceOp.KeysIgnored:
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.Keys, 0));
                    break;
                case PodVaceOp.End:
                    if (Sound)
                        _events.Add(new PodVaceEvent(t, PodVaceEventKind.SongStop));
                    _events.Add(new PodVaceEvent(t, PodVaceEventKind.End));
                    return t;
            }
        }
        _events.Add(new PodVaceEvent(t, PodVaceEventKind.End));
        return t;
    }

    /// <summary>PoD vgadrv:4944 on window 0 toward colour 0: the steps as events; returns when the last is written.</summary>
    private double Fade(double t, byte[] scr, byte[] dac, Func<double, double> retrace)
    {
        var used = new bool[256];
        foreach (var v in scr)
            used[v] = true;
        var list = Enumerable.Range(0, 256).Reverse().Where(i => used[i]).ToArray(); // highest first (vgadrv:4a7b)
        if (list.Length == 0)
            return t;
        t = retrace(t); // vgadrv:4aa0
        for (int i = list.Length - 1; i >= 0; i--)
            if (i % 32 < 16) // vgadrv:4ab2: and si, 20h on the word offset
                t = retrace(t);
        int n = list.Length * 3;
        var cur = new int[n];
        var d = new int[n];
        var sign = new int[n];
        int m = 0;
        for (int k = 0; k < list.Length; k++)
            for (int j = 0; j < 3; j++)
            {
                int i = 3 * k + j, v = dac[3 * list[k] + j], target = dac[j];
                cur[i] = v;
                d[i] = Math.Abs(v - target);
                sign[i] = v > target ? -1 : 1;
                m = Math.Max(m, d[i]);
            }
        var acc = Enumerable.Repeat(m >> 1, n).ToArray();
        for (int step = 0; step < m; step++)
        {
            for (int i = 0; i < n; i++)
            {
                int a = acc[i] + d[i];
                if (a > m)
                {
                    a -= m;
                    cur[i] += sign[i];
                }
                acc[i] = a;
            }
            t = retrace(t);
            var rgb = new byte[n];
            for (int i = 0; i < n; i++)
                rgb[i] = (byte)cur[i];
            for (int k = 0; k < list.Length; k++)
                for (int j = 0; j < 3; j++)
                    dac[3 * list[k] + j] = rgb[3 * k + j];
            _events.Add(new PodVaceEvent(t, PodVaceEventKind.FadeStep) { Indices = list, Rgb = rgb });
        }
        return t;
    }

    /// <summary>Plays the events up to <see cref="Time"/> + <paramref name="seconds"/>.</summary>
    public void Advance(double seconds)
    {
        if (Done)
            return;
        Time += seconds;
        while (!Done && _next < _events.Count && _events[_next].Time <= Time + 1e-9)
            Apply(_events[_next++]);
    }

    /// <summary>A key: ends the animation if op 13 is in force, else waits in the BIOS buffer (PoD vace:2829).</summary>
    public void Key()
    {
        if (KeysEnd)
            Finish();
        else
            _pendingKey = true;
    }

    private void Finish()
    {
        Done = true;
        SongPlaying = null;
    }

    private void Apply(PodVaceEvent e)
    {
        switch (e.Kind)
        {
            case PodVaceEventKind.Palette:
                _table[3 * e.Value] = Palette[3 * e.Value] = e.R;
                _table[3 * e.Value + 1] = Palette[3 * e.Value + 1] = e.G;
                _table[3 * e.Value + 2] = Palette[3 * e.Value + 2] = e.B;
                break;
            case PodVaceEventKind.PaletteReload:
                Array.Copy(_table, Palette, 768);
                break;
            case PodVaceEventKind.Frame:
                _bitmaps.Draw(e.Value, Screen);
                break;
            case PodVaceEventKind.FadeStep:
                for (int k = 0; k < e.Indices!.Length; k++)
                    for (int j = 0; j < 3; j++)
                        Palette[3 * e.Indices[k] + j] = e.Rgb![3 * k + j];
                break;
            case PodVaceEventKind.Clear:
                Array.Clear(Screen);
                break;
            case PodVaceEventKind.SongStart:
                SongPlaying = e.Value;
                break;
            case PodVaceEventKind.SongStop:
                SongPlaying = null;
                break;
            case PodVaceEventKind.Keys:
                KeysEnd = e.Value != 0;
                if (KeysEnd && _pendingKey)
                    Finish();
                break;
            case PodVaceEventKind.End:
                Finish();
                break;
        }
    }
}

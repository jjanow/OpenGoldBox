namespace GoldBox.Core.Sound;

/// <summary>The device of a MIDI.DAX driver, numbered as CoK's sound byte DS:577A (the block is the number + 1).</summary>
public enum CokMusicDevice
{
    /// <summary>The Creative Music System: two SAA1099 at 220h-223h.</summary>
    Cms = 0,
    /// <summary>The Roland LAPC / MT-32 behind an MPU-401 at 330h / 331h. Ported and checked, not rendered (no synth).</summary>
    Roland = 1,
    /// <summary>The AdLib's OPL2 at 388h (index and data both written through DX = 388h / 389h).</summary>
    AdLib = 2,
    /// <summary>The Tandy 1000's SN76489 at C0h.</summary>
    Tandy = 3,
    /// <summary>The PC speaker: PIT channel 2 behind port 61h.</summary>
    Speaker = 4,
}

/// <summary>
/// Champions of Krynn's title music as the importer keeps it (docs/re/sound.md section 13): SOUND.DAX's song and
/// MIDI.DAX's driver blocks, each as it is. A driver block holds its tables (pitches, instruments, envelopes) and its
/// working bytes; the port (<see cref="CokMusicDriver"/>) reads and writes a copy of it at the driver's own offsets.
/// Nothing of the blocks is in the engine source.
/// </summary>
/// <param name="TimerDivisor">PIT channel 0's divisor while the song plays (5555h: 54.6 Hz, one driver tick each).</param>
public sealed record CokMusicImage(byte[] Song, IReadOnlyDictionary<CokMusicDevice, byte[]> Drivers, int TimerDivisor)
{
    // Each v1.2 block's size and the targets of its first three jumps (dispatcher, start, stop): the port's offsets hold
    // for these blocks only, so any other block is refused.
    private static readonly Dictionary<CokMusicDevice, (int Bytes, int Entry, int Start, int Stop)> Known = new()
    {
        [CokMusicDevice.Cms] = (2045, 0x2CE, 0x2E9, 0x3E3),
        [CokMusicDevice.Roland] = (889, 0xB4, 0xCF, 0x134),
        [CokMusicDevice.AdLib] = (2151, 0x35B, 0x376, 0x3E3),
        [CokMusicDevice.Tandy] = (1617, 0x203, 0x21E, 0x292),
        [CokMusicDevice.Speaker] = (1066, 0x120, 0x13B, 0x19D),
    };

    public double TickHz => PcSoundDriverImage.PitHz / (TimerDivisor == 0 ? 65536 : TimerDivisor);

    /// <summary>Whether <paramref name="device"/>'s driver is there and is the block the port was read from.</summary>
    public bool Has(CokMusicDevice device) => Drivers.TryGetValue(device, out var b) && Known.TryGetValue(device, out var k)
        && b.Length == k.Bytes && Target(b, 0) == k.Entry && Target(b, 1) == k.Start && Target(b, 2) == k.Stop;

    private static int Target(byte[] b, int slot) =>
        b[3 * slot] == 0xE9 ? (3 * slot + 3 + (b[3 * slot + 1] | b[3 * slot + 2] << 8)) & 0xFFFF : -1;
}

/// <summary>
/// One MIDI.DAX driver, ported from its code (docs/re/sound.md section 13.3): <see cref="Start"/> (AH = 1),
/// <see cref="Stop"/> (AH = 2) and <see cref="Tick"/> (AH = 0, once per timer interrupt). It works on a copy of the
/// driver block, so its state sits at the driver's own offsets (named in each routine), and writes the ports in the
/// driver's order. The delays between writes are machine time and left out. Not thread-safe.
/// </summary>
public abstract class CokMusicDriver
{
    protected const byte SongEnd = 0xFC, SongLoop = 0x80;
    protected const int RhythmChannel = 9;
    private readonly ISoundPorts _ports;
    private readonly byte[] _song;
    /// <summary>The driver block (its data segment: DS = CS).</summary>
    protected readonly byte[] M;

    protected CokMusicDriver(byte[] driver, byte[] song, ISoundPorts ports)
    {
        M = (byte[])driver.Clone();
        _song = song;
        _ports = ports;
    }

    public static CokMusicDriver Create(CokMusicImage image, CokMusicDevice device, ISoundPorts ports)
    {
        if (!image.Has(device))
            throw new ArgumentException($"the module has no {device} music driver", nameof(device));
        var d = image.Drivers[device];
        return device switch
        {
            CokMusicDevice.Cms => new CokCmsDriver(d, image.Song, ports),
            CokMusicDevice.Roland => new CokRolandDriver(d, image.Song, ports),
            CokMusicDevice.AdLib => new CokAdLibDriver(d, image.Song, ports),
            CokMusicDevice.Tandy => new CokTandyDriver(d, image.Song, ports),
            _ => new CokSpeakerDriver(d, image.Song, ports),
        };
    }

    /// <summary>Function 1: the song from its start word, the device reset.</summary>
    public abstract void Start();

    /// <summary>Function 2 (the program's Stop).</summary>
    public abstract void Stop();

    /// <summary>Function 0, once per timer interrupt.</summary>
    public abstract void Tick();

    /// <summary>The song's segment (CX at the start, wherever DOS loaded it). The C/MS driver keeps it at 12h, among the bytes a
    /// voice with a vibrato but no note yet reads as its steps; 0 here, the oracle's value in its test.</summary>
    public int SongSegment { get; set; }

    /// <summary>The driver's playing flag.</summary>
    public abstract bool Playing { get; }

    protected void Out(int port, int value) => _ports.Out(port, (byte)value);
    protected int In(int port) => _ports.In(port);
    /// <summary>A song byte (ES:offset); 0 past its end.</summary>
    protected int S(int at) => (at &= 0xFFFF) < _song.Length ? _song[at] : 0;
    protected int SongStart => S(0) | S(1) << 8;
    protected int B(int at) => (at &= 0xFFFF) < M.Length ? M[at] : 0;
    protected void B(int at, int value)
    {
        if ((at &= 0xFFFF) < M.Length)
            M[at] = (byte)value;
    }
    protected int W(int at) => B(at) | B(at + 1) << 8;
    protected void W(int at, int value)
    {
        B(at, value);
        B(at + 1, value >> 8);
    }
}

/// <summary>
/// The event loop four of the drivers share (all but the Roland's): the delay byte, running status, the events C0 (program),
/// 90 (note on; velocity 0 = off), 80 (note off), E0 (pitch bend) and the end mark; other events' data is skipped.
/// </summary>
public abstract class CokNoteDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokMusicDriver(driver, song, ports)
{
    private int _at, _loop, _delay, _status;
    private bool _skip, _two; // a running event is skipped / has two data bytes
    private bool _playing;

    protected int Channel { get; private set; }
    public sealed override bool Playing => _playing;

    protected void StartSong()
    {
        _at = _loop = SongStart;
        _delay = 0;
        _playing = true;
    }

    protected void StopSong() => _playing = false;

    /// <summary>E0 with its two data bytes; true: a running E0 after it is skipped (the drivers that ignore it).</summary>
    protected virtual bool Bend(int low, int high) => true;
    protected abstract void Program(int program);
    protected abstract void NoteOn(int note, int velocity);
    protected abstract void NoteOff(int note);
    /// <summary>The end mark without the loop byte.</summary>
    protected virtual void Ended() { }
    /// <summary>Before the delay is counted (every tick while playing).</summary>
    protected virtual void Before() { }
    /// <summary>After the events (every tick while playing, not on the end mark's).</summary>
    protected virtual void After() { }

    public sealed override void Tick()
    {
        if (!_playing)
            return;
        Before();
        if (_delay != 0)
            _delay--;
        else if (!Events())
            return;
        After();
    }

    private bool Events()
    {
        for (int guard = 0; guard < 0x10000; guard++) // a list with no delay at all would hang the program
        {
            int x = S(_at++);
            bool skipped = false;
            if ((x & 0x80) == 0)
            {
                _at--;
                if (_skip)
                {
                    _at += _two ? 2 : 1;
                    skipped = true;
                }
            }
            else if (x == SongEnd)
            {
                if (S(_at++) == SongLoop)
                {
                    _at = _loop;
                    continue;
                }
                _playing = false;
                Ended();
                return false;
            }
            else
            {
                Channel = x & 0xF;
                _status = x & 0xF0;
            }
            if (!skipped)
                Event();
            int d = S(_at++);
            if (d != 0)
            {
                _delay = d - 1;
                return true;
            }
        }
        _playing = false;
        return false;
    }

    private void Event()
    {
        _two = true;
        switch (_status)
        {
            case 0xE0:
                if (Bend(S(_at), S(_at + 1)))
                    _skip = true;
                _at += 2;
                break;
            case 0xC0:
                _skip = _two = false;
                Program(S(_at++));
                break;
            case 0x90:
            case 0x80:
                _skip = false;
                int note = S(_at), velocity = S(_at + 1);
                _at += 2;
                if (_status == 0x90 && velocity != 0)
                    NoteOn(note, velocity);
                else
                    NoteOff(note);
                break;
            default:
                _skip = true;
                _at += 2;
                break;
        }
    }

    /// <summary>The 14-bit bend as the AdLib and Tandy drivers put it together (2000h = none).</summary>
    protected static int BendWord(int low, int high) => (high >> 1) << 8 | low | ((high & 1) != 0 ? 0x80 : 0);

    /// <summary>The voice of the channel whose note has run longest (its counter above 0), or -1.</summary>
    protected int Oldest(int voices, int channels, int counters)
    {
        int best = 0, at = -1;
        for (int v = 0; v < voices; v++)
            if (B(channels + v) == Channel && best < W(counters + 2 * v))
            {
                best = W(counters + 2 * v);
                at = v;
            }
        return at;
    }
}

/// <summary>MIDI.DAX block 5, the PC speaker: one voice on the header's channel 4Bh, transposed by 4Ch; a note off of any
/// note on it silences. Channel 15's notes 0 and 1 are two sound effects of the driver's own (CoK's song has none).</summary>
public sealed class CokSpeakerDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokNoteDriver(driver, song, ports)
{
    public override void Start()
    {
        StartSong();
        B(0xD8, S(0x4B));
        B(0xD9, S(0x4C));
        Out(0x61, In(0x61) | 3);
        Out(0x61, In(0x61) & 0xFC);
        Out(0x43, 0xB6);
        Count(1);
        B(0xED, 0);
    }

    public override void Stop()
    {
        StopSong();
        Out(0x61, In(0x61) & 0xFC);
        B(0xED, 0);
    }

    protected override void Ended() => Stop();
    protected override void Program(int program) { }

    private void Count(int n)
    {
        Out(0x42, n);
        Out(0x42, n >> 8);
    }

    protected override void NoteOn(int note, int velocity)
    {
        if (Channel == 0xF)
        {
            if (note <= 1)
                Effect(note == 0 ? 0x108 : 0x111);
            return;
        }
        if (Channel != B(0xD8))
            return;
        int n = W(0x18 + ((note + B(0xD9)) << 1 & 0xFF));
        Out(0x61, In(0x61) | 3);
        Count(n);
    }

    protected override void NoteOff(int note)
    {
        if (Channel == B(0xD8))
            Out(0x61, In(0x61) & 0xFC);
    }

    // 3E8: an effect's script started.
    private void Effect(int script)
    {
        W(0xFA, script);
        W(0xFC, script);
        B(0xEF, 0);
        B(0xF1, 0);
        Out(0x61, In(0x61) | 3);
        Out(0x43, 0xB6);
        Count(1);
        B(0xED, 1);
    }

    // 31E: the running effect's step: 81 repeat, 82 noise, 83 slide, 84 end, 87 again.
    protected override void After()
    {
        if (B(0xED) != 1)
            return;
        if (B(0xEF) != 0)
        {
            if (B(0xEE) == 0)
                W(0xF6, W(0xF6) + W(0xF8));
            B(0xEF, B(0xEF) - 1);
            Count(B(0xEE) == 0 ? W(0xF6) : Random() & W(0xFE));
            return;
        }
        if (B(0xF1) != 0)
        {
            B(0xF1, B(0xF1) - 1);
            W(0xF6, W(0xF4));
            B(0xEF, B(0xF0));
            Count(W(0xF6));
            return;
        }
        int si = W(0xFC);
        B(0xEE, 0);
        for (int guard = 0; guard < 0x1000; guard++)
            switch (B(si++))
            {
                case 0x84:
                    Out(0x61, In(0x61) & 0xFC);
                    B(0xED, 0);
                    return;
                case 0x83:
                    B(0xEF, B(si));
                    B(0xF0, B(si));
                    W(0xF4, W(si + 1));
                    W(0xF6, W(si + 1));
                    W(0xF8, W(si + 3));
                    W(0xFC, si + 5);
                    Count(W(0xF6));
                    return;
                case 0x82:
                    B(0xEE, 1);
                    B(0xEF, B(si));
                    B(0xF0, B(si));
                    W(0xFE, W(si + 1));
                    W(0xFC, si + 3);
                    Count(W(0xF6));
                    return;
                case 0x81:
                    B(0xF1, B(si++));
                    break;
                case 0x87:
                    si = W(0xFA);
                    break;
            }
    }

    // 40F: the driver's own shift register (seed 6115h in the block).
    private int Random()
    {
        int lo = B(0x104), a = lo >> 2;
        int borrow = (lo & 2) != 0 ? 0 : 1; // the second shift's carry, complemented
        a = (a - lo - borrow) & 0xFF;
        int carry = a & 1, hi = B(0x105);
        B(0x105, hi << 1 | carry);
        carry = hi >> 7;
        B(0x104, lo >> 1 | carry << 7);
        return W(0x104);
    }
}

/// <summary>MIDI.DAX block 4, the Tandy: four voices (three tones and the noise), each an instrument's volume envelope and
/// vibrato; the header's channels 43h and transposes 47h. Channel 9: notes 24h and 26h on the noise voice.</summary>
public sealed class CokTandyDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokNoteDriver(driver, song, ports)
{
    private const int Voices = 4;
    private const int Channels = 0x18A, Transpose = 0x18E, On = 0x192, Note = 0x196, Speed = 0x19A, Left = 0x19E,
        Active = 0x1A2, First = 0x1A6, Level = 0x1AA, Bent = 0x1AE, Envelope = 0x1B2, EnvelopeAt = 0x1BA, Depth = 0x1C2,
        VibratoAt = 0x1C6, Vibrato = 0x1CE, Period = 0x1D6, ToneBits = 0x1DE, LevelBits = 0x1E2, Age = 0x1E6;
    private int _bend;
    private int _bh; // BH as the note events leave it: the noise voice's period word takes it as its high byte

    private void Silence()
    {
        Out(0xC0, 0x9F);
        Out(0xC0, 0xBF);
        Out(0xC0, 0xDF);
        Out(0xC0, 0xFF);
    }

    public override void Start()
    {
        for (int i = 0; i < 8; i++) // the four channels and the four transposes after them
            B(Channels + i, S(0x43 + i));
        for (int v = 0; v < Voices; v++)
        {
            B(On + v, 0);
            B(Note + v, 0);
            W(Age + 2 * v, 0);
            B(Level + v, 0xF);
            B(Depth + v, 0);
            B(Bent + v, 0);
            B(Active + v, 0);
        }
        Silence();
        StartSong();
    }

    public override void Stop()
    {
        StopSong();
        Silence();
    }

    protected override void Ended() => Silence();
    protected override void Before() => _bh = 0; // the dispatcher clears it

    protected override void Program(int program)
    {
        if (Channel == RhythmChannel)
            return;
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel)
                Instrument(program, v);
    }

    // 58E
    private void Instrument(int program, int v)
    {
        int r = W(0x88 + (B(0x7E + program) << 1 & 0xFF)), env = W(r);
        B(Speed + v, B(env - 1));
        B(First + v, B(env));
        W(Envelope + 2 * v, env);
        W(Vibrato + 2 * v, W(r + 2));
        B(Depth + v, B(r + 4));
    }

    // 570: the period's low four bits with the voice's register, then its high six.
    private void Tone(int v, int period)
    {
        Out(0xC0, period & 0xF | B(ToneBits + v));
        Out(0xC0, period >> 4 & 0x3F);
    }

    protected override bool Bend(int low, int high)
    {
        _bend = BendWord(low, high);
        for (int v = 0; v < 3; v++)
            if (B(Channels + v) == Channel && B(On + v) == 1)
            {
                B(Bent + v, 1);
                if (_bend != 0) // 0: the program's DIV overflows
                {
                    int bent = W(Period + 2 * v) * 0x2000 / _bend & 0xFFFF;
                    Tone(v, bent);
                    _bh = bent >> 8;
                }
            }
        return false;
    }

    protected override void NoteOn(int note, int velocity)
    {
        if (Channel == RhythmChannel)
        {
            if (note is not (0x24 or 0x26))
                return;
            int prog = note == 0x24 ? 0x11 : 0x10;
            Instrument(prog, 3);
            Out(0xC0, note == 0x24 ? 0xE6 : 0xE4);
            Attack(3, _bh << 8 | prog);
            return;
        }
        int at = -1;
        for (int v = 0; v < Voices && at < 0; v++)
            if (B(Channels + v) == Channel && B(On + v) != 1)
                at = v;
        if (at < 0)
        {
            at = Oldest(Voices, Channels, Age);
            if (at < 0)
                return;
            W(Age + 2 * at, 0);
        }
        B(On + at, 1);
        B(Note + at, note);
        int n = (sbyte)(note + B(Transpose + at));
        if (n < 0)
            do
                n += 12;
            while (n < 0);
        else
            while (n > 0x32)
                n -= 12;
        int period = W(0x18 + 2 * n);
        Tone(at, period);
        _bh = period >> 8;
        Attack(at, period);
    }

    // 45F: the envelope and the vibrato from their starts.
    private void Attack(int v, int period)
    {
        B(Left + v, B(Speed + v));
        B(Level + v, B(First + v));
        B(Active + v, 1);
        Out(0xC0, B(First + v) | B(LevelBits + v));
        W(EnvelopeAt + 2 * v, W(Envelope + 2 * v));
        W(Period + 2 * v, period);
        W(VibratoAt + 2 * v, W(Vibrato + 2 * v));
    }

    protected override void NoteOff(int note)
    {
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel && B(Note + v) == note)
            {
                B(On + v, 0);
                B(Note + v, 0);
                B(Level + v, 0xF);
                Out(0xC0, 0xF | B(LevelBits + v));
                B(Active + v, 0);
                W(Age + 2 * v, 0);
                return;
            }
    }

    protected override void After()
    {
        for (int v = 0; v < Voices; v++)
        {
            Voice(v);
            B(Bent + v, 0);
            if (B(On + v) == 1)
                W(Age + 2 * v, W(Age + 2 * v) + 1);
        }
    }

    // 5DF
    private void Voice(int v)
    {
        if (B(Active + v) != 0)
        {
            B(Left + v, B(Left + v) - 1);
            if (B(Left + v) == 0)
            {
                B(Left + v, B(Speed + v));
                int env = W(EnvelopeAt + 2 * v), level = B(env);
                if (level != 0xFF)
                {
                    W(EnvelopeAt + 2 * v, env + 1);
                    B(Level + v, level);
                    Out(0xC0, level | B(LevelBits + v));
                }
            }
        }
        int depth = B(Depth + v);
        if (depth == 0 || B(Bent + v) == 1)
            return;
        int period = W(Period + 2 * v), at = W(VibratoAt + 2 * v), step = B(at);
        if (step == 0x80)
        {
            at = W(Vibrato + 2 * v);
            step = B(at);
        }
        int part = (sbyte)(period / depth); // DIV by a byte: the quotient's low byte
        W(VibratoAt + 2 * v, at + 1);
        int p = part * (sbyte)step + period & 0xFFFF;
        Tone(v, p >= 0x3FF ? 0x3FF : p);
    }
}

/// <summary>MIDI.DAX block 3, the AdLib: nine two-operator voices on the header's channels 22h; a program is an eleven-byte
/// instrument; channel 9's voices each answer one drum note with an instrument set at the start.</summary>
public sealed class CokAdLibDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokNoteDriver(driver, song, ports)
{
    private const int Voices = 9;
    private const int Pitches = 0x14, Clear = 0xD6, Levels = 0x13C, Programs = 0x150, Instruments = 0x187,
        Modulator = 0x2C2, Carrier = 0x2CB, Channels = 0x2D4, On = 0x2DD, Note = 0x2E6, Transpose = 0x2EF, DrumNote = 0x2F8,
        DrumPitch = 0x301, DrumProgram = 0x30A, CarrierLevel = 0x313, LowByte = 0x31C, HighByte = 0x325, Age = 0x32E;

    private void Reg(int register, int value)
    {
        Out(0x388, register);
        Out(0x389, value);
    }

    // 836: the listed registers cleared, every operator's level at its lowest.
    private void Reset()
    {
        for (int i = 0x65; i >= 0; i--)
            Reg(B(Clear + i), 0);
        for (int i = 0x11; i >= 0; i--)
            Reg(B(Levels + i), 0x3F);
    }

    public override void Start()
    {
        for (int v = 0; v < Voices; v++)
            B(Channels + v, S(0x22 + v));
        Reset();
        for (int v = 0; v < Voices; v++)
        {
            B(On + v, 0);
            B(Note + v, 0);
            W(Age + 2 * v, 0);
        }
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == RhythmChannel)
                Instrument(B(DrumProgram + v), v);
        StartSong();
    }

    public override void Stop()
    {
        StopSong();
        Reset();
    }

    protected override void Before()
    {
        for (int v = 0; v < Voices; v++)
            if (B(On + v) == 1)
                W(Age + 2 * v, W(Age + 2 * v) + 1);
    }

    protected override void Program(int program)
    {
        if (Channel == RhythmChannel)
            return;
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel)
                Instrument(program, v);
    }

    // 734: the two operators' 20h, 40h, 60h, 80h, then C0h and the voice's transpose.
    private void Instrument(int program, int v)
    {
        int d = W(Instruments + (B(Programs + program) << 1 & 0xFF)), m = B(Modulator + v), c = B(Carrier + v);
        for (int i = 0; i < 4; i++)
            Reg(m + 0x20 * (i + 1), B(d + i));
        for (int i = 0; i < 4; i++)
        {
            if (i == 1)
                B(CarrierLevel + v, B(d + 5));
            Reg(c + 0x20 * (i + 1), B(d + 4 + i));
        }
        Reg(0xC0 + v, B(d + 8));
        B(Transpose + v, B(d + 9));
    }

    // 684: with the key on, the carrier's level less a quarter of the velocity; then the pitch and the key bit.
    private void Pitch(int v, int word, bool key, int velocity)
    {
        if (key)
            Reg(B(Carrier + v) + 0x40, B(CarrierLevel + v) - (velocity >> 2));
        B(LowByte + v, word);
        Reg(0xA0 + v, word);
        B(HighByte + v, word >> 8 | (key ? 0x20 : 0));
        Reg(0xB0 + v, B(HighByte + v));
    }

    private int Word(int note) => W(Pitches + (note << 1 & 0xFF));

    // 6DC
    protected override bool Bend(int low, int high)
    {
        int bend = BendWord(low, high);
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel && B(On + v) == 1)
            {
                int hi = B(HighByte + v);
                long f = (long)((hi & 3) << 8 | B(LowByte + v)) * bend >> 13;
                Reg(0xA0 + v, (int)f);
                Reg(0xB0 + v, (int)(f >> 8) & 0xFF | hi & 0xFC);
            }
        return false;
    }

    protected override void NoteOn(int note, int velocity)
    {
        if (Channel == RhythmChannel)
        {
            for (int v = 0; v < Voices; v++)
                if (B(Channels + v) == Channel && B(DrumNote + v) == note)
                {
                    B(On + v, 1);
                    B(Note + v, note);
                    Pitch(v, Word(B(DrumPitch + v)), true, velocity);
                    return;
                }
            return;
        }
        int at = -1;
        for (int v = 0; v < Voices && at < 0; v++)
            if (B(Channels + v) == Channel && B(On + v) != 1)
                at = v;
        if (at < 0)
        {
            at = Oldest(Voices, Channels, Age);
            if (at < 0)
                return;
            Pitch(at, 0, false, velocity);
            W(Age + 2 * at, 0);
        }
        B(On + at, 1);
        B(Note + at, note);
        Pitch(at, Word(note + B(Transpose + at)), true, velocity);
    }

    protected override void NoteOff(int note)
    {
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel && B(Note + v) == note)
            {
                B(On + v, 0);
                int n = Channel == RhythmChannel ? B(DrumPitch + v) : note;
                B(Note + v, 0);
                W(Age + 2 * v, 0);
                Pitch(v, Word(n + B(Transpose + v)), false, 0);
                return;
            }
    }
}

/// <summary>MIDI.DAX block 1, the C/MS: twelve voices on two SAA1099 (header channels 2Bh, octaves 37h), each with a volume
/// envelope and a vibrato on the frequency byte. Voices on channel 9 play the chips' noise: each answers one drum note
/// with a noise rate and an instrument set at the start.</summary>
public sealed class CokCmsDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokNoteDriver(driver, song, ports)
{
    private const int Voices = 12;
    private const int Pitches = 0x14, Programs = 0x20, Instruments = 0x50, Channels = 0x163, Octaves = 0x16F, On = 0x17B,
        Note = 0x187, DrumNote = 0x193, DrumRate = 0x19F, DrumProgram = 0x1AB, Frequency = 0x1B7, OctavePairs = 0x1CF,
        Age = 0x1D5, Speed = 0x1ED, Left = 0x1F9, Active = 0x205, First = 0x211, Level = 0x21D, Envelope = 0x235,
        EnvelopeAt = 0x24D, Depth = 0x265, VibratoAt = 0x271, Vibrato = 0x289, NoiseGenerator = 0x2A1, NoiseRates = 0x2AD,
        NoisePort = 0x2AF;

    private void Reg(int addressPort, int register, int value)
    {
        Out(addressPort, register);
        Out(addressPort - 1, value);
    }

    private static (int Port, int Channel) Chip(int v) => v < 6 ? (0x221, v) : (0x223, v - 6);

    // 735: both chips' registers cleared, then 1Ch = 2 (reset).
    private void Reset()
    {
        foreach (int port in (int[])[0x221, 0x223])
        {
            for (int r = 0; r < 0x20; r++)
                Reg(port, r, 0);
            Reg(port, 0x1C, 2);
        }
    }

    public override void Start()
    {
        W(0x12, SongSegment);
        for (int i = 0; i < 0x18; i++) // the twelve channels and the twelve octaves after them
            B(Channels + i, S(0x2B + i));
        Reset();
        Reg(0x221, 0x1C, 1);
        Reg(0x223, 0x1C, 1);
        for (int v = 0; v < Voices; v++)
        {
            B(On + v, 0);
            B(Note + v, 0);
            W(Age + 2 * v, 0);
            B(Active + v, 0);
        }
        for (int chip = 0; chip < 2; chip++)
        {
            int tone = 0, noise = 0; // 14h the tone channels, 15h the noise ones
            for (int c = 0; c < 6; c++)
            {
                int channel = B(Channels + 6 * chip + c);
                if (channel == RhythmChannel)
                    noise |= 1 << c;
                else if (channel != 0xFF)
                    tone |= 1 << c;
            }
            Reg(0x221 + 2 * chip, 0x14, tone);
            Reg(0x221 + 2 * chip, 0x15, noise);
        }
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == RhythmChannel)
                Instrument(B(DrumProgram + v), v);
        StartSong();
    }

    public override void Stop()
    {
        StopSong();
        Reset();
    }

    protected override void Program(int program)
    {
        if (Channel == RhythmChannel)
            return;
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel)
                Instrument(program, v);
    }

    // 6FF
    private void Instrument(int program, int v)
    {
        int r = W(Instruments + (B(Programs + program) << 1 & 0xFF)), env = W(r);
        B(Speed + v, B(env - 1));
        B(First + v, B(env));
        W(Envelope + 2 * v, env);
        W(Vibrato + 2 * v, W(r + 2));
        B(Depth + v, B(r + 4));
    }

    // 666: the frequency byte, then the channel pair's octaves (kept at 1CFh, the odd channel's in the high four bits).
    private void Pitch(int v, int frequency, int octave)
    {
        var (port, c) = Chip(v);
        Reg(port, 8 + c, frequency);
        int at = OctavePairs + (v >> 1);
        B(at, (c & 1) != 0 ? B(at) & 0xF | octave << 4 : B(at) & 0xF0 | octave);
        Reg(port, 0x10 + (c >> 1), B(at));
    }

    protected override void NoteOn(int note, int velocity)
    {
        if (Channel == RhythmChannel)
        {
            for (int v = 0; v < Voices; v++)
                if (B(Channels + v) == Channel && B(DrumNote + v) == note)
                {
                    B(On + v, 1);
                    B(Note + v, note);
                    Noise(v, B(DrumRate + v));
                    Attack(v);
                    return;
                }
            return;
        }
        int at = -1;
        for (int v = 0; v < Voices && at < 0; v++)
            if (B(Channels + v) == Channel && B(On + v) != 1)
                at = v;
        if (at < 0)
        {
            at = Oldest(Voices, Channels, Age);
            if (at < 0)
                return;
            W(Age + 2 * (Voices - 1), 0); // 5CC clears the last voice's counter, not the taken one's (BX left by the search)
        }
        B(On + at, 1);
        B(Note + at, note);
        int n = note + 0xF7 & 0xFF, octave = n / 12 + B(Octaves + at) & 0xFF, frequency = B(Pitches + n % 12);
        Pitch(at, frequency, octave);
        Attack(at);
        W(Frequency + 2 * at, octave << 8 | frequency);
        W(VibratoAt + 2 * at, W(Vibrato + 2 * at));
    }

    private void Attack(int v)
    {
        B(Left + v, B(Speed + v));
        B(Level + v, B(First + v));
        B(Active + v, 1);
        W(EnvelopeAt + 2 * v, W(Envelope + 2 * v));
    }

    // 6C3: the voice's noise generator (two a chip) set to a rate.
    private void Noise(int v, int rate)
    {
        int g = B(NoiseGenerator + v), at = NoiseRates + (g >> 1), port = W(NoisePort + 2 * (g >> 1));
        B(at, (g & 1) != 0 ? B(at) & 0xF | rate << 4 : B(at) & 0xF0 | rate);
        Reg(port, 0x16, B(at));
    }

    protected override void NoteOff(int note)
    {
        for (int v = 0; v < Voices; v++)
            if (B(Channels + v) == Channel && B(Note + v) == note)
            {
                B(Level + v, 0);
                B(On + v, 0);
                B(Note + v, 0);
                B(Active + v, 0);
                var (port, c) = Chip(v);
                Reg(port, c, 0);
                W(Age + 2 * v, 0);
                return;
            }
    }

    protected override void After()
    {
        for (int v = 0; v < Voices; v++)
        {
            Voice(v);
            if (B(On + v) == 1)
                W(Age + 2 * v, W(Age + 2 * v) + 1);
        }
    }

    // 76E
    private void Voice(int v)
    {
        if (B(Active + v) != 0)
        {
            B(Left + v, B(Left + v) - 1);
            if (B(Left + v) == 0)
            {
                B(Left + v, B(Speed + v));
                int env = W(EnvelopeAt + 2 * v), level = B(env);
                if (level != 0xFF)
                {
                    W(EnvelopeAt + 2 * v, env + 1);
                    B(Level + v, level);
                    var (port, c) = Chip(v);
                    Reg(port, c, level | level << 4 & 0xFF);
                }
            }
        }
        int depth = B(Depth + v);
        if (depth == 0)
            return;
        int word = W(Frequency + 2 * v), at = W(VibratoAt + 2 * v), step = B(at);
        if (step == 0x80)
        {
            at = W(Vibrato + 2 * v);
            step = B(at);
        }
        int delta = (sbyte)step * (sbyte)depth & 0xFF, down = -delta & 0xFF, f = word & 0xFF;
        // a step down past 0 stops at 0; a step up past 255 wraps
        f = down < 0x80 && down >= f ? 0 : f + delta & 0xFF;
        W(VibratoAt + 2 * v, at + 1);
        Pitch(v, f, word >> 8);
    }
}

/// <summary>
/// MIDI.DAX block 2, the Roland MT-32 / LAPC behind the MPU-401: the song's events sent on as MIDI (each after the
/// interface's command D0h) for the channels the header enables, programs through the table at 14h (the song's program →
/// the MT-32's timbre), controllers and channel pressure skipped. The start sends a reset and the block's own system set-up.
/// Port writes only: nothing in the Client plays them.
/// </summary>
public sealed class CokRolandDriver(byte[] driver, byte[] song, ISoundPorts ports) : CokMusicDriver(driver, song, ports)
{
    private int _at, _loop, _delay, _status, _channel;
    private bool _skip, _two, _playing;
    public override bool Playing => _playing;

    /// <summary>The MT-32 timbre the driver sends for a song program (offset 14h).</summary>
    public int Timbre(int program) => B(0x14 + program);

    // 2A5: a command, when the interface is ready; then its acknowledgement FEh read.
    private void Command(int c) => Out(0x331, c);
    private void Data(int d) => Out(0x330, d);

    // 32D: F0 41 10 16 12 (Roland, unit 10h, MT-32, data set), the bytes to FFh, their checksum, F7.
    private void SysEx(int at)
    {
        Command(0xDF);
        foreach (int b in (int[])[0xF0, 0x41, 0x10, 0x16, 0x12])
            Data(b);
        int sum = 0;
        for (; B(at) != 0xFF && at < M.Length; at++)
        {
            sum += B(at);
            Data(B(at));
        }
        Data(-sum & 0x7F);
        Data(0xF7);
    }

    // 2C6: the interface reset, the MT-32 reset, every channel quiet, the system area (reverb, partials, channels).
    private void Reset()
    {
        Command(0xFF);
        SysEx(0x69);
        for (int c = 0; c < 10; c++)
        {
            Command(0xD0);
            foreach (int b in (int[])[0xB0 + c, 0x7B, 0, 0x40, 0])
                Data(b);
            Command(0xD0);
            foreach (int b in (int[])[0xE0 + c, 0, 0x40])
                Data(b);
        }
        SysEx(0x50);
    }

    public override void Start()
    {
        _at = _loop = SongStart;
        _delay = 0;
        Reset();
        for (int c = 0; c < 16; c++)
            B(0x6E + c, S(2 + c));
        for (int c = 0; c < 16; c++)
        {
            Command(0xD0);
            Data(0xB0 + c);
            Data(7);
            Data(S(0x12 + c));
        }
        _playing = true;
    }

    public override void Stop()
    {
        _playing = false;
        Reset();
    }

    public override void Tick()
    {
        if (!_playing)
            return;
        if (_delay != 0)
        {
            _delay--;
            return;
        }
        for (int guard = 0; guard < 0x10000; guard++)
        {
            int x = S(_at++);
            if ((x & 0x80) == 0)
            {
                // running status: the data alone goes out (a program not mapped, as the driver leaves it)
                if (!_skip && B(0x6E + _channel) == 1)
                {
                    Command(0xD0);
                    Data(x);
                    if (_two)
                        Data(S(_at++));
                }
                else if (_two)
                    _at++;
            }
            else if (x == SongEnd)
            {
                if (S(_at++) == SongLoop)
                {
                    _at = _loop;
                    continue;
                }
                _playing = false;
                return;
            }
            else
                Event(x);
            int d = S(_at++);
            if (d != 0)
            {
                _delay = d - 1;
                return;
            }
        }
        _playing = false;
    }

    private void Event(int x)
    {
        _channel = x & 0xF;
        _status = x & 0xF0;
        _two = _status is not (0xC0 or 0xD0);
        _skip = _status is 0xB0 or 0xD0;
        if (_skip || B(0x6E + _channel) != 1)
        {
            _at += _two ? 2 : 1;
            return;
        }
        Command(0xD0);
        Data(x);
        Data(_status == 0xC0 ? Timbre(S(_at++)) : S(_at++));
        if (_two)
            Data(S(_at++));
    }
}

/// <summary>
/// Plays CoK's title song: the device's driver ticked by the music interrupt (<c>root:6610</c> + 35Ah) and its port writes
/// rendered by the chip's synth. Not thread-safe.
/// </summary>
public sealed class CokMusicPlayer : ISoundPorts
{
    private readonly CokMusicDriver _driver;
    private readonly PcSpeakerSynth? _speaker;
    private readonly Sn76489Synth? _tandy;
    private readonly Opl2Synth? _opl;
    private readonly CmsSynth? _cms;
    private readonly double _samplesPerTick;
    private double _debt;
    private byte _port61;

    public CokMusicPlayer(CokMusicImage image, CokMusicDevice device, int sampleRate = 44100, TandyChip chip = TandyChip.Ncr8496)
    {
        Device = device;
        switch (device)
        {
            case CokMusicDevice.Speaker: _speaker = new PcSpeakerSynth(sampleRate); break;
            case CokMusicDevice.Tandy: _tandy = new Sn76489Synth(sampleRate, chip); break;
            case CokMusicDevice.AdLib: _opl = new Opl2Synth(sampleRate) { Gain = SotsbMusicPlayer.AdLibGain }; break;
            case CokMusicDevice.Cms:
                _cms = new CmsSynth(sampleRate) { Gain = SotsbMusicPlayer.CmsGain, StereoGain = SotsbMusicPlayer.CmsStereoGain };
                break;
            default: throw new ArgumentException($"{device} has no synth", nameof(device));
        }
        _driver = CokMusicDriver.Create(image, device, this);
        _samplesPerTick = sampleRate / image.TickHz;
    }

    public CokMusicDevice Device { get; }
    public CokMusicDriver Driver => _driver;
    public bool Playing => _driver.Playing;

    /// <summary>Sees every port write (tests).</summary>
    public ISoundPorts? Tap { get; set; }

    public void Start()
    {
        _driver.Start();
        _debt = _samplesPerTick;
    }

    public void Stop() => _driver.Stop();

    void ISoundPorts.Out(int port, byte value)
    {
        Tap?.Out(port, value);
        if (port == 0x61)
            _port61 = value;
        if (port == 0xC0)
            _tandy?.Out(value);
        else if (port is 0x388 or 0x389)
            _opl?.Out(port, value);
        else if (port is >= 0x220 and <= 0x223)
            _cms?.Out(port, value);
        else if (port == 0x43)
            _speaker?.Control();
        else
            _speaker?.Out(port, value);
    }

    byte ISoundPorts.In(int port) => port == 0x61 ? _port61 : (byte)0xFF;

    /// <summary>Renders both sides (only the C/MS differs between them), running the driver in time.</summary>
    public void Render(Span<float> left, Span<float> right)
    {
        if (right.Length != left.Length)
            throw new ArgumentException("the two sides differ in length", nameof(right));
        left.Clear();
        right.Clear();
        for (int done = 0; done < left.Length;)
        {
            while (_debt <= 0)
            {
                _driver.Tick();
                _debt += _samplesPerTick;
            }
            int n = Math.Min(left.Length - done, Math.Max(1, (int)Math.Ceiling(_debt)));
            var l = left.Slice(done, n);
            var r = right.Slice(done, n);
            _speaker?.Render(l, n);
            _tandy?.Render(l, n);
            _opl?.Render(l, n);
            l.CopyTo(r);
            _cms?.Render(l, r, n);
            done += n;
            _debt -= n;
        }
    }
}

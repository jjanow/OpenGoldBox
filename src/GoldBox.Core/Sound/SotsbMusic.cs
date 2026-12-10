namespace GoldBox.Core.Sound;

/// <summary>
/// The outputs of Secret of the Silver Blades' title-music driver (<c>SOUND.DAX</c> block 1, docs/re/sound.md §9.5), by
/// the driver's own numbers (DS:022E). Only the speaker and the Tandy are ported; the driver's AdLib (2), CMS (3),
/// Innovation SSI-2001 (4) and Covox (5) outputs drive hardware the engine has no synthesis for `[?]`.
/// </summary>
public enum SotsbMusicDevice
{
    /// <summary><c>psnd</c>: the PC speaker, one voice (the song's first part).</summary>
    Speaker = 0,
    /// <summary><c>tsnd</c>: the Tandy / PCjr SN76489, the song's other parts on its tone channels.</summary>
    Tandy = 1,
}

/// <summary>
/// What the title-music driver reads, from <c>SOUND.DAX</c> (docs/re/sound.md §9.5): the song file (block 2, a
/// <c>GLBR</c> instrument library followed by the <c>SLBR</c> song library) and the numbers the driver's code holds
/// (block 1), found by the importer from its code.
/// </summary>
/// <param name="Song">Block 2 whole.</param>
/// <param name="SongLibrary">Where function 0 finds the <c>SLBR</c> library in <paramref name="Song"/> (a constant
/// of its code, 1B2h in v1.3: the <c>GLBR</c> library's size).</param>
/// <param name="SpeakerPitches">The 12 PIT counts of the octave the speaker programmer shifts (DS:0230).</param>
/// <param name="TandyPitches">The 12 SN76489 counts of the Tandy tone channels (DS:0248).</param>
/// <param name="WholeNote">The duration routine's whole note (6900h), in 1/<paramref name="TempoDivisor"/> interrupts.</param>
/// <param name="TempoDivisor">The tempo routine's constant (76h): every voice's divisor, whatever the song says.</param>
/// <param name="TimerDivisor">PIT channel 0's divisor while the music runs (4000h: 72.8 interrupts a second).</param>
public sealed record SotsbMusicImage(byte[] Song, int SongLibrary, int[] SpeakerPitches, int[] TandyPitches,
    int WholeNote, int TempoDivisor, int TimerDivisor)
{
    /// <summary>INT 1Ch rate while the music runs.</summary>
    public double TickHz => PcSoundDriverImage.PitHz / (TimerDivisor == 0 ? 65536 : TimerDivisor);

    /// <summary>The song library's song count (its header byte 8).</summary>
    public int SongCount => Song[SongLibrary + 8];

    /// <summary>Fails when a table or the song library is not where the driver reads it.</summary>
    public void Validate()
    {
        if (SpeakerPitches.Length != 12 || TandyPitches.Length != 12)
            throw new FormatException("the title music needs 12 speaker and 12 Tandy pitches");
        if (TempoDivisor <= 0 || WholeNote is <= 0 or > 0xFFFF)
            throw new FormatException("bad title-music tempo constants");
        if (SongLibrary < 0 || SongLibrary + 10 > Song.Length)
            throw new FormatException("the title music's song library is outside the song file");
        int count = SongCount, table = SongLibrary + 10;
        if (table + (count + 1) * 2 > Song.Length)
            throw new FormatException("the title music's song table is outside the song file");
        int songs = table + (count + 1) * 2;
        for (int i = 0; i < count; i++)
        {
            int at = songs + (Song[table + 2 * i] << 8 | Song[table + 2 * i + 1]);
            if (at + 0x0E > Song.Length || at + 4 + 2 * Song[at + 3] > Song.Length)
                throw new FormatException($"title-music song {i} is outside the song file");
        }
    }
}

/// <summary>
/// Secret of the Silver Blades' title-music driver (<c>SOUND.DAX</c> block 1, docs/re/sound.md §9.5), ported for its
/// speaker and Tandy outputs: function 0 (init: the output's set-up, the voices cleared, PIT channel 0 at
/// <see cref="SotsbMusicImage.TimerDivisor"/>, the song library read), function 1 (play song 0), function 2 (busy),
/// function 3 (stop), and its INT 1Ch handler (<see cref="Interrupt"/>: the 32-bit interrupt counter, the sequencer on
/// every second interrupt). Every port write goes to <c>ports</c> in the driver's order. The driver's own detection
/// (AdLib, CMS, Innovation, Covox, Tandy, else the speaker) is the caller's choice of <see cref="Device"/> here.
/// Port 61h is read back from what the driver last wrote (<c>port61</c> at the start).
/// </summary>
public sealed class SotsbMusicDriver
{
    private const int Voices = 6;

    private sealed class Voice
    {
        public uint Time;        // +0: the interrupt count of the next event (0 = idle)
        public int At;           // +4: the event stream (an offset in the song file)
        public int Divisor;      // +8
        public int Fraction;     // +A
        public byte Volume;      // +C
        public byte State;       // +D: 0 release due, 1 sounding, 2 tied, 3 silent
    }

    private readonly SotsbMusicImage _image;
    private readonly ISoundPorts _ports;
    private readonly Voice[] _voices = new Voice[Voices];
    private byte _port61;
    private bool _gate;          // DS:04BA, set by the output's init
    private bool _enabled;       // DS:027A
    private bool _sequencer;     // DS:0278: the tick callback, set once the song library is read
    private int _repeat = -1;    // DS:0276: the song started again when all voices end (-1: none)
    private int _songs;          // the song table's first entry (offset in the song file)

    public SotsbMusicDriver(SotsbMusicImage image, SotsbMusicDevice device, ISoundPorts ports, byte port61 = 0)
    {
        image.Validate();
        _image = image;
        Device = device;
        _ports = ports;
        _port61 = port61;
        for (int i = 0; i < Voices; i++)
            _voices[i] = new Voice();
    }

    public SotsbMusicDevice Device { get; }

    /// <summary>The handler's interrupt counter (CS:293D).</summary>
    public uint Counter { get; private set; }

    /// <summary>Whether the handler is hooked (function 0 until function 3).</summary>
    public bool Installed { get; private set; }

    private void Out(int port, byte value)
    {
        if (port == 0x61)
            _port61 = value;
        _ports.Out(port, value);
    }

    /// <summary>Function 0 with no option: the output's init (block 1FFF), the voices cleared, the timer, the songs.</summary>
    public void Init()
    {
        // 02EE: the output chosen (detection, here the caller's), then its init 1FFF
        AllOff();
        _gate = true;
        if (Device == SotsbMusicDevice.Tandy)
            Out(0x61, (byte)(_port61 | 0x60));
        for (int i = 0; i < 5; i++)
            _voices[i].Time = 0; // (the AdLib echo delays, DS:0303, cleared too: never set for these outputs)
        _repeat = -1;
        _enabled = true;
        _sequencer = false;
        // 01FF: PIT channel 0 mode 3 at the divisor; INT 1Ch hooked, its counter cleared
        Out(0x43, 0x36);
        Out(0x40, (byte)_image.TimerDivisor);
        Out(0x40, (byte)(_image.TimerDivisor >> 8));
        Installed = true;
        Counter = 0;
        // 2009 reads the GLBR instrument parts for outputs 2..5 only; 05F5 reads the SLBR library and sets the tick
        int lib = _image.SongLibrary;
        _songs = lib + 10 + (_image.SongCount + 1) * 2;
        _sequencer = true;
    }

    /// <summary>
    /// Function 1: song <paramref name="song"/> (0..2) selects an AdLib set-up (DS:0000's byte; nothing on these
    /// outputs) and song 0 of the library starts whatever the number (block 0848). Its start time is the counter,
    /// read until it is not 0: called before the first interrupt, the call ends at the first one (counter 1).
    /// </summary>
    public void Play(int song = 0)
    {
        if (song is < 0 or > 2)
            Stop0();
        int saved = _repeat;
        Stop0();
        if (0 < _image.SongCount)
        {
            if (Counter == 0)
                Counter = 1; // the first interrupt (odd: the sequencer does not run)
            Start(0, Counter);
        }
        _repeat = saved;
    }

    /// <summary>Function 2: whether any of voices 0..4 is still timed (block 04B7).</summary>
    public bool Busy
    {
        get
        {
            for (int i = 0; i < 5; i++)
                if (_voices[i].Time != 0)
                    return true;
            return false;
        }
    }

    /// <summary>Function 3: PIT channel 0 back to 65536 and INT 1Ch restored (0222), then every voice stopped and the
    /// output silenced (0485).</summary>
    public void Stop()
    {
        Out(0x43, 0x36);
        Out(0x40, 0);
        Out(0x40, 0);
        Installed = false;
        Stop0();
        // 1F3E: the output's shutdown
        AllOff();
        if (Device == SotsbMusicDevice.Tandy)
            Out(0x61, (byte)(_port61 & 0x9F));
    }

    /// <summary>One INT 1Ch: the counter, and on every even count the sequencer (block 088A) with it.</summary>
    public void Interrupt()
    {
        if (!Installed)
            return;
        Counter++;
        if ((Counter & 1) != 0)
            return;
        if (_sequencer)
            Sequence(Counter);
    }

    // 048C: no repeat, every voice untimed, the output silenced
    private void Stop0()
    {
        _repeat = -1;
        foreach (var v in _voices)
            v.Time = 0;
        AllOff();
    }

    // 21EA: speaker gate off; on the Tandy every channel at attenuation 15
    private void AllOff()
    {
        Out(0x61, (byte)(_port61 & 0xFC));
        if (Device == SotsbMusicDevice.Tandy)
        {
            Out(0xC0, 0x9F);
            Out(0xC0, 0xBF);
            Out(0xC0, 0xDF);
            Out(0xC0, 0xFF);
        }
    }

    private int Word(int at) => _image.Song[at] << 8 | _image.Song[at + 1]; // big-endian (28D2)

    // 0639: song n's voices at time t. Header: +0 tempo (unused: 0521 returns the constant), +2 volume, +3 part
    // count, +4 the parts' offsets from +0E. The speaker plays part 0 on voice 0; the others play parts 1.. on
    // voices 0.. (the AdLib echo voices, DS:0303, are never set for these outputs).
    private void Start(int n, uint t)
    {
        int song = _songs + Word(_image.SongLibrary + 10 + 2 * n);
        int events = song + 0x0E;
        int divisor = _image.TempoDivisor;
        byte volume = _image.Song[song + 2];
        int parts = _image.Song[song + 3];
        if (Device == SotsbMusicDevice.Speaker) // DS:0260, set by the detection for output 0
        {
            Set(_voices[0], events + Word(song + 4));
            return;
        }
        for (int i = 1, v = 0; i < parts; i++, v++)
            Set(_voices[v], events + Word(song + 4 + 2 * i));

        void Set(Voice v, int at)
        {
            v.Volume = volume;
            v.State = 3;
            v.Divisor = divisor;
            v.At = at;
            v.Fraction = 0;
            v.Time = t;
        }
    }

    // 0529: an event's duration byte in 1/divisor interrupts
    private int Duration(int d)
    {
        int v = (_image.WholeNote >> (d & 7)) & 0xFFFF;
        if ((d & 8) != 0)
            v = ((v >> 1) * 3) & 0xFFFF;
        if ((d & 0x30) != 0)
        {
            int k = (d & 0x30) >> 3;
            v = v / (k + 1);
            v = (v * k) & 0xFFFF;
        }
        return v;
    }

    // 088A: the sequencer (the re-entry guard DS:002C left out: interrupts here never nest)
    private void Sequence(uint now)
    {
        bool ended = false;
        var song = _image.Song;
        for (int n = 0; n < Voices; n++)
        {
            var v = _voices[n];
            if (v.Time == 0 || v.Time > now)
                continue;
            if (v.State == 0)
            {
                if (_enabled)
                    Note(n, 0, -1);
                v.State = 3;
                v.Time++;
                continue;
            }
            int at = v.At;
            while (song[at] > 0x80 && song[at] != 0xFF)
            {
                if (song[at] == 0x81)
                {
                    if (_enabled && v.State < 3)
                        Note(n, 0, -1);
                    v.State = 3;
                    // 219E: the part's instrument, outputs 2..5 only
                }
                else if (song[at] == 0x84)
                    v.Volume = 0x7F;
                v.At += 2;
                at += 2;
            }
            if (song[at] == 0xFF)
            {
                v.Time = 0;
                if (_enabled && v.State < 3)
                    Note(n, 0, -1);
                v.State = 3;
                ended = true;
                continue;
            }
            int d = Duration(song[at + 1]);
            v.Time += (uint)(d / v.Divisor);
            v.Fraction += d % v.Divisor;
            if (v.Fraction >= v.Divisor)
            {
                v.Time++;
                v.Fraction -= v.Divisor;
            }
            if (song[at] == 0x80)
            {
                if (_enabled && v.State < 3)
                    Note(n, 0, -1);
                v.State = 3;
            }
            else
            {
                if (v.State != 2 && _enabled)
                {
                    if (v.State < 3)
                        Note(n, 0, -1);
                    Note(n, song[at], v.Volume);
                }
                if ((song[at + 1] & 0x40) != 0)
                    v.State = 2;
                else if (song[v.At] == song[v.At + 2])
                {
                    v.Time--;
                    v.State = 0;
                }
                else
                    v.State = 1;
            }
            v.At += 2;
        }
        if (ended && !Busy)
        {
            if (_repeat >= 0)
                Start(_repeat, now);
            else
                AllOff();
        }
    }

    // 22CE: a note (or -1 volume: off) on voice n of the output
    private void Note(int n, int note, int volume)
    {
        if (!_gate)
            return;
        if (Device == SotsbMusicDevice.Speaker)
        {
            if (n > 0)
                return;
            if (volume < 0)
            {
                Program(n, 0, 0);
                return;
            }
            int count = _image.SpeakerPitches[note % 12];
            int octave = note / 12 - 5;
            if (octave < 0)
                count <<= Math.Min(4, -octave);
            else if (octave > 0)
                count >>= octave;
            Program(n, count & 0xFFFF, volume);
            return;
        }
        if (volume < 0)
        {
            Program(n, 0, 0);
            return;
        }
        int c = n < 3 ? _image.TandyPitches[note % 12] : _image.SpeakerPitches[note % 12];
        int o = note / 12 - 5;
        if (o < 0)
            c <<= Math.Min(4, -o);
        else if (o > 0)
            c >>= o;
        c &= 0xFFFF;
        while (c >= 0x400)
            c >>= 1;
        Program(n, c, volume);
    }

    // 2231: the output's ports for voice n: Tandy channels 0..3, else the speaker (voice 0 or 4..)
    private void Program(int n, int count, int volume)
    {
        if (!_gate)
            return;
        if (Device == SotsbMusicDevice.Tandy && n < 4)
        {
            int level = (sbyte)(byte)volume >> 3 & 0x0F;
            int channel = (n << 5) & 0xFF;
            Out(0xC0, (byte)(count & 0x0F | channel | 0x80));
            if (n < 3)
                Out(0xC0, (byte)(count >> 4 & 0x3F));
            Out(0xC0, (byte)((0x0F - level) & 0xFF | channel | 0x90));
            return;
        }
        if (n >= 1 && n <= 3)
            return;
        byte gate = (byte)(_port61 & 0xFC);
        if (count != 0)
        {
            Out(0x43, 0xB6);
            Out(0x42, (byte)count);
            Out(0x42, (byte)(count >> 8));
            Out(0x61, (byte)(gate | 3));
        }
        else
            Out(0x61, gate);
    }
}

/// <summary>
/// Plays the title music (<see cref="SotsbMusicDriver"/>) as audio: the driver's port writes into the PC-speaker or
/// SN76489 synthesis the effects use, its handler run at <see cref="SotsbMusicImage.TickHz"/>.
/// </summary>
public sealed class SotsbMusicPlayer : ISoundPorts
{
    private readonly SotsbMusicDriver _driver;
    private readonly PcSpeakerSynth _speaker;
    private readonly Sn76489Synth _tandy;
    private readonly double _samplesPerTick;
    private double _sampleDebt;

    public SotsbMusicPlayer(SotsbMusicImage image, SotsbMusicDevice device, int sampleRate = 44100,
        TandyChip chip = TandyChip.Ncr8496)
    {
        SampleRate = sampleRate;
        _speaker = new PcSpeakerSynth(sampleRate);
        _tandy = new Sn76489Synth(sampleRate, chip);
        _driver = new SotsbMusicDriver(image, device, this);
        _samplesPerTick = sampleRate / image.TickHz;
    }

    public int SampleRate { get; }
    public SotsbMusicDriver Driver => _driver;

    /// <summary>Sees every port write (tests).</summary>
    public ISoundPorts? Tap { get; set; }

    /// <summary>Whether the song is still playing (function 2).</summary>
    public bool Playing => _driver.Installed && _driver.Busy;

    /// <summary>The title's start: function 0, then function 1 with song 0 (tpov_004b).</summary>
    public void Start()
    {
        _driver.Init();
        _driver.Play(0);
    }

    /// <summary>The title's end: function 3.</summary>
    public void Stop() => _driver.Stop();

    void ISoundPorts.Out(int port, byte value)
    {
        Tap?.Out(port, value);
        if (port == 0xC0)
            _tandy.Out(value);
        else if (port == 0x43)
        {
            if (value == 0xB6)
                _speaker.Control();
        }
        else if (port != 0x40)
            _speaker.Out(port, value);
    }

    /// <summary>Renders <paramref name="buffer"/>.Length samples of mono audio, running the handler in time.</summary>
    public void Render(Span<float> buffer)
    {
        buffer.Clear();
        int done = 0;
        while (done < buffer.Length)
        {
            if (_driver.Installed && _sampleDebt <= 0)
            {
                _driver.Interrupt();
                _sampleDebt += _samplesPerTick;
            }
            int n = buffer.Length - done;
            if (_driver.Installed)
                n = Math.Min(n, Math.Max(1, (int)Math.Ceiling(_sampleDebt)));
            var slice = buffer.Slice(done, n);
            _speaker.Render(slice, n);
            if (_driver.Device == SotsbMusicDevice.Tandy)
                _tandy.Render(slice, n);
            done += n;
            _sampleDebt = _driver.Installed ? _sampleDebt - n : 0;
        }
    }
}

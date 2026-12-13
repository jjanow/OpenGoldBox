namespace GoldBox.Core.Sound;

/// <summary>
/// The outputs of Secret of the Silver Blades' title-music driver (<c>SOUND.DAX</c> block 1, docs/re/sound.md section 9.5), by
/// the driver's own numbers (DS:022E). All six are ported (CMS, Innovation and Covox s170).
/// </summary>
public enum SotsbMusicDevice
{
    /// <summary><c>psnd</c>: the PC speaker, one voice (the song's first part).</summary>
    Speaker = 0,
    /// <summary><c>tsnd</c>: the Tandy / PCjr SN76489, the song's other parts on its tone channels.</summary>
    Tandy = 1,
    /// <summary><c>adlib</c>: the AdLib's YM3812 (OPL2) at 388h, the song's other parts on FM channels, in rhythm mode.</summary>
    AdLib = 2,
    /// <summary><c>cms</c>: the Creative Music System / Game Blaster, two Philips SAA1099 at 220h (12 square-wave
    /// channels): each voice plays three channels from its 18-byte instrument (GLBR parts 8..15).</summary>
    Cms = 3,
    /// <summary><c>innov</c>: the Innovation SSI-2001, a MOS 6581 SID at 280h (3 voices, ADSR, filter; GLBR parts
    /// 16..23).</summary>
    Innovation = 4,
    /// <summary><c>covox</c>: the Covox Sound Master's AY-3-8930 at 220h (index / data), in its expanded mode: 3 square
    /// tones at a fixed level (the driver reads no instrument parts).</summary>
    Covox = 5,
}

/// <summary>The CMS output's tables (docs/re/sound.md section 9.5): the SAA1099 frequency byte of each semitone
/// (DS:01EC) and the detune step of each of the 12 channels (DS:0204, multiplied by an instrument's detune).</summary>
public sealed record SotsbCmsTables(int[] Freqs, int[] Steps)
{
    public void Validate()
    {
        if (Freqs.Length != 12 || Steps.Length != 12)
            throw new FormatException("bad CMS tables");
    }
}

/// <summary>The Innovation output's table: the SID frequency word of each semitone (DS:019C), shifted left by the
/// octave.</summary>
public sealed record SotsbSidTables(int[] Freqs)
{
    public void Validate()
    {
        if (Freqs.Length != 12)
            throw new FormatException("bad SID table");
    }
}

/// <summary>The Covox output's table: the AY-3-8930 tone period of each semitone in octave 2 (DS:0083), shifted right
/// by the octave − 2.</summary>
public sealed record SotsbCovoxTables(int[] Periods)
{
    public void Validate()
    {
        if (Periods.Length != 12)
            throw new FormatException("bad Covox table");
    }
}

/// <summary>
/// The AdLib output's tables in the driver's data (docs/re/sound.md section 9.5), found by the importer from the code
/// that reads them.
/// </summary>
/// <param name="Fnums">The 12 F-numbers of the octave (DS:0114), the block being the note's octave − 1.</param>
/// <param name="FnumSteps">The 12 F-number steps per unit of detune (DS:012C; the echo voices' detune only).</param>
/// <param name="Slots">18 operator-pair numbers by channel (DS:0100): 0..8 with rhythm mode off, 9..17 with it on.</param>
/// <param name="Operators">The 18 operator-register offsets by slot number − 1 (DS:00DC).</param>
/// <param name="Melodic">DS:00BC: rhythm mode off (0 in v1.3: rhythm mode on, BDh = 20h, channels 7 and 8
/// percussion).</param>
public sealed record SotsbAdLibTables(int[] Fnums, int[] FnumSteps, byte[] Slots, int[] Operators, bool Melodic)
{
    public void Validate()
    {
        if (Fnums.Length != 12 || FnumSteps.Length != 12 || Slots.Length != 18 || Operators.Length != 18)
            throw new FormatException("bad AdLib tables");
        if (Slots.Any(s => s is < 1 or > 18))
            throw new FormatException("bad AdLib slot table");
    }
}

/// <summary>
/// What the title-music driver reads, from <c>SOUND.DAX</c> (docs/re/sound.md section 9.5): the song file (block 2, a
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
/// <param name="AdLib">The AdLib output's tables (null: not read, the AdLib output is not available).</param>
/// <param name="Cms">The CMS output's tables (null: not read, s170).</param>
/// <param name="Sid">The Innovation output's table (null: not read, s170).</param>
/// <param name="Covox">The Covox output's table (null: not read, s170).</param>
/// <param name="Pod">Pools of Darkness's build of the driver (MUSIC.DAX block 0, docs/re/sound.md section 11.2; null:
/// SotSB's): its differences, <see cref="PodMusicCode"/>.</param>
public sealed record SotsbMusicImage(byte[] Song, int SongLibrary, int[] SpeakerPitches, int[] TandyPitches,
    int WholeNote, int TempoDivisor, int TimerDivisor, SotsbAdLibTables? AdLib = null, SotsbCmsTables? Cms = null,
    SotsbSidTables? Sid = null, SotsbCovoxTables? Covox = null, PodMusicCode? Pod = null)
{
    /// <summary>Whether <paramref name="device"/>'s tables were read (the speaker and the Tandy need none).</summary>
    public bool Has(SotsbMusicDevice device) => device switch
    {
        SotsbMusicDevice.AdLib => AdLib is not null,
        SotsbMusicDevice.Cms => Cms is not null,
        SotsbMusicDevice.Innovation => Sid is not null,
        SotsbMusicDevice.Covox => Covox is not null,
        _ => true,
    };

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
        AdLib?.Validate();
        Cms?.Validate();
        Sid?.Validate();
        Covox?.Validate();
        Pod?.Validate();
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
/// Secret of the Silver Blades' title-music driver (<c>SOUND.DAX</c> block 1, docs/re/sound.md section 9.5), ported for its
/// six outputs (speaker, Tandy, AdLib, CMS, Innovation, Covox): function 0 (init: the output's set-up, the voices cleared, PIT channel 0 at
/// <see cref="SotsbMusicImage.TimerDivisor"/>, the song library read), function 1 (play song 0), function 2 (busy),
/// function 3 (stop), and its INT 1Ch handler (<see cref="Interrupt"/>: the 32-bit interrupt counter, the sequencer on
/// every second interrupt). Every port write goes to <c>ports</c> in the driver's order. The driver's own detection
/// (AdLib, CMS, Innovation, Covox, Tandy, else the speaker) is the caller's choice of <see cref="Device"/> here.
/// Port 61h is read back from what the driver last wrote (<c>port61</c> at the start).
/// </summary>
public sealed partial class SotsbMusicDriver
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

    // The AdLib output (CS:0F05 .. CS:1560)
    private readonly bool _partsAsOracle;
    private const int AdLibPort = 0x388;            // DS:033A, the base the detection found
    private readonly byte[] _instruments = new byte[8 * 12]; // DS:033C: 8 records of 12 bytes from GLBR parts 0..7
    private int _channelsUsed;                       // DS:039C: a bit per allocated FM channel
    private byte _drums;                             // DS:00DB: the rhythm bits of BDh
    private readonly int[] _channel = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]; // DS:00BD: each voice's FM channel
    private readonly int[] _instrument = new int[12]; // DS:00C9: each voice's instrument

    /// <param name="partsAsOracle">The instruments (AdLib, CMS, Innovation) as the driver's part reader leaves them
    /// under the oracle (tests and comparisons): its size words are read through DS instead of SS (CS:01CB), so every
    /// part's offset sums the words at DS:FF7C.. instead of the sizes; with that memory zero (the oracle) every
    /// instrument is read from part 0's offset. False (play): the bug fixed, instrument i is the output's part i
    /// (docs/re/original-bugs.md).</param>
    public SotsbMusicDriver(SotsbMusicImage image, SotsbMusicDevice device, ISoundPorts ports, byte port61 = 0,
        bool partsAsOracle = false)
    {
        _partsAsOracle = partsAsOracle;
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

    /// <summary>
    /// How many times a branch the shipped song never takes was run: a table read past its end, a missing GLBR part,
    /// a card's fourth voice or channel, a negative Covox octave. Each such branch is ported as read and settled by
    /// rule (b) as unreachable with the shipped data; <c>SotsbMusicTests</c> runs the title song on every output and
    /// expects 0.
    /// </summary>
    internal int UnreachedBranches { get; private set; }

    private void Out(int port, byte value)
    {
        if (port == 0x61)
            _port61 = value;
        _ports.Out(port, value);
    }

    /// <summary>Function 0 with no option: the output's init (block 1FFF), the voices cleared, the timer, the songs.</summary>
    public void Init()
    {
        if (IsPod)
        {
            PodInit();
            return;
        }
        // 02EE: the output chosen (detection, here the caller's), then its init 1FFF
        AllOff();
        _gate = true;
        if (Device == SotsbMusicDevice.Tandy)
            Out(0x61, (byte)(_port61 | 0x60));
        else if (Device == SotsbMusicDevice.AdLib)
            AdLibInit();
        else if (Device == SotsbMusicDevice.Cms)
            CmsInit();
        else if (Device == SotsbMusicDevice.Innovation)
            SidInit();
        else if (Device == SotsbMusicDevice.Covox)
            AyInit();
        for (int i = 0; i < 5; i++)
            _voices[i].Time = 0; // (the AdLib echo delays, DS:0303, cleared too: only songs 1 and 2 set them, and the
                                 // program plays song 0 alone: rule (b), unreachable)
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
        for (int i = 0; i < 8; i++)
        {
            if (Device == SotsbMusicDevice.AdLib)
                LoadInstrument(i);
            else if (Device == SotsbMusicDevice.Cms)
                CmsLoad(i);
            else if (Device == SotsbMusicDevice.Innovation)
                SidLoad(i);
            else if (Device == SotsbMusicDevice.Covox)
                AyLoad(i);
        }
        int lib = _image.SongLibrary;
        _songs = lib + 10 + (_image.SongCount + 1) * 2;
        _sequencer = true;
    }

    /// <summary>
    /// Function 1: song <paramref name="song"/> (0..2) selects an AdLib set-up (CS:2141 with DS:0000's byte for the
    /// song: 0 for song 0, which turns the echo voices off; the set-ups 2 and 3 of songs 1 and 2, the AdLib echo voices,
    /// are not ported: the program only plays song 0, settled by rule (b) as unreachable) and song 0 of the library starts whatever the number (block 0848). Its start time is the counter,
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
        if (IsPod)
        {
            PodStop();
            return;
        }
        Out(0x43, 0x36);
        Out(0x40, 0);
        Out(0x40, 0);
        Installed = false;
        Stop0();
        // 1F3E: the output's shutdown (the AdLib's 1273, the CMS's 1D2A, the Innovation's 16FB, the Covox's 0CD7: their
        // all-offs without port 61h; the speaker's and the Tandy's 21EA)
        switch (Device)
        {
            case SotsbMusicDevice.AdLib: AdLibOff(); break;
            case SotsbMusicDevice.Cms: CmsOff(); break;
            case SotsbMusicDevice.Innovation: SidOff(); break;
            case SotsbMusicDevice.Covox: AyOff(); break;
            default: AllOff(); break;
        }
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
        else if (Device == SotsbMusicDevice.AdLib)
            AdLibOff();
        else if (Device == SotsbMusicDevice.Cms)
            CmsOff();
        else if (Device == SotsbMusicDevice.Innovation)
            SidOff();
        else if (Device == SotsbMusicDevice.Covox)
            AyOff();
    }

    private int Word(int at) => _image.Song[at] << 8 | _image.Song[at + 1]; // big-endian (28D2)

    // 0639: song n's voices at time t. Header: +0 tempo (unused: 0521 returns the constant), +2 volume, +3 part
    // count, +4 the parts' offsets from +0E. The speaker plays part 0 on voice 0; the others play parts 1.. on
    // voices 0.. (the AdLib echo voices, DS:0303, are set only by songs 1 and 2's set-ups, which the program never
    // plays: not ported, rule (b)).
    private void Start(int n, uint t)
    {
        int song = _songs + Word(_image.SongLibrary + 10 + 2 * n);
        int events = song + 0x0E;
        int divisor = _image.Pod is { } pod ? pod.Divisor(Word(song)) : _image.TempoDivisor; // PoD CS:076B: CS:0649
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
                    // 219E: the voice's instrument (voice 1's for voices 4..), outputs 2..5 only
                    int inst = n < 4 ? n : 1;
                    switch (Device)
                    {
                        case SotsbMusicDevice.AdLib: SetInstrument(n, inst); break;
                        case SotsbMusicDevice.Cms: CmsSetInstrument(n, inst); break;
                        case SotsbMusicDevice.Innovation: SidSetInstrument(n, inst); break;
                        case SotsbMusicDevice.Covox: AySetInstrument(n, inst); break;
                    }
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
        if (Device == SotsbMusicDevice.AdLib)
        {
            // 14C1: voices 0..2 at the volume (their echo voices off: set-up 0), voices 3.. at 100/128 of it
            if (n < 3)
                AdLibNote(n, note, volume, 0);
            else
                AdLibNote(n, note, volume * 100 >> 7, 0);
            return;
        }
        switch (Device)
        {
            case SotsbMusicDevice.Cms: CmsNote(n, note, volume); return;
            case SotsbMusicDevice.Innovation: SidNote(n, note, volume); return;
            case SotsbMusicDevice.Covox: AyNote(n, note, volume); return;
        }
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

    private SotsbAdLibTables AdLibTables =>
        _image.AdLib ?? throw new InvalidOperationException("the title music's AdLib tables were not read");

    // 0F18 / 2A47: an OPL2 register write at the base (index, then data)
    private void Opl(int register, int value)
    {
        Out(AdLibPort, (byte)register);
        Out(AdLibPort + 1, (byte)value);
    }

    // 1258: 11DB (BDh, 08h = 40h, every operator's waveform 0), test register 0, the rhythm bits and channels cleared
    private void AdLibInit()
    {
        var t = AdLibTables;
        Opl(0xBD, t.Melodic ? 0 : 0x20);
        Opl(0x08, 0x40);
        for (int i = 1; i < 19; i++)
            Opl(t.Operators[i - 1] + 0xE0, 0);
        Opl(0x01, 0);
        _drums = 0;
        _channelsUsed = 0;
    }

    // 1223: every channel's key off (B0h..B8h = 0Eh), in rhythm mode BDh = 20h and the rhythm bits cleared
    private void AdLibOff()
    {
        for (int i = 0; i < 9; i++)
            Opl(0xB0 + i, 0x0E);
        if (!AdLibTables.Melodic)
        {
            Opl(0xBD, 0x20);
            _drums = 0;
        }
    }

    // 2109 / 207F / 1277 / 0124: instrument i = GLBR part i, its first 12 bytes.
    private void LoadInstrument(int i) => ReadPart(i, _instruments, i * 12, 12);

    // 0124 then 2A9D: SIZE bytes from GLBR part P into DEST (a missing part: the driver copies from 0000:0000, the
    // engine copies nothing; SOUND.DAX's song has a part for every instrument read, so rule (b): unreachable). The driver sums the part sizes through DS, not SS (an original bug: the sizes it adds are
    // whatever DS:FF7C.. holds); fixed here unless the oracle's zero memory is asked for (every part at part 0's offset).
    private void ReadPart(int p, byte[] dest, int destAt, int size)
    {
        var song = _image.Song;
        int count = Word(10);
        if (p >= count)
        {
            UnreachedBranches++;
            return;
        }
        int at = 12 + 2 * count;
        for (int k = 0; k < p && (!_partsAsOracle || IsPod); k++) // PoD's reader (CS:0136) sums them through its DS
            at += Word(12 + 2 * k);
        if (at + size <= song.Length)
            Array.Copy(song, at, dest, destAt, size);
    }

    // 1034: the slot number (1..18) of channel ch
    private int Slot(int ch)
    {
        var t = AdLibTables;
        int i = t.Melodic ? ch : 9 + ch;
        if (i is >= 0 and < 18)
            return t.Slots[i];
        UnreachedBranches++; // past the table (the driver reads the next data bytes): no channel of the song gets
        return 1;            // there, rule (b)
    }

    private int Operator(int index)
    {
        if (index is >= 0 and < 18)
            return AdLibTables.Operators[index];
        UnreachedBranches++; // past the table: no slot of the song's channels gets there, rule (b)
        return 0;
    }

    private byte Instr(int i, int field) => _instruments[(i & 7) * 12 + field];

    // 0F55: instrument i's channel: its own (+1) when not 0, else the lowest free of 0..6 (7 when all are taken)
    private int Allocate(int i)
    {
        int fixedChannel = Instr(i, 1);
        if (fixedChannel == 0)
        {
            int c = 0;
            while ((_channelsUsed & 1 << c) != 0 && c < 7)
                c++;
            _channelsUsed |= 1 << c; // (taken: the error routine CS:0230 is empty)
            return c;
        }
        _channelsUsed |= 1 << (fixedChannel & 0x1F);
        return fixedChannel;
    }

    // 1527: voice n takes instrument i: its channel freed, a channel allocated and programmed (1050)
    private void SetInstrument(int n, int i)
    {
        int old = _channel[n];
        if (old is >= 0 and < 16)
            _channelsUsed &= ~(1 << old);
        int ch = Allocate(i);
        ProgramChannel(ch, i);
        _channel[n] = ch;
        _instrument[n] = i;
    }

    // 1050: channel ch's operators from instrument i (a percussion channel: the modulator only)
    private void ProgramChannel(int ch, int i)
    {
        var t = AdLibTables;
        int mod, car;
        if (!t.Melodic && ch > 6)
        {
            if (Instr(i, 1) != ch)
                ch = Instr(i, 1);
            mod = Operator(Slot(ch) - 1);
            car = -1;
        }
        else
        {
            mod = Operator(Slot(ch) - 1);
            car = Operator(Slot(ch) + 2);
        }
        for (int k = 0; k < 2 && (k != 1 || car >= 0); k++)
        {
            int op = k == 0 ? mod : car;
            Opl(0xBD, t.Melodic ? 0 : 0x20);
            Opl(0x08, 0x40);
            Opl(op + 0x40, Instr(i, 4 + k));
            if (k == 0)
                Opl(ch + 0xC0, Instr(i, 10));
            Opl(op + 0x60, Instr(i, 6 + k));
            Opl(op + 0x80, Instr(i, 8 + k));
            Opl(op + 0x20, Instr(i, 2 + k));
        }
    }

    // 12B7: voice n's note (volume < 0: key off only); the carrier's level scaled by the volume, the block the octave
    // − 1 (0..7), the F-number the octave's plus detune steps. A percussion channel keys its rhythm bit in BDh.
    private void AdLibNote(int n, int note, int volume, int detune)
    {
        var t = AdLibTables;
        int ch = (sbyte)(byte)_channel[n];
        int inst = (sbyte)(byte)_instrument[n];
        bool melodic;
        int op, level, freqChannel = ch;
        if (!t.Melodic && ch > 6)
        {
            melodic = false;
            freqChannel = ch < 9 ? 7 : 8;
            _drums &= (byte)~(1 << ((10 - ch) & 0x1F));
            level = Level(Instr(inst, 4), volume);
            op = Operator(Slot(ch) - 1);
            Opl(0xBD, _drums | 0x20);
        }
        else
        {
            melodic = true;
            level = Level(Instr(inst, 5), volume);
            op = Operator(Slot(ch) + 2);
            Opl(ch + 0xA0, 0x4A);
            Opl(ch + 0xB0, 0x0E);
        }
        if (volume < 0)
            return;
        Opl(op + 0x40, level);
        int block = Math.Clamp(note / 12 - 1, 0, 7);
        int f = (t.Fnums[note % 12] + t.FnumSteps[note % 12] * detune) & 0xFFFF;
        Opl(freqChannel + 0xA0, f & 0xFF);
        int b = (f >> 8) & 3 | block << 2;
        if (melodic)
            Opl(freqChannel + 0xB0, b | 0x20);
        else
        {
            Opl(freqChannel + 0xB0, b);
            _drums |= (byte)(1 << ((10 - ch) & 0x1F));
            Opl(0xBD, _drums | 0x20);
        }

        // 0x3F − ((0x3F − attenuation) × volume >> 7) as a byte, the key-scale bits kept
        static int Level(byte reg, int volume) =>
            (0x3F - (sbyte)(byte)(((0x3F - (reg & 0x3F)) * volume) >> 7)) & 0xFF | reg & 0xC0;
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
/// SN76489 synthesis the effects use, or into the OPL2 (<see cref="Opl2Synth"/>) on the AdLib, the two SAA1099
/// (<see cref="CmsSynth"/>) on the CMS, the SID (<see cref="SidSynth"/>) on the Innovation, the AY-3-8930
/// (<see cref="CovoxSynth"/>) on the Covox, its handler run at <see cref="SotsbMusicImage.TickHz"/>.
/// </summary>
public sealed class SotsbMusicPlayer : ISoundPorts
{
    private readonly SotsbMusicDriver _driver;
    private readonly PcSpeakerSynth _speaker;
    private readonly Sn76489Synth _tandy;
    private readonly Opl2Synth? _opl;
    private readonly CmsSynth? _cms;
    private readonly SidSynth? _sid;
    private readonly CovoxSynth? _covox;
    private readonly double _samplesPerTick;
    private double _sampleDebt;

    /// <param name="partsAsProgram">The AdLib instruments as the program leaves them (every one GLBR part 0, as
    /// DOSBox-X plays it: <see cref="SotsbMusicDriver"/>'s <c>partsAsOracle</c>); comparisons only.</param>
    public SotsbMusicPlayer(SotsbMusicImage image, SotsbMusicDevice device, int sampleRate = 44100,
        TandyChip chip = TandyChip.Ncr8496, bool partsAsProgram = false)
    {
        SampleRate = sampleRate;
        _speaker = new PcSpeakerSynth(sampleRate);
        _tandy = new Sn76489Synth(sampleRate, chip);
        if (device == SotsbMusicDevice.AdLib)
            _opl = new Opl2Synth(sampleRate) { Gain = AdLibGain };
        else if (device == SotsbMusicDevice.Cms)
            _cms = new CmsSynth(sampleRate) { Gain = CmsGain, StereoGain = CmsStereoGain };
        else if (device == SotsbMusicDevice.Innovation)
            _sid = new SidSynth(sampleRate) { Gain = SidGain };
        else if (device == SotsbMusicDevice.Covox)
            _covox = new CovoxSynth(sampleRate) { Gain = CovoxGain };
        _driver = new SotsbMusicDriver(image, device, this, 0, partsAsProgram);
        _samplesPerTick = sampleRate / image.TickHz;
    }

    public int SampleRate { get; }
    public SotsbMusicDriver Driver => _driver;

    /// <summary>The OPL2's level against a full-scale chip sample (its three voices peak near a quarter of full
    /// scale; set near the speaker's and the Tandy's loudness).</summary>
    public const float AdLibGain = 1.5f;

    /// <summary>The CMS's, the SID's and the AY-3-8930's levels, set near the AdLib's loudness on the title song.</summary>
    public const float CmsGain = 1.9f, SidGain = 0.75f, CovoxGain = 0.55f;

    /// <summary>The CMS's level in stereo: the title song puts every channel on one side, so each side carries twice
    /// the mono mix's amplitude of its channels; 1.9 / sqrt(2) keeps the two sides' mean power at the mono render's
    /// (s171: tool render over 70 s, RMS left 0.148 / right 0.087 against the mono 0.122 and the AdLib's 0.121;
    /// at 1.9 the sides were 0.210 / 0.123, peak 0.83).</summary>
    public const float CmsStereoGain = 1.9f / 1.41421356f;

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
        if (_cms is not null && port is >= 0x220 and <= 0x223)
            _cms.Out(port, value);
        else if (_covox is not null && port is 0x220 or 0x221)
            _covox.Out(port, value);
        else if (_sid is not null && port is >= 0x280 and < 0x2A0)
            _sid.Out(port, value);
        else if (port is 0x388 or 0x389)
            _opl?.Out(port, value);
        else if (port == 0xC0)
            _tandy.Out(value);
        else if (port == 0x43)
        {
            if (value == 0xB6)
                _speaker.Control();
        }
        else if (port != 0x40)
            _speaker.Out(port, value);
    }

    // The Covox's register read-backs (the driver writes each register until it reads back): the chip's registers.
    byte ISoundPorts.In(int port) => _covox?.In(port) ?? 0xFF;

    /// <summary>Renders <paramref name="buffer"/>.Length samples of mono audio, running the handler in time (the CMS's
    /// two sides averaged).</summary>
    public void Render(Span<float> buffer) => Render(buffer, default, false);

    /// <summary>
    /// Renders <paramref name="left"/>.Length samples of stereo audio, running the handler in time: the CMS's two sides
    /// as the driver places each channel (s171), every other device (mono) the same on both sides.
    /// <paramref name="right"/> must be as long as <paramref name="left"/>.
    /// </summary>
    public void Render(Span<float> left, Span<float> right)
    {
        if (right.Length != left.Length)
            throw new ArgumentException("the two sides differ in length", nameof(right));
        Render(left, right, true);
    }

    private void Render(Span<float> buffer, Span<float> right, bool stereo)
    {
        buffer.Clear();
        if (stereo)
            right.Clear();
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
            _opl?.Render(slice, n);
            _sid?.Render(slice, n);
            _covox?.Render(slice, n);
            if (stereo)
            {
                var r = right.Slice(done, n);
                slice.CopyTo(r); // the mono devices on both sides
                _cms?.Render(slice, r, n);
            }
            else
                _cms?.Render(slice, n);
            done += n;
            _sampleDebt = _driver.Installed ? _sampleDebt - n : 0;
        }
    }
}

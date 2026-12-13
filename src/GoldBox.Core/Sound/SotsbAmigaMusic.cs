namespace GoldBox.Core.Sound;

/// <summary>
/// One sample block of a <c>SECRET.MX</c> instrument (docs/re/sound.md section 10.2; the program's 16-byte block <c>h0:4bf2c</c>):
/// <see cref="LengthA"/> bytes played once, then <see cref="LengthB"/> bytes looped, in one buffer. An instrument's
/// later blocks (each twice the length of the one before, an octave lower) follow in <see cref="SotsbMxInstrument.Blocks"/>.
/// </summary>
public sealed record SotsbMxBlock(int LengthA, int LengthB, sbyte[] Data);

/// <summary>
/// One <c>SECRET.MX</c> instrument (the program's 0x16-byte record at <c>$5FE92</c> + 0x16 × slot, docs section 10.2): the
/// slot, the fine tune (+0x12, signed), the sustain level used when there is no attack table (+0x10), the attack and
/// release envelopes (pairs of words: a time in ms, a level 0 … 0x8000) and the sample blocks.
/// </summary>
public sealed record SotsbMxInstrument(int Slot, short Fine, ushort Level, ushort[] Attack, ushort[] Release,
    SotsbMxBlock[] Blocks);

/// <summary>
/// Secret of the Silver Blades Amiga v1.0's music (docs/re/sound.md section 10): <c>SECRET.MX</c>'s header (the tempo word and
/// the flags word), its tracks (6-byte events), its instruments, and from the program the 257-word table of its pitch
/// routine (<c>h0:4aa08</c>).
/// </summary>
public sealed class SotsbMxImage(int tempo, int flags, byte[][] tracks, IReadOnlyList<SotsbMxInstrument> instruments,
    ushort[] expTable)
{
    /// <summary>The header's tempo word (<c>$606DC</c>; the start sets the tempo to it × 16).</summary>
    public int Tempo { get; } = tempo;

    /// <summary>The header's flags word: bit 0 the filter (LED) during the music, bit 1 velocity on (<c>$606EB</c> bit 3).</summary>
    public int Flags { get; } = flags;

    public byte[][] Tracks { get; } = tracks;
    public IReadOnlyList<SotsbMxInstrument> Instruments { get; } = instruments;

    /// <summary>2^(i / 256) as 16-bit fractions, i = 0 … 256 (<c>h0:4aa08</c>).</summary>
    public ushort[] ExpTable { get; } = expTable;

    public void Validate()
    {
        if (ExpTable.Length != 257)
            throw new FormatException("SotSB Amiga music: the pitch table has 257 words");
        if (Tracks.Length == 0 || Tracks.Any(t => t.Length % 6 != 0))
            throw new FormatException("SotSB Amiga music: a track is not whole 6-byte events");
        foreach (var t in Tracks)
            for (int i = 0; i < t.Length; i += 6)
                if (t[i] >= 0x80 && t[i] is not (0x80 or 0xFF) && !(t[i] == 0xB0 && t[i + 4] == 7))
                    throw new FormatException($"SotSB Amiga music: event 0x{t[i]:X2} is not ported (docs/re/sound.md section 10.3)");
        foreach (var ins in Instruments)
        {
            if ((uint)ins.Slot >= 64 || ins.Attack.Length % 2 != 0 || ins.Release.Length % 2 != 0)
                throw new FormatException($"SotSB Amiga music: instrument {ins.Slot} is malformed");
            foreach (var b in ins.Blocks)
                if (b.Data.Length != b.LengthA + b.LengthB)
                    throw new FormatException($"SotSB Amiga music: instrument {ins.Slot}'s block lengths differ from its data");
        }
    }
}

/// <summary>What the MX player asks of audio.device and the hardware (docs/re/sound.md section 10.4).</summary>
public interface ISotsbMxAudio
{
    /// <summary>CMD_WRITE on channel <paramref name="channel"/>: <paramref name="length"/> bytes of instrument
    /// <paramref name="slot"/>'s block <paramref name="block"/> from <paramref name="offset"/>, <paramref name="cycles"/>
    /// times (0: until flushed); with <paramref name="perVol"/> (ADIOF_PERVOL) the period and volume are set as it starts.</summary>
    void Write(int channel, bool perVol, int slot, int block, int offset, int length, int period, int volume, int cycles);

    /// <summary>ADCMD_PERVOL (quick).</summary>
    void PerVol(int channel, int period, int volume);

    /// <summary>CMD_FLUSH (quick): the channel's requests aborted, then the player's own AUDxPER = 1, AUDxVOL = 0
    /// (<c>h0:4a6c8</c>, audio.device below version 37).</summary>
    void Flush(int channel);

    /// <summary>CIA-A's LED bit (<c>h0:4b384</c>): on = the A500's filter on.</summary>
    void Led(bool on);
}

/// <summary>
/// The MX player of Secret of the Silver Blades Amiga v1.0 (hunk 0 +0x4A202 … +0x4C38E, docs/re/sound.md section 10): open
/// (<c>h0:4ad88</c>), select (<c>h0:4b950</c>), start (<c>h0:4b852</c>), pause (<c>h0:4b90a</c>), close (<c>h0:4af00</c>)
/// and the vertical-blank tick (<c>h0:4b3ae</c>) with its voice allocation, envelopes and pitch, ported for what
/// <c>SECRET.MX</c> holds (notes, tempo changes, the end); a PAL A500 with Kickstart 1.3 (VBlankFrequency 50,
/// audio.device version 34). Its requests go to an <see cref="ISotsbMxAudio"/>. Not thread-safe.
/// </summary>
public sealed class SotsbMxPlayer
{
    private const int VBlank = 50;                    // ExecBase VBlankFrequency (h0:4ac80), PAL
    private const int EnvelopeStep = 256000 / VBlank; // $6068C: ms × 256 per tick (h0:4ac8a)
    private int Master = 0x40;                        // $606D8 (h0:4aca6 at the init; the tick takes $60678)
    private int? _masterRequest;                      // $60678 with its flag $6067B (Ctrl-T h0:31e56)

    /// <summary>
    /// The master volume request (<c>$60678</c> := <paramref name="volume"/>, the flag <c>$6067B</c> set): Ctrl-T's
    /// <c>h0:31e56</c> asks 0 or 0x40. The next tick (<c>h0:4b3ae</c>'s head) takes it as the master <c>$606D8</c> and
    /// marks the channel of every voice in use changed, so each voice's next update sends its new volume.
    /// </summary>
    public void RequestMaster(int volume) => _masterRequest = volume & 0xFFFF;

    /// <summary>The master volume <c>$606D8</c> (0x40 from the init).</summary>
    public int MasterVolume => Master;

    private sealed class Channel
    {
        public SotsbMxInstrument? Ins;   // +0 (slot = the channel number at the open)
        public int Number;               // +F
        public int Bend = 0x2000;        // +8
        public int BendOffset;           // +A (signed word)
        public int Range = 0x18;         // +C
        public int Volume = 0x80;        // +D
        public int Active;               // +E
        public int Flags;                // +10: bit 0 side, 1 mono, 2 portamento, 3 sustain, 7 changed
        public int LastNote = 0xFF;      // +11
    }

    private sealed class Voice
    {
        public Channel? Chan;            // +0
        public SotsbMxInstrument? Ins;   // +4
        public ushort[]? Env;            // +8: the table, at EnvIndex (pairs)
        public int EnvIndex;
        public int EnvTime;              // +10
        public int SegRemain;            // +14
        public int Step;                 // +1C
        public int Octave;               // +20
        public int Segs;                 // +24
        public int Velocity;             // +26
        public int Level;                // +28 (0 … 0x8000)
        public int Period;               // +2A
        public int Note;                 // +2C (+2D: the portamento's target, not set by SECRET.MX)
        public int Number;               // +2E: the audio channel
        public int Priority;             // +30
        public int State;                // +31: 0 free, 1 to release, 2 release, 3 note off, 4 sustain, 5 attack, 6 start
        public int Flags;                // +32: bit 1 portamento, 2 held by sustain, 3 a sample voice, 4 octave kept
        public int BlockIndex;           // the block 4a36c picked (its octave)
    }

    private struct NoteOff
    {
        public int Note;                 // $606BC + 6v: 0xFF none
        public int Chan;
        public int Remain;               // ticks × 256
    }

    private readonly SotsbMxImage _image;
    private readonly ISotsbMxAudio _audio;
    private readonly SotsbMxInstrument?[] _slots = new SotsbMxInstrument?[64];
    private readonly Channel[] _chans = new Channel[16];
    private readonly Voice[] _voices = new Voice[4];
    private readonly NoteOff[] _offs = new NoteOff[4];
    private readonly int[] _tie = new int[2];         // h0:4a246 / 4a247: the pick's tie bytes, written at h0:4a326

    private bool _open;
    private int _track;
    private int _ptr;                                 // $606A8 (byte offset in the track)
    private int _flags;                               // $606EB
    private int _inc;                                 // $60688: ticks × 256 per vertical blank
    private int _clock;                               // $60684
    private int _last;                                // $606A0
    private int _tempo;                               // $606DE
    private int _rampFrom, _rampBy, _rampLength, _rampAt; // $606E0, $606E2, $60690, $60694
    private int _current;                             // $606EA
    private bool _savedLed;                           // $606EC

    public SotsbMxPlayer(SotsbMxImage image, ISotsbMxAudio audio)
    {
        _image = image;
        _audio = audio;
        foreach (var ins in image.Instruments)
            _slots[ins.Slot] ??= ins;
        for (int c = 0; c < 16; c++)
            _chans[c] = new Channel { Number = c };
        for (int v = 0; v < 4; v++)
        {
            _voices[v] = new Voice { Number = v };
            _offs[v].Note = 0xFF;
        }
    }

    /// <summary>The public flags <c>$6067A</c>: bit 0 a track is playing (word 2 waits on it), bit 2 every voice free.</summary>
    public int Status { get; private set; }

    /// <summary>A track is still reading its events (<see cref="Status"/> bit 0).</summary>
    public bool Playing => (Status & 1) != 0;

    /// <summary>The CIA-A LED state the player found at its open and puts back at its close (Kickstart's: on).</summary>
    public bool LedAtStart { get; set; } = true;

    public int TrackCount => _image.Tracks.Length;

    /// <summary><c>h0:4ad88</c>: once until the close: the LED read, every channel reset with instrument = its number,
    /// every voice free on its own channel.</summary>
    private void Open()
    {
        if (_open)
            return;
        _savedLed = LedAtStart;
        _flags &= ~1;
        Status &= ~1;
        foreach (var c in _chans)
        {
            c.Ins = _slots[c.Number];
            Reset(c);
        }
        foreach (var v in _voices)
        {
            v.Chan = null;
            v.State = 0;
        }
        _open = true;
    }

    /// <summary><c>h0:4a712</c>: a channel's controllers to their defaults, side = its number's bit 0, changed.</summary>
    private static void Reset(Channel c)
    {
        c.Bend = 0x2000;
        c.BendOffset = 0;
        c.Range = 0x18;
        c.Volume = 0x80;
        c.Flags = (c.Flags & ~0x15) | (c.Number & 1) | 0x80;
    }

    /// <summary><c>h0:4b950(n)</c>: the track to play (stopped, voices released, channels reset); false past the count.</summary>
    public bool Select(int n)
    {
        if (n < 0 || n >= _image.Tracks.Length)
            return false;
        _flags &= ~1;
        Status &= ~1;
        _track = n;
        ResetAll();
        return true;
    }

    /// <summary><c>h0:4b852(0)</c>: open, release and reset, the track from its start at the header's tempo and
    /// filter, playing.</summary>
    public void Start()
    {
        Open();
        _flags &= ~0x11;
        Status &= ~1;
        ResetAll();
        _ptr = 0;
        for (int v = 0; v < 4; v++)
            _offs[v].Note = 0xFF;
        SetTempo(_image.Tempo << 4);
        _audio.Led((_image.Flags & 1) != 0);
        _rampLength = 0;
        _last = 0;
        _clock = 0;
        _flags |= 1;
        Status |= 1;
    }

    /// <summary><c>h0:4b90a</c>: stop reading, every sounding voice released.</summary>
    public void Pause()
    {
        _flags &= ~1;
        Status &= ~1;
        foreach (var v in _voices)
            if (v.Chan is not null)
                Release(v);
    }

    /// <summary><c>h0:4af00</c>: when open: stopped, released and reset, the LED as found, audio.device closed.</summary>
    public void Close()
    {
        if (!_open)
            return;
        _flags &= ~1;
        Status &= ~1;
        ResetAll();
        foreach (var v in _voices)
        {
            if ((v.Flags & 8) != 0)
                _audio.Flush(v.Number);
            v.Flags = 0;
        }
        _audio.Led(_savedLed);
        _open = false;
    }

    /// <summary><c>h0:4b2e0</c>: every voice in use released, the 16 channels reset (mono off, no last note).</summary>
    private void ResetAll()
    {
        foreach (var v in _voices)
            if (v.Chan is not null)
                Release(v);
        foreach (var c in _chans)
        {
            Reset(c);
            c.Flags &= ~2;
            c.LastNote = 0xFF;
        }
    }

    /// <summary><c>h0:4b342</c>: ticks per vertical blank × 256 = (t / 16) × 0xC000 / (50 × 60) (192 ticks a beat).</summary>
    private void SetTempo(int t)
    {
        _tempo = t & 0xFFFF;
        _inc = (int)((uint)(((_tempo >> 4) & 0xFFFF) * 0xC000) / (uint)(VBlank * 60));
    }

    /// <summary>The vertical-blank tick <c>h0:4b3ae</c>.</summary>
    public void Tick()
    {
        if (_masterRequest is { } m) // h0:4b3b4: the request taken, every voice's channel changed (+0x10 bit 7)
        {
            Master = m;
            foreach (var v in _voices)
                if (v.Chan is { } c)
                    c.Flags |= 0x80;
            _masterRequest = null;
        }
        _clock += _inc;
        int now = _clock >> 8;
        // Note-offs due (h0:4b41a): one per voice; $606EA is the voice's number while it is looked at.
        for (int v = 0; v < 4; v++)
        {
            _current = v;
            if (_voices[v].Chan is null || _offs[v].Note >= 0x80)
                continue;
            if (_offs[v].Chan == 0x10)
                continue; // the API's own notes (h0:4b472): not the music's
            if (_inc - _offs[v].Remain >= 0)
            {
                NoteOffOn(_chans[_offs[v].Chan], _offs[v].Note);
                _offs[v].Note = 0xFF;
            }
            else
                _offs[v].Remain -= _inc;
        }
        if ((_flags & 1) != 0)
            Sequence(now);
        if (_rampLength != 0)
            Ramp();
        foreach (var v in _voices)
            Update(v, EnvelopeStep);
        foreach (var c in _chans)
            c.Flags &= ~0x80;
        _flags |= 4;
        foreach (var v in _voices)
            if (v.Chan is not null)
                _flags &= ~4;
        Status = (Status & 0xEA) | (_flags & 0x15);
    }

    /// <summary><c>h0:4b4ae</c>: every event due at <paramref name="now"/> (its delta word after the last one's time).</summary>
    private void Sequence(int now)
    {
        var t = _image.Tracks[_track];
        while (true)
        {
            int e = _ptr;
            int at = (t[e + 2] << 8 | t[e + 3]) + _last;
            if (now - at < 0)
                break;
            _last = at;
            int b0 = t[e];
            if (b0 < 0x80)
            {
                _flags &= ~2;
                int b1 = t[e + 1];
                int ch = b1 & 0xF;
                NoteOn(_chans[ch], b0, (b1 >> 1) & 0x78, 0);
                if ((_flags & 2) != 0)
                {
                    _offs[_current] = new NoteOff { Note = b0, Chan = ch, Remain = (t[e + 4] << 8 | t[e + 5]) << 8 };
                }
            }
            else if (b0 == 0x80)
            {
                int length = t[e + 4] << 8 | t[e + 5];
                if ((short)(((_inc >> 8) & 0xFFFF) - length) >= 0)
                {
                    SetTempo(t[e + 1] << 4);
                    _rampLength = 0;
                }
                else
                {
                    // h0:4b56c, a tempo ramp over the event's length: no track of SECRET.MX has one, so it is never
                    // run in the game (rule (b), unused by the shipped data); ported as read.
                    _rampFrom = _tempo;
                    _rampBy = ((t[e + 1] << 4) - _rampFrom) & 0xFFFF;
                    _rampLength = length << 8;
                    _rampAt = 0;
                }
            }
            else if (b0 == 0xB0 && t[e + 4] == 7)
            {
                // PoD's pod.mx (sound.md section 12): controller 7, the channel's volume (+0xD) := value + 1, 0 kept
                // (PoD h0:4b6f6, SotSB's controller routine; the channel's changed bit not set). The other controllers
                // are in no track of either game's file (Validate refuses them).
                int value = t[e + 5];
                _chans[t[e + 1] & 0xF].Volume = value == 0 ? 0 : (value + 1) & 0xFF;
            }
            else if (b0 == 0xFF)
            {
                // the end (h0:4b5a0); the looping start h0:4b8f6 (bit 4) has no caller in the game
                _flags &= ~1;
                break;
            }
            _ptr += 6;
        }
    }

    /// <summary><c>h0:4b72a</c>: the tempo moved linearly over the ramp's length, ported as read; no SECRET.MX track
    /// starts a ramp, so the game never runs it (rule (b)).</summary>
    private void Ramp()
    {
        _rampAt += _inc;
        if (_rampAt - _rampLength >= 0)
        {
            SetTempo(_rampFrom + _rampBy);
            _rampLength = 0;
            return;
        }
        int m = (int)((uint)_rampBy * (uint)_rampAt);
        int q = m / _rampLength;
        SetTempo(q + _rampFrom);
    }

    /// <summary><c>h0:4b254</c>: the current voice's note off, when it sounds this note on this channel (sustain holds it).</summary>
    private void NoteOffOn(Channel c, int note)
    {
        if (c.Active == 0)
            return;
        var v = _voices[_current];
        if (v.Chan != c || v.State <= 3)
            return;
        if (v.Note != note)
            return; // with portamento (voice bit 1, never set here) the target +2D is compared instead
        if ((c.Flags & 8) != 0)
            v.Flags |= 4;
        else
            v.State = 3;
    }

    /// <summary>
    /// <c>h0:4af6c</c>: a velocity nibble of 0 or an instrument with no samples plays nothing; else a voice by
    /// <see cref="Allocate"/> (a voice in use released first), its pitch, state 6, and one or two CMD_WRITEs: the
    /// once-part (one cycle, ADIOF_PERVOL with volume 0) and the loop (until flushed).
    /// </summary>
    private void NoteOn(Channel c, int note, int velocity, int priority)
    {
        if (velocity == 0 || c.Ins is not { Blocks.Length: > 0 } ins)
            return;
        // the mono / portamento path h0:4af86 (channel bit 1): no SECRET.MX event sets the bit, so the game never takes
        // it (rule (b), not ported)
        var v = Allocate(c.Flags & 1, priority);
        if (v is null)
            return;
        if (v.Chan is not null)
        {
            Release(v);
            v.Flags = 1;
        }
        else
            v.Flags = 0;
        v.Chan = c;
        v.Ins = ins;
        v.Note = note;
        var block = Pitch(v);
        v.Priority = priority;
        v.State = 6;
        v.Velocity = (_image.Flags & 2) != 0 ? ((velocity + 1) & 0xFF) : 0x80;
        v.Level = 0;
        v.EnvTime = 0;
        int period = v.Period != 0 ? v.Period : 1000;
        var b = ins.Blocks[block];
        if (b.LengthA != 0)
            _audio.Write(v.Number, true, ins.Slot, block, 0, b.LengthA, period, 0, 1);
        if (b.LengthB != 0)
            _audio.Write(v.Number, b.LengthA == 0, ins.Slot, block, b.LengthA, b.LengthB, period, 0, 0);
        if (c.Number != 0x10)
            c.Active++;
        if ((c.Flags & 4) != 0)
            c.LastNote = note;
        _flags |= 2;
        _current = v.Number;
    }

    /// <summary>
    /// <c>h0:4a248(side, priority)</c>: the preferred side's pair (0 / 3 left, 1 / 2 right; side = the channel's bit 0)
    /// unless both its voices sound (state &gt; 3) and the other pair has one that does not; then <see cref="Pick"/> on
    /// the pair, the other voice of it, then the other pair, each taken when not a sample voice and the priority is at
    /// least its own.
    /// </summary>
    private Voice? Allocate(int side, int priority)
    {
        int d0 = side, d1 = side ^ 1;
        int here = Math.Min(_voices[d0].State, _voices[d0 ^ 3].State);
        int there = Math.Min(_voices[d1].State, _voices[d1 ^ 3].State);
        if (here > 3 && there <= 3)
            d0 = d1;
        d0 = Pick(d0, out int tie);
        if (Takes(d0, priority))
            return Accept(d0, tie);
        d0 ^= 3;
        if (Takes(d0, priority))
            return Accept(d0, tie);
        d0 = Pick(d0 ^ 1, out tie);
        if (Takes(d0, priority))
            return Accept(d0, tie);
        d0 ^= 3;
        return Takes(d0, priority) ? Accept(d0, tie) : null;
    }

    private bool Takes(int v, int priority) => (_voices[v].Flags & 8) == 0 && (sbyte)(priority - _voices[v].Priority) >= 0;

    private Voice Accept(int v, int tie)
    {
        _tie[tie] = v & 2;
        return _voices[v];
    }

    /// <summary><c>h0:4a330(v)</c>: of v and its pair partner v ^ 3 the lower state; on a tie the one whose bit 1 is not
    /// the pair's tie byte (the last voice taken on that pair).</summary>
    private int Pick(int v, out int tie)
    {
        tie = ((v - 1) & 2) != 0 ? 1 : 0;
        int d = (sbyte)(_voices[v].State - _voices[v ^ 3].State);
        if (d < 0)
            return v;
        if (d > 0)
            return v ^ 3;
        return (v & 2) != _tie[tie] ? v : v ^ 3;
    }

    /// <summary><c>h0:4a6e0</c>: the voice off its channel (the channel's count down), then CMD_FLUSH on its channel.</summary>
    private void Release(Voice v)
    {
        if (v.Chan is { } c && c.Number != 0x10)
            c.Active--;
        v.Chan = null;
        v.State = 0;
        v.Flags = 0;
        v.Priority = 0;
        _audio.Flush(v.Number);
    }

    /// <summary>
    /// <c>h0:4a36c</c>: the period from the note, the channel's bend offset and the instrument's fine tune, as a 16.16
    /// log2: x = 0x9FD77 − ((note·256 + bend + fine·256/24 − 0x2D00)·4/3)·16; the first pitch of a note walks down the
    /// blocks an octave each while x &gt; 0x8FD77 (kept as the voice's octave); x below 0x6F73D leaves the period 0.
    /// </summary>
    private int Pitch(Voice v)
    {
        var c = v.Chan!;
        var ins = v.Ins!;
        v.Period = 0;
        // the portamento part (voice bit 1, h0:4a384): no SECRET.MX event sets the bit (rule (b), never run, not ported)
        int d2 = (short)c.BendOffset;
        d2 += v.Note << 8;
        d2 += (short)((ins.Fine << 8) / 24);
        d2 -= 0x2D00;
        d2 = (short)(d2 * 4 / 3);
        d2 = -(d2 << 4) + 0x9FD77;
        int block = 0;
        if ((v.Flags & 0x10) == 0)
        {
            v.Octave = 0;
            while (d2 > 0x8FD77 && block + 1 < ins.Blocks.Length)
            {
                block++;
                v.Octave += 0x10000;
                d2 -= 0x10000;
            }
        }
        else
        {
            d2 -= v.Octave;
            block = v.Octave >> 16;
        }
        if (d2 >= 0x6F73D)
            v.Period = Exp(d2) & 0xFFFF;
        v.BlockIndex = block;
        return block;
    }

    /// <summary><c>h0:4a9c2</c>: 2^x for a 16.16 x: the table interpolated, (0x80000000 | m &lt;&lt; 15) &gt;&gt; (31 − e),
    /// rounded by the last bit out; 0 for e ≥ 32.</summary>
    public int Exp(int x)
    {
        int lo = x & 0xFFFF;
        int i = lo >> 8;
        int t0 = _image.ExpTable[i], t1 = _image.ExpTable[i + 1];
        int diff = (t1 - t0) & 0xFFFF;
        int frac = ((lo << 8) + 0x80) & 0xFFFF;
        int interp = (int)(((uint)diff * (uint)frac) >> 16);
        int sum = t0 + interp;
        bool x0 = sum > 0xFFFF;
        uint d1 = 0x80000000u | ((uint)(sum & 0xFFFF) << 15);
        int e = (x >> 16) & 0xFFFF;
        if (e >= 0x20)
            return 0;
        int shift = 31 - e;
        if (shift == 0)
            return (int)(d1 + (x0 ? 1u : 0u));
        bool carry = ((d1 >> (shift - 1)) & 1) != 0;
        return (int)((d1 >> shift) + (carry ? 1u : 0u));
    }

    /// <summary><c>h0:4a42c(delta, ms)</c>: the level step per tick, delta·1000 / (ms·50), at most the delta itself.</summary>
    private static int StepOf(int delta, int ms)
    {
        ms &= 0xFFFF;
        if (ms == 0)
            return delta;
        int a = Math.Abs(delta);
        uint q = (uint)((a & 0xFFFF) * 1000) / (uint)(ms * VBlank);
        if ((short)((a & 0xFFFF) - (int)(q & 0xFFFF)) < 0)
            return delta;
        return delta < 0 ? -(int)q : (int)q;
    }

    /// <summary><c>h0:4a202</c>: 0x40 × velocity / 128 (below 0x80) × level's high byte / 128 (below 0x80) × channel
    /// volume / 128 (below 0x80), at most 0x40.</summary>
    private int VolumeOf(Voice v)
    {
        int d0 = Master;
        if (v.Velocity < 0x80)
            d0 = ((d0 * v.Velocity) & 0xFFFF) >> 7;
        int hi = (v.Level >> 8) & 0xFF;
        if (hi < 0x80)
            d0 = ((d0 * hi) & 0xFFFF) >> 7;
        int cv = v.Chan!.Volume & 0xFF;
        if (cv < 0x80)
            d0 = ((d0 * cv) & 0xFFFF) >> 7;
        if ((short)(d0 - 0x41) >= 0)
            d0 = 0x40;
        return d0;
    }

    private static int Time(ushort[] t, int i) => t[2 * i];
    private static int LevelAt(ushort[] t, int i) => t[2 * i + 1];

    /// <summary>
    /// <c>h0:4a45e</c>, each voice each tick: the envelope (start: the attack table, else straight to sustain at the
    /// instrument's level; note off: the release table, else done; segments in ms, a linear step per tick; the
    /// release's end frees the voice next tick), then ADCMD_PERVOL with the period and <see cref="VolumeOf"/>.
    /// Sustaining voices send nothing unless their channel changed this tick.
    /// </summary>
    private void Update(Voice v, int dt)
    {
        if (v.Chan is not { } c)
            return;
        var ins = v.Ins!;
        v.EnvTime += dt;
        int volume;
        switch (v.State)
        {
            case 4:
                if ((c.Flags & 0x80) == 0 && (v.Flags & 2) == 0)
                    return;
                goto Out;
            case 1:
                Release(v);
                return;
            case 6:
                if (ins.Attack.Length == 0)
                {
                    v.Env = null;
                    v.State = 4;
                    v.Level = ins.Level;
                    v.EnvTime = dt;
                    goto Out;
                }
                v.Env = ins.Attack;
                v.EnvIndex = 0;
                v.Segs = ins.Attack.Length / 2;
                v.SegRemain = Time(v.Env, 0) << 8;
                v.State = 5;
                v.EnvTime = dt;
                v.Step = StepOf(LevelAt(v.Env, 0), Time(v.Env, 0));
                break;
            case 3:
                if (ins.Release.Length == 0)
                {
                    v.Env = null;
                    v.State = 1;
                    volume = 0;
                    goto Send;
                }
                v.Env = ins.Release;
                v.EnvIndex = 0;
                v.Segs = ins.Release.Length / 2;
                v.SegRemain = Time(v.Env, 0) << 8;
                v.State = 2;
                v.EnvTime = dt;
                v.Step = StepOf(LevelAt(v.Env, 0) - v.Level, Time(v.Env, 0));
                break;
        }
        if (v.State != 4)
        {
            if (dt - v.SegRemain >= 0)
            {
                v.Level = LevelAt(v.Env!, v.EnvIndex);
                v.Segs = (v.Segs - 1) & 0xFFFF;
                if (v.Segs == 0)
                {
                    if (v.State == 2)
                    {
                        v.State = 1;
                        volume = 0;
                        goto Send;
                    }
                    v.State = 4;
                    v.EnvTime = dt;
                    goto Out;
                }
                v.EnvIndex++;
                v.SegRemain = Time(v.Env!, v.EnvIndex) << 8;
                v.Step = StepOf(LevelAt(v.Env!, v.EnvIndex) - v.Level, Time(v.Env!, v.EnvIndex));
            }
            else
            {
                int l = v.Level + v.Step;
                v.Level = l < 0 ? 0 : l >= 0x8000 ? 0x8000 : l;
                v.SegRemain -= dt;
            }
        }
    Out:
        volume = VolumeOf(v);
        if ((c.Flags & 0x80) != 0)
        {
            v.Flags |= 0x10;
            Pitch(v);
        }
    Send:
        if (v.Period != 0)
            _audio.PerVol(v.Number, v.Period, volume);
        else
            _audio.PerVol(v.Number, 1000, 0);
    }
}

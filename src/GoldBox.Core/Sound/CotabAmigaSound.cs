namespace GoldBox.Core.Sound;

/// <summary>One digitised sound of Curse's Amiga <c>SOUNDS.GLB</c> (docs/re/sound.md section 8.2): its rate word and signed
/// 8-bit samples.</summary>
public sealed record CotabAmigaSample(int Rate, sbyte[] Data);

/// <summary>
/// The data Curse of the Azure Bonds Amiga v1.0's sound needs (docs/re/sound.md section 8): the eleven samples of
/// <c>SOUNDS.GLB</c>, the song library <c>CURSE.SLB</c> (its data part: the offset table, the songs), and from the
/// program's data hunk the three single-cycle waveforms (18, 54 and 108 bytes) and the 12-entry period table.
/// </summary>
public sealed class CotabAmigaSoundImage(IReadOnlyList<CotabAmigaSample> samples, int songCount, byte[] songs,
    sbyte[][] waves, ushort[] periods)
{
    public IReadOnlyList<CotabAmigaSample> Samples { get; } = samples;

    /// <summary>The library's song count (the header byte at 8).</summary>
    public int SongCount { get; } = songCount;

    /// <summary>The library after its 10-byte header: SongCount + 1 big-endian offset words (the last: the size), then
    /// the songs those offsets name, relative to the first song (the byte after the table).</summary>
    public byte[] Songs { get; } = songs;

    /// <summary>The three waveforms A (18 bytes), B (54) and C (108), sawtooth cycles at three resolutions.</summary>
    public sbyte[][] Waves { get; } = waves;

    /// <summary>The note period table (12 words, octave 5: 760 … 403).</summary>
    public ushort[] Periods { get; } = periods;

    public const int WaveA = 18, WaveB = 54, WaveC = 108;

    /// <summary>Song <paramref name="n"/>'s offset in <see cref="Songs"/>.</summary>
    public int SongOffset(int n) => TableSize + (Songs[2 * n] << 8 | Songs[2 * n + 1]);

    private int TableSize => 2 * (SongCount + 1);

    public void Validate()
    {
        if (Waves.Length != 3 || Waves[0].Length != WaveA || Waves[1].Length != WaveB || Waves[2].Length != WaveC)
            throw new FormatException("Curse Amiga sound: the three waveforms must be 18, 54 and 108 bytes");
        if (Periods.Length != 12)
            throw new FormatException("Curse Amiga sound: the period table has 12 words");
        if (SongCount < 0 || Songs.Length < TableSize) // PoD carries no song library (count 0, sound.md section 12)
            throw new FormatException("Curse Amiga sound: no song table");
        int size = Songs[2 * SongCount] << 8 | Songs[2 * SongCount + 1];
        if (TableSize + size > Songs.Length)
            throw new FormatException("Curse Amiga sound: the songs run past the library");
        for (int n = 0; n < SongCount; n++)
            if (SongOffset(n) + 14 > Songs.Length)
                throw new FormatException($"Curse Amiga sound: song {n} lies outside the library");
        if (Samples.Any(s => s.Rate <= 0))
            throw new FormatException("Curse Amiga sound: a sample has no rate");
    }
}

/// <summary>
/// Curse of the Azure Bonds Amiga v1.0's sound (docs/re/sound.md section 8): the command dispatcher <c>h0:2ed98</c> on the
/// program's sound words (the DOS cue words: 2–12 a sample, 13 / 16 / 17 songs 0 / 1 / 2, 14 the fanfare, 255 stop), the
/// sample player <c>h0:42056</c> (audio.device on channels 0 and 1), the song sequencer <c>h0:3ac12</c> run by the
/// music task every 10 ms on a 200 Hz clock, and the note routine <c>h0:424b8</c> that writes Paula directly. Rendered
/// through a <see cref="PaulaSynth"/> (PAL clock). Not thread-safe.
/// </summary>
public sealed class CotabAmigaSound : IAmigaGameSound
{
    /// <summary>
    /// The DOS cue's word: the same words (Cast 2 … missile 12, the title 13, Stop 255). The gate words 0 / 1 come only from
    /// the DOS program's disk loads and Ctrl-S (the Client's own mute), which the Amiga port does not send: null.
    /// </summary>
    public int? CueWord(SoundCue cue) => Word(cue);

    /// <inheritdoc cref="CueWord"/>
    public static int? Word(SoundCue cue) => cue switch
    {
        SoundCue.Stop => 255,
        SoundCue.GateOff or SoundCue.GateOn => null,
        _ => (int)cue - 1,
    };

    /// <summary>Command 18 (<c>h0:2ef54</c>) waits while a song voice is active (capped well past song 1's 3.88 s); 14
    /// waits until the fanfare's last hold ends (<c>h0:39d3c</c>).</summary>
    public double WaitSeconds(int word) => word switch { 18 => 10, 14 => 3, _ => 0 };

    public bool Waiting(int word) => word switch { 18 => SongPlaying, 14 => FanfareBusy, _ => false };

    public void StopAll() => StopSongs();

    private readonly CotabAmigaSoundImage _image;
    private readonly PaulaSynth _paula;
    private readonly double _sampleRate;
    private readonly sbyte[] _memory = new sbyte[MemorySize];
    private readonly Voice[] _voices = [new(), new(), new(), new(), new()];
    private long _rendered;          // output samples since the start: the clock
    private double _nextStep;        // the music task's next pass, in output samples
    private readonly List<(double At, Action Do)> _scheduled = [];
    private int _sampleEndChannels;  // channels audio.device stops when the sample has played (bits 0, 1)
    private double _sampleEnd = double.MaxValue;

    // The Paula memory the players address: the waveforms' and the sample buffer's copies (chip RAM in the program).
    private const int WaveABase = 0x100, WaveBBase = 0x200, WaveCBase = 0x300, SampleBase = 0x1000;
    /// <summary>The sample buffer: 0xE000 bytes allocated, of which min(0x2C00, length) are copied (<c>h0:420c2</c>).</summary>
    public const int SampleCopyLimit = 0x2C00;
    private const int MemorySize = SampleBase + 0xE000;

    /// <summary>The music task's pass: a timer request of 10 000 µs (<c>h0:3fff6</c>).</summary>
    public const double StepSeconds = 0.010;

    /// <summary>The sequencer clock: (seconds × 200) + µs / 5000 (<c>h0:3f89e</c>), 5 ms units.</summary>
    public const int ClockHz = 200;

    /// <summary>The wait clock of the fanfare: seconds × 72 + µs / 13 888 (<c>h0:3f83a</c>).</summary>
    public const int WaitClockHz = 72;

    /// <summary>The sample volume (<c>h0:420e2</c>, ioa_Volume 0x2D of 64).</summary>
    public const int SampleVolume = 0x2D;

    /// <summary>The sample period's clock (<c>h0:4209e</c>: (3 579 545 + rate / 2) / rate, the NTSC colour clock).</summary>
    public const int SamplePeriodClock = 0x369E99;

    private sealed class Voice
    {
        public int Time;    // +0: the next event's clock (0 = idle)
        public int Ptr;     // +4: the next byte in the library
        public int Tempo;   // +8: the duration divisor
        public int Rem;     // +A: the remainder carried
        public byte Vel;    // +C: the note velocity (0x84 sets it)
        public byte State;  // +D: 0 a repeated note's gap due, 1 sounding, 2 tied on, 3 off
    }

    public CotabAmigaSound(CotabAmigaSoundImage image, int sampleRate)
    {
        _image = image;
        _sampleRate = sampleRate;
        _paula = new PaulaSynth(a => (uint)a < MemorySize ? _memory[a] : (sbyte)0, sampleRate);
        image.Waves[0].CopyTo(_memory, WaveABase);
        image.Waves[1].CopyTo(_memory, WaveBBase);
        image.Waves[2].CopyTo(_memory, WaveCBase);
        // The start-up h0:42348: every channel volume 0, length 9, the first waveform, period 250 (no DMA).
        for (int c = 0; c < 4; c++)
        {
            Reg(c, 8, 0);
            Reg(c, 4, 9);
            _paula.Long(0xA0 + 16 * c, WaveABase);
            Reg(c, 6, 0xFA);
        }
    }

    /// <summary>The sound flag A4−0x4620 (start-up 1; commands 0 and 1 turn it off and on): off, no note or sample.</summary>
    public bool SoundOn { get; private set; } = true;

    /// <summary>The music flag A4−0x1A28: the sequencer only sounds its notes while it is set (the key beep clears it).</summary>
    public bool MusicOn { get; set; } = true;

    /// <summary>The song the sequencer loops (A4−0x1A2A; −1: none, as every command leaves it).</summary>
    public int LoopSong { get; private set; } = -1;

    /// <summary>A voice still has events (<c>h0:3a8c4</c> counts them): what command 18 waits on.</summary>
    public bool SongPlaying => _voices.Any(v => v.Time != 0);

    /// <summary>The fanfare's chords are still to come (the program waits in command 14 until its last hold ends).</summary>
    public bool FanfareBusy => _rendered < _fanfareEnd;

    private double _fanfareEnd;

    /// <summary>The A500 output filter (<see cref="PaulaSynth.Filter"/>).</summary>
    public bool Filter
    {
        get => _paula.Filter;
        set => _paula.Filter = value;
    }

    private double Seconds => _rendered / _sampleRate;
    private int Clock => (int)Math.Floor(Seconds * ClockHz);

    private void Reg(int channel, int offset, int value) => _paula.Word(0xA0 + 16 * channel + offset, value);

    /// <summary>
    /// The dispatcher <c>h0:2ed98(word)</c>: 0 sound off (when on), 1 sound on (when off), 2–12 sample word − 2, 13 / 16 /
    /// 17 PlaySong(0 / 1 / 2), 14 the fanfare, 255 stop the songs; 15, 18 and anything else do nothing here (18 is a
    /// wait for the song's end: <see cref="SongPlaying"/>).
    /// </summary>
    public void Command(int word)
    {
        switch (word)
        {
            case 0:
                if (SoundOn)
                    SetSound(false);
                break;
            case 1:
                if (!SoundOn)
                    SetSound(true);
                break;
            case >= 2 and <= 12:
                PlaySample(word - 2);
                break;
            case 13:
                PlaySong(0);
                break;
            case 14:
                Fanfare();
                break;
            case 16:
                PlaySong(1);
                break;
            case 17:
                PlaySong(2);
                break;
            case 255:
                StopSongs();
                break;
        }
    }

    /// <summary><c>h0:42482</c>: the flag; off silences the four channels (<c>h0:42456</c>).</summary>
    private void SetSound(bool on)
    {
        SoundOn = on;
        if (!on)
            Silence();
    }

    /// <summary><c>h0:42456</c>: every channel's volume 0, then DMACON off for all four.</summary>
    private void Silence()
    {
        for (int c = 0; c < 4; c++)
            Reg(c, 8, 0);
        _paula.Word(0x96, 0x000F);
        _sampleEndChannels = 0;
    }

    /// <summary>
    /// <c>h0:42056(1, entry)</c> after the GLIB read: with sound on, the sample's period (3 579 545 + rate / 2) / rate,
    /// a running one aborted, min(0x2C00, length) bytes copied to the buffer, then one CMD_WRITE each on channels 0 and
    /// 1 (volume 45, one cycle). audio.device stops each channel when the cycle has played.
    /// </summary>
    private void PlaySample(int index)
    {
        if (!SoundOn || (uint)index >= (uint)_image.Samples.Count)
            return;
        var s = _image.Samples[index];
        int period = (SamplePeriodClock + (s.Rate >> 1)) / s.Rate;
        int length = Math.Min(SampleCopyLimit, s.Data.Length);
        Array.Copy(s.Data, 0, _memory, SampleBase, length);
        int words = s.Data.Length >> 1;
        for (int c = 0; c < 2; c++)
        {
            _paula.Word(0x96, 1 << c); // AbortIO of the last write
            _paula.Long(0xA0 + 16 * c, SampleBase);
            Reg(c, 4, words);
            Reg(c, 6, period);
            Reg(c, 8, SampleVolume);
            _paula.Word(0x96, 0x8000 | 1 << c);
        }
        _sampleEndChannels = 3;
        _sampleEnd = _rendered + 2.0 * words * period / PaulaSynth.PalClock * _sampleRate;
    }

    /// <summary><c>h0:3abca(n)</c>: stop (<c>h0:3a898</c>), then song n from now when it is in the library.</summary>
    public void PlaySong(int n)
    {
        int keep = LoopSong;
        StopSongs();
        if (n >= 0 && n < _image.SongCount)
            StartSong(n, Math.Max(1, Clock));
        LoopSong = keep;
    }

    /// <summary><c>h0:3a898</c>: no loop, every voice idle, the channels silenced.</summary>
    public void StopSongs()
    {
        LoopSong = -1;
        foreach (var v in _voices)
            v.Time = 0;
        Silence();
    }

    /// <summary><c>h0:3aaee(n, time)</c>: each of the song's voices from its offset, velocity from the header, off.</summary>
    private void StartSong(int n, int time)
    {
        var d = _image.Songs;
        int song = _image.SongOffset(n);
        int tempo = TempoDivisor(d[song] << 8 | d[song + 1]);
        for (int v = 0; v < d[song + 3] && v < _voices.Length; v++)
        {
            var x = _voices[v];
            x.Vel = d[song + 2];
            x.State = 3;
            x.Tempo = tempo;
            x.Ptr = song + 14 + (d[song + 4 + 2 * v] << 8 | d[song + 5 + 2 * v]);
            x.Rem = 0;
            x.Time = time;
        }
    }

    /// <summary><c>h0:3a93a(w)</c>: 105·w / 24 000 (the constant <c>h0:3f8dc</c> 12 000, doubled).</summary>
    public static int TempoDivisor(int w) => (int)(105L * w / 24000);

    /// <summary>
    /// <c>h0:3a962(code)</c>: 0x6900 shifted right by the low three bits; bit 3: ×1.5 (halved, then ×3); bits 4–5 (k =
    /// 2, 4, 6): × k / (k + 1), the quotient first.
    /// </summary>
    public static int Duration(int code)
    {
        int d = 0x6900 >> (code & 7);
        if ((code & 8) != 0)
            d = (d >> 1) * 3 & 0xFFFF;
        if ((code & 0x30) != 0)
        {
            int k = (code & 0x30) >> 3;
            d = d / (k + 1) * k & 0xFFFF;
        }
        return d;
    }

    /// <summary>
    /// The sequencer pass <c>h0:3ac12(time)</c>: each voice due (time ≠ 0 and ≤ now) takes one event. A repeated note's
    /// gap (state 0) stops the note for one unit. Commands (≥ 0x81, 2 bytes): 0x81 stops the note (its channel byte is
    /// read by nothing), 0x84 sets the velocity. 0xFF ends the voice. A note or rest (0x80) adds its duration / tempo to
    /// the time (the remainder carried); a note sounds unless tied on (state 2) or the music flag is clear; bit 6 of its
    /// code ties it to the next, a next note of the same pitch takes one unit off for the gap. When a voice ended and
    /// none is left the loop song restarts, or the channels are silenced.
    /// </summary>
    private void Step(int now)
    {
        var d = _image.Songs;
        bool ended = false;
        for (int c = 0; c < _voices.Length; c++)
        {
            var v = _voices[c];
            if (v.Time == 0 || v.Time > now)
                continue;
            if (v.State == 0)
            {
                if (MusicOn)
                    Note(c, 0, -1);
                v.State = 3;
                v.Time++;
                continue;
            }
            while (d[v.Ptr] > 0x80 && d[v.Ptr] != 0xFF)
            {
                if (d[v.Ptr] == 0x81)
                {
                    if (MusicOn && v.State < 3)
                        Note(c, 0, -1);
                    v.State = 3;
                }
                else if (d[v.Ptr] == 0x84)
                    v.Vel = d[v.Ptr + 1];
                v.Ptr += 2;
            }
            if (d[v.Ptr] == 0xFF)
            {
                v.Time = 0;
                if (MusicOn && v.State < 3)
                    Note(c, 0, -1);
                v.State = 3;
                ended = true;
                continue;
            }
            int note = d[v.Ptr], code = d[v.Ptr + 1];
            int dur = Duration(code);
            v.Time += dur / v.Tempo;
            v.Rem = (v.Rem + dur % v.Tempo) & 0xFFFF;
            if (v.Rem >= v.Tempo)
            {
                v.Time++;
                v.Rem -= v.Tempo;
            }
            if (note == 0x80)
            {
                if (MusicOn && v.State < 3)
                    Note(c, 0, -1);
                v.State = 3;
            }
            else
            {
                if (v.State != 2 && MusicOn)
                {
                    if (v.State < 3)
                        Note(c, 0, -1);
                    Note(c, note, v.Vel);
                }
                if ((code & 0x40) != 0)
                    v.State = 2;
                else if (d[v.Ptr] == d[v.Ptr + 2])
                {
                    v.Time--;
                    v.State = 0;
                }
                else
                    v.State = 1;
            }
            v.Ptr += 2;
        }
        if (ended && !SongPlaying)
        {
            if (LoopSong >= 0)
                StartSong(LoopSong, now);
            else
                Silence();
        }
    }

    /// <summary>
    /// <c>h0:425f8(channel, note, velocity)</c>: velocity &lt; 0 stops; else the period table's entry for note mod 12,
    /// shifted for the octave note / 12 − 5 (at most two octaves either way), to <see cref="Tone"/>.
    /// </summary>
    private void Note(int channel, int note, int velocity)
    {
        if (velocity < 0)
        {
            Tone(channel, 0, 0);
            return;
        }
        int period = _image.Periods[note % 12];
        int octave = note / 12 - 5;
        if (octave < 0)
            period = period << Math.Min(2, -octave) & 0xFFFF;
        else if (octave > 0)
            period >>= Math.Min(2, octave);
        Tone(channel, period, velocity);
    }

    /// <summary>
    /// <c>h0:424b8(channel, period, velocity)</c>, Paula written directly: nothing with sound off or a channel past 3;
    /// period or velocity 0: volume 0 and DMA off. Else period &lt; 375: waveform A (9 words) at the period; &lt; 750:
    /// B (27 words) at (period + 1) / 3; else C (54 words) at (period + 3) / 6; volume velocity / 8 + 3; DMA on.
    /// </summary>
    public void Tone(int channel, int period, int velocity)
    {
        if (!SoundOn || (uint)channel > 3)
            return;
        if (period == 0 || velocity == 0)
        {
            Reg(channel, 8, 0);
            _paula.Word(0x96, 1 << channel);
            _sampleEndChannels &= ~(1 << channel);
            return;
        }
        if (period < 0x177)
        {
            _paula.Long(0xA0 + 16 * channel, WaveABase);
            Reg(channel, 4, 9);
            Reg(channel, 6, period);
        }
        else if (period < 0x2EE)
        {
            _paula.Long(0xA0 + 16 * channel, WaveBBase);
            Reg(channel, 4, 0x1B);
            Reg(channel, 6, (period + 1) / 3);
        }
        else
        {
            _paula.Long(0xA0 + 16 * channel, WaveCBase);
            Reg(channel, 4, 0x36);
            Reg(channel, 6, (period + 3) / 6);
        }
        Reg(channel, 8, ((short)velocity >> 3) + 3);
        _paula.Word(0x96, 0x8000 | 1 << channel);
        _sampleEndChannels &= ~(1 << channel); // the channel is the note's now
    }

    /// <summary>
    /// Command 14 (<c>h0:2ee2e</c>): the channels silenced, then five chords on channels 0–2 at velocity 0x7F, each held
    /// 2 × 7 ticks of the 72 Hz clock (<c>h0:39d3c</c>), the last 8 × 7, then silence. The program waits in it; here
    /// the chords are timed from the command.
    /// </summary>
    private void Fanfare()
    {
        Silence();
        int[][] chords = [[0x2F8, 0x7EC, 0xBE0], [0x1FB, 0x5F0, 0x7EC], [0x17C, 0x3F6, 0x5F0], [0xFD, 0x2F8, 0x3F6],
            [0xBE, 0x1FB, 0x2F8]];
        int[] holds = [2, 2, 2, 2, 8];
        // The wait counts whole ticks of the 72 Hz clock from the one it starts in.
        int tick = (int)Math.Floor(Seconds * WaitClockHz);
        for (int i = 0; i < chords.Length; i++)
        {
            var chord = chords[i];
            Schedule(tick, () =>
            {
                for (int c = 0; c < 3; c++)
                    Tone(c, chord[c], 0x7F);
            });
            tick += 7 * holds[i];
        }
        Schedule(tick, Silence);
        _fanfareEnd = Math.Max(_rendered, tick / (double)WaitClockHz * _sampleRate);
    }

    /// <summary>
    /// The key beep <c>h0:39d72</c> (docs/re/sound.md section 8.4): the music flag off (<c>h0:3a8f2(0)</c>), channel 2 at period
    /// 0x12D, velocity 0x7F, until the 72 Hz clock is 5 past its reading at the call, then the channel off until 6 past,
    /// then the music flag on. The program waits in it (about 83 ms); here it is timed from the call. Its callers: the
    /// text prompt (a mouse click, Return on an empty field, a key that is not printable or past the field's length),
    /// the number prompt (a value out of range), the yes/no prompt (when it opens, and a key other than Y / N), and the
    /// insert-disk requester (not the Client's: no disks).
    /// </summary>
    public void Beep()
    {
        int tick = (int)Math.Floor(Seconds * WaitClockHz);
        MusicOn = false;
        Tone(2, 0x12D, 0x7F);
        Schedule(tick + 5, () => Tone(2, 0, 0));
        Schedule(tick + 6, () => MusicOn = true);
    }

    private void Schedule(int waitTick, Action action)
    {
        double at = Math.Max(_rendered, waitTick / (double)WaitClockHz * _sampleRate);
        _scheduled.Add((at, action));
        _scheduled.Sort((a, b) => a.At.CompareTo(b.At));
    }

    /// <summary>Adds the left (channels 0, 3) and right (1, 2) outputs to the buffers, running the music task.</summary>
    public void Render(Span<float> left, Span<float> right)
    {
        int i = 0;
        double perStep = StepSeconds * _sampleRate;
        while (i < left.Length)
        {
            if (_rendered >= _nextStep)
            {
                Step(Clock);
                _nextStep += perStep;
            }
            while (_scheduled.Count > 0 && _scheduled[0].At <= _rendered)
            {
                var a = _scheduled[0].Do;
                _scheduled.RemoveAt(0);
                a();
            }
            if (_sampleEndChannels != 0 && _rendered >= _sampleEnd)
            {
                _paula.Word(0x96, _sampleEndChannels);
                _sampleEndChannels = 0;
            }
            double until = Math.Min(_nextStep, Math.Min(_scheduled.Count > 0 ? _scheduled[0].At : double.MaxValue,
                _sampleEndChannels != 0 ? _sampleEnd : double.MaxValue));
            int n = (int)Math.Clamp(Math.Ceiling(until - _rendered), 1, left.Length - i);
            _paula.Render(left.Slice(i, n), right.Slice(i, n));
            _rendered += n;
            i += n;
        }
    }
}

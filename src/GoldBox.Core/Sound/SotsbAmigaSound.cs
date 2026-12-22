namespace GoldBox.Core.Sound;

/// <summary>
/// audio.device's channels as the SotSB MX player uses them (docs/re/sound.md section 10.4), on a <see cref="PaulaSynth"/>.
/// Hardware and device model, not read in the program: a CMD_WRITE on a silent channel starts at once (its period
/// and volume with ADIOF_PERVOL), else it waits behind the ones queued; a write plays its cycles (0: until flushed),
/// then the next queued one starts at the pass's end, or the channel's DMA goes off when none is left. ADCMD_PERVOL
/// sets the period and volume at once; CMD_FLUSH drops the queue and switches the DMA off, and the player then writes
/// AUDxPER 1 and AUDxVOL 0 itself. The LED bit is the synth's filter.
/// </summary>
public sealed class AudioDeviceSynth : ISotsbMxAudio
{
    private sealed record Request(int Address, int Length, bool PerVol, int Period, int Volume, int Cycles);

    private readonly PaulaSynth _paula;
    private readonly sbyte[] _memory;
    private readonly int[][] _blocks;                 // [slot][block] address
    private readonly List<Request>[] _queue = [[], [], [], []];
    private readonly int[] _left = new int[4];        // cycles left of the playing request (0: endless)

    public AudioDeviceSynth(SotsbMxImage image, int sampleRate)
    {
        _blocks = new int[64][];
        int size = 0x100;
        foreach (var ins in image.Instruments)
            foreach (var b in ins.Blocks)
                size += (b.Data.Length + 1) & ~1;
        _memory = new sbyte[size];
        int at = 0x100;
        foreach (var ins in image.Instruments)
        {
            _blocks[ins.Slot] = new int[ins.Blocks.Length];
            for (int k = 0; k < ins.Blocks.Length; k++)
            {
                _blocks[ins.Slot][k] = at;
                ins.Blocks[k].Data.CopyTo(_memory, at);
                at += (ins.Blocks[k].Data.Length + 1) & ~1;
            }
        }
        _paula = new PaulaSynth(a => (uint)a < (uint)_memory.Length ? _memory[a] : (sbyte)0, sampleRate)
        {
            PassEnded = PassEnded,
        };
    }

    /// <summary>The device over one memory of samples, for a player that names its writes by address (Champions,
    /// <see cref="CokAmigaSound"/>).</summary>
    public AudioDeviceSynth(sbyte[] memory, int sampleRate)
    {
        _blocks = [];
        _memory = memory;
        _paula = new PaulaSynth(a => (uint)a < (uint)_memory.Length ? _memory[a] : (sbyte)0, sampleRate)
        {
            PassEnded = PassEnded,
        };
    }

    public bool Filter
    {
        get => _paula.Filter;
        set => _paula.Filter = value;
    }

    public int Mute
    {
        get => _paula.Mute;
        set => _paula.Mute = value;
    }

    /// <summary>The LED's last state the player wrote (true: on).</summary>
    public bool LedOn { get; private set; } = true;

    private void Reg(int channel, int offset, int value) => _paula.Word(0xA0 + 16 * channel + offset, value);

    public void Write(int channel, bool perVol, int slot, int block, int offset, int length, int period, int volume, int cycles)
        => WriteAt(channel, perVol, _blocks[slot][block] + offset, length, period, volume, cycles);

    /// <summary>CMD_WRITE of the bytes at <paramref name="address"/>.</summary>
    public void WriteAt(int channel, bool perVol, int address, int length, int period, int volume, int cycles)
    {
        var r = new Request(address, length, perVol, period, volume, cycles);
        _queue[channel].Add(r);
        if (_queue[channel].Count == 1)
            Begin(channel, r);
    }

    private void Begin(int channel, Request r)
    {
        if (r.PerVol)
        {
            Reg(channel, 6, r.Period);
            Reg(channel, 8, r.Volume);
        }
        _paula.Long(0xA0 + 16 * channel, r.Address);
        Reg(channel, 4, r.Length >> 1);
        _left[channel] = r.Cycles;
        _paula.Word(0x96, 0x8000 | 1 << channel);
    }

    private void PassEnded(int channel)
    {
        var q = _queue[channel];
        if (q.Count == 0)
        {
            _paula.Word(0x96, 1 << channel);
            return;
        }
        if (_left[channel] == 0 || --_left[channel] > 0)
            return; // the same request again
        q.RemoveAt(0);
        if (q.Count == 0)
        {
            _paula.Word(0x96, 1 << channel);
            return;
        }
        var r = q[0];
        if (r.PerVol)
        {
            Reg(channel, 6, r.Period);
            Reg(channel, 8, r.Volume);
        }
        _paula.Long(0xA0 + 16 * channel, r.Address);
        Reg(channel, 4, r.Length >> 1);
        _left[channel] = r.Cycles;
    }

    public void PerVol(int channel, int period, int volume)
    {
        Reg(channel, 6, period);
        Reg(channel, 8, volume);
    }

    /// <summary>A write is playing on the channel.</summary>
    public bool Playing(int channel) => _queue[channel].Count > 0;

    /// <summary>ADCMD_FINISH for a voice at its end: all its writes go and the channel's DMA is off. (audio.device ends only
    /// the write being played: a repeat part queued behind it would start then and sound for ever, original-bugs.md.)</summary>
    public void Finish(int channel)
    {
        if (_queue[channel].Count == 0)
            return;
        _queue[channel].Clear();
        _paula.Word(0x96, 1 << channel);
    }

    public void Flush(int channel)
    {
        _queue[channel].Clear();
        _paula.Word(0x96, 1 << channel);
        Reg(channel, 6, 1);
        Reg(channel, 8, 0);
    }

    public void Led(bool on)
    {
        LedOn = on;
        _paula.Filter = on;
    }

    public void Render(Span<float> left, Span<float> right) => _paula.Render(left, right);
}

/// <summary>
/// Secret of the Silver Blades Amiga v1.0's sound (docs/re/sound.md section 10): the dispatcher <c>h0:31c2c</c> on the program's
/// sound words, Curse's sample player and song sequencer (<see cref="CotabAmigaSound"/>, the same <c>SOUNDS.GLB</c>) for
/// the samples, and the MX player (<see cref="SotsbMxPlayer"/>, <c>SECRET.MX</c>) for the seven tracks, run each
/// vertical blank (the PAL frame, <see cref="AmigaMusic.TickHz"/>). Words: 0 sound off, 1 on, 2 wait for the track's
/// end then stop it, 3–13 sample word − 3, 14–20 track word − 14 (0 the title, 1 the fight, 2 the loot, 3 training,
/// 4 the party destroyed, 5 / 6 big pictures 117 / 118), 255 stop Curse's songs; every word but 2 first stops a track
/// that was started. Not thread-safe.
/// </summary>
public sealed class SotsbAmigaSound : IAmigaGameSound
{
    /// <summary>
    /// The DOS cue's word: the DOS sample words 2–12 + 1 (the callers' pushes, docs/re/sound.md section 10.1), Stop 255. The gate
    /// words (disk loads, Ctrl-S) and the DOS tunes 13 / 14 (no SotSB caller, section 9.4) have none.
    /// </summary>
    public int? CueWord(SoundCue cue) => cue switch
    {
        SoundCue.Stop => 255,
        var c when (int)c - 1 is >= 2 and <= 12 => (int)c,
        _ => null,
    };

    /// <summary>Word 2 waits for the track's end (h0:31c8e; the longest track after the title is about 7 s).</summary>
    public double WaitSeconds(int word) => word == 2 ? 20 : 0;

    public bool Waiting(int word) => word == 2 && TrackPlaying;

    public void StopAll() => Command(255);

    private readonly CotabAmigaSound _samples;
    private readonly SotsbMxPlayer _mx;
    private readonly AudioDeviceSynth _device;
    private readonly int _sampleRate;
    private double _rendered, _nextTick;
    private bool _tune;          // A4−0x34D0: a track was started (cleared by the stop h0:31b84)
    private bool _savedSound;    // A4−0x34D1: the sample player's flag when the track started
    private bool _stopAtEnd;     // word 2 waiting for the track's end

    public SotsbAmigaSound(CotabAmigaSoundImage samples, SotsbMxImage music, int sampleRate)
    {
        _sampleRate = sampleRate;
        _samples = new CotabAmigaSound(samples, sampleRate);
        _device = new AudioDeviceSynth(music, sampleRate);
        _mx = new SotsbMxPlayer(music, _device);
        _lastWord = 13 + music.Tracks.Length;
    }

    // The last track word: 20 for SotSB's seven tracks; PoD's dispatcher h0:2faf0 takes 0-21 for pod.mx's eight
    // (docs/re/sound.md section 12).
    private readonly int _lastWord;

    /// <summary>Word 2 is still waiting for the track to end (the program waits in it).</summary>
    public bool TrackPlaying => _stopAtEnd || (_tune && _mx.Playing);

    /// <summary>The fanfare / song wait of Curse's player (none of SotSB's words wait on it but 2 without a track).</summary>
    public bool SongPlaying => _samples.SongPlaying;

    public bool SoundOn => _samples.SoundOn;

    /// <summary>The A500 output filter while no track holds the LED off (<see cref="PaulaSynth.Filter"/>).</summary>
    public bool Filter
    {
        get => _samples.Filter;
        set
        {
            _mx.LedAtStart = value;
            if (!_tune)
                _device.Led(value);
            _samples.Filter = _device.LedOn;
        }
    }

    /// <summary>
    /// The key beep <c>h0:3de30</c> (read s169): Curse's <c>h0:39d72</c> byte for byte but for its stub offsets (the
    /// music flag off, channel 2 at period 0x12D velocity 0x7F for 5 ticks of the 72 Hz clock, off until 6), with
    /// Curse's nine callers at the same places (the text, number and yes/no prompts h0:3e32e, 3e376, 3e41a, 3e582,
    /// 3e7a2, 3e7fe, 3e842; the insert-disk requester h0:3f392, 3f44a); docs/re/sound.md section 10.1.
    /// </summary>
    public void Beep() => _samples.Beep();

    /// <summary>A4 −0x34D2, the music flag (set at start-up, h0:31e1c).</summary>
    public bool MusicOn { get; private set; } = true;

    /// <summary>
    /// Ctrl-T (key 0x14: the key readers h0:3c4c, h0:17a92 / 17ab8, h0:212e2) calls <c>h0:31e56</c> (read s169): the
    /// music flag A4 −0x34D2 flipped, then with <c>SECRET.MX</c> loaded (always here: the importer needs it) the MX
    /// master volume request <c>$60678</c> := 0x40 when on, 0 when off, its flag <c>$6067B</c> set (the next tick
    /// applies it, <see cref="SotsbMxPlayer.RequestMaster"/>). Samples are not touched (Ctrl-S's flag is theirs).
    /// </summary>
    public void ToggleMusic()
    {
        MusicOn = !MusicOn;
        _mx.RequestMaster(MusicOn ? 0x40 : 0);
    }

    /// <summary>
    /// <c>h0:31c2c(word)</c>: words 0–20 and 255; anything else returns. Every word but 2 first calls the stop
    /// <c>h0:31b84</c>.
    /// </summary>
    public void Command(int word)
    {
        if ((word < 0 || word > _lastWord) && word != 255)
            return;
        if (word != 2)
            StopTrack();
        switch (word)
        {
            case 0:
            case 1:
                _samples.Command(word); // h0:31c62 / 31c72: the flag toggled when on / off (h0:31e3e)
                break;
            case 2:
                // h0:31c82: with a track playing, wait while $6067A bit 0 is set, then the stop; without one, Curse's
                // wait for the song (h0:3ea44 / 3ea9a). Then the four channels silenced (h0:46dcc).
                if (_tune && _mx.Playing)
                    _stopAtEnd = true;
                else
                    StopTrack();
                break;
            case >= 3 and <= 13:
                _samples.Command(word - 1); // Curse's words 2–12: sample word − 3 (h0:31cb4, the player h0:471b4)
                break;
            case >= 14 when word <= _lastWord:
                PlayTrack(word - 14);
                break;
            case 255:
                _samples.Command(255); // h0:31c5a -> h0:3ea18, Curse's song stop
                break;
        }
    }

    /// <summary>
    /// <c>h0:31bb0(n)</c> with SECRET.MX loaded: the sample player's flag kept, its channels silenced and its flag
    /// cleared (<c>h0:46dcc</c>, <c>h0:46df8(0)</c>; its audio.device closed, <c>h0:46d28</c>), then the MX player's
    /// select and start; the track flag set.
    /// </summary>
    private void PlayTrack(int n)
    {
        _savedSound = _samples.SoundOn;
        if (_samples.SoundOn)
            _samples.Command(0);
        if (!_mx.Select(n))
            return; // "Song not found %d" (h0:31c06)
        _mx.Start();
        _tune = true;
    }

    /// <summary><c>h0:31b84</c>: when a track was started: the MX player paused and closed, the sample player's
    /// audio.device opened again and its flag put back (<c>h0:46bac</c>, <c>h0:46df8</c>); the track flag cleared.</summary>
    private void StopTrack()
    {
        _stopAtEnd = false;
        if (!_tune)
            return;
        _mx.Pause();
        _mx.Close();
        if (_savedSound && !_samples.SoundOn)
            _samples.Command(1);
        _tune = false;
    }

    public void Render(Span<float> left, Span<float> right)
    {
        int i = 0;
        double perTick = _sampleRate / AmigaMusic.TickHz;
        while (i < left.Length)
        {
            if (_rendered >= _nextTick)
            {
                _mx.Tick();
                _nextTick += perTick;
                _samples.Filter = _device.LedOn; // CIA-A's LED filters the whole output
                if (_stopAtEnd && !_mx.Playing)
                    StopTrack();
            }
            int n = (int)Math.Clamp(Math.Ceiling(_nextTick - _rendered), 1, left.Length - i);
            _samples.Render(left.Slice(i, n), right.Slice(i, n));
            _device.Render(left.Slice(i, n), right.Slice(i, n));
            _rendered += n;
            i += n;
        }
    }
}

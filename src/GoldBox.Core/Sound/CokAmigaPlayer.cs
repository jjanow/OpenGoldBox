namespace GoldBox.Core.Sound;

/// <summary>A sample of the player (an IFF 8SVX): its header words and its body (all octaves, the shortest first).</summary>
/// <param name="OneShot">Bytes played once (octave 1).</param>
/// <param name="Repeat">Bytes then repeated (0: none).</param>
/// <param name="PerCycle">Samples per cycle of octave 1; 0: the sample has a fixed <paramref name="Rate"/>.</param>
/// <param name="Volume">16.16 volume (0x10000 full).</param>
public sealed record CokAmigaSample(string Name, int OneShot, int Repeat, int PerCycle, int Rate, int Octaves, int Volume, sbyte[] Data);

/// <summary>An envelope: the bytes the player steps through (docs/re/sound.md section 14.4).</summary>
public sealed record CokAmigaEnvelope(string Name, byte[] Data);

/// <summary>An instrument: indexes of its period and volume envelopes (−1: none) and its sample.</summary>
public sealed record CokAmigaInstrument(string Name, int Period, int Volume, int Sample);

/// <summary>The song (an IFF SMUS): the clock's step per vertical blank, the instrument register (indexes into the
/// image's instruments) and the tracks' two-byte events.</summary>
public sealed record CokAmigaSong(int Tempo, int[] Instruments, byte[][] Tracks);

/// <summary>
/// Champions of Krynn Amiga v1.0's sound data (docs/re/sound.md section 14): the <c>Sound</c> drawer as the program resolves
/// it, and the names its sound words play. <see cref="Periods"/> are 128 longs, <see cref="Durations"/> 64 words
/// (<c>periodTable</c>); <see cref="Words"/>[w] names the sample, instrument or song ("krynn") of sound word w, "" none.
/// </summary>
public sealed record CokAmigaSoundImage(uint[] Periods, ushort[] Durations, IReadOnlyList<CokAmigaSample> Samples,
    IReadOnlyList<CokAmigaEnvelope> Envelopes, IReadOnlyList<CokAmigaInstrument> Instruments, CokAmigaSong Song,
    IReadOnlyList<string> Words)
{
    /// <summary>The song's name (sound word 23).</summary>
    public const string SongName = "krynn";
    public const int WordCount = 24;

    /// <summary>The name of <see cref="Song"/> in <see cref="Words"/>.</summary>
    public string FirstSong { get; init; } = SongName;

    /// <summary>Further songs by name (Death Knights of Krynn has seven, docs/re/sound.md section 15; Champions one).</summary>
    public IReadOnlyList<(string Name, CokAmigaSong Song)> MoreSongs { get; init; } = [];

    /// <summary>All songs, <see cref="Song"/> first.</summary>
    public IEnumerable<(string Name, CokAmigaSong Song)> Songs => MoreSongs.Prepend((FirstSong, Song));

    /// <summary>The number of sound words of this image's game.</summary>
    public int Count { get; init; } = WordCount;

    /// <summary>Fails when an index, a table or a sample's lengths lie outside the data.</summary>
    public void Validate()
    {
        static FormatException Bad(string what) => new("Champions Amiga sound: " + what);
        if (Periods.Length != 128 || Durations.Length != 64 || Words.Count != Count)
            throw Bad("a table's size");
        foreach (var s in Samples)
        {
            long total = 0;
            if (s.OneShot < 0 || s.Repeat < 0 || s.PerCycle is < 0 or > 0xFFFF || s.Octaves is < 1 or > 16 || s.Rate is < 0 or > 0xFFFF)
                throw Bad($"sample {s.Name}'s header");
            if (s.Rate == 0 && (s.Repeat == 0 || s.PerCycle == 0))
                throw Bad($"sample {s.Name}'s rate"); // the player would divide by it
            for (int o = 0; o < s.Octaves; o++)
                total += (long)(s.OneShot + s.Repeat) << o;
            if (total > s.Data.Length || total == 0)
                throw Bad($"sample {s.Name}'s length");
        }
        foreach (var i in Instruments)
            if (i.Sample < 0 || i.Sample >= Samples.Count || i.Period < -1 || i.Period >= Envelopes.Count
                || i.Volume < -1 || i.Volume >= Envelopes.Count)
                throw Bad($"instrument {i.Name}");
        foreach (var i in Instruments)
            if ((i.Period >= 0 && !Ends(Envelopes[i.Period].Data, false)) || (i.Volume >= 0 && !Ends(Envelopes[i.Volume].Data, true)))
                throw Bad($"an envelope of {i.Name}");
        foreach (var (name, song) in Songs)
            if (song.Instruments.Length is 0 or > 16 || song.Instruments.Any(i => i < 0 || i >= Instruments.Count)
                || song.Tracks.Length is 0 or > 7 || song.Tracks.Any(t => t.Length % 2 != 0) || song.Tempo <= 0)
                throw Bad($"the song {name}");
        foreach (var w in Words)
            if (w.Length > 0 && Songs.All(s => s.Name != w) && !Samples.Any(s => s.Name == w) && !Instruments.Any(i => i.Name == w))
                throw Bad($"no sound named {w}");
    }

    // Whether the player's walk through an envelope stays in its bytes and never goes round without a tick passing.
    private static bool Ends(byte[] d, bool level)
    {
        var seen = new HashSet<int>();   // all steps
        var now = new HashSet<int>();    // the steps since the last tick
        for (int p = 0; ;)
        {
            if (p < 0 || p + 1 >= d.Length || !now.Add(p))
                return false;
            byte op = d[p], arg = d[p + 1];
            if (op == 0xFF)
            {
                if (level || arg <= 1)
                    return true;
                if (p + 3 >= d.Length)
                    return false;
                p += 4;
            }
            else if (op == 0xFE)
                p += 2 - 2 * (arg + 1);
            else
            {
                if (!level || op != 0)
                {
                    if (!seen.Add(p))
                        return true; // round again, a tick at least each time
                    now.Clear();
                }
                p += 2;
            }
        }
    }
}

/// <summary>What the player asks of audio.device, by channel (0–3) and sample (index into the image's samples).</summary>
public interface ICokAmigaAudio
{
    /// <summary>CMD_WRITE with ADIOF_PERVOL: queued behind the channel's other writes; 0 cycles: until finished.</summary>
    void Write(int channel, int sample, int offset, int length, int period, int volume, int cycles);

    /// <summary>ADCMD_PERVOL: the period and volume now.</summary>
    void PerVol(int channel, int period, int volume);

    /// <summary>ADCMD_FINISH: the write being played ended now (the next queued one starts).</summary>
    void Finish(int channel);
}

/// <summary>
/// Champions of Krynn Amiga v1.0's player "SoundX" (docs/re/sound.md section 14): the sound words <c>h43:190e</c> and the
/// interrupt player hunk 94 (<c>h94:16</c>, once per vertical blank), checked request for request against the program's
/// own code (CokAmigaSoundTests). Eight voices over four channels; a new voice takes a free channel, else the one that
/// ends first.
/// </summary>
public sealed class CokAmigaPlayer
{
    /// <summary>The clock the player divides by a sample's rate: NTSC's, on every machine (<c>h94:312</c>, <c>:40c</c>).</summary>
    public const uint Clock = 0x369E9A;

    /// <summary>Not a word of the program's: the switch off, what plays plays on (Death Knights' word 252).</summary>
    internal const int Mute = -1;

    private const int StartBit = 0x10;

    // A sound in memory (the 16-byte node): its flags byte (+0xE; bit 4 = to start, for the song: playing).
    private sealed class Item(string name, int instrument, int sample, CokAmigaSong? song)
    {
        public readonly string Name = name;
        public readonly int Instrument = instrument, Sample = sample;
        public readonly CokAmigaSong? Song = song;
        public readonly Track[] Tracks = [.. (song?.Tracks ?? []).Select(t => new Track(t))];
        public int Playing;                          // the song's +0x48: a bit per track not ended
        public bool Loaded;                          // the song is in memory (only asked for the program's tempo)
        public byte Flags = (byte)(song is not null ? 1 : instrument >= 0 ? 2 : 4);
    }

    private sealed class Track(byte[] data)
    {
        public readonly byte[] Data = data;
        public uint Time;
        public int At, Instrument;
        public byte Volume = 0x80; // +8, set at the load (h43:b32)
    }

    private sealed class Voice
    {
        public bool Used, Pending;
        public int Sample, OneAt, OneLength, LoopAt, LoopLength;
        public uint End;
        public int PeriodEnv = -1, PeriodAt, VolumeEnv = -1, VolumeAt;
        public ushort Period, Level;                 // +0x22, +0x2E (8.8: the high byte is the volume)
        public ushort BaseLevel;                     // +0x2C
        public short PeriodStep, LevelStep;          // +0x24, +0x30
        public byte PeriodCount, LevelCount;         // +0x26, +0x32
    }

    private readonly CokAmigaSoundImage _image;
    private readonly ICokAmigaAudio _audio;
    private readonly Dictionary<string, Item> _items = [];
    private readonly List<Item> _active = [];        // block +0x6A0, the newest first
    private readonly List<Voice> _new = [];          // block +0x254, the newest first
    private readonly Voice[] _voices = [new(), new(), new(), new(), new(), new(), new(), new()];
    private readonly Voice?[] _channels = new Voice?[4];
    private uint _time, _step = 1;                   // block +0, +4 (1 from the opening, h43:5ba, until a song is loaded)

    private readonly bool _tempoAtLoad;

    /// <param name="tempoAtLoad">The program's own way with several songs: the clock's step is set as a song is loaded and
    /// stays at the last one's (docs/re/original-bugs.md, Death Knights); only the comparison with the program asks for it.
    /// Otherwise a song plays at its own step.</param>
    public CokAmigaPlayer(CokAmigaSoundImage image, ICokAmigaAudio audio, bool tempoAtLoad = false)
    {
        _image = image;
        _audio = audio;
        _tempoAtLoad = tempoAtLoad;
        for (int i = 0; i < image.Samples.Count; i++)
            _items[image.Samples[i].Name] = new Item(image.Samples[i].Name, -1, i, null);
        for (int i = 0; i < image.Instruments.Count; i++)
            _items[image.Instruments[i].Name] = new Item(image.Instruments[i].Name, i, image.Instruments[i].Sample, null);
        foreach (var (name, song) in image.Songs)
            _items[name] = new Item(name, -1, -1, song);
    }

    /// <summary>The unit's switch (−5(a4)): words 0 / 1; off, only 0, 1, 253, 254 and 255 do anything.</summary>
    public bool SoundOn { get; private set; } = true;

    /// <summary>The song is playing (its start bit).</summary>
    public bool SongPlaying => _active.Any(i => i.Song is not null && (i.Flags & StartBit) != 0);

    /// <summary>Any sound is starting or has a channel.</summary>
    public bool Busy => _active.Count > 0 || _channels.Any(v => v is not null);

    /// <summary>
    /// <c>h43:190e(word)</c>: 255 stops everything, 0 stops and switches the sound off, 1 on, 254 stops and forgets the
    /// loaded sounds, 253 loads words 1–22 (nothing to do here: the data is in memory), 2–23 start their sound. The
    /// program plays the last name again for any other word; none sends one.
    /// </summary>
    public void Command(int word)
    {
        switch (word)
        {
            case 0:
                Stop();
                SoundOn = false;
                break;
            case 1:
                SoundOn = true;
                break;
            case Mute:
                SoundOn = false;
                break;
            case 255:
                Stop();
                break;
            case 254:
                Stop();
                _active.Clear();
                foreach (var i in _items.Values)
                {
                    i.Flags &= 0x0F;
                    i.Loaded = false;
                }
                break;
            case 253 when _tempoAtLoad:
                foreach (var w in _image.Words)
                    if (w.Length > 0)
                        Load(_items[w]);
                break;
            case >= 2 when word < _image.Words.Count && SoundOn && _image.Words[word].Length > 0:
                Start(_items[_image.Words[word]]);
                break;
        }
    }

    private void Load(Item item)
    {
        if (item.Song is { } song && !item.Loaded)
        {
            item.Loaded = true;
            _step = (uint)song.Tempo;
        }
    }

    /// <summary><c>h43:15c6</c>: no sound starts or plays on, and every channel's voice ends at the next tick.</summary>
    private void Stop()
    {
        foreach (var i in _active)
            i.Flags &= unchecked((byte)~StartBit);
        foreach (var v in _channels)
            if (v is not null)
                v.End = 0;
        foreach (var v in _new)
            v.Used = false;
        _new.Clear();
    }

    /// <summary><c>h43:1058</c> with the start flag: the song stops everything and goes back to its start; the sound goes
    /// to the head of the active list with 0x10 added to its flags. An effect on the list plays at the next tick whatever
    /// its flags: twice in one tick is once, and a stop in the same tick doesn't hold it back.</summary>
    private void Start(Item item)
    {
        _active.Remove(item);
        if (item.Song is { } song)
        {
            if (_tempoAtLoad)
                Load(item);
            else
                _step = (uint)song.Tempo;
            Stop();
            for (int i = 0; i < item.Tracks.Length; i++)
            {
                item.Tracks[i].At = 0;
                item.Tracks[i].Instrument = song.Instruments[i < song.Instruments.Length ? i : 0];
                item.Tracks[i].Time = _time;
            }
            item.Playing = (1 << item.Tracks.Length) - 1;
        }
        item.Flags = unchecked((byte)(item.Flags + StartBit));
        _active.Insert(0, item);
    }

    /// <summary><c>h94:16</c>: one vertical blank.</summary>
    public void Tick()
    {
        _time += _step;
        foreach (var i in _active.ToArray())
        {
            if (i.Song is not null)
                Song(i);
            else
            {
                i.Flags &= unchecked((byte)~StartBit);
                Effect(i); // the bit isn't asked (h94:122)
            }
            if ((i.Flags & StartBit) == 0)
                _active.Remove(i);
        }
        Assign();
        Update();
    }

    /// <summary><c>h94:188</c>.</summary>
    private void Song(Item item)
    {
        for (int i = 0; i < item.Tracks.Length; i++)
            Notes(item, item.Tracks[i], i);
        if (item.Playing == 0)
            item.Flags &= unchecked((byte)~StartBit);
    }

    /// <summary><c>h94:1be</c>: a track's events up to now.</summary>
    private void Notes(Item item, Track t, int index)
    {
        uint length = 0;
        while (t.Time <= _time)
        {
            if (t.At >= t.Data.Length)
            {
                item.Playing &= ~(1 << index);
                return;
            }
            int note = t.Data[t.At], data = t.Data[t.At + 1];
            t.At += 2;
            if (note <= 0x80)
            {
                if ((data & 0x80) != 0)
                    continue; // a chord's note: not played
                length += _image.Durations[data & 0x3F];
                if ((data & 0x40) != 0)
                    continue; // tied to the next
                if (note != 0x80 && NewVoice() is { } v)
                {
                    v.End = t.Time + length;
                    Note(v, t, note);
                }
                t.Time += length;
                length = 0;
            }
            else if (note == 0x81)
                t.Instrument = item.Song!.Instruments[data < item.Song.Instruments.Length ? data : 0];
            else if (note == 0x84)
                t.Volume = (byte)data;
            else if (note == 0xFF)
            {
                item.Playing &= ~(1 << index);
                return;
            }
        }
    }

    /// <summary><c>h94:288</c>: a note's octave, period, level and envelopes.</summary>
    private void Note(Voice v, Track t, int note)
    {
        var ins = _image.Instruments[t.Instrument];
        var s = _image.Samples[ins.Sample];
        int one = s.OneShot, loop = s.Repeat, at = 0;
        uint period;
        if (s.PerCycle == 0)
            period = Divide(Clock, s.Rate);
        else
        {
            period = _image.Periods[note];
            int octaves = s.Octaves;
            // divu.w by the cycle: while the quotient passes 16 bits, an octave longer and half the period
            while (period / (uint)s.PerCycle > 0xFFFF && octaves > 1)
            {
                at += one + loop;
                one <<= 1;
                loop <<= 1;
                period >>= 1;
                octaves--;
            }
            period = Divide(period, s.PerCycle) & 0xFFFF;
            while (octaves > 1 && period >= 0x118)
            {
                at += one + loop;
                one <<= 1;
                loop <<= 1;
                period = (uint)(ushort)((short)period >> 1);
                octaves--;
            }
        }
        Set(v, ins.Sample, at, one, loop, (ushort)period);
        Envelopes(v, ins.Period, ins.Volume);
        v.BaseLevel = v.Level = (ushort)(0x40 * t.Volume); // the song's level +0x44, always 0x40 (h43:9a4)
    }

    /// <summary><c>h94:390</c>: a sample or an instrument outside the song, in its highest octave's length.</summary>
    private void Effect(Item item)
    {
        if (NewVoice() is not { } v)
            return;
        var s = _image.Samples[item.Sample];
        int rate = s.Rate == 0 ? 2000 : s.Rate, one = s.OneShot, loop = s.Repeat, at = 0;
        for (int o = s.Octaves; o > 1; o--)
        {
            at += one + loop;
            one <<= 1;
            loop <<= 1;
        }
        Set(v, item.Sample, at, one, loop, (ushort)Divide(Clock, rate));
        if (item.Instrument >= 0)
            Envelopes(v, _image.Instruments[item.Instrument].Period, _image.Instruments[item.Instrument].Volume);
        else
            Envelopes(v, -1, -1);
        // without a repeat part it ends after its length at 60 ticks a second (h94:45e), else its envelope ends it
        v.End = s.Repeat != 0 ? uint.MaxValue
            : _time + (uint)(short)Divide((uint)(ushort)(_step * 60) * (ushort)s.OneShot, s.Rate);
        v.BaseLevel = v.Level = (ushort)(s.Volume >= 0x10000 ? 0x4000 : s.Volume >> 2);
    }

    // divu.w: a quotient past 16 bits leaves the register as it was.
    private static uint Divide(uint a, int b) => a / (uint)b is var q && q <= 0xFFFF ? q : a;

    private static void Set(Voice v, int sample, int at, int one, int loop, ushort period)
    {
        (v.Sample, v.OneAt, v.OneLength, v.LoopAt, v.LoopLength) = (sample, at, one, at + one, loop);
        v.Period = period;
    }

    private static void Envelopes(Voice v, int period, int volume)
    {
        (v.PeriodEnv, v.PeriodAt, v.PeriodStep, v.PeriodCount) = (period, 0, 0, 0);
        (v.VolumeEnv, v.VolumeAt, v.LevelStep, v.LevelCount) = (volume, 0, 0, 0);
    }

    /// <summary><c>h94:738</c>: a free voice at the head of the new list; null when all eight are used.</summary>
    private Voice? NewVoice()
    {
        var v = Array.Find(_voices, x => !x.Used);
        if (v is null)
            return null;
        v.Used = v.Pending = true;
        _new.Insert(0, v);
        return v;
    }

    /// <summary><c>h94:3a</c>: each new voice takes the highest free channel, else the channel that ends first (among
    /// equals the lowest), whose write is finished.</summary>
    private void Assign()
    {
        foreach (var v in _new)
        {
            int at = Array.FindLastIndex(_channels, c => c is null);
            if (at < 0)
            {
                at = 3;
                uint first = uint.MaxValue;
                for (int c = 3; c >= 0; c--)
                    if (_channels[c]!.End <= first)
                        (first, at) = (_channels[c]!.End, c);
                _channels[at]!.Used = false;
                _audio.Finish(at);
            }
            _channels[at] = v;
        }
        _new.Clear();
    }

    /// <summary><c>h94:4a4</c>: each channel's voice, 3 down to 0: its end, its envelopes, then its writes or its new
    /// period and volume.</summary>
    private void Update()
    {
        for (int c = 3; c >= 0; c--)
        {
            if (_channels[c] is not { } v)
                continue;
            if (v.End < _time || !StepPeriod(v) || !StepLevel(v))
            {
                v.Used = false;
                _channels[c] = null;
                _audio.Finish(c);
                continue;
            }
            int volume = v.Level >> 8;
            if (v.Pending)
            {
                v.Pending = false;
                if (v.OneLength != 0)
                    _audio.Write(c, v.Sample, v.OneAt, v.OneLength, v.Period, volume, 1);
                if (v.LoopLength != 0)
                    _audio.Write(c, v.Sample, v.LoopAt, v.LoopLength, v.Period, volume, 0);
            }
            else if (v.PeriodEnv >= 0 || v.VolumeEnv >= 0)
                _audio.PerVol(c, v.Period, volume);
        }
    }

    // The counters are bytes: subq, then "bhi" goes on only above 0 (a counter of 0 or 1 reads the next step).
    private static bool Counting(ref byte count) => count-- > 1;

    /// <summary><c>h94:50c</c>: false when the envelope ends the voice.</summary>
    private bool StepPeriod(Voice v)
    {
        if (v.PeriodEnv < 0)
            return true;
        v.Period = (ushort)(v.Period + v.PeriodStep);
        if (Counting(ref v.PeriodCount))
            return true;
        var d = _image.Envelopes[v.PeriodEnv].Data;
        int p = v.PeriodAt;
        while (true)
        {
            byte op = d[p++];
            if (op == 0xFF)
            {
                byte what = d[p++];
                if (what == 0)
                    return false;
                if (what == 1)
                {
                    v.PeriodEnv = -1;
                    return true;
                }
                v.Period = (ushort)(d[p] << 8 | d[p + 1]);
                p += 2;
            }
            else if (op == 0xFE)
            {
                int back = 2 * (d[p++] + 1);
                p -= back;
            }
            else
            {
                v.PeriodStep = (sbyte)d[p++];
                v.PeriodCount = op;
                v.PeriodAt = p;
                return true;
            }
        }
    }

    /// <summary><c>h94:576</c>: false when the envelope ends the voice.</summary>
    private bool StepLevel(Voice v)
    {
        if (v.VolumeEnv < 0)
            return true;
        v.Level = (ushort)(v.Level + v.LevelStep);
        if (Counting(ref v.LevelCount))
            return true;
        var d = _image.Envelopes[v.VolumeEnv].Data;
        int p = v.VolumeAt;
        while (true)
        {
            byte ticks = d[p++];
            if (ticks == 0xFF)
            {
                if (d[p] == 0)
                    return false;
                v.VolumeEnv = -1;
                return true;
            }
            if (ticks == 0xFE)
            {
                int back = 2 * (d[p++] + 1);
                p -= back;
                continue;
            }
            byte level = d[p++];
            short to;
            if (level < 0x80)
            {
                to = (short)((uint)(v.BaseLevel * level) >> 6); // 0x40 = the voice's own level
                if (to > 0x4000)
                    to = 0x4000;
            }
            else
                to = (short)(((level - 0xC0) << 8) + v.Level); // relative
            if (ticks == 0)
            {
                v.Level = (ushort)to;
                continue;
            }
            v.LevelCount = ticks;
            if (ticks == 1)
            {
                v.Level = (ushort)to;
                v.LevelStep = 0;
            }
            else
                v.LevelStep = (short)((short)(to - (short)v.Level) / ticks);
            v.VolumeAt = p;
            return true;
        }
    }
}

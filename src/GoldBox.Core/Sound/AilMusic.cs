using System.Buffers.Binary;

namespace GoldBox.Core.Sound;

/// <summary>The devices of The Dark Queen of Krynn's music drivers (docs/re/sound.md section 16).</summary>
public enum AilMusicDevice
{
    /// <summary><c>PCSPKR.ADV</c>: PIT channel 2 behind port 61h.</summary>
    Speaker,
    /// <summary><c>TANDY.ADV</c>: the SN76489 at C0h.</summary>
    Tandy,
    /// <summary><c>ADLIB.ADV</c>: the OPL2 at 388h, its instruments from <c>INSTR.AD</c>.</summary>
    AdLib,
    /// <summary><c>MT32MPU.ADV</c>: a Roland MT-32 behind an MPU-401. Imported, not rendered (no synth).</summary>
    Roland,
}

/// <summary>One device's music as the game ships it: its AIL driver, its instrument library (null: none) and its three XMIDI
/// files, each as it is. Nothing of them is in the engine source.</summary>
public sealed record AilMusicImage(byte[] Driver, byte[]? Instruments, IReadOnlyList<byte[]> Files);

/// <summary>
/// The Audio Interface Library's side of a music driver (John Miles, version 2; the program's copy at DQK.EXE's root and its
/// unit over it, docs/re/sound.md section 16): the module's driver runs on a <see cref="RealModeCpu"/>, called as the program calls
/// it: describe, init, one XMIDI file at a time with its sequences registered and their instruments installed, start, stop, and
/// the service call <see cref="Tick"/> at <see cref="TickHz"/>. A <see cref="RealModeFault"/> leaves <see cref="Failed"/> set and every
/// later call does nothing. Calls from several threads need a lock around them.
/// </summary>
public sealed class AilMusic
{
    /// <summary>The program's limit of sequences in one file.</summary>
    public const int MaxSequences = 6;

    /// <summary>The program's file buffer (DQK 0xF655); a longer file does not load.</summary>
    public const int FileBuffer = 0x2148;

    // What the driver table's function numbers do.
    private const int Describe = 100, InitDriver = 102, Serve = 103, Shutdown = 104, StateSize = 150, Register = 151, Release = 152,
        CacheSize = 153, DefineCache = 154, TimbreRequest = 155, InstallTimbre = 156, StartSequence = 170, StopSequence = 171,
        Status = 174, SetVolume = 177;

    private const ushort DriverSegment = 0x1000, FileSegment = 0x2000, StateSegment = 0x2800, StackSegment = 0x3000, CacheSegment = 0x4000,
        InstrumentSegment = 0x5000, NoSequence = 0xFFFF;
    private const int MemorySize = 0x60000, Budget = 2_000_000;

    private readonly RealModeCpu _cpu;
    private readonly AilMusicImage _image;
    private readonly Dictionary<int, ushort> _functions = [];
    private readonly ushort[] _sequences = [.. Enumerable.Repeat(NoSequence, MaxSequences)];
    private readonly int _stateBytes;
    private int _file = -1, _playing = -1;

    /// <summary>Loads and initialises the driver with the ports its descriptor names (as the program without <c>SB</c>, <c>RB</c>
    /// arguments).</summary>
    public AilMusic(AilMusicImage image, ISoundPorts ports)
    {
        _image = image;
        _cpu = new RealModeCpu(MemorySize, ports);
        var d = image.Driver;
        if (d.Length is < 0x24 or > 0xFFFF)
            throw new FormatException($"AIL driver: {d.Length} bytes");
        d.CopyTo(_cpu.Memory, DriverSegment * 16);
        for (int at = Word(d, 0); at + 4 <= d.Length && Word(d, at) != 0xFFFF; at += 4)
            _functions[Word(d, at)] = Word(d, at + 2);
        _cpu.Segments[RealModeCpu.SS] = StackSegment;
        _cpu.Registers[RealModeCpu.SP] = 0xFFF0;

        uint about = Call(Describe);
        var info = _cpu.Memory.AsSpan((int)(about >> 16) * 16 + (int)(about & 0xFFFF), 0x16);
        if (Word(info, 2) != 3)
            throw new FormatException($"AIL driver: type {Word(info, 2)}, not an XMIDI driver");
        TickHz = Word(info, 0x14);
        ushort[] at4 = [Word(info, 0x0C), Word(info, 0x0E), Word(info, 0x10), Word(info, 0x12)];
        Call(InitDriver, at4);
        _stateBytes = (ushort)Call(StateSize);
        if (_stateBytes * MaxSequences > 0x8000)
            throw new FormatException($"AIL driver: {_stateBytes} bytes per sequence");
        if ((ushort)Call(CacheSize) is > 0 and var cache)
            Call(DefineCache, 0, CacheSegment, cache);
    }

    /// <summary>The service rate the driver asks for (120).</summary>
    public int TickHz { get; }

    /// <summary>What stopped the driver for good, or null.</summary>
    public string? Failed { get; private set; }

    /// <summary>The last call's instruction set state, for the checks.</summary>
    internal RealModeCpu Cpu => _cpu;

    internal static int DriverAddress => DriverSegment * 16;

    /// <summary>The current sequence still sounds.</summary>
    public bool Playing => _playing >= 0 && Try(() => (ushort)Call(Status, _sequences[_playing]) == 1);

    /// <summary>
    /// Sequence <paramref name="sequence"/> of file <paramref name="file"/> (0-2) from its start at <paramref name="volume"/> percent. Another
    /// file is loaded first: its sequences registered, their instruments looked up and installed. False: it does not play
    /// (no such sequence, or an instrument the library lacks, as the program refuses it).
    /// </summary>
    public bool Play(int file, int sequence, int volume = 100) => Try(() =>
    {
        if (!Load(file) || sequence is < 0 or >= MaxSequences || _sequences[sequence] == NoSequence)
            return false;
        Call(SetVolume, _sequences[sequence], (ushort)volume, 0);
        Call(StartSequence, _sequences[sequence]);
        _playing = sequence;
        return true;
    });

    /// <summary>The music's volume in percent, at once (the program: 100 or 0).</summary>
    public void Volume(int percent)
    {
        if (_playing >= 0)
            Try(() => { Call(SetVolume, _sequences[_playing], (ushort)percent, 0); return true; });
    }

    /// <summary>Stops the sequence if it still plays.</summary>
    public void Stop()
    {
        if (Playing)
            Try(() => { Call(StopSequence, _sequences[_playing]); return true; });
        _playing = -1;
    }

    /// <summary>The service call, once per 1 / <see cref="TickHz"/> second.</summary>
    public void Tick() => Try(() => { Call(Serve); return true; });

    /// <summary>The driver's own end: every note off.</summary>
    public void Close()
    {
        Try(() => { Call(Shutdown, 0, 0); return true; });
        _playing = -1;
    }

    private bool Load(int file)
    {
        if (file == _file)
            return true;
        if (file < 0 || file >= _image.Files.Count || _image.Files[file].Length > FileBuffer)
            return false;
        for (int i = 0; i < MaxSequences; i++)
            if (_sequences[i] != NoSequence)
            {
                Call(Release, _sequences[i]);
                _sequences[i] = NoSequence;
            }
        _file = -1;
        var memory = _cpu.Memory.AsSpan();
        memory.Slice(FileSegment * 16, FileBuffer).Clear();
        _image.Files[file].CopyTo(memory[(FileSegment * 16)..]);
        for (int i = 0; i < MaxSequences; i++)
        {
            _sequences[i] = (ushort)Call(Register, 0, FileSegment, (ushort)i, (ushort)(i * _stateBytes), StateSegment, 0, 0);
            if (_sequences[i] == NoSequence)
                break;
        }
        foreach (ushort sequence in _sequences.TakeWhile(s => s != NoSequence))
            for (ushort want; (want = (ushort)Call(TimbreRequest, sequence)) != 0xFFFF;)
            {
                int patch = want & 0xFF, bank = want >> 8;
                if (Instrument(_image.Instruments, bank, patch) is not { } timbre)
                    return false;
                timbre.CopyTo(memory[(InstrumentSegment * 16)..]);
                Call(InstallTimbre, (ushort)bank, (ushort)patch, 0, InstrumentSegment);
            }
        _file = file;
        return true;
    }

    /// <summary>An instrument of an AIL library: entries of patch, bank and a 32-bit offset up to a bank of 0xFF; there a word, the
    /// instrument's length with it. Null: not there.</summary>
    public static byte[]? Instrument(byte[]? library, int bank, int patch)
    {
        for (int at = 0; library is not null && at + 6 <= library.Length && library[at + 1] != 0xFF; at += 6)
        {
            if (library[at] != patch || library[at + 1] != bank)
                continue;
            int from = BinaryPrimitives.ReadInt32LittleEndian(library.AsSpan(at + 2));
            if (from < 0 || from + 2 > library.Length)
                return null;
            int size = Word(library, from);
            return size >= 2 && from + size <= library.Length ? library[from..(from + size)] : null;
        }
        return null;
    }

    private bool Try(Func<bool> call)
    {
        if (Failed is not null)
            return false;
        try
        {
            return call();
        }
        catch (RealModeFault e)
        {
            Failed = e.Message;
            return false;
        }
    }

    /// <summary>A driver function with the driver's handle (0) before its arguments; one the driver lacks gives 0.</summary>
    private uint Call(int function, params ReadOnlySpan<ushort> arguments) => _functions.TryGetValue(function, out ushort at)
        ? _cpu.CallFar(DriverSegment, at, Budget, [0, .. arguments]) : 0;

    private static ushort Word(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadUInt16LittleEndian(d[at..]);
}

/// <summary>Plays <see cref="AilMusic"/> on a device's synth, the driver served in time. Not thread-safe but for
/// <see cref="Render"/> against the control calls, which share a lock.</summary>
public sealed class AilMusicPlayer : ISoundPorts
{
    private readonly AilMusic _music;
    private readonly PcSpeakerSynth? _speaker;
    private readonly Sn76489Synth? _tandy;
    private readonly Opl2Synth? _opl;
    private readonly double _samplesPerTick;
    private readonly object _lock = new();
    private double _debt;
    private byte _port61;

    public AilMusicPlayer(AilMusicImage image, AilMusicDevice device, int sampleRate = 44100, TandyChip chip = TandyChip.Ncr8496)
    {
        switch (device)
        {
            case AilMusicDevice.Speaker: _speaker = new PcSpeakerSynth(sampleRate); break;
            case AilMusicDevice.Tandy: _tandy = new Sn76489Synth(sampleRate, chip); break;
            case AilMusicDevice.AdLib: _opl = new Opl2Synth(sampleRate) { Gain = SotsbMusicPlayer.AdLibGain }; break;
            default: throw new ArgumentException($"{device} has no synth", nameof(device));
        }
        _music = new AilMusic(image, this);
        _samplesPerTick = (double)sampleRate / _music.TickHz;
        _debt = _samplesPerTick;
    }

    /// <summary>Sees every port write (tests).</summary>
    public ISoundPorts? Tap { get; set; }

    public bool Playing { get { lock (_lock) return _music.Playing; } }
    public string? Failed => _music.Failed;

    public bool Play(int file, int sequence, int volume = 100) { lock (_lock) return _music.Play(file, sequence, volume); }
    public void Volume(int percent) { lock (_lock) _music.Volume(percent); }
    public void Stop() { lock (_lock) _music.Stop(); }

    void ISoundPorts.Out(int port, byte value)
    {
        Tap?.Out(port, value);
        if (port == 0x61)
            _port61 = value;
        if (port == 0xC0)
            _tandy?.Out(value);
        else if (port is 0x388 or 0x389)
            _opl?.Out(port, value);
        else if (port == 0x43)
            _speaker?.Control();
        else
            _speaker?.Out(port, value);
    }

    // The AdLib driver reads the status port only to pass the time.
    byte ISoundPorts.In(int port) => port == 0x61 ? _port61 : port == 0x388 ? (byte)0 : (byte)0xFF;

    /// <summary>Renders one side (every device is mono). A driver that failed is silent.</summary>
    public void Render(Span<float> buffer)
    {
        buffer.Clear();
        lock (_lock)
        {
            for (int done = 0; done < buffer.Length && _music.Failed is null;)
            {
                while (_debt <= 0)
                {
                    _music.Tick();
                    _debt += _samplesPerTick;
                }
                int n = Math.Min(buffer.Length - done, Math.Max(1, (int)Math.Ceiling(_debt)));
                var part = buffer.Slice(done, n);
                _speaker?.Render(part, n);
                _tandy?.Render(part, n);
                _opl?.Render(part, n);
                done += n;
                _debt -= n;
            }
        }
    }
}

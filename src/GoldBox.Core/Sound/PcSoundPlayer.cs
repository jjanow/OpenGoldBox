namespace GoldBox.Core.Sound;

/// <summary>
/// The program's sound cues: index into the cue table (DS:2612 in v1.3, 16 command words; docs/re/sound.md section 2.4).
/// A cue's command word is read from the player's program; command − 1 is the tune.
/// </summary>
public enum SoundCue
{
    /// <summary>Command 255: silence (leaving the game, Ctrl-S off).</summary>
    Stop = 0,
    /// <summary>Command 0: silence and close the output gate (no caller in PoR).</summary>
    GateOff = 1,
    /// <summary>Command 1: open the output gate (no caller in PoR).</summary>
    GateOn = 2,
    /// <summary>A spell's flight to its target in a fight (ids other than 47 and 51); Hold Person's further targets.</summary>
    Cast = 3,
    /// <summary>A creature's name shown with damage in a fight.</summary>
    Damage = 4,
    /// <summary>A creature's name shown with an effect in a fight.</summary>
    Effect = 5,
    /// <summary>The body routine (OVR 0x3154B).</summary>
    Body = 6,
    /// <summary>A missile leaves.</summary>
    MissileOut = 7,
    /// <summary>A hit; an attack on a helpless defender; the bump of a refused step or failed door.</summary>
    Impact = 8,
    /// <summary>Lightning Bolt (spell 51) cast in a fight.</summary>
    LightningBolt = 9,
    /// <summary>An attack with no hit.</summary>
    Miss = 10,
    /// <summary>A step, a turn left or right, a creature's step in a fight, ECL CALL $BA03 with $03DE = 8.</summary>
    Step = 11,
    /// <summary>Fireball (spell 47) cast in a fight; ECL CALL $BA03 with $03DE = 10.</summary>
    Fireball = 12,
    /// <summary>A missile arrives.</summary>
    MissileIn = 13,
    /// <summary>Curse: the introduction's tune 12 (the cue word DS:25C8; <c>tpov_0039:0632</c>). PoR's word plays nothing.</summary>
    Title = 14,
}

/// <summary>
/// Which game's sound unit (the game-side entries around the shared driver) a <see cref="PcSoundPlayer"/> follows
/// (docs/re/sound.md section 2.1 for PoR, section 6.2 for Curse).
/// </summary>
public enum PcSoundCommandUnit
{
    /// <summary>PoR v1.3: auto-stop sounds (install, tune, sound delay(10), uninstall) and resident brackets.</summary>
    Por13,

    /// <summary>
    /// Curse v1.3: the timer is installed at the start-up and stays; a command only programs the driver (no delay, no
    /// auto-stop), so a tune runs to its end or until the next command. 0 silences without closing the gate, 255
    /// silences and uninstalls; 15 (arm the exit countdown) and words outside 0..15 / 255 do nothing here.
    /// </summary>
    Cotab13,
}

/// <summary>
/// Plays the program's sound commands the way PoR's sound unit does (docs/re/sound.md section 2.1, section 2.4) and renders them:
/// the driver (<see cref="PcSoundDriver"/>) ticks at its timer rate while its timer is installed, and the speaker
/// (<see cref="PcSpeakerSynth"/>) or Tandy (<see cref="Sn76489Synth"/>) turns the port writes into samples.
/// <para>Auto-stop (the default): a command installs the timer, starts the tune and stops it at the second BIOS clock
/// tick (the driver's sound delay(10)), then uninstalls the timer. The program waits that long (busy-wait), so cues
/// that come in meanwhile wait their turn here. Inside <see cref="BeginResident"/> … <see cref="EndResident"/> (set
/// auto-stop 0 … 10, the fight animations) the timer stays installed and tunes run until they end or the bracket
/// closes.</para>
/// Not thread-safe: call it from one thread (the Client's game loop).
/// </summary>
public sealed class PcSoundPlayer : ISoundPorts
{
    private const int BeginOp = -1, EndOp = -2;
    private readonly PcSoundDriver _driver;
    private readonly IReadOnlyList<int> _cueWords;
    private readonly PcSpeakerSynth _speaker;
    private readonly Sn76489Synth _tandy;
    private readonly Queue<int> _ops = new();
    private readonly double _samplesPerTick;
    private double _sampleDebt;
    private bool _installed, _resident;
    private int _chainsLeft; // auto-stop: BIOS clock ticks until the stop; 0 = none running
    private readonly PcSoundCommandUnit _unit;

    /// <param name="cueWords">The cue table's command words (DS:2612, 16 words in v1.3).</param>
    /// <param name="chip">The Tandy chip model (Tandy device only; default the NCR 8496 DOSBox-X plays).</param>
    public PcSoundPlayer(PcSoundDriverImage image, IReadOnlyList<int> cueWords, PcSoundDevice device, int sampleRate = 44100,
        TandyChip chip = TandyChip.Ncr8496, PcSoundCommandUnit unit = PcSoundCommandUnit.Por13)
    {
        _unit = unit;
        _driver = new PcSoundDriver(image, this);
        _cueWords = cueWords;
        Device = device;
        SampleRate = sampleRate;
        _speaker = new PcSpeakerSynth(sampleRate);
        _tandy = new Sn76489Synth(sampleRate, chip);
        _samplesPerTick = sampleRate / image.TickHz;
    }

    public int SampleRate { get; }
    public PcSoundDevice Device { get; }
    public PcSoundDriver Driver => _driver;

    /// <summary>The game's sound unit this player follows.</summary>
    public PcSoundCommandUnit Unit => _unit;

    /// <summary>The commands run so far, in order (for tests and logs).</summary>
    public List<int> Commands { get; } = [];

    /// <summary>Driver ticks run so far.</summary>
    public long Ticks { get; private set; }

    /// <summary>Whether the driver's timer is installed (the voices advance).</summary>
    public bool Installed => _installed;

    /// <summary>True while a sound is running or waiting to.</summary>
    public bool Busy => _chainsLeft > 0 || _ops.Count > 0 || _installed && _driver.Busy(Device);

    /// <summary>Sees every port write the driver makes, the timer install / uninstall included (tests, logs).</summary>
    public ISoundPorts? Tap { get; set; }

    void ISoundPorts.Out(int port, byte value) => Out(port, value);

    private void Out(int port, byte value)
    {
        Tap?.Out(port, value);
        if (port == 0xC0)
            _tandy.Out(value);
        else if (port == 0x43)
            _speaker.Control(); // the install's control byte 0B6h selects channel 2 (its divisor goes to channel 0)
        else if (port != 0x40) // channel 0 is the timer rate, not sound
            _speaker.Out(port, value);
    }

    /// <summary>Plays cue <paramref name="cue"/> (the program's sound command with the cue table's word).</summary>
    public void Cue(SoundCue cue)
    {
        int i = (int)cue;
        if (i >= 0 && i < _cueWords.Count)
            Command(_cueWords[i]);
    }

    /// <summary>
    /// The sound command (START CS:00DC): 0 gate off, 1 gate on, 255 silence, else tune command − 1. While an
    /// auto-stop sound runs, the program is still waiting in it, so the command waits its turn.
    /// </summary>
    public void Command(int command)
    {
        _ops.Enqueue(command & 0xFFFF);
        Pump();
    }

    /// <summary>Set auto-stop(0): the timer is installed and stays (a fight animation starts).</summary>
    public void BeginResident()
    {
        if (_unit != PcSoundCommandUnit.Por13)
            return; // Curse has no auto-stop: the timer is always resident
        _ops.Enqueue(BeginOp);
        Pump();
    }

    /// <summary>Set auto-stop(10): the timer is uninstalled, which silences whatever still sounds.</summary>
    public void EndResident()
    {
        if (_unit != PcSoundCommandUnit.Por13)
            return;
        _ops.Enqueue(EndOp);
        Pump();
    }

    private void Pump()
    {
        while (_ops.Count > 0 && !(_chainsLeft > 0 && !_resident))
        {
            int op = _ops.Dequeue();
            if (op == BeginOp)
            {
                if (!_resident)
                {
                    _resident = true;
                    Install();
                }
            }
            else if (op == EndOp)
            {
                if (_resident)
                {
                    _resident = false;
                    Uninstall();
                }
            }
            else
                Run(op);
        }
    }

    private void Run(int command)
    {
        if (_unit == PcSoundCommandUnit.Cotab13)
        {
            RunCotab(command);
            return;
        }
        Commands.Add(command);
        if (!_resident)
            Install();
        switch (command)
        {
            case 0:
                Silence();
                _driver.OutputOn = false;
                break;
            case 1:
                _driver.OutputOn = true;
                break;
            case 255:
                Silence();
                break;
            default:
                _driver.Program(Device, command - 1);
                break;
        }
        if (!_resident)
            _chainsLeft = 2; // sound delay(10): the DOS clock moves 5 or 6 cs per BIOS tick, so two ticks
    }

    /// <summary>
    /// Curse's sound command (START 0x69B0 = CS:0020): words outside 0..15 / 255 are refused by a set test; 0 programs
    /// tune 0 on the Tandy then the speaker (the gate stays as it is), 1 opens the gate, 255 silences and uninstalls the
    /// timer, 2..14 program tune command − 1 on the configured device, 15 arms the timer interrupt's exit countdown
    /// (the copy protection's delayed quit, sound.md section 6.2; no caller in v1.3, not followed). No install, no delay.
    /// </summary>
    private void RunCotab(int command)
    {
        if (command is > 15 and not 255)
            return;
        Commands.Add(command);
        switch (command)
        {
            case 0:
                Silence();
                break;
            case 1:
                _driver.OutputOn = true;
                break;
            case 255:
                Silence();
                Uninstall();
                break;
            case >= 2 and <= 14:
                _driver.Program(Device, command - 1);
                break;
        }
    }

    private void Silence()
    {
        _driver.Program(PcSoundDevice.Tandy, 0);
        _driver.Program(PcSoundDevice.Speaker, 0);
    }

    /// <summary>
    /// Sound suspend (START CS:017B; the start-up START 0x45B2 and Ctrl-S turning sound back on): the timer is
    /// installed, the speaker then the Tandy programmed with tune 0, and the timer uninstalled. The auto-stop state
    /// is left as it is. Curse (CS:00D4: START 0x126 and after each overlay load) leaves the timer installed.
    /// </summary>
    public void Suspend()
    {
        Install();
        _driver.Program(PcSoundDevice.Speaker, 0);
        _driver.Program(PcSoundDevice.Tandy, 0);
        if (_unit == PcSoundCommandUnit.Por13)
            Uninstall(); // Curse's CS:00D4 leaves the timer installed (sound.md section 6.2)
    }

    /// <summary>
    /// The program's start-up: sound suspend (START 0x45B2), then auto-stop 0 and set auto-stop(100) (OVR 0xEA29),
    /// which uninstalls the timer once more because auto-stop was 0. Auto-stop is on afterwards, as at construction.
    /// Curse: the install CS:00D4 (START 0x126), after which the timer stays.
    /// </summary>
    public void StartUp()
    {
        Suspend();
        if (_unit == PcSoundCommandUnit.Por13)
            Uninstall();
    }

    /// <summary>Timer install (START CS:137C): INT 8 to the driver, control byte 0B6h, the divisor to port 40h.</summary>
    private void Install()
    {
        _installed = true;
        int d = _driver.Image.TimerDivisor;
        Out(0x43, 0xB6);
        Out(0x40, (byte)d);
        Out(0x40, (byte)(d >> 8));
    }

    /// <summary>Timer uninstall (START CS:13B1): INT 8 back, divisor 65535, then both devices silenced.</summary>
    private void Uninstall()
    {
        _installed = false;
        Out(0x40, 0xFF);
        Out(0x40, 0xFF);
        _driver.Uninstall();
    }

    /// <summary>Renders <paramref name="buffer"/>.Length samples of mono audio, advancing the driver in time.</summary>
    public void Render(Span<float> buffer) => Render(buffer, false);

    /// <summary>
    /// Renders up to <paramref name="buffer"/>.Length samples; with <paramref name="untilIdle"/> and a sound running,
    /// stops at the sample where the last one ends (the auto-stop's uninstall, at a driver tick) and returns how many
    /// samples were rendered. The program's next sound command follows that end with no gap (it busy-waits in the
    /// command), so a caller that waits for it can start the next cue there.
    /// </summary>
    public int Render(Span<float> buffer, bool untilIdle)
    {
        buffer.Clear();
        bool watch = untilIdle && Busy;
        int done = 0;
        while (done < buffer.Length)
        {
            if (_installed && _sampleDebt <= 0)
            {
                Advance(1);
                _sampleDebt += _samplesPerTick;
            }
            if (watch && !Busy)
                return done;
            int n = buffer.Length - done;
            if (_installed)
                n = Math.Min(n, Math.Max(1, (int)Math.Ceiling(_sampleDebt)));
            var slice = buffer.Slice(done, n);
            _speaker.Render(slice, n);
            if (Device == PcSoundDevice.Tandy)
                _tandy.Render(slice, n);
            done += n;
            _sampleDebt = _installed ? _sampleDebt - n : 0;
        }
        return done;
    }

    /// <summary>Runs up to <paramref name="ticks"/> driver ticks without rendering (tests); stops when the timer is
    /// not installed.</summary>
    public void Advance(int ticks)
    {
        for (int t = 0; t < ticks && _installed; t++)
        {
            Ticks++;
            bool chain = _driver.Tick();
            if (chain && _chainsLeft > 0 && --_chainsLeft == 0 && !_resident)
            {
                Silence();
                Uninstall();
                Pump();
            }
        }
    }
}

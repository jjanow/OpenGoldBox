using GoldBox.Core.Sound;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace GoldBox.Client.Audio;

/// <summary>
/// The Client's sound (docs/re/sound.md): the program's sound calls (<see cref="ISoundSink"/>, from the game-logic
/// thread) go to the DOS driver or Amiga effects on the device the setting picks, rendered at 44.1 kHz stereo (the
/// DOS devices on both sides, the Amiga's channels 0 and 3 left, 1 and 2 right) into a MonoGame
/// <see cref="DynamicSoundEffectInstance"/> on the UI thread through its buffer callback.
/// <list type="bullet">
/// <item>Auto-stop cues (step, impact, miss, bump): game logic waits for the driver to finish while the UI thread
/// continues to service the sound output.</item>
/// <item>Resident brackets: the program's bracket lasts as long as its animation (a missile's or spell's flight, the
/// downed picture and its pause), and set auto-stop(10) at its end uninstalls the timer, which silences the tune
/// (DOSBox-X s39, Tandy: the body tune cut at the picture's pause end, 0.92 s, where it would run 1.37 s). A bracket
/// the Client drew an animation in (open for a while) closes at once; one opened and closed with nothing drawn
/// between (a drop the Client does not draw) stays open until its tune ends or the next sound call.</item>
/// </list>
/// </summary>
public sealed partial class ClientAudio : ISoundSink, IDisposable
{
    public const int SampleRate = 44100;
    private const int Chunk = SampleRate / 60;
    private readonly object _lock = new();
    private readonly PorSound? _sound;
    private PcSoundPlayer? _player;
    private readonly AmigaMusic? _music;
    private readonly IAmigaGameSound? _cotab; // Curse's or SotSB's Amiga dispatcher (docs/re/sound.md section 8, section 10)
    private readonly CotabAmigaSound? _curse;
    private ClientSoundDevice? _device;
    private readonly DynamicSoundEffectInstance _out;
    private readonly float[] _samples = new float[Chunk];
    private readonly float[] _right = new float[Chunk];
    private readonly byte[] _bytes = new byte[Chunk * 4];
    private readonly int _uiThread;
    private readonly SoundCallTimeline _timeline = new(SampleRate, 3 * Chunk);
    private bool _resident, _closing;
    private TimeSpan _openedAt;

    /// <summary>A bracket open at least this long had an animation drawn inside it (frames are 16.7 ms).</summary>
    private static readonly TimeSpan DrawnBracket = TimeSpan.FromMilliseconds(15);

    private ClientAudio(PorSound? sound, ClientSoundDevice? device, AmigaMusic? music, DynamicSoundEffectInstance output,
        int uiThread, IAmigaGameSound? cotab = null)
    {
        _sound = sound;
        _music = music;
        _cotab = cotab;
        _curse = cotab as CotabAmigaSound;
        if (LogCalls)
            _timeline.Applied = (sample, at) => Log($"  at sample {sample} ({sample * 1000.0 / SampleRate:F1} ms; call {at:F3})");
        SetDevice(device);
        _out = output;
        _uiThread = uiThread;
        _out.BufferNeeded += FillBuffers;
        FillBuffers(_out, EventArgs.Empty);
        _out.Play();
    }

    /// <summary>The sound device setting (<see cref="ClientSettings.Sound"/>) as a device; null = off.</summary>
    public static ClientSoundDevice? Parse(string? word) => word?.Trim().ToLowerInvariant() switch
    {
        "speaker" or "pc" or "p" => ClientSoundDevice.Speaker,
        "tandy" or "t" => ClientSoundDevice.Tandy,
        "tandy-early" or "pcjr" => ClientSoundDevice.TandyEarly,
        "amiga" => ClientSoundDevice.Amiga,
        "adlib" or "a" => ClientSoundDevice.AdLib,
        "cms" or "gameblaster" or "game-blaster" => ClientSoundDevice.Cms,
        "innovation" or "innov" or "sid" => ClientSoundDevice.Innovation,
        "covox" => ClientSoundDevice.Covox,
        _ => null,
    };

    /// <summary>The setting word of <paramref name="device"/> (<see cref="Parse"/> reads it back); null = <c>"off"</c>.</summary>
    public static string Word(ClientSoundDevice? device) => device switch
    {
        ClientSoundDevice.Speaker => "speaker",
        ClientSoundDevice.Tandy => "tandy",
        ClientSoundDevice.TandyEarly => "tandy-early",
        ClientSoundDevice.Amiga => "amiga",
        ClientSoundDevice.AdLib => "adlib",
        ClientSoundDevice.Cms => "cms",
        ClientSoundDevice.Innovation => "innovation",
        ClientSoundDevice.Covox => "covox",
        _ => "off",
    };

    /// <summary>
    /// Opens the audio output for the imported DOS or Amiga players, or null when neither is present or audio is unavailable.
    /// </summary>
    /// <param name="cotabAmiga">Curse's Amiga sound (docs/re/sound.md section 8): the Amiga device plays it, by the cue words.</param>
    /// <param name="cokAmiga">Champions' Amiga dispatcher at the given sample rate, or null (docs/re/sound.md section 13.7).</param>
    public static ClientAudio? Open(PorSound? sound, ClientSoundDevice? device, AmigaSoundImage? amiga = null,
        CotabAmigaSoundImage? cotabAmiga = null, (CotabAmigaSoundImage Samples, SotsbMxImage Music)? sotsbAmiga = null,
        Func<int, IAmigaGameSound?>? cokAmiga = null)
    {
        var cok = cokAmiga?.Invoke(SampleRate);
        if (sound is null && amiga is null && cotabAmiga is null && sotsbAmiga is null && cok is null)
            return null;
        DynamicSoundEffectInstance? output = null;
        try
        {
            var music = amiga is null ? null : new AmigaMusic(amiga, SampleRate);
            IAmigaGameSound? cotab = cok is not null ? cok : sotsbAmiga is { } sa ? new SotsbAmigaSound(sa.Samples, sa.Music, SampleRate)
                : cotabAmiga is null ? null : new CotabAmigaSound(cotabAmiga, SampleRate);
            output = new DynamicSoundEffectInstance(SampleRate, AudioChannels.Stereo);
            return new ClientAudio(sound, device, music, output, Environment.CurrentManagedThreadId, cotab);
        }
        catch (Exception e) when (e is NoAudioHardwareException or InvalidOperationException or TypeInitializationException
                                       or DllNotFoundException)
        {
            output?.Dispose();
            Console.Error.WriteLine($"sound off: no audio output ({e.Message})");
            return null;
        }
    }

    public ClientSoundDevice? Device
    {
        get
        {
            lock (_lock)
                return _device;
        }
    }

    /// <summary>Applies a change of device or a mute made at a key read, on either game thread.</summary>
    public void SetDevice(ClientSoundDevice? device)
    {
        lock (_lock)
        {
            if (device == ClientSoundDevice.Amiga && !HasAmigaEffects)
                device = ClientSoundDevice.Speaker;
            if (_sound is null && device != ClientSoundDevice.Amiga)
                device = null;
            if (_device == device)
                return;
            if (_device == ClientSoundDevice.Amiga || device is null)
            {
                _music?.Play(0);
                _cotab?.StopAll();
            }
            _device = device;
            _timeline.Clear(); // calls still waiting were for the old player
            _player = device switch
            {
                // AdLib: the effects on the speaker, as SotSB's mode 2 sends them (docs/re/sound.md section 9.1); the
                // AdLib plays SotSB's title music only (ClientAudio.Sotsb). CMS, Innovation, Covox: likewise (SotSB's
                // set-up has no effects for them; the speaker's)
                ClientSoundDevice.Speaker or ClientSoundDevice.AdLib or ClientSoundDevice.Cms or ClientSoundDevice.Innovation
                    or ClientSoundDevice.Covox => _sound!.Player(PcSoundDevice.Speaker, SampleRate),
                ClientSoundDevice.Tandy => _sound!.Player(PcSoundDevice.Tandy, SampleRate),
                ClientSoundDevice.TandyEarly => _sound!.Player(PcSoundDevice.Tandy, SampleRate, TandyChip.Sn76496),
                _ => null,
            };
            // The program's start-up (PoR START 0x45B2, Curse START 0x126: PcSoundPlayer.StartUp). PoR ends with the
            // timer out (each command installs it again); Curse's install stays, and its command never installs.
            _player?.StartUp();
            _resident = false;
            _closing = false;
        }
    }

    /// <summary>The module has the data needed to play sampled effects.</summary>
    public bool HasAmigaEffects => _music?.HasEffects == true || _cotab is not null;

    /// <summary>The sink's Amiga-only word (<see cref="ISoundSink.AmigaWord"/>): <see cref="CotabCommand"/>.</summary>
    public void AmigaWord(int word) => CotabCommand(word);

    /// <summary>
    /// The Amiga port's sound command for its own calls the DOS program has no cue for: Curse's (<c>h0:2ed98</c>,
    /// docs/re/sound.md section 8.1: 14 the start-up fanfare, 16 / 17 songs 1 / 2 (the loot screen and the end game's spirit,
    /// the party destroyed), 18 the wait for the song's end, 255 stop) or SotSB's (<c>h0:31c2c</c>, section 10.1: 14–20 the
    /// tracks, 2 the wait for the track's end, 255). Only on the Amiga device with the game's Amiga data.
    /// </summary>
    public void CotabCommand(int word)
    {
        if (_cotab is null)
            return;
        lock (_lock)
        {
            if (_device != ClientSoundDevice.Amiga)
                return;
            Log($"amiga cotab {word}");
            _cotab.Command(word);
        }
        // The words the program waits in (Curse's 18 for the song's end and 14 for the fanfare, SotSB's 2 for the track's
        // end): the logic thread waits too, capped.
        double cap = _cotab.WaitSeconds(word);
        if (cap > 0 && Environment.CurrentManagedThreadId != _uiThread)
        {
            var started = Clock.Elapsed;
            while (Clock.Elapsed - started < TimeSpan.FromSeconds(cap))
            {
                lock (_lock)
                    if (_device != ClientSoundDevice.Amiga || !_cotab.Waiting(word))
                        break;
                Thread.Sleep(5);
            }
        }
    }

    /// <summary>The Amiga key beep: Curse's <c>h0:39d72</c> (<see cref="CotabAmigaSound.Beep"/>) or SotSB's <c>h0:3de30</c>
    /// (<see cref="SotsbAmigaSound.Beep"/>, the same routine); only on the Amiga device.</summary>
    public void CotabBeep()
    {
        lock (_lock)
            if (_device == ClientSoundDevice.Amiga)
            {
                if (_curse is not null)
                    _curse.Beep();
                else if (_cotab is SotsbAmigaSound sotsb)
                    sotsb.Beep();
            }
    }

    /// <summary>SotSB's Amiga Ctrl-T (<c>h0:31e56</c>, <see cref="SotsbAmigaSound.ToggleMusic"/>): the MX music's master
    /// volume on or off; the flag kept on any device, as the program keeps it whatever plays.</summary>
    public void SotsbToggleMusic()
    {
        lock (_lock)
            if (_cotab is SotsbAmigaSound sotsb)
                sotsb.ToggleMusic();
    }

    /// <summary>Curse's Amiga song still playing (command 18 waits on it; <see cref="CotabAmigaSound.SongPlaying"/>).</summary>
    public bool CotabSongPlaying
    {
        get
        {
            lock (_lock)
                return _curse is not null && _device == ClientSoundDevice.Amiga && _curse.SongPlaying;
        }
    }

    /// <summary>
    /// The DOS cue's word as Curse's Amiga dispatcher takes it: the same words (Cast 2 … missile 12, the title 13, Stop
    /// 255). The gate words 0 / 1 come only from the DOS program's disk loads and Ctrl-S (the Client's own mute), which
    /// the Amiga port does not send: null.
    /// </summary>
    public static int? CotabWord(SoundCue cue) => CotabAmigaSound.Word(cue);

    /// <summary>
    /// The Amiga's PlaySong(n) (hunk 27 +0x6E54): 0 stops, 1–6 start song n (docs/re/sound.md section 5.3: 1 the intro and the
    /// camp, 2 a battle, 3 a character or icon accepted, 5 the party killed). Nothing without the Amiga music.
    /// </summary>
    public void PlaySong(int song)
    {
        if (_music is null || _cotab is not null) // PoR's songs; Curse's Amiga plays its own (CotabCommand)
            return;
        lock (_lock)
        {
            if (_device is not null)
            {
                Log($"song {song}");
                _music.Play(song);
            }
        }
    }

    /// <summary>GOLDBOX_SOUND_LOG=1: each sound call on stderr with the time (for comparing with captures).</summary>
    private static readonly bool LogCalls = Environment.GetEnvironmentVariable("GOLDBOX_SOUND_LOG") == "1";
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

    [ThreadStatic] private static double t_late;

    /// <summary>
    /// The next sound call on this thread was due <paramref name="late"/> before it is made (a pause that ended on a
    /// frame): Curse's calls are placed in the stream at their due time (<see cref="SoundCallTimeline"/>).
    /// </summary>
    public static void NextCallLate(TimeSpan late) => t_late = late.TotalSeconds;

    private static double CallTime()
    {
        double at = Clock.Elapsed.TotalSeconds - t_late;
        t_late = 0;
        return at;
    }

    /// <summary>A line in the sound log (GOLDBOX_SOUND_LOG=1) from elsewhere in the Client, on the same clock.</summary>
    public static void LogLine(string what) => Log(what);

    private static void Log(string what)
    {
        if (LogCalls)
            Console.Error.WriteLine($"sound {Clock.Elapsed.TotalSeconds:F3} {what}");
    }

    private volatile bool _instant;

    /// <summary>
    /// QoL animation speed Instant (<see cref="Play.AnimationSpeed.Instant"/>): the logic does not wait out an auto-stop
    /// sound (a step, hit, miss: the program's busy-wait, docs/re/sound.md section 2), and a cue that comes while one still
    /// sounds is skipped rather than queued, so the sounds never pile up behind the fight (also outside fights: the 3D
    /// view's step and bump sounds no longer pace walking). Resident brackets (flights,
    /// the body) are unchanged: their end cuts the tune. Off = the program's waits.
    /// </summary>
    public bool Instant
    {
        get => _instant;
        set => _instant = value;
    }

    public void Cue(SoundCue cue)
    {
        PcSoundPlayer player;
        bool wait;
        double at = CallTime();
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga && _cotab is not null)
            {
                Log($"amiga cotab {cue}");
                if (_cotab.CueWord(cue) is { } word)
                    _cotab.Command(word);
                return;
            }
            if (_device == ClientSoundDevice.Amiga)
            {
                Log($"amiga {cue}");
                if (cue == SoundCue.Stop)
                    _music!.Play(0);
                else
                    _music!.PlayEffect(cue);
                return;
            }
            if (_player is not { } active)
                return;
            player = active;
            if (_instant && !_resident && player.Busy && player.Unit == PcSoundCommandUnit.Por13)
            {
                Log($"{cue} skipped (instant)");
                return; // QoL Instant: an auto-stop sound still running is not queued behind (no pile-up); Curse has none
            }
            Log(cue.ToString());
            if (player.Unit == PcSoundCommandUnit.Cotab13)
            {
                // Curse's command only programs the driver (sound.md section 6.2): placed in the stream at its time, so a
                // restart keeps its gap to the last call however far ahead the output has rendered (sound.md section 6.3).
                _timeline.Add(at, () => player.Cue(cue));
                return;
            }
            if (_resident && _closing)
                CloseBracket();
            _held = false; // a cue right after a waited one starts where that one ended (FillBuffers)
            player.Cue(cue);
            // Curse's command (sound.md section 6.2) only programs the driver: the program never waits in it.
            wait = !_resident && !_instant && player.Unit == PcSoundCommandUnit.Por13;
            _awaited = wait;
        }
        // The program busy-waits in the sound command until an auto-stop sound is cut; the logic thread does too.
        if (wait && Environment.CurrentManagedThreadId != _uiThread)
        {
            var started = Clock.Elapsed;
            while (Clock.Elapsed - started < TimeSpan.FromMilliseconds(500))
            {
                lock (_lock)
                    if (_player != player || !player.Busy)
                        break;
                Thread.Sleep(2);
            }
        }
    }

    public void BeginResident()
    {
        Log("(");
        lock (_lock)
        {
            _held = false;
            _closing = false;
            if (_player is null || _resident)
                return; // a new bracket right after a deferred one: the timer stays
            _resident = true;
            _openedAt = Clock.Elapsed;
            _player.BeginResident();
        }
    }

    public void EndResident()
    {
        Log(")");
        lock (_lock)
            if (_resident)
            {
                if (Clock.Elapsed - _openedAt >= DrawnBracket)
                    CloseBracket(); // the timer uninstall silences the tune (CS:13B1)
                else
                    _closing = true;
            }
    }

    /// <summary>
    /// A bracket with nothing drawn between its ends (a cast aimed at the caster's own square): the program's timer is
    /// uninstalled before its first tick, so the cue sounds nothing there, and a deferred bracket still sounding is cut
    /// by that uninstall (DOSBox-X s43). The tune is still started in the driver, as the program does, so its voices
    /// tick in the next bracket until that bracket's own cue replaces them; install, cue and uninstall run under one
    /// lock, so no buffer is rendered between them. Under Amiga sound the effect plays as a cue does (unchanged).
    /// </summary>
    public void EmptyResident(SoundCue cue)
    {
        Log($"({cue})");
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga)
            {
                if (_cotab is not null)
                {
                    if (_cotab.CueWord(cue) is { } word)
                        _cotab.Command(word);
                }
                else
                    _music!.PlayEffect(cue);
                return;
            }
            if (_player is not { } player)
                return;
            if (player.Unit == PcSoundCommandUnit.Cotab13)
            {
                _timeline.Add(Clock.Elapsed.TotalSeconds, () => player.Cue(cue)); // no brackets in Curse (section 6.2)
                return;
            }
            if (_resident)
                CloseBracket();
            player.BeginResident();
            player.Cue(cue);
            player.EndResident();
        }
    }

    /// <summary>
    /// Curse's overlay-load bracket (<c>tpov_003c:17e4</c>, COMBAT; sound.md section 6.2): command 255 (tune 0 on both devices,
    /// the timer out) before the units are read, the install CS:00D4 (the timer in, tune 0 on the speaker then the
    /// Tandy) after, so whatever still sounds is cut. PoR has no such bracket; the Amiga port has its own players.
    /// </summary>
    public void OverlayLoadBegin()
    {
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga || _player is not { Unit: PcSoundCommandUnit.Cotab13 } player)
                return;
            Log("overlay load (");
            _timeline.Add(Clock.Elapsed.TotalSeconds, () => player.Command(255)); // after the cues before it
            _held = false;
        }
    }

    public void OverlayLoadEnd()
    {
        lock (_lock)
        {
            if (_device == ClientSoundDevice.Amiga || _player is not { Unit: PcSoundCommandUnit.Cotab13 } player)
                return;
            Log("overlay load )");
            _timeline.Add(Clock.Elapsed.TotalSeconds, player.Suspend);
            _held = false;
        }
    }

    private void CloseBracket()
    {
        _player?.EndResident();
        _resident = false;
        _closing = false;
    }

    /// <summary>Service the audio backend while the UI thread waits for a synchronous game command.</summary>
    internal void Update() => FrameworkDispatcher.Update();

    private void FillBuffers(object? sender, EventArgs args)
    {
        // The dispatcher removes played buffers and calls this handler. Both operations must stay on the UI thread.
        while (_out.PendingBufferCount < 3)
        {
            int n = Chunk;
            lock (_lock)
            {
                if (_held)
                {
                    // Only while buffers are still queued: the next BufferNeeded comes when one of them is played, so
                    // an empty queue would never call back (a stalled UI thread drains it).
                    if (Clock.Elapsed - _heldSince < HoldFor && _out.PendingBufferCount >= 2)
                        return;
                    _held = false;
                }
                if (_player is { } player)
                {
                    // A cue the logic thread waits on: the buffer ends where it stops, and nothing more is rendered
                    // until the next sound call (or HoldFor), so a cue that follows at once starts on that sample as
                    // in the program (DOS: the second of two back-to-back cues 109.85 ms after the first's rise, the
                    // step's 26 driver ticks; the Client was 116.67 ms, the 60 Hz buffer after the stop).
                    if (player.Unit == PcSoundCommandUnit.Cotab13)
                        _timeline.Render(_samples, s => player.Render(s));
                    else
                        n = player.Render(_samples, _awaited);
                    if (n < Chunk)
                    {
                        Array.Clear(_samples, n, Chunk - n);
                        _awaited = false;
                        _held = true;
                        _heldSince = Clock.Elapsed;
                    }
                    if (_resident && _closing && !player.Driver.Busy(player.Device))
                        CloseBracket();
                }
                else
                    Array.Clear(_samples);
                Array.Copy(_samples, _right, Chunk); // the DOS effects are mono: the same on both sides (the CMS title music is stereo)
                if (_device is not null)
                    _music?.Render(_samples.AsSpan(0, n), _right.AsSpan(0, n));
                if (_device == ClientSoundDevice.Amiga)
                    _cotab?.Render(_samples.AsSpan(0, n), _right.AsSpan(0, n));
                RenderTitleMusic(_samples.AsSpan(0, n), _right.AsSpan(0, n)); // SotSB's title song (ClientAudio.Sotsb)
                RenderCokSong(_samples.AsSpan(0, n), _right.AsSpan(0, n)); // Champions' title song (ClientAudio.Cok)
                RenderPod(_samples.AsSpan(0, n), _right.AsSpan(0, n)); // PoD's songs and effects (ClientAudio.Pod)
            }
            for (int i = 0; i < n; i++)
            {
                int l = (int)Math.Round(Math.Clamp(_samples[i], -1f, 1f) * 32767);
                int r = (int)Math.Round(Math.Clamp(_right[i], -1f, 1f) * 32767);
                _bytes[4 * i] = (byte)l;
                _bytes[4 * i + 1] = (byte)(l >> 8);
                _bytes[4 * i + 2] = (byte)r;
                _bytes[4 * i + 3] = (byte)(r >> 8);
            }
            if (n > 0)
                _out.SubmitBuffer(_bytes, 0, 4 * n); // 16-bit stereo
        }
    }

    /// <summary>The longest the output holds at a waited cue's end for the next call (one 60 Hz buffer).</summary>
    private static readonly TimeSpan HoldFor = TimeSpan.FromMilliseconds(16);
    private bool _awaited, _held;
    private TimeSpan _heldSince;

    public void Dispose()
    {
        _out.BufferNeeded -= FillBuffers;
        _out.Stop();
        _out.Dispose();
    }
}

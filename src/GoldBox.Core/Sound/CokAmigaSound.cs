namespace GoldBox.Core.Sound;

/// <summary>
/// Champions of Krynn Amiga v1.0's sound (docs/re/sound.md section 14): the program's sound words
/// (<see cref="CokAmigaPlayer"/>) run each vertical blank (the PAL frame, <see cref="AmigaMusic.TickHz"/>) on audio.device's
/// channels (<see cref="AudioDeviceSynth"/>). Words: 0 off, 1 on, 2–22 the effects, 23 the title's song, 253 / 254 load and
/// forget the effects, 255 stop. The song plays once. Not thread-safe.
/// </summary>
public sealed class CokAmigaSound : IAmigaGameSound
{
    /// <summary>The title's song (<c>h7:a76</c>).</summary>
    public const int SongWord = 23;

    private readonly CokAmigaPlayer _player;
    private readonly AudioDeviceSynth _device;
    private readonly double _samplesPerTick;
    private double _untilTick;

    public CokAmigaSound(CokAmigaSoundImage image, int sampleRate)
    {
        var at = new int[image.Samples.Count];
        int size = 0x100;
        for (int i = 0; i < at.Length; i++)
        {
            at[i] = size;
            size += (image.Samples[i].Data.Length + 1) & ~1;
        }
        var memory = new sbyte[size];
        for (int i = 0; i < at.Length; i++)
            image.Samples[i].Data.CopyTo(memory, at[i]);
        _device = new AudioDeviceSynth(memory, sampleRate);
        _player = new CokAmigaPlayer(image, new Output(_device, at));
        _samplesPerTick = sampleRate / AmigaMusic.TickHz;
    }

    private sealed class Output(AudioDeviceSynth device, int[] at) : ICokAmigaAudio
    {
        public void Write(int channel, int sample, int offset, int length, int period, int volume, int cycles) =>
            device.WriteAt(channel, true, at[sample] + offset, length, period, volume, cycles);

        // audio.device changes the write in progress; on a silent channel there is none
        public void PerVol(int channel, int period, int volume)
        {
            if (device.Playing(channel))
                device.PerVol(channel, period, volume);
        }

        public void Finish(int channel) => device.Finish(channel);
    }

    /// <summary>
    /// The Amiga program's word where the DOS program calls <c>root:7EA0</c> with <paramref name="command"/> (docs/re/sound.md
    /// section 14.5, the two programs' callers side by side): 2 cast, 3 damage message (<see cref="MessageWord"/> has its
    /// exceptions), 4 effect message, 5 downed (<see cref="DownedWord"/>), 6 the axe and boulder missiles, 7 hit, 8 lightning
    /// bolt, 9 miss and thrown, 10 step, 11 fireball, 12 arrow; 255 stop; null: none (no Amiga
    /// caller sends the words 0 and 1). The DOS program also sends 12 as a missile leaves (<c>tpov_0088:2bf5</c>), where the
    /// Amiga program is silent: that call passes no word (<see cref="ISoundSink.Cue(SoundCue, int?)"/>).
    /// </summary>
    public static int? DosWord(int command) => command switch
    {
        255 => 255,
        2 => 2,
        3 => 19,
        4 => 7,
        5 => 10,
        6 => 13,
        7 => 14,
        8 => 15,
        9 => 16,
        10 => 17,
        11 => 19,
        12 => 20,
        _ => null,
    };

    /// <summary>
    /// A creature moves in a fight (DOS <c>tpov_0088:094a</c>, command 10; Amiga <c>h96:be0</c>): the step (17) for size
    /// class 1 (the placement record's byte +5), the heavy step (18) for any larger.
    /// </summary>
    public static int MoveWord(int size) => size == 1 ? 17 : 18;

    /// <summary>
    /// A damage message in a fight (DOS <c>tpov_00e6:2316</c>, command 3; Amiga <c>h63:280a</c>): word 3 while the cell of
    /// the effect being added (<c>h5:2475</c>, set by the effect add <c>h62:0144</c> and cleared by an immunity
    /// <c>h27:02ae</c>: <see cref="Game.EffectCells.PendingEffect"/>) holds 0x42 or 0x55 or spell 0x33 is being cast
    /// (<c>h5:2471</c>, <see cref="Game.EffectCells.Spell"/>), else 19.
    /// </summary>
    public static int MessageWord(int pendingEffect, int castSpell) =>
        pendingEffect is 0x42 or 0x55 || castSpell == 0x33 ? 3 : 19;

    /// <summary>
    /// A creature goes down in a fight (DOS <c>tpov_0116:0eb8</c>, command 5; Amiga <c>h48:13c8</c>): by the size class 2 or
    /// 3 word 11, 4 word 12; size 1 word 10 with a character level (the DOS record's highest level 0xD6), else 8 with fewer
    /// than 3 rolled hit points (DOS record 0x11B), else 9. Outside a fight (<c>:0e19</c>, <c>h48:130a</c>) word 10. Any
    /// other size: none (null).
    /// </summary>
    public static int? DownedWord(int size, int highestLevel, int rolledHitPoints) => size switch
    {
        1 => highestLevel != 0 ? 10 : rolledHitPoints < 3 ? 8 : 9,
        2 or 3 => 11,
        4 => 12,
        _ => null,
    };

    /// <summary><see cref="DownedWord(int, int, int)"/> from the creature's DOS record.</summary>
    public static int? DownedWord(int size, Ecl.EclCharacter c) => DownedWord(size, c[0xD6], c[0x11B]);

    /// <summary>Word 21, turning undead (<c>h96:1a4c</c>, per creature turned) and word 22, a creature gated in
    /// (<c>h27:2f4a</c>): the Amiga program's own, the DOS program is silent there.</summary>
    public const int TurnWord = 21, GateWord = 22;

    /// <summary>The DOS cue's word: a cue's number less one is the DOS command (<see cref="DosWord"/>).</summary>
    public int? CueWord(SoundCue cue) => cue == SoundCue.Stop ? 255 : DosWord((int)cue - 1);

    /// <summary>The title's song starts (word 23 at <c>h7:a76</c>): the program has one, whatever <paramref name="song"/>.</summary>
    public void StartSong(int song) => Command(SongWord);

    /// <summary>The title's end (<c>h7:bb8</c>, <c>:bc2</c>): words 254 and 253.</summary>
    public void StopSong()
    {
        Command(254);
        Command(253);
    }

    /// <summary>The program never waits for a sound.</summary>
    public double WaitSeconds(int word) => 0;

    public bool Waiting(int word) => false;

    public bool SongPlaying => _player.SongPlaying;

    public bool Busy => _player.Busy;

    public bool SoundOn => _player.SoundOn;

    /// <summary>The A500 output filter (<see cref="PaulaSynth.Filter"/>); the program leaves it on.</summary>
    public bool Filter
    {
        get => _device.Filter;
        set => _device.Filter = value;
    }

    public void Command(int word) => _player.Command(word);

    public void StopAll() => _player.Command(255);

    public void Render(Span<float> left, Span<float> right)
    {
        for (int i = 0; i < left.Length;)
        {
            if (_untilTick <= 0)
            {
                _player.Tick();
                _untilTick += _samplesPerTick;
            }
            int n = Math.Min(left.Length - i, Math.Max(1, (int)Math.Ceiling(_untilTick)));
            _device.Render(left.Slice(i, n), right.Slice(i, n));
            _untilTick -= n;
            i += n;
        }
    }
}

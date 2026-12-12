namespace GoldBox.Core.Sound;

/// <summary>
/// The MOS 6581 SID (the Innovation SSI-2001's chip), written for this engine from the chip's data sheet (MOS 6581
/// "Sound Interface Device", 1982) and its published behaviour; no third-party code. Three voices of a 24-bit phase
/// accumulator (frequency register × clock / 2^24) with the triangle, sawtooth, pulse (12-bit width) and noise
/// (23-bit shift register clocked by accumulator bit 19) waveforms, sync, ring modulation and the test bit; the
/// 8-bit ADSR envelope with the chip's rate-counter periods (9, 32, 63 .. 31251 cycles: the data sheet's attack times at
/// 1 MHz over 255 steps, rounded as measured on real chips) and its piecewise-exponential decay and release (the step
/// period ×2, 4, 8, 16, 30 below levels 93, 54, 26, 14, 6) and the noise register's taps and output bits: not in the
/// data sheet; published chip measurements (C64 community documentation of the 6581), taken as the chip's facts (the
/// title song's sawtooth notes and envelopes match DOSBox-X's SID within the spectra below); the filter as a two-pole
/// state-variable
/// filter (low, band and high pass, resonance), its cutoff the curve measured on DOSBox-X's reSID (s171, the reference
/// emulator: real 6581s vary a lot, so the project follows the one DOSBox-X plays; see <see cref="CutoffHz"/>), and
/// the 4-bit master volume.
/// Simplifications, settled by rule (b) as outside what the game plays (s173): two waveforms at once give their bitwise
/// AND (the chip's combined waveforms are analogue and differ, and noise with another waveform can empty its shift
/// register): SotSB's played parts set one waveform each (sawtooth;
/// <c>SotsbMusicTests</c> checks every control write), combined ones occur only on the as-program
/// comparison path of the part reader's original bug; the ADSR delay bug (an envelope start delayed by the rate
/// counter's phase: machine timing), the waveform and volume DC offsets (constant levels: the
/// driver writes the volume register once, at its init, 1Fh) and the filter's distortion (analogue, chip to chip) are not modelled. Against DOSBox-X's reSID the title
/// song's semitone bands correlate 0.991 at 0.5 dB (sound.md section 9.6, "Card check"). Clocked in steps of
/// <see cref="Step"/> cycles.
/// What SotSB's title song needs (s171, docs/re/sound.md section 9.6): one cutoff, register value 5FFh (12.9 kHz on
/// the measured curve, where the data sheet's linear one gave 9.0 kHz), low pass, resonance 0;
/// combined waveforms only on the as-program comparison path (the engine's parts play sawtooth alone).
/// </summary>
public sealed class Sid6581Chip
{
    /// <summary>Cycles per <see cref="Generate"/>.</summary>
    public const int Step = 8;

    private static readonly int[] RatePeriods =
        [9, 32, 63, 95, 149, 220, 267, 313, 392, 977, 1954, 3126, 3907, 11720, 19532, 31251];

    private static readonly int[] NoiseTaps = [20, 18, 14, 11, 9, 5, 2, 0];

    private sealed class Voice
    {
        public int Freq, Pulse, Control, AttackDecay, SustainRelease;
        public uint Acc;            // 24 bits
        public uint Noise = 0x7FFFF8;
        public bool MsbRising;
        public int Envelope;        // 0..255
        public int State;           // 0 attack, 1 decay / sustain, 2 release
        public int RateCounter, ExpCounter;
        public bool Gate;
    }

    private readonly Voice[] _v = [new(), new(), new()];
    private readonly double _clock;
    // The filter's cutoff (Hz) at register values 000h, 080h .. 580h, 5FFh, 680h, 7FFh: DOSBox-X 2026.01.02's reSID
    // (`[innova]` quality 3, 48 kHz), the −3 dB point of a low-passed noise voice (docs/re/sound.md section 9.6, "Card
    // synthesis"). 680h and above measured 13.5–14.8 kHz at the capture's own ceiling (48 kHz output): kept as those
    // two ends.
    private static readonly (int Reg, double Hz)[] CutoffCurve =
    [
        (0x000, 211), (0x080, 211), (0x100, 223), (0x180, 258), (0x200, 398), (0x280, 680), (0x300, 1465),
        (0x380, 2871), (0x400, 3703), (0x480, 5719), (0x500, 8074), (0x580, 10641), (0x5FF, 12914), (0x680, 13500),
        (0x7FF, 14800),
    ];

    /// <summary>The cutoff (Hz) of the 11-bit register value: the measured curve, linear between its points.</summary>
    public static double CutoffHz(int register)
    {
        register = Math.Clamp(register, 0, 0x7FF);
        for (int i = 1; i < CutoffCurve.Length; i++)
        {
            var (r1, h1) = CutoffCurve[i];
            if (register > r1)
                continue;
            var (r0, h0) = CutoffCurve[i - 1];
            return h0 + (h1 - h0) * (register - r0) / (r1 - r0);
        }
        return CutoffCurve[^1].Hz;
    }

    private int _cutoff, _resFilt, _modeVol;
    private double _low, _band;

    public Sid6581Chip(double clock) => _clock = clock;

    public void Write(int reg, byte value)
    {
        if (reg < 21)
        {
            var v = _v[reg / 7];
            switch (reg % 7)
            {
                case 0: v.Freq = v.Freq & 0xFF00 | value; break;
                case 1: v.Freq = v.Freq & 0x00FF | value << 8; break;
                case 2: v.Pulse = v.Pulse & 0xF00 | value; break;
                case 3: v.Pulse = v.Pulse & 0x0FF | (value & 0x0F) << 8; break;
                case 4:
                {
                    bool gate = (value & 1) != 0;
                    if (gate && !v.Gate)
                        v.State = 0;
                    else if (!gate && v.Gate)
                        v.State = 2;
                    v.Gate = gate;
                    v.Control = value;
                    if ((value & 8) != 0)
                    {
                        v.Acc = 0;
                        v.Noise = 0x7FFFF8;
                    }
                    break;
                }
                case 5: v.AttackDecay = value; break;
                case 6: v.SustainRelease = value; break;
            }
            return;
        }
        switch (reg)
        {
            case 0x15: _cutoff = _cutoff & 0x7F8 | value & 7; break;
            case 0x16: _cutoff = _cutoff & 7 | value << 3; break;
            case 0x17: _resFilt = value; break;
            case 0x18: _modeVol = value; break;
        }
    }

    private void ClockOscillators()
    {
        var prevMsb = new bool[3];
        for (int i = 0; i < 3; i++)
        {
            var v = _v[i];
            prevMsb[i] = (v.Acc & 0x800000) != 0;
            if ((v.Control & 8) != 0)
                continue;
            uint before = v.Acc;
            v.Acc = (v.Acc + (uint)(v.Freq * Step)) & 0xFFFFFF;
            // the noise register shifts when bit 19 rises (once per rise: Step cycles never span two at these rates)
            if ((before & 0x080000) == 0 && (v.Acc & 0x080000) != 0)
            {
                uint bit = ((v.Noise >> 22) ^ (v.Noise >> 17)) & 1;
                v.Noise = (v.Noise << 1 | bit) & 0x7FFFFF;
            }
            v.MsbRising = !prevMsb[i] && (v.Acc & 0x800000) != 0;
        }
        // sync: a voice restarts when the previous voice's accumulator MSB rises (voice 0 follows voice 2)
        for (int i = 0; i < 3; i++)
            if ((_v[i].Control & 2) != 0 && _v[(i + 2) % 3].MsbRising)
                _v[i].Acc = 0;
    }

    private int Wave(int i)
    {
        var v = _v[i];
        int sel = v.Control >> 4;
        if (sel == 0)
            return 0;
        int output = 0xFFF;
        uint acc = v.Acc;
        if ((sel & 1) != 0)
        {
            uint msb = acc & 0x800000;
            if ((v.Control & 4) != 0)
                msb ^= _v[(i + 2) % 3].Acc & 0x800000;
            output &= (int)(((msb != 0 ? ~acc : acc) >> 11) & 0xFFF);
        }
        if ((sel & 2) != 0)
            output &= (int)(acc >> 12);
        if ((sel & 4) != 0)
            output &= (v.Control & 8) != 0 || (acc >> 12) >= v.Pulse ? 0xFFF : 0;
        if ((sel & 8) != 0)
        {
            uint n = v.Noise;
            int noise = (int)((n >> 20 & 1) << 11 | (n >> 18 & 1) << 10 | (n >> 14 & 1) << 9 | (n >> 11 & 1) << 8
                | (n >> 9 & 1) << 7 | (n >> 5 & 1) << 6 | (n >> 2 & 1) << 5 | (n & 1) << 4);
            output &= noise;
            if ((sel & 7) != 0)
            {
                // noise with another waveform: the output's low bits pull the shift register's tapped bits low, so it
                // empties (the chip's published behaviour)
                uint keep = 0x7FFFFF;
                for (int k = 0; k < 8; k++)
                    if ((output >> (11 - k) & 1) == 0)
                        keep &= ~(1u << NoiseTaps[k]);
                v.Noise &= keep;
            }
        }
        return output;
    }

    private void ClockEnvelope(Voice v)
    {
        int rate = v.State switch
        {
            0 => RatePeriods[v.AttackDecay >> 4],
            1 => RatePeriods[v.AttackDecay & 15],
            _ => RatePeriods[v.SustainRelease & 15],
        };
        v.RateCounter += Step;
        while (v.RateCounter >= rate)
        {
            v.RateCounter -= rate;
            if (v.State == 0)
            {
                v.ExpCounter = 0;
                if (++v.Envelope >= 0xFF)
                {
                    v.Envelope = 0xFF;
                    v.State = 1;
                }
                continue;
            }
            int expPeriod = v.Envelope switch { > 93 => 1, > 54 => 2, > 26 => 4, > 14 => 8, > 6 => 16, _ => 30 };
            if (++v.ExpCounter < expPeriod)
                continue;
            v.ExpCounter = 0;
            if (v.State == 1)
            {
                int sustain = (v.SustainRelease >> 4) * 0x11;
                if (v.Envelope > sustain)
                    v.Envelope--;
            }
            else if (v.Envelope > 0)
                v.Envelope--;
        }
    }

    /// <summary>One output sample after <see cref="Step"/> cycles: −1..1 at full scale.</summary>
    public float Generate()
    {
        ClockOscillators();
        double filtered = 0, direct = 0;
        for (int i = 0; i < 3; i++)
        {
            ClockEnvelope(_v[i]);
            double s = (Wave(i) - 0x800) * _v[i].Envelope / 256.0;
            if (i == 2 && (_modeVol & 0x80) != 0 && (_resFilt & 4) == 0)
                continue; // voice 3 off (3OFF, unfiltered only)
            if ((_resFilt >> i & 1) != 0)
                filtered += s;
            else
                direct += s;
        }
        // the state-variable filter
        double fc = CutoffHz(_cutoff);
        double rate = _clock / Step;
        double f = 2 * Math.Sin(Math.PI * Math.Min(fc, rate / 6) / rate);
        double damping = 1.0 / (0.707 + (_resFilt >> 4) * (1.7 - 0.707) / 15);
        double high = filtered - _low - damping * _band;
        _band += f * high;
        _low += f * _band;
        double outF = 0;
        if ((_modeVol & 0x10) != 0)
            outF += _low;
        if ((_modeVol & 0x20) != 0)
            outF += _band;
        if ((_modeVol & 0x40) != 0)
            outF += high;
        return (float)((direct + outF) * (_modeVol & 15) / 15 / (2048.0 * 3));
    }
}

/// <summary>
/// The Innovation SSI-2001 as SotSB's driver addresses it: the SID's registers at 280h..298h, clocked at 894,886 Hz
/// (the ISA bus's 14.31818 MHz / 16, as DOSBox-X's <c>innova.cpp</c> clocks it). The DC blocked, resampled linearly.
/// </summary>
public sealed class SidSynth
{
    public const double Clock = 894886;
    private readonly Sid6581Chip _chip = new(Clock);
    private readonly double _step;
    private readonly DcBlocker _dc;
    private double _pos = 1;
    private float _prev, _next;

    public SidSynth(int sampleRate)
    {
        _step = Clock / Sid6581Chip.Step / sampleRate;
        _dc = new DcBlocker(Clock / Sid6581Chip.Step);
    }

    public float Gain { get; set; } = 1.0f;

    public void Out(int port, byte value)
    {
        if (port is >= 0x280 and < 0x2A0)
            _chip.Write(port - 0x280, value);
    }

    public void Render(Span<float> buffer, int n)
    {
        for (int i = 0; i < n; i++)
        {
            while (_pos >= 1)
            {
                _pos -= 1;
                _prev = _next;
                _next = _dc.Next(_chip.Generate());
            }
            buffer[i] += (_prev + (_next - _prev) * (float)_pos) * Gain;
            _pos += _step;
        }
    }
}

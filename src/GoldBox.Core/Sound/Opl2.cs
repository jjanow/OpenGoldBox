// The YM3812 (OPL2) core below is a C# port of the OPL2 parts of ymfm (https://github.com/aaronsgiles/ymfm:
// ymfm.h, ymfm_fm.h, ymfm_fm.ipp, ymfm_opl.h, ymfm_opl.cpp), cut to the YM3812 (no timers, status, IRQs, OPL3/OPL4,
// 4-operator channels, SSG-EG, OPLL or save states). Its licence:
//
// BSD 3-Clause License
//
// Copyright (c) 2021, Aaron Giles
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// 1. Redistributions of source code must retain the above copyright notice, this
//    list of conditions and the following disclaimer.
//
// 2. Redistributions in binary form must reproduce the above copyright notice,
//    this list of conditions and the following disclaimer in the documentation
//    and/or other materials provided with the distribution.
//
// 3. Neither the name of the copyright holder nor the names of its
//    contributors may be used to endorse or promote products derived from
//    this software without specific prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
// DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
// FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
// DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
// SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
// CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
// OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
// OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

namespace GoldBox.Core.Sound;

/// <summary>
/// The Yamaha YM3812 (OPL2, the AdLib's chip), ported from ymfm (BSD-3, notice above): 9 two-operator channels, the
/// rhythm mode's five drums, the AM / PM LFOs, the four waveforms (when register 01h bit 5 allows them), and the
/// YM3014 DAC's floating-point truncation. One <see cref="Generate"/> is one sample at <see cref="NativeRate"/>
/// (clock / 72). Register writes take effect from the next sample, as in ymfm.
/// </summary>
public sealed class Opl2Chip
{
    public const double ClockHz = 3_579_545.0;
    public const double NativeRate = ClockHz / 72;

    private const int Channels = 9;
    private const int Operators = 18;
    private const int WaveformLength = 0x400;
    private const uint EgMax = 0x3FF;
    private const uint EgQuiet = 0x380;
    private const uint EgAttackFull = 62;
    private const int EgAttack = 1, EgDecay = 2, EgSustain = 3, EgRelease = 4;
    private const uint PhaseStepDynamic = 1;
    private const int KeyonNormal = 0, KeyonRhythm = 1;

    private readonly byte[] _regs = new byte[0x100];
    private readonly ushort[][] _waveforms = new ushort[4][];
    private readonly Operator[] _ops = new Operator[Operators];
    private readonly Channel[] _channels = new Channel[Channels];
    private ushort _lfoAmCounter, _lfoPmCounter;
    private uint _noiseLfsr = 1;
    private byte _lfoAm;
    private uint _envCounter;
    private uint _activeChannels = 0x1FF, _modifiedChannels = 0x1FF;
    private uint _prepareCount;

    public Opl2Chip()
    {
        for (int w = 0; w < 4; w++)
            _waveforms[w] = new ushort[WaveformLength];
        var wf0 = _waveforms[0];
        for (uint i = 0; i < WaveformLength; i++)
            wf0[i] = (ushort)(AbsSinAttenuation(i) | (Bit(i, 9) << 15));
        ushort zero = wf0[0];
        for (uint i = 0; i < WaveformLength; i++)
        {
            _waveforms[1][i] = Bit(i, 9) != 0 ? zero : wf0[i];
            _waveforms[2][i] = (ushort)(wf0[i] & 0x7FFF);
            _waveforms[3][i] = Bit(i, 8) != 0 ? zero : (ushort)(wf0[i] & 0x7FFF);
        }
        for (int n = 0; n < Operators; n++)
            _ops[n] = new Operator(this, (uint)(n + 2 * (n / 6)));
        int[][] map = [[0, 3], [1, 4], [2, 5], [6, 9], [7, 10], [8, 11], [12, 15], [13, 16], [14, 17]];
        for (int c = 0; c < Channels; c++)
            _channels[c] = new Channel(this, (uint)c, _ops[map[c][0]], _ops[map[c][1]]);
    }

    /// <summary>Writes <paramref name="data"/> to register <paramref name="register"/> (the index at 388h, the data at 389h).</summary>
    public void Write(int register, byte data)
    {
        register &= 0xFF;
        if (register == 0x04)
        {
            // the mode register: timers and IRQ, not modelled (bit 7 resets the flags only)
            if (Bit(data, 7) != 0)
                _regs[4] |= 0x80;
            else
                _regs[4] = data;
            return;
        }
        _regs[register] = data;
        _modifiedChannels = 0x1FF;
        if (register == 0xBD)
        {
            uint mask = Bit(data, 5) != 0 ? Bits(data, 0, 5) : 0;
            _channels[6].KeyOnOff(Bit(mask, 4) != 0 ? 3u : 0, KeyonRhythm);
            _channels[7].KeyOnOff(Bit(mask, 0) | (Bit(mask, 3) << 1), KeyonRhythm);
            _channels[8].KeyOnOff(Bit(mask, 2) | (Bit(mask, 1) << 1), KeyonRhythm);
        }
        else if ((register & 0xF0) == 0xB0 && (register & 0x0F) < 9)
            _channels[register & 0x0F].KeyOnOff(Bit(data, 5) != 0 ? 15u : 0, KeyonNormal);
    }

    /// <summary>One sample at <see cref="NativeRate"/>: the chip clocked once, its output through the DAC (16-bit).</summary>
    public short Generate()
    {
        Clock();
        int output = 0;
        Output(ref output, 1, 32767);
        return RoundtripFp(output);
    }

    // ---- registers (opl_registers_base<2>) ----

    private uint Reg(uint offset, int start, int count, uint extra = 0) => Bits(_regs[(offset + extra) & 0xFF], start, count);
    private uint WaveformEnable => Reg(0x01, 5, 1);
    private uint NoteSelect => Reg(0x08, 6, 1);
    private uint LfoAmDepth => Reg(0xBD, 7, 1);
    private uint LfoPmDepth => Reg(0xBD, 6, 1);
    private uint RhythmEnable => Reg(0xBD, 5, 1);
    private uint ChBlockFreq(uint ch) => (Reg(0xB0, 0, 5, ch) << 8) | Reg(0xA0, 0, 8, ch);
    private uint ChFeedback(uint ch) => Reg(0xC0, 1, 3, ch);
    private uint ChAlgorithm(uint ch) => Reg(0xC0, 0, 1, ch);
    private uint OpLfoAmEnable(uint op) => Reg(0x20, 7, 1, op);
    private uint OpLfoPmEnable(uint op) => Reg(0x20, 6, 1, op);
    private uint OpEgSustain(uint op) => Reg(0x20, 5, 1, op);
    private uint OpKsr(uint op) => Reg(0x20, 4, 1, op);
    private uint OpMultiple(uint op) => Reg(0x20, 0, 4, op);
    private uint OpKsl(uint op)
    {
        uint t = Reg(0x40, 6, 2, op);
        return Bit(t, 1) | (Bit(t, 0) << 1);
    }
    private uint OpTotalLevel(uint op) => Reg(0x40, 0, 6, op);
    private uint OpAttackRate(uint op) => Reg(0x60, 4, 4, op);
    private uint OpDecayRate(uint op) => Reg(0x60, 0, 4, op);
    private uint OpSustainLevel(uint op) => Reg(0x80, 4, 4, op);
    private uint OpReleaseRate(uint op) => Reg(0x80, 0, 4, op);
    private uint OpWaveform(uint op) => WaveformEnable != 0 ? Reg(0xE0, 0, 2, op) : 0;
    private uint NoiseState => _noiseLfsr >> 23;

    private int ClockNoiseAndLfo()
    {
        _noiseLfsr <<= 1;
        _noiseLfsr |= Bit(_noiseLfsr, 23) ^ Bit(_noiseLfsr, 9) ^ Bit(_noiseLfsr, 8) ^ Bit(_noiseLfsr, 1);
        uint am = _lfoAmCounter++;
        if (am >= 210 * 64 - 1)
            _lfoAmCounter = 0;
        int shift = 9 - 2 * (int)LfoAmDepth;
        _lfoAm = (byte)(((am < 105 * 64) ? am : (210 * 64 + 63 - am)) >> shift);
        uint pm = _lfoPmCounter++;
        ReadOnlySpan<sbyte> pmScale = [8, 4, 0, -4, -8, -4, 0, 4];
        return pmScale[(int)Bits(pm, 10, 3)] >> (int)(LfoPmDepth ^ 1);
    }

    private sealed class Cache
    {
        public ushort[] Waveform = [];
        public uint PhaseStep, TotalLevel, BlockFreq, Multiple, EgSustain;
        public readonly uint[] EgRate = new uint[6];
    }

    private void CacheOperatorData(uint ch, uint op, Cache cache)
    {
        cache.Waveform = _waveforms[OpWaveform(op) % 4];
        uint blockFreq = cache.BlockFreq = ChBlockFreq(ch);
        uint keycode = Bits(blockFreq, 10, 3) << 1;
        keycode |= Bits(blockFreq, 9 - (int)NoteSelect, 1);
        uint multiple = OpMultiple(op);
        cache.Multiple = ((multiple & 0xE) | Bit(0xC2AA, (int)multiple)) * 2;
        if (cache.Multiple == 0)
            cache.Multiple = 1;
        cache.PhaseStep = OpLfoPmEnable(op) == 0 ? PhaseStep(cache.BlockFreq, cache.Multiple, 0) : PhaseStepDynamic;
        cache.TotalLevel = OpTotalLevel(op) << 3;
        uint ksl = OpKsl(op);
        if (ksl != 0)
            cache.TotalLevel += KeyScaleAtten(Bits(blockFreq, 10, 3), Bits(blockFreq, 6, 4)) << (int)ksl;
        cache.EgSustain = OpSustainLevel(op);
        cache.EgSustain |= (cache.EgSustain + 1) & 0x10;
        cache.EgSustain <<= 5;
        uint ksrval = keycode >> (int)(2 * (OpKsr(op) ^ 1));
        cache.EgRate[EgAttack] = EffectiveRate(OpAttackRate(op) * 4, ksrval);
        cache.EgRate[EgDecay] = EffectiveRate(OpDecayRate(op) * 4, ksrval);
        cache.EgRate[EgSustain] = OpEgSustain(op) != 0 ? 0 : EffectiveRate(OpReleaseRate(op) * 4, ksrval);
        cache.EgRate[EgRelease] = EffectiveRate(OpReleaseRate(op) * 4, ksrval);
        cache.EgRate[0] = 0x3F;
    }

    private static uint PhaseStep(uint blockFreq, uint multiple, int lfoRawPm)
    {
        uint fnum = Bits(blockFreq, 0, 10) << 2;
        fnum = (uint)(fnum + ((lfoRawPm * (int)Bits(blockFreq, 7, 3)) >> 1));
        fnum &= 0xFFF;
        int block = (int)Bits(blockFreq, 10, 3);
        uint step = (fnum << block) >> 2;
        return (step * multiple) >> 1;
    }

    private static uint EffectiveRate(uint raw, uint ksr) => raw == 0 ? 0 : Math.Min(raw + ksr, 63);

    private static uint KeyScaleAtten(uint block, uint fnum4)
    {
        ReadOnlySpan<byte> table = [0, 24, 32, 37, 40, 43, 45, 47, 48, 50, 51, 52, 53, 54, 55, 56];
        int r = table[(int)fnum4] - 8 * (int)(block ^ 7);
        return (uint)Math.Max(0, r);
    }

    // ---- the engine (fm_engine_base) ----

    private void Clock()
    {
        if (_modifiedChannels != 0 || _prepareCount++ >= 4096)
        {
            _activeChannels = 0;
            for (int c = 0; c < Channels; c++)
                if (_channels[c].Prepare())
                    _activeChannels |= 1u << c;
            _modifiedChannels = _prepareCount = 0;
        }
        _envCounter += 4;
        int pm = ClockNoiseAndLfo();
        foreach (var c in _channels)
            c.Clock(_envCounter, pm);
    }

    private void Output(ref int output, int rshift, int clipmax)
    {
        uint mask = _activeChannels;
        if (RhythmEnable != 0)
        {
            uint op13 = _ops[13].Phase, op17 = _ops[17].Phase;
            uint select = (Bit(op13, 2) ^ Bit(op13, 7)) | Bit(op13, 3) | (Bit(op17, 5) ^ Bit(op17, 3));
            for (int c = 0; c < Channels; c++)
            {
                if (Bit(mask, c) == 0)
                    continue;
                if (c == 6)
                    _channels[c].OutputRhythm6(ref output, rshift);
                else if (c == 7)
                    _channels[c].OutputRhythm7(select, ref output, rshift, clipmax);
                else if (c == 8)
                    _channels[c].OutputRhythm8(select, ref output, rshift, clipmax);
                else
                    _channels[c].Output2Op(ref output, rshift, clipmax);
            }
        }
        else
        {
            for (int c = 0; c < Channels; c++)
                if (Bit(mask, c) != 0)
                    _channels[c].Output2Op(ref output, rshift, clipmax);
        }
    }

    private sealed class Channel(Opl2Chip chip, uint choffs, Operator op1, Operator op2)
    {
        private short _fb0, _fb1, _fbIn;

        public void KeyOnOff(uint states, int type)
        {
            op1.KeyOnOff(Bit(states, 0), type);
            op2.KeyOnOff(Bit(states, 1), type);
        }

        public bool Prepare()
        {
            bool a = op1.Prepare();
            bool b = op2.Prepare();
            return a || b;
        }

        public void Clock(uint env, int pm)
        {
            _fb0 = _fb1;
            _fb1 = _fbIn;
            op1.Clock(env, pm);
            op2.Clock(env, pm);
        }

        private int Feedback()
        {
            uint fb = chip.ChFeedback(choffs);
            return fb != 0 ? (_fb0 + _fb1) >> (int)(10 - fb) : 0;
        }

        public void Output2Op(ref int output, int rshift, int clipmax)
        {
            uint am = chip._lfoAm;
            int op1value = _fbIn = (short)op1.ComputeVolume((uint)(op1.Phase + Feedback()), am);
            int result;
            if (chip.ChAlgorithm(choffs) == 0)
            {
                int mod = _fb1 >> 1; // the OPL2's modulator delay: the previous sample
                result = op2.ComputeVolume((uint)(op2.Phase + mod), am) >> rshift;
            }
            else
            {
                result = _fb1 >> rshift;
                result += op2.ComputeVolume(op2.Phase, am) >> rshift;
                result = Math.Clamp(result, -clipmax - 1, clipmax);
            }
            _ = op1value;
            output += result;
        }

        public void OutputRhythm6(ref int output, int rshift)
        {
            uint am = chip._lfoAm;
            int out1 = _fbIn = (short)op1.ComputeVolume((uint)(op1.Phase + Feedback()), am);
            int mod = chip.ChAlgorithm(choffs) != 0 ? 0 : out1 >> 1;
            int result = op2.ComputeVolume((uint)(op2.Phase + mod), am) >> rshift;
            output += result * 2;
        }

        public void OutputRhythm7(uint select, ref int output, int rshift, int clipmax)
        {
            uint am = chip._lfoAm;
            uint noise = Bit(chip.NoiseState, 0);
            uint phase = (select << 9) | (0xD0u >> (int)(2 * (noise ^ select)));
            int result = op1.ComputeVolume(phase, am) >> rshift;
            uint op13 = op1.Phase;
            phase = (0x100u << (int)Bit(op13, 8)) ^ (noise << 8);
            result += op2.ComputeVolume(phase, am) >> rshift;
            result = Math.Clamp(result, -clipmax - 1, clipmax);
            output += result * 2;
        }

        public void OutputRhythm8(uint select, ref int output, int rshift, int clipmax)
        {
            uint am = chip._lfoAm;
            int result = op1.ComputeVolume(op1.Phase, am) >> rshift;
            uint phase = 0x100 | (select << 9);
            result += op2.ComputeVolume(phase, am) >> rshift;
            result = Math.Clamp(result, -clipmax - 1, clipmax);
            output += result * 2;
        }
    }

    private sealed class Operator(Opl2Chip chip, uint opoffs)
    {
        private readonly Cache _cache = new();
        private uint _phase;
        private ushort _env = (ushort)EgMax;
        private int _state = EgRelease;
        private uint _keyState, _keyonLive;
        private uint _choffs;

        // the channel whose frequency the operator reads (its offset in the fixed map)
        private uint ChannelOffset => _choffs;

        public uint Phase => _phase >> 10;

        public void KeyOnOff(uint on, int type) => _keyonLive = (_keyonLive & ~(1u << type)) | (Bit(on, 0) << type);

        public bool Prepare()
        {
            _choffs = ChannelOf(opoffs);
            chip.CacheOperatorData(ChannelOffset, opoffs, _cache);
            ClockKeyState(_keyonLive != 0 ? 1u : 0);
            return _state != EgRelease || _env < EgQuiet;
        }

        // operator offsets 0..2 / 3..5 are channels 0..2, 8..10 / 11..13 channels 3..5, 16..18 / 19..21 channels 6..8
        private static uint ChannelOf(uint off) => off / 8 * 3 + off % 8 % 3;

        public void Clock(uint env, int pm)
        {
            if (Bits(env, 0, 2) == 0)
                ClockEnvelope(env >> 2);
            uint step = _cache.PhaseStep;
            if (step == PhaseStepDynamic)
                step = PhaseStep(_cache.BlockFreq, _cache.Multiple, chip.OpLfoPmEnable(opoffs) != 0 ? pm : 0);
            _phase += step;
        }

        public int ComputeVolume(uint phase, uint am)
        {
            if (_env > EgQuiet)
                return 0;
            uint sin = _cache.Waveform[phase & (WaveformLength - 1)];
            uint envAtt = EnvelopeAttenuation(am) << 2;
            int result = (int)AttenuationToVolume((sin & 0x7FFF) + envAtt);
            return Bit(sin, 15) != 0 ? -result : result;
        }

        private void StartAttack()
        {
            if (_state == EgAttack)
                return;
            _state = EgAttack;
            _phase = 0;
            if (_cache.EgRate[EgAttack] >= EgAttackFull)
                _env = 0;
        }

        private void StartRelease()
        {
            if (_state >= EgRelease)
                return;
            _state = EgRelease;
        }

        private void ClockKeyState(uint keystate)
        {
            if ((keystate ^ _keyState) == 0)
                return;
            _keyState = keystate;
            if (keystate != 0)
                StartAttack();
            else
                StartRelease();
        }

        private void ClockEnvelope(uint counter)
        {
            if (_state == EgAttack && _env == 0)
                _state = EgDecay;
            if (_state == EgDecay && _env >= _cache.EgSustain)
                _state = EgSustain;
            uint rate = _cache.EgRate[_state];
            int shift = (int)(rate >> 2);
            counter <<= shift;
            if (Bits(counter, 0, 11) != 0)
                return;
            uint relevant = Bits(counter, shift <= 11 ? 11 : shift, 3);
            uint inc = AttenuationIncrement(rate, relevant);
            if (_state == EgAttack)
            {
                if (rate < EgAttackFull)
                    _env = (ushort)(_env + ((~(int)_env * (int)inc) >> 4));
            }
            else
            {
                _env = (ushort)(_env + inc);
                if (_env >= 0x400)
                    _env = 0x3FF;
            }
        }

        private uint EnvelopeAttenuation(uint am)
        {
            uint result = _env;
            if (chip.OpLfoAmEnable(opoffs) != 0)
                result += am;
            result += _cache.TotalLevel;
            return Math.Min(result, EgMax);
        }
    }

    // ---- tables and helpers (ymfm.h, ymfm_fm.ipp) ----

    private static uint Bit(uint v, int start) => (v >> start) & 1;
    private static uint Bits(uint v, int start, int length) => (v >> start) & ((1u << length) - 1);

    private static readonly ushort[] SinTable =
    [
        0x859,0x6c3,0x607,0x58b,0x52e,0x4e4,0x4a6,0x471,0x443,0x41a,0x3f5,0x3d3,0x3b5,0x398,0x37e,0x365,
        0x34e,0x339,0x324,0x311,0x2ff,0x2ed,0x2dc,0x2cd,0x2bd,0x2af,0x2a0,0x293,0x286,0x279,0x26d,0x261,
        0x256,0x24b,0x240,0x236,0x22c,0x222,0x218,0x20f,0x206,0x1fd,0x1f5,0x1ec,0x1e4,0x1dc,0x1d4,0x1cd,
        0x1c5,0x1be,0x1b7,0x1b0,0x1a9,0x1a2,0x19b,0x195,0x18f,0x188,0x182,0x17c,0x177,0x171,0x16b,0x166,
        0x160,0x15b,0x155,0x150,0x14b,0x146,0x141,0x13c,0x137,0x133,0x12e,0x129,0x125,0x121,0x11c,0x118,
        0x114,0x10f,0x10b,0x107,0x103,0x0ff,0x0fb,0x0f8,0x0f4,0x0f0,0x0ec,0x0e9,0x0e5,0x0e2,0x0de,0x0db,
        0x0d7,0x0d4,0x0d1,0x0cd,0x0ca,0x0c7,0x0c4,0x0c1,0x0be,0x0bb,0x0b8,0x0b5,0x0b2,0x0af,0x0ac,0x0a9,
        0x0a7,0x0a4,0x0a1,0x09f,0x09c,0x099,0x097,0x094,0x092,0x08f,0x08d,0x08a,0x088,0x086,0x083,0x081,
        0x07f,0x07d,0x07a,0x078,0x076,0x074,0x072,0x070,0x06e,0x06c,0x06a,0x068,0x066,0x064,0x062,0x060,
        0x05e,0x05c,0x05b,0x059,0x057,0x055,0x053,0x052,0x050,0x04e,0x04d,0x04b,0x04a,0x048,0x046,0x045,
        0x043,0x042,0x040,0x03f,0x03e,0x03c,0x03b,0x039,0x038,0x037,0x035,0x034,0x033,0x031,0x030,0x02f,
        0x02e,0x02d,0x02b,0x02a,0x029,0x028,0x027,0x026,0x025,0x024,0x023,0x022,0x021,0x020,0x01f,0x01e,
        0x01d,0x01c,0x01b,0x01a,0x019,0x018,0x017,0x017,0x016,0x015,0x014,0x014,0x013,0x012,0x011,0x011,
        0x010,0x00f,0x00f,0x00e,0x00d,0x00d,0x00c,0x00c,0x00b,0x00a,0x00a,0x009,0x009,0x008,0x008,0x007,
        0x007,0x007,0x006,0x006,0x005,0x005,0x005,0x004,0x004,0x004,0x003,0x003,0x003,0x002,0x002,0x002,
        0x002,0x001,0x001,0x001,0x001,0x001,0x001,0x001,0x000,0x000,0x000,0x000,0x000,0x000,0x000,0x000,
    ];

    private static uint AbsSinAttenuation(uint input)
    {
        if (Bit(input, 8) != 0)
            input = ~input;
        return SinTable[input & 0xFF];
    }

    private static readonly ushort[] PowerTable = BuildPowerTable();

    private static ushort[] BuildPowerTable()
    {
        ReadOnlySpan<ushort> m =
        [
            0x3fa,0x3f5,0x3ef,0x3ea,0x3e4,0x3df,0x3da,0x3d4,0x3cf,0x3c9,0x3c4,0x3bf,0x3b9,0x3b4,0x3ae,0x3a9,
            0x3a4,0x39f,0x399,0x394,0x38f,0x38a,0x384,0x37f,0x37a,0x375,0x370,0x36a,0x365,0x360,0x35b,0x356,
            0x351,0x34c,0x347,0x342,0x33d,0x338,0x333,0x32e,0x329,0x324,0x31f,0x31a,0x315,0x310,0x30b,0x306,
            0x302,0x2fd,0x2f8,0x2f3,0x2ee,0x2e9,0x2e5,0x2e0,0x2db,0x2d6,0x2d2,0x2cd,0x2c8,0x2c4,0x2bf,0x2ba,
            0x2b5,0x2b1,0x2ac,0x2a8,0x2a3,0x29e,0x29a,0x295,0x291,0x28c,0x288,0x283,0x27f,0x27a,0x276,0x271,
            0x26d,0x268,0x264,0x25f,0x25b,0x257,0x252,0x24e,0x249,0x245,0x241,0x23c,0x238,0x234,0x230,0x22b,
            0x227,0x223,0x21e,0x21a,0x216,0x212,0x20e,0x209,0x205,0x201,0x1fd,0x1f9,0x1f5,0x1f0,0x1ec,0x1e8,
            0x1e4,0x1e0,0x1dc,0x1d8,0x1d4,0x1d0,0x1cc,0x1c8,0x1c4,0x1c0,0x1bc,0x1b8,0x1b4,0x1b0,0x1ac,0x1a8,
            0x1a4,0x1a0,0x19c,0x199,0x195,0x191,0x18d,0x189,0x185,0x181,0x17e,0x17a,0x176,0x172,0x16f,0x16b,
            0x167,0x163,0x160,0x15c,0x158,0x154,0x151,0x14d,0x149,0x146,0x142,0x13e,0x13b,0x137,0x134,0x130,
            0x12c,0x129,0x125,0x122,0x11e,0x11b,0x117,0x114,0x110,0x10c,0x109,0x106,0x102,0x0ff,0x0fb,0x0f8,
            0x0f4,0x0f1,0x0ed,0x0ea,0x0e7,0x0e3,0x0e0,0x0dc,0x0d9,0x0d6,0x0d2,0x0cf,0x0cc,0x0c8,0x0c5,0x0c2,
            0x0be,0x0bb,0x0b8,0x0b5,0x0b1,0x0ae,0x0ab,0x0a8,0x0a4,0x0a1,0x09e,0x09b,0x098,0x094,0x091,0x08e,
            0x08b,0x088,0x085,0x082,0x07e,0x07b,0x078,0x075,0x072,0x06f,0x06c,0x069,0x066,0x063,0x060,0x05d,
            0x05a,0x057,0x054,0x051,0x04e,0x04b,0x048,0x045,0x042,0x03f,0x03c,0x039,0x036,0x033,0x030,0x02d,
            0x02a,0x028,0x025,0x022,0x01f,0x01c,0x019,0x016,0x014,0x011,0x00e,0x00b,0x008,0x006,0x003,0x000,
        ];
        var t = new ushort[256];
        for (int i = 0; i < 256; i++)
            t[i] = (ushort)((m[i] | 0x400) << 2);
        return t;
    }

    private static uint AttenuationToVolume(uint input) => input >> 8 >= 32 ? 0 : (uint)PowerTable[input & 0xFF] >> (int)(input >> 8);

    private static readonly uint[] IncrementTable =
    [
        0x00000000, 0x00000000, 0x10101010, 0x10101010,
        0x10101010, 0x10101010, 0x11101110, 0x11101110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x10101010, 0x10111010, 0x11101110, 0x11111110,
        0x11111111, 0x21112111, 0x21212121, 0x22212221,
        0x22222222, 0x42224222, 0x42424242, 0x44424442,
        0x44444444, 0x84448444, 0x84848484, 0x88848884,
        0x88888888, 0x88888888, 0x88888888, 0x88888888,
    ];

    private static uint AttenuationIncrement(uint rate, uint index) => Bits(IncrementTable[rate], (int)(4 * index), 4);

    private static int CountLeadingZeros(uint v) => System.Numerics.BitOperations.LeadingZeroCount(v);

    // the YM3014 DAC: a 3.10 floating-point round trip (roundtrip_fp)
    private static short RoundtripFp(int value)
    {
        if (value < -32768)
            return -32768;
        if (value > 32767)
            return 32767;
        int scan = value ^ (value >> 31);
        int exponent = 7 - CountLeadingZeros((uint)(scan << 17));
        exponent = Math.Max(exponent, 1) - 1;
        int mask = (1 << exponent) - 1;
        return (short)(value & ~mask);
    }
}

/// <summary>
/// An <see cref="Opl2Chip"/> as an audio source: register writes through <see cref="Out"/> (the AdLib's index port
/// 388h and data port 389h), samples at the chip's own rate resampled (linear) to the output rate.
/// </summary>
public sealed class Opl2Synth
{
    private readonly Opl2Chip _chip = new();
    private readonly double _step;
    private double _pos = 1;
    private float _prev, _next;
    private int _index;

    public Opl2Synth(int sampleRate) => _step = Opl2Chip.NativeRate / sampleRate;

    public Opl2Chip Chip => _chip;

    /// <summary>The output level of a full-scale chip sample.</summary>
    public float Gain { get; set; } = 1.0f;

    /// <summary>A write to the AdLib's ports: 388h selects the register, 389h writes it.</summary>
    public void Out(int port, byte value)
    {
        if (port == 0x388)
            _index = value;
        else if (port == 0x389)
            _chip.Write(_index, value);
    }

    /// <summary>Renders <paramref name="n"/> samples, added to <paramref name="buffer"/>.</summary>
    public void Render(Span<float> buffer, int n)
    {
        for (int i = 0; i < n; i++)
        {
            while (_pos >= 1)
            {
                _pos -= 1;
                _prev = _next;
                _next = _chip.Generate() / 32768f;
            }
            buffer[i] += (_prev + (_next - _prev) * (float)_pos) * Gain;
            _pos += _step;
        }
    }
}

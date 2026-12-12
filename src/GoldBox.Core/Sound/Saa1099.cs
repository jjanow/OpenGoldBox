// The SAA1099 core below is a C# port of MAME's Philips SAA1099 device (src/devices/sound/saa1099.cpp and .h,
// https://github.com/mamedev/mame), by Juergen Buchmueller and Manuel Abadia. Its licence (BSD-3-Clause):
//
// Copyright (c) Juergen Buchmueller, Manuel Abadia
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
/// The Philips SAA1099 (the Creative Music System's chip), ported from MAME (BSD-3, notice above): 6 square-wave
/// channels with 4-bit left / right amplitudes, two noise generators, two envelope generators. One
/// <see cref="Generate"/> is one sample at clock / 256 (the CMS's 7.15909 MHz: 27,965 Hz), left and right as MAME
/// scales them (0..1 per channel, unipolar).
/// </summary>
public sealed class Saa1099Chip
{
    private const int ClockDivider = 256;

    private static readonly byte[,] Envelope = BuildEnvelopes();

    private sealed class Channel
    {
        public int Frequency;
        public bool FreqEnable, NoiseEnable;
        public int Octave;
        public readonly int[] Amplitude = new int[2];
        public readonly int[] Env = new int[2];
        public int Counter;
        public int Level;
        public int Freq => (511 - Frequency) << (8 - Octave);
    }

    private readonly Channel[] _ch = [new(), new(), new(), new(), new(), new()];
    private readonly int[] _noiseParams = new int[2];
    private readonly bool[] _envEnable = new bool[2], _envReverseRight = new bool[2], _envBits = new bool[2],
        _envClock = new bool[2];
    private readonly int[] _envMode = new int[2], _envStep = new int[2];
    private readonly int[] _noiseCounter = new int[2], _noiseFreq = new int[2];
    private readonly uint[] _noiseLevel = [0xFFFFFFFFu, 0xFFFFFFFFu];
    private bool _allEnable;
    private int _selected;

    private static byte[,] BuildEnvelopes()
    {
        var e = new byte[8, 64];
        for (int s = 0; s < 64; s++)
        {
            int up = s & 15, down = 15 - (s & 15);
            e[0, s] = 0;
            e[1, s] = 15;
            e[2, s] = (byte)(s < 16 ? down : 0);
            e[3, s] = (byte)down;
            e[4, s] = (byte)(s < 16 ? up : s < 32 ? down : 0);
            e[5, s] = (byte)((s & 16) == 0 ? up : down);
            e[6, s] = (byte)(s < 16 ? up : 0);
            e[7, s] = (byte)up;
        }
        return e;
    }

    private static int AmplitudeOf(int v) => v * 32767 / 16;

    /// <summary>The odd port: the register select.</summary>
    public void Control(byte data)
    {
        _selected = data & 0x1F;
        if (_selected is 0x18 or 0x19)
        {
            if (_envClock[0])
                EnvelopeStep(0);
            if (_envClock[1])
                EnvelopeStep(1);
        }
    }

    /// <summary>The even port: the selected register's data.</summary>
    public void Data(byte data)
    {
        int reg = _selected;
        switch (reg)
        {
            case <= 0x05:
                _ch[reg].Amplitude[0] = AmplitudeOf(data & 0x0F);
                _ch[reg].Amplitude[1] = AmplitudeOf(data >> 4 & 0x0F);
                break;
            case >= 0x08 and <= 0x0D:
                _ch[reg & 7].Frequency = data;
                break;
            case >= 0x10 and <= 0x12:
            {
                int c = (reg - 0x10) << 1;
                _ch[c].Octave = data & 7;
                _ch[c + 1].Octave = data >> 4 & 7;
                break;
            }
            case 0x14:
                for (int c = 0; c < 6; c++)
                    _ch[c].FreqEnable = (data >> c & 1) != 0;
                break;
            case 0x15:
                for (int c = 0; c < 6; c++)
                    _ch[c].NoiseEnable = (data >> c & 1) != 0;
                break;
            case 0x16:
                _noiseParams[0] = data & 3;
                _noiseParams[1] = data >> 4 & 3;
                break;
            case 0x18 or 0x19:
            {
                int c = reg - 0x18;
                _envReverseRight[c] = (data & 1) != 0;
                _envMode[c] = data >> 1 & 7;
                _envBits[c] = (data & 0x10) != 0;
                _envClock[c] = (data & 0x20) != 0;
                _envEnable[c] = (data & 0x80) != 0;
                _envStep[c] = 0;
                break;
            }
            case 0x1C:
                _allEnable = (data & 1) != 0;
                if ((data & 2) != 0)
                    foreach (var ch in _ch)
                    {
                        ch.Level = 0;
                        ch.Counter = ch.Freq;
                    }
                break;
        }
    }

    private void EnvelopeStep(int e)
    {
        if (_envEnable[e])
        {
            int step = _envStep[e] = ((_envStep[e] + 1) & 0x3F) | (_envStep[e] & 0x20);
            int mask = _envBits[e] ? 14 : 15;
            int v = Envelope[_envMode[e], step];
            for (int k = 0; k < 3; k++)
            {
                _ch[e * 3 + k].Env[0] = v & mask;
                _ch[e * 3 + k].Env[1] = (_envReverseRight[e] ? 15 - v : v) & mask;
            }
        }
        else
            for (int k = 0; k < 3; k++)
                _ch[e * 3 + k].Env[0] = _ch[e * 3 + k].Env[1] = 16;
    }

    /// <summary>One sample at clock / 256: left and right, each 0..1.</summary>
    public (float Left, float Right) Generate()
    {
        if (!_allEnable)
            return (0, 0);
        for (int n = 0; n < 2; n++)
            _noiseFreq[n] = _noiseParams[n] < 3 ? 256 << _noiseParams[n] : _ch[n * 3].Freq;
        int left = 0, right = 0;
        for (int c = 0; c < 6; c++)
        {
            var ch = _ch[c];
            while (ch.Counter <= 0)
            {
                ch.Counter += ch.Freq;
                ch.Level ^= 1;
                if (c == 1 && !_envClock[0])
                    EnvelopeStep(0);
                if (c == 4 && !_envClock[1])
                    EnvelopeStep(1);
            }
            ch.Counter -= ClockDivider;
            int level = 0;
            int noiseOut = (int)(_noiseLevel[c / 3] & 1), toneOut = ch.Level & 1;
            if (ch.NoiseEnable)
                level = ch.FreqEnable ? (noiseOut != 0 ? toneOut << 1 : toneOut) : noiseOut;
            else if (ch.FreqEnable)
                level = toneOut;
            if (level > 0)
            {
                left += ch.Amplitude[0] * ch.Env[0] / 16 / level;
                right += ch.Amplitude[1] * ch.Env[1] / 16 / level;
            }
        }
        for (int n = 0; n < 2; n++)
        {
            while (_noiseCounter[n] <= 0)
            {
                _noiseCounter[n] += _noiseFreq[n];
                if (((_noiseLevel[n] & 0x20000) == 0) != ((_noiseLevel[n] & 0x0400) == 0))
                    _noiseLevel[n] = (_noiseLevel[n] << 1) | 1;
                else
                    _noiseLevel[n] <<= 1;
            }
            _noiseCounter[n] -= ClockDivider;
        }
        return (left / (32768f * 6), right / (32768f * 6));
    }
}

/// <summary>
/// The Creative Music System (Game Blaster) as SotSB's driver addresses it at 220h: chip 1 data / register at
/// 220h / 221h, chip 0 at 222h / 223h, both clocked at 7.15909 MHz (the ISA bus's 14.31818 MHz / 2, as DOSBox-X's
/// <c>gameblaster.cpp</c> clocks them). Stereo (s171): the card's left output is both chips' left amplitudes (the
/// low nibbles), its right output the high nibbles, as the driver sets them per channel (the title song places
/// every channel on one side: 888 left-only and 609 right-only amplitude writes, none on both). The DC blocked on
/// each side (the card's output capacitors), resampled linearly to the output rate. The mono render is the two
/// sides' mean (tools and the comparisons against mono captures).
/// </summary>
public sealed class CmsSynth
{
    public const double Clock = 7159090;
    private readonly Saa1099Chip[] _chips = [new(), new()];
    private readonly double _step;
    private readonly DcBlocker _dcLeft, _dcRight;
    private double _pos = 1;
    private float _prevL, _nextL, _prevR, _nextR;

    public CmsSynth(int sampleRate)
    {
        _step = Clock / 256 / sampleRate;
        _dcLeft = new DcBlocker(Clock / 256);
        _dcRight = new DcBlocker(Clock / 256);
    }

    /// <summary>The output level of a full-scale sample on one side (both chips' 6 channels of that side at
    /// amplitude 15); the mono render's full scale is the same with both sides at 15.</summary>
    public float Gain { get; set; } = 1.0f;

    /// <summary>The stereo render's level of a full-scale sample on one side (default: <see cref="Gain"/>).</summary>
    public float? StereoGain { get; set; }

    public void Out(int port, byte value)
    {
        switch (port)
        {
            case 0x220: _chips[1].Data(value); break;
            case 0x221: _chips[1].Control(value); break;
            case 0x222: _chips[0].Data(value); break;
            case 0x223: _chips[0].Control(value); break;
        }
    }

    private void Step()
    {
        _prevL = _nextL;
        _prevR = _nextR;
        var (l0, r0) = _chips[0].Generate();
        var (l1, r1) = _chips[1].Generate();
        _nextL = _dcLeft.Next(l0 + l1);
        _nextR = _dcRight.Next(r0 + r1);
    }

    /// <summary>Renders <paramref name="n"/> samples, the mean of the two sides, added to <paramref name="buffer"/>.</summary>
    public void Render(Span<float> buffer, int n)
    {
        for (int i = 0; i < n; i++)
        {
            while (_pos >= 1)
            {
                _pos -= 1;
                Step();
            }
            float t = (float)_pos;
            buffer[i] += (_prevL + (_nextL - _prevL) * t + _prevR + (_nextR - _prevR) * t) / 2 * Gain;
            _pos += _step;
        }
    }

    /// <summary>Renders <paramref name="n"/> stereo samples, added to <paramref name="left"/> and
    /// <paramref name="right"/>.</summary>
    public void Render(Span<float> left, Span<float> right, int n)
    {
        float gain = StereoGain ?? Gain;
        for (int i = 0; i < n; i++)
        {
            while (_pos >= 1)
            {
                _pos -= 1;
                Step();
            }
            float t = (float)_pos;
            left[i] += (_prevL + (_nextL - _prevL) * t) * gain;
            right[i] += (_prevR + (_nextR - _prevR) * t) * gain;
            _pos += _step;
        }
    }
}

/// <summary>A one-pole high-pass near 10 Hz: the DC a unipolar chip output leaves, blocked as a sound card's output
/// capacitor blocks it.</summary>
public sealed class DcBlocker(double rate)
{
    private readonly float _r = (float)Math.Exp(-2 * Math.PI * 10 / rate);
    private float _x, _y;

    public float Next(float x)
    {
        _y = x - _x + _r * _y;
        _x = x;
        return _y;
    }
}

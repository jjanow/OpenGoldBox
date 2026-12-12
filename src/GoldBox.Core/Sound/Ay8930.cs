// The AY-3-8930 tone and level parts below are a C# port of MAME's AY-3-8910 family device in its AY8930 expanded mode
// (src/devices/sound/ay8910.cpp and .h, https://github.com/mamedev/mame), by Couriersud. Its licence (BSD-3-Clause):
//
// Copyright (c) Couriersud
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
/// The Microchip AY-3-8930 (the Covox Sound Master's chip) as SotSB's driver uses it, ported from MAME (BSD-3, notice
/// above): the register file with its two expanded-mode banks (register 0Dh's 101xb, entering or leaving the mode
/// clears the registers), three tone generators with 16-bit periods and the 32-step duty cycles, the mixer (a disabled
/// tone or noise counts as high, as on every AY), and the 5-bit expanded-mode level through MAME's YM2149 resistor
/// table (normalised as MAME's legacy output). The duty registers are never written by the driver: the mode switch's
/// clear leaves code 0 (3.125 %), MAME's reading, kept by rule (b) (the chip's own state; docs/re/sound.md section
/// 9.6). Left out (the driver never enables them: its 8 records are all `00 1F 0E 00`, no noise, no envelope bit, and
/// every register-7 write keeps the noise off): the noise generator (its
/// output taken as high), the envelope generators (a level with bit 5 set plays its 5-bit level), the compatibility
/// mode's 4-bit levels (the driver enters the expanded mode in its init before any note). One <see cref="Generate"/> is
/// one sample at clock / 8.
/// </summary>
public sealed class Ay8930Chip
{
    private static readonly uint[] DutyCycle =
        [0x80000000, 0xC0000000, 0xF0000000, 0xFF000000, 0xFFFF0000, 0xFFFFFF00, 0xFFFFFFF0, 0xFFFFFFFC, 0xFFFFFFFE];

    // ym2149_param_env: r_up 630, r_down 801, 32 resistances; build_single_table with a 1000 ohm load, normalised
    private static readonly int[] Resistors =
    [
        103350, 73770, 52657, 37586, 32125, 27458, 24269, 21451, 18447, 15864, 14009, 12371, 10506, 8922, 7787, 6796,
        5689, 4763, 4095, 3521, 2909, 2403, 2043, 1737, 1397, 1123, 925, 762, 578, 438, 332, 251,
    ];

    private static readonly float[] Levels = BuildLevels();

    private static float[] BuildLevels()
    {
        var t = new double[32];
        for (int j = 0; j < 32; j++)
        {
            double rt = 1.0 / 801 + 1.0 / 1000 + 1.0 / Resistors[j] + 1.0 / 630;
            double rw = 1.0 / Resistors[j] + 1.0 / 630;
            t[j] = rw / rt;
        }
        double min = t.Min(), max = t.Max();
        return [.. t.Select(v => (float)(((v - min) / (max - min) - 0.25) * 0.5))];
    }

    private readonly byte[] _regs = new byte[0x20];
    private readonly int[] _period = new int[3], _count = new int[3], _dutyStep = new int[3], _output = new int[3];
    private int _mode;     // register 0Dh's high nibble
    private int _latch;

    private bool Expanded => (_mode & 0xE) == 0xA;

    /// <summary>The index port.</summary>
    public void Address(byte value) => _latch = value & 0x0F;

    /// <summary>The data port: the latched register (bank B's in the expanded mode, register 0Dh in both).</summary>
    public void Write(byte value) => WriteReg(Expanded && (_mode & 1) != 0 && _latch != 0x0D ? _latch + 0x10 : _latch, value);

    /// <summary>A read of the data port: the latched register as written.</summary>
    public byte Read() => _regs[Expanded && (_mode & 1) != 0 && _latch != 0x0D ? _latch + 0x10 : _latch];

    private void WriteReg(int r, byte v)
    {
        _regs[r] = v;
        switch (r)
        {
            case <= 5:
            {
                int c = r >> 1;
                int coarse = _regs[c * 2 + 1] & (Expanded ? 0xFF : 0x0F);
                _period[c] = _regs[c * 2] | coarse << 8;
                break;
            }
            case 0x0D:
            {
                int old = _mode;
                _mode = v >> 4 & 0x0F;
                if (old != _mode && (((old & 0xE) == 0xA) ^ ((_mode & 0xE) == 0xA)))
                    for (int i = 0; i < 0x0D; i++)
                    {
                        WriteReg(i, 0);
                        WriteReg(i + 0x10, 0);
                    }
                break;
            }
        }
    }

    private int Duty(int c)
    {
        if (!Expanded)
            return 4;
        int d = _regs[0x16 + c] & 0x0F;
        return (d & 8) != 0 ? 8 : d;
    }

    /// <summary>One sample at clock / 8: the three channels' levels summed (each −0.125..0.375, MAME's scale).</summary>
    public float Generate()
    {
        float sum = 0;
        for (int c = 0; c < 3; c++)
        {
            int period = Math.Max(1, _period[c]);
            _count[c] += Expanded ? 16 : 1;
            while (_count[c] >= period)
            {
                _dutyStep[c] = (_dutyStep[c] - 1) & 0x1F;
                _output[c] = Expanded ? (int)(DutyCycle[Duty(c)] >> _dutyStep[c] & 1) : _dutyStep[c] & 1;
                _count[c] -= period;
            }
            int enable = _regs[7];
            bool on = ((_output[c] | (enable >> c & 1)) & (1 | (enable >> (3 + c) & 1))) != 0; // noise taken as high
            int volume = _regs[8 + c] & 0x1F;
            sum += Levels[on ? volume : 0];
        }
        return sum;
    }
}

/// <summary>
/// The Covox Sound Master as SotSB's driver addresses it: its AY-3-8930's index at 220h, data at 221h (read back by
/// the driver after each write). Clocked at 3.579545 MHz, settled s173 from the program's own tables: the only clock
/// at which the driver's period table (DS:0083) plays the pitches of its speaker, CMS and AdLib tables
/// (docs/re/sound.md section 9.6 "Card synthesis"; 1.789773 MHz, the card notes' reading, would put the Covox alone
/// an octave below). The DC blocked, resampled linearly.
/// </summary>
public sealed class CovoxSynth
{
    public const double Clock = 3579545;
    private readonly Ay8930Chip _chip = new();
    private readonly double _step;
    private readonly DcBlocker _dc;
    private double _pos = 1;
    private float _prev, _next;

    public CovoxSynth(int sampleRate)
    {
        _step = Clock / 8 / sampleRate;
        _dc = new DcBlocker(Clock / 8);
    }

    public float Gain { get; set; } = 1.0f;

    public void Out(int port, byte value)
    {
        if (port == 0x220)
            _chip.Address(value);
        else if (port == 0x221)
            _chip.Write(value);
    }

    public byte In(int port) => port == 0x221 ? _chip.Read() : (byte)0xFF;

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

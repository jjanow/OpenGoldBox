namespace GoldBox.Core.Sound;

// SotSB's title-music driver (SOUND.DAX block 1, docs/re/sound.md section 9.5): its CMS, Innovation and Covox outputs
// (read s170). Addresses are CS offsets of the driver; DS:x is its data segment (CS + 2B0h). Each routine is ported
// whole, port write for port write (E: SotsbMusicTests against tools/scripts/sotsb_music_oracle.py's fixture).
public sealed partial class SotsbMusicDriver
{
    // ---- CMS: two SAA1099 at 220h (chip 1: data 220h, register 221h; chip 0: data 222h, register 223h) ----

    private const int CmsPort = 0x220;                       // DS:03E0, the base the detection found
    private readonly byte[] _cmsInstruments = new byte[8 * 18]; // DS:042A: 8 instruments of 3 channel records
    private readonly byte[] _cmsChannels = new byte[16 * 6];    // DS:03E2: each channel's record (6 bytes)
    private readonly byte[] _cmsOctaves = new byte[8];          // DS:01E0: two channels' octave nibbles a byte
    private readonly int[] _cmsGroup = [0, 1, 2, 3, 4, 5];      // DS:01E6: each voice's channel group (3 channels)
    private int _cmsGroupsUsed;                                 // DS:01DA
    private int _cmsTone;                                       // DS:01DC: a bit per channel with its tone on
    private int _cmsNoise;                                      // DS:01DE: a bit per channel with its noise on

    private SotsbCmsTables CmsTables =>
        _image.Cms ?? throw new InvalidOperationException("the title music's CMS tables were not read");

    // 1ACF: register then data, chip 1 (channels 0..5) at base+1 / base, chip 0 at base+3 / base+2
    private void Saa(int chip, int register, int value)
    {
        Out(chip != 0 ? CmsPort + 1 : CmsPort + 3, (byte)register);
        Out(chip != 0 ? CmsPort : CmsPort + 2, (byte)value);
    }

    // 1CF7: 1B75 (chip 1 then chip 0: registers 00h..1Fh = 0, 1Ch = 2 (reset), 1Ch = 1 (sound on)), the noise
    // generators' clocks 16h = 33h on both, the tone and noise bits cleared
    private void CmsInit()
    {
        for (int k = 0; k < 2; k++)
        {
            int chip = k == 0 ? 1 : 0;
            for (int r = 0; r < 0x20; r++)
                Saa(chip, r, 0);
            Saa(chip, 0x1C, 2);
            Saa(chip, 0x1C, 1);
        }
        Saa(1, 0x16, 0x33);
        Saa(0, 0x16, 0x33);
        _cmsNoise = 0;
        _cmsTone = 0;
    }

    // 1B02 (also the shutdown 1D2A): tone and noise enables off on both chips
    private void CmsOff()
    {
        _cmsTone = 0;
        _cmsNoise = 0;
        Saa(1, 0x14, 0);
        Saa(0, 0x14, 0);
        Saa(1, 0x15, 0);
        Saa(0, 0x15, 0);
    }

    // 1BF1: instrument slot i = 18 bytes of GLBR part 8 + i
    private void CmsLoad(int i) => ReadPart(8 + i, _cmsInstruments, i * 18, 18);

    // 1FCF: voice n takes instrument i: its group freed (1A2D), the lowest free group of 0..3 taken (19DE: 4 when all
    // are, the error routine CS:0230 being empty), its three channels given the instrument's three records (1C31 / 1A52)
    private void CmsSetInstrument(int n, int i)
    {
        _cmsGroupsUsed &= ~(1 << ((sbyte)_cmsGroup[n] & 0x1F));
        int g = 0;
        while ((_cmsGroupsUsed & 1 << g) != 0 && g <= 3)
            g++;
        _cmsGroupsUsed |= 1 << g;
        if (g > 3)
            UnreachedBranches++; // group 4's records (DS:03E2 + 72..) run into the instruments at DS:042A, which this
                                 // port keeps apart; three voices take groups 0..2 only: rule (b), unreachable
        for (int k = 0; k < 3; k++)
        {
            int c = g * 3 + k;
            if (c < 16)
                Array.Copy(_cmsInstruments, (i & 7) * 18 + k * 6, _cmsChannels, c * 6, 6);
        }
        _cmsGroup[n] = (byte)g;
    }

    // 1F86: voices 0..3, each on its group's three channels
    private void CmsNote(int n, int note, int volume)
    {
        if (n > 3)
            return;
        int c = (sbyte)_cmsGroup[n] * 3;
        CmsChannel(c, note, volume);
        CmsChannel(c + 1, note, volume);
        CmsChannel(c + 2, note, volume);
    }

    // What the oracle's stack holds at 1D2E's [bp-4] (the amplitude) when a record's side byte is not −1, 0 or 1:
    // the driver writes that word unset (1E7F jumps past the three stores at 1E81 / 1E8C / 1E99). Read s171: no code in
    // the handler's pass writes the slot first; the oracle's 1 is the argument push at CS:1C93 left by the first
    // interrupt (every oracle interrupt starts at the same SP). On a real machine INT 1Ch runs on the interrupted
    // program's stack, so the slot holds whatever the game left there: a stack leftover, not copied (decisions:
    // machine artifacts). Only the part reader's bug gives such records (the AdLib's part 0 bytes); with the parts
    // read as the engine reads them (the default, and the oracle's --fixed-parts) the branch is never taken (traced
    // over the whole song). Kept at the oracle's 1 for the as-program comparisons.
    private const int CmsStaleAmplitude = 1;

    // 1D2E: channel c (0..11; chip 1 for 0..5) plays note (volume < 0: off). Record: +0 noise, +1 level (signed; < 0:
    // no tone), +2 side (−1: amplitude in the high nibble, 0: both, 1: the low nibble), +3 detune, +4 semitones added,
    // +5 the level lost per octave above 3.
    private void CmsChannel(int c, int note, int volume)
    {
        var t = CmsTables;
        int chip = c <= 5 ? 1 : 0;
        int ch = c % 6;
        int rec = c * 6;
        if (volume >= 0)
        {
            int n2 = (sbyte)_cmsChannels[rec + 4] + note + 3;
            int f = t.Freqs[n2 % 12 is var pc && pc < 0 ? pc + 12 : n2 % 12];
            Saa(chip, 8 + ch, ((sbyte)_cmsChannels[rec + 3] * t.Steps[c % 12] + f) & 0xFF);
            int octave = n2 / 12 - 2;
            if (octave > 7)
                octave = 7;
            else if (octave < 1)
                octave = 1;
            int k = c >> 1;
            if ((c & 1) != 0)
                _cmsOctaves[k] = (byte)(_cmsOctaves[k] & 0x0F | octave << 4);
            else
                _cmsOctaves[k] = (byte)(_cmsOctaves[k] & 0xF0 | octave);
            Saa(chip, 0x10 + ch / 2, _cmsOctaves[k]);
            // 1998: the volume less the record's +5 per octave above 3, kept in 0..7Fh
            int v = (short)(volume - (short)((sbyte)_cmsChannels[rec + 5] * (octave - 3)));
            v = Math.Clamp(v, 0, 0x7F);
            int amp = (short)((sbyte)_cmsChannels[rec + 1] * v) >> 7;
            int value = (sbyte)_cmsChannels[rec + 2] switch
            {
                -1 => amp << 4,
                0 => (amp << 4) + amp,
                1 => amp,
                _ => CmsStaleAmplitude,
            };
            Saa(chip, ch, value & 0xFF);
            if ((sbyte)_cmsChannels[rec + 1] >= 0)
            {
                _cmsTone |= 1 << c;
                Saa(chip, 0x14, chip != 0 ? _cmsTone & 0xFF : _cmsTone >> 6);
            }
            if (_cmsChannels[rec] == 0)
                return;
            _cmsNoise |= 1 << c;
        }
        else
        {
            _cmsTone &= ~(1 << c);
            _cmsNoise &= ~(1 << c);
            Saa(chip, 0x14, chip != 0 ? _cmsTone & 0xFF : _cmsTone >> 6);
        }
        Saa(chip, 0x15, chip != 0 ? _cmsNoise & 0xFF : _cmsNoise >> 6);
    }

    // ---- Innovation SSI-2001: a SID at 280h (voice v's registers at 7v) ----

    private const int SidPort = 0x280;          // DS:039E
    private readonly byte[] _sidChannel = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]; // DS:0180: each voice's SID voice
    private readonly byte[] _sidInstrument = new byte[12];                       // DS:018C
    private readonly byte[] _sidControl = new byte[4];  // DS:0198: each SID voice's control (waveform), DS:019B the
                                                        // filter's voice bits (register 17h)
    // DS:03A0: 8 instrument records of 7 bytes (+0 attack, +1 decay, +2 sustain, +3 release, +4 waveform, +5 the level
    // lost per octave above 4, +6 filtered), then DS:03D8 the voices taken (a word). The loader copies 8 bytes a
    // record, so record 7's eighth byte lands in DS:03D8's low byte.
    private readonly byte[] _sidData = new byte[0x3A];

    private int SidUsed
    {
        get => _sidData[0x38] | _sidData[0x39] << 8;
        set { _sidData[0x38] = (byte)value; _sidData[0x39] = (byte)(value >> 8); }
    }

    private SotsbSidTables SidTables =>
        _image.Sid ?? throw new InvalidOperationException("the title music's SID table was not read");

    // 15F6: register at the base (a value outside 0..FFh calls the empty error routine, then goes out as its low byte)
    private void Sid(int register, int value) => Out(SidPort + register, (byte)value);

    // 164F: every voice's frequency 0, pulse width 800h, control 10h (triangle, gate off), envelope 0; filter cutoff
    // 7 / BFh, no voice filtered, low-pass at volume 15
    private void SidInit()
    {
        for (int v = 0; v < 3; v++)
        {
            int r = v * 7;
            Sid(r, 0);
            Sid(r + 1, 0);
            Sid(r + 2, 0);
            Sid(r + 3, 8);
            _sidControl[v] = 0x10;
            Sid(r + 4, 0x10);
            Sid(r + 5, 0);
            Sid(r + 6, 0);
        }
        Sid(0x15, 7);
        Sid(0x16, 0xBF);
        Sid(0x17, 0);
        Sid(0x18, 0x1F);
    }

    // 1625 (also the shutdown 16FB): every voice's control without its gate
    private void SidOff()
    {
        for (int v = 0; v < 3; v++)
            Sid(v * 7 + 4, _sidControl[v]);
    }

    // 16FF: 8 bytes of GLBR part 16 + i at record i (7 bytes apart)
    private void SidLoad(int i) => ReadPart(16 + i, _sidData, i * 7, 8);

    // 1912: voice n takes instrument i: its SID voice freed (15E3), the lowest free of 0..2 taken (1594: 3 when all
    // are), programmed (173F), and the filter's voice bit set or cleared by the record's +6 (register 17h)
    private void SidSetInstrument(int n, int i)
    {
        SidUsed &= ~(1 << ((sbyte)_sidChannel[n] & 0x1F));
        int ch = 0;
        while ((SidUsed & 1 << ch) != 0 && ch <= 2)
            ch++;
        SidUsed |= 1 << ch;
        SidProgram(ch, i);
        _sidChannel[n] = (byte)ch;
        _sidInstrument[n] = (byte)i;
        if (_sidData[i * 7 + 6] != 0)
            _sidControl[3] |= (byte)(1 << ch);
        else
            _sidControl[3] &= (byte)~(1 << ch);
        Sid(0x17, _sidControl[3]);
    }

    // 173F: the control's waveform (+4 << 4, gate off), attack / decay and sustain / release from the record
    private void SidProgram(int ch, int i)
    {
        int r = ch * 7, at = i * 7;
        if (ch < 4)
            _sidControl[ch] = (byte)(_sidData[at + 4] << 4);
        if (ch >= 4)
            UnreachedBranches++; // a fourth voice would read DS:019C.. (the frequency table): the lowest free of 0..2
                                 // is always found, rule (b)
        Sid(r + 4, ch < 4 ? _sidControl[ch] : 0);
        Sid(r + 5, ((sbyte)_sidData[at] << 4) + (sbyte)_sidData[at + 1]);
        Sid(r + 6, ((sbyte)_sidData[at + 2] << 4) + (sbyte)_sidData[at + 3]);
    }

    // 17EA: voice n's note (volume < 0: the gate off only). Note + 3; the frequency word of its semitone shifted left
    // by the octave − 1 (1..8); the sustain level scaled by the volume (less +5 per octave above 4); gate on.
    private void SidNote(int n, int note, int volume)
    {
        note += 3;
        int ch = (sbyte)_sidChannel[n];
        int inst = (sbyte)_sidInstrument[n];
        int r = ch * 7;
        if (ch is < 0 or >= 4)
            UnreachedBranches++; // past DS:019B (the frequency table): a voice with no SID voice, rule (b) unreachable
        Sid(r + 4, ch is >= 0 and < 4 ? _sidControl[ch] : 0);
        if (ch < 0 || ch > 2 || volume < 0)
            return;
        int octave = Math.Clamp(note / 12 - 1, 1, 8);
        int f = (SidTables.Freqs[note % 12] << octave) & 0xFFFF;
        Sid(r, f & 0xFF);
        Sid(r + 1, ((short)f >> 8) & 0xFF);
        int at = (inst & 7) * 7;
        // 1561: the volume less +5 per octave above 4, kept in 0..7Fh
        int v = (short)(volume - (short)((sbyte)_sidData[at + 5] * (octave - 4)));
        v = Math.Clamp(v, 0, 0x7F);
        int sustain = ((short)((sbyte)_sidData[at + 2] * v) >> 7) + 1;
        Sid(r + 6, (sustain << 4) + (sbyte)_sidData[at + 3]);
        Sid(r + 4, _sidControl[ch] | 1);
    }

    // ---- Covox Sound Master: an AY-3-8930 at 220h (index), 221h (data) ----

    private const int AyPort = 0x220;             // DS:030E
    private readonly byte[] _ayChannel = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]; // DS:0068: each voice's channel
    private readonly byte[] _ayInstrument = new byte[12];                       // DS:0074
    private readonly byte[] _ayShape = new byte[3];   // DS:0080: each channel's envelope shape
    private readonly byte[] _ayRecords = new byte[8 * 4]; // DS:0310: +0 noise, +1 level (bit 5: envelope), +2 shape
    private byte _ayMixer;                            // DS:0330: tone bits 0..2, noise bits 3..5 (on = 1)
    private int _ayUsed;                              // DS:0331

    private SotsbCovoxTables CovoxTables =>
        _image.Covox ?? throw new InvalidOperationException("the title music's Covox table was not read");

    // 0C4D / 2A19: index, then up to 10 times data and index again until the data port reads the value back
    private void Ay(int register, int value)
    {
        Out(AyPort, (byte)register);
        for (int k = 0; k < 10; k++)
        {
            Out(AyPort + 1, (byte)value);
            Out(AyPort, (byte)register);
            if (_ports.In(AyPort + 1) == (byte)value)
                return;
        }
    }

    // 0C9D: mixer all off (7 = FFh, the I/O ports as outputs), 0Dh = AEh (expanded mode, bank A, envelope A shape
    // 0Eh), the I/O ports 0Eh = 44h and 0Fh = F0h (the chip's parallel ports, outside its tone, noise, envelope and
    // mixer paths: written to the chip model, which keeps them and plays nothing from them, rule (b))
    private void AyInit()
    {
        Ay(7, 0xFF);
        Ay(0x0D, 0xAE);
        Ay(0x0E, 0x44);
        Ay(0x0F, 0xF0);
        _ayMixer = 0;
    }

    // 0C86 (also the shutdown 0CD7): every tone and noise off
    private void AyOff()
    {
        _ayMixer = 0;
        Ay(7, ~_ayMixer & 0xFF);
    }

    // 0CDB: the eight records are the constant 00 1F 0E 00 (tone on, level 31, no envelope): no part is read
    private void AyLoad(int i)
    {
        _ayRecords[i * 4] = 0;
        _ayRecords[i * 4 + 1] = 0x1F;
        _ayRecords[i * 4 + 2] = 0x0E;
        _ayRecords[i * 4 + 3] = 0;
    }

    // 0EB9: voice n takes instrument i: its channel freed (0C2F), the lowest free of 0..2 taken (0BE0: 3 when all are),
    // its level and envelope shape set (0D18: channels 1, 2 through bank B's shape registers 4, 5)
    private void AySetInstrument(int n, int i)
    {
        _ayUsed &= ~(1 << ((sbyte)_ayChannel[n] & 0x1F));
        int ch = 0;
        while ((_ayUsed & 1 << ch) != 0 && ch <= 2)
            ch++;
        _ayUsed |= 1 << ch;
        int at = (i & 7) * 4;
        Ay(ch + 8, (sbyte)_ayRecords[at + 1]);
        if (ch < 3)
            _ayShape[ch] = _ayRecords[at + 2];
        else // a fourth channel would write into DS:0083 (the period table); three voices never get there, rule (b)
            UnreachedBranches++;
        if (ch != 0)
        {
            Ay(0x0D, (sbyte)_ayShape[0] | 0xB0);
            Ay(ch + 3, ch < 3 ? (sbyte)_ayShape[ch] : 0);
        }
        Ay(0x0D, (sbyte)_ayShape[0] | 0xA0);
        _ayChannel[n] = (byte)ch;
        _ayInstrument[n] = (byte)i;
    }

    // 0D80: voices 0..2: the channel's tone and noise off, its period (the octave-2 table shifted right by the octave
    // − 2); then (volume ≥ 0) tone / noise on from the record and the level (+1 & 1Fh) × volume >> 7, + 1
    private void AyNote(int n, int note, int volume)
    {
        if (n > 2)
            return;
        int ch = (sbyte)_ayChannel[n];
        // a negative octave (note < 24) shifts by a count of FEh..: a key-off's note (volume < 0) does, and an 8086
        // (254 shifts) and a 386 (the count masked to 30) both leave the period's sign fill, 0 for every table entry
        // (all below 8000h), written to a channel whose tone and noise were just turned off: read, no sound either way
        if (note / 12 < 2 && volume >= 0)
            UnreachedBranches++; // a sounding note below octave 2: none in the song, rule (b)
        int shift = (note / 12 - 2) & 0x1F;
        int period = (short)CovoxTables.Periods[note % 12] >> shift;
        _ayMixer &= (byte)~(1 << ch << 3);
        _ayMixer &= (byte)~(1 << ch);
        Ay(7, ~_ayMixer & 0xFF);
        Ay(ch * 2, period & 0xFF);
        Ay(ch * 2 + 1, (period >> 8) & 0xFF);
        if (volume < 0)
            return;
        int at = ((sbyte)_ayInstrument[n] & 7) * 4;
        if (_ayRecords[at] != 0)
            _ayMixer |= (byte)(1 << ch << 3);
        if (_ayRecords[at + 1] != 0)
            _ayMixer |= (byte)(1 << ch);
        int level = ((short)(((sbyte)_ayRecords[at + 1] & 0x1F) * volume) >> 7) + 1;
        Ay(ch + 8, _ayRecords[at + 1] & 0x20 | level & 0xFF);
        Ay(7, ~_ayMixer & 0xFF);
    }
}

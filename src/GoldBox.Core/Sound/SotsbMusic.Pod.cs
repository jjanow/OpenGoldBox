namespace GoldBox.Core.Sound;

/// <summary>
/// What Pools of Darkness's build of the music driver (MUSIC.DAX block 0 = <c>SOUND.COM</c>, docs/re/sound.md section
/// 11.2) does differently from SotSB's (section 9.5), with the constants its code holds. PoD: the tempo comes from the
/// song: a voice's divisor is the song header's tempo word / (<paramref name="TempoTicks"/> /
/// <paramref name="TempoStep"/>) (CS:0649, CS:033F: 1110h / 34h = 84), where SotSB's tempo routine returns a constant.
/// </summary>
/// <param name="TempoTicks">CS:033F's constant (1110h).</param>
/// <param name="TempoStep">CS:0649's divisor of it (34h).</param>
public sealed record PodMusicCode(int TempoTicks, int TempoStep)
{
    /// <summary>The divisor of a song whose header tempo word is <paramref name="tempo"/> (PoD CS:0649).</summary>
    public int Divisor(int tempo) => (tempo & 0xFFFF) / (TempoTicks / TempoStep);

    public void Validate()
    {
        if (TempoStep <= 0 || TempoTicks / TempoStep <= 0)
            throw new FormatException("bad PoD music tempo constants");
    }
}

public sealed partial class SotsbMusicDriver
{
    private bool IsPod => _image.Pod is not null;
    private byte _podSaved61; // PoD DS:04D9 (machine, s193): port 61h as the init read it (the Tandy's init and shutdown)

    // PoD CS:03F4 + CS:02F0 + CS:225C + CS:0726 (function 0): the output's init (CS:2131: every voice off, then the
    // output's own), the voices cleared, PIT channel 0 at the divisor, the output's instruments, the song library.
    private void PodInit()
    {
        AllOff();
        _gate = true;
        if (Device == SotsbMusicDevice.Tandy)
        {
            _podSaved61 = _port61;
            Out(0x61, (byte)(_port61 | 0x60));
        }
        else if (Device == SotsbMusicDevice.AdLib)
            AdLibInit();
        else if (Device == SotsbMusicDevice.Cms)
            CmsInit();
        else if (Device == SotsbMusicDevice.Innovation)
            SidInit();
        else if (Device == SotsbMusicDevice.Covox)
            AyInit();
        for (int i = 0; i < 5; i++)
            _voices[i].Time = 0;
        _repeat = -1;
        _enabled = true;
        _sequencer = false;
        // PoD CS:02F0: out 43h,36h; out 40h,lo; out 40h,hi (through DX); INT 1Ch hooked
        Out(0x43, 0x36);
        Out(0x40, (byte)_image.TimerDivisor);
        Out(0x40, (byte)(_image.TimerDivisor >> 8));
        Installed = true;
        Counter = 0;
        for (int i = 0; i < 8; i++)
        {
            if (Device == SotsbMusicDevice.AdLib)
                LoadInstrument(i);
            else if (Device == SotsbMusicDevice.Cms)
                CmsLoad(i);
            else if (Device == SotsbMusicDevice.Innovation)
                SidLoad(i);
            else if (Device == SotsbMusicDevice.Covox)
                AyLoad(i);
        }
        _songs = _image.SongLibrary + 10 + (_image.SongCount + 1) * 2;
        _sequencer = true;
    }

    // PoD CS:031D + CS:0599 (function 3): PIT channel 0 back to 65536 (no mode write), INT 1Ch restored, every voice
    // stopped (CS:05A4), then the output's shutdown (CS:2182: the speaker's all-off again; the Tandy's and port 61h as
    // the init found it).
    private void PodStop()
    {
        Out(0x40, 0);
        Out(0x40, 0);
        Installed = false;
        Stop0();
        switch (Device)
        {
            case SotsbMusicDevice.AdLib: AdLibOff(); break;
            case SotsbMusicDevice.Cms: CmsOff(); break;
            case SotsbMusicDevice.Innovation: SidOff(); break;
            case SotsbMusicDevice.Covox: AyOff(); break;
            case SotsbMusicDevice.Tandy:
                AllOff();
                Out(0x61, _podSaved61);
                break;
            default: AllOff(); break;
        }
    }
}

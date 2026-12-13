using System.Globalization;
using GoldBox.Core.Sound;
using GoldBox.Data.Por;

namespace GoldBox.Tools;

/// <summary>
/// amiga-sound: renders Pool of Radiance Amiga's music and effects (docs/re/sound.md section 5) as the Client plays them, to a
/// 16-bit stereo WAV, for comparing with emulator captures. Reads the players' data from disk A's <c>program</c>.
/// <code>
///   amiga-sound PROGRAM OUT.wav [--song N] [--effect CUE@SECONDS …] [--seconds S] [--rate HZ] [--no-filter] [--mute MASK]
/// </code>
/// --song N starts song N at 0 s; --effect plays a sound cue (a <see cref="SoundCue"/> name) at the given time, as a
/// fight's sound call does (it ends the music); --no-filter leaves out the A500 output stage; --mute
/// leaves out channels (a hex bit mask).
/// </summary>
public static class SoundCommands
{
    public static int AmigaRender(string[] a)
    {
        if (a.Length < 2)
        {
            Console.Error.WriteLine("usage: amiga-sound PROGRAM OUT.wav [--song N] [--effect CUE@SECONDS …] [--seconds S] [--rate HZ] [--no-filter] [--mute MASK]");
            return 2;
        }
        var image = PorAmigaSound.Read(File.ReadAllBytes(a[0]))
            ?? throw new FormatException("not Pool of Radiance Amiga v1.0's program");
        int song = 0, rate = 48000;
        bool filter = true;
        int mute = 0;
        double seconds = 10;
        var effects = new List<(double At, SoundCue Cue)>();
        for (int i = 2; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--song": song = int.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--seconds": seconds = double.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--rate": rate = int.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--no-filter": filter = false; break;
                case "--mute": mute = Convert.ToInt32(a[++i], 16); break;
                case "--effect":
                    var p = a[++i].Split('@');
                    effects.Add((double.Parse(p[1], CultureInfo.InvariantCulture), Enum.Parse<SoundCue>(p[0], true)));
                    break;
                default: throw new ArgumentException("unknown option " + a[i]);
            }
        }
        var music = new AmigaMusic(image, rate) { Filter = filter, Mute = mute };
        if (song != 0)
            music.Play(song);
        int total = (int)(seconds * rate), block = rate / 100;
        var left = new float[block];
        var right = new float[block];
        using var outFile = File.Create(a[1]);
        using var w = new BinaryWriter(outFile);
        w.Write("RIFF"u8);
        w.Write(36 + total * 4);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)2);
        w.Write(rate);
        w.Write(rate * 4);
        w.Write((short)4);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(total * 4);
        effects.Sort();
        int next = 0;
        for (int done = 0; done < total; done += block)
        {
            while (next < effects.Count && effects[next].At * rate <= done)
                music.PlayEffect(effects[next++].Cue);
            int n = Math.Min(block, total - done);
            Array.Clear(left);
            Array.Clear(right);
            music.Render(left.AsSpan(0, n), right.AsSpan(0, n));
            for (int k = 0; k < n; k++)
            {
                w.Write((short)Math.Round(Math.Clamp(left[k], -1f, 1f) * 32767));
                w.Write((short)Math.Round(Math.Clamp(right[k], -1f, 1f) * 32767));
            }
        }
        return 0;
    }

    /// <summary>
    /// cotab-amiga-sound: renders Curse of the Azure Bonds Amiga's sound (docs/re/sound.md section 8) to a 16-bit stereo WAV
    /// from the unpacked disk 1: each <c>--word W@SECONDS</c> is a dispatcher word (2–12 a sample, 13 / 16 / 17 a song, 14
    /// the fanfare, 255 stop). Prints when each song's last voice ends.
    /// <code>
    ///   cotab-amiga-sound AMIGADIR OUT.wav [--word W@SECONDS …] [--seconds S] [--rate HZ] [--no-filter]
    /// </code>
    /// With <paramref name="sotsb"/> (<c>sotsb-amiga-sound</c>): Secret of the Silver Blades Amiga's (section 10: 3–13 a sample,
    /// 14–20 a track, 2 the wait for the track's end, 255 stop); prints when a track stops reading.
    /// </summary>
    public static int CotabAmigaRender(string[] a, bool sotsb = false)
    {
        string name = sotsb ? "sotsb-amiga-sound" : "cotab-amiga-sound";
        if (a.Length < 2)
        {
            Console.Error.WriteLine($"usage: {name} AMIGADIR OUT.wav [--word W@SECONDS …] [--seconds S] [--rate HZ] [--no-filter]");
            return 2;
        }
        int rate = 48000;
        bool filter = true;
        double seconds = 10;
        var words = new List<(double At, int Word)>();
        for (int i = 2; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--seconds": seconds = double.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--rate": rate = int.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--no-filter": filter = false; break;
                case "--word":
                    var p = a[++i].Split('@');
                    words.Add((double.Parse(p[1], CultureInfo.InvariantCulture), int.Parse(p[0], CultureInfo.InvariantCulture)));
                    break;
                default: throw new ArgumentException("unknown option " + a[i]);
            }
        }
        Action<int> command;
        Func<bool> playingNow;
        Action<float[], float[], int> render;
        if (sotsb)
        {
            // PoD's disks (pod.mx) through the same players (docs/re/sound.md section 12).
            var (samples, music) = GoldBox.Data.Dax.PodAmigaArt.IsPod(a[0])
                ? GoldBox.Data.Module.Pod.PodAmigaSoundImport.Read(a[0])
                : GoldBox.Data.Module.Sotsb.SotsbAmigaSoundImport.Read(a[0]);
            var s = new SotsbAmigaSound(samples, music, rate) { Filter = filter };
            (command, playingNow, render) = (s.Command, () => s.TrackPlaying, (l, r, n) => s.Render(l.AsSpan(0, n), r.AsSpan(0, n)));
        }
        else
        {
            var c = new CotabAmigaSound(GoldBox.Data.Module.Cotab.CotabAmigaSoundImport.Read(a[0]), rate) { Filter = filter };
            (command, playingNow, render) = (c.Command, () => c.SongPlaying, (l, r, n) => c.Render(l.AsSpan(0, n), r.AsSpan(0, n)));
        }
        int total = (int)(seconds * rate), block = rate / 100;
        var left = new float[block];
        var right = new float[block];
        using var outFile = File.Create(a[1]);
        using var w = new BinaryWriter(outFile);
        w.Write("RIFF"u8);
        w.Write(36 + total * 4);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)2);
        w.Write(rate);
        w.Write(rate * 4);
        w.Write((short)4);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(total * 4);
        words.Sort();
        int next = 0;
        bool playing = false;
        for (int done = 0; done < total; done += block)
        {
            while (next < words.Count && words[next].At * rate <= done)
                command(words[next++].Word);
            bool now = playingNow();
            if (playing && !now)
                Console.WriteLine($"song ended at {done / (double)rate:F2} s");
            playing = now;
            int n = Math.Min(block, total - done);
            Array.Clear(left);
            Array.Clear(right);
            render(left, right, n);
            for (int k = 0; k < n; k++)
            {
                w.Write((short)Math.Round(Math.Clamp(left[k], -1f, 1f) * 32767));
                w.Write((short)Math.Round(Math.Clamp(right[k], -1f, 1f) * 32767));
            }
        }
        return 0;
    }

    /// <summary>
    /// sotsb-music: renders Secret of the Silver Blades' title music (docs/re/sound.md section 9.5, <c>SOUND.DAX</c>) to a
    /// 16-bit mono WAV on the speaker, the Tandy, the AdLib, the CMS, the Innovation (SID) or the Covox (AY-3-8930), from
    /// the start (function 0, then 1) until the song ends or <c>--seconds</c>. Prints when it ends. <c>--as-program</c>:
    /// the instruments as the program leaves them (every one read at GLBR part 0's offset, as DOSBox-X plays it;
    /// docs/re/original-bugs.md), for comparisons. <c>--stereo</c>: a stereo WAV, as the Client plays it (the CMS's two
    /// sides as the driver places each channel; the other devices the same on both sides). <c>--pod N</c>: Pools of
    /// Darkness's song N (MUSIC.DAX block N, 1..8, on PoD's build of the driver; docs/re/sound.md section 11.2).
    /// <code>
    ///   sotsb-music GAMEDIR OUT.wav [--tandy|--adlib|--cms|--innov|--covox] [--as-program] [--stereo] [--seconds S] [--rate HZ] [--pod N]
    /// </code>
    /// </summary>
    public static int SotsbMusicRender(string[] a)
    {
        if (a.Length < 2)
        {
            Console.Error.WriteLine("usage: sotsb-music GAMEDIR OUT.wav [--tandy|--adlib|--cms|--innov|--covox] [--as-program] [--stereo] [--seconds S] [--rate HZ] [--pod N]");
            return 2;
        }
        int rate = 44100;
        double seconds = 120;
        var device = SotsbMusicDevice.Speaker;
        bool asProgram = false, stereo = false;
        int podSong = 0;
        for (int i = 2; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--tandy": device = SotsbMusicDevice.Tandy; break;
                case "--adlib": device = SotsbMusicDevice.AdLib; break;
                case "--cms": device = SotsbMusicDevice.Cms; break;
                case "--innov": device = SotsbMusicDevice.Innovation; break;
                case "--covox": device = SotsbMusicDevice.Covox; break;
                case "--as-program": asProgram = true; break;
                case "--stereo": stereo = true; break;
                case "--seconds": seconds = double.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--rate": rate = int.Parse(a[++i], CultureInfo.InvariantCulture); break;
                case "--pod": podSong = int.Parse(a[++i], CultureInfo.InvariantCulture); break;
                default: throw new ArgumentException("unknown option " + a[i]);
            }
        }
        var image = podSong > 0
            ? GoldBox.Data.Module.Pod.PodMusic.FromGame(a[0], podSong) ?? throw new InvalidDataException("MUSIC.DAX: not read")
            : SotsbTitle(a[0]);
        var player = new SotsbMusicPlayer(image, device, rate, partsAsProgram: asProgram);
        player.Start();
        var buf = new float[rate / 100];
        var right = new float[rate / 100];
        int channels = stereo ? 2 : 1;
        var samples = new List<short>();
        while (samples.Count < seconds * rate * channels && player.Playing)
        {
            if (stereo)
                player.Render(buf, right);
            else
                player.Render(buf);
            for (int k = 0; k < buf.Length; k++)
            {
                samples.Add((short)Math.Round(Math.Clamp(buf[k], -1f, 1f) * 32767));
                if (stereo)
                    samples.Add((short)Math.Round(Math.Clamp(right[k], -1f, 1f) * 32767));
            }
        }
        Console.WriteLine($"{(player.Playing ? "still playing" : "ended")} at {samples.Count / (double)channels / rate:F2} s");
        player.Stop();
        using var outFile = File.Create(a[1]);
        using var w = new BinaryWriter(outFile);
        w.Write("RIFF"u8);
        w.Write(36 + samples.Count * 2);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)channels);
        w.Write(rate);
        w.Write(rate * 2 * channels);
        w.Write((short)(2 * channels));
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(samples.Count * 2);
        foreach (var v in samples)
            w.Write(v);
        return 0;
    }

    private static SotsbMusicImage SotsbTitle(string gameDir)
    {
        var dax = GoldBox.Data.Dax.DaxFile.Open(Directory.EnumerateFiles(gameDir)
            .First(f => Path.GetFileName(f).Equals("SOUND.DAX", StringComparison.OrdinalIgnoreCase)));
        return GoldBox.Data.Module.Sotsb.SotsbSound.MusicFrom(dax.Block(1)!, dax.Block(2)!)
            ?? throw new InvalidDataException("SOUND.DAX: the music driver or song was not read");
    }
}

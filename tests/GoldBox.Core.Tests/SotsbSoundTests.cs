using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's sound effects (docs/re/sound.md section 9) against its own program: <c>tools/scripts/por_sound_oracle.py</c> run on
/// SotSB's files (private fixtures <c>sotsb/program-v1.30/sound_driver.json</c> and <c>sound_commands.json</c>). The
/// driver read by <see cref="SotsbSound"/> must write what SotSB's driver writes on every tick, and
/// <see cref="PcSoundPlayer"/> under <see cref="PcSoundCommandUnit.Cotab13"/> what SotSB's sound unit writes.
/// </summary>
public class SotsbSoundTests
{
    private static readonly Lazy<(PorSound Sound, int CueTable)> Read = new(() =>
    {
        var exe = SotsbData.Open().Find("START.EXE")!;
        var r = SotsbSound.FromProgram(File.ReadAllBytes(exe)) ?? throw new InvalidOperationException("SotSB's driver not found");
        return (r.Sound, r.CueTable);
    });

    private static string? FixtureDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30");
            if (File.Exists(Path.Combine(p, "sound_driver.json")))
                return p;
        }
        return null;
    }

    private static JsonElement Fixture(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureDir() ?? throw new InvalidOperationException(
            "tests/fixtures-private/sotsb/program-v1.30 not found"), name))).RootElement;

    [SotsbFact]
    public void The_driver_and_cue_table_are_found_by_their_code_and_shape()
    {
        var (sound, cueTable) = Read.Value;
        var d = sound.Driver;
        Assert.Equal(0x118, d.Origin); // segment 0x07E4; Curse 0x11A, PoR 0x1D7
        Assert.Equal(0x344E - 0x118, d.Bytes.Length); // the timer install CS:344E ends the data
        Assert.Equal((0x4A0, 0x508), (d.SpeakerSongs, d.TandySongs));
        Assert.Equal(13, d.TuneCount); // PoR and Curse: 21
        Assert.Equal(5041, d.TimerDivisor);
        Assert.Equal(13, d.BiosChainTicks);
        Assert.Equal(0x30, d.VoiceSize);
        Assert.Equal(0x19C4, cueTable);
        Assert.Equal([255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14], sound.CueWords);
        Assert.Equal(PcSoundCommandUnit.Cotab13, sound.Unit);
        var drv = Fixture("sound_driver.json").GetProperty("driver");
        Assert.Equal(d.TimerDivisor, drv.GetProperty("divisor").GetInt32());
        Assert.Equal("sotsb", drv.GetProperty("game").GetString());
    }

    /// <summary>Every tune (0..12) on both devices, 600 ticks, and three tune-over-tune cases.</summary>
    [SotsbFact]
    public void Every_tune_writes_what_sotsbs_program_writes()
    {
        var root = Fixture("sound_driver.json");
        var image = Read.Value.Sound.Driver;
        int block = root.GetProperty("block").GetInt32(), ticks = root.GetProperty("ticks").GetInt32(), n = 0;
        foreach (var t in root.GetProperty("tunes").EnumerateObject())
        {
            var parts = t.Name.Split('/');
            var dev = parts[0] == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy;
            SoundDriverProgramTests.Check(t.Name, SoundDriverProgramTests.Run(image, dev, int.Parse(parts[1]), ticks), t.Value, block);
            n++;
        }
        foreach (var c in root.GetProperty("cases").EnumerateObject())
        {
            var parts = c.Name.Split('/', '+');
            var dev = parts[0] == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy;
            SoundDriverProgramTests.Check(c.Name, SoundDriverProgramTests.Run(image, dev, int.Parse(parts[1]), ticks,
                (int.Parse(parts[2]), int.Parse(parts[3]))), c.Value, block);
            n++;
        }
        Assert.Equal(2 * 13 + 3, n);
    }

    private static string Scratch(string name)
    {
        return TestTemp.Create(name + "-");
    }

    private static string Hash(List<string> w) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(string.Join(' ', w))))[..16];

    /// <summary>
    /// SotSB's start-up, sound commands (every word 0..13, 255 and words the set test refuses), the overlay-load
    /// bracket, installs and resident ticks in each sound mode (DS:741A: 4 speaker, 2 AdLib (effects on the speaker),
    /// 3 Tandy, 5 off: no player, nothing written). The unit is Curse's: <see cref="PcSoundCommandUnit.Cotab13"/>.
    /// </summary>
    [SotsbFact]
    public void Sotsbs_sound_unit_writes_what_the_program_writes()
    {
        var root = Fixture("sound_commands.json");
        Assert.Equal("sotsb", root.GetProperty("game").GetString());
        var image = Read.Value.Sound.Driver;
        int cases = 0, ops = 0, ticks = 0, adlib = 0;
        foreach (var c in root.GetProperty("commands").EnumerateArray())
        {
            int mode = c.GetProperty("mode").GetInt32();
            string device = c.GetProperty("device").GetString()!;
            Assert.Equal(device switch { "speaker" => mode == 2 ? 2 : 4, "tandy" => 3, _ => 5 }, mode);
            adlib += mode == 2 ? 1 : 0;
            bool off = device == "off";
            var rec = new Recorder();
            PcSoundPlayer? player = off ? null
                : new PcSoundPlayer(image, [], device == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy,
                    unit: PcSoundCommandUnit.Cotab13) { Tap = rec };
            bool wanted = false; // DS:741C: the timer is wanted (set by the install, cleared by command 255)
            int k = 0;
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                string op = o.GetProperty("op").GetString()!;
                int arg = o.GetProperty("arg").GetInt32();
                string where = $"case {cases} op {k++} {op} {arg}";
                rec.Writes.Clear();
                long t0 = player?.Ticks ?? 0;
                switch (op)
                {
                    case "startup":
                        player?.StartUp();
                        wanted = true;
                        break;
                    case "cmd":
                        player?.Command(arg);
                        if (arg == 255 && !off)
                            wanted = false;
                        break;
                    case "suspend":
                        player?.Suspend();
                        wanted = true;
                        break;
                    case "reload":
                        if (wanted)
                        {
                            player?.Command(255);
                            if (!off)
                                wanted = false;
                        }
                        if (!wanted)
                        {
                            player?.Suspend();
                            wanted = true;
                        }
                        break;
                    case "ticks":
                        player?.Advance(arg);
                        break;
                    default:
                        throw new InvalidDataException(op);
                }
                Assert.True(o.GetProperty("writes").GetInt32() == rec.Writes.Count,
                    $"{where}: {rec.Writes.Count} port writes, the program {o.GetProperty("writes").GetInt32()}");
                Assert.True(o.GetProperty("ports").GetString() == Hash(rec.Writes), $"{where}: port writes differ");
                Assert.True(o.GetProperty("ticks").GetInt32() == (player?.Ticks ?? 0) - t0, $"{where}: ticks differ");
                Assert.True((o.GetProperty("flag").GetInt32() != 0) == wanted, $"{where}: timer-wanted flag");
                if (player is not null)
                {
                    Assert.True((o.GetProperty("installed").GetInt32() == 1) == player.Installed, $"{where}: timer");
                    Assert.True(o.GetProperty("tune").GetInt32() == player.Driver.CurrentTune, $"{where}: tune");
                    Assert.True((o.GetProperty("gate").GetInt32() != 0) == player.Driver.OutputOn, $"{where}: gate");
                }
                ops++;
                ticks += o.GetProperty("ticks").GetInt32();
            }
            cases++;
        }
        Assert.True(cases >= 300 && ops > 2000 && ticks > 100000, $"{cases} cases, {ops} operations, {ticks} ticks");
        Assert.True(adlib > 10, $"{adlib} AdLib-mode cases");
    }

    private sealed class Recorder : ISoundPorts
    {
        public readonly List<string> Writes = [];
        public void Out(int port, byte value) => Writes.Add($"{port:X2}:{value:X2}");
    }

    /// <summary>The importer's step writes the driver with its cue words and Curse's unit, and a module reads it back.</summary>
    [SotsbFact]
    public void The_importer_step_writes_the_driver_with_its_cue_words()
    {
        var dir = Path.Combine(Scratch("sotsb-sound"), "module");
        Assert.Null(SotsbSound.Write(SotsbData.Dir!, dir));
        var doc = ModuleJson.Read<PcSoundDocument>(Path.Combine(dir, "audio", "dos", "pcsound.json"));
        var (sound, cueTable) = Read.Value;
        Assert.Equal(PcSoundDocument.DriverPor13, doc.Driver);
        Assert.Equal(PcSoundDocument.CommandsCotab13, doc.Commands);
        Assert.Equal(PcSoundCommandUnit.Cotab13, doc.CommandUnit());
        Assert.Equal(cueTable, doc.CueTable);
        Assert.Equal(sound.CueWords, doc.CueWords);
        Assert.Equal(sound.Driver.Bytes, doc.ToImage().Bytes);
        Assert.Equal(13, doc.ToImage().TuneCount);
    }

    /// <summary>Command 14 (tune 13) reads past the 13-tune song table, as the program would; it has no caller
    /// (sound.md section 9.3), and the player must not fail on it.</summary>
    [SotsbFact]
    public void Command_14_past_the_song_table_does_not_fail()
    {
        foreach (var dev in new[] { PcSoundDevice.Speaker, PcSoundDevice.Tandy })
        {
            var player = Read.Value.Sound.Player(dev);
            player.StartUp();
            player.Command(14);
            Assert.Equal(13, player.Driver.CurrentTune);
            player.Advance(600);
            player.Cue(SoundCue.Stop);
            Assert.False(player.Installed);
        }
    }

    /// <summary>
    /// The constant samples seen in the s170 Client capture of the attract demo (s171): the step cue's first tick holds
    /// the speaker high for one half period of divisor 0 (32,768 PIT clocks, 27.46 ms) at full deflection, as DOSBox-X
    /// plays it (<c>SoundRenderTests</c>); afterwards the output is exactly 0. Not a DC fault of the synthesis.
    /// </summary>
    [SotsbFact]
    public void A_step_is_one_held_pulse_then_exact_silence()
    {
        var player = Read.Value.Sound.Player(PcSoundDevice.Speaker);
        player.StartUp();
        var buf = new float[44100];
        player.Cue(SoundCue.Step);
        player.Render(buf);
        int longest = 0, run = 0, last = -1;
        for (int i = 0; i < buf.Length; i++)
        {
            run = i > 0 && buf[i] == buf[i - 1] && buf[i] != 0 ? run + 1 : buf[i] != 0 ? 1 : 0;
            longest = Math.Max(longest, run);
            if (buf[i] != 0)
                last = i;
        }
        Assert.InRange(longest * 1000.0 / 44100, 27.0, 28.0);
        Assert.Equal(0.3f, buf.Max(), 3);
        Assert.InRange(last * 1000.0 / 44100, 27.0, 200.0); // the tune ends; then nothing but zeros
        Assert.All(buf.AsSpan(last + 1).ToArray(), x => Assert.Equal(0f, x));
    }

    [SotsbFact]
    public void A_folder_without_the_program_writes_nothing()
    {
        var dir = Scratch("sotsb-sound-empty");
        Assert.NotNull(SotsbSound.Write(dir, Path.Combine(dir, "module")));
        Assert.False(File.Exists(Path.Combine(dir, "module", "audio", "dos", "pcsound.json")));
    }
}

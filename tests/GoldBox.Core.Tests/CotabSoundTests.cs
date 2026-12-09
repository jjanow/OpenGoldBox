using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's sound (docs/re/sound.md §6) against its own program: <c>tools/scripts/por_sound_oracle.py</c> run on
/// Curse's files (private fixtures <c>cotab/program-v1.3/sound_driver.json</c> and <c>sound_commands.json</c>). The
/// driver read by <see cref="CotabSound"/> must write what Curse's driver writes on every tick, and
/// <see cref="PcSoundPlayer"/> under <see cref="PcSoundCommandUnit.Cotab13"/> what Curse's sound unit writes.
/// </summary>
public class CotabSoundTests
{
    private static readonly Lazy<(PorSound Sound, int CueTable)> Read = new(() =>
    {
        var exe = new CotabGameDirectory(CotabData.Dir!).Find("START.EXE")!;
        var r = CotabSound.FromProgram(File.ReadAllBytes(exe)) ?? throw new InvalidOperationException("Curse's driver not found");
        return (r.Sound, r.CueTable);
    });

    private static JsonElement Fixture(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(CotabData.Fixtures!, "program-v1.3", name))).RootElement;

    [CotabFact]
    public void The_driver_and_cue_table_are_found_by_their_code_and_shape()
    {
        var (sound, cueTable) = Read.Value;
        var d = sound.Driver;
        Assert.Equal(0x11A, d.Origin); // PoR: 0x1D7; everything below is PoR's layout moved down 0xBD
        Assert.Equal(0x12BF - 0x11A, d.Bytes.Length);
        Assert.Equal((0x4A2, 0x54A), (d.SpeakerSongs, d.TandySongs));
        Assert.Equal(21, d.TuneCount);
        Assert.Equal(5041, d.TimerDivisor);
        Assert.Equal(13, d.BiosChainTicks);
        Assert.Equal(0x30, d.VoiceSize);
        Assert.Equal(0x25AC, cueTable);
        Assert.Equal([255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14], sound.CueWords);
        Assert.Equal(PcSoundCommandUnit.Cotab13, sound.Unit);
        Assert.Equal(d.TimerDivisor, Fixture("sound_driver.json").GetProperty("driver").GetProperty("divisor").GetInt32());
    }

    /// <summary>Every tune on both devices, 600 ticks (Tandy tune 18 reads the driver's own code, as in PoR).</summary>
    [CotabFact]
    public void Every_tune_writes_what_curses_program_writes()
    {
        var root = Fixture("sound_driver.json");
        var image = Read.Value.Sound.Driver;
        int block = root.GetProperty("block").GetInt32(), ticks = root.GetProperty("ticks").GetInt32(), n = 0;
        foreach (var t in root.GetProperty("tunes").EnumerateObject())
        {
            var parts = t.Name.Split('/');
            var dev = parts[0] == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy;
            int tune = int.Parse(parts[1]);
            if (dev == PcSoundDevice.Tandy && tune == 18)
                continue;
            SoundDriverProgramTests.Check(t.Name, SoundDriverProgramTests.Run(image, dev, tune, ticks), t.Value, block);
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
        Assert.Equal(44, n);
    }

    private static string Hash(List<string> w) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(string.Join(' ', w))))[..16];

    /// <summary>
    /// Curse's start-up, sound commands (every word 0..21, 255 and some the set test refuses), the overlay-load bracket
    /// (command 255, then the install), installs and resident ticks in each sound mode (Curse's DS:5C04: 0 speaker,
    /// 1 Tandy, 2 off: no player, nothing written).
    /// </summary>
    [CotabFact]
    public void Curses_sound_unit_writes_what_the_program_writes()
    {
        var root = Fixture("sound_commands.json");
        Assert.Equal("cotab", root.GetProperty("game").GetString());
        var image = Read.Value.Sound.Driver;
        int cases = 0, ops = 0, ticks = 0;
        foreach (var c in root.GetProperty("commands").EnumerateArray())
        {
            int mode = c.GetProperty("mode").GetInt32();
            var rec = new Recorder();
            PcSoundPlayer? player = mode == 2 ? null
                : new PcSoundPlayer(image, [], mode == 0 ? PcSoundDevice.Speaker : PcSoundDevice.Tandy,
                    unit: PcSoundCommandUnit.Cotab13) { Tap = rec };
            bool wanted = false; // DS:5C06: the timer is wanted (set by the install, cleared by command 255)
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
                        if (arg == 255 && mode != 2)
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
                            if (mode != 2)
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
    }

    private sealed class Recorder : ISoundPorts
    {
        public readonly List<string> Writes = [];
        public void Out(int port, byte value) => Writes.Add($"{port:X2}:{value:X2}");
    }

    [CotabFact]
    public void A_command_starts_its_tune_at_once_and_it_plays_to_its_end()
    {
        var player = Read.Value.Sound.Player(PcSoundDevice.Speaker);
        player.StartUp();
        Assert.True(player.Installed);
        player.Cue(SoundCue.Miss); // tune 8: 10 speaker ticks, no auto-stop cut
        Assert.Equal(8, player.Driver.CurrentTune);
        player.BeginResident(); // no auto-stop routine in Curse: nothing happens
        player.EndResident();
        Assert.True(player.Installed);
        player.Advance(600);
        Assert.True(player.Installed); // the timer stays
        Assert.False(player.Busy);
        player.Command(15); // the exit countdown: not followed
        player.Command(300); // refused by the set test
        Assert.Equal([9, 15], player.Commands);
        player.Cue(SoundCue.Stop);
        Assert.False(player.Installed);
    }

    [CotabFact]
    public void The_importer_writes_the_driver_with_its_cue_words()
    {
        var dir = TestImportCache.Import("cotab-module", CotabData.Dir!, importer: (g, o) => CotabImporter.Import(g, o)).Dir;
        var doc = ModuleJson.Read<PcSoundDocument>(Path.Combine(dir, "audio", "dos", "pcsound.json"));
        var (sound, cueTable) = Read.Value;
        Assert.Equal(PcSoundDocument.DriverPor13, doc.Driver);
        Assert.Equal(PcSoundDocument.CommandsCotab13, doc.Commands);
        Assert.Equal(PcSoundCommandUnit.Cotab13, doc.CommandUnit());
        Assert.Equal(cueTable, doc.CueTable);
        Assert.Equal(sound.CueWords, doc.CueWords);
        Assert.Equal(sound.Driver.Bytes, doc.ToImage().Bytes);
        var module = GameModule.OpenContent(dir); // not playable yet (no rules/program.json)
        Assert.Equal(PcSoundCommandUnit.Cotab13, module.Sound()!.Unit);
        Assert.Equal(sound.CueWords, module.Sound()!.CueWords);
    }
}

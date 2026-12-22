using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's sound effects (docs/re/sound.md section 13.5) against its own program: <c>tools/scripts/por_sound_oracle.py</c> run on
/// CoK's files (private fixtures <c>cok/program-v1.2/sound_driver.json</c> and <c>sound_commands.json</c>). The driver read by
/// <see cref="SotsbSound"/> must write what CoK's driver writes on every tick, and <see cref="PcSoundPlayer"/> under
/// <see cref="PcSoundCommandUnit.Cotab13"/> what CoK's sound unit <c>root:7EA0</c> writes.
/// </summary>
public sealed class CokEffectSoundTests
{
    private static readonly Lazy<(PorSound Sound, int CueTable)> Read = new(() =>
    {
        var exe = new CokGameDirectory(CokData.Dir!).Find("START.EXE")!;
        var r = SotsbSound.FromProgram(File.ReadAllBytes(exe)) ?? throw new InvalidOperationException("CoK's driver not found");
        return (r.Sound, r.CueTable);
    });

    private static string? FixtureDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2");
            if (File.Exists(Path.Combine(p, "sound_driver.json")))
                return p;
        }
        return null;
    }

    private static JsonElement Fixture(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(FixtureDir() ?? throw new InvalidOperationException(
            "tests/fixtures-private/cok/program-v1.2 not found"), name))).RootElement;

    [CokFact]
    public void The_driver_and_cue_words_are_found_and_are_the_command_numbers()
    {
        var (sound, cueTable) = Read.Value;
        Assert.Equal(0x1E46, cueTable);
        Assert.Equal([255, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14], sound.CueWords);
        Assert.Equal(5041, sound.Driver.TimerDivisor);
        Assert.Equal(13, sound.Driver.BiosChainTicks);
        Assert.Equal(Fixture("sound_driver.json").GetProperty("driver").GetProperty("divisor").GetInt32(), sound.Driver.TimerDivisor);
    }

    /// <summary>Every tune (0..12) on both devices, 600 ticks, and three tune-over-tune cases.</summary>
    [CokFact]
    public void Every_tune_writes_what_coks_program_writes()
    {
        var root = Fixture("sound_driver.json");
        var image = Read.Value.Sound.Driver;
        int block = root.GetProperty("block").GetInt32(), ticks = root.GetProperty("ticks").GetInt32(), n = 0;
        foreach (var t in root.GetProperty("tunes").EnumerateObject())
        {
            var parts = t.Name.Split('/');
            var dev = parts[0] == "speaker" ? PcSoundDevice.Speaker : PcSoundDevice.Tandy;
            if (t.Name == "tandy/18") // reads the driver's own code, as PoR's (SoundDriverProgramTests); root:7EA0 takes 2..12 only
                continue;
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
        Assert.Equal(2 * 21 - 1 + 3, n);
    }

    private static string Scratch(string name)
    {
        return TestTemp.Create(name + "-");
    }

    private static string Hash(List<string> w) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(string.Join(' ', w))))[..16];

    /// <summary>
    /// CoK's start-up, sound commands (every word 0..13, 255 and words the set test refuses), the overlay-load
    /// bracket, installs and resident ticks in each sound mode (DS:577A: 4 speaker, 2 AdLib (effects on the speaker),
    /// 3 Tandy, 5 off: no player, nothing written). The unit is Curse's: <see cref="PcSoundCommandUnit.Cotab13"/>.
    /// </summary>
    [CokFact]
    public void Coks_sound_unit_writes_what_the_program_writes()
    {
        var root = Fixture("sound_commands.json");
        Assert.Equal("cok", root.GetProperty("game").GetString());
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
            bool wanted = false; // DS:577C: the timer is wanted (set by the install, cleared by command 255)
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
                        if (arg is not (13 or 14)) // root:7EA0 plays nothing for them; CokClientSound drops them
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

    /// <summary>
    /// Every sound call of the program (docs/re/sound.md section 13.5): <c>push word [cue]; call 07E8:0020</c> in GAME.OVR
    /// and in the expanded START.EXE, by cue word. A call missing here would be a sound the engine does not know of.
    /// </summary>
    [CokFact]
    public void The_programs_sound_calls_are_the_mapped_ones()
    {
        static Dictionary<int, List<int>> Calls(ReadOnlySpan<byte> b)
        {
            var map = new Dictionary<int, List<int>>();
            for (int i = 0; i + 9 <= b.Length; i++)
                if (b[i] == 0xFF && b[i + 1] == 0x36 && b[i + 4] == 0x9A && b[i + 5] == 0x20 && b[i + 6] == 0 && b[i + 7] == 0xE8 && b[i + 8] == 7)
                {
                    int cue = (b[i + 2] | b[i + 3] << 8) - 0x1E46 >> 1;
                    if (!map.TryGetValue(cue, out var at))
                        map[cue] = at = [];
                    at.Add(i + 4);
                }
            return map;
        }
        var dir = new CokGameDirectory(CokData.Dir!);
        var ovr = Calls(File.ReadAllBytes(dir.Find("GAME.OVR")!));
        int[] At(SoundCue cue) => ovr.TryGetValue((int)cue, out var l) ? [.. l] : [];
        Assert.Equal([0x3CCD, 0x3CE8, 0x4825, 0x156B4, 0x19ADF, 0x19F1D, 0x19F6B], At(SoundCue.Step));
        Assert.Equal([0x3CDD, 0x2F25F], At(SoundCue.Fireball));
        Assert.Equal([0x1633A, 0x165DD], At(SoundCue.Impact));
        Assert.Equal([0x16690, 0x17A55, 0x17B11], At(SoundCue.Miss));
        Assert.Equal([0x1795F, 0x17A27], At(SoundCue.MissileIn));
        Assert.Equal([0x17A7F, 0x17AD0], At(SoundCue.MissileOut));
        Assert.Equal([0x2F26E], At(SoundCue.LightningBolt));
        Assert.Equal([0x2F279, 0x2F931], At(SoundCue.Cast));
        Assert.Equal([0x388B1], At(SoundCue.Effect));
        Assert.Equal([0x388BC], At(SoundCue.Damage));
        Assert.Equal([0x40129, 0x401C8], At(SoundCue.Body));
        Assert.Equal(13, At(SoundCue.Stop).Length); // COMBAT's unit loads, 0x22DF..0x2537
        static int FarCalls(ReadOnlySpan<byte> b)
        {
            int n = 0;
            for (int at; (at = b.IndexOf((ReadOnlySpan<byte>)[0x9A, 0x20, 0, 0xE8, 7])) >= 0; b = b[(at + 5)..])
                n++;
            return n;
        }
        Assert.Equal(ovr.Values.Sum(v => v.Count), FarCalls(File.ReadAllBytes(dir.Find("GAME.OVR")!))); // no call pushes its number another way
        Assert.Equal(12, ovr.Count); // no other cue: no title tune, no code wheel, no bump
        var start = Calls(PorProgram.LoadImage(File.ReadAllBytes(dir.Find("START.EXE")!)).Image);
        Assert.Equal(start.Values.Sum(v => v.Count), FarCalls(PorProgram.LoadImage(File.ReadAllBytes(dir.Find("START.EXE")!)).Image));
        Assert.All(start.Keys, k => Assert.InRange(k, 0, 2)); // stop, silence, gate on
    }

    /// <summary>A missile's second cue by the item type (<c>tpov_0088:2beb</c>'s compare chain, OVR 0x17992..0x17B11).</summary>
    [Theory]
    [InlineData(new byte[] { 5, 7, 0x0C, 0x1E }, SoundCue.MissileIn)]
    [InlineData(new byte[] { 2, 3, 6, 0, 0x2F }, SoundCue.Miss)]
    [InlineData(new byte[] { 0x36, 0x37, 0x1C, 0x1D, 0x43 }, SoundCue.MissileOut)]
    public void A_missiles_cue_goes_by_its_item_type(byte[] types, SoundCue cue) =>
        Assert.All(types, t => Assert.Equal(cue, GoldBox.Core.Game.Fight.CokMissileCue(t)));

    /// <summary>The importer writes both sound documents and a module gives them back; without the files it is silent.</summary>
    [CokFact]
    public void A_module_gives_back_the_effects_and_the_song_or_nothing()
    {
        var dir = TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)).Dir;
        var module = GameModule.Open(dir);
        Assert.Equal(Read.Value.Sound.Driver.Bytes, module.Sound()!.Driver.Bytes);
        Assert.Equal(Read.Value.Sound.CueWords, module.Sound()!.CueWords);
        Assert.Equal(PcSoundCommandUnit.Cotab13, module.Sound()!.Unit);
        var music = module.CokMusic()!;
        Assert.Equal(CokMusicTests.Image.Value.Song, music.Song);
        Assert.All(Enum.GetValues<CokMusicDevice>(), d => Assert.True(music.Has(d)));

        // An older or hand-made module: no pcsound.json, no cokSound.json; then a damaged document, then a missing song.
        var old = TestTemp.Create("cok-silent-");
        File.Copy(Path.Combine(dir, "module.json"), Path.Combine(old, "module.json"));
        var silent = GameModule.Open(old);
        Assert.Null(silent.Sound());
        Assert.Null(silent.CokMusic());
        Assert.Null(silent.CokAmigaSound());
        var doc = Path.Combine(old, CokSoundDocument.RelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(doc)!);
        File.WriteAllText(doc, "{");
        Assert.Null(GameModule.Open(old).CokMusic());
        File.WriteAllBytes(doc, File.ReadAllBytes(Path.Combine(dir, CokSoundDocument.RelativePath)));
        Assert.Null(GameModule.Open(old).CokMusic());
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The sound unit's game-side entries against the program: <c>tools/scripts/por_sound_oracle.py --commands</c> runs
/// v1.3's start-up (sound suspend, set auto-stop), sound commands (START 0x8BBC with the sound delay 0x8B4C and the
/// sound time 0x8AE0 on a served DOS clock, the gate 0xA2FA, the timer install / uninstall 0x9E5C / 0x9E91), set
/// auto-stop brackets (0x8C85), sound suspends (0x8C5B) and resident ticks in every sound mode, and keeps per operation
/// the port writes (count and hash), the timer ticks run and the driver state (private fixture
/// <c>program-v1.3/sound_commands.json</c>). <see cref="PcSoundPlayer"/> driven with the same operations must match.
/// Sound mode 2 (off) has no player in the engine, so nothing may be written there.
/// </summary>
public class SoundCommandProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "program-v1.3", "sound_commands.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/por/program-v1.3/sound_commands.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<PcSoundDriverImage> Image = new(() =>
    {
        var exe = PorData.Open().Find("START.EXE")!;
        var (img, _, _) = PorProgram.LoadImage(File.ReadAllBytes(exe));
        return PorSoundDriver.Read(img) ?? throw new InvalidOperationException("driver not found");
    });

    private sealed class Recorder : ISoundPorts
    {
        public readonly List<string> Writes = [];
        public void Out(int port, byte value) => Writes.Add($"{port:X2}:{value:X2}");
    }

    private static string Hash(List<string> w) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.ASCII.GetBytes(string.Join(' ', w))))[..16];

    [OracleFact]
    public void The_game_side_entries_write_what_the_program_writes()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        int cases = 0, ops = 0, ticks = 0, quirks = 0;
        foreach (var c in root.GetProperty("commands").EnumerateArray())
        {
            int mode = c.GetProperty("mode").GetInt32();
            var rec = new Recorder();
            PcSoundPlayer? player = mode == 2 ? null
                : new PcSoundPlayer(Image.Value, [], mode == 1 ? PcSoundDevice.Speaker : PcSoundDevice.Tandy) { Tap = rec };
            bool resident = false;
            int k = 0;
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                string op = o.GetProperty("op").GetString()!;
                int arg = o.GetProperty("arg").GetInt32();
                string where = $"case {cases} op {k++} {op} {arg}";
                if (o.GetProperty("quirk").GetInt32() != 0)
                {
                    // The program's sound time keeps only the low word of minutes × 6000: a delay across such a
                    // minute (or an hour) ends after one BIOS tick. The engine has no time of day and always waits
                    // two; the rest of the case follows the shorter sound, so it is not compared.
                    Assert.True(o.GetProperty("chains").GetInt32() < 2, $"{where}: quirk without a short delay");
                    quirks++;
                    break;
                }
                rec.Writes.Clear();
                long t0 = player?.Ticks ?? 0;
                switch (op)
                {
                    case "startup":
                        player?.StartUp();
                        break;
                    case "cmd":
                        player?.Command(arg);
                        if (!resident)
                            player?.Advance(1_000_000); // the program waits in the command until the uninstall
                        break;
                    case "auto":
                        if (arg == 0)
                            player?.BeginResident();
                        else
                            player?.EndResident();
                        resident = arg == 0;
                        break;
                    case "suspend":
                        player?.Suspend();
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
        Assert.True(cases >= 300 && quirks > 0, $"{cases} cases, {quirks} short delays");
        Assert.True(ops > 2000 && ticks > 10000, $"{ops} operations, {ticks} ticks");
    }
}

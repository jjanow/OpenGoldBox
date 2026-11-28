using System.Text.Json;
using GoldBox.Core.Sound;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The start-up configuration START 0x4354 against the program itself: the private fixture
/// <c>program-v1.3/config.json</c> (<c>tools/scripts/por_config_oracle.py</c>) runs it on made-up POOL.CFG lines (the
/// file calls served). The sound letter must give <see cref="PcSoundConfig.FromLetter"/>'s device (DS:5372 0 / 1, 2
/// for none); the video letter E must give the EGA mode the engine draws (DS:4A1E = 1, video mode 0x0D, the EGA
/// palette set; T and the rest are the Tandy / CGA modes the engine does not model, s58); and the sound unit starts
/// on every path. The installer letter F sets DS:49D1 (case-sensitive), which nothing in the engine reads.
/// </summary>
public class ConfigProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "config.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/config.json";
        }
    }

    [OracleFact]
    public void Configuration_choices_match()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var lines = c.GetProperty("lines").EnumerateArray().Select(l => l.GetString()!).ToArray();
            char Letter(int i) => lines[i].Length > 0 ? lines[i][0] : '\r';
            var log = c.GetProperty("log").EnumerateArray().Select(l => l[0].GetString()!).ToList();
            var device = PcSoundConfig.FromLetter(Letter(1));
            Assert.Equal(device is { } dv ? (int)dv : 2, c.GetProperty("sound").GetInt32());
            if (Letter(0) == 'E')
            {
                Assert.Equal(1, c.GetProperty("display").GetInt32());
                Assert.Equal(0x0D, c.GetProperty("log")[0][1].GetInt32());
                Assert.Contains("palette1", log);
            }
            else
                Assert.NotEqual(1, c.GetProperty("display").GetInt32());
            Assert.Contains("sound", log);
            Assert.Equal(Letter(4) == 'F' ? 1 : 0, c.GetProperty("installer").GetInt32());
            n++;
        }
        Assert.True(n >= 100, $"{n} cases");
    }
}

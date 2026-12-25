using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Module.Patches;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's DOS v1.00 imports with its own label and words, v1.2's rules tables, and the bridge at Loudwater repaired.</summary>
public sealed class GtsfReleaseTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("goldbox-gtsfrel-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Gtsf10Fact]
    public void Version_1_00_has_the_same_tables_and_its_own_words()
    {
        string a = Path.Combine(_root, "a"), b = Path.Combine(_root, "b");
        GtsfImporter.Import(GtsfData.Dir!, a);
        var report = GtsfImporter.Import(GtsfData.Dir10!, b);
        Assert.Empty(report.Warnings);
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild", StringComparison.Ordinal) || n.Contains("NOT repaired", StringComparison.Ordinal));
        Assert.Equal("1.0", ModuleManifest.Load(b).Source!.Release);
        string[] Rules(string root) => [.. Directory.EnumerateFiles(Path.Combine(root, "rules")).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];
        Assert.Equal(Rules(a), Rules(b));
        Assert.All(Rules(a), f => Assert.Equal(File.ReadAllText(Path.Combine(a, "rules", f)), File.ReadAllText(Path.Combine(b, "rules", f))));
        TextDocument x = ModuleJson.Read<TextDocument>(Path.Combine(a, "text", "en.json")), y = ModuleJson.Read<TextDocument>(Path.Combine(b, "text", "en.json"));
        Assert.Equal(x.SpellNames, y.SpellNames);
        Assert.Equal(x.PagePrompt, y.PagePrompt);
        // What it lacks: the line of an effect none of its monsters has, and a colon nothing asks for.
        Assert.Equal(["Gtsf.006a.3791", "Gtsf.0168.0ae4"], x.Strings.Keys.Except(y.Strings.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(y.Strings.Keys.Except(x.Strings.Keys));
        Assert.Equal(["Gtsf.00d3.3af3", "PartyMsg.TitlePrompt"],
            y.Strings.Where(t => x.Strings[t.Key] != t.Value).Select(t => t.Key).Order(StringComparer.Ordinal));
        Assert.Equal("Gateway v1.00", y.Strings["PartyMsg.TitlePrompt"]);
    }

    [Gtsf10Fact]
    public void A_program_cut_short_is_no_release()
    {
        byte[] exe = File.ReadAllBytes(Path.Combine(GtsfData.Dir10!, "GAME.EXE")), ovr = File.ReadAllBytes(Path.Combine(GtsfData.Dir10!, "GAME.OVR"));
        Assert.NotNull(GtsfProgram.From(exe, ovr));
        Assert.Null(GtsfProgram.From(exe, ovr[..^1]));
        Assert.Null(GtsfProgram.From(File.ReadAllBytes(Path.Combine(GtsfData.Dir!, "GAME.EXE")), ovr));
    }

    /// <summary>v1.00 counts the fighters below zero too, which v1.2 no longer does; repaired, it loads what v1.2 repaired loads.</summary>
    [Gtsf10Fact]
    public void The_bridge_fight_loads_what_the_repaired_v1_2_loads()
    {
        string[] Calls(string dir, bool repaired, int address, int fighters, int captains, int steps = 5000)
        {
            var rig = new PatchRig(EclProfiles.Gtsf12, "gtsf", 15, new GtsfGameDirectory(dir).LoadBlock(3, 15)!, repaired);
            rig[0x4C3E] = (ushort)fighters;
            rig[0x4C3F] = (ushort)captains;
            rig.RunAt(address, steps);
            return [.. rig.Host.Calls];
        }
        static string[] Loads(string[] calls) => [.. calls.Where(c => c.StartsWith("LoadMonster ", StringComparison.Ordinal))];
        string old = GtsfData.Dir10!, late = GtsfData.Dir!;
        foreach (var (v100, v12) in new[] { (0x97BA, 0x97A4), (0x995C, 0x995A) })
        {
            for (int fighters = 0; fighters <= 25; fighters++)
                for (int captains = 0; captains <= 6; captains++)
                    Assert.Equal(Loads(Calls(late, true, v12, fighters, captains)), Loads(Calls(old, true, v100, fighters, captains)));
            Assert.Equal(2, Loads(Calls(old, false, v100, 25, 6)).Length); // the fault: both counts below zero
            Assert.Equal(Loads(Calls(old, false, v100, 16, 4)), Loads(Calls(old, true, v100, 16, 4)));
        }
        foreach (var (v100, v12) in new[] { (0x8A38, 0x8A22), (0x8DE9, 0x8DD3), (0x96D2, 0x96BC) })
            for (int fallen = 0; fallen <= 31; fallen++)
                Assert.Equal(Calls(late, true, v12, fallen, 0, 12), Calls(old, true, v100, fallen, 0, 12));
    }
}

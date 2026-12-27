using System.Text.Json.Nodes;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>v1.0 and the German release import with their own label, v1.1's tables and their own words (<see cref="DqkRelease"/>).</summary>
public sealed class DqkReleaseTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("goldbox-dqkrel-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    [Dqk10Fact]
    public void Version_1_0_has_the_same_tables_and_its_own_words()
    {
        var (ours, theirs) = Both(DqkData.Dir10!, "1.0");
        Assert.Equal(["PartyMsg.StartWord"], ours.Keys.Except(theirs.Keys));
        // What the program itself says otherwise: the version, a word misspelt, one line about water.
        var other = theirs.Where(t => ours[t.Key] != t.Value).Select(t => t.Key).ToList();
        Assert.Equal(9, other.Count);
        Assert.StartsWith("Version 1.0 ", theirs["PodStart.Version"]);
        Assert.All(other.Where(k => k != "PodStart.Version"), k => Assert.True(theirs[k].Contains("water", StringComparison.Ordinal)
            || theirs[k].EndsWith("drainning", StringComparison.Ordinal), $"{k}: {theirs[k]}"));
    }

    [DqkDeFact]
    public void The_german_release_has_the_same_tables_and_german_words()
    {
        var (ours, theirs) = Both(DqkData.DirDe!, "1.0-de");
        // No words 138 to 154 (no item has one), "Mail" and "Armor" are part of the word before them, and seven texts begin or end otherwise.
        string[] none = ["CombatMsg.AlreadyUsing", "CombatMsg.ItemsDrop", "CombatMsg.ViewDrop", "PartyMsg.Drop", "PartyMsg.Overwrite",
            "PartyMsg.SaveCharacter", "PartyMsg.StartWord", "PartyMsg.YouDump"];
        string[] words = [.. Enumerable.Range(138, 17).Append(47).Append(48).Select(n => $"Item.Word{n}")];
        Assert.Equal(none.Concat(words).Order(StringComparer.Ordinal), ours.Keys.Except(theirs.Keys).Order(StringComparer.Ordinal));
        string Keys(string key) => PodHostScreens.MenuHotkeys(theirs[key].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal("SMN", Keys("PartyMsg.TitleWords"));
        var player = new PodStartFlowTests.FlowPlayer();
        var game = new PodGame(GameModule.OpenContent(Path.Combine(_root, "b")), player, 1);
        var flow = new PodGameFlow(game, new PodStartFiles(new PodRosterFolder(_root, null)), null);
        player.Answers.Enqueue(2);
        Assert.Equal(2, flow.TitleMenu(0));
        Assert.True(game.Quit);
        Assert.Equal("JN", Keys("CombatMsg.YesNo"));
        Assert.Equal("RTSMPIE", Keys("Msg.RestMenu"));
        Assert.InRange(theirs.Count(t => ours[t.Key] == t.Value), 1, 140); // class names, numbers and names alike in both
        Assert.Equal(("Erfahrung :", "Dolch", "Klopf-Klopf"), (theirs["Msg.SotsbSheetExperience"], theirs["Item.Word4"], theirs["EffectMsg.Knock"]));
    }

    [DqkFact]
    public void A_program_of_no_known_release_is_named_as_one_that_cannot_be_played()
    {
        string dir = Path.Combine(_root, "other");
        Directory.CreateDirectory(dir);
        foreach (string disk in (string[])["DISK1", "DISK2", "DISK3"])
            Directory.CreateSymbolicLink(Path.Combine(dir, disk), Path.Combine(DqkData.Dir!, disk));
        File.WriteAllBytes(Path.Combine(dir, "DQK.EXE"), [.. File.ReadAllBytes(Path.Combine(DqkData.Dir!, "DQK.EXE")), 0]);
        Assert.Null(GameDetector.Detect(dir).Release);
        var report = DqkImporter.Import(dir, Path.Combine(_root, "out"));
        Assert.Contains(report.Warnings, w => w.Contains("not known", StringComparison.Ordinal) && w.Contains("v1.0-de", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(_root, "out", "text", "en.json")));
    }

    /// <summary>Imports v1.1 and <paramref name="dir"/>: every rules file is the same; returns both's messages and names.</summary>
    private (Dictionary<string, string> Ours, Dictionary<string, string> Theirs) Both(string dir, string version)
    {
        string a = Path.Combine(_root, "a"), b = Path.Combine(_root, "b");
        DqkImporter.Import(DqkData.Dir!, a);
        var report = DqkImporter.Import(dir, b);
        Assert.Empty(report.Warnings);
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild", StringComparison.Ordinal));
        Assert.Equal(version, ModuleManifest.Load(b).Source!.Release);
        // The icon cells end with size 5; the shared table reads two more sizes, which are other data of the program.
        static string Rule(string root, string file)
        {
            var doc = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "rules", file)))!;
            if (doc["iconCells"]?["sizes"] is JsonArray sizes)
                while (sizes.Count > 5)
                    sizes.RemoveAt(5);
            return doc.ToJsonString();
        }
        string[] Rules(string root) => [.. Directory.EnumerateFiles(Path.Combine(root, "rules")).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];
        Assert.Equal(Rules(a), Rules(b));
        Assert.InRange(Rules(a).Length, 9, 30);
        Assert.All(Rules(a).Where(f => f != "specialItems.json"), f => // INV's names are words
            Assert.Equal(Rule(a, f), Rule(b, f)));
        TextDocument x = ModuleJson.Read<TextDocument>(Path.Combine(a, "text", "en.json")), y = ModuleJson.Read<TextDocument>(Path.Combine(b, "text", "en.json"));
        Assert.Equal((x.SpellNames!.Count, x.SpellNames!.Count(n => n.Length == 0)), (y.SpellNames!.Count, y.SpellNames!.Count(n => n.Length == 0)));
        Assert.All(y.Strings, s => Assert.DoesNotContain('%', s.Value));
        return (new(x.Strings), new(y.Strings));
    }
}

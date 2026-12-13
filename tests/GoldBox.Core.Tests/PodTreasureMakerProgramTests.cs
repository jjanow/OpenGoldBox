using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's random treasure item PoD <c>tpov_0055:1abe</c> (<see cref="PodTreasureMaker.RandomItem"/>, docs/re/pod-town.md
/// section 10) against the program under unicorn (tools/scripts/pod_treasure_oracle.py; private fixture
/// tests/fixtures-private/pod/program-v1.10/pod_treasure.json, 300 cases): the 17 bytes, the dice drawn, nothing written
/// past the template.
/// </summary>
public class PodTreasureMakerProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_treasure.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_treasure.json";
        }
    }

    /// <summary>PoD <c>tpov_0055:1abe</c>: every case's template and dice equal the program's.</summary>
    [OracleFact]
    public void Pod_random_treasure_item_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var rolls = new Queue<int>(c.GetProperty("rolls").EnumerateArray().Select(v => v.GetInt32()));
            int drawn = 0;
            var t = PodTreasureMaker.RandomItem(() => { drawn++; return rolls.Dequeue(); }, s => classes[s]);
            Assert.Equal(c.GetProperty("template").GetString(), Convert.ToHexString(t).ToLowerInvariant());
            Assert.Equal(c.GetProperty("used").GetInt32(), drawn);
            Assert.All(c.GetProperty("dice").EnumerateArray(), d => Assert.Equal("126,1", $"{d[0]},{d[1]}"));
            Assert.Equal(new string('e', 30), c.GetProperty("after").GetString());
            n++;
        }
        Assert.Equal(300, n);
    }
}

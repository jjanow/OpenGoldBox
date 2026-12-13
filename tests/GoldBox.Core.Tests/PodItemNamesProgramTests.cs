using System.Text;
using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's item name routine PoD <c>tpov_00ec:0484</c> (<see cref="PodItemNames"/>) against the program under unicorn
/// (tools/scripts/pod_names_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_names.json, 1000
/// cases): the name stored in the item, the party scan for effect 5 and the draw call.
/// </summary>
public class PodItemNamesProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_names.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_names.json";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    /// <summary>PoD <c>tpov_00ec:0484</c>: every case equals the program.</summary>
    [OracleFact]
    public void Pod_item_names_match_the_program()
    {
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(Support.PodData.Dir!)!;
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var item = Convert.FromHexString(c.GetProperty("item").GetString()!);
            var has = c.GetProperty("detect").EnumerateArray().Select(x => x.GetInt32()).ToHashSet();
            var calls = new List<string>();
            bool detect = Enumerable.Range(0, c.GetProperty("party").GetInt32()).Any(i =>
            {
                calls.Add($"find,{i},5");
                return has.Contains(i);
            });
            string name = PodItemNames.Store(item, w => PodItemNames.Word(recalc.D, w), detect,
                c.GetProperty("column").GetInt32() != 0);
            if (c.GetProperty("draw").GetInt32() != 0)
                calls.Add($"draw,{c.GetProperty("y").GetInt32()},{c.GetProperty("x").GetInt32()},10,0");
            string tag = $"case {n}";
            Assert.True(c.GetProperty("name").GetString() == Convert.ToHexString(Encoding.Latin1.GetBytes(name)).ToLowerInvariant(),
                $"{tag}: name {name}");
            var want = c.GetProperty("calls").EnumerateArray()
                .Select(a => string.Join(",", a.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()))).ToList();
            Assert.True(want.SequenceEqual(calls), $"{tag}: want [{string.Join("; ", want)}] got [{string.Join("; ", calls)}]");
            n++;
        }
        Assert.Equal(1000, n);
    }
}

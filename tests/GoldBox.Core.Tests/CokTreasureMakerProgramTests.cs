using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's random item maker <c>tpov_00b3:1039</c> (<see cref="CokTreasureMaker"/>) against the program under unicorn
/// (tools/scripts/cok_maker_oracle.py; private fixture tests/fixtures-private/cok/program-v1.2/maker.json: every type
/// 0..0x50 four times and random types, 400 cases, the dice from a seeded generator): the item record and every roll.
/// </summary>
public class CokTreasureMakerProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "maker.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/maker.json";
        }
    }

    [OracleFact]
    public void Cok_item_maker_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var root = doc.RootElement;
        var table = root.GetProperty("table").EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();
        var scrolls = Convert.FromHexString(root.GetProperty("scrolls").GetString()!);
        var maker = new CokTreasureMaker(table, scrolls);
        int n = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            var rolls = c.GetProperty("rolls").EnumerateArray().Select(r => (Sides: r[0].GetInt32(), Total: r[2].GetInt32())).ToList();
            int k = 0;
            byte type = (byte)c.GetProperty("type").GetInt32();
            var item = maker.Make(type, sides =>
            {
                Assert.True(k < rolls.Count, $"case {n} (type {type:X2}): an extra roll");
                Assert.Equal(rolls[k].Sides, sides);
                return rolls[k++].Total - 1;
            });
            Assert.True(k == rolls.Count, $"case {n} (type {type:X2}): {k} of {rolls.Count} rolls");
            Assert.Equal(c.GetProperty("item").GetString()!, Convert.ToHexString(item), ignoreCase: true);
            n++;
        }
        Assert.Equal(400, n);
        Assert.Empty(maker.Diagnostics);
    }

    [Fact]
    public void Without_tables_the_copy_is_skipped_and_noted()
    {
        var maker = new CokTreasureMaker(null, null);
        var item = maker.Make(0x34, _ => 0);
        Assert.Equal(0x34, item[0x2E]);
        Assert.Equal(1, item[0x32]);
        Assert.Single(maker.Diagnostics);
    }
}

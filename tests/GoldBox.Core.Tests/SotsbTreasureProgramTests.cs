using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's random treasure: TREASURE's type roll <c>tpov_0050:1e3d</c> and the maker <c>tpov_013c:10f2</c>
/// (<see cref="SotsbTreasureMaker"/>) against the program (<c>tools/scripts/sotsb_treasure_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/treasure.json</c>): from the case's RandSeed, every record of the treasure list (head first,
/// links zeroed) and RandSeed after. The random item array comes from the game folder's rules (no program DS on SotSB).
/// </summary>
public class SotsbTreasureProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "treasure.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
            else if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/treasure.json";
        }
    }

    [OracleFact]
    public void Random_treasure_matches_tpov_0050_1e3d_and_tpov_013c_10f2()
    {
        var rows = new PorEncounterData(new SotsbGameDirectory(SotsbData.Dir!)).RandomItemTable;
        Assert.NotNull(rows);
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, items = 0, scrolls = 0, rowItems = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var ops = c.GetProperty("operands").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            var maker = new SotsbTreasureMaker(rows);
            var list = new List<byte[]>();
            if (ops[7] is >= 0x80 and < 0xFF)
                for (int k = 1; k <= ops[7] - 0x80; k++)
                    list.Insert(0, maker.Make(SotsbTreasureMaker.RollType(m => rng.Next((ushort)m)), m => rng.Next((ushort)m)));
            var want = c.GetProperty("items").EnumerateArray().Select(x => x.GetString()!).ToArray();
            var got = list.Select(Convert.ToHexString).Select(s => s.ToLowerInvariant()).ToArray();
            if (!want.SequenceEqual(got) || rng.Seed != c.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: id {ops[7]:X2}\n want {string.Join(" ", want)}\n got  {string.Join(" ", got)}");
            foreach (var it in list)
            {
                items++;
                if (it[0x2E] is 0x27 or 0x28)
                    scrolls++;
                if (it[0x2E] is 0x2F or 0x34 or 0x35 || (it[0x2E] == 7 && it[0x39] == 0 && it[0x37] != 0x14))
                    rowItems++;
            }
            Assert.Empty(maker.Diagnostics);
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n{string.Join("\n", fails.Take(5))}");
        Assert.True(items > 1000 && scrolls > 100 && rowItems > 20, $"items {items}, scrolls {scrolls}, rows {rowItems}");
    }
}

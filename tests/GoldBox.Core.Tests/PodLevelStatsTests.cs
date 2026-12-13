using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spell-slot recalculation <c>tpov_0102:0000</c> and the cleric's slots <c>tpov_0102:0594</c> against the
/// program: the private fixture <c>pod/program-v1.10/level_stats.json</c>
/// (<c>tools/scripts/pod_level_stats_oracle.py</c>). <see cref="PodLevelStats"/> must leave the same record.
/// </summary>
public class PodLevelStatsTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "level_stats.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/level_stats.json";
        }
    }

    [OracleFact]
    public void Slots_match_the_program_tpov_0102_0000_0594_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var stats = new PodLevelStats(ds);
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE);
            foreach (var it in c.GetProperty("items").EnumerateArray())
                ch.Items.Add(Convert.FromHexString(it.GetString()!));
            if (c.GetProperty("routine").GetString() == "tpov_0102:0000")
                stats.Recalc(ch);
            else
                stats.ClericSlots(ch.Record);
            var want = Convert.FromHexString(c.GetProperty("after").GetString()!);
            if (!want.AsSpan().SequenceEqual(ch.Record))
            {
                bad++;
                int at = 0;
                while (want[at] == ch.Record[at])
                    at++;
                first ??= $"case {n} ({c.GetProperty("routine")}): byte {at:X} want {want[at]:X2} got {ch.Record[at]:X2}";
            }
        }
        Assert.True(n >= 600);
        Assert.True(bad == 0, $"{bad} of {n} differ; {first}");
    }
}

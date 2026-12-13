using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's turn order <c>tpov_005f:0707</c> (docs/re/pod-combat.md section 3) against the program run whole under emulation
/// (<c>tools/scripts/pod_round_oracle.py</c>, private fixture <c>pod/program-v1.10/round.json</c>): SotSB's insertion
/// (<see cref="FightRules.TurnOrderSotsb"/>) must give the same 0x48 slots and RandSeed for PoD's lists.
/// </summary>
public class PodRoundProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "round.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class RoundFactAttribute : FactAttribute
    {
        public RoundFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/round.json";
        }
    }

    [RoundFact]
    public void The_turn_order_matches_PoD_tpov_005f_0707()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, ties = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var inits = k.GetProperty("initiative").EnumerateArray().Select(e => (sbyte)(byte)e.GetInt32()).ToArray();
            var who = inits.Select((_, i) => new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod) { Name = $"C{i}" }).ToList();
            ties += inits.Length - inits.Distinct().Count();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var order = FightRules.TurnOrderSotsb(who, c => inits[who.IndexOf(c)], rng.Next);
            var want = k.GetProperty("order").EnumerateArray().Select(e => e.GetInt32()).TakeWhile(v => v >= 0).ToList();
            var got = order.Select(c => who.IndexOf(c)).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: order program {string.Join(",", want)}, engine {string.Join(",", got)}");
            if (k.GetProperty("seedAfter").GetUInt32() != rng.Seed)
                fails.Add($"case {n}: seed program {k.GetProperty("seedAfter").GetUInt32()}, engine {rng.Seed}");
            if (fails.Count > 20)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails));
        Assert.True(n >= 600 && ties > 1000, $"coverage: {n} cases, {ties} ties");
    }
}

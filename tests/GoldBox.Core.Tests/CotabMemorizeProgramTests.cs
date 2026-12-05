using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's memorise routines (docs/re/cotab-spells.md §5) against the program: the private fixture
/// <c>cotab/memorize-oracle.json</c> (<c>tools/scripts/cotab_memorize_oracle.py</c>) holds made-up characters run under
/// emulation through <c>tpov_009d:0032</c> (preparation minutes, +0x72), <c>:018b</c> (pending slots cleared),
/// <c>:028e</c> (slots left per class and level, a word) and <c>:086f</c> (the 84-slot sort). Core's
/// <see cref="CampSpells"/> on a Curse record must give the same answers and bytes.
/// </summary>
public class CotabMemorizeProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "memorize-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/memorize-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1A6, CreatureLayout.Cotab);
        foreach (var it in c.GetProperty("items").EnumerateArray())
            x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    [OracleFact]
    public void Memorise_routines_match_tpov_009d()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var table = Kit.Value.Spells;
        var pairs = doc.RootElement.GetProperty("pairs").EnumerateArray().Select(p => (Cls: p[0].GetInt32(), Lvl: p[1].GetInt32())).ToList();
        var fails = new List<string>();
        var perKind = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            var c = Load(k.GetProperty("creatures")[0]);
            var classes = k.GetProperty("classes").EnumerateObject().ToDictionary(p => int.Parse(p.Name), p => p.Value.GetInt32());
            var spells = new CampSpells(table, it => classes.GetValueOrDefault(it[0x2E]) is > 10 and < 14);
            var res = k.GetProperty("result");
            switch (kind)
            {
                case "prep":
                    int m = spells.PrepMinutes(c);
                    if (m != res.GetProperty("minutes").GetInt32())
                        fails.Add($"case {n} prep: {m} vs {res.GetProperty("minutes").GetInt32()}");
                    break;
                case "reset":
                    CampSpells.ResetMemorise(c);
                    break;
                case "count":
                    var want = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).ToList();
                    for (int i = 0; i < pairs.Count; i++)
                    {
                        int got = spells.SlotsLeftWord(c, pairs[i].Lvl, pairs[i].Cls) & 0xFFFF;
                        if (got != want[i])
                            fails.Add($"case {n} count class {pairs[i].Cls} level {pairs[i].Lvl}: {got} vs {want[i]}");
                    }
                    break;
                case "sort":
                    CampSpells.Sort(c);
                    break;
            }
            var after = Convert.FromHexString(res.GetProperty("record").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (!Pointer(i) && after[i] != c.Record[i])
                {
                    fails.Add($"case {n} {kind}: record +0x{i:X} {c.Record[i]} vs {after[i]}");
                    break;
                }
            perKind[kind] = perKind.GetValueOrDefault(kind) + 1;
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(perKind.Count == 4 && perKind.Values.All(v => v >= 60), "cases per kind: " + string.Join(", ", perKind));
    }

    /// <summary>The record's pointers (effects, items, combat, next) are the emulator's own.</summary>
    private static bool Pointer(int i) => i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x189 and < 0x191;
}

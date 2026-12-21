using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The kender's yell <see cref="Fight.CokYellTargets"/> (and the arguments <see cref="Fight.CokYell"/> passes to the
/// effect add) against CoK v1.2's <c>tpov_00db:0023</c> under emulation (<c>tools/scripts/cok_yell_oracle.py</c> →
/// private fixture <c>cok/program-v1.2/yell.json</c>, 600 made-up fight lists; the helpless test <c>tpov_00e6:0cdb</c>
/// and the effect search <c>tpov_00e6:2447</c> run for real).
/// </summary>
public class CokYellTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "yell.json");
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
                Skip = "needs the private fixture cok/program-v1.2/yell.json";
        }
    }

    [OracleFact]
    public void Yell_matches_tpov_00db_0023()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var fails = new List<string>();
        int n = 0, adds = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var list = new List<EclCharacter>();
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                var c = new EclCharacter(null, 0x199);
                c.Record[0x188] = (byte)r.GetProperty("status").GetInt32();
                c.Record[0x13] = (byte)r.GetProperty("int").GetInt32();
                c.Record[0x18A] = (byte)r.GetProperty("side").GetInt32();
                foreach (var id in r.GetProperty("effects").EnumerateArray())
                    c.Effects.Add([(byte)id.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
                list.Add(c);
            }
            var saves = k.GetProperty("saves").EnumerateArray().Select(s => s.GetBoolean()).ToArray();
            int yeller = k.GetProperty("yeller").GetInt32();
            var got = new List<string>();
            foreach (var c in Fight.CokYellTargets(list, list[yeller], c =>
                     {
                         int i = list.IndexOf(c);
                         got.Add($"save {i} 4 0"); // tpov_00db:113a(creature, type 4, bonus 0): Fight.CokYell's call
                         return saves[i];
                     }))
                got.Add($"add {list.IndexOf(c)} {Fight.CokYellEffect} 0 255 0 0 0"); // CokYell: id, minutes, parameter, flags
            var want = new List<string>();
            foreach (var l in k.GetProperty("log").EnumerateArray())
            {
                var a = l.EnumerateArray().ToArray();
                if (a[0].GetString() == "save")
                    want.Add($"save {a[1].GetInt32()} {a[2].GetInt32()} {a[3].GetInt32()}");
                else
                {
                    adds++;
                    want.Add($"add {a[1].GetInt32()} {a[2].GetInt32()} {a[3].GetInt32()} {a[4].GetInt32()} {a[5].GetInt32()} {a[6].GetInt32()} {a[7].GetInt32()}");
                    // the text ends with the yeller's name
                    var name = k.GetProperty("records")[yeller].GetProperty("name").GetString();
                    if (a[8].GetString() != name)
                        fails.Add($"case {n}: text name {a[8].GetString()} want {name}");
                }
            }
            if (!got.SequenceEqual(want))
                fails.Add($"case {n}: [{string.Join(", ", got)}] want [{string.Join(", ", want)}]");
            if (k.GetProperty("yellerCell").GetInt32() != yeller)
                fails.Add($"case {n}: DS:71A7 is not the yeller");
            n++;
        }
        Assert.True(n >= 600 && adds > 100, $"{n} cases, {adds} adds");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }
    /// <summary>The live path: a fight built on CoK's kit (<see cref="FightKit.Create"/>, the effect engine the
    /// fight runs) gives every foe that fails its save effect 0x5B (permanent, parameter 0xFF) and calls the display
    /// hook <see cref="Fight.CokYelled"/> with it and the yeller (the Client's "wants to kill " line).</summary>
    [CokFact]
    public void A_kit_fight_yell_adds_effect_0x5B_and_calls_the_display_hook()
    {
        var fight = new CokFightFixture(monster: 9, count: 3, seed: 5).Create();
        var yeller = fight.List[0];
        var foes = fight.List.Where(c => c[FightRules.Hostile] != yeller[FightRules.Hostile]).ToList();
        Assert.NotEmpty(foes);
        foreach (var c in foes)
        {
            c[FightRules.Status] = 0;
            c[CombatRules.Int] = 12;
            c.Effects.RemoveAll(e => FightRules.HelplessEffects.Contains(e[0]) || e[0] == Fight.CokYellEffect);
            for (int t = 0; t < 5; t++)
                c[CreatureField.Saves + t] = 30; // only a natural 20 saves
        }
        var shown = new List<(EclCharacter, EclCharacter)>();
        fight.CokYelled = (c, y) => shown.Add((c, y));
        var got = fight.CokYell(yeller);
        Assert.NotEmpty(got);
        Assert.Same(yeller, fight.CokYeller);
        Assert.Equal(got, shown.Select(s => s.Item1));
        Assert.All(shown, s => Assert.Same(yeller, s.Item2));
        foreach (var c in got)
        {
            var e = Assert.Single(c.Effects, e => e[0] == Fight.CokYellEffect);
            Assert.Equal(0, e[1] | (e[2] << 8)); // minutes 0: permanent
            Assert.Equal(0xFF, e[3]);           // parameter
        }
    }
}

using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

public sealed partial class SotsbSpellProgramTests
{
    /// <summary>The fight's Cast list (<see cref="FightSpells.CotabCastList"/>, the menu's Cast and the Client's spell
    /// page) on SotSB takes SotSB's castable test: on every list case it lists the ids of the mode-0 list
    /// (<see cref="SotsbSpellLists.CastList"/>, matched to <c>tpov_0113:0b3e</c>). Found s157 (lane C): with Curse's
    /// test a SotSB magic-user's Magic Missiles were refused and Cast opened nothing.</summary>
    [OracleFact]
    public void The_fight_cast_list_takes_sotsbs_castable_test()
    {
        int n = 0, listed = 0;
        foreach (var k in Of("list"))
        {
            var r = Build(k);
            var c = r.All[0];
            foreach (bool inFight in new[] { false, true })
            {
                var want = SotsbSpellLists.CastList(c, Kit.Value.Spells, inFight).Where(x => x.Spell > 0).Select(x => x.Spell);
                var have = r.Spells.CotabCastList(c, inFight).Select(x => x.Id).ToList();
                Assert.Equal(string.Join(",", want), string.Join(",", have));
                listed += have.Count;
            }
            n++;
        }
        Assert.True(n >= 50 && listed > 100, $"{n} cases, {listed} rows");
    }

    /// <summary>Fire Shield's letter-menu cases (s157) reach both shields: the routine test compares their effects, so
    /// the cases must hold casters that took the hot (0x32) and the cold (0x36) one, not only refusals.</summary>
    [OracleFact]
    public void Fire_shield_menu_cases_reach_both_shields()
    {
        int hot = 0, cold = 0;
        foreach (var k in Of("routine").Where(c => c.TryGetProperty("letters", out _)))
        {
            int cur = k.GetProperty("current").GetInt32();
            var after = k.GetProperty("result").GetProperty("creatures")[cur].GetProperty("effects").EnumerateArray()
                .Select(e => e.GetString()!).ToList();
            hot += after.Count(e => e.StartsWith("32", StringComparison.Ordinal));
            cold += after.Count(e => e.StartsWith("36", StringComparison.Ordinal));
        }
        Assert.True(hot >= 5 && cold >= 5, $"hot {hot}, cold {cold}");
    }
}

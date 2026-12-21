using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's monster attacks <c>tpov_00ba:4eea</c> (id 84, the poison breath, the cone <c>:1903</c>) and
/// <c>tpov_00ba:4dc2</c> (id 78, the thrown fireball) on the fixture's fight (<see cref="CokFightFixture"/>), run through
/// the handler dispatch (<see cref="EffectHandlers.CallHandler"/> → CokDispatch → CokD2).
/// </summary>
public class CokBreathTests
{
    private static (Fight Fight, EffectHandlers Fx, EclCharacter Breather, List<EclCharacter> Party) Setup(uint seed, bool near = true)
    {
        var f = new CokFightFixture(monster: 4, count: 2, seed: seed);
        var fight = f.Create();
        var fx = Assert.IsType<EffectHandlers>(fight.Effects);
        var m = f.Monsters[0];
        fight.State.Current = m;
        if (near)
            Assert.True(Assert.IsType<CombatMap>(fight.Geometry).Place(m, 24, 10)); // within spell 0x24's range 5
        return (fight, fx, m, f.Party);
    }

    [CokTheory]
    [InlineData(1u)]
    [InlineData(2u)]
    [InlineData(3u)]
    public void Poison_breath_hits_the_cone_for_the_breathers_max_hp(uint seed)
    {
        var (fight, fx, m, party) = Setup(seed);
        m.HpMax = 40;
        var before = party.ToDictionary(p => p, p => p.Hp);
        var lines = new List<string?>();
        fx.Event += (_, _) => lines.Add(fx.EffectText);
        byte[] node = [84, 0, 0, 7, 0, 0, 0, 0, 0];
        fx.CallHandler(84, m, node, false);
        var hit = party.Where(p => p.Hp != before[p]).ToList();
        Assert.Equal(2, node[3]);
        Assert.Contains(CokEffectTexts.BreathesPoison, lines);
        Assert.NotEmpty(hit);
        Assert.All(hit, p => Assert.Contains(before[p] - p.Hp, new[] { 20, 40, before[p] }));
    }

    [CokFact]
    public void Poison_breath_out_of_range_sets_the_count_and_hits_nobody()
    {
        var (_, fx, m, party) = Setup(1, near: false); // the party 6+ squares off: spell 0x24's range 5 finds nobody
        var before = party.Select(p => p.Hp).ToArray();
        byte[] node = [84, 0, 0, 7, 0, 0, 0, 0, 0];
        fx.CallHandler(84, m, node, false);
        Assert.Equal(3, node[3]);
        Assert.Equal(before, party.Select(p => p.Hp).ToArray());
    }

    [CokFact]
    public void Poison_breath_with_its_count_spent_does_nothing()
    {
        var (fight, fx, m, party) = Setup(1);
        fight.State.RoundCounter = 2;
        var before = party.Select(p => p.Hp).ToArray();
        byte[] node = [84, 0, 0, 0, 0, 0, 0, 0, 0];
        fx.CallHandler(84, m, node, false);
        Assert.Equal(0, node[3]);
        Assert.Equal(before, party.Select(p => p.Hp).ToArray());
    }

    [CokTheory]
    [InlineData(1u)]
    [InlineData(5u)]
    public void Thrown_fireball_resolves_spell_47_and_removes_effect_0x4E(uint seed)
    {
        var (_, fx, m, party) = Setup(seed);
        m.Effects.Add([0x4E, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var before = party.ToDictionary(p => p, p => p.Hp);
        var lines = new List<string?>();
        fx.Event += (_, _) => lines.Add(fx.EffectText);
        fx.CallHandler(78, m, m.Effects[^1], false);
        bool thrown = lines.Contains(CokEffectTexts.ThrowsFireball);
        Assert.Equal(thrown, !m.Effects.Any(e => e[0] == 0x4E));
        Assert.Equal(1, fx.Cells.MultiTarget);
        Assert.True(thrown);
        if (thrown)
            Assert.All(party.Where(p => p.Hp != before[p]), p => Assert.InRange(before[p] - p.Hp, 1, 90));
    }

    [CokTheory]
    [InlineData(85, 1u)]
    [InlineData(85, 4u)]
    [InlineData(90, 1u)]
    [InlineData(90, 4u)]
    public void Lightning_and_acid_breath_count_down_from_three_in_the_first_round(byte id, uint seed)
    {
        var (_, fx, m, party) = Setup(seed);
        m.HpMax = 30;
        var before = party.ToDictionary(p => p, p => p.Hp);
        var lines = new List<string?>();
        fx.Event += (_, _) => lines.Add(fx.EffectText);
        byte[] node = [id, 0, 0, 0xFF, 0, 0, 0, 0, 0];
        fx.CallHandler(id, m, node, false);
        Assert.Equal(2, node[3]); // CoK: the count := 3 in the first round, then − 1 (Curse's 85 kept 0xFF counting down)
        Assert.Contains(id == 85 ? EffectTexts.CotabBreathes : EffectTexts.CotabBreathesAcid, lines);
        Assert.All(party.Where(p => p.Hp != before[p]), p => Assert.Contains(before[p] - p.Hp, new[] { 15, 30, before[p] }));
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("not ported"));
    }

    [CokTheory]
    [InlineData(85)]
    [InlineData(90)]
    public void Lightning_and_acid_breath_with_the_count_spent_do_nothing(byte id)
    {
        var (fight, fx, m, party) = Setup(1);
        fight.State.RoundCounter = 2;
        var lines = new List<string?>();
        fx.Event += (_, _) => lines.Add(fx.EffectText);
        byte[] node = [id, 0, 0, 0, 0, 0, 0, 0, 0];
        fx.CallHandler(id, m, node, false);
        Assert.Equal(0, node[3]);
        Assert.Empty(lines);
    }
}

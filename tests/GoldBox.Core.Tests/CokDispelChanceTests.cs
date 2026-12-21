using System.Reflection;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's handler 74 (<c>tpov_0065:26a5</c>) on a live CoK fight (<see cref="CokFightFixture"/>, <see cref="FightKit.Create"/>):
/// a 1d20 of 1 runs the spell routine table's entry 41 (Dispel Magic, <c>tpov_00ba:320f</c>) on the spell state as it
/// stands, through the fight's own spells (<see cref="FightSpells.CokDispelFromEffect"/>); any other roll does nothing.
/// The handler's d20 and Dispel's d100 are scripted by swapping the fight's random sources.
/// </summary>
public class CokDispelChanceTests
{
    private static void Script(object o, Type type, Func<ushort, ushort> inner, Queue<ushort> first)
    {
        var field = type.GetField("_random", BindingFlags.NonPublic | BindingFlags.Instance)!;
        field.SetValue(o, (Func<ushort, ushort>)(s => first.Count > 0 ? first.Dequeue() : inner(s)));
    }

    private static (Fight Fight, EffectHandlers Fx, FightSpells Spells, CokFightFixture F) Setup(ushort d20, params ushort[] d100)
    {
        var f = new CokFightFixture(monster: 9, count: 2, seed: 1);
        var fight = f.Create();
        var fx = Assert.IsType<EffectHandlers>(fight.Effects);
        var spells = Assert.IsType<FightSpells>(fight.Spells);
        Script(fx, typeof(EffectHandlers), f.Rng.Next, new Queue<ushort>([(ushort)(d20 - 1)]));
        Script(spells, typeof(FightSpells), f.Rng.Next, new Queue<ushort>(d100.Select(v => (ushort)(v - 1))));
        fx.Cells.MultiTarget = 0;
        return (fight, fx, spells, f);
    }

    [CokFact]
    public void A_roll_of_1_dispels_the_targets_as_they_stand()
    {
        var (_, fx, spells, f) = Setup(1, 1);
        var target = f.Monsters[1];
        var node = EffectHandlers.AddEffect(target, 0x0B, 10, 1, false);
        spells.Targets.Clear();
        spells.Targets.Add(target);
        var events = new List<EffectEvent>();
        spells.Event += (c, _, ev) => events.Add(ev);
        fx.CallHandler(74, f.Party[0], null, false);
        Assert.Equal(1, fx.Cells.MultiTarget);
        Assert.DoesNotContain(node, target.Effects);
        Assert.Contains(EffectEvent.SpellMagicDispelled, events);
    }

    [CokFact]
    public void A_roll_of_1_with_no_targets_runs_dispel_on_nothing()
    {
        var (_, fx, spells, f) = Setup(1);
        spells.Targets.Clear();
        int before = f.Party.Sum(p => p.Effects.Count) + f.Monsters.Sum(m => m.Effects.Count);
        fx.CallHandler(74, f.Party[0], null, false);
        Assert.Equal(1, fx.Cells.MultiTarget); // Dispel ran (it sets the multi-target cell first)
        Assert.Equal(before, f.Party.Sum(p => p.Effects.Count) + f.Monsters.Sum(m => m.Effects.Count));
    }

    [CokFact]
    public void Any_other_roll_does_nothing()
    {
        var (_, fx, spells, f) = Setup(2, 1);
        var target = f.Monsters[1];
        var node = EffectHandlers.AddEffect(target, 0x0B, 10, 1, false);
        spells.Targets.Clear();
        spells.Targets.Add(target);
        fx.CallHandler(74, f.Party[0], null, false);
        Assert.Equal(0, fx.Cells.MultiTarget);
        Assert.Contains(node, target.Effects);
    }
}

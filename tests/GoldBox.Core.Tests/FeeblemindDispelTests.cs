using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>A Feeblemind that leaves gives Intelligence and Wisdom back, whatever removed it (docs/re/original-bugs.md: the programs
/// do it only in Heal, so after a Dispel Magic a mage could never cast again), and a save with such a member is repaired.</summary>
public class FeeblemindDispelTests
{
    private const int Mage = 5;

    private static EclCharacter Member(CreatureLayout layout, byte left)
    {
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        c[CreatureField.AbilitiesPermanent + 1] = 17;
        c[CreatureField.AbilitiesPermanent + 2] = 12;
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = left;
        c[CreatureField.Levels + Mage] = 9;
        return c;
    }

    private static (byte, byte) Mind(EclCharacter c) => (c[CreatureField.Abilities + 1], c[CreatureField.Abilities + 2]);

    private static void Leaves(EffectHandlers fx, EclCharacter c, byte id, Func<bool> canCast)
    {
        EffectHandlers.AddEffect(c, id, 0, 9, false);
        Assert.False(canCast());
        fx.RemoveEffect(c, id); // what Dispel Magic does with each record it takes
        Assert.Equal(((byte)17, (byte)12), Mind(c));
        Assert.True(canCast());
    }

    [Fact]
    public void Curse()
    {
        var c = Member(CreatureLayout.Cotab, 7);
        Leaves(new EffectHandlers(_ => 0) { Cotab = true }, c, 0x44, () => FightSpells.CotabCanCast(2, c, false));
    }

    [Fact]
    public void Silver_blades()
    {
        var c = Member(CreatureLayout.Sotsb, 3);
        Leaves(new EffectHandlers(_ => 0) { Cotab = true, Sotsb = true }, c, 0x44, () => FightSpells.SotsbCanCast(3, c, false, false));
    }

    [Fact]
    public void Pools_of_darkness()
    {
        var c = Member(CreatureLayout.Pod, 3);
        Leaves(new EffectHandlers(_ => 0) { Cotab = true, Sotsb = true, PodRolls = true }, c, 0x44,
            () => FightSpells.PodCanCast(2, c, false, false));
    }

    [Fact]
    public void A_second_feeblemind_keeps_it()
    {
        var c = Member(CreatureLayout.Sotsb, 3);
        EffectHandlers.AddEffect(c, 0x44, 0, 9, false);
        EffectHandlers.AddEffect(c, 0x44, 0, 9, false);
        new EffectHandlers(_ => 0) { Cotab = true, Sotsb = true }.RemoveEffect(c, 0x44);
        Assert.Equal(((byte)3, (byte)3), Mind(c));
    }

    [Fact]
    public void Only_a_member_the_effect_left_behind_is_repaired()
    {
        var c = Member(CreatureLayout.Pod, 3);
        EffectHandlers.AddEffect(c, 0x44, 0, 9, false);
        Assert.False(EffectHandlers.RestoreLostMind(c)); // still enfeebled
        c.Effects.Clear();
        Assert.True(EffectHandlers.RestoreLostMind(c));
        Assert.Equal(((byte)17, (byte)12), Mind(c));
        Assert.False(EffectHandlers.RestoreLostMind(c));
        c[CreatureField.Abilities + 1] = 3; // Intelligence alone is something else's
        Assert.False(EffectHandlers.RestoreLostMind(c));
    }
}

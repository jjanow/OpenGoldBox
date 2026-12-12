using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's spell-routine messages (<c>tpov_0151:173f</c> / <c>:270f</c>, read s173 in sotsb13) come with their
/// text keys through <see cref="FightSpells.SotsbMessage"/>.</summary>
public class SotsbRoutineMessageTests
{
    private const int Rec = 0x1B7;

    private static (FightSpells Spells, List<string> Said) Kit()
    {
        var rng = new Random(1);
        var fx = new EffectHandlers(n => (ushort)rng.Next(Math.Max(1, (int)n))) { Cotab = true, Sotsb = true };
        var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), fx, n => (ushort)rng.Next(Math.Max(1, (int)n)));
        var said = new List<string>();
        spells.SotsbMessage += (_, _, key) => said.Add(key);
        return (spells, said);
    }

    [Theory]
    [InlineData(40, "EffectMsg.SotsbYounger")]   // tpov_0113:41c8: 1d4 + 1 off, still 18 or more: CS:41B8
    [InlineData(19, "EffectMsg.SotsbNow18")]     // below 18 after the loss: 18 and CS:41A4
    public void Spell_63_says_younger_or_now_18(int age, string key)
    {
        var (spells, said) = Kit();
        var c = new EclCharacter(new byte[Rec], Rec);
        c.SetWord(0x6E, (ushort)age);
        spells.Routine(63, c);
        Assert.Equal([key], said);
        Assert.True(c.Word(0x6E) >= 18);
    }

    [Fact]
    public void Raise_dead_says_is_raised()
    {
        var (spells, said) = Kit();
        var t = new EclCharacter(new byte[Rec], Rec);
        t[CreatureField.Status] = 6;
        t[0x18] = 12;                                 // permanent Constitution
        t[CreatureField.Race] = 6;
        spells.Targets.Add(t);
        spells.Routine(75, new EclCharacter(new byte[Rec], Rec));
        Assert.Equal(["EffectMsg.SotsbIs+EffectMsg.SotsbRaised"], said);
    }
    [Fact]
    public void Neutralize_poison_without_poison_says_is_unaffected()
    {
        var (spells, said) = Kit();
        var t = new EclCharacter(new byte[Rec], Rec);
        spells.Targets.Add(t);
        spells.Routine(67, new EclCharacter(new byte[Rec], Rec)); // tpov_0113:43b1: DS:1B4D + CS:42D4
        Assert.Equal([SotsbEffectTexts.Unaffected67], said);
    }

    [Fact]
    public void Spell_70_on_a_big_target_says_smashes_them_flat()
    {
        var (spells, said) = Kit();
        var t = new EclCharacter(new byte[Rec], Rec);
        t[0xEE] = 6;                                  // tpov_0113:447e: +0xEE 6 or more takes the else branch
        spells.Targets.Add(t);
        spells.Routine(70, new EclCharacter(new byte[Rec], Rec));
        Assert.Equal([SotsbEffectTexts.SmashesFlat70], said);
    }

    [Fact]
    public void Heal_says_sotsbs_own_is_healed()
    {
        var (spells, said) = Kit();
        var events = new List<EffectEvent>();
        spells.Event += (_, _, e) => events.Add(e);
        var t = new EclCharacter(new byte[Rec], Rec);
        t[CreatureField.HpMax] = 50;
        t[CreatureField.Hp] = 10;
        spells.Targets.Add(t);
        spells.Routine(36, new EclCharacter(new byte[Rec], Rec));
        Assert.Equal([SotsbEffectTexts.Healed36], said); // tpov_0113:304e's last line, DS:1B4D + DS:1C4D
        Assert.DoesNotContain(EffectEvent.Healed, events);
        Assert.InRange(t[CreatureField.Hp], 46, 49);
    }
}

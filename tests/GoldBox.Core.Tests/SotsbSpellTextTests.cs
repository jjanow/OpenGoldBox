using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>SotSB's spell routines' resolution texts (s158, <see cref="SotsbEffectTexts.BySpell"/>): "is " + the word
/// each routine pushes (DOSBox-X: Protection From Good from a scroll, "is Protected"; Read Magic "is Affected").</summary>
public class SotsbSpellTextTests
{
    [Fact]
    public void Each_single_pair_routine_gives_is_and_its_word()
    {
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbProtected", SotsbEffectTexts.ForSpell(17)); // tpov_0113:202b
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbAffected", SotsbEffectTexts.ForSpell(18));  // :1ff2, Read Magic
        Assert.Equal("EffectMsg.SotsbGains+EffectMsg.SotsbGiantStrength", SotsbEffectTexts.ForSpell(59)); // :402f
        // ids sharing a routine share its line
        foreach (int id in (int[])[6, 7, 16, 17, 52, 53, 54, 69])
            Assert.Equal(SotsbEffectTexts.ForSpell(17), SotsbEffectTexts.ForSpell(id));
    }

    [Fact]
    public void Routines_with_several_lines_keep_curses_key()
    {
        // Charm Person tpov_0113:20d1 pushes "is Charmed" and "is Unaffected": not mapped [?]
        Assert.Equal(EffectTexts.ForSpell(10), SotsbEffectTexts.ForSpell(10));
        Assert.False(SotsbEffectTexts.BySpell.ContainsKey(10));
    }

    [Fact]
    public void Every_part_is_a_key_the_client_loads()
    {
        foreach (var line in SotsbEffectTexts.BySpell.Values)
            foreach (var k in line.Split(SotsbEffectTexts.Join))
                Assert.Contains(k, SotsbEffectTexts.All);
    }
}

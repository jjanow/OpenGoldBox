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
        // Bless-shaped routines with no SotSB text at all keep Curse's / PoR's key (none here: 3 has neither)
        Assert.Null(SotsbEffectTexts.ForSpell(3));
    }

    [Fact]
    public void The_cs_string_resolution_texts_are_sotsbs_own()
    {
        // s173 byte scan of each routine's pushes before call :1046 (sotsb13)
        Assert.Equal("EffectMsg.SotsbFalls+EffectMsg.SotsbAsleep", SotsbEffectTexts.ForSpell(21));            // :24c8
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbInvisibleWord", SotsbEffectTexts.ForSpell(30));       // :28a4
        Assert.Equal(SotsbEffectTexts.ForSpell(30), SotsbEffectTexts.ForSpell(50));
        Assert.Equal("EffectMsg.SotsbKnockKnock", SotsbEffectTexts.ForSpell(31));                            // :28e9
        Assert.Equal("EffectMsg.SotsbHasBeenCursed", SotsbEffectTexts.ForSpell(44));                         // :3881
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbParalyzedWord", SotsbEffectTexts.ForSpell(61));       // :4111
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbProtectedWord", SotsbEffectTexts.ForSpell(85));       // :4bc9
    }

    [Fact]
    public void Charm_person_passes_is_charmed_to_the_resolution()
    {
        // tpov_0113:20d1 and :56ff (96) build DS:1B4D + DS:23C9 before call :1046; their other lines
        // are tpov_0151:173f messages of the other branch (s173 byte scan).
        Assert.Equal("EffectMsg.SotsbIs+EffectMsg.SotsbCharmed", SotsbEffectTexts.ForSpell(10));
        Assert.Equal(SotsbEffectTexts.ForSpell(10), SotsbEffectTexts.ForSpell(96));
    }

    [Fact]
    public void Every_part_is_a_key_the_client_loads()
    {
        foreach (var line in SotsbEffectTexts.BySpell.Values)
            foreach (var k in line.Split(SotsbEffectTexts.Join))
                Assert.Contains(k, SotsbEffectTexts.All);
    }
}

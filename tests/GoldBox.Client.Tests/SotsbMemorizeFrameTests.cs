using GoldBox.Client.Play;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The camp spell lists' frame under the title (<see cref="SpellLists.NoTitleRule"/>): SotSB's list routine
/// <c>tpov_0100:3b5a</c> draws root:1ec1 (no row-2 rule) or, for Memorize's third argument 2, root:1d8e (the same plus
/// the row-16 divider, which the Client draws from the slot lines' box): no SotSB list has the row-2 rule (read s173).
/// Curse: only Memorize's book (root:15c2). PoR: every list has it.
/// </summary>
public class SotsbMemorizeFrameTests
{
    private static readonly SpellTable Table = new(new Dictionary<int, SpellInfo>(), size: 100);

    [Fact]
    public void Sotsb_lists_have_no_row_two_rule_memorize_included()
    {
        var sotsb = new CampSpells(Table, _ => false) { SotsbCastable = (_, _) => true };
        Assert.True(SpellLists.NoTitleRule(sotsb, Msg.MemoriseAction));
        Assert.True(SpellLists.NoTitleRule(sotsb, Msg.CastAction));
        Assert.True(SpellLists.NoTitleRule(sotsb, null));
    }

    [Fact]
    public void Curse_only_memorize_and_por_never()
    {
        var curse = new CampSpells(Table, _ => false) { CotabCastable = (_, _) => true };
        Assert.True(SpellLists.NoTitleRule(curse, Msg.MemoriseAction));
        Assert.False(SpellLists.NoTitleRule(curse, Msg.CastAction));
        var por = new CampSpells(Table, _ => false);
        Assert.False(SpellLists.NoTitleRule(por, Msg.MemoriseAction));
        Assert.False(SpellLists.NoTitleRule(por, null));
    }
}

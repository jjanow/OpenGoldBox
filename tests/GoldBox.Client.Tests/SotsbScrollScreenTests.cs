using GoldBox.Client.Play;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's View → Items → Use on a scroll and the camp's scroll lists against DOSBox-X (s158,
/// docs/re/sotsb-spells.md §4 "On screen"): the pieces the screen check found wrong.
/// </summary>
public class SotsbScrollScreenTests
{
    [Fact]
    public void The_sotsb_items_page_has_no_rule_under_its_title()
    {
        // tpov_0100:136a draws root:1ec1, the whole-screen frame; PoR's and Curse's page keep the rule on row 2.
        var sotsb = new EclCharacter(new byte[EclCharacter.SotsbRecordSize], EclCharacter.SotsbRecordSize);
        Assert.Equal([0, 23], ItemsPages.Build(new CombatText(), sotsb, [], _ => "X", 0, false).FrameRows);
        var por = new EclCharacter();
        Assert.Equal([0, 2, 23], ItemsPages.Build(new CombatText(), por, [], _ => "X", 0, false).FrameRows);
    }

    [Fact]
    public void A_yes_no_can_open_on_yes_with_the_words_straight_after_the_prompt()
    {
        // SotSB's camp question tpov_016b:1885(1, …): "Scribe these spells?YES NO" with Yes lit.
        ChoiceRequest? asked = null;
        var d = new Dialog(r => { asked = r as ChoiceRequest; return 0; }, new TextWindow());
        Assert.True(d.YesNo("Scribe these spells?", 14, selected: 0, promptAsIs: true));
        Assert.NotNull(asked);
        Assert.Equal(0, asked!.Selected);
        Assert.True(asked.SelectedAlways);
        Assert.True(asked.PromptAsIs);
        Assert.Equal("Scribe these spells?", asked.MenuPrompt);
        // the program's usual yes/no: No lit, the prompt trimmed and a space before the words
        d.YesNo("Keep These? ");
        Assert.Equal(1, asked!.Selected);
        Assert.False(asked.SelectedAlways);
        Assert.False(asked.PromptAsIs);
        Assert.Equal("Keep These?", asked.MenuPrompt);
    }
}

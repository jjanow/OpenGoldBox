using GoldBox.Client.Play;
using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>The descriptions shown while a spell is aimed (<see cref="SpellHelp"/>).</summary>
public class SpellHelpTests
{
    [Fact]
    public void Every_text_fits_its_five_rows_of_the_panel()
    {
        foreach (var (name, text) in SpellHelp.All)
        {
            var rows = ScreenText.Wrap(text, SpellHelp.Width);
            Assert.True(rows.Count <= SpellHelp.Rows, $"{name}: {rows.Count} rows");
            Assert.All(rows, r => Assert.True(r.Length <= SpellHelp.Width, $"{name}: {r}"));
            Assert.Equal(text.ToUpperInvariant(), text);
        }
    }

    /// <summary>The games write some names differently; each finds the same text.</summary>
    [Theory]
    [InlineData("Fireball", "Fireball")]
    [InlineData("Silence, 15' Radius", "Silence 15' radius")]
    [InlineData("Protection Evil, 10' Radius", "Protection From Evil 10' Radius")]
    [InlineData("Disentegrate", "Disintegrate")]
    [InlineData("Delay Blast Fireball", "Delayed Blast Fireball")]
    [InlineData("Otto's Irresitable Dance", "Otto's Irr. Dance")]
    [InlineData("Charm Person/Mammal", "Charm Person Or Mammal")]
    [InlineData("Prot. from Fire", "Protection from Fire")]
    public void The_games_spellings_of_a_name_share_a_text(string a, string b)
    {
        Assert.NotNull(SpellHelp.For(a));
        Assert.Equal(SpellHelp.For(a), SpellHelp.For(b));
    }

    [Fact]
    public void An_item_power_without_a_name_has_no_text()
    {
        Assert.Null(SpellHelp.For(null));
        Assert.Null(SpellHelp.For(""));
        Assert.Null(SpellHelp.For("spell 60"));
    }
}

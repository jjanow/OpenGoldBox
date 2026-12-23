using GoldBox.Client.Screens;

namespace GoldBox.Client.Tests;

/// <summary>
/// Every row of the OPTIONS page has a full explanation (user, s86: "just like OpenPhantasie did") that fits the
/// description box, and the word wrap keeps every line within the width.
/// </summary>
public class OptionExplanationTests
{
    private static IReadOnlyList<OptionGroup> Groups() =>
        OptionGroups.Build(new ClientSettings(), new OptionHooks { Saved = () => { } });

    public static TheoryData<string> Labels()
    {
        var d = new TheoryData<string>();
        foreach (var g in Groups())
            foreach (var t in g.Toggles)
                d.Add($"{g.Name}/{t.Label}");
        return d;
    }

    private static SettingToggle Find(string key)
    {
        var parts = key.Split('/', 2);
        return Groups().Single(g => g.Name == parts[0]).Toggles.Single(t => t.Label == parts[1]);
    }

    [Theory]
    [MemberData(nameof(Labels))]
    public void Every_option_has_an_explanation_that_fits_the_box(string key)
    {
        var t = Find(key);
        Assert.False(string.IsNullOrWhiteSpace(t.Explanation), $"{key} has no explanation");
        foreach (var text in new[] { t.Explanation, t.PadExplanation }.Where(x => x.Length > 0))
        {
            var lines = TextWrap.Lines(text, OptionsScreen.DescWidth);
            Assert.True(lines.Count <= OptionsScreen.DescLines, $"{key}: {lines.Count} lines (box {OptionsScreen.DescLines})");
            Assert.Equal(text.ToUpperInvariant(), text); // the game font draws capitals
        }
    }

    [Fact]
    public void The_groups_cover_every_page_heading()
    {
        Assert.Equal(["GENERAL", "DISPLAY", "CAMP", "INFO", "JOURNAL", "AUTOMAP", "DIFFICULTY", "TRAINING", "ITEMS", "CHEATS",
            "SAVES", "DEBUG", "CONTROLLER"], Groups().Select(g => g.Name));
    }

    [Fact]
    public void Wrap_breaks_at_spaces_within_the_width()
    {
        var lines = TextWrap.Lines("THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG", 10);
        Assert.Equal(["THE QUICK", "BROWN FOX", "JUMPS OVER", "THE LAZY", "DOG"], lines);
    }

    [Fact]
    public void Wrap_splits_a_word_longer_than_the_width()
    {
        var lines = TextWrap.Lines("AN EXTRAORDINARILYLONGWORD HERE", 8);
        Assert.All(lines, l => Assert.True(l.Length <= 8, l));
        Assert.Equal("AN EXTRAORDINARILYLONGWORD HERE".Replace(" ", ""), string.Concat(lines).Replace(" ", ""));
    }

    [Fact]
    public void Wrap_keeps_newlines_and_blank_lines()
    {
        Assert.Equal(["ONE", "", "TWO"], TextWrap.Lines("ONE\n\nTWO", 37));
        Assert.Equal([""], TextWrap.Lines("", 37));
    }
}

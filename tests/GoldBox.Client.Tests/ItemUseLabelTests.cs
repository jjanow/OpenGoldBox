using System.Reflection;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The item use in a fight (0x22AC4, 0x22B58–0x22BF2): START 0x16EC writes the user and the uses-an-item words from row
/// 10 with pause flag 0, then row 23 gets the item label and the item's name (0x76B6, 0x0FE2), then the pause (0x7E4E)
/// and the message rows cleared (START 0x2383). The label stays on row 23 through the cast that follows (its end clears
/// the row). DOSBox-X s69: a magic-user's wand, the label drawn after the words were typed and kept through the damage
/// and lost-image messages; the Client had shown it only while the words typed and cleared it before the cast.
/// </summary>
public class ItemUseLabelTests
{
    [Fact]
    public void The_item_label_comes_after_the_words_and_stays_for_the_cast()
    {
        var view = new CombatView { Speed = 3 };
        var seen = new List<(TimeSpan Wait, string Panel, string? Status)>();
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest d)
                seen.Add((d.Duration, string.Join(" ", view.Panel.Lines), view.StatusLine));
            return null;
        }, view) { Resources = () => new ClientResources { ItemWord = id => id == 1 ? "WAND" : null } };
        var user = new EclCharacter { Name = "LEVEL 3 MU", [FightRules.Hostile] = 1, [FightRules.InPlay] = 1 };
        var wand = new byte[63];
        wand[0x31] = 1;
        typeof(CombatChooser).GetMethod("ItemUsed", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(chooser, [user, wand]);

        var (wait, panel, status) = Assert.Single(seen);
        Assert.Equal(TimeSpan.FromMilliseconds(225 * 3), wait);           // the pause, with the words up
        Assert.Contains("USES AN ITEM", panel);
        Assert.Equal("ITEM:WAND", status);                                // the label is already drawn
        Assert.Equal("ITEM:WAND", view.StatusLine);                       // and stays for the cast
        Assert.DoesNotContain("USES AN ITEM", string.Join(" ", view.Panel.Lines)); // START 0x2383
    }
}

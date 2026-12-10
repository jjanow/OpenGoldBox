using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's ENCMENU distance text (<c>tpov_003c:223b</c>, <see cref="ClientPlayer.EncounterText"/>): in 3D the window
/// is cleared first; on the overland the text is printed from the window's corner (1, 17) over what the window holds.
/// Seen in DOSBox-X (s151, fixture <c>trace_encmenu_overland</c>: script 80, a PRINTCLR, then the menu at distance 2):
/// rows 17 and 18 read "YOU SEE A GROUP OF PEOPLE IN THE NG" and "DISTANCE.OU NOTICE".
/// </summary>
public class CotabEncounterTextTests
{
    private const string Earlier = "YOU AWAKEN IN A SMALL ROOM. LOOKING AROUND, YOU NOTICE ";
    private const string Distance2 = "YOU SEE A GROUP OF PEOPLE IN THE DISTANCE.";

    private static ClientPlayer Player() => new(new ScriptRunner(), () => new EclMemory(profile: EclProfiles.Cotab13)) { TypesText = false };

    private static string Row(TextWindow t, int row) =>
        new string(Enumerable.Range(TextWindow.Left, TextWindow.Right - TextWindow.Left + 1)
            .Select(c => t.Cell(row, c).Char is var ch && ch != '\0' ? ch : ' ').ToArray()).TrimEnd();

    [Fact]
    public void On_the_overland_the_text_is_printed_from_the_corner_over_the_window()
    {
        var p = Player();
        p.Text.Print(Earlier, clear: true);
        Assert.Equal("YOU AWAKEN IN A SMALL ROOM. LOOKING", Row(p.Text, 17));
        Assert.Equal("AROUND, YOU NOTICE", Row(p.Text, 18));
        p.EncounterText(Distance2, EncounterRules.CotabMenuLook(outdoors: true, loadedPicture: 0x79));
        Assert.Equal("YOU SEE A GROUP OF PEOPLE IN THE NG", Row(p.Text, 17)); // DOSBox-X, cell for cell
        Assert.Equal("DISTANCE.OU NOTICE", Row(p.Text, 18));
    }

    [Fact]
    public void In_3d_the_window_is_cleared_first()
    {
        var p = Player();
        p.Text.Print(Earlier, clear: true);
        p.EncounterText(Distance2, EncounterRules.CotabMenuLook(outdoors: false, loadedPicture: 0));
        Assert.Equal("YOU SEE A GROUP OF PEOPLE IN THE", Row(p.Text, 17));
        Assert.Equal("DISTANCE.", Row(p.Text, 18));
    }
}

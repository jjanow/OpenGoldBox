using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Data.Sotsb;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The 3D command line's arrows, one scheme for every module (user, s156: "Do whatever the last Gold Box game does"):
/// FRUA 1993 walks and turns on the arrows at the command line, picks the member with Home / End and shows no MOVE
/// (DOSBox-X s156; sotsb-party.md §4a). SotSB's MOVE (its walk mode) is dropped from the Client's line.
/// </summary>
public class ExploreArrowsTests
{
    [Fact]
    public void The_line_drops_sotsbs_walk_mode_word_only()
    {
        Assert.Equal(["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK"],
            ExploreScreen.ExploreLine(["Move", "Area", "Cast", "View", "Encamp", "Search", "Look"]));
        Assert.Equal(["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK"],
            ExploreScreen.ExploreLine(["Area", "Cast", "View", "Encamp", "Search", "Look"]));
        Assert.Equal(["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK"], ExploreScreen.ExploreLine(null));
        Assert.Equal(["AREA", "CAST", "VIEW", "ENCAMP", "SEARCH", "LOOK"], ExploreScreen.ExploreLine([]));
    }

    [Fact]
    public void The_arrows_walk_and_home_end_pick_the_member()
    {
        var b = InputBindings.Defaults();
        Assert.Contains("Up", b.Keys(GameAction.Forward));
        Assert.Contains("Left", b.Keys(GameAction.TurnLeft));
        Assert.Contains("Right", b.Keys(GameAction.TurnRight));
        Assert.Contains("Down", b.Keys(GameAction.TurnAround));
        Assert.Contains("Home", b.Keys(GameAction.PreviousMember));
        Assert.Contains("End", b.Keys(GameAction.NextMember));
        Assert.Contains("DPadUp", b.Buttons(GameAction.Forward));
    }

    /// <summary>SotSB's own line (GAME.OVR, <c>tpov_00d6:088e</c>) starts with Move; the Client's starts with AREA.</summary>
    [SotsbFact]
    public void Sotsbs_line_opens_on_area_in_the_client()
    {
        var words = SotsbProgram.Open(SotsbData.Open())!.ViewTables()!.ExploreCommands!;
        Assert.Equal("Move", words[0]);
        var line = ExploreScreen.ExploreLine(words);
        Assert.Equal("AREA", line[0]);
        Assert.DoesNotContain(ExploreScreen.WalkModeWord, line);
        Assert.Equal(words.Count - 1, line.Length);
    }
}

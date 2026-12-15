using GoldBox.Client.Input;
using GoldBox.Core.Shell;
using GoldBox.Data.Sotsb;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The 3D command line's arrows, one scheme for every module (user, s156: "Do whatever the last Gold Box game does"):
/// FRUA 1993 walks and turns on the arrows at the command line, picks the member with Home / End and shows no MOVE
/// (DOSBox-X s156; sotsb-party.md section 4a). SotSB's MOVE (its walk mode) is not on the shell's adventure menu.
/// </summary>
public class ExploreArrowsTests
{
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

    /// <summary>SotSB's own line (GAME.OVR, <c>tpov_00d6:088e</c>) is Move and the shell's first six words; the shell's
    /// line has no Move and starts with AREA.</summary>
    [SotsbFact]
    public void Sotsbs_line_is_the_shells_without_move()
    {
        var words = SotsbProgram.Open(SotsbData.Open())!.ViewTables()!.ExploreCommands!;
        Assert.Equal("Move", words[0]);
        var line = ShellAdventure.Words(ShellAdventure.Line(new AdventureRules { Save = false }));
        Assert.Equal([.. words.Skip(1).Select(w => w.ToUpperInvariant())], line);
    }
}

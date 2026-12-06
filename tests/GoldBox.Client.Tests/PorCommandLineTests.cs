using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoR's 3D command line (menu routine 0x2CC8C under the command read 0x17254): ',' / '.' move the lit word, wrapping;
/// Return answers 0x0D, which the read matches with no word, so nothing runs and the word stays lit. DOSBox-X s122
/// (save A, AREA lit at 15,4 W): '.' '.' lights CAST, then VIEW; ',' ×3 goes back over AREA and wraps to LOOK; Return
/// leaves LOOK lit and runs nothing, the same with CAST lit (no page, the clock stands).
/// </summary>
public class PorCommandLineTests
{
    private static void Key(PorScriptSwitchViewTests.Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    private static void Return(PorScriptSwitchViewTests.Rig r)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Input.Inject(GameAction.Confirm);
        r.Screen.Update(r.Input);
        for (int i = 0; i < 10; i++)
        {
            Thread.Sleep(5);
            r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            r.Screen.Update(r.Input);
        }
    }

    [Fact]
    public void Comma_and_full_stop_move_the_lit_word_and_return_runs_nothing()
    {
        if (PorScriptSwitchViewTests.Start() is not { } r)
            return;
        try
        {
            string line = ExploreScreen.StatusLine(r.Game, false);
            Assert.StartsWith("15,4 W", line);
            Assert.Equal(0, r.Screen.MenuHighlight);       // AREA
            Key(r, Keys.OemPeriod);
            Assert.Equal(1, r.Screen.MenuHighlight);       // CAST
            Return(r);                                     // no page
            Assert.Null(r.Runner.Pending);
            Assert.False(r.Runner.Busy);
            Assert.Equal(1, r.Screen.MenuHighlight);
            Key(r, Keys.OemPeriod);
            Assert.Equal(2, r.Screen.MenuHighlight);       // VIEW
            Key(r, Keys.OemComma);
            Key(r, Keys.OemComma);
            Assert.Equal(0, r.Screen.MenuHighlight);
            Return(r);                                     // AREA lit: no map
            Assert.False(r.Screen.ShowingAreaMap);
            Key(r, Keys.OemComma);                         // wraps to LOOK
            Assert.Equal(5, r.Screen.MenuHighlight);
            Return(r);
            Assert.Equal(5, r.Screen.MenuHighlight);
            Assert.Null(r.Runner.Pending);
            Assert.False(r.Runner.Busy);
            Assert.Equal(line, ExploreScreen.StatusLine(r.Game, false)); // the clock stands
            Key(r, Keys.OemPeriod);                        // and wraps on to AREA
            Assert.Equal(0, r.Screen.MenuHighlight);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }
}

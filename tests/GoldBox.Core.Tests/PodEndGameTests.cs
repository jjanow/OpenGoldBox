using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness's end game (docs/re/pod-end-game.md): CONTROL.EXE's loop (PoD ctl:0038) and GAME.EXE's start on
/// its first parameter (PoD root:0106). DOSBox-X (s176): <c>GAME 1</c> with a <c>SAVGAMZ.PTY</c> in the folder went
/// straight to the party's area with no title, question or start menu, and erased the .PTY and every member file it read.
/// </summary>
public class PodEndGameTests
{
    [Fact]
    public void Control_plays_the_intro_then_the_game_and_the_ending_on_exit_code_17h() // PoD ctl:0038
    {
        var c = new PodControl();
        Assert.Equal(PodControlStep.Intro, c.Step);
        c.VaceDone();
        Assert.Equal((PodControlStep.Game, "0"), (c.Step, c.GameArgument));
        c.GameExited(0x17);
        Assert.Equal(PodControlStep.Ending, c.Step);
        c.VaceDone();
        Assert.Equal((PodControlStep.Game, "1"), (c.Step, c.GameArgument));
        c.GameExited(0x17); // a second ending, same as the first
        c.VaceDone();
        Assert.Equal((PodControlStep.Game, "1"), (c.Step, c.GameArgument));
        c.GameExited(0);
        Assert.Equal(PodControlStep.Quit, c.Step);
    }

    [Theory] // PoD tpov_0040:1f1f, root:6700
    [InlineData(1, 0x17)]
    [InlineData(2, 0)]
    public void Program_1_and_2_quit_with_17h_and_0(int id, int code) => Assert.Equal(code, PodControl.ProgramExitCode(id));

    [Fact]
    public void Program_0_and_9_do_not_quit() // PoD tpov_0040:1f1f
    {
        Assert.Null(PodControl.ProgramExitCode(0));
        Assert.Null(PodControl.ProgramExitCode(9));
    }

    [Theory] // PoD root:0117..0130: ParamStr(1) against the constant "1" at root:0000
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("10", false)]
    public void Game_continues_after_the_ending_only_on_the_argument_1(string? arg, bool cont) =>
        Assert.Equal(cont, PodGameStart.FromArgument(arg).ContinueAfterEnding);
}

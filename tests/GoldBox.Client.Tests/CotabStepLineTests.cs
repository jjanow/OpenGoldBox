using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's step that vector 0 cancels (docs/automap.md "Curse's stitched areas", s171): the rule kept here is that the
/// step is skipped (<c>AreaLoop.StepSkipped</c>) and the party stands where the vector put it. The program's step
/// <c>tpov_0099:0b80</c> calls the line's draw <c>tpov_00ed:2b66</c> only inside its <c>$7EC9 &lt; 255</c> branch, so its
/// line stays as last drawn; the shell does not keep that stale line (decided s210) and shows the real square. Test save L (tests/fixtures-private/cotab/stitched, from the shipped save A:
/// <c>cotab_test_save.py … --script 1 --pos 7,13,2 --code 0x9D00=09000901 --code 0x9D04=4bc00900 --code
/// 0x9D08=ff01c97e --code 0x9D0C=00 --vector 0=0x9D00</c>; vector 0 = SAVE #9, [$C04B]; SAVE #255, [$7EC9]; EXIT).
/// DOSBox-X s171 (EGA, Xvfb), keys Up, Right, Up: "7,13 E", "7,13 E" (the party is on 9,13 now), "9,13 S", "9,13 S"
/// (the program's lines; the shell shows "9,13 E", "9,13 S", "9,13 S").
/// </summary>
public class CotabStepLineTests
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static string? Save(char slot = 'L')
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "stitched", $"SAVGAM{slot}.DAT");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "stitched")]
    public void A_step_cancelled_by_vector_0_is_skipped_and_shows_the_real_square() => Walk('L');

    /// <summary>
    /// Save M: the same with CALL $2E10 between the two SAVEs (code at $9DD0, past script 1's end), as the real door
    /// moves do: $2E10 draws the line itself (DOSBox-X s171: "9,13 E" after the Up), then the script's sign event at
    /// 9,13 waits on its HMENU with the line kept.
    /// </summary>
    [CotabStartMenuFlowTests.CotabFixtureFact("cotab", "stitched")]
    public void A_cancelled_step_whose_vector_redraws_shows_the_line_drawn_by_the_redraw() => Walk('M');

    private static void Walk(char slot)
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        try
        {
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory)
                { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
            var who = new PorPlayer(player, player, player, player, QuickFight: true,
                ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir), faithful: true));
            runner.Start(() => game = PorGame.FromCotabSave(content, art, Save(slot)!, who, 1, g => game = g));
            var input = new ActionInput(InputBindings.Defaults());
            ExploreScreen? shown = null;
            void Wait()
            {
                for (int guard = 0; (runner.Busy || runner.Pending is not null) && guard < 2000; guard++)
                {
                    Thread.Sleep(2);
                    input.Update(default, default, default, TimeSpan.Zero, _ => null);
                    shown?.Update(input);
                }
            }
            Wait();
            Assert.Null(runner.Fault);
            var screen = shown = new ExploreScreen(game!, player, runner, new NoHost());
            void Press(GameAction a)
            {
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                input.Inject(a);
                screen.Update(input);
                Wait();
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                screen.Update(input);
            }
            for (int i = 0; i < 3; i++)
            {
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                screen.Update(input);
            }
            Assert.StartsWith("7,13 E ", screen.ShownStatusLine());
            Press(GameAction.Forward);
            Assert.Equal((9, 13), (game!.Memory.Position.X, game.Memory.Position.Y));
            if (slot == 'M')
            {
                Assert.StartsWith("9,13 E ", screen.ShownStatusLine()); // drawn by CALL $2E10 inside vector 0
                return;
            }
            Assert.True(game.Loop.StepSkipped);
            Assert.Equal(1, game.Vm.CurrentScript);
            Assert.StartsWith("9,13 E ", screen.ShownStatusLine());     // the shell: the party's real square (s210)
            Press(GameAction.TurnRight);
            Assert.StartsWith("9,13 S ", screen.ShownStatusLine());
            Press(GameAction.Forward);
            Assert.StartsWith("9,13 S ", screen.ShownStatusLine());
        }
        finally
        {
            runner.Dispose();
        }
    }
}

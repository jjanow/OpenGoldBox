using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's step that vector 0 cancels (docs/automap.md "Stitched areas"): block 32's door move at 12,0 N writes the
/// square, redraws (CALL $2DCB, the old pair) and cancels the step; the pair is counted after that. The rule kept here:
/// the step is skipped (<c>AreaLoop.StepSkipped</c>) and the party stands on the counted square. The program draws no
/// line after it (tpov_00d6:0c3b draws only when $7EC9 &lt; 255; DOSBox-X s169 from save J: "1,13 N" stays shown); the
/// shell does not keep that stale line (decided s210) and shows the real square. Needs GOLDBOX_SOTSB_DIR and the private
/// saves-stitch fixtures.
/// </summary>
public class SotsbStepLineTests
{
    private static string? Saves(string folder = "saves-stitch")
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "dosbox-v1.3", folder);
            if (File.Exists(Path.Combine(p, "SAVGAMH.DAT")) || File.Exists(Path.Combine(p, "SAVGAMJ.DAT")))
                return p;
        }
        return null;
    }

    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class DataFactAttribute : FactAttribute
    {
        public DataFactAttribute()
        {
            if (Dir() is null || Saves() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR and tests/fixtures-private/sotsb/dosbox-v1.3/saves-stitch";
        }
    }

    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    [DataFact]
    public void Block_32_entered_from_block_80_keeps_the_entrys_line_until_the_next_step()
    {
        // saves-stitch3 H: block 80 at 1,11 W ($4C05 = 1). Up: NEWECL 32, entry 12's init draws "83,9 W", the switch
        // pass counts 82,9 and shows the frost door's text; DOSBox-X s190 keeps "83,9 W" after the text is answered,
        // then "81,9 W" after the next step (trace_stitch_32from80).
        if (Saves("saves-stitch3") is not { } saves)
            return;
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        try
        {
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory)
                { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            runner.Start(() => game = PorGame.FromSotsbSave(content, art, Path.Combine(saves, "SAVGAMH.DAT"), who, 1,
                g => game = g));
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
            Assert.StartsWith("50,50 W ", screen.ShownStatusLine());
            Press(GameAction.Forward);
            var seen = new List<string> { $"{runner.Busy} {runner.Pending is not null} {player.DrawnPositionLine} | {screen.ShownStatusLine()}" };
            for (int i = 0; i < 5 && (runner.Busy || runner.Pending is not null); i++)
            {
                Press(GameAction.Confirm); // the door's text
                seen.Add($"{runner.Busy} {runner.Pending is not null} {player.DrawnPositionLine} | {screen.ShownStatusLine()}");
            }
            Assert.Equal(32, game!.Vm.CurrentScript);
            Assert.Equal(82, game.Memory.Read(0x4CFD) & 0xFF);
            Assert.True(screen.ShownStatusLine().StartsWith("83,9 W ", StringComparison.Ordinal), string.Join(" || ", seen));
            Press(GameAction.Forward);
            Assert.StartsWith("81,9 W ", screen.ShownStatusLine());
        }
        finally
        {
            runner.Dispose();
        }
    }

    [DataFact]
    public void A_door_move_skips_the_step_and_shows_the_counted_square()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        try
        {
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory)
                { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            runner.Start(() => game = PorGame.FromSotsbSave(content, art, Path.Combine(Saves()!, "SAVGAMJ.DAT"), who, 1,
                g => game = g));
            var input = new ActionInput(InputBindings.Defaults());
            ExploreScreen? shown = null;
            void Wait()
            {
                for (int guard = 0; (runner.Busy || runner.Pending is not null) && guard < 2000; guard++)
                {
                    Thread.Sleep(2);
                    input.Update(default, default, default, TimeSpan.Zero, _ => null);
                    shown?.Update(input); // the step's delays are the screen's to finish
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
            Assert.StartsWith("0,15 E ", screen.ShownStatusLine());
            var seen = new List<string>();
            foreach (var a in new[] { GameAction.TurnLeft, GameAction.Forward, GameAction.Forward, GameAction.TurnRight,
                         GameAction.Forward, GameAction.TurnLeft })
            {
                Press(a);
                seen.Add(screen.ShownStatusLine());
            }
            Assert.True(seen[^1].StartsWith("1,13 N ", StringComparison.Ordinal), string.Join(" | ", seen));
            Press(GameAction.Forward);                                     // the door move (event 28 at 12,0 N)
            Assert.True(game!.Loop.StepSkipped);
            Assert.Equal((1, 12), (game.Memory.Read(0x4CFD) & 0xFF, game.Memory.Read(0x4CFE) & 0xFF)); // counted after
            Assert.Equal(32, game.Vm.CurrentScript);
            Assert.StartsWith("1,12 N ", screen.ShownStatusLine());     // the shell: the party's real square (s210)
            Press(GameAction.Forward);
            Assert.StartsWith("1,11 N ", screen.ShownStatusLine());
        }
        finally
        {
            runner.Dispose();
        }
    }
}

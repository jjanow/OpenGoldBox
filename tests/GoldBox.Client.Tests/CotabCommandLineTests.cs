using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// Return and ',' / '.' on Curse's 3D command line (<c>tpov_0099:08df</c> through the menu routine
/// <c>tpov_0104:03d8</c>; DOSBox-X s121, save A after its opening): Return runs the lit word, ',' / '.' move it.
/// </summary>
public class CotabCommandLineTests
{
    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ActionInput Input);

    private static Rig Start()
    {
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR")!;
        var content = new CotabGameDirectory(dir);
        var art = PorViewArt.Load(content);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(dir)));
        runner.Start(() => game = PorGame.FromCotabSave(content, art, Path.Combine(dir, "SAVGAMA.DAT"), who, 1, g => game = g));
        Assert.Null(runner.Fault);
        var input = new ActionInput(InputBindings.Defaults());
        var screen = new ExploreScreen(game!, player, runner, new NoHost(), highlight: new MenuHighlight());
        var r = new Rig(screen, game!, runner, input);
        // the opening's pages (Return each), until the command line waits
        for (int guard = 0; (runner.Pending is not null || runner.Busy) && guard < 400; guard++)
        {
            if (runner.Pending is null or DelayRequest)
            {
                Thread.Sleep(5);
                Idle(r);
            }
            else
                Press(r, GameAction.Confirm);
        }
        Assert.Null(runner.Pending);
        Assert.False(runner.Busy);
        Idle(r);
        return r;
    }

    private static void Idle(Rig r)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
    }

    private static void Press(Rig r, GameAction a)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Input.Inject(a);
        r.Screen.Update(r.Input);
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void Return_runs_the_lit_word_and_comma_and_full_stop_move_it()
    {
        var r = Start();
        try
        {
            Assert.Equal(0, r.Screen.MenuHighlight);       // AREA
            Assert.False(r.Screen.ShowingAreaMap);
            Press(r, GameAction.Confirm);                  // Return: the lit word's letter, A
            Assert.True(r.Screen.ShowingAreaMap);
            Press(r, GameAction.Confirm);
            Assert.False(r.Screen.ShowingAreaMap);

            Key(r, Keys.OemPeriod);                        // '.': CAST lit, nothing runs
            Assert.Equal(1, r.Screen.MenuHighlight);
            Assert.Null(r.Runner.Pending);
            Key(r, Keys.OemComma);
            Assert.Equal(0, r.Screen.MenuHighlight);
            Key(r, Keys.OemComma);                         // wraps to the last word
            Assert.Equal(5, r.Screen.MenuHighlight);       // LOOK
            Key(r, Keys.OemPeriod);
            Assert.Equal(0, r.Screen.MenuHighlight);

            Key(r, Keys.OemPeriod);
            Key(r, Keys.OemPeriod);                        // VIEW
            Press(r, GameAction.Confirm);                  // Return: V, the View page
            Assert.IsType<ListRequest>(r.Runner.Pending);
            Press(r, GameAction.Cancel);
            Assert.Null(r.Runner.Pending);
            Assert.Equal(0, r.Screen.MenuHighlight);       // DS:72AE := 1 before View (tpov_0099:08df)
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>The "no area map" cell is Curse's $4BFB (globals word 0x1F6; PoR's is $49FB): the position line
    /// <c>tpov_00ed:2b66</c> leaves "x,y " out and A (<c>tpov_0099:08df</c>) shows no map. DOSBox-X s121: script 49
    /// (SAVE 1 → $4BFB at $8028) shows "S 03:00" where the Client showed "3,0 S 03:00".</summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_no_area_map_cell_hides_the_coordinates_and_the_map()
    {
        var r = Start();
        try
        {
            Assert.StartsWith("7,13 ", ExploreScreen.StatusLine(r.Game, false));
            Assert.True(r.Game.Loop.AreaMapAllowed);
            r.Game.Memory.Write(0x4BFB, 1);
            Assert.False(r.Game.Loop.AreaMapAllowed);
            Assert.Matches("^[NESW] [0-9]{2}:[0-9]{2}$", ExploreScreen.StatusLine(r.Game, false));
            Press(r, GameAction.Confirm);                  // AREA: the message, no map
            for (int guard = 0; (r.Runner.Pending is not null || r.Runner.Busy) && guard < 400; guard++)
            {
                Thread.Sleep(5);
                Idle(r);
            }
            Assert.False(r.Screen.ShowingAreaMap);
            r.Game.Memory.Write(0x49FB, 1);                // PoR's cell is not Curse's
            r.Game.Memory.Write(0x4BFB, 0);
            Assert.True(r.Game.Loop.AreaMapAllowed);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }
}

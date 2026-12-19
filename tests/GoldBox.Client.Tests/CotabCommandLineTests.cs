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

    internal sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ActionInput Input, ClientPlayer Player);

    internal static Rig Start()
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
        var r = new Rig(screen, game!, runner, input, player);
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

    internal static void Idle(Rig r)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
    }

    internal static void Press(Rig r, GameAction a)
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

    /// <summary>
    /// A game started straight from a slot (<c>--save</c>): Curse's start menu, which Begin goes through after any
    /// Load, leaves the menu cell on the first entry, so the command line opens on AREA whatever the slot's place among
    /// the saves (DOSBox-X s121 / s122, slot D of A–D and of A, D). PoR's Load enters the game from the load menu and
    /// keeps the slot's place.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void A_save_start_on_curse_opens_on_the_first_word()
    {
        var r = Start();
        try
        {
            var folder = Directory.CreateTempSubdirectory("goldbox-savestart");
            foreach (char c in "ABCD")
                File.WriteAllBytes(Path.Combine(folder.FullName, $"SAVGAM{c}.DAT"), []);
            Assert.Equal(3, ExploreScreen.LoadMenuIndex(folder.FullName, 'D')); // the load menu's own place
            Assert.Equal(0, ExploreScreen.SaveStartIndex(r.Game, 'D'));
            Assert.Equal(0, ExploreScreen.SaveStartIndex(r.Game, 'J'));
            folder.Delete(true);
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// Curse's camp from a save, and a rest interrupted at its first tick (the cells $7ED2 = 1, $7ED3 = 100 written
    /// while the camp menu waits, as save B's camp vector does in DOSBox-X s121): the camp routine
    /// <c>tpov_003c:3094</c> runs the interface redraw <c>tpov_00ed:2a29</c> before vector 3, so the position line
    /// loses CAMPING, row 24 is cleared (the rest-time menu does not stay under the script's text) and the camp's
    /// picture is no longer the one on screen. Keys: Encamp, R, H, A (00:01:00), R.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void An_interrupted_rest_redraws_the_interface_before_vector_3()
    {
        var r = Start();
        try
        {
            Press(r, GameAction.Encamp);
            Settle(r);
            Assert.True(r.Player.CampingLine);
            Assert.EndsWith("CAMPING", ExploreScreen.StatusLine(r.Game, r.Player.CampingLine));
            var (safe, percent) = CampRest.InterruptCells(r.Game.Memory);
            r.Game.Memory.Write(safe, 2); // a roll every second tick: 1 would leave REST off the line (step 18e)
            r.Game.Memory.Write(percent, 100);
            int clears = r.Player.BottomRowClears;
            ushort minutesBefore = Clock(r);
            Key(r, Keys.R);                                // Rest: the rest-time menu
            Settle(r);
            Key(r, Keys.H);                                // Hours
            Settle(r);
            Key(r, Keys.A);                                // Add: 00:01:00
            Settle(r);
            Key(r, Keys.R);                                // Rest: interrupted at the second tick
            for (int guard = 0; r.Player.BottomRowClears == clears && guard < 2000; guard++)
            {
                Thread.Sleep(5);
                Idle(r);
            }
            Assert.True(r.Player.BottomRowClears > clears, "the redraw after the interruption clears row 24");
            Settle(r);
            Assert.False(r.Player.CampingLine);
            Assert.DoesNotContain("CAMPING", ExploreScreen.StatusLine(r.Game, r.Player.CampingLine));
            Assert.InRange(Clock(r) - minutesBefore, 0, 59); // the hour was not rested
        }
        finally
        {
            r.Runner.Dispose();
        }
    }

    /// <summary>The clock in minutes (the position line's "hh:mm").</summary>
    private static ushort Clock(Rig r)
    {
        string line = ExploreScreen.StatusLine(r.Game, false);
        int at = line.IndexOf(':');
        return (ushort)(int.Parse(line.AsSpan(at - 2, 2)) * 60 + int.Parse(line.AsSpan(at + 1, 2)));
    }

    /// <summary>Updates until a request waits for the player (holds and typing run out).</summary>
    internal static void Settle(Rig r)
    {
        for (int guard = 0; (r.Runner.Pending is null or DelayRequest) && r.Runner.Busy && guard < 2000; guard++)
        {
            Thread.Sleep(5);
            Idle(r);
        }
    }
}

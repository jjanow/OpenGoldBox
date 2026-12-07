using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoR's script switch 0x3EFA runs the new script's vector 4 before its view redraw (0x3FF5), as Curse's: the window
/// keeps the old script's view under vector 4's texts. No shipped PoR script prints and waits there before a CALL
/// $2C90, so the rig is <c>por_test_saves.py</c>'s entry-page save (DOSBox-X s124): save A (the Slums, 15,4 W), one
/// step on runs NEWECL 98, a script whose vector 4 is LOADFILES 9, LOADPIECES 1 / 9 / 23 and a one-word HMENU.
/// DOSBox-X: 0 pixels of the view box change until the menu's key, 2955 after it.
/// </summary>
public class PorScriptSwitchViewTests
{
    private const int ViewX = 24, ViewY = 24, Size = 88;
    private const byte TestScript = 98;
    private const byte OverlandScript = 26;

    /// <summary>The game's scripts plus the test script (a whole block: 2-byte prefix, vectors, EXIT at $991F, code at $9920).</summary>
    private sealed class WithTestScript(IEclScriptSource inner) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script)
        {
            if (script == OverlandScript)
            {
                // por_test_saves.py's overland-page block: vector 4 = SAVE #0, [$49E6]; vector 0 = HMENU "WAIT".
                var o = new List<byte> { 0, 0 };
                for (int k = 0; k < 5; k++)
                    o.AddRange([0x01, 0x01, (byte)(k == 4 ? 0x20 : k == 0 ? 0x27 : 0x1F), 0x99]);
                o.AddRange(new byte[0x1F - 0x14]);
                o.Add(0x00);                                                           // $991F EXIT
                o.AddRange([0x09, 0x00, 0x00, 0x01, 0xE6, 0x49, 0x00]);                // $9920 SAVE #0, [$49E6]; EXIT
                o.AddRange([0x2B, 0x01, 0x82, 0x6E, 0x00, 1, 0x80, 3, 0x5C, 0x12, 0x54, 0x00]); // $9927 HMENU; EXIT
                return [.. o];
            }
            if (script != TestScript)
                return inner.LoadBlock(disk, script);
            var b = new List<byte> { 0, 0 };
            for (int k = 0; k < 5; k++)
                b.AddRange([0x01, 0x01, (byte)(k == 4 ? 0x20 : 0x1F), 0x99]);
            b.AddRange(new byte[0x1F - 0x14]);
            b.Add(0x00);                                              // $991F EXIT
            b.AddRange([0x21, 0x00, 9, 0x00, 2, 0x00, 255]);          // LOADFILES #9, #2, #255
            b.AddRange([0x37, 0x00, 1, 0x00, 9, 0x00, 23]);           // LOADPIECES #1, #9, #23
            b.AddRange([0x2B, 0x01, 0x82, 0x6E, 0x00, 1, 0x80, 3, 0x5C, 0x12, 0x54]); // HMENU [$6E82], #1, "WAIT"
            b.Add(0x00);
            return [.. b];
        }
    }

    private static byte[] View(ExploreScreen screen, ActionInput input)
    {
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        var v = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                v[y * Size + x] = f[ViewX + x, ViewY + y];
        return v;
    }

    private static int Apart(byte[] a, byte[] b)
    {
        int n = 0;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i])
                n++;
        return n;
    }

    internal sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ClientPlayer Player, ActionInput Input);

    /// <summary>Save A (the Slums, 15,4 W) at its command line, or null without the player's files.</summary>
    internal static Rig? Start()
    {
        if (TestRig.PorDir() is not { } porDir)
            return null;
        var dir = new PorGameDirectory(porDir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory);
        player.Resources = ClientResources.Load(dir);
        player.Game = () => game;
        var who = new PorPlayer(player, player, player, player, Qol: player.Qol);
        var art = PorViewArt.Load(dir);
        game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!, who, 7, started: g => game = g);
        var clientArt = new ClientArt(dir, game.Art, new ScreenPalette(), PorArtChoice.Dos);
        var screen = new ExploreScreen(game, player, runner, new TestRig.NoHost(), 'A', clientArt);
        return new Rig(screen, game, runner, player, new ActionInput(InputBindings.Defaults()));
    }

    [PorFact]
    public void The_old_view_stays_under_a_new_scripts_vector_4_until_its_redraw()
    {
        var r = Start()!;
        var (screen, game, runner, player, input) = r;
        void Wait()
        {
            for (int guard = 0; guard < 4000 && runner.Busy && runner.Pending is null or DelayRequest; guard++)
            {
                Thread.Sleep(5);
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                screen.Update(input);
            }
        }
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
            Wait();
        }
        try
        {
            var old = View(screen, input);
            game.Vm.Scripts = new WithTestScript(game.Vm.Scripts!);
            ushort step = game.Vm.Vectors[0];
            byte[] code = [0x20, 0x00, TestScript, 0x00];             // NEWECL #98; EXIT
            for (int i = 0; i < code.Length; i++)
                game.Memory.Write((ushort)(step + i), code[i]);
            Press(GameAction.Forward);
            Assert.Null(runner.Fault);
            Assert.Equal(TestScript, game.Vm.CurrentScript);
            Assert.IsType<ChoiceRequest>(runner.Pending);             // vector 4's menu waits; no redraw yet
            Assert.True(player.ViewHeld);
            Assert.Equal(0, Apart(old, View(screen, input)));
            Press(GameAction.Confirm);                                // the switch's redraw: the new map and wall sets
            Assert.False(player.ViewHeld);
            Assert.Equal(2955, Apart(old, View(screen, input)));
        }
        finally
        {
            runner.Dispose();
        }
    }

    /// <summary>
    /// A switch whose rule draws no view (0x3FD2–0x3FF5: view mode 1 → 2–4, here a block 26 whose vector 4 stores
    /// $49E6 = 0): the old script's 3D view stays in the window through the new script's vectors 0 and 1, until the
    /// overland command routine draws its screen (START 0x36FE). DOSBox-X s125 (<c>por_test_saves.py DIR
    /// B=overland-page</c>): 0 pixels of the view box change under vector 0's page, 6655 after its key (the tiles).
    /// The Client drew the tiles under the page.
    /// </summary>
    [PorFact]
    public void The_old_view_stays_through_a_switch_to_the_overland_until_its_command_line()
    {
        var r = Start()!;
        var (screen, game, runner, player, input) = r;
        void Wait()
        {
            for (int guard = 0; guard < 4000 && runner.Busy && runner.Pending is null or DelayRequest; guard++)
            {
                Thread.Sleep(5);
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                screen.Update(input);
            }
        }
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
            Wait();
        }
        try
        {
            var old = View(screen, input);
            game.Vm.Scripts = new WithTestScript(game.Vm.Scripts!);
            ushort step = game.Vm.Vectors[0];
            byte[] code = [0x20, 0x00, OverlandScript, 0x00];         // NEWECL #26; EXIT
            for (int i = 0; i < code.Length; i++)
                game.Memory.Write((ushort)(step + i), code[i]);
            Press(GameAction.Forward);
            Assert.Null(runner.Fault);
            Assert.Equal(OverlandScript, game.Vm.CurrentScript);
            Assert.IsType<ChoiceRequest>(runner.Pending);             // vector 0's menu; the switch drew no view
            Assert.Equal(3, game.Memory.ViewMode);
            Assert.True(player.ViewHeld);
            Assert.Equal(0, Apart(old, View(screen, input)));
            Press(GameAction.Confirm);                                // the switch ends: the overland's screen
            Assert.False(player.ViewHeld);
            Assert.Equal(6655, Apart(old, View(screen, input)));
        }
        finally
        {
            runner.Dispose();
        }
    }

    /// <summary>
    /// CALL $C01E (0x8EAE) moves the party and draws nothing: the window keeps the old square's view until the area
    /// loop's redraw after the vector. DOSBox-X s130 (<c>por_test_saves.py DIR C=step-call</c>: save A at 15,4 W, the
    /// step's vector 0 is CALL $C01E, PRINTCLR and a one-word HMENU): 0 pixels of the view box change under the menu
    /// (the position line still reads 15,4), 1936 after its key (the step from 14,4 is refused by the wall; the redraw
    /// draws 14,4). The Client had drawn the new square at the call.
    /// </summary>
    [PorFact]
    public void The_view_stays_after_a_scripts_step_until_the_area_loops_redraw()
    {
        var r = Start()!;
        var (screen, game, runner, player, input) = r;
        void Wait()
        {
            for (int guard = 0; guard < 4000 && runner.Busy && runner.Pending is null or DelayRequest; guard++)
            {
                Thread.Sleep(5);
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
                screen.Update(input);
            }
        }
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
            Wait();
        }
        try
        {
            var old = View(screen, input);
            ushort step = game.Vm.Vectors[0];
            byte[] code = [0x2D, 0x01, 0x1E, 0xC0,                                 // CALL $C01E
                0x2B, 0x01, 0x82, 0x6E, 0x00, 1, 0x80, 3, 0x5C, 0x12, 0x54, 0x00]; // HMENU [$6E82], #1, "WAIT"; EXIT
            for (int i = 0; i < code.Length; i++)
                game.Memory.Write((ushort)(step + i), code[i]);
            Press(GameAction.Forward);
            Assert.Null(runner.Fault);
            Assert.IsType<ChoiceRequest>(runner.Pending);
            Assert.Equal((14, 4), (game.Memory.Position.X, game.Memory.Position.Y));
            Assert.True(player.ViewHeld);
            Assert.Equal(0, Apart(old, View(screen, input)));                 // the old square's view
            Press(GameAction.Confirm);                                        // the area loop's redraw
            Assert.False(player.ViewHeld);
            Assert.Equal(1936, Apart(old, View(screen, input)));
        }
        finally
        {
            runner.Dispose();
        }
    }
}

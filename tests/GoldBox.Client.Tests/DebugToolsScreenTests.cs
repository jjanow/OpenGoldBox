using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The debug tools (phase 6 lane J, docs/debug-tools.md) in the Client, headless: the bindings and the switch, nothing
/// with it off, the hotkeys (monitor by key, pad and middle click; enemies to 1 HP in a fight), the automap's teleport
/// and set event by keys and mouse, and the monitor's listing, watch list and SET. Real-data tests skip without
/// GOLDBOX_POR_DIR. None of them touches the automap's process-wide overlay hook (only Program installs it).
/// </summary>
public class DebugToolsScreenTests
{
    private sealed class Host : IScreenHost
    {
        public List<IScreen> Pushed { get; } = [];
        public int Pops;
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    [Fact]
    public void The_debug_keys_are_ctrl_d_ctrl_w_t_e_f_and_the_pads_guide_y_r3_right_stick()
    {
        var b = InputBindings.Defaults();
        Assert.Equal(["Ctrl+D"], b.Keys(GameAction.DebugMonitor));
        Assert.Equal(["BigButton"], b.Buttons(GameAction.DebugMonitor));
        Assert.Equal(["Ctrl+W"], b.Keys(GameAction.DebugEnemiesOneHp));
        Assert.Equal(["Y"], b.Buttons(GameAction.DebugEnemiesOneHp));
        // The Ctrl keys belong to nothing else; Guide is shared only with the PARTY HUD's page (the monitor wins while
        // DEBUG TOOLS is on, docs/debug-tools.md).
        Assert.Equal([GameAction.PartyInfo, GameAction.DebugMonitor], b.ActionsFor(InputDevice.Gamepad, "BigButton").Order());
        Assert.Equal([GameAction.DebugMonitor], b.ActionsFor(InputDevice.Keyboard, "Ctrl+D"));
        Assert.Equal([GameAction.DebugEnemiesOneHp], b.ActionsFor(InputDevice.Keyboard, "Ctrl+W"));
        // On the automap no action the screen reads shares the debug keys.
        GameAction[] automapReads = [GameAction.Cancel, GameAction.Automap, GameAction.MenuLeft, GameAction.MenuRight,
            GameAction.MenuUp, GameAction.MenuDown, GameAction.NextMember, GameAction.PreviousMember, GameAction.Search,
            GameAction.View, GameAction.Confirm];
        foreach (var a in new[] { GameAction.DebugTeleport, GameAction.DebugSetEvent, GameAction.DebugFacing })
        {
            Assert.All(b.Keys(a), k => Assert.DoesNotContain(b.ActionsFor(InputDevice.Keyboard, k), automapReads.Contains));
            Assert.All(b.Buttons(a), p => Assert.DoesNotContain(b.ActionsFor(InputDevice.Gamepad, p), automapReads.Contains));
        }
        Assert.Equal("GUIDE", PromptLabels.For(b, GameAction.DebugMonitor, InputDevice.Gamepad));
        Assert.Equal("CTRL-D", PromptLabels.For(b, GameAction.DebugMonitor, InputDevice.Keyboard));
    }

    [Fact]
    public void The_debug_group_has_one_row_off_by_default_and_the_flag_switches_it()
    {
        var settings = new ClientSettings();
        bool? applied = null;
        int saves = 0;
        var rows = SettingToggle.DebugGroup(settings, v => applied = v, () => saves++);
        Assert.Equal(["DEBUG TOOLS: OFF"], rows.Select(r => r.Row));
        rows[0].Flip();
        Assert.True(settings.DebugTools);
        Assert.True(applied);
        Assert.Equal(1, saves);
        Assert.All(rows, r => Assert.All(r.Help, h => Assert.True(h.Length <= 37, h)));
        Assert.True(ClientOptions.Parse(["--debug"]).DebugTools);
        Assert.False(ClientOptions.Parse(["--no-debug"]).DebugTools);
        Assert.Null(ClientOptions.Parse([]).DebugTools);
    }

    [Fact]
    public void The_listing_is_drawn_in_the_game_fonts_characters()
    {
        Assert.Equal("COMPARE    (4ABB), #254", EclMonitorScreen.Shown("COMPARE    [$4ABB], #254"));
        Assert.Equal("SAVE       #0010.W, (4A00).W", EclMonitorScreen.Shown("SAVE       #$0010.w, [$4A00].w"));
    }

    // -----------------------------------------------------------------------------------------------------------------
    // Real data
    // -----------------------------------------------------------------------------------------------------------------

    private sealed record Rig(PorGame Game, ScriptRunner Runner, ClientPlayer Player, AutomapSession Automap, DebugSession Debug,
        ClientSettings Settings, Host Host, ActionInput Input, TextFont Font);

    /// <summary>Save A (the Slums, 15,4 W), with the automap on and the debug switch as given.</summary>
    private static Rig Start(bool debug)
    {
        var dir = new PorGameDirectory(TestRig.PorDir()!);
        var settings = new ClientSettings { Automap = true, DebugTools = debug };
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory);
        player.Resources = ClientResources.Load(dir);
        player.Game = () => game;
        var automap = new AutomapSession(settings, player.Qol, () => { });
        var who = new PorPlayer(player, player, player, player, Qol: player.Qol);
        game = PorGame.FromSave(dir, PorViewArt.Load(dir), dir.Find("SAVGAMA.DAT")!, who, 7, started: g => game = g);
        automap.Attach(game);
        var session = new DebugSession(settings, runner, () => game, () => player.FightView, () => { });
        return new Rig(game, runner, player, automap, session, settings, new Host(), new ActionInput(InputBindings.Defaults()),
            game.Art.Font);
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int x, int y, bool right = false)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Hover(x, y);
        if (s.MapClick(new ScreenClick(x, y, right)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    /// <summary>A frame of input for the hotkeys: an action, or a middle click.</summary>
    private static ActionInput Frame(ActionInput input, GameAction? a = null, bool middle = false)
    {
        var mouse = middle ? new MouseState(10, 10, 0, ButtonState.Released, ButtonState.Pressed, ButtonState.Released,
            ButtonState.Released, ButtonState.Released) : default;
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Update(default, default, mouse, TimeSpan.Zero, p => new Point(p.X, p.Y));
        if (a is { } act)
            input.Inject(act);
        return input;
    }

    private static int SquareX(int x) => AutomapScreen.MapX + x * AutomapScreen.Cell + 5;
    private static int SquareY(int y) => AutomapScreen.MapY + y * AutomapScreen.Cell + 5;

    [Fact]
    public void Off_no_hotkey_acts_and_the_automaps_debug_keys_and_rows_do_nothing()
    {
        if (TestRig.PorDir() is null)
            return;
        var r = Start(debug: false);
        var screen = new AutomapScreen(r.Automap, r.Game, r.Font, r.Host) { Debug = r.Debug };
        Assert.False(r.Debug.Hotkey(screen, Frame(r.Input, GameAction.DebugMonitor), r.Host, r.Font));
        Assert.False(r.Debug.Hotkey(screen, Frame(r.Input, middle: true), r.Host, r.Font));
        Assert.Empty(r.Host.Pushed);
        var p = r.Game.Memory.Position;
        var before = (p.X, p.Y, p.Facing, r.Game.Loop.Map!.Event(14, 4));
        Press(screen, r.Input, GameAction.MenuLeft);
        foreach (var a in new[] { GameAction.DebugFacing, GameAction.DebugTeleport, GameAction.DebugSetEvent })
            Press(screen, r.Input, a);
        Assert.False(screen.EnteringEvent);
        Assert.Null(screen.MapClick(new ScreenClick(AutomapScreen.PanelCol * 8 + 4, AutomapScreen.TeleportRow * 8 + 4, false)));
        Assert.Equal(before, (p.X, p.Y, p.Facing, r.Game.Loop.Map!.Event(14, 4)));
        Assert.Equal("", r.Debug.Teleport(r.Game, 1, 1, Facing.North));
    }

    [Fact]
    public void On_the_automap_teleports_to_the_cursor_square_and_facing_with_no_time_and_sets_an_event()
    {
        if (TestRig.PorDir() is null)
            return;
        var r = Start(debug: true);
        var m = r.Game.Memory;
        long minutes = GameClock.TotalMinutes(m);
        var screen = new AutomapScreen(r.Automap, r.Game, r.Font, r.Host) { Debug = r.Debug };
        Assert.Equal(Facing.West, screen.TeleportFacing);
        // Keys: cursor to 11,2, facing W → N, teleport.
        for (int i = 0; i < 4; i++)
            Press(screen, r.Input, GameAction.MenuLeft);
        Press(screen, r.Input, GameAction.MenuUp);
        Press(screen, r.Input, GameAction.MenuUp);
        Press(screen, r.Input, GameAction.DebugFacing);
        Press(screen, r.Input, GameAction.DebugTeleport);
        Assert.Equal((11, 2, Facing.North), (m.Position.X, m.Position.Y, (int)m.Position.Facing));
        Assert.Equal(minutes, GameClock.TotalMinutes(m));
        Assert.Null(r.Runner.Pending);
        Assert.Equal("AT 11,2 N", screen.Notice);
        Assert.True(r.Automap.State.Map(r.Game.Loop.Map!.Id)!.Visited(11, 2)); // the redraw: the automap followed
        // Set event by keys / pad: the grid (pre-filled with the byte), DEL twice, 4 then 2, OK.
        Press(screen, r.Input, GameAction.DebugSetEvent);
        Assert.True(screen.EnteringEvent);
        Press(screen, r.Input, GameAction.Cancel);
        Press(screen, r.Input, GameAction.Cancel);
        for (int i = 0; i < 4; i++)
            Press(screen, r.Input, GameAction.MenuRight);
        Press(screen, r.Input, GameAction.Confirm);   // '4'
        for (int i = 0; i < 2; i++)
            Press(screen, r.Input, GameAction.MenuLeft);
        Press(screen, r.Input, GameAction.Confirm);   // '2'
        Press(screen, r.Input, GameAction.MenuDown);
        Press(screen, r.Input, GameAction.MenuDown);  // OK
        Press(screen, r.Input, GameAction.Confirm);
        Assert.False(screen.EnteringEvent);
        Assert.Equal(0x42, r.Game.Loop.Map!.Event(11, 2));
        Assert.Equal(0x42, m.Position.EventByte); // the party's own square
        // Mouse: a click on TELEPORT, then on a square (the pointer's way to the row does not count).
        Click(screen, r.Input, AutomapScreen.PanelCol * 8 + 4, AutomapScreen.TeleportRow * 8 + 4);
        Assert.Equal("CLICK A SQUARE", screen.Notice);
        Click(screen, r.Input, SquareX(13), SquareY(4));
        Assert.Equal((13, 4), (m.Position.X, (int)m.Position.Y));
        Assert.False(screen.Editing); // the click teleported, it did not open the note
        // Mouse: SET EVENT, a square, then the grid's cells (a right click deletes).
        Click(screen, r.Input, AutomapScreen.PanelCol * 8 + 4, AutomapScreen.SetEventRow * 8 + 4);
        Click(screen, r.Input, SquareX(12), SquareY(4));
        Assert.True(screen.EnteringEvent);
        Click(screen, r.Input, 10, 10, right: true);
        Click(screen, r.Input, 10, 10, right: true);
        var (c7, row7, _) = CharGrid.Cell(EclMonitorScreen.HexDigits, AutomapScreen.GridRow, 7);
        Click(screen, r.Input, c7 * 8 + 2, row7 * 8 + 2);
        var (cOk, rowOk, _) = CharGrid.Cell(EclMonitorScreen.HexDigits, AutomapScreen.GridRow, EclMonitorScreen.HexDigits.Length + 1);
        Click(screen, r.Input, cOk * 8 + 2, rowOk * 8 + 2);
        Assert.Equal(0x07, r.Game.Loop.Map!.Event(12, 4));
        var frame = new IndexedFrame(320, 200);
        screen.Draw(frame, r.Input);
    }

    [Fact]
    public void The_monitor_opens_by_key_and_middle_click_lists_the_script_and_watches_and_sets_cells()
    {
        if (TestRig.PorDir() is null)
            return;
        var r = Start(debug: true);
        var top = new AutomapScreen(r.Automap, r.Game, r.Font, r.Host);
        Assert.True(r.Debug.Hotkey(top, Frame(r.Input, GameAction.DebugMonitor), r.Host, r.Font));
        var monitor = Assert.IsType<EclMonitorScreen>(Assert.Single(r.Host.Pushed));
        Assert.False(r.Debug.Hotkey(monitor, Frame(r.Input, GameAction.DebugMonitor), r.Host, r.Font)); // the monitor's own key
        Assert.True(r.Debug.Hotkey(top, Frame(r.Input, middle: true), r.Host, r.Font));
        Assert.Equal(2, r.Host.Pushed.Count);
        // Outside a fight, Ctrl+W / Y is left to the game.
        Assert.False(r.Debug.Hotkey(top, Frame(r.Input, GameAction.DebugEnemiesOneHp), r.Host, r.Font));
        // The listing at the PC after the load's entry (script 20): the engine's decoder, ecl.py's text.
        var vm = r.Game.Vm;
        int diags = vm.Diagnostics.Count;
        var lines = new EclMonitor().Listing(vm, vm.Pc, 3, 4);
        Assert.Contains(lines, l => l.AtPc);
        Assert.Contains(lines, l => l.Text == "PARTYSTR   [$9808]");
        Assert.Contains(lines, l => l.Text == "COMPARE    [$4ABB], #254");
        Assert.Equal(diags, vm.Diagnostics.Count);
        // WATCH 4A00 (by the grid's keys), then SET 4A00 = 12 (hex).
        Type(monitor, r.Input, EclMonitorScreen.Command.Watch, "4A00");
        Assert.Contains((ushort)0x4A00, r.Debug.Watch);
        Assert.Equal("WATCHING 4A00", monitor.Notice);
        Type(monitor, r.Input, EclMonitorScreen.Command.Set, "4A00");
        Assert.True(monitor.Entering);
        TypeDigits(monitor, r.Input, "12");
        Assert.Equal(0x12, r.Game.Memory.Read(0x4A00));
        Type(monitor, r.Input, EclMonitorScreen.Command.Watch, "4A00");
        Assert.DoesNotContain((ushort)0x4A00, r.Debug.Watch);
        // 1 HP outside a fight: refused; the commands by mouse.
        monitor.Run(EclMonitorScreen.Command.OneHp);
        Assert.Equal("NOT IN A FIGHT", monitor.Notice);
        var frame = new IndexedFrame(320, 200);
        monitor.Draw(frame, r.Input);
        Click(monitor, r.Input, 24 * 8, EclMonitorScreen.CommandRow * 8 + 2); // BACK
        Assert.Equal(1, r.Host.Pops);
    }

    private static void Type(EclMonitorScreen m, ActionInput input, EclMonitorScreen.Command c, string hex)
    {
        m.Run(c);
        TypeDigits(m, input, hex);
    }

    /// <summary>Picks each hex digit on the grid by its cell (a click), then OK.</summary>
    private static void TypeDigits(EclMonitorScreen m, ActionInput input, string hex)
    {
        foreach (char ch in hex)
        {
            var (col, row, _) = CharGrid.Cell(EclMonitorScreen.HexDigits, EclMonitorScreen.WatchRow, EclMonitorScreen.HexDigits.IndexOf(ch));
            Click(m, input, col * 8 + 2, row * 8 + 2);
        }
        var (oc, or, _) = CharGrid.Cell(EclMonitorScreen.HexDigits, EclMonitorScreen.WatchRow, EclMonitorScreen.HexDigits.Length + 1);
        Click(m, input, oc * 8 + 2, or * 8 + 2);
    }

    [Fact]
    public void In_a_fight_ctrl_w_drops_every_enemy_to_1_hp_and_leaves_the_party()
    {
        if (TestRig.PorDir() is null)
            return;
        var r = CombatScreenGameTests.ToFight();
        try
        {
            var settings = new ClientSettings { DebugTools = true };
            var debug = new DebugSession(settings, r.Runner, () => r.Game, () => r.Player.FightView, () => { });
            var fight = r.Player.FightView.Fight!;
            var party = fight.List.Where(c => c[FightRules.Hostile] != 1).Select(c => c[FightRules.Hp]).ToList();
            Assert.Contains(fight.List, c => c[FightRules.Hostile] == 1 && c[FightRules.Hp] > 1);
            var host = new Host();
            Assert.True(debug.Hotkey(r.Screen, Frame(r.Input, GameAction.DebugEnemiesOneHp), host, r.Game.Art.Font));
            Assert.All(fight.List.Where(c => c[FightRules.Hostile] == 1 && c[FightRules.InPlay] != 0), c => Assert.Equal(1, c[FightRules.Hp]));
            Assert.Equal(party, fight.List.Where(c => c[FightRules.Hostile] != 1).Select(c => c[FightRules.Hp]));
            Assert.True(CombatScreenGameTests.AtMainMenu(r)); // the fight still waits on its menu
            settings.DebugTools = false;
            Assert.False(debug.Hotkey(r.Screen, Frame(r.Input, GameAction.DebugEnemiesOneHp), host, r.Game.Art.Font));
        }
        finally
        {
            r.Runner.Dispose();
        }
    }
}

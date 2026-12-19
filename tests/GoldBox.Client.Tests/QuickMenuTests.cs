using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Explore;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>The pad's quick menu (user s77 decision 4, docs/qol-plan.md "Quick menu"): Back tapped is Controls, held the menu.</summary>
public class QuickMenuTests
{
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);

    private static GamePadState PadWith(params Buttons[] b) =>
        new(default, default, new GamePadButtons(b.Aggregate((Buttons)0, (x, y) => x | y)), default);

    private static void Frame(ActionInput i, GamePadState pad, int ms, KeyboardState keys = default) =>
        i.Update(keys, pad, default, ms * Ms, _ => null);

    [Fact]
    public void The_hold_time_is_the_key_repeats_delay()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(400), TapHold.Delay);
        Assert.Equal(ActionInput.RepeatDelay, TapHold.Delay);
    }

    [Fact]
    public void A_tap_is_reported_on_the_release_a_hold_once_until_taken()
    {
        var t = new TapHold();
        Assert.False(t.Update(true, 0 * Ms));
        Assert.False(t.LongPress);
        Assert.False(t.Update(true, 399 * Ms));
        Assert.False(t.LongPress);
        Assert.True(t.Update(false, 400 * Ms));              // let go before the hold: a tap
        Assert.False(t.Update(false, 500 * Ms));             // nothing more

        Assert.False(t.Update(true, 1000 * Ms));
        Assert.False(t.Update(true, 1400 * Ms));
        Assert.True(t.LongPress);                              // held the whole delay
        Assert.True(t.Take());
        Assert.False(t.Take());                                // once
        Assert.False(t.LongPress);
        Assert.False(t.Update(true, 2000 * Ms));
        Assert.False(t.LongPress);                             // still held: not again
        Assert.False(t.Update(false, 2100 * Ms));             // taken: the release does nothing

        Assert.False(t.Update(true, 3000 * Ms));
        Assert.False(t.Update(true, 3500 * Ms));
        Assert.True(t.LongPress);
        Assert.True(t.Update(false, 3600 * Ms));              // held but nobody took it: still a tap
        Assert.False(t.Take());
    }

    [Fact]
    public void Back_tapped_presses_controls_on_the_release_and_f1_on_the_press()
    {
        var i = new ActionInput(InputBindings.Defaults());
        Frame(i, PadWith(Buttons.Back), 0);
        Assert.False(i.Pressed(GameAction.Controls));          // nothing on the press
        Assert.Null(i.NewInput);
        Assert.Equal(InputDevice.Gamepad, i.LastDevice);
        Frame(i, PadWith(Buttons.Back), 200);
        Assert.False(i.Pressed(GameAction.Controls));
        Assert.False(i.ControlsHeld);
        Frame(i, default, 250);
        Assert.True(i.Pressed(GameAction.Controls));           // the tap
        Assert.Equal((InputDevice.Gamepad, "Back"), i.NewInput);
        Frame(i, default, 300);
        Assert.False(i.Pressed(GameAction.Controls));

        Frame(i, default, 400, new KeyboardState(Keys.F1));
        Assert.True(i.Pressed(GameAction.Controls));           // the keyboard as before
    }

    [Fact]
    public void Back_held_is_offered_until_taken_and_the_release_then_does_nothing()
    {
        var i = new ActionInput(InputBindings.Defaults());
        Frame(i, PadWith(Buttons.Back), 0);
        Frame(i, PadWith(Buttons.Back), 399);
        Assert.False(i.ControlsHeld);
        Frame(i, PadWith(Buttons.Back), 400);
        Assert.True(i.ControlsHeld);
        Assert.False(i.Pressed(GameAction.Controls));
        i.Swallow();                                           // a screen pushed meanwhile keeps the hold
        Assert.True(i.TakeControlsHold());
        Frame(i, PadWith(Buttons.Back), 600);
        Assert.False(i.ControlsHeld);
        Frame(i, default, 700);
        Assert.False(i.Pressed(GameAction.Controls));
        Assert.Null(i.NewInput);

        // Not taken (a screen with no quick menu): the release is the tap, late.
        Frame(i, PadWith(Buttons.Back), 1000);
        Frame(i, PadWith(Buttons.Back), 1600);
        Assert.True(i.ControlsHeld);
        Frame(i, default, 1700);
        Assert.True(i.Pressed(GameAction.Controls));
    }

    [Fact]
    public void The_rule_follows_the_controls_binding()
    {
        var b = InputBindings.Defaults();
        b.Rebind(GameAction.Controls, InputDevice.Gamepad, "Start");
        var i = new ActionInput(b);
        Frame(i, PadWith(Buttons.Back), 0);
        Frame(i, default, 50);
        Assert.False(i.Pressed(GameAction.Controls));          // Back is free now
        Frame(i, PadWith(Buttons.Start), 100);
        Assert.False(i.Pressed(GameAction.Controls));
        Frame(i, default, 150);
        Assert.True(i.Pressed(GameAction.Controls));
    }

    [Fact]
    public void Binding_an_action_to_back_on_the_controls_screen_takes_the_tap_and_stays_there()
    {
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host);
        Press(screen, input, GameAction.Confirm);             // STEP FORWARD: wait for a key or button
        Frame(input, PadWith(Buttons.Back), 1000);
        screen.Update(input);
        Frame(input, PadWith(Buttons.Back), 1100);
        screen.Update(input);
        Frame(input, default, 1200);                          // the release: the tap is the new button
        screen.Update(input);
        Assert.Equal("Back", input.Bindings.Buttons(GameAction.Forward)[0]);
        Assert.DoesNotContain("pop", host.Log);                // the tap's Controls did not close the screen
        Frame(input, default, 1300);
        screen.Update(input);
        Assert.DoesNotContain("pop", host.Log);
    }

    private sealed class Dummy : IScreen
    {
        public GameAction? MapClick(ScreenClick click) => null;
        public void Update(ActionInput input) { }
        public void Draw(IndexedFrame frame, ActionInput input) { }
    }

    private sealed class Host : IScreenHost
    {
        public readonly List<string> Log = [];
        public void Push(IScreen screen) => Log.Add("push " + screen.GetType().Name);
        public void Pop() => Log.Add("pop");
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput i, GameAction a)
    {
        i.Update(default, default, default, TimeSpan.Zero, _ => null);
        i.Inject(a);
        s.Update(i);
    }

    [Fact]
    public void The_menu_skips_greyed_entries_and_opens_after_closing_itself()
    {
        var host = new Host();
        var input = new ActionInput(InputBindings.Defaults());
        var menu = new QuickMenuScreen(new TextFont(new byte[177 * 8]), host,
        [
            new("PARTY PAGE", GameAction.PartyInfo, null),
            new("AUTOMAP", GameAction.Automap, () => new Dummy()),
            new("JOURNAL", GameAction.Journal, null),
            new("DEBUG MONITOR", GameAction.DebugMonitor, () => new Dummy()),
        ]);
        menu.Draw(new IndexedFrame(320, 200), input);
        Assert.Equal(1, menu.Selected);                        // the first that opens
        Press(menu, input, GameAction.MenuDown);
        Assert.Equal(3, menu.Selected);                        // JOURNAL is greyed: skipped
        Press(menu, input, GameAction.MenuDown);
        Assert.Equal(1, menu.Selected);                        // round to the top, over PARTY PAGE
        Press(menu, input, GameAction.MenuUp);
        Assert.Equal(3, menu.Selected);
        Press(menu, input, GameAction.Confirm);
        Assert.Equal(["pop", "push Dummy"], host.Log);

        // The mouse: a click on a greyed row does nothing, on an entry chooses it; a right click closes.
        Assert.Null(menu.MapClick(new ScreenClick(40, 4 * 8 + 3, false)));
        Assert.Equal(GameAction.Confirm, menu.MapClick(new ScreenClick(40, 6 * 8 + 3, false)));
        Assert.Equal(1, menu.Selected);
        menu.Hover(40, 10 * 8 + 1);
        Assert.Equal(3, menu.Selected);
        Assert.Equal(GameAction.Cancel, menu.MapClick(new ScreenClick(40, 50, true)));

        host.Log.Clear();
        Press(menu, input, GameAction.Controls);               // a Back tap closes it
        Press(menu, input, GameAction.Cancel);
        Assert.Equal(["pop", "pop"], host.Log);
        Assert.False(QuickMenuScreen.Any([new("X", GameAction.Automap, null)]));
    }
}

/// <summary>The quick menu over the explore screen on the player's files (save A, the command line).</summary>
public class QuickMenuGameTests
{
    private sealed class StackHost : IScreenHost
    {
        public readonly Stack<IScreen> Screens = new();
        public void Push(IScreen screen) => Screens.Push(screen);
        public void Pop()
        {
            if (Screens.Count > 1)
                Screens.Pop();
        }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed class Dummy : IScreen
    {
        public GameAction? MapClick(ScreenClick click) => null;
        public void Update(ActionInput input) { }
        public void Draw(IndexedFrame frame, ActionInput input) { }
    }

    private sealed record Rig(ExploreScreen Screen, StackHost Host, ActionInput Input, ClientSettings Settings, ScriptRunner Runner)
    {
        /// <summary>Stands for the running module allowing the automap (standard since s207, no setting).</summary>
        public bool AutomapOn { get; set; }
    }

    private static Rig? Start(bool debug)
    {
        if (TestRig.PorDir() is not { } d)
            return null;
        var dir = new PorGameDirectory(d);
        var art = PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory);
        game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!,
            new PorPlayer(player, player, player, player, FightMenu: player.Chooser, QuickFight: true), 1);
        var host = new StackHost();
        var settings = new ClientSettings { PartyHud = false }; // on by default since s207
        Rig? rig = null;
        var g = game;
        var highlight = new MenuHighlight { Index = ExploreScreen.LoadMenuIndex(game.Content.SaveFolder, 'A') };
        var screen = new ExploreScreen(game, player, runner, host, highlight: highlight)
        {
            Info = new InfoPanels(game.Art.Font, host, ClientResources.Load(dir), () => settings.PartyHud)
            {
                Fight = player.FightView,
                Party = () => g.Memory.Party,
            },
            Automap = () => rig!.AutomapOn ? new Dummy() : null,
            AutomapOn = () => rig!.AutomapOn,
            Journal = () => new Dummy(),                         // the journal is standard since s207
            DebugMonitor = () => debug ? new Dummy() : null,
            DebugMonitorOn = () => debug,
        };
        host.Screens.Push(screen);
        return rig = new Rig(screen, host, new ActionInput(InputBindings.Defaults()), settings, runner);
    }

    private static void Frame(Rig r, bool back, int ms)
    {
        var pad = back ? new GamePadState(default, default, new GamePadButtons(Buttons.Back), default) : default;
        r.Input.Update(default, pad, default, TimeSpan.FromMilliseconds(ms), _ => null);
        r.Host.Screens.Peek().Update(r.Input);
    }

    private static void Hold(Rig r, int from)
    {
        Frame(r, true, from);
        Frame(r, true, from + 450);
    }

    [PorFact]
    public void Held_back_opens_the_menu_with_what_opens_here_and_a_tap_stays_controls()
    {
        var r = Start(debug: false)!;
        using var _ = r.Runner;
        // Party HUD and automap off, no debug tools: the journal alone (standard since s207) is on offer.
        Hold(r, 0);
        Assert.Equal(["JOURNAL"], Assert.IsType<QuickMenuScreen>(r.Host.Screens.Peek()).Entries
            .Where(e => e.Open is not null).Select(e => e.Label));
        Frame(r, false, 500);
        r.Host.Pop();

        r.AutomapOn = r.Settings.PartyHud = true;
        Frame(r, true, 1000);
        Frame(r, false, 1100);                                  // a tap
        Assert.IsType<ControlsScreen>(r.Host.Screens.Peek());
        r.Host.Pop();

        Hold(r, 2000);
        var menu = Assert.IsType<QuickMenuScreen>(r.Host.Screens.Peek());
        Assert.Equal(["PARTY PAGE", "AUTOMAP", "JOURNAL"], menu.Entries.Select(e => e.Label));
        Assert.All(menu.Entries, e => Assert.NotNull(e.Open));
        Frame(r, false, 2500);                                  // the release after the hold does nothing
        Assert.Same(menu, r.Host.Screens.Peek());

        // A: the party page (the menu closes first, so backing out of it is the game again).
        r.Input.Update(default, new GamePadState(default, default, new GamePadButtons(Buttons.A), default), default,
            TimeSpan.FromMilliseconds(2600), _ => null);
        menu.Update(r.Input);
        Assert.IsType<PartyHudScreen>(r.Host.Screens.Peek());
        r.Host.Pop();
        Assert.Same(r.Screen, r.Host.Screens.Peek());

        // The automap off: greyed, and the menu starts on the next entry that opens.
        r.AutomapOn = false;
        r.Settings.PartyHud = false;
        Hold(r, 3000);
        menu = Assert.IsType<QuickMenuScreen>(r.Host.Screens.Peek());
        Assert.Null(menu.Entries[0].Open);
        Assert.Null(menu.Entries[1].Open);
        Assert.Equal(2, menu.Selected);
    }

    [PorFact]
    public void The_debug_monitor_is_listed_only_with_debug_tools_on()
    {
        var r = Start(debug: true)!;
        using var _ = r.Runner;
        var entries = r.Screen.QuickMenuEntries();
        Assert.Equal("DEBUG MONITOR", entries[^1].Label);
        Assert.NotNull(entries[^1].Open);
        Assert.True(QuickMenuScreen.Any(entries));              // the monitor alone is enough to open the menu
        Hold(r, 0);
        Assert.IsType<QuickMenuScreen>(r.Host.Screens.Peek());
    }
}

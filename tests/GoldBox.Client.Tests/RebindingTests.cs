using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The controls screen's rebinding (lane I): set the first key or button, add more (right, or a click on the key / pad
/// column), drop the extras (left), and a note when the new binding is another action's on the same screen.
/// </summary>
public class RebindingTests
{
    private sealed class Host : IScreenHost
    {
        public int Saves;
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() => Saves++;
    }

    private static void Frame(IScreen s, ActionInput i, Keys k = Keys.None, GameAction? a = null, ScreenClick? click = null)
    {
        i.Update(k == Keys.None ? default : new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        if (a is { } act)
            i.Inject(act);
        if (click is { } c && s.MapClick(c) is { } ca)
            i.Inject(ca);
        s.Update(i);
        i.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Update(i);
    }

    [Fact]
    public void Add_keeps_the_first_and_drop_extras_keeps_one_of_each()
    {
        var b = InputBindings.Defaults();
        b.Add(GameAction.AreaMap, InputDevice.Keyboard, "M");
        b.Add(GameAction.AreaMap, InputDevice.Keyboard, "M");
        b.Add(GameAction.AreaMap, InputDevice.Gamepad, "RightThumbstickUp");
        Assert.Equal(["A", "M"], b.Keys(GameAction.AreaMap));
        Assert.Equal(["Y", "RightThumbstickUp"], b.Buttons(GameAction.AreaMap));
        b.DropExtras(GameAction.Forward);
        Assert.Equal(["Up"], b.Keys(GameAction.Forward));
        Assert.Equal(["DPadUp"], b.Buttons(GameAction.Forward));
        Assert.Equal(["M"], InputBindings.FromJson(b.ToJson()).Keys(GameAction.AreaMap).Skip(1));
    }

    [Fact]
    public void A_clash_is_named_only_on_a_shared_screen_and_never_for_the_defaults_own_sharing()
    {
        var b = InputBindings.Defaults();
        foreach (var a in Enum.GetValues<GameAction>())
        {
            foreach (var k in b.Keys(a))
                Assert.Empty(BindingConflicts.With(b, a, InputDevice.Keyboard, k));
            foreach (var p in b.Buttons(a))
                Assert.Empty(BindingConflicts.With(b, a, InputDevice.Gamepad, p));
        }
        b.Rebind(GameAction.TurnLeft, InputDevice.Keyboard, "A");
        Assert.Equal([GameAction.AreaMap], BindingConflicts.With(b, GameAction.TurnLeft, InputDevice.Keyboard, "A"));
        // J on the command line's journal: the hall's J is read on another screen.
        b.Rebind(GameAction.Journal, InputDevice.Keyboard, "J");
        Assert.Empty(BindingConflicts.With(b, GameAction.Journal, InputDevice.Keyboard, "J"));
        b.Rebind(GameAction.FightManual, InputDevice.Gamepad, "A");
        Assert.Equal([GameAction.Confirm], BindingConflicts.With(b, GameAction.FightManual, InputDevice.Gamepad, "A"));
    }

    [Fact]
    public void Keys_pad_and_mouse_set_add_and_drop_bindings_on_the_controls_screen()
    {
        var host = new Host();
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host);
        var input = new ActionInput(InputBindings.Defaults());
        // STEP FORWARD is the first row (row 3). Right: add the next key pressed.
        Frame(screen, input, a: GameAction.MenuRight);
        Frame(screen, input, Keys.W);
        Assert.Equal(["Up", "NumPad8", "W"], input.Bindings.Keys(GameAction.Forward));
        // Left: one key and one button.
        Frame(screen, input, a: GameAction.MenuLeft);
        Assert.Equal(["Up"], input.Bindings.Keys(GameAction.Forward));
        Assert.Equal(["DPadUp"], input.Bindings.Buttons(GameAction.Forward));
        // Confirm then a key: the first key replaced (as before).
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, Keys.I);
        Assert.Equal(["I"], input.Bindings.Keys(GameAction.Forward));
        // The mouse: a click on TURN LEFT's key column (row 4) adds; a click on its label sets.
        Frame(screen, input, click: new ScreenClick(17 * 8, 4 * 8 + 4, false));
        Frame(screen, input, Keys.A);                            // AREA MAP's key: taken, with a note
        Assert.Equal(["Left", "NumPad4", "A"], input.Bindings.Keys(GameAction.TurnLeft));
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        Frame(screen, input, click: new ScreenClick(3 * 8, 4 * 8 + 4, false));
        Frame(screen, input, Keys.K);
        Assert.Equal(["K", "NumPad4", "A"], input.Bindings.Keys(GameAction.TurnLeft));
        Assert.Equal(5, host.Saves);
    }

    [Fact]
    public void The_journal_has_a_rebindable_row()
    {
        var host = new Host();
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host);
        var input = new ActionInput(InputBindings.Defaults());
        // The last action row: up from the first wraps to QUIT, BACK, RESET, KEY REMAP, then JOURNAL.
        for (int i = 0; i < 5; i++)
            Frame(screen, input, a: GameAction.MenuUp);
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, Keys.F3);
        Assert.Equal(["F3"], input.Bindings.Keys(GameAction.Journal));
    }

    [Fact]
    public void Main_menu_is_asked_twice_and_the_menus_controls_screen_says_back_to_the_menu()
    {
        var host = new Host();
        int toMenu = 0;
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host) { MainMenu = () => toMenu++ };
        var input = new ActionInput(InputBindings.Defaults());
        // Up from the first row: QUIT, BACK TO THE GAME, MAIN MENU.
        for (int i = 0; i < 3; i++)
            Frame(screen, input, a: GameAction.MenuUp);
        Assert.Equal(ControlsScreen.MainMenuLabel, screen.SelectedLabel);
        Frame(screen, input, a: GameAction.Confirm);
        Assert.Equal(0, toMenu);
        Assert.Equal(ControlsScreen.MainMenuWarning, screen.Note);
        // Moving off forgets the first choice.
        Frame(screen, input, a: GameAction.MenuDown);
        Frame(screen, input, a: GameAction.MenuUp);
        Assert.Equal("", screen.Note);
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, a: GameAction.Confirm);
        Assert.Equal(1, toMenu);
        // The mouse: the fixed rows end on row 21 (QUIT), so MAIN MENU is row 19; two clicks go.
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        Frame(screen, input, click: new ScreenClick(3 * 8, 19 * 8 + 4, false));
        Assert.Equal(ControlsScreen.MainMenuWarning, screen.Note);
        Frame(screen, input, click: new ScreenClick(3 * 8, 19 * 8 + 4, false));
        Assert.Equal(2, toMenu);
        // Opened from the main menu: no MAIN MENU row, and the back row says so.
        var fromMenu = new ControlsScreen(new TextFont(new byte[177 * 8]), host) { BackLabel = "BACK TO THE MENU" };
        Frame(fromMenu, input, a: GameAction.MenuUp);
        Frame(fromMenu, input, a: GameAction.MenuUp);
        Assert.Equal("BACK TO THE MENU", fromMenu.SelectedLabel);
        Frame(fromMenu, input, a: GameAction.MenuUp);
        Assert.Equal("RESET TO DEFAULTS", fromMenu.SelectedLabel);
    }
}

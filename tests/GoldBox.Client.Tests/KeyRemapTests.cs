using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The key remap (decided s105): any key gives another, in front of every key read (actions, menu letters, the DOS key
/// buffer, typed text), edited on the KEY REMAP page with keyboard, mouse or pad; empty = the original keys.
/// </summary>
public class KeyRemapTests
{
    private sealed class Host : IScreenHost
    {
        public int Saves, Pops;
        public List<IScreen> Pushed = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() => Saves++;
    }

    private static readonly TextFont Font = new(new byte[177 * 8]);

    /// <summary>One frame with <paramref name="k"/> held (and an injected action / click), then one with nothing.</summary>
    private static void Frame(IScreen s, ActionInput i, Keys[]? k = null, GameAction? a = null, ScreenClick? click = null,
        Buttons? pad = null)
    {
        var padState = pad is { } p ? new GamePadState(default, default, new GamePadButtons(p), default) : default;
        i.Update(k is null ? default : new KeyboardState(k), padState, default, TimeSpan.Zero, _ => null);
        if (a is { } act)
            i.Inject(act);
        if (click is { } c && s.MapClick(c) is { } ca)
            i.Inject(ca);
        s.Update(i);
        i.Update(default, default, default, TimeSpan.Zero, _ => null);
        s.Update(i);
    }

    [Fact]
    public void The_remap_gives_the_mapped_key_swaps_and_keeps_the_locks()
    {
        var map = new Dictionary<string, string> { ["A"] = "B", ["B"] = "A", ["Q"] = "LeftShift" };
        var state = ActionInput.Remapped(new KeyboardState([Keys.A, Keys.Q, Keys.C], true, false), map);
        Assert.True(state.IsKeyDown(Keys.B));
        Assert.True(state.IsKeyDown(Keys.LeftShift));
        Assert.True(state.IsKeyDown(Keys.C));
        Assert.False(state.IsKeyDown(Keys.A));
        Assert.False(state.IsKeyDown(Keys.Q));
        Assert.True(state.CapsLock);
        var empty = new KeyboardState(Keys.A);
        Assert.Equal(empty, ActionInput.Remapped(empty, new Dictionary<string, string>()));
    }

    [Fact]
    public void A_remapped_key_drives_the_actions_the_menu_letters_and_the_key_buffer()
    {
        var input = new ActionInput(InputBindings.Defaults());
        input.Bindings.SetRemap("W", "Up");
        input.Bindings.SetRemap("Q", "V");
        input.Update(new KeyboardState(Keys.W), default, default, TimeSpan.Zero, _ => null);
        Assert.True(input.Pressed(GameAction.Forward));
        Assert.Equal((InputDevice.Keyboard, "Up"), input.NewInput);
        Assert.Equal("W", input.NewPhysicalKey);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        // A menu letter read through the key buffer: Q pressed during a pause is read as V (the View command).
        input.Update(new KeyboardState(Keys.Q), default, default, TimeSpan.Zero, _ => null);
        input.ReadingKeys(false);
        Assert.Null(input.NewInput);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.ReadingKeys(true);
        Assert.Equal((InputDevice.Keyboard, "V"), input.NewInput);
        Assert.True(input.Pressed(GameAction.View));
        // A key mapped to itself drops the remap.
        input.Bindings.SetRemap("Q", "Q");
        Assert.False(input.Bindings.Remap.ContainsKey("Q"));
    }

    [Fact]
    public void Alt_and_ctrl_combinations_follow_a_remapped_modifier()
    {
        // The Amiga's left Alt on another key: CapsLock gives LeftAlt, so CapsLock + M is the fight's Alt-M.
        var input = new ActionInput(InputBindings.Defaults());
        input.Bindings.SetRemap("RightControl", "LeftAlt");
        input.Update(new KeyboardState(Keys.RightControl, Keys.M), default, default, TimeSpan.Zero, _ => null);
        Assert.True(input.Pressed(GameAction.FightQuickMagic));
        Assert.Equal((InputDevice.Keyboard, "Alt+M"), input.NewInput);
    }

    [Fact]
    public void The_remap_is_saved_and_an_older_file_has_none()
    {
        var b = InputBindings.Defaults();
        b.SetRemap("CapsLock", "Escape");
        var back = InputBindings.FromJson(b.ToJson());
        Assert.Equal("Escape", back.Remap["CapsLock"]);
        var old = InputBindings.FromJson("""{"Actions":{}}""");
        Assert.Empty(old.Remap);
        Assert.Equal(["Up", "NumPad8"], old.Keys(GameAction.Forward));
    }

    [Fact]
    public void The_page_adds_with_the_keyboard_drops_with_the_mouse_and_the_pad_cancels()
    {
        var host = new Host();
        var screen = new KeyRemapScreen(Font, host);
        var input = new ActionInput(InputBindings.Defaults());
        // ADD A REMAP (the first row), then Q, then V: Q gives V.
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, [Keys.Q]);
        Frame(screen, input, [Keys.V]);
        Assert.Equal("V", input.Bindings.Remap["Q"]);
        // Escape is a key like any other here: Escape gives Q.
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, [Keys.Escape]);
        Frame(screen, input, [Keys.Q]);
        Assert.Equal("Q", input.Bindings.Remap["Escape"]);
        // Q itself, remapped away, is still picked by its own key: Q gives itself again.
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, [Keys.Q]);
        Frame(screen, input, [Keys.Q]);
        Assert.False(input.Bindings.Remap.ContainsKey("Q"));
        Assert.Equal(3, host.Saves);
        // The pad's Cancel button leaves a wait unchanged.
        Frame(screen, input, a: GameAction.Confirm);
        Frame(screen, input, pad: Buttons.B);
        Frame(screen, input, [Keys.Z]);
        Assert.False(input.Bindings.Remap.ContainsKey("Z"));
        // The mouse: the remaps are listed from row 5 (ESCAPE gives Q); a click drops it.
        Frame(screen, input, click: new ScreenClick(20, 5 * 8 + 4, false));
        Assert.Empty(input.Bindings.Remap);
        Assert.Equal(4, host.Saves);
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        // Right click: back.
        Frame(screen, input, click: new ScreenClick(20, 20, true));
        Assert.Equal(1, host.Pops);
    }

    [Fact]
    public void The_controls_screen_opens_the_page_and_reset_clears_the_remap()
    {
        var host = new Host();
        var screen = new ControlsScreen(Font, host);
        var input = new ActionInput(InputBindings.Defaults());
        input.Bindings.SetRemap("Q", "V");
        // Without art and toggles: KEY REMAP 18, RESET 19, BACK 20, QUIT 21.
        Frame(screen, input, click: new ScreenClick(20, 18 * 8 + 4, false));
        Assert.IsType<KeyRemapScreen>(Assert.Single(host.Pushed));
        Frame(screen, input, click: new ScreenClick(20, 19 * 8 + 4, false));
        Assert.Empty(input.Bindings.Remap);
    }
}

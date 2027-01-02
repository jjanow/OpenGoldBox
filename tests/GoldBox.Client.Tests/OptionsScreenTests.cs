using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>
/// The phase 6 OPTIONS page (<see cref="OptionsScreen"/>): headings are skipped, keys / pad and mouse step a toggle,
/// the list pages past one screen, Cancel goes back; the controls screen opens it from its OPTIONS row.
/// </summary>
public class OptionsScreenTests
{
    private sealed class Host : IScreenHost
    {
        public int Pops;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int row)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(40, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    private static SettingToggle Flag(string label, bool[] v, int i) => new(label, "OFF", "ON", () => v[i], x => v[i] = x);

    [Fact]
    public void Keys_pad_and_mouse_step_toggles_and_headings_are_skipped()
    {
        var v = new bool[3];
        var host = new Host();
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), host,
        [
            new OptionGroup("CAMP", [Flag("FIX", v, 0), Flag("REST", v, 1)]),
            new OptionGroup("EMPTY", []),
            new OptionGroup("AUTOMAP", [Flag("AUTOMAP", v, 2)]),
        ]);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);              // the first toggle, under the CAMP heading
        Assert.True(v[0]);
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.MenuDown);             // past the AUTOMAP heading
        Press(screen, input, GameAction.MenuRight);
        Assert.True(v[2]);
        Press(screen, input, GameAction.MenuDown);             // wraps to FIX
        Press(screen, input, GameAction.MenuLeft);
        Assert.False(v[0]);
        // Rows: CAMP 3, FIX 4, REST 5, AUTOMAP heading 6, AUTOMAP 7. A heading click does nothing.
        Click(screen, input, 5);
        Assert.True(v[1]);
        Click(screen, input, 6);
        Assert.Equal([false, true, true], v);
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
    }

    [Fact]
    public void A_long_list_pages_with_the_more_line_and_follows_the_selection()
    {
        var v = new bool[30];
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(),
            [new OptionGroup("MANY", [.. Enumerable.Range(0, 30).Select(i => Flag($"F{i}", v, i))])]);
        var input = new ActionInput(InputBindings.Defaults());
        const int first = OptionsScreen.FirstRow, more = OptionsScreen.MoreRow, page = OptionsScreen.PageRows;
        for (int i = 0; i < 20; i++)
            Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);
        Assert.True(v[20]);
        // 31 lines (a heading, 30 toggles); line 21 (F20) is the page's last: the page starts at line 21 − page + 1.
        int top = 21 - page + 1;
        Click(screen, input, first + 1);                       // the page's second line
        Assert.True(v[top]);
        // MORE to the last page (lines 31 − page … 30), then once more back to the first.
        Click(screen, input, more);
        Click(screen, input, first);
        Assert.True(v[31 - page - 1]);
        Click(screen, input, more);
        Click(screen, input, first + 1);                       // line 1: F0
        Assert.True(v[0]);
    }

    [Fact]
    public void The_highlighted_rows_explanation_is_wrapped_into_the_description_box()
    {
        var v = new bool[2];
        var a = new SettingToggle("ALPHA", "OFF", "ON", () => v[0], x => v[0] = x)
        {
            Explanation = "ALPHA DOES A THING. " + string.Join(' ', Enumerable.Repeat("WORDS", 20)),
            PadExplanation = "PRESS A TO CHANGE ALPHA.",
        };
        var b = new SettingToggle("BETA", "OFF", "ON", () => v[1], x => v[1] = x);
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(), [new OptionGroup("G", [a, b])]);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.MenuUp); // selects the first row, then wraps to BETA
        Press(screen, input, GameAction.MenuDown); // ALPHA
        var desc = screen.Description(InputDevice.Keyboard);
        Assert.True(desc.Count > 1);
        Assert.All(desc, l => Assert.True(l.Length <= OptionsScreen.DescWidth, l));
        Assert.StartsWith("ALPHA DOES A THING.", desc[0], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["Press A to change alpha."], screen.Description(InputDevice.Gamepad));
        // Hovering highlights a row and shows its text (BETA has none: the box is empty, the prompts stay).
        screen.Hover(40, (OptionsScreen.FirstRow + 2) * 8 + 4);
        Assert.Empty(screen.Description(InputDevice.Keyboard));
    }

    [Fact]
    public void The_controls_screen_opens_the_options_page()
    {
        var host = new Host();
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host)
        {
            Options = () => new OptionsScreen(new TextFont(new byte[177 * 8]), host, []),
        };
        var input = new ActionInput(InputBindings.Defaults());
        // Without art and toggles: OPTIONS 17, KEY REMAP 18, RESET 19, BACK 20, QUIT 21 (the BACK row stays where it was).
        Click(screen, input, 17);
        Assert.IsType<OptionsScreen>(Assert.Single(host.Pushed));
        Click(screen, input, 20);
        Assert.Equal(1, host.Pops);
    }

    [Fact]
    public void The_controls_screen_save_game_row_closes_it_and_saves()
    {
        var host = new Host();
        int saves = 0;
        var screen = new ControlsScreen(new TextFont(new byte[177 * 8]), host) { SaveGame = () => saves++ };
        var input = new ActionInput(InputBindings.Defaults());
        // Without art and toggles: SAVE GAME 17, KEY REMAP 18, RESET 19, BACK 20, QUIT 21.
        Click(screen, input, 17);
        Assert.Equal(1, saves);
        Assert.Equal(1, host.Pops);
    }
}

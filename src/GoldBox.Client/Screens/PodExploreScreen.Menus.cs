using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>
/// The bottom-line menus through lane M3's widget (s176 lane W2): every horizontal <see cref="ChoiceRequest"/> (the start
/// menu's questions, Yes / No, the camp, Alter, the shops, the temple) is PoD's menu <c>tpov_0108:1009</c>
/// (<see cref="PodMenu"/> on one <see cref="PodMenuState"/> per screen: the lit word kept between menus as DS:AAE5),
/// fed the keys as ReadKey gives them (Left / Right extended, Return, Escape, the hotkey letters) and drawn from its
/// <see cref="PodScreen"/> cells (prompt colour 13, words 10, the lit one 15). A word answered goes back to the logic
/// thread; Escape answers the request's cancel entry when it has one, else the menu asks again (as <see cref="PodYesNo"/>).
/// The vertical lists stay the screen's own until <see cref="PodListWindow"/> is wired [?].
/// </summary>
public sealed partial class PodExploreScreen
{
    private readonly PodMenuState _menuState = PodMenuState.StartUp();
    private PodMenu? _menu;
    private PlayerRequest? _menuFor;

    private PodMenu MenuFor(ChoiceRequest c)
    {
        if (_menu is null || !ReferenceEquals(_menuFor, c))
        {
            _menuFor = c;
            _menuState.ShowFirst((byte)Math.Max(0, c.Items.Count - 1));
            if (_player.TakeMenuLit() is { } lit)
                _menuState.Lit = lit; // DS:AAE5 as the caller set it (HMENU: 1)
            _menu = new PodMenu(_menuState, c.Prompt ?? "", string.Join(' ', c.Items), false);
        }
        return _menu;
    }

    /// <summary>A horizontal choice: the keys to the widget; true when handled.</summary>
    private bool UpdateMenu(PlayerRequest pending, ActionInput input)
    {
        if (pending is not ChoiceRequest { Vertical: false } c || c.Items.Count == 0)
            return false;
        var menu = MenuFor(c);
        if (input.Pressed(GameAction.MenuLeft))
            menu.Key(0, 0x4B);
        else if (input.Pressed(GameAction.MenuRight))
            menu.Key(0, 0x4D);
        else if (input.Pressed(GameAction.Confirm))
            menu.Key(0x0D);
        else if (input.Pressed(GameAction.Cancel))
            menu.Key(0x1B);
        else if (input.NewInput is (InputDevice.Keyboard, var name) && name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
            menu.Key((byte)char.ToUpperInvariant(name[0]));
        _selected = Math.Max(0, _menuState.Lit - 1);
        if (!menu.Done)
            return true;
        byte? a = menu.Answer;
        _menu = null;
        if (a is { } w && w < c.Items.Count && !_menuState.Extended)
            _runner.Answer((int)w);
        else if (_menuState.Extended && a == 0x1B && c.CancelIndex is { } ci)
            _runner.Answer(ci); // Escape only: another extended key (Up / Down on one row, Home...) is read again
        // else: another key: the caller asks again (a fresh menu next frame)
        return true;
    }

    /// <summary>The widget's bottom rows drawn from its cells; true when a horizontal menu is shown.</summary>
    private bool DrawMenu(IndexedFrame frame)
    {
        if (_runner.Pending is not ChoiceRequest { Vertical: false } c || c.Items.Count == 0)
            return false;
        var screen = new PodScreen();
        screen.Apply(MenuFor(c).Draws);
        for (int row = 0x17; row <= 0x18; row++)
            for (int col = 0; col < PodScreen.Columns; col++)
            {
                var cell = screen[col, row];
                if (cell.Paper != 0)
                    frame.FillRect(col * 8, row * 8, 8, 8, cell.Paper);
                if (cell.Glyph != 0x20)
                    Chrome.Text(frame, _font, col, row, cell.Char.ToString(), cell.Ink);
            }
        return true;
    }
}

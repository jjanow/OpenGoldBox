using GoldBox.Client.Input;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>One entry of the <see cref="QuickMenuScreen"/>: its label, the action whose key opens the same screen (shown
/// beside it), and the screen it opens now (null: not here, the entry is greyed out).</summary>
public sealed record QuickMenuEntry(string Label, GameAction Shortcut, Func<IScreen?>? Open);

/// <summary>
/// The pad's quick menu (user s77 decision 4, <c>docs/qol-plan.md</c> "Quick menu"; ours, no original has it): holding
/// the Controls button (Back) on the explore screen opens it, a tap stays the controls screen. It lists the party
/// HUD page, the automap, the journal and, with DEBUG TOOLS on, the ECL monitor; an entry opens only where its own key
/// would (its option on, the command line for the automap and the journal, outside a fight for the party page), else
/// it is greyed out and skipped. Up / down choose, Confirm or a click opens (the menu closes first, so backing out of
/// the page goes back to the game), Cancel, a Controls tap or a right click close it.
/// </summary>
public sealed class QuickMenuScreen(TextFont font, IScreenHost host, IReadOnlyList<QuickMenuEntry> entries) : IScreen
{
    private const int FirstRow = 4, Step = 2, HelpRow = 22;

    private int _selected = entries.ToList().FindIndex(e => e.Open is not null);

    /// <summary>The entries (tests).</summary>
    public IReadOnlyList<QuickMenuEntry> Entries => entries;

    /// <summary>The selected entry's index, or -1 when none can be chosen.</summary>
    public int Selected => _selected;

    /// <summary>At least one entry opens something here (the explore screen opens the menu only then).</summary>
    public static bool Any(IEnumerable<QuickMenuEntry> entries) => entries.Any(e => e.Open is not null);

    private int? EntryAt(int y)
    {
        int r = y / 8 - FirstRow;
        return r >= 0 && r % Step == 0 && r / Step < entries.Count ? r / Step : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (EntryAt(click.Y) is { } i && entries[i].Open is not null)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        if (EntryAt(y) is { } i && entries[i].Open is not null)
            _selected = i;
    }

    private void Move(bool down)
    {
        if (_selected < 0)
            return;
        for (int k = 1; k <= entries.Count; k++)
        {
            int i = ((_selected + (down ? k : -k)) % entries.Count + entries.Count) % entries.Count;
            if (entries[i].Open is not null)
            {
                _selected = i;
                return;
            }
        }
    }

    public void Update(ActionInput input)
    {
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Move(false);
        if (input.Pressed(GameAction.MenuDown))
            Move(true);
        if (input.Pressed(GameAction.Confirm) && _selected >= 0 && entries[_selected].Open is { } open)
        {
            host.Pop();
            if (open() is { } screen)
                host.Push(screen);
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "QUICK MENU", Chrome.White);
        var b = input.Bindings;
        var keyDevice = input.LastDevice == InputDevice.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
        // The monitor's key is read over every screen first (DebugSession.Hotkey): a key it shares (the pad's Guide, the
        // party page's too) is shown on its row only.
        string? monitorKey = entries.Any(e => e.Shortcut == GameAction.DebugMonitor)
            ? PromptLabels.For(b, GameAction.DebugMonitor, keyDevice) : null;
        for (int i = 0; i < entries.Count; i++)
        {
            int row = FirstRow + i * Step;
            bool on = entries[i].Open is not null;
            Chrome.Text(f, font, 3, row, entries[i].Label, !on ? Chrome.Grey : i == _selected ? Chrome.White : Chrome.Cyan);
            string key = PromptLabels.For(b, entries[i].Shortcut, keyDevice);
            if (entries[i].Shortcut != GameAction.DebugMonitor && key == monitorKey)
                key = "";
            if (key.Length > 0)
                Chrome.TextRight(f, font, 37, row, key.Length > 14 ? key[..14] : key, on ? Chrome.Green : Chrome.Grey);
            if (on && i == _selected)
                Chrome.Text(f, font, 1, row, ">", Chrome.Yellow);
        }
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} OPEN  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "CLICK TO OPEN  RIGHT CLICK: BACK",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} OPEN  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, font, 2, HelpRow, help, Chrome.Grey);
        Chrome.Text(f, font, 2, HelpRow + 1, "GREY: NOT HERE OR OPTION OFF", Chrome.Grey);
    }
}

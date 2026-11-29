using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Screens;

/// <summary>
/// The PAD row's picker (OPTIONS page, CONTROLLER group; docs/qol-plan.md "Lane I: PAD"): AUTO, then each connected
/// pad by number and name, then the chosen pad when it is not connected. Up / down (keys, D-pad, stick, the mouse by
/// hovering) choose a row, Confirm or a click picks it, Cancel, Controls or a right click go back unchanged. A or
/// Start on any other connected pad picks that pad at once, so a player holding a pad that does not drive the game
/// can take it over without the keyboard. The rows follow pads plugged in or out while the picker is open.
/// </summary>
public sealed class PadPickerScreen(TextFont font, IScreenHost host, Func<IReadOnlyList<PadInfo>> pads,
    Func<int, GamePadState> state, Func<int?> active, PadChoice? current, Action<PadChoice?> pick) : IScreen
{
    private const int FirstRow = 3, MaxRows = 17, OtherPadRow = 21, HelpRow = 22, NoteRow = 23;

    /// <summary>A row: AUTO (pad null), a connected pad with its number, or the chosen pad not connected (number 0).</summary>
    private readonly record struct Row(int Number, PadInfo? Pad, PadChoice? Absent);

    private Row[] _rows = [];
    private int _selected = -1;
    private readonly Dictionary<int, GamePadState> _prev = [];

    private void Rebuild()
    {
        var list = pads();
        var numbered = PadSelection.Numbered(list);
        bool currentHere = current is null || numbered.Any(n => current.Matches(n.Pad));
        _rows =
        [
            new Row(0, null, null),
            .. numbered.Select(n => new Row(n.Number, n.Pad, null)),
            .. currentHere ? [] : new[] { new Row(0, null, current) },
        ];
        if (_rows.Length > MaxRows)
            _rows = _rows[..MaxRows];
        if (_selected < 0)
        {
            // Start on the setting's row.
            int at = current is null ? 0 : Array.FindIndex(_rows, r => r.Absent is not null
                || r.Pad is { } p && p.Slot == PadSelection.Select(list, current));
            _selected = Math.Max(0, at);
        }
        _selected = Math.Clamp(_selected, 0, _rows.Length - 1);
    }

    private bool IsSet(Row r) => r.Absent is not null
        || (current is null ? r.Pad is null : r.Pad is { } p && current.Matches(p) && PadSelection.Select(pads(), current) == p.Slot);

    private int? RowAt(int y)
    {
        int l = y / 8 - FirstRow;
        return l >= 0 && l < _rows.Length ? l : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        Rebuild();
        if (click.Right)
            return GameAction.Cancel;
        if (RowAt(click.Y) is { } i)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        Rebuild();
        if (RowAt(y) is { } i)
            _selected = i;
    }

    public void Update(ActionInput input)
    {
        Rebuild();
        if (OtherPadPressed() is { } other)
        {
            Pick(PadChoice.Of(other));
            return;
        }
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            _selected = (_selected + _rows.Length - 1) % _rows.Length;
        if (input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % _rows.Length;
        if (input.Pressed(GameAction.Confirm))
        {
            var r = _rows[_selected];
            Pick(r.Pad is { } p ? PadChoice.Of(p) : r.Absent);
        }
    }

    private void Pick(PadChoice? choice)
    {
        pick(choice);
        host.Pop();
    }

    /// <summary>A connected pad that is not driving the game with A or Start newly down this frame.</summary>
    private PadInfo? OtherPadPressed()
    {
        PadInfo? hit = null;
        int? driving = active();
        foreach (var p in pads())
        {
            var now = state(p.Slot);
            bool seen = _prev.TryGetValue(p.Slot, out var before);
            _prev[p.Slot] = now;
            if (!p.Connected || !now.IsConnected || p.Slot == driving || !seen || !before.IsConnected || hit is not null)
                continue;
            if (New(now, before, Buttons.A) || New(now, before, Buttons.Start))
                hit = p;
        }
        return hit;
    }

    private static bool New(GamePadState now, GamePadState before, Buttons b) => now.IsButtonDown(b) && !before.IsButtonDown(b);

    public void Draw(IndexedFrame f, ActionInput input)
    {
        Rebuild();
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, "PAD", Chrome.White);
        Chrome.Text(f, font, 6, 1, "(WHICH PAD DRIVES THE GAME)", Chrome.Grey);
        int? driving = active();
        for (int i = 0; i < _rows.Length; i++)
        {
            var r = _rows[i];
            string text = r.Pad is { } p ? PadSelection.Label(r.Number, p)
                : r.Absent is { } a ? PadSelection.Label(a.Name) + " (NOT CONNECTED)"
                : "AUTO (FIRST CONNECTED)";
            string tag = IsSet(r) ? r.Pad is { } q && q.Slot == driving ? "SET,IN USE" : "SET"
                : r.Pad is { } d && d.Slot == driving ? "IN USE" : "";
            int width = tag.Length > 0 ? 35 - tag.Length : 36;
            Chrome.Text(f, font, 3, FirstRow + i, Fit(text, width), i == _selected ? Chrome.White : Chrome.Cyan);
            if (tag.Length > 0)
                Chrome.Text(f, font, 38 - tag.Length, FirstRow + i, tag, Chrome.Green);
            if (i == _selected)
                Chrome.Text(f, font, 1, FirstRow + i, ">", Chrome.Yellow);
        }
        if (_rows.Length == 1)
            Chrome.Text(f, font, 3, FirstRow + 1, "NO PAD CONNECTED", Chrome.Grey);
        else if (_rows.Count(r => r.Pad is not null) > 1)
            Chrome.Text(f, font, 2, OtherPadRow, "ON ANOTHER PAD: A OR START PICKS IT", Chrome.Grey);
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} PICK  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "CLICK TO PICK  RIGHT CLICK: BACK",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} PICK  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, font, 2, HelpRow, Fit(help, 37), Chrome.Grey);
        Chrome.Text(f, font, 2, NoteRow, Fit("NOW: " + (input.PadName ?? "NO PAD"), 37), Chrome.Yellow);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

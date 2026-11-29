using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The automap's debug tools (phase 6 lane J, docs/debug-tools.md; GBC feature 4's Ctrl+click teleport and Ctrl+right
/// click set event, which no original has), shown only with DEBUG TOOLS on. In place of the help: TELEPORT (the party to
/// the cursor square, facing the FACING shown), FACING (the next of N, E, S, W), SET EVENT (the cursor square's event
/// byte, typed in hex), each a clickable row, and the cursor square's event byte on row 3. Keys:
/// <see cref="GameAction.DebugTeleport"/> (T, Y), <see cref="GameAction.DebugFacing"/> (F, the right stick right),
/// <see cref="GameAction.DebugSetEvent"/> (E, R3). Both work on the map in memory only (the party's own map).
/// </summary>
public sealed partial class AutomapScreen
{
    public const int TeleportRow = 17, FacingRow = 18, SetEventRow = 19, DebugHelpRow = 20, EventRow = 3;

    /// <summary>The debug tools (null: none; they show while <see cref="DebugSession.On"/>).</summary>
    public DebugSession? Debug { get; init; }

    private bool DebugOn => Debug?.On == true;

    private int? _teleportFacing;

    /// <summary>The facing a teleport gives: the party's until FACING changes it.</summary>
    public int TeleportFacing => _teleportFacing ?? _game.Memory.Position.Facing & 6;

    /// <summary>The event byte being typed (hex), or null.</summary>
    private CharGrid? _eventEntry;

    public bool EnteringEvent => _eventEntry is not null;

    /// <summary>The shown map is the party's, in memory, and the party can be moved now.</summary>
    private bool TeleportHere => Debug is { } d && Shown is >= 0 and var id && AutomapSession.CurrentMap(_game) == id
        && DebugSession.CanTeleport(_game, d.Runner);

    private bool SetEventHere => Debug is { } d && Shown is >= 0 and var id && DebugSession.CanSetEvent(_game, d.Runner, id);

    private bool DebugClick(ScreenClick click, out GameAction? action)
    {
        action = null;
        if (_eventEntry is { } g)
        {
            if (click.Right && g.Typed.Length == 0)
                action = GameAction.Cancel;
            else if (g.Click(click) == true)
                FinishEvent();
            return true;
        }
        if (!DebugOn || _edit is not null)
            return false;
        if (_pick is { } pick)
        {
            // The square picked after a click on TELEPORT or SET EVENT (the pointer crosses the map on its way to the
            // rows, so the cursor square is not the one meant): the tool on that square; a right click or a click
            // elsewhere gives up.
            _pick = null;
            _notice = "";
            if (!click.Right && SquareAt(click.X, click.Y) is var (x, y))
            {
                (_cx, _cy) = (x, y);
                action = pick;
            }
            return true;
        }
        if (click.Right || click.X / 8 < PanelCol)
            return false;
        switch (click.Y / 8)
        {
            case TeleportRow:
                _pick = GameAction.DebugTeleport;
                _notice = "CLICK A SQUARE";
                return true;
            case SetEventRow:
                _pick = GameAction.DebugSetEvent;
                _notice = "CLICK A SQUARE";
                return true;
            case FacingRow:
                action = GameAction.DebugFacing;
                return true;
        }
        return false;
    }

    /// <summary>The tool a mouse click on its row armed: the next click on a square runs it there.</summary>
    private GameAction? _pick;

    /// <summary>One frame of the debug keys; true when one acted.</summary>
    private bool DebugUpdate(ActionInput input)
    {
        if (!DebugOn || Debug is not { } d)
            return false;
        if (input.Pressed(GameAction.DebugFacing))
        {
            _teleportFacing = (TeleportFacing + 2) & 6;
            _notice = "";
            return true;
        }
        if (input.Pressed(GameAction.DebugTeleport))
        {
            _notice = TeleportHere ? d.Teleport(_game, _cx, _cy, TeleportFacing) : "NO TELEPORT HERE";
            return true;
        }
        if (input.Pressed(GameAction.DebugSetEvent))
        {
            if (SetEventHere && _game.Loop.Map is { } m)
                _eventEntry = new CharGrid(EclMonitorScreen.HexDigits, GridRow, 2)
                {
                    Typed = m.Event(_cx, _cy).ToString("X2", CultureInfo.InvariantCulture),
                };
            else
                _notice = "NOT THIS MAP";
            return true;
        }
        return false;
    }

    private void EventEntryUpdate(ActionInput input)
    {
        switch (_eventEntry!.Edit(input))
        {
            case true:
                FinishEvent();
                break;
            case false:
                _eventEntry = null; // given up: the byte stays as it was
                break;
        }
    }

    private void FinishEvent()
    {
        var typed = _eventEntry!.Typed;
        _eventEntry = null;
        if (Debug is not { } d || Shown is not (>= 0 and var id)
            || !byte.TryParse(typed, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            _notice = "NO NUMBER";
            return;
        }
        _notice = d.SetEvent(_game, id, _cx, _cy, value);
    }

    private void DrawEventEntry(IndexedFrame f, ActionInput input)
    {
        var g = _eventEntry!;
        Chrome.Text(f, _font, 1, 1, $"EVENT: MAP {Shown} SQUARE {_cx},{_cy}", Chrome.White);
        if (_game.Loop.Map is { } m)
            Chrome.Text(f, _font, 1, 3, "NOW: " + m.Event(_cx, _cy).ToString("X2", CultureInfo.InvariantCulture), Chrome.Green);
        Chrome.Text(f, _font, 1, 5, "NEW: " + g.Typed + "_", Chrome.Yellow);
        g.Draw(f, _font);
        var d = input.LastDevice;
        string ok = d switch
        {
            InputDevice.Keyboard => "ENTER: OK  ESC: DELETE / BACK",
            InputDevice.Gamepad => $"{PromptLabels.For(input.Bindings, GameAction.Confirm, d)}: PICK  {PromptLabels.For(input.Bindings, GameAction.Cancel, d)}: DELETE / BACK",
            _ => "CLICK: PICK  RIGHT: DELETE / BACK",
        };
        Chrome.Text(f, _font, 1, 17, Fit(ok, 38), Chrome.Grey);
        Chrome.Text(f, _font, 1, 18, "HEX 00-FF, ON THE MAP IN MEMORY", Chrome.Grey);
        Chrome.Text(f, _font, 1, 19, "UNTIL THE MAP IS LOADED AGAIN", Chrome.Grey);
    }

    /// <summary>The debug rows and their keys, in place of the help.</summary>
    private void DrawDebug(IndexedFrame f, ActionInput input)
    {
        if (Shown is >= 0 and var id && _session.MapOf(_game, id) is { } map)
            Chrome.Text(f, _font, PanelCol, EventRow, "EVENT " + map.Event(_cx, _cy).ToString("X2", CultureInfo.InvariantCulture), Chrome.Cyan);
        Chrome.Text(f, _font, PanelCol, TeleportRow, "TELEPORT", TeleportHere ? Chrome.Green : Chrome.Grey);
        Chrome.Text(f, _font, PanelCol, FacingRow, "FACING: " + Facing.Letter(TeleportFacing), Chrome.Green);
        Chrome.Text(f, _font, PanelCol, SetEventRow, "SET EVENT", SetEventHere ? Chrome.Green : Chrome.Grey);
        var d = input.LastDevice;
        if (d == InputDevice.Mouse)
        {
            Chrome.Text(f, _font, PanelCol, DebugHelpRow, "CLICK A ROW,", Chrome.Grey);
            Chrome.Text(f, _font, PanelCol, DebugHelpRow + 1, "THEN A SQUARE", Chrome.Grey);
            return;
        }
        string L(GameAction a)
        {
            var l = PromptLabels.For(input.Bindings, a, d);
            return l.StartsWith("RSTICK ", StringComparison.Ordinal) ? "RSTICK" : l;
        }
        string[] help =
        [
            $"{L(GameAction.DebugTeleport)}: TELEPORT",
            $"{L(GameAction.DebugFacing)}: FACING",
            $"{L(GameAction.DebugSetEvent)}: EVENT",
        ];
        for (int i = 0; i < help.Length; i++)
            Chrome.Text(f, _font, PanelCol, DebugHelpRow + i, Fit(help[i], PanelCols), Chrome.Grey);
    }
}

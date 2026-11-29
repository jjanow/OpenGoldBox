using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;

namespace GoldBox.Client.Screens;

/// <summary>
/// The live ECL monitor (phase 6 lane J, docs/debug-tools.md; after GBC's ECL_Monitor, no original has one), opened over
/// any screen with DEBUG TOOLS on (<see cref="GameAction.DebugMonitor"/>: Ctrl+D, the pad's Guide, a middle click). The
/// game waits while it is up. It shows the current script, the instruction executing (or the PC), the compare flags,
/// the stack depth, the five vectors, the listing around the PC (<see cref="EclMonitor"/>) and the watched cells.
/// <list type="bullet">
/// <item>Up / down scroll the listing (a click on its top or bottom half too); PC goes back to the PC.</item>
/// <item>The command row (left / right and Confirm, or a click): PC, WATCH (type a hex address: watched, or no longer),
/// SET (an address, then a hex value, written as a script's SAVE writes it), 1 HP (in a fight: every enemy to 1 HP),
/// BACK.</item>
/// <item>Back: Cancel, the monitor key again, or a right click.</item>
/// </list>
/// </summary>
public sealed class EclMonitorScreen(DebugSession debug, TextFont font, IScreenHost host) : IScreen
{
    public const int ListRow = 5, ListLines = 11, WatchRow = 17, WatchRows = 4, NoticeRow = 22, HelpRow = 23, CommandRow = 24;

    public enum Command { Pc, Watch, Set, OneHp, Back }

    private static readonly (Command Command, string Word, int Col)[] Commands =
    [
        (Command.Pc, "PC", 1), (Command.Watch, "WATCH", 5), (Command.Set, "SET", 12), (Command.OneHp, "1 HP", 17),
        (Command.Back, "BACK", 23),
    ];

    private readonly EclMonitor _monitor = new();
    private int _selected;
    private ushort? _top; // the listing's first line when scrolled; null: centred on the PC
    private string _notice = debug.TakeNotice() ?? "";

    /// <summary>A hex entry: what it is for, the grid, and the address typed first (SET).</summary>
    private (Command For, CharGrid Grid, ushort? Address)? _entry;

    public Command Selected => Commands[_selected].Command;
    public string Notice => _notice;
    public bool Entering => _entry is not null;

    private EclVm? Vm => debug.Game?.Vm;

    public GameAction? MapClick(ScreenClick click)
    {
        if (_entry is { } e)
        {
            if (click.Right && e.Grid.Typed.Length == 0)
                return GameAction.Cancel;
            if (e.Grid.Click(click) == true)
                Finish();
            return null;
        }
        if (click.Right)
            return GameAction.Cancel;
        int row = click.Y / 8, col = click.X / 8;
        if (row == CommandRow)
        {
            for (int i = 0; i < Commands.Length; i++)
                if (col >= Commands[i].Col && col < Commands[i].Col + Commands[i].Word.Length)
                {
                    _selected = i;
                    return GameAction.Confirm;
                }
            return null;
        }
        if (row >= ListRow && row < ListRow + ListLines)
            return row < ListRow + ListLines / 2 ? GameAction.MenuUp : GameAction.MenuDown;
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_entry is { } e)
            e.Grid.Hover(x, y);
    }

    public void Update(ActionInput input)
    {
        if (_entry is { } e)
        {
            switch (e.Grid.Edit(input))
            {
                case true:
                    Finish();
                    break;
                case false:
                    _entry = null;
                    break;
            }
            return;
        }
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.DebugMonitor) || input.MiddleClicked)
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuLeft))
            _selected = (_selected + Commands.Length - 1) % Commands.Length;
        if (input.Pressed(GameAction.MenuRight))
            _selected = (_selected + 1) % Commands.Length;
        if (input.Pressed(GameAction.MenuUp))
            Scroll(-1);
        if (input.Pressed(GameAction.MenuDown))
            Scroll(1);
        if (input.Pressed(GameAction.Confirm))
            Run(Selected);
    }

    /// <summary>Runs a command of the row (also for the tests).</summary>
    public void Run(Command c)
    {
        _notice = "";
        switch (c)
        {
            case Command.Pc:
                _top = null;
                break;
            case Command.Watch:
                _entry = (Command.Watch, new CharGrid(HexDigits, WatchRow, 4), null);
                break;
            case Command.Set:
                _entry = (Command.Set, new CharGrid(HexDigits, WatchRow, 4), null);
                break;
            case Command.OneHp:
                _notice = debug.InFight ? debug.EnemiesToOneHp() : "NOT IN A FIGHT";
                break;
            case Command.Back:
                host.Pop();
                break;
        }
    }

    public const string HexDigits = "0123456789ABCDEF";

    private void Finish()
    {
        var e = _entry!.Value;
        ushort? typed = ushort.TryParse(e.Grid.Typed, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v) ? v : null;
        _entry = null;
        if (typed is not { } value)
        {
            _notice = "NO NUMBER";
            return;
        }
        switch (e.For)
        {
            case Command.Watch:
                debug.ToggleWatch(value);
                _notice = (debug.Watch.Contains(value) ? "WATCHING " : "NOT WATCHING ") + Hex4(value);
                break;
            case Command.Set when e.Address is null:
                if (Vm is not { } vm || !Writable(vm.Memory, value))
                {
                    _notice = Hex4(value) + ": NOT A CELL";
                    return;
                }
                _entry = (Command.Set, new CharGrid(HexDigits, WatchRow, 4), value);
                break;
            case Command.Set when e.Address is { } a && Vm is { } vm2:
                vm2.Memory.Write(a, value); // as a script's SAVE writes it (with the program's side effects)
                _notice = $"{Hex4(a)} = {Hex4(vm2.Memory.Cell(a) ?? EclMonitor.Watch(vm2.Memory, a) ?? value)}";
                break;
        }
    }

    /// <summary>The cells SET may write: the cell areas and the position cells the writer stores ($C04B–$C04D).</summary>
    private static bool Writable(EclMemory m, ushort a) => m.Cell(a) is not null || a is 0xC04B or 0xC04C or 0xC04D;

    private void Scroll(int d)
    {
        if (Vm is not { } vm)
            return;
        ushort at = _top ?? StartOf(vm);
        _top = d < 0 ? _monitor.Previous(vm, at) : _monitor.Next(vm, at);
    }

    /// <summary>The listing's first line when centred on the PC: up to 3 instructions before it.</summary>
    private ushort StartOf(EclVm vm)
    {
        ushort at = EclMonitor.Focus(vm);
        for (int i = 0; i < 3; i++)
            at = _monitor.Previous(vm, at);
        return at;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------------------------------------------------

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Text(f, font, 0, 0, "ECL MONITOR", Chrome.White);
        if (Vm is not { } vm)
        {
            Chrome.Text(f, font, 0, 2, "NO GAME RUNNING", Chrome.Cyan);
            DrawCommands(f, input);
            return;
        }
        var p = vm.Profile;
        Chrome.Text(f, font, 14, 0, $"SCRIPT {vm.CurrentScript} DISK {vm.CurrentDisk}", Chrome.Green);
        string vector = vm.CurrentVector is >= 0 and var cv
            ? (cv < EclLayout.VectorNames.Length && p.VectorCount == EclLayout.VectorCount ? EclLayout.VectorNames[cv].ToUpperInvariant() : cv.ToString(CultureInfo.InvariantCulture))
            : "-";
        string running = vm.InstructionPc is { } ip ? "AT " + Hex4(ip) : "PC " + Hex4(vm.Pc);
        Chrome.Text(f, font, 0, 1, Fit($"VECTOR {vector}  {running}  OP {vm.Opcode:X2}  STACK {vm.StackDepth}", 40), Chrome.Green);
        string[] flagNames = ["EQ", "NE", "LT", "GT", "LE", "GE"];
        Chrome.Text(f, font, 0, 2, "FLAGS", Chrome.Grey);
        for (int i = 0; i < 6; i++)
            Chrome.Text(f, font, 6 + 3 * i, 2, flagNames[i], vm.Flags[i] ? Chrome.White : Chrome.Grey);
        if (vm.PendingScript is { } ps)
            Chrome.Text(f, font, 25, 2, $"NEWECL {ps}", Chrome.Yellow);
        for (int k = 0; k < Math.Min(5, vm.Vectors.Length); k++)
            Chrome.Text(f, font, k * 8, 3, $"{k}:{Hex4(vm.Vectors[k])}", k == vm.CurrentVector ? Chrome.Yellow : Chrome.Cyan);

        ushort top = _top ?? StartOf(vm);
        var lines = _monitor.Listing(vm, top, 0, ListLines);
        for (int i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            Chrome.Text(f, font, 0, ListRow + i, l.AtPc ? ">" : " ", Chrome.Yellow);
            Chrome.Text(f, font, 1, ListRow + i, Fit(Hex4(l.Address) + " " + Shown(l.Text), 39), l.AtPc ? Chrome.Yellow : Chrome.Green);
        }

        if (_entry is { } e)
            DrawEntry(f, e);
        else
        {
            var watch = debug.Watch;
            Chrome.Text(f, font, 0, WatchRow - 1, "WATCH", Chrome.Grey);
            for (int i = 0; i < Math.Min(watch.Count, WatchRows * 4); i++)
            {
                ushort a = watch[i];
                string v = EclMonitor.Watch(vm.Memory, a) is { } x ? Hex4(x) : "----";
                Chrome.Text(f, font, i % 4 * 10, WatchRow + i / 4, $"{Hex4(a)}={v}", Chrome.Cyan);
            }
        }
        DrawCommands(f, input);
    }

    private void DrawEntry(IndexedFrame f, (Command For, CharGrid Grid, ushort? Address) e)
    {
        string prompt = e.For == Command.Watch ? "WATCH ADDRESS (HEX): "
            : e.Address is { } a ? $"SET {Hex4(a)} TO (HEX): " : "SET ADDRESS (HEX): ";
        Chrome.Text(f, font, 0, WatchRow - 1, prompt + e.Grid.Typed + "_", Chrome.Yellow);
        e.Grid.Draw(f, font);
    }

    private void DrawCommands(IndexedFrame f, ActionInput input)
    {
        if (_notice.Length > 0)
            Chrome.Text(f, font, 0, NoticeRow, Fit(_notice, 40), Chrome.Yellow);
        var d = input.LastDevice;
        string L(GameAction a) => PromptLabels.For(input.Bindings, a, d);
        string help = _entry is not null
            ? d == InputDevice.Mouse ? "CLICK: PICK  RIGHT: DELETE / BACK" : $"{L(GameAction.Confirm)}: PICK  {L(GameAction.Cancel)}: DELETE / BACK"
            : d == InputDevice.Mouse ? "CLICK LIST: SCROLL  RIGHT: BACK" : $"UP/DOWN: SCROLL  {L(GameAction.Cancel)}: BACK";
        Chrome.Text(f, font, 0, HelpRow, Fit(help, 40), Chrome.Grey);
        if (_entry is not null)
            return;
        for (int i = 0; i < Commands.Length; i++)
        {
            var (c, word, col) = Commands[i];
            bool usable = Vm is not null || c == Command.Back;
            if (c == Command.OneHp)
                usable = debug.InFight;
            byte colour = i == _selected ? Chrome.White : usable ? Chrome.Green : Chrome.Grey;
            Chrome.Text(f, font, col, CommandRow, word, colour);
            if (i == _selected)
                Chrome.Text(f, font, col - 1, CommandRow, ">", Chrome.Yellow);
        }
    }

    /// <summary>
    /// A listing line in the game font, which has 64 glyphs (no '$', '[' or ']'): <c>[$4ABB]</c> is drawn
    /// <c>(4ABB)</c>, <c>#$0010.W</c> <c>#0010.W</c>; all addresses and words are hex.
    /// </summary>
    public static string Shown(string text) =>
        text.ToUpperInvariant().Replace("[$", "(", StringComparison.Ordinal).Replace("]", ")", StringComparison.Ordinal)
            .Replace("$", "", StringComparison.Ordinal);

    private static string Hex4(int v) => v.ToString("X4", CultureInfo.InvariantCulture);

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

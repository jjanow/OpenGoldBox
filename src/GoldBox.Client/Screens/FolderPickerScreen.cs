using GoldBox.Client.Input;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The folder picker (QoL, the automap's EXPORT FOLDER on the OPTIONS page, docs/automap.md "Export"): the current
/// folder's path on row 2 (its end kept when too long), then a list of rows in 4–19 — USE THIS FOLDER, DEFAULT, NEW
/// FOLDER, ".." (the parent; none at a root), and the subfolders (<see cref="FolderBrowser"/>). Up / down choose a row,
/// Confirm or a click does it (a folder: open it); Left goes to the parent, Right opens the chosen folder;
/// <see cref="GameAction.PreviousMember"/> / <see cref="GameAction.NextMember"/> (Home / End, LB / RB) and PgUp / PgDn
/// page; the mouse wheel scrolls and the MORE line pages. Cancel, Controls or a right click close it unchanged.
/// USE THIS FOLDER hands the folder to <c>pick</c> (refused when the folder cannot be read or written), DEFAULT hands
/// null (the saves folder's <c>automap/</c>, which then follows the saves folder); either closes the picker. NEW
/// FOLDER makes <c>maps</c> (or <c>maps-2</c>…) and opens it. A folder that cannot be listed says so.
/// <para>The character manager's export and import use it too: <paramref name="title"/>, the DEFAULT row's label
/// (<paramref name="defaultLabel"/>, null: no such row), the new folder's name and whether USE THIS FOLDER needs a
/// folder it can write to (an import only reads) and whether NEW FOLDER is offered (<paramref name="newFolder"/>; the main
/// menu's ADD A GAME: no) are the caller's; the defaults are the automap's. <paramref name="refuse"/> may turn
/// a folder down with the note it shows (the Amiga folder: not the unpacked disks); null takes it. With
/// <paramref name="files"/> (an extension) it picks a file: those files are listed after the folders, choosing one hands
/// its path to <c>pick</c>, and there is no USE THIS FOLDER row (the journal's PDF).</para>
/// </summary>
public sealed class FolderPickerScreen(TextFont font, IScreenHost host, string start, Action<string?> pick,
    string title = "EXPORT FOLDER", string? defaultLabel = "DEFAULT (SAVES FOLDER/AUTOMAP)", string newFolderName = "maps",
    bool writable = true, bool newFolder = true, Func<string, string?>? refuse = null, string? files = null) : IScreen
{
    private const int PathRow = 2, StatusRow = 3, FirstRow = 4, PageRows = 16, MoreRow = FirstRow + PageRows,
        NoteRow = 21, HelpRow = 22, WheelRows = 3;

    private enum Kind { Use, Default, New, Up, Folder, File }

    private readonly FolderBrowser _browser = new(start, files);
    private (Kind Kind, string Name)[] _rows = [];
    private int _selected;
    private int _top;
    private string _note = "";

    /// <summary>The model (for the tests).</summary>
    public FolderBrowser Browser => _browser;

    /// <summary>The label of the selected row (tests).</summary>
    internal string SelectedLabel
    {
        get
        {
            EnsureRows();
            return Label(_rows[_selected]);
        }
    }

    private void Rebuild(string? select = null)
    {
        _rows =
        [
            .. files is not null ? [] : new[] { (Kind.Use, "") }, .. defaultLabel is null ? [] : new[] { (Kind.Default, "") }, .. newFolder ? new[] { (Kind.New, "") } : [],
            .. _browser.Parent is null ? [] : new[] { (Kind.Up, "") },
            .. _browser.Folders.Select(n => (Kind.Folder, n)),
            .. _browser.Files.Select(n => (Kind.File, n)),
        ];
        int i = select is null ? -1 : Array.FindIndex(_rows, r => r.Kind == Kind.Folder && r.Name == select);
        _selected = i >= 0 ? i : 0;
        _top = 0;
        Show();
    }

    private void EnsureRows()
    {
        if (_rows.Length == 0)
            Rebuild();
    }

    private bool Scrolls => _rows.Length > PageRows;

    private void Show()
    {
        if (_selected < _top)
            _top = _selected;
        else if (_selected >= _top + PageRows)
            _top = _selected - PageRows + 1;
    }

    private void Move(int by, bool wrap)
    {
        if (_rows.Length == 0)
            return;
        _selected = wrap ? ((_selected + by) % _rows.Length + _rows.Length) % _rows.Length : Math.Clamp(_selected + by, 0, _rows.Length - 1);
        Show();
    }

    /// <summary>The wheel moves the page (the selection stays on it).</summary>
    private void Scroll(int rows)
    {
        if (!Scrolls)
            return;
        _top = Math.Clamp(_top + rows, 0, _rows.Length - PageRows);
        _selected = Math.Clamp(_selected, _top, _top + PageRows - 1);
    }

    private void Page() => _top = _top + PageRows >= _rows.Length ? 0 : Math.Min(_top + PageRows, _rows.Length - PageRows);

    private int? RowAt(int y)
    {
        int l = y / 8 - FirstRow;
        return l >= 0 && l < PageRows && _top + l < _rows.Length ? _top + l : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        EnsureRows();
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            Page();
            return null;
        }
        if (RowAt(click.Y) is { } i)
        {
            _selected = i;
            return GameAction.Confirm;
        }
        return null;
    }

    public void Hover(int x, int y)
    {
        EnsureRows();
        if (RowAt(y) is { } i)
            _selected = i;
    }

    public void Update(ActionInput input)
    {
        EnsureRows();
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            Move(-1, true);
        if (input.Pressed(GameAction.MenuDown))
            Move(1, true);
        if (input.Pressed(GameAction.PreviousMember) || input.Pressed(GameAction.StepUpRight))
            Move(-PageRows, false);
        if (input.Pressed(GameAction.NextMember) || input.Pressed(GameAction.StepDownRight))
            Move(PageRows, false);
        if (input.WheelSteps != 0)
            Scroll(-input.WheelSteps * WheelRows);
        if (input.Pressed(GameAction.MenuLeft))
            GoUp();
        else if (input.Pressed(GameAction.MenuRight) && _rows[_selected] is (Kind.Folder, var name))
            Enter(name);
        else if (input.Pressed(GameAction.Confirm))
            Do(_rows[_selected]);
    }

    private void GoUp()
    {
        string from = Path.GetFileName(_browser.Current);
        if (!_browser.Up())
            return;
        _note = "";
        Rebuild(from);
    }

    private void Enter(string name)
    {
        _browser.Enter(name);
        _note = "";
        Rebuild();
    }

    private void Do((Kind Kind, string Name) row)
    {
        switch (row.Kind)
        {
            case Kind.Use:
                if (_browser.Unreadable)
                    _note = "CANNOT READ THIS FOLDER";
                else if (writable && !_browser.Writable())
                    _note = "CANNOT WRITE TO THIS FOLDER";
                else if (refuse?.Invoke(_browser.Current) is { } why)
                    _note = why;
                else
                {
                    pick(_browser.Current);
                    host.Pop();
                }
                break;
            case Kind.Default:
                pick(null);
                host.Pop();
                break;
            case Kind.New:
                if (_browser.MakeFolder(newFolderName) is { } made)
                {
                    _browser.Enter(made);
                    Rebuild();
                    _note = "MADE " + FolderBrowser.Shorten(made, 32);
                }
                else
                    _note = "CANNOT MAKE A FOLDER HERE";
                break;
            case Kind.Up:
                GoUp();
                break;
            case Kind.Folder:
                Enter(row.Name);
                break;
            case Kind.File:
                pick(Path.Combine(_browser.Current, row.Name));
                host.Pop();
                break;
        }
    }

    private string Label((Kind Kind, string Name) row) => row.Kind switch
    {
        Kind.Use => "USE THIS FOLDER",
        Kind.Default => defaultLabel ?? "",
        Kind.New => "NEW FOLDER",
        Kind.Up => ".. (UP ONE FOLDER)",
        Kind.File => FolderBrowser.Shorten(row.Name, 35),
        _ => FolderBrowser.Shorten(row.Name, 34) + "/",
    };

    public void Draw(IndexedFrame f, ActionInput input)
    {
        EnsureRows();
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, font, 2, 1, Fit(title, 36), Chrome.White);
        font.Draw(f, 2 * 8, PathRow * 8, FolderBrowser.Shorten(_browser.Current, 37), Chrome.Cyan, asWritten: true);
        if (_browser.Unreadable)
            Chrome.Text(f, font, 2, StatusRow, "CANNOT READ THIS FOLDER", Chrome.LightRed);
        else if (_browser.Folders.Count == 0)
            Chrome.Text(f, font, 2, StatusRow, files is null ? "NO FOLDERS HERE" : _browser.Files.Count == 0 ? "NOTHING HERE" : "", Chrome.Grey);
        for (int l = 0; l < PageRows && _top + l < _rows.Length; l++)
        {
            int i = _top + l;
            var row = _rows[i];
            byte colour = i == _selected ? Chrome.White : row.Kind == Kind.Folder ? Chrome.Cyan : row.Kind == Kind.File ? Chrome.Yellow : Chrome.Green;
            font.Draw(f, 3 * 8, (FirstRow + l) * 8, Label(row), colour, asWritten: row.Kind is Kind.Folder or Kind.File);
            if (i == _selected)
                Chrome.Text(f, font, 1, FirstRow + l, ">", Chrome.Yellow);
        }
        if (Scrolls)
            Chrome.Text(f, font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + PageRows, _rows.Length)} OF {_rows.Length})", Chrome.Grey);
        if (_note.Length > 0)
            Chrome.Text(f, font, 2, NoteRow, Fit(_note, 37), Chrome.Yellow);
        var (a, b) = Help(input.Bindings, input.LastDevice);
        Chrome.Text(f, font, 2, HelpRow, Fit(a, 37), Chrome.Grey);
        Chrome.Text(f, font, 2, HelpRow + 1, Fit(b, 37), Chrome.Grey);
    }

    /// <summary>The two help lines for the device in use.</summary>
    internal static (string, string) Help(InputBindings b, InputDevice device)
    {
        if (device == InputDevice.Mouse)
            return ("CLICK: CHOOSE  WHEEL: SCROLL", "RIGHT CLICK: BACK");
        string L(GameAction a) => PromptLabels.For(b, a, device);
        return ($"{L(GameAction.Confirm)} CHOOSE  {L(GameAction.Cancel)} BACK  {L(GameAction.PreviousMember)}/{L(GameAction.NextMember)} PAGE",
            $"{L(GameAction.MenuLeft)} PARENT  {L(GameAction.MenuRight)} OPEN");
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

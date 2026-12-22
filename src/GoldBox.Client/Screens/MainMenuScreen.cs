using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The Client's first screen (backlog step 17, s168; not a screen of the original): the game library. A row per game
/// (Pool of Radiance, Curse, Secret of the Silver Blades) with its state under it (ready, with Amiga art, not set up,
/// folder missing), the next game as COMING, then ADD A GAME, CHARACTER MANAGER, OPTIONS and QUIT. A ready game's row
/// hands its id to <c>play</c> (the Client starts again into that game, which runs its own introduction and party menu
/// as before). ADD A GAME opens the folder picker and scans the chosen folder and the folders under it
/// (<see cref="GameLibraryScan"/>), then shows what it found; it opens by itself when no game is set up. A game row
/// that is not set up opens it too. CHARACTER MANAGER hands the game it opens with (the last played, else the first
/// ready) to <c>characters</c>. The selected row's explanation is shown at the bottom. Keyboard, mouse and pad: up /
/// down choose, Confirm or a click does it, Cancel quits. There is no game font yet: it draws with the readable font
/// (<see cref="Font"/>).
/// <para>
/// Later polish (s169): CONTINUE on row 2 when the last game played is ready and has a save of the player's
/// (<see cref="NewestSave"/>): it hands the game and that save to <c>resume</c> (the Client starts again with
/// <c>--game DIR --save FILE</c>); with no save the row is not listed. Behind the screen, the highlighted game's own title
/// picture (CONTINUE: the last game's), dimmed to <see cref="MenuTitles.Dim"/>, read off the UI thread from the module
/// the player's Client imported (<see cref="MenuTitles"/>); a game not imported shows none.
/// </para>
/// </summary>
public sealed class MainMenuScreen : IScreen
{
    internal const int FirstRow = 4, Width = 36;

    /// <summary>The note's first row under <paramref name="games"/> games of two lines and the last four rows, and its rows down to the
    /// frame: 18 and 6 with five games, 20 and 4 with six.</summary>
    internal static (int Row, int Rows) NoteFor(int games) =>
        Math.Max(18, FirstRow + 2 * games + 4) is var row ? (row, 24 - row) : default;

    /// <summary>This menu's note.</summary>
    internal int NoteRow { get; }
    internal int NoteRows { get; }

    /// <summary>Each choice's row (tests: none may run into the note).</summary>
    internal IEnumerable<int> RowLines => _rows.Select(r => r.Row);

    /// <summary>The games the library lists, in the series' order: those the importer takes (the next one shows as <see cref="Coming"/>).</summary>
    public static IReadOnlyList<GameProfile> Listed { get; } = [.. GameProfiles.All.Where(g => g.Importable)];

    /// <summary>The next game, shown as coming (not selectable): the first known game the importer does not take yet;
    /// null once every known game is playable (s186: PoD's flip left a COMING row that pushed QUIT off the list).</summary>
    /// <remarks>Null with five games or more listed: the menu has no row left for it (the sixth takes two of the note's).</remarks>
    public static string? Coming { get; } = Listed.Count >= 5 ? null
        : GameProfiles.All.FirstOrDefault(g => !g.Importable)?.Title.ToUpperInvariant();

    private enum Kind { Continue, Game, Add, Characters, Options, Quit }

    /// <summary>CONTINUE's text row (between the heading and the first game; its game's name under it).</summary>
    private const int ContinueRow = 2;

    private readonly IScreenHost _host;
    private readonly IReadOnlyList<GameProfile> _games;
    private readonly ClientSettings _settings;
    private readonly Action<string> _play;
    private readonly Action<string> _characters;
    private readonly Func<IScreen>? _options;
    private readonly string _start;
    private readonly Action _saved;
    private readonly (Kind Kind, string? Id, int Row)[] _rows;
    private int _selected;
    private List<string> _report = [];
    private bool _reportIsProblem;
    private bool _autoAddDone;
    private Task<LibraryScanResult>? _scan;
    private string _scanFolder = "";
    private readonly Action<string, string>? _resume;
    private readonly (string Id, SaveEntry Save)? _continue;
    private readonly Func<byte[], int>? _titleRun;
    private readonly Dictionary<string, Task<PorArtImage?>> _titles = [];
    private PorArtImage? _titleShown;
    private int _titleBase;

    /// <param name="problem">Why the last start did not play (a folder gone, a failed import); shown until the cursor
    /// moves or a row is chosen.</param>
    /// <param name="start">Where the folder picker opens.</param>
    /// <param name="saved">Writes the settings after a scan (default <see cref="ClientSettings.Save"/>).</param>
    /// <param name="resume">CONTINUE: plays the game (its id) from the save (its path); null: no CONTINUE row.</param>
    /// <param name="savesRoot">The player's saves root (default <see cref="ClientSettings.SavesFolder"/>).</param>
    /// <param name="title">A game's title picture (its id), called off the UI thread; null: no pictures.</param>
    /// <param name="titleRun">Puts 16 or 32 colours into the frame's palette and gives the run's first index (the title
    /// pictures' dimmed palette).</param>
    /// <param name="games">The games listed (default <see cref="Listed"/>).</param>
    public MainMenuScreen(IScreenHost host, ClientSettings settings, Action<string> play, Action<string> characters,
        Func<IScreen>? options = null, string? problem = null, string? start = null, Action? saved = null,
        Action<string, string>? resume = null, string? savesRoot = null, Func<string, PorArtImage?>? title = null,
        Func<byte[], int>? titleRun = null, IReadOnlyList<GameProfile>? games = null)
    {
        _games = games ?? Listed;
        (NoteRow, NoteRows) = NoteFor(_games.Count);
        _resume = resume;
        _titleRun = titleRun;
        if (resume is not null && settings.LastGame is { } lastId && settings.ReadyFolder(lastId) is not null
            && NewestSave(savesRoot ?? ClientSettings.SavesFolder, lastId, settings) is { } newest)
            _continue = (lastId, newest);
        if (title is not null)
            foreach (var g in _games.Where(g => settings.ReadyFolder(g.Id) is not null))
            {
                var id = g.Id;
                _titles[id] = Task.Run(() => title(id));
            }
        _saved = saved ?? settings.Save;
        _host = host;
        _settings = settings;
        _play = play;
        _characters = characters;
        _options = options;
        _start = start ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var rows = new List<(Kind, string?, int)>();
        if (_continue is { } c)
            rows.Add((Kind.Continue, c.Id, ContinueRow));
        int row = FirstRow;
        foreach (var g in _games)
        {
            rows.Add((Kind.Game, g.Id, row));
            row += 2;
        }
        if (Coming is not null)
            row++; // the COMING row: one line, so it takes less than a playable game's two
        rows.Add((Kind.Add, null, row++));
        rows.Add((Kind.Characters, null, row++));
        if (options is not null)
            rows.Add((Kind.Options, null, row++));
        rows.Add((Kind.Quit, null, row));
        _rows = [.. rows];
        int last = Array.FindIndex(_rows, r => r.Id is not null && r.Id == settings.LastGame && settings.ReadyFolder(r.Id) is not null);
        int ready = Array.FindIndex(_rows, r => r.Id is not null && settings.ReadyFolder(r.Id) is not null);
        _selected = _continue is not null ? 0 : last >= 0 ? last : ready >= 0 ? ready : Array.FindIndex(_rows, r => r.Kind == Kind.Add);
        if (problem is not null)
        {
            _report = SetupWrap(problem);
            _reportIsProblem = true;
        }
    }

    /// <summary>A font with no game glyphs: the readable font's characters, plus '_' and '\' for folder names.</summary>
    public static TextFont Font { get; } = MakeFont();

    private static TextFont MakeFont()
    {
        var glyphs = new byte[64 * 8];
        // '\' (0x5C, glyph 28) and '_' (0x5F, glyph 31): not in the readable font, both common in folder names.
        byte[] backslash = [0xC0, 0x60, 0x30, 0x18, 0x0C, 0x06, 0x00, 0x00];
        backslash.CopyTo(glyphs, 28 * 8);
        glyphs[31 * 8 + 7] = 0xFE;
        return new TextFont(glyphs) { Readable = ReadableFont.Instance };
    }

    /// <summary>
    /// The newest save of the player's for game <paramref name="id"/>: slots A–Z and the autosaves in the game's own save
    /// folder (<see cref="ModuleShell.SavesFolder"/>: PoR's is the root itself, Curse's <c>cotab/</c>, SotSB's
    /// <c>sotsb/</c>), by the time the file was written; the backups, the module's shipped saves and unreadable files are
    /// left out. Null when there is none.
    /// </summary>
    public static SaveEntry? NewestSave(string savesRoot, string id, ClientSettings settings)
    {
        if (GameProfiles.ById(id) is not { } game)
            return null;
        var folder = ModuleShell.Of(game).SavesFolder(savesRoot);
        if (!Directory.Exists(folder))
            return null;
        return new SaveBook(settings, folder).LoadEntries().Where(e => e.Area != "UNREADABLE")
            .OrderByDescending(e => e.Written).FirstOrDefault();
    }

    /// <summary>CONTINUE's game and save, or null when the row is not listed (tests).</summary>
    internal (string Id, SaveEntry Save)? Continue => _continue;

    /// <summary>The title picture behind the screen now, or null (tests).</summary>
    internal PorArtImage? TitleShown => _titleShown;

    /// <summary>The game whose title picture goes with the selected row: a game row's, CONTINUE's game; else none.</summary>
    private string? TitleGame => _rows[_selected] is { Kind: Kind.Game or Kind.Continue, Id: { } id } ? id : null;

    /// <summary>The selected row's label (tests).</summary>
    internal string SelectedLabel => Label(_rows[_selected]);

    /// <summary>The lines at the bottom: a scan's report or a problem (tests).</summary>
    internal IReadOnlyList<string> Report => _report;

    /// <summary>The running scan, if any (tests wait on it).</summary>
    internal Task<LibraryScanResult>? Scanning => _scan;

    /// <summary>Any game set up and its folder there.</summary>
    private bool AnyReady => _games.Any(g => _settings.ReadyFolder(g.Id) is not null);

    private static string Label((Kind Kind, string? Id, int Row) r) => r.Kind switch
    {
        Kind.Continue => "CONTINUE",
        Kind.Game => GameProfiles.ById(r.Id)!.Title.ToUpperInvariant(),
        Kind.Add => "ADD A GAME",
        Kind.Characters => "CHARACTER MANAGER",
        Kind.Options => "OPTIONS",
        _ => "QUIT",
    };

    /// <summary>The state line under a game's row.</summary>
    internal string State(string id)
    {
        if (!_settings.Games.TryGetValue(id, out var e) || e.Folder is not { Length: > 0 } folder)
            return e?.AmigaFolder is { Length: > 0 } ? "NOT SET UP (AMIGA DISKS FOUND)" : "NOT SET UP";
        if (!Directory.Exists(folder))
            return "FOLDER MISSING: " + FolderBrowser.Shorten(folder, Width - 18);
        return e.AmigaFolder is { Length: > 0 } a && Directory.Exists(a) ? "READY, AMIGA ART" : "READY";
    }

    private string Explanation((Kind Kind, string? Id, int Row) r) => r.Kind switch
    {
        Kind.Continue when _continue is ({ } id, { } save) => "LOAD THE NEWEST SAVE OF " +
            GameProfiles.ById(id)!.Title.ToUpperInvariant() + ": " + SlotName(save) + ", " + save.Area + ", SAVED " +
            save.Written.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ".",
        Kind.Game when _settings.ReadyFolder(r.Id!) is { } f => "PLAY " + Label(r) + " FROM " + FolderBrowser.Shorten(f, Width) + ". " +
            "SAVES AND CHARACTERS ARE KEPT FOR EACH GAME.",
        Kind.Game => "NOT SET UP: CHOOSE IT TO PICK ITS DOS FOLDER (OR A FOLDER ABOVE IT).",
        Kind.Add => "PICK A FOLDER: IT AND THE FOLDERS UNDER IT ARE SEARCHED FOR GOLD BOX GAMES (DOS) AND THEIR " +
            "UNPACKED AMIGA DISKS. NOTHING IN THEM IS CHANGED.",
        Kind.Characters => CharacterGame() is { } id
            ? "MOVE CHARACTERS BETWEEN GAMES, EXPORT AND IMPORT THEM. OPENS WITH " +
              GameProfiles.ById(id)!.Title.ToUpperInvariant() + "'S RULES."
            : "MOVE CHARACTERS BETWEEN GAMES. ADD A GAME FIRST: THE MANAGER USES ITS RULES.",
        Kind.Options => "THE OPTIONS AND KEYS, FOR EVERY GAME.",
        _ => "CLOSE OPENGOLDBOX.",
    };

    /// <summary>Every row's explanation as drawn (tests).</summary>
    internal IEnumerable<List<string>> Explanations => _rows.Select(r => SetupWrap(Explanation(r)));

    private static string SlotName(SaveEntry e) =>
        SaveBook.IsAutosave(e.Slot) ? "AUTOSAVE " + e.Slot : "SLOT " + char.ToUpperInvariant(e.Slot);

    /// <summary>The game the character manager opens with: the last played if ready, else the first ready.</summary>
    internal string? CharacterGame() =>
        _settings.LastGame is { } l && _settings.ReadyFolder(l) is not null ? l
        : _games.FirstOrDefault(g => _settings.ReadyFolder(g.Id) is not null)?.Id;

    private static List<string> SetupWrap(string text) => ScreenText.Wrap(text, Width);

    private void Do()
    {
        var r = _rows[_selected];
        switch (r.Kind)
        {
            case Kind.Continue when _continue is ({ } cid, { } save):
                _resume!(cid, save.Path);
                break;
            case Kind.Game when _settings.ReadyFolder(r.Id!) is not null:
                _play(r.Id!);
                break;
            case Kind.Game:
            case Kind.Add:
                OpenPicker();
                break;
            case Kind.Characters:
                if (CharacterGame() is { } id)
                    _characters(id);
                else
                    ShowReport(["ADD A GAME FIRST: THE CHARACTER MANAGER USES ITS RULES."]);
                break;
            case Kind.Options:
                _host.Push(_options!());
                break;
            default:
                _host.Quit();
                break;
        }
    }

    private void OpenPicker()
    {
        string start = _settings.Games.Values.Select(e => e.Folder).FirstOrDefault(f => f is { Length: > 0 } && Directory.Exists(f))
            is { } known && Directory.GetParent(known)?.FullName is { } parent && Directory.Exists(parent) ? parent : _start;
        _host.Push(new FolderPickerScreen(Font, _host, start, StartScan, "ADD A GAME: PICK A FOLDER", defaultLabel: null,
            writable: false, newFolder: false));
    }

    private void StartScan(string? dir)
    {
        if (dir is null)
            return;
        _scanFolder = dir;
        _scan = Task.Run(() => GameLibraryScan.Scan(dir));
        ShowReport(["SEARCHING " + FolderBrowser.Shorten(dir, Width - 10) + " ..."]);
    }

    private void ShowReport(List<string> lines, bool problem = false)
    {
        _report = lines.SelectMany(SetupWrap).ToList();
        if (_report.Count > NoteRows)
            _report = Shortened(lines, NoteRows);
        _reportIsProblem = problem;
    }

    /// <summary>A report longer than the note's rows: the FOUND: list as one count (the rows above say READY game by
    /// game), then the other lines; what still does not fit is counted on the last row.</summary>
    internal static List<string> Shortened(List<string> lines, int rows)
    {
        int games = lines.Count > 0 && lines[0] == GameLibraryScan.FoundLine
            ? lines.Skip(1).TakeWhile(l => l.EndsWith(')') && !l.StartsWith("ALSO ", StringComparison.Ordinal)).Count() : 0;
        var wrapped = (games == 0 ? lines : [$"FOUND {games} GAME{(games == 1 ? "" : "S")}", .. lines.Skip(1 + games)])
            .SelectMany(SetupWrap).ToList();
        if (wrapped.Count <= rows)
            return wrapped;
        return [.. wrapped.Take(rows - 1), $"AND {wrapped.Count - rows + 1} MORE LINES"];
    }

    /// <summary>A finished scan: the library updated and saved, its report shown, the cursor on a game it found.</summary>
    internal void FinishScan()
    {
        if (_scan is not { IsCompleted: true } done)
            return;
        _scan = null;
        if (!done.IsCompletedSuccessfully)
        {
            ShowReport(["COULD NOT SEARCH " + FolderBrowser.Shorten(_scanFolder, Width - 16) + ": "
                        + (done.Exception?.InnerException?.Message ?? "CANCELLED")], problem: true);
            return;
        }
        var lines = GameLibraryScan.Apply(done.Result, _settings);
        _saved();
        ShowReport(lines);
        if (done.Result.Found.FirstOrDefault(f => !f.Amiga) is { } first)
            _selected = Array.FindIndex(_rows, r => r.Id == first.Id);
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        int i = RowAt(click.Y / 8);
        if (i < 0)
            return null;
        _selected = i;
        return GameAction.Confirm;
    }

    public void Hover(int x, int y)
    {
        if (RowAt(y / 8) is >= 0 and var i)
            _selected = i;
    }

    /// <summary>The selectable row on text row <paramref name="textRow"/> (a game's state line counts as its row).</summary>
    private int RowAt(int textRow) => Array.FindIndex(_rows, r => textRow == r.Row || (r.Kind is Kind.Game or Kind.Continue && (textRow == r.Row + 1)));

    public void Update(ActionInput input)
    {
        FinishScan();
        if (!_autoAddDone)
        {
            _autoAddDone = true;
            if (!AnyReady && _scan is null)
            {
                OpenPicker();
                return;
            }
        }
        if (input.Pressed(GameAction.Cancel))
        {
            _host.Quit();
            return;
        }
        bool up = input.Pressed(GameAction.MenuUp), down = input.Pressed(GameAction.MenuDown);
        if (up)
            _selected = (_selected + _rows.Length - 1) % _rows.Length;
        if (down)
            _selected = (_selected + 1) % _rows.Length;
        // A report or problem stays until the cursor moves or a row is chosen; then the row's explanation shows.
        if ((up || down || input.Pressed(GameAction.Confirm)) && _scan is null)
        {
            _report = [];
            _reportIsProblem = false;
        }
        if (input.Pressed(GameAction.Confirm) && _scan is null)
            Do();
    }

    /// <summary>The selected game's title picture once read (else none), its dimmed palette put in when it changes.</summary>
    internal void PaintTitle(IndexedFrame f)
    {
        var picture = TitleGame is { } id && _titles.TryGetValue(id, out var t) && t.IsCompletedSuccessfully ? t.Result : null;
        if (picture is null || _titleRun is null)
        {
            _titleShown = null;
            return;
        }
        if (!ReferenceEquals(picture, _titleShown))
        {
            _titleBase = _titleRun(MenuTitles.Dimmed(picture.PaletteRgb));
            _titleShown = picture;
        }
        TitleScreen.Paint(f, picture, _titleBase);
    }

    /// <summary>A line of the menu; over a title picture with a black shadow one pixel down and right, to stay readable.</summary>
    private void Text(IndexedFrame f, int col, int row, string text, byte colour)
    {
        if (_titleShown is not null)
            Font.Draw(f, col * 8 + 1, row * 8 + 1, text, 0);
        Font.Draw(f, col * 8, row * 8, text, colour);
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        PaintTitle(f);
        Chrome.Box(f, 0, 0, 39, 24);
        Text(f, 2, 1, "OPENGOLDBOX", Chrome.White);
        Text(f, 14, 1, "CHOOSE A GAME", Chrome.Cyan);
        for (int i = 0; i < _rows.Length; i++)
        {
            var r = _rows[i];
            bool lit = i == _selected;
            Text(f, 3, r.Row, Label(r), lit ? Chrome.White : Chrome.Green);
            if (lit)
                Text(f, 1, r.Row, ">", Chrome.Yellow);
            if (r.Kind == Kind.Continue)
                Text(f, 5, r.Row + 1, GameProfiles.ById(r.Id)!.Title.ToUpperInvariant(), Chrome.Grey);
            if (r.Kind == Kind.Game)
            {
                var state = State(r.Id!);
                Text(f, 5, r.Row + 1, state, state.StartsWith("READY", StringComparison.Ordinal) ? Chrome.Grey : Chrome.LightRed);
            }
        }
        if (Coming is { } next)
        {
            int coming = _rows.Last(r => r.Kind == Kind.Game).Row + 2;
            Text(f, 3, coming, next + " (COMING)", Chrome.Grey);
        }
        var lines = _report.Count > 0 ? _report : SetupWrap(Explanation(_rows[_selected]));
        byte colour = _report.Count == 0 ? Chrome.Cyan : _reportIsProblem ? Chrome.LightRed : Chrome.Yellow;
        foreach (var (l, i) in lines.Take(NoteRows).Select((l, i) => (l, i)))
            Text(f, 2, NoteRow + i, l, colour);
    }
}

/// <summary>Text wrapping for the Client's own screens (40 columns, upper case).</summary>
public static class ScreenText
{
    /// <summary><paramref name="text"/> cut into lines of at most <paramref name="width"/> characters at spaces.</summary>
    public static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = word;
            while (w.Length > width)
            {
                if (line.Length > 0)
                {
                    lines.Add(line);
                    line = "";
                }
                lines.Add(w[..width]);
                w = w[width..];
            }
            if (line.Length == 0)
                line = w;
            else if (line.Length + 1 + w.Length <= width)
                line += " " + w;
            else
            {
                lines.Add(line);
                line = w;
            }
        }
        if (line.Length > 0)
            lines.Add(line);
        return lines;
    }
}

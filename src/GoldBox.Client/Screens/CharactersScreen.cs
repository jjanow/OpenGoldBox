using System.Globalization;
using GoldBox.Characters;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The character manager (PLAN.md section 5; docs/character-format.md), a Client screen reached from the controls
/// screen: the roster library's characters, taken in from the party menu's roster and the Client's saves, given back to
/// the party menu's roster (its Add lists them), checked against the game's rules, moved by a transfer set with every
/// change shown first, written as a DOS game's own files and taken in from a DOS game's folder
/// (CharactersScreen.Export.cs), deleted and undone. Not a screen of the original program. Keyboard, mouse and pad each work it
/// alone: up/down (keys, d-pad, stick, hover) pick a row, Confirm / a click chooses, Cancel / a right click goes back,
/// left/right page a long list.
/// </summary>
public sealed partial class CharactersScreen : IScreen
{
    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly CharacterLibrary _lib;
    private readonly string _partyRoster;
    private readonly string _saves;
    private readonly IRulesCheck? _check;

    /// <summary>What transfers may need (the Curse program for PoR → Curse; null when not given).</summary>
    public TransferContext Context { get; init; } = new();

    /// <summary>The rules check of a Curse character (from the Curse program), or null.</summary>
    public IRulesCheck? CotabCheck { get; init; }

    /// <summary>The rules check of a Champions of Krynn character (from its program or module), asked for once when a page
    /// first needs it; null: none.</summary>
    public Func<IRulesCheck?>? CokCheck { get; init; }

    /// <summary>The rules checks of a Silver Blades, a Pools of Darkness and a Death Knights character, asked for in the same way.</summary>
    public Func<IRulesCheck?>? GtsfCheck { get; init; }
    public Func<IRulesCheck?>? SotsbCheck { get; init; }
    public Func<IRulesCheck?>? PodCheck { get; init; }
    public Func<IRulesCheck?>? DkkCheck { get; init; }

    private readonly Dictionary<string, IRulesCheck?> _askedRules = [];
    private IRulesCheck? _cokRules;
    private bool _cokAsked;

    /// <summary>The save folders of the games besides the main one (each game's own): their saves and, in
    /// <c>characters/</c>, their rosters are taken in too.</summary>
    public IReadOnlyList<string> GameSaves { get; init; } = [];

    /// <summary>One page: a title, text lines, then the rows to choose from. <see cref="Steps"/>: rows whose value
    /// left / right (or a click on the − / + marks) step back and on (the editor); <see cref="Rebuild"/> makes the page
    /// again after a step, so its labels show the new values.</summary>
    private sealed record Page(string Title, IReadOnlyList<string> Lines, IReadOnlyList<(string Label, Action Run)> Rows,
        IReadOnlyList<string>? Header = null)
    {
        public IReadOnlyDictionary<int, Action<bool>>? Steps { get; init; }
        public Func<Page>? Rebuild { get; init; }
    }

    /// <summary>The columns of the editor's − and + marks on a step row.</summary>
    private const int MinusCol = 33, PlusCol = 36;

    private readonly Stack<Page> _pages = new();
    private int _selected;
    private int _top;
    private string _note = "";
    private string? _lastDeleted;

    private const int FirstRow = 3, LastRow = 20;

    public CharactersScreen(TextFont font, IScreenHost host, CharacterLibrary library, string partyRoster, string savesFolder,
        IRulesCheck? check)
    {
        _font = font;
        _host = host;
        _lib = library;
        _partyRoster = partyRoster;
        _saves = savesFolder;
        _check = check;
        _pages.Push(Main());
    }

    private Page Current => _pages.Peek();

    /// <summary>The line at the bottom: what the last action did.</summary>
    public string? Note => _note;

    /// <summary>The label of the selected row (tests).</summary>
    public string SelectedLabel => Current.Rows[_selected].Label;

    /// <summary>The title of the page shown (tests).</summary>
    public string CurrentTitle => Current.Title;

    /// <summary>The page's text lines (tests).</summary>
    public IReadOnlyList<string> CurrentLines => Current.Lines;

    // ---------------------------------------------------------------------------------------------------------------
    // Pages
    // ---------------------------------------------------------------------------------------------------------------

    private Page Main()
    {
        var rows = new List<(string, Action)>();
        foreach (var c in _lib.List())
        {
            var id = c.Id;
            rows.Add((ListRow(c), () => Open(Character(id))));
        }
        rows.Add(("TAKE IN THE PARTY MENU ROSTER", ImportRoster));
        rows.Add(("TAKE IN THE CLIENT SAVES", ImportSaves));
        rows.Add(("TAKE IN A GAME FOLDER", ImportGameFolder));
        rows.Add(("EXPORT A SAVE GAME", ExportSaves));
        if (_lastDeleted is { } del)
            rows.Add(("UNDO THE DELETE", () => Undo(del)));
        rows.Add(("BACK", Back));
        return new Page("CHARACTER MANAGER", [], rows, ["NAME", "RACE", "CLASS"]);
    }

    private static string ListRow(CharacterDocument c)
    {
        string name = Fit(c.Name.ToUpperInvariant(), 15);
        string race = Fit(ShortRace(c.Race ?? ""), 9);
        string cls = string.Join("/", c.Classes.Select(x => Short(x.Class) + x.Level.ToString(CultureInfo.InvariantCulture)));
        return $"{name,-16}{race,-10}{Fit(cls, 11)}";
    }

    /// <summary>The race in the list's nine columns (Krynn's names are longer).</summary>
    private static string ShortRace(string race) => race switch
    {
        "silvanesti-elf" => "SILV ELF", "qualinesti-elf" => "QUAL ELF", "mountain-dwarf" => "MTN DWARF",
        "hill-dwarf" => "HILLDWARF", _ => race.ToUpperInvariant(),
    };

    /// <summary>Class initials as the game's lists show them.</summary>
    private static string Short(string cls) => cls switch
    {
        "cleric" => "C", "druid" => "D", "fighter" => "F", "paladin" => "P", "ranger" => "R", "magic-user" => "M",
        "thief" => "T", "monk" => "MO", "knight" => "K", _ => cls[..1].ToUpperInvariant(),
    };

    private Page Character(string id)
    {
        var c = _lib.Get(id) ?? throw new InvalidOperationException($"character {id} is gone");
        var lines = Details(c);
        var rows = new List<(string, Action)>();
        if (c.Native?.Format is null or PorCharacterCodec.FormatId)
            rows.Add(("ADD TO THE PARTY MENU ROSTER", () => ToRoster(c)));
        if (CheckFor(c) is not null)
            rows.Add(("CHECK THE RULES", () => Open(CheckPage(c))));
        foreach (var target in Transfers.BuiltIn.Keys.Where(t => Transfers.Offered(t, c.Native?.Format)))
            rows.Add(($"TRANSFER TO {target.ToUpperInvariant()}", () => Open(TransferPage(c, target))));
        rows.Add(("EXPORT TO GAME FILES", () => Open(ExportGames(c))));
        rows.Add(("HISTORY", () => Open(HistoryPage(c))));
        rows.Add(("EDIT", () => Open(EditPage(c))));
        if (_lib.Versions(c.Id).Count > 0)
            rows.Add(("UNDO THE LAST CHANGE", () => Undo(c.Id)));
        rows.Add(("DELETE", () => Open(new Page("DELETE " + c.Name.TrimEnd().ToUpperInvariant() + "?",
            ["THE LIBRARY KEEPS A COPY: UNDO", "ON THE LIST BRINGS IT BACK."],
            [("YES, DELETE", () => Delete(c)), ("NO", Back)]))));
        rows.Add(("BACK", Back));
        return new Page(c.Name.ToUpperInvariant(), lines, rows);
    }

    private static List<string> Details(CharacterDocument c)
    {
        var a = c.Abilities;
        string str = a.StrExc > 0 ? $"{a.Str}/{(a.StrExc == 100 ? "00" : a.StrExc.ToString("D2", CultureInfo.InvariantCulture))}" : $"{a.Str}";
        List<string> krynn = c.Krynn is { } k ? [Fit(string.Join("  ", CharacterCli.KrynnTerms(k)).ToUpperInvariant(), 36)] : [];
        var money = c.Money.Where(m => m.Value != 0).Select(m => $"{m.Key.ToUpperInvariant()} {m.Value}").ToList();
        return
        [
            $"{c.Race} {c.Gender} {c.Alignment}".ToUpperInvariant(),
            string.Join(" ", c.Classes.Select(x => $"{x.Class} {x.Level}")).ToUpperInvariant(),
            .. krynn,
            $"STR {str} INT {a.Int} WIS {a.Wis} DEX {a.Dex}",
            $"CON {a.Con} CHA {a.Cha}  AGE {c.Age}",
            $"HP {c.HitPoints.Current}/{c.HitPoints.Max}  XP {c.Experience}  {c.Status.ToUpperInvariant()}",
            Fit(money.Count > 0 ? string.Join(" ", money) : "NO MONEY", 36),
            $"{c.Items.Count} ITEMS  {c.Effects.Count} EFFECTS  {c.Spells?.Known.Count ?? 0} SPELLS",
            $"FROM {(c.Native?.Format ?? "THE MANAGER").ToUpperInvariant()}{(c.Edited ? "  EDITED" : "")}",
        ];
    }

    private Page CheckPage(CharacterDocument c)
    {
        var check = CheckFor(c)!;
        var issues = check.Check(c);
        var lines = issues.Count == 0
            ? new List<string> { $"LEGAL UNDER {check.Rules.ToUpperInvariant()} RULES." }
            : [.. issues.SelectMany(i => Wrap($"{i.Severity.ToUpperInvariant()}: {i.Field.ToUpperInvariant()}: {i.Message.ToUpperInvariant()}"))];
        return new Page($"{check.Rules.ToUpperInvariant()} RULES: {c.Name.TrimEnd().ToUpperInvariant()}", lines, [("BACK", Back)]);
    }

    private IRulesCheck? CheckFor(CharacterDocument c) => RulesFor(c.Native?.Format ?? PorCharacterCodec.FormatId);

    private Page TransferPage(CharacterDocument c, string target)
    {
        TransferResult r;
        try
        {
            r = Transfers.Apply(c, target, Context);
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            return new Page("TRANSFER", [.. Wrap(e.Message.ToUpperInvariant())], [("BACK", Back)]);
        }
        var lines = r.Changes.Count == 0 ? ["NOTHING CHANGES."] : r.Changes.SelectMany(x => Wrap(x.ToUpperInvariant())).ToList();
        return new Page($"TO {target.ToUpperInvariant()}: {c.Name.TrimEnd().ToUpperInvariant()}", lines,
        [
            ("APPLY", () =>
            {
                _lib.Put(r.Character, "transfer", target, $"{r.Changes.Count} changes");
                Back();
                Refresh(c.Id);
                _note = $"{c.Name.TrimEnd().ToUpperInvariant()} MOVED TO {target.ToUpperInvariant()}.";
            }),
            ("CANCEL", Back),
        ]);
    }

    private Page HistoryPage(CharacterDocument c) =>
        new("HISTORY: " + c.Name.ToUpperInvariant(),
            c.History.Count == 0 ? ["NONE."] : [.. c.History.SelectMany(h => Wrap($"{h.At[..10]} {h.Event} {h.Target}".ToUpperInvariant()))],
            [("BACK", Back)]);

    // ---------------------------------------------------------------------------------------------------------------
    // Actions
    // ---------------------------------------------------------------------------------------------------------------

    private void Open(Page p)
    {
        _pages.Push(p);
        _selected = 0;
        _top = 0;
    }

    private void Back()
    {
        if (_pages.Count == 1)
        {
            _host.Pop();
            return;
        }
        _pages.Pop();
        _selected = 0;
        _top = 0;
        if (Current.Rebuild is { } make) // an editor page: its labels show the values changed below it
        {
            _pages.Pop();
            _pages.Push(make());
        }
    }

    /// <summary>Rebuilds the main list and, when open, the character's page (after a change).</summary>
    private void Refresh(string? id)
    {
        var stack = _pages.Reverse().ToList();
        _pages.Clear();
        _pages.Push(Main());
        if (id is not null && stack.Count > 1 && _lib.Get(id) is not null)
            _pages.Push(Character(id));
        _selected = Math.Min(_selected, Current.Rows.Count - 1);
    }

    private void ImportRoster()
    {
        _takenNow.Clear();
        int n = 0, same = 0;
        var roster = new GoldBox.Data.Por.PorRoster(_partyRoster);
        foreach (var name in roster.Entries(null))
            if (PorCharacterFiles.ReadEngineRoster(_partyRoster, name) is { } native)
                n += Take(new PorCharacterCodec().Decode(native), "party menu roster", ref same);
        // the other games' rosters are the games' own files (NAME.GUY, NAME.WHO)
        foreach (var dir in GameSaves.Select(d => Path.Combine(d, "characters")).Where(d => d != _partyRoster && Directory.Exists(d)))
            foreach (var (file, c) in CharacterImport.ReadGameFolder(dir))
                n += Take(c, Path.GetFileName(file), ref same);
        Refresh(null);
        _note = $"{n} TAKEN IN, {same} ALREADY THERE.";
    }

    private void ImportSaves()
    {
        _takenNow.Clear();
        int n = 0, same = 0;
        foreach (var dir in GameSaves.Prepend(_saves).Distinct().Where(Directory.Exists))
            foreach (var f in Directory.EnumerateFiles(dir, "*.json").Order(StringComparer.Ordinal))
            {
                try
                {
                    foreach (var c in CharacterImport.Read(f))
                        n += Take(c, Path.GetFileName(f), ref same);
                }
                catch (Exception e) when (e is FormatException or IOException or System.Text.Json.JsonException
                                              or InvalidOperationException or UnauthorizedAccessException)
                {
                    // not a save the manager reads
                }
            }
        Refresh(null);
        _note = $"{n} TAKEN IN, {same} ALREADY THERE.";
    }

    /// <summary>The characters the running import has added.</summary>
    private readonly HashSet<string> _takenNow = [];

    private int Take(CharacterDocument c, string from, ref int same)
    {
        if (_lib.FindSame(c) is { } known)
        {
            // the same character twice in one folder (a save and a roster file) was not there before this import
            if (!_takenNow.Contains(known.Id))
                same++;
            return 0;
        }
        _takenNow.Add(_lib.Put(c, "import", c.Native?.Format, from).Id);
        return 1;
    }

    private void ToRoster(CharacterDocument c)
    {
        try
        {
            PorCharacterFiles.WriteEngineRoster(_partyRoster, c);
            _lib.Put(c, "export", "por-party-roster");
            Refresh(c.Id);
            _note = $"{c.Name.TrimEnd().ToUpperInvariant()} IS IN THE PARTY MENU ROSTER.";
        }
        catch (Exception e) when (e is FormatException or IOException)
        {
            _note = Fit(e.Message.ToUpperInvariant(), 37);
        }
    }

    private void Delete(CharacterDocument c)
    {
        _lib.Delete(c.Id);
        _lastDeleted = c.Id;
        _pages.Clear();
        _pages.Push(Main());
        _selected = 0;
        _note = $"{c.Name.TrimEnd().ToUpperInvariant()} DELETED.";
    }

    private void Undo(string id)
    {
        var back = _lib.Undo(id);
        if (id == _lastDeleted)
            _lastDeleted = null;
        Refresh(id);
        _note = back is null ? "NOTHING TO UNDO." : $"{back.Name.TrimEnd().ToUpperInvariant()} RESTORED.";
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Input
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>The rows the list shows at once (below the text lines).</summary>
    private int Visible => Math.Max(1, LastRow - ListTop + 1 - (Scrolls ? 1 : 0));
    private int ListTop => FirstRow + (Current.Header is null ? 0 : 1) + (Current.Lines.Count == 0 ? 0 : Math.Min(Current.Lines.Count, 12) + 1);
    private bool Scrolls => Current.Rows.Count > LastRow - ListTop + 1;
    private int MoreRow => ListTop + Visible;

    private int? RowOf(int i)
    {
        int l = i - _top;
        return l >= 0 && l < Visible ? ListTop + l : null;
    }

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (Scrolls && click.Y / 8 == MoreRow)
        {
            PageDown();
            return null;
        }
        for (int i = 0; i < Current.Rows.Count; i++)
            if (RowOf(i) is { } r && click.Y / 8 == r)
            {
                _selected = i;
                if (Current.Steps?.GetValueOrDefault(i) is { } step && click.X / 8 >= MinusCol - 1)
                {
                    Step(step, click.X / 8 >= PlusCol - 1);
                    return null;
                }
                return GameAction.Confirm;
            }
        return null;
    }

    public void Hover(int x, int y)
    {
        for (int i = 0; i < Current.Rows.Count; i++)
            if (RowOf(i) is { } r && y / 8 == r)
                _selected = i;
    }

    private void PageDown() => _top = _top + Visible >= Current.Rows.Count ? 0 : Math.Min(_top + Visible, Current.Rows.Count - Visible);

    private void PageUp() => _top = _top == 0 ? Math.Max(0, Current.Rows.Count - Visible) : Math.Max(0, _top - Visible);

    public void Update(ActionInput input)
    {
        int n = Current.Rows.Count;
        if (Current.Steps?.GetValueOrDefault(_selected) is { } step
            && (input.Pressed(GameAction.MenuLeft) || input.Pressed(GameAction.MenuRight)))
        {
            Step(step, input.Pressed(GameAction.MenuRight));
            return;
        }
        if (input.Pressed(GameAction.MenuUp))
            _selected = (_selected + n - 1) % n;
        if (input.Pressed(GameAction.MenuDown))
            _selected = (_selected + 1) % n;
        if (Scrolls && input.Pressed(GameAction.MenuRight))
        {
            PageDown();
            _selected = _top;
        }
        if (Scrolls && input.Pressed(GameAction.MenuLeft))
        {
            PageUp();
            _selected = _top;
        }
        if (_selected < _top)
            _top = _selected;
        else if (_selected >= _top + Visible)
            _top = _selected - Visible + 1;
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls))
        {
            _note = "";
            Back();
            return;
        }
        if (input.Pressed(GameAction.Confirm))
        {
            _note = "";
            Current.Rows[_selected].Run();
            input.Swallow();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        var p = Current;
        Chrome.Text(f, _font, 2, 1, Fit(p.Title, 36), Chrome.White);
        int row = FirstRow;
        if (p.Header is { } h)
        {
            Chrome.Text(f, _font, 2, row, h[0], Chrome.Grey);
            Chrome.Text(f, _font, 18, row, h[1], Chrome.Grey);
            Chrome.Text(f, _font, 28, row, h[2], Chrome.Grey);
            row++;
        }
        foreach (var line in p.Lines.Take(12))
            Chrome.Text(f, _font, 2, row++, Fit(line, 36), Chrome.Green);
        for (int i = 0; i < p.Rows.Count; i++)
            if (RowOf(i) is { } r)
                Chrome.Text(f, _font, 2, r, Fit(p.Rows[i].Label, 36), i == _selected ? Chrome.White : Chrome.Cyan);
        if (RowOf(_selected) is { } sel)
            Chrome.Text(f, _font, 1, sel, ">", Chrome.Yellow);
        if (p.Steps is { } steps)
            foreach (var i in steps.Keys)
                if (RowOf(i) is { } r)
                {
                    Chrome.Text(f, _font, MinusCol, r, "-", Chrome.Yellow);
                    Chrome.Text(f, _font, PlusCol, r, "+", Chrome.Yellow);
                }
        if (Scrolls)
            Chrome.Text(f, _font, 2, MoreRow, $"MORE ({_top + 1}-{Math.Min(_top + Visible, p.Rows.Count)} OF {p.Rows.Count})", Chrome.Grey);
        var b = input.Bindings;
        string help = input.LastDevice switch
        {
            InputDevice.Gamepad => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Gamepad)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Gamepad)} BACK",
            InputDevice.Mouse => "CLICK TO CHOOSE  RIGHT CLICK: BACK",
            _ => $"{PromptLabels.For(b, GameAction.Confirm, InputDevice.Keyboard)} CHOOSE  {PromptLabels.For(b, GameAction.Cancel, InputDevice.Keyboard)} BACK",
        };
        Chrome.Text(f, _font, 2, 22, Fit(help, 37), Chrome.Grey);
        if (_note.Length > 0)
            Chrome.Text(f, _font, 2, 23, Fit(_note, 37), Chrome.Yellow);
    }

    private static IEnumerable<string> Wrap(string s, int width = 36)
    {
        while (s.Length > width)
        {
            int cut = s.LastIndexOf(' ', width);
            if (cut <= 0)
                cut = width;
            yield return s[..cut];
            s = s[cut..].TrimStart();
        }
        yield return s;
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;
}

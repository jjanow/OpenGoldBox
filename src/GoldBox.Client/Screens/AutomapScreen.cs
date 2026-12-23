using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Games;

namespace GoldBox.Client.Screens;

/// <summary>
/// The automap screen (phase 6 lane B, docs/automap.md; GBC feature 4, no original has it), opened from the command
/// line by <see cref="GameAction.Automap"/>. Left: the map (16 × 16 cells of 12 pixels) with the squares seen, the walls
/// and doors of those squares, the party's arrow and the cursor; or, on the overland, the overland in miniature with the
/// party's place. Right: the map's name, the party's square, the cursor square's note, the commands (clickable) and
/// the help in the device used last.
/// <list type="bullet">
/// <item>Cursor: the menu directions (arrows, D-pad, left stick) or pointing with the mouse.</item>
/// <item>Note: Confirm (Enter, A, a click on the square) edits the cursor square's note: its ID (3 characters), then
/// its text, typed or picked on a <see cref="CharGrid"/>; an empty ID and text removes it.</item>
/// <item>Overlay: <see cref="GameAction.Search"/> (S, X) cycles NOTES / NONE.</item>
/// <item>Export: <see cref="GameAction.View"/> (V, Start) writes the map as a PNG (<see cref="AutomapSession.Export"/>).</item>
/// <item>Maps: <see cref="GameAction.PreviousMember"/> / <see cref="GameAction.NextMember"/> (Home / End, LB / RB)
/// page through the recorded maps (and the overland while the party is on it).</item>
/// <item>Back: Cancel, the AUTOMAP action again, or a right click.</item>
/// </list>
/// The program's limit: where it refuses the Area map ($49FB ≠ 0) the party's own map is not shown unless MAP
/// EVERYWHERE is on; other maps show when they were seen where the area map is allowed (the overland too).
/// </summary>
public sealed partial class AutomapScreen : IScreen
{
    public const int MapX = 4, MapY = 4, Cell = 12, PanelCol = 25, PanelCols = 15;
    private const int OverlandView = -1;

    /// <summary>A stitched area's view: <see cref="StitchedBase"/> − the script id (below the overland's).</summary>
    private const int StitchedBase = -1000;

    private static int StitchedView(int area) => StitchedBase - area;

    /// <summary>The stitched area of a view, or null.</summary>
    public static int? StitchedArea(int? view) => view is <= StitchedBase and var v ? StitchedBase - v : null;
    private const int OverlayRow = 11, NextRow = 12, PrevRow = 13, ExportRow = 14, NoteRow = 15, BackRow = 16, HelpRow = 18;

    private readonly AutomapSession _session;
    private readonly IGameSession _game;
    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly OverlandArt? _overlandArt;
    private readonly List<int> _views = [];
    private int _view;
    private int _cx, _cy;

    /// <summary>A stitched area's window: its first big-map square (it scrolls when the cursor leaves it).</summary>
    private int _wx, _wy;
    private string _notice = "";

    /// <summary>The note being edited: step 0 the ID, step 1 the text, and the ID typed at step 0.</summary>
    private (int Step, CharGrid Grid, string Id)? _edit;

    public const int GridRow = 11;

    public AutomapScreen(AutomapSession session, IGameSession game, TextFont font, IScreenHost host, OverlandArt? overland = null)
    {
        _session = session;
        _game = game;
        _font = font;
        _host = host;
        _overlandArt = overland;
        session.Tracker.RecordNow();
        int? current = AutomapSession.CurrentMap(game);
        if (game.OverlandSquare is not null && session.AllowedHere(game))
            _views.Add(OverlandView);
        foreach (int id in session.State.MapIds)
            if (session.Shows(id) && session.MapOf(game, id) is not null)
                _views.Add(id);
        if (session.ShowsStitched)
            foreach (int area in session.State.StitchedIds)
                _views.Add(StitchedView(area));
        var stitched = session.StitchedHere(game);
        if (stitched is var (here, _, _, _))
        {
            // A stitched area: its big map stands for the party's map, not the 16 × 16 one it is laid over.
            if (current is { } raw)
                _views.Remove(raw);
            if (!_views.Contains(StitchedView(here)))
                _views.Add(StitchedView(here));
            current = StitchedView(here);
        }
        else if (current is { } c && session.AllowedHere(game) && !_views.Contains(c))
            _views.Add(c);
        else if (current is { } refused && !session.AllowedHere(game))
            _views.Remove(refused); // the program shows no map here: not this map either, whatever was seen of it before
        _views.Sort();
        _view = current is { } cur && _views.IndexOf(cur) is >= 0 and var i ? i : 0;
        var p = game.Memory.Position;
        (_cx, _cy) = OnSide(p.X, p.Y);
        CursorToParty();
        if (_views.Count == 0)
            _notice = "NO MAP HERE";
    }

    /// <summary>The map or the overland shown (<see cref="OverlandView"/>), or null when there is none.</summary>
    public int? Shown => _views.Count > 0 ? _views[_view] : null;

    public (int X, int Y) Cursor => (_cx, _cy);

    public bool Editing => _edit is not null;

    public string Notice => _notice;

    private bool OnMap => Shown is >= 0 || Stitched is not null;

    /// <summary>The stitched area shown, or null.</summary>
    private int? Stitched => StitchedArea(Shown);

    /// <summary>The sides of the map shown, in squares: its own, or a stitched area's 100.</summary>
    private (int Width, int Height) Side => Stitched is not null ? (AutomapStitchedRecord.Size, AutomapStitchedRecord.Size)
        : Shown is >= 0 and var id && _session.MapOf(_game, id) is { } m ? (m.Width, m.Height) : (AreaMap.Size, AreaMap.Size);

    /// <summary>The first square of the window on a map that does not fit (0, 0 on a 16 × 16 map).</summary>
    public (int X, int Y) Window => (_wx, _wy);

    /// <summary>The cursor on the party's square when the map shown is the party's (else where it was), the window
    /// around it.</summary>
    private void CursorToParty()
    {
        var p = _game.Memory.Position;
        if (Stitched is { } area)
        {
            if (_session.StitchedHere(_game) is var (a, x, y, _) && a == area)
                (_cx, _cy) = (x, y);
            else if (_session.State.Stitched(area) is { } r && FirstSquare(r) is var (fx, fy))
                (_cx, _cy) = (fx, fy);
        }
        else if (Shown == AutomapSession.CurrentMap(_game) || _cx >= Side.Width || _cy >= Side.Height)
            (_cx, _cy) = OnSide(p.X, p.Y);
        _wx = AutomapRender.WindowStart(_cx, AutomapRender.Span, Side.Width);
        _wy = AutomapRender.WindowStart(_cy, AutomapRender.Span, Side.Height);
    }

    /// <summary>The square on the map shown: past a 16 × 16 map's edge the view wraps.</summary>
    private (int X, int Y) OnSide(int x, int y)
    {
        var (w, h) = Side;
        return (w, h) == (AreaMap.Size, AreaMap.Size) ? (x & 15, y & 15) : (Math.Clamp(x, 0, w - 1), Math.Clamp(y, 0, h - 1));
    }

    private static (int X, int Y)? FirstSquare(AutomapStitchedRecord r)
    {
        for (int y = 0; y < AutomapStitchedRecord.Size; y++)
            for (int x = 0; x < AutomapStitchedRecord.Size; x++)
                if (r.Visited(x, y))
                    return (x, y);
        return null;
    }

    private AutomapNote? NoteAtCursor() => Stitched is { } area
        ? _session.State.Stitched(area)?.Note(_cx, _cy)
        : _session.State.Map(Shown!.Value)?.Note(_cx, _cy);

    /// <summary>
    /// The panel's title, rows 0 and 1: AUTOMAP, OVERLAND or the view's name. A long stitched name ("AREA 53 PART 2
    /// LEVEL 1", s173) is wrapped onto row 1 (free) instead of running off the 40-column screen.
    /// </summary>
    // one column less than the panel: the PARTY panel starts right after it
    public IReadOnlyList<string> TitleLines => Wrap(Shown switch
    {
        null => "AUTOMAP",
        OverlandView => "OVERLAND",
        _ => ViewName,
    }, PanelCols - 1).Take(2).ToList();

    /// <summary>The view's name, also the title (<see cref="TitleLines"/>).</summary>
    private string ViewName => Stitched is { } area ? AutomapSession.AreaTitle(_game, area) : AutomapSession.MapTitle(_game, Shown!.Value);

    // ---------------------------------------------------------------------------------------------------------------
    // Input
    // ---------------------------------------------------------------------------------------------------------------

    public GameAction? MapClick(ScreenClick click)
    {
        if (DebugClick(click, out var debugAction))
            return debugAction; // the debug tools' entry and rows (AutomapScreen.Debug.cs)
        if (_edit is { } e)
        {
            if (click.Right && e.Grid.Typed.Length == 0)
                return GameAction.Cancel;
            if (e.Grid.Click(click) == true)
                Finish();
            return null;
        }
        if (click.Right)
            return GameAction.Cancel;
        if (SquareAt(click.X, click.Y) is var (x, y))
        {
            (_cx, _cy) = (x, y);
            return GameAction.Confirm;
        }
        if (click.X / 8 >= PanelCol)
            return (click.Y / 8) switch
            {
                OverlayRow => GameAction.Search,
                NextRow => GameAction.NextMember,
                PrevRow => GameAction.PreviousMember,
                ExportRow => GameAction.View,
                NoteRow => GameAction.Confirm,
                BackRow => GameAction.Cancel,
                _ => null,
            };
        return null;
    }

    public void Hover(int x, int y)
    {
        if (_eventEntry is { } ev)
            ev.Hover(x, y);
        else if (_edit is { } e)
            e.Grid.Hover(x, y);
        else if (SquareAt(x, y) is var (sx, sy))
            (_cx, _cy) = (sx, sy);
    }

    private (int X, int Y)? SquareAt(int px, int py)
    {
        if (!OnMap)
            return null;
        int x = (px - MapX) / Cell, y = (py - MapY) / Cell;
        var (wx, wy) = Window;
        return px >= MapX && py >= MapY && x < AutomapRender.Span && y < AutomapRender.Span && x + wx < Side.Width && y + wy < Side.Height
            ? (x + wx, y + wy) : null;
    }

    public void Update(ActionInput input)
    {
        if (_eventEntry is not null)
        {
            EventEntryUpdate(input);
            return;
        }
        if (_edit is not null)
        {
            EditUpdate(input);
            return;
        }
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Automap))
        {
            _host.Pop();
            return;
        }
        if (DebugUpdate(input))
            return;
        if (input.Pressed(GameAction.MenuLeft)) Move(-1, 0);
        if (input.Pressed(GameAction.MenuRight)) Move(1, 0);
        if (input.Pressed(GameAction.MenuUp)) Move(0, -1);
        if (input.Pressed(GameAction.MenuDown)) Move(0, 1);
        if (input.Pressed(GameAction.NextMember)) Page(1);
        else if (input.Pressed(GameAction.PreviousMember)) Page(-1);
        if (input.Pressed(GameAction.Search))
        {
            _session.NextOverlay();
            _notice = "";
        }
        if (input.Pressed(GameAction.View))
            Export();
        if (input.Pressed(GameAction.Confirm) && OnMap)
            StartEdit();
    }

    private void Move(int dx, int dy)
    {
        if (!OnMap)
            return;
        _cx = Math.Clamp(_cx + dx, 0, Side.Width - 1);
        _cy = Math.Clamp(_cy + dy, 0, Side.Height - 1);
        // The window scrolls to keep the cursor inside.
        _wx = Math.Clamp(_wx, _cx - AreaMap.Size + 1, _cx);
        _wy = Math.Clamp(_wy, _cy - AreaMap.Size + 1, _cy);
    }

    private void Page(int d)
    {
        if (_views.Count == 0)
            return;
        _view = (_view + d + _views.Count) % _views.Count;
        _notice = "";
        CursorToParty();
    }

    private void Export()
    {
        if (Stitched is { } area)
        {
            try
            {
                var path = _session.ExportStitched(_game, area);
                _notice = "SAVED " + Path.GetFileName(path).ToUpperInvariant();
                LastExport = path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _notice = "EXPORT FAILED";
                Console.Error.WriteLine("automap export: " + e.Message);
            }
            return;
        }
        if (Shown is not (>= 0 and var id))
        {
            _notice = "MAPS ONLY";
            return;
        }
        try
        {
            var path = _session.Export(_game, id);
            _notice = "SAVED " + Path.GetFileName(path).ToUpperInvariant();
            LastExport = path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _notice = "EXPORT FAILED";
            Console.Error.WriteLine("automap export: " + e.Message);
        }
    }

    /// <summary>The last PNG written from this screen (for the tests and the notice).</summary>
    public string? LastExport { get; private set; }

    private void StartEdit()
    {
        var note = NoteAtCursor();
        _edit = (0, new CharGrid(CharGrid.Letters, GridRow, AutomapState.IdLength) { Typed = note?.Id ?? "" }, "");
    }

    private void EditUpdate(ActionInput input)
    {
        var e = _edit!.Value;
        switch (e.Grid.Edit(input))
        {
            case true:
                Finish();
                break;
            case false:
                _edit = null; // given up: the note stays as it was
                break;
        }
    }

    private void Finish()
    {
        var e = _edit!.Value;
        if (e.Step == 0)
        {
            var note = NoteAtCursor();
            _edit = (1, new CharGrid(CharGrid.Letters, GridRow, AutomapState.TextLength) { Typed = note?.Text ?? "" }, e.Grid.Typed);
            return;
        }
        if (Stitched is { } area)
            _session.State.SetStitchedNote(area, _cx, _cy, e.Id, e.Grid.Typed);
        else
        {
            if (_session.MapOf(_game, Shown!.Value) is { } map)
                _session.State.SetNote(map, _cx, _cy, e.Id, e.Grid.Typed);
        }
        _edit = null;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Drawing
    // ---------------------------------------------------------------------------------------------------------------

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        if (_eventEntry is not null)
        {
            DrawEventEntry(f, input);
            return;
        }
        if (_edit is { } e)
        {
            DrawEdit(f, e, input);
            return;
        }
        var titleLines = TitleLines;
        for (int i = 0; i < titleLines.Count; i++)
            Chrome.Text(f, _font, PanelCol, i, titleLines[i], Chrome.White);
        var p = _game.Memory.Position;
        if (Shown == OverlandView && _game.OverlandSquare is var (ox, oy) && _game.Content.Overland() is { } om)
        {
            AutomapRender.DrawOverland(f, 10, 28, 4, om, t => _overlandArt?.Art.Tile(t)?.Pixels, _game.Memory.Read, (ox, oy),
                Environment.TickCount64 / 400 % 2 == 0);
            var (sx, sy) = _game.Square;
            Chrome.Text(f, _font, PanelCol, 2, $"PARTY {sx},{sy}", Chrome.Green);
        }
        else if (Stitched is { } area)
        {
            var here = _session.StitchedHere(_game) is var (a, bx, by, bf) && a == area ? (bx, by, bf) : ((int, int, int)?)null;
            _session.State.Read(s =>
            {
                AutomapRender.DrawStitched(f, MapX, MapY, Cell, AreaMap.Size, AreaMap.Size, _wx, _wy, s.Stitched(area),
                    _session.Settings.AutomapReveal, here, (_cx, _cy), _session.Overlay);
                return 0;
            });
            if (here is var (hx, hy, hf))
                Chrome.Text(f, _font, PanelCol, 2, $"PARTY {hx},{hy} {Facing.Letter(hf)}", Chrome.Green);
            Chrome.Text(f, _font, PanelCol, 4, $"SQUARE {_cx},{_cy}", Chrome.Yellow);
            DrawNote(f, _session.State.Stitched(area)?.Note(_cx, _cy));
        }
        else if (Shown is >= 0 and var id && _session.MapOf(_game, id) is { } map)
        {
            bool party = AutomapSession.CurrentMap(_game) == id;
            _session.State.Read(s =>
            {
                AutomapRender.DrawMap(f, MapX, MapY, Cell, map, s.Map(id), _session.Settings.AutomapReveal,
                    party ? (p.X, p.Y, p.Facing) : null, (_cx, _cy), _session.Overlay, Window);
                return 0;
            });
            if (party)
                Chrome.Text(f, _font, PanelCol, 2, $"PARTY {p.X},{p.Y} {Facing.Letter(p.Facing)}", Chrome.Green);
            Chrome.Text(f, _font, PanelCol, 4, $"SQUARE {_cx},{_cy}", Chrome.Yellow);
            DrawNote(f, _session.State.Map(id)?.Note(_cx, _cy));
        }
        else
            Chrome.Text(f, _font, 3, 11, "NO MAP HERE", Chrome.Cyan);

        Chrome.Text(f, _font, PanelCol, OverlayRow, "OVERLAY: " + _session.Overlay.ToString().ToUpperInvariant(), Chrome.Green);
        Chrome.Text(f, _font, PanelCol, NextRow, "NEXT MAP", _views.Count > 1 ? Chrome.Green : Chrome.Grey);
        Chrome.Text(f, _font, PanelCol, PrevRow, "PREVIOUS MAP", _views.Count > 1 ? Chrome.Green : Chrome.Grey);
        Chrome.Text(f, _font, PanelCol, ExportRow, "EXPORT PNG", OnMap ? Chrome.Green : Chrome.Grey);
        Chrome.Text(f, _font, PanelCol, NoteRow, "EDIT NOTE", OnMap ? Chrome.Green : Chrome.Grey);
        Chrome.Text(f, _font, PanelCol, BackRow, "BACK", Chrome.Green);
        if (DebugOn)
            DrawDebug(f, input); // in place of the help (AutomapScreen.Debug.cs)
        else
            DrawHelp(f, input);
        var notice = Wrap(_notice, PanelCols);
        for (int i = 0; i < Math.Min(2, notice.Count); i++)
            Chrome.Text(f, _font, PanelCol, 23 + i, notice[i], Chrome.Yellow);
    }

    private void DrawNote(IndexedFrame f, AutomapNote? n)
    {
        if (n is null)
            return;
        Chrome.Text(f, _font, PanelCol, 5, n.Id.Length > 0 ? n.Id : "*", Chrome.White);
        var lines = Wrap(n.Text, PanelCols);
        for (int i = 0; i < Math.Min(4, lines.Count); i++)
            Chrome.Text(f, _font, PanelCol, 6 + i, lines[i], Chrome.Cyan);
    }

    private void DrawHelp(IndexedFrame f, ActionInput input)
    {
        var d = input.LastDevice;
        if (d == InputDevice.Mouse)
        {
            Chrome.Text(f, _font, PanelCol, HelpRow, "POINT: SQUARE", Chrome.Grey);
            Chrome.Text(f, _font, PanelCol, HelpRow + 1, "CLICK: NOTE", Chrome.Grey);
            Chrome.Text(f, _font, PanelCol, HelpRow + 2, "RIGHT: BACK", Chrome.Grey);
            return;
        }
        string L(GameAction a) => PromptLabels.For(input.Bindings, a, d);
        string[] help =
        [
            $"{L(GameAction.Confirm)}: NOTE",
            $"{L(GameAction.Search)}: OVERLAY",
            $"{L(GameAction.View)}: EXPORT",
            $"{L(GameAction.PreviousMember)}/{L(GameAction.NextMember)}: MAPS",
            $"{L(GameAction.Cancel)}: BACK",
        ];
        for (int i = 0; i < help.Length; i++)
            Chrome.Text(f, _font, PanelCol, HelpRow + i, Fit(help[i], PanelCols), Chrome.Grey);
    }

    private void DrawEdit(IndexedFrame f, (int Step, CharGrid Grid, string Id) e, ActionInput input)
    {
        string head = $"NOTE: {ViewName} SQUARE {_cx},{_cy}";
        Chrome.Text(f, _font, 1, 1, head.Length <= 39 ? head : Fit($"NOTE {_cx},{_cy}: {ViewName}", 39), Chrome.White);
        string id = e.Step == 0 ? e.Grid.Typed : e.Id;
        Chrome.Text(f, _font, 1, 3, "ID: " + id + (e.Step == 0 ? "_" : ""), e.Step == 0 ? Chrome.Yellow : Chrome.Green);
        if (e.Step == 1)
        {
            Chrome.Text(f, _font, 1, 5, "TEXT:", Chrome.Yellow);
            var lines = Wrap(e.Grid.Typed + "_", 38);
            for (int i = 0; i < lines.Count; i++)
                Chrome.Text(f, _font, 1, 6 + i, lines[i], Chrome.Cyan);
        }
        e.Grid.Draw(f, _font);
        var d = input.LastDevice;
        string ok = d switch
        {
            InputDevice.Keyboard => "ENTER: OK  ESC: DELETE / BACK",
            InputDevice.Gamepad => $"{PromptLabels.For(input.Bindings, GameAction.Confirm, d)}: PICK  {PromptLabels.For(input.Bindings, GameAction.Cancel, d)}: DELETE / BACK",
            _ => "CLICK: PICK  RIGHT: DELETE / BACK",
        };
        Chrome.Text(f, _font, 1, 17, Fit(ok, 38), Chrome.Grey);
        Chrome.Text(f, _font, 1, 18, e.Step == 0 ? "OK: ON TO THE TEXT" : "OK: KEEP THE NOTE", Chrome.Grey);
        Chrome.Text(f, _font, 1, 19, "EMPTY ID AND TEXT: NO NOTE", Chrome.Grey);
    }

    private static string Fit(string s, int n) => s.Length > n ? s[..n] : s;

    /// <summary>Text broken into lines of at most <paramref name="width"/> characters, at spaces where it can.</summary>
    public static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var rest = text;
        while (rest.Length > width)
        {
            int cut = rest.LastIndexOf(' ', width);
            if (cut <= 0)
                cut = width;
            lines.Add(rest[..cut]);
            rest = rest[cut..].TrimStart();
        }
        if (rest.Length > 0)
            lines.Add(rest);
        return lines;
    }
}

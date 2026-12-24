using System.Globalization;
using System.Text.Json.Nodes;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>
/// The automap for a Client session (phase 6 lane B, docs/automap.md; GBC feature 4, no original has it): the state
/// (<see cref="AutomapState"/>) and its recorder on the running game's area loop, the engine save's <c>qol.automap</c>
/// section, the maps the screen draws, the docked panel's picture and the PNG export.
/// </summary>
public sealed class AutomapSession
{
    public const string SectionKey = "automap";

    private readonly ClientSettings _settings;
    private IGameSession? _game;
    private bool _restored;
    private int _restoredRevision;
    private readonly Dictionary<int, AreaMap?> _maps = [];
    private IGameContent? _mapsOf;

    private readonly Action _saved;

    private GoldBox.Data.Module.ModuleFeatures _features;

    /// <summary>The running module's features (<c>automap</c>, <c>automapEverywhere</c>); set again when the module changes.</summary>
    public GoldBox.Data.Module.ModuleFeatures Features
    {
        get => _features;
        set => _features = value ?? GoldBox.Data.Module.ModuleFeatures.All;
    }

    /// <param name="features">The module's features (step 18c): <c>automap</c> false turns recording and the screen off,
    /// <c>automapEverywhere</c> false keeps the scripts' "no area map here" cell; null: all allowed.</param>
    /// <param name="saved">Saves the settings after the screen changes one (the overlay); default <see cref="ClientSettings.Save"/>.</param>
    public AutomapSession(ClientSettings settings, GoldBox.Data.Module.QolSaveSections qol, Action? saved = null,
        GoldBox.Data.Module.ModuleFeatures? features = null)
    {
        _settings = settings;
        _features = features ?? GoldBox.Data.Module.ModuleFeatures.All;
        _saved = saved ?? settings.Save;
        Tracker = new AutomapTracker(State, () => On);
        qol.Register(SectionKey, State.ToJson, Read);
    }

    public AutomapState State { get; } = new();
    public AutomapTracker Tracker { get; }
    public ClientSettings Settings => _settings;

    /// <summary>The game recorded now, or null.</summary>
    public IGameSession? Game => _game;

    /// <summary>A Load handed over its section (null: none, an older save): the state becomes the save's.</summary>
    private void Read(JsonNode? node)
    {
        State.Load(node);
        _restored = true;
        _restoredRevision = State.Revision;
    }

    /// <summary>
    /// Follows a game (every new game, load or area entry passes here, Program's WithSound): a game that a Load just
    /// gave its section keeps it; any other new game (a new party, an area entry) starts with an empty automap.
    /// </summary>
    public void Attach(IGameSession g)
    {
        if (ReferenceEquals(g, _game))
            return;
        if (!(_restored && State.Revision == _restoredRevision))
            State.Clear();
        _restored = false;
        _game = g;
        Tracker.Attach(g.Walk);
    }

    /// <summary>The automap records and opens (standard since s207): unless the module forbids it (<c>features.automap</c>).</summary>
    public bool On => _features.Automap;

    /// <summary>The automap shows everywhere unless the module keeps the scripts' limit (<c>features.automapEverywhere</c>
    /// false: the automap obeys the "no area map here" cell, $49FB; s207, the switch MAP EVERYWHERE went).</summary>
    public bool Everywhere => _features.AutomapEverywhere;

    /// <summary>The program keeps the area map where the party is (<see cref="AreaLoop.AreaMapKept"/>), or <see cref="Everywhere"/> is
    /// on (<see cref="Everywhere"/>).</summary>
    public bool AllowedHere(IGameSession g) => Everywhere || g.Walk.AreaMapKept;

    /// <summary>
    /// The party's square on its stitched area's big map (docs/automap.md "Stitched areas"), or null: outside one, or
    /// <see cref="Everywhere"/> and REVEAL MAP off (the program refuses its map there, so the automap shows none either).
    /// </summary>
    public (int Area, int X, int Y, int Facing)? StitchedHere(IGameSession g) =>
        ShowsStitched && ReferenceEquals(Tracker.Loop, g.Walk) ? Tracker.StitchedParty : null;

    /// <summary>The stitched areas are shown only with <see cref="Everywhere"/> or REVEAL MAP (none of them allows the program's
    /// map; decided s159).</summary>
    public bool ShowsStitched => Everywhere || _settings.AutomapReveal;

    /// <summary>A recorded map is shown: it was seen where the area map is allowed, or <see cref="Everywhere"/> is on.</summary>
    public bool Shows(int id) => Everywhere || State.Map(id)?.AreaMapAllowed == true;

    /// <summary>
    /// The map to draw for <paramref name="id"/>: the one in memory (with the session's door edits) when it is the
    /// running game's, else the module's (<see cref="IAreaMapSource.LoadMap"/>), read once.
    /// </summary>
    public AreaMap? MapOf(IGameSession g, int id)
    {
        if (g.Walk.Map is { } live && live.Id == id)
            return live;
        if (!ReferenceEquals(_mapsOf, g.Content))
        {
            _maps.Clear();
            _mapsOf = g.Content;
        }
        if (!_maps.TryGetValue(id, out var m))
        {
            try
            {
                m = g.LoadMap(id);
            }
            catch (Exception e) when (e is IOException or FormatException or ArgumentException)
            {
                m = null;
            }
            _maps[id] = m;
        }
        return m;
    }

    /// <summary>The 3D map the party is in (the map in memory while the 3D view is up), or null.</summary>
    public static int? CurrentMap(IGameSession g) => g.Walk.InView3D && g.Walk.Map is { Id: >= 0 } m ? m.Id : null;

    /// <summary>The overlay setting as a value (Events only while a debug overlay is installed).</summary>
    public AutomapOverlay Overlay
    {
        get => _settings.AutomapOverlay switch
        {
            "none" => AutomapOverlay.None,
            "events" when AutomapRender.EventOverlay is not null => AutomapOverlay.Events,
            _ => AutomapOverlay.Notes,
        };
        set
        {
            _settings.AutomapOverlay = value switch
            {
                AutomapOverlay.None => "none",
                AutomapOverlay.Events => "events",
                _ => "notes",
            };
            _saved();
        }
    }

    /// <summary>The next overlay: NOTES → NONE (→ EVENTS with a debug overlay) → NOTES.</summary>
    public void NextOverlay() => Overlay = Overlay switch
    {
        AutomapOverlay.Notes => AutomapOverlay.None,
        AutomapOverlay.None when AutomapRender.EventOverlay is not null => AutomapOverlay.Events,
        _ => AutomapOverlay.Notes,
    };

    // ---------------------------------------------------------------------------------------------------------------
    // The docked panel (docs/automap.md "Docked panel")
    // ---------------------------------------------------------------------------------------------------------------

    public const int PanelSize = 200, PanelCell = 12;

    private readonly IndexedFrame _panel = new(PanelSize, PanelSize);

    /// <summary>
    /// The docked panel's picture (beside the frame in a wide window, <see cref="GoldBoxGame.SidePanel"/>), or null
    /// when AUTOMAP or AUTOMAP PANEL is off or no game runs. Drawn on the Client's thread.
    /// </summary>
    public IndexedFrame? Panel(OverlandArt? overland)
    {
        if (!On || !_settings.AutomapPanel || _game is not { } g)
            return null;
        _panel.Clear(AutomapRender.Black);
        var stitched = StitchedHere(g);
        if (stitched is null && !AllowedHere(g))
            TinyFont.Draw(_panel, 8, 8, "NO MAP HERE", AutomapRender.Grey);
        else if (g.OverlandSquare is { } sq && g.Content.Overland() is { } om && overland is not null)
            AutomapRender.DrawOverland(_panel, 12, 28, 4, om, t => overland.Art.Tile(t)?.Pixels, g.Memory.Read, sq,
                Environment.TickCount64 / 400 % 2 == 0);
        else if (stitched is var (area, bx, by, bf))
            State.Read(s =>
            {
                AutomapRender.DrawStitched(_panel, 4, 4, PanelCell, AreaMap.Size, AreaMap.Size,
                    AutomapRender.WindowStart(bx, AreaMap.Size), AutomapRender.WindowStart(by, AreaMap.Size),
                    s.Stitched(area), _settings.AutomapReveal, (bx, by, bf), null, Overlay);
                return 0;
            });
        else if (CurrentMap(g) is { } id && MapOf(g, id) is { } map)
        {
            var p = g.Memory.Position;
            State.Read(s =>
            {
                AutomapRender.DrawMap(_panel, 4, 4, PanelCell, map, s.Map(id), _settings.AutomapReveal, (p.X, p.Y, p.Facing), null, Overlay,
                    (AutomapRender.WindowStart(p.X, AutomapRender.Span, map.Width), AutomapRender.WindowStart(p.Y, AutomapRender.Span, map.Height)));
                return 0;
            });
        }
        return _panel;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // PNG export (docs/automap.md "Export")
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>The export folder: the setting, else <c>automap/</c> in the saves folder.</summary>
    public string ExportFolder => _settings.AutomapExportFolder is { Length: > 0 } f ? f : DefaultExportFolder;

    /// <summary>The default export folder: <c>automap/</c> in the saves folder (<see cref="ClientSettings.SavesFolder"/>).</summary>
    public static string DefaultExportFolder => Path.Combine(ClientSettings.SavesFolder, "automap");

    /// <summary>A map's title: the module's name of its place (<see cref="GoldBox.Data.Module.GameModule.MapPlace"/>); where areas of
    /// different names share the map, the running area's for the party's own map; else "MAP n".</summary>
    public static string MapTitle(IGameSession g, int id)
    {
        if (g.Content is not GoldBox.Data.Module.GameModule m)
            return $"MAP {id}";
        string? name = m.MapPlace(id)
            ?? (CurrentMap(g) == id && m.AreaDocument(g.Vm.CurrentScript)?.Maps.Contains(id) == true ? g.PlaceName : null);
        return name?.ToUpperInvariant() ?? $"MAP {id}";
    }

    /// <summary>A stitched area's title: the module's name of its script, with its part and level, else "AREA n".</summary>
    public static string AreaTitle(IGameSession g, int area) => AutomapTracker.AreaName(area, g.Vm.Profile.AreaLoop, PlaceOf(g));

    private static Func<int, string?>? PlaceOf(IGameSession g) => g.Content is GoldBox.Data.Module.GameModule m
        ? s => GoldBox.Data.Module.AreaDocument.PlaceName(m.AreaDocument(s)?.Name) : null;

    /// <summary>
    /// The export's picture: the map (cells of 12 pixels, the party's arrow when it is the party's map, the overlay)
    /// and beside it the title and the notes (ID, square, text), in EGA colours and the small font.
    /// </summary>
    public static IndexedFrame ExportFrame(int id, AreaMap map, AutomapMapRecord? record, bool reveal, (int X, int Y, int Facing)? party,
        AutomapOverlay overlay, string? title = null)
    {
        var lines = new List<(string Text, byte Colour)> { (title ?? $"MAP {id}", AutomapRender.White), ("", 0) };
        const int wrap = 29;
        foreach (var (x, y, n) in record?.Notes ?? [])
        {
            lines.Add(($"{(n.Id.Length > 0 ? n.Id : "*")} {x},{y}", AutomapRender.LightMagenta));
            for (int i = 0; i < n.Text.Length; i += wrap)
                lines.Add(("  " + n.Text.Substring(i, Math.Min(wrap, n.Text.Length - i)), AutomapRender.Grey));
        }
        int wide = Math.Max(AutomapRender.Span, map.Width), high = Math.Max(AutomapRender.Span, map.Height), across = wide * PanelCell;
        int height = Math.Max(high * PanelCell + 8, 8 + lines.Count * 7 + 4);
        var f = new IndexedFrame(across + 128, height);
        AutomapRender.DrawMap(f, 4, 4, PanelCell, map, record, reveal, party, null, overlay, span: Math.Max(wide, high));
        for (int i = 0; i < lines.Count; i++)
            TinyFont.Draw(f, across + 10, 6 + i * 7, lines[i].Text, lines[i].Colour);
        return f;
    }

    /// <summary>
    /// A stitched area's export: the box of every square shown (seen, or in a visited room with REVEAL MAP) in cells of
    /// 8 pixels, the party's arrow when it is there, and the title and notes below.
    /// </summary>
    public static IndexedFrame ExportStitchedFrame(int area, AutomapStitchedRecord record, bool reveal, (int X, int Y, int Facing)? party,
        AutomapOverlay overlay, string? title = null)
    {
        const int cell = 8, n = AutomapStitchedRecord.Size;
        int x0 = n, y0 = n, x1 = -1, y1 = -1;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                if (record.Seen(x, y) || reveal && record.InRoom(x, y))
                    (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
        if (x1 < 0)
            (x0, y0, x1, y1) = (0, 0, 0, 0);
        int w = x1 - x0 + 1, h = y1 - y0 + 1;
        var lines = new List<(string Text, byte Colour)> { ($"{title ?? AutomapTracker.AreaName(area)}  SQUARES {x0},{y0} TO {x1},{y1}", AutomapRender.White) };
        foreach (var (x, y, note) in record.Notes)
            lines.Add(($"{(note.Id.Length > 0 ? note.Id : "*")} {x},{y} {note.Text}", AutomapRender.LightMagenta));
        int width = Math.Max(320, 8 + w * cell), height = 8 + h * cell + 6 + lines.Count * 7 + 4;
        var f = new IndexedFrame(width, height);
        AutomapRender.DrawStitched(f, 4, 4, cell, w, h, x0, y0, record, reveal, party, null, overlay);
        for (int i = 0; i < lines.Count; i++)
            TinyFont.Draw(f, 4, 8 + h * cell + 4 + i * 7, lines[i].Text, lines[i].Colour);
        return f;
    }

    /// <summary>Writes stitched area <paramref name="area"/> as a PNG into <see cref="ExportFolder"/>; the file's path.</summary>
    public string ExportStitched(IGameSession g, int area)
    {
        var here = StitchedHere(g);
        (int, int, int)? party = here is var (a, x, y, f) && a == area ? (x, y, f) : null;
        var frame = State.Read(s => s.Stitched(area) is { } r ? ExportStitchedFrame(area, r, _settings.AutomapReveal, party, Overlay, AreaTitle(g, area)) : null)
            ?? throw new IOException($"area {area} not recorded");
        Directory.CreateDirectory(ExportFolder);
        var path = Path.Combine(ExportFolder, string.Create(CultureInfo.InvariantCulture,
            $"area-{area:D2}-{DateTime.Now:yyyyMMdd-HHmmss}.png"));
        File.WriteAllBytes(path, GoldBox.Data.Module.IndexedPng.Encode(frame.Width, frame.Height, frame.Pixels, GoldBox.Data.Module.IndexedPng.EgaPalette));
        return path;
    }

    /// <summary>Writes map <paramref name="id"/> as a PNG into <see cref="ExportFolder"/>; the file's path.</summary>
    public string Export(IGameSession g, int id)
    {
        var map = MapOf(g, id) ?? throw new IOException($"map {id} not found");
        var p = g.Memory.Position;
        (int, int, int)? party = CurrentMap(g) == id ? (p.X, p.Y, p.Facing) : null;
        var f = State.Read(s => ExportFrame(id, map, s.Map(id), _settings.AutomapReveal, party, Overlay, MapTitle(g, id)));
        Directory.CreateDirectory(ExportFolder);
        var path = Path.Combine(ExportFolder, string.Create(CultureInfo.InvariantCulture,
            $"map-{id:D2}-{DateTime.Now:yyyyMMdd-HHmmss}.png"));
        File.WriteAllBytes(path, GoldBox.Data.Module.IndexedPng.Encode(f.Width, f.Height, f.Pixels, GoldBox.Data.Module.IndexedPng.EgaPalette));
        return path;
    }
}

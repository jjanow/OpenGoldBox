using System.Globalization;
using System.Text.Json.Nodes;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Data.Por;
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
    private PorGame? _game;
    private bool _restored;
    private int _restoredRevision;
    private readonly Dictionary<int, AreaMap?> _maps = [];
    private IGameContent? _mapsOf;

    private readonly Action _saved;

    /// <param name="saved">Saves the settings after the screen changes one (the overlay); default <see cref="ClientSettings.Save"/>.</param>
    public AutomapSession(ClientSettings settings, GoldBox.Data.Module.QolSaveSections qol, Action? saved = null)
    {
        _settings = settings;
        _saved = saved ?? settings.Save;
        Tracker = new AutomapTracker(State, () => settings.Automap);
        qol.Register(SectionKey, State.ToJson, Read);
    }

    public AutomapState State { get; } = new();
    public AutomapTracker Tracker { get; }
    public ClientSettings Settings => _settings;

    /// <summary>The game recorded now, or null.</summary>
    public PorGame? Game => _game;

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
    public void Attach(PorGame g)
    {
        if (ReferenceEquals(g, _game))
            return;
        if (!(_restored && State.Revision == _restoredRevision))
            State.Clear();
        _restored = false;
        _game = g;
        Tracker.Attach(g.Loop);
    }

    /// <summary>The program keeps the area map where the party is (<see cref="AreaLoop.AreaMapKept"/>), or MAP EVERYWHERE is on.</summary>
    public bool AllowedHere(PorGame g) => _settings.AutomapEverywhere || g.Loop.AreaMapKept;

    /// <summary>A recorded map is shown: it was seen where the area map is allowed, or MAP EVERYWHERE is on.</summary>
    public bool Shows(int id) => _settings.AutomapEverywhere || State.Map(id)?.AreaMapAllowed == true;

    /// <summary>
    /// The map to draw for <paramref name="id"/>: the one in memory (with the session's door edits) when it is the
    /// running game's, else the module's (<see cref="IAreaMapSource.LoadMap"/>), read once.
    /// </summary>
    public AreaMap? MapOf(PorGame g, int id)
    {
        if (g.Loop.Map is { } live && live.Id == id)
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
                m = g.Content.LoadMap(g.Content.MapDisk(id) ?? g.Memory.Disk, id);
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
    public static int? CurrentMap(PorGame g) => g.Loop.InView3D && g.Loop.Map is { Id: >= 0 } m ? m.Id : null;

    /// <summary>The party's square on the overland map (the column of the view mode + $49C3, $49C4), or null.</summary>
    public static (int X, int Y)? OverlandSquare(PorGame g)
    {
        if (!OverlandUi.Shown(g) || OverlandUi.Column(g) is not { } column)
            return null;
        var (x, y) = Overland.Position(g.Memory);
        return ((sbyte)(column + x), y);
    }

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
        if (!_settings.Automap || !_settings.AutomapPanel || _game is not { } g)
            return null;
        _panel.Clear(AutomapRender.Black);
        if (!AllowedHere(g))
            TinyFont.Draw(_panel, 8, 8, "NO MAP HERE", AutomapRender.Grey);
        else if (OverlandSquare(g) is { } sq && g.Content.Overland() is { } om && overland is not null)
            AutomapRender.DrawOverland(_panel, 12, 28, 4, om, t => overland.Art.Tile(t)?.Pixels, g.Memory.Read, sq,
                Environment.TickCount64 / 400 % 2 == 0);
        else if (CurrentMap(g) is { } id && MapOf(g, id) is { } map)
        {
            var p = g.Memory.Position;
            State.Read(s =>
            {
                AutomapRender.DrawMap(_panel, 4, 4, PanelCell, map, s.Map(id), _settings.AutomapReveal, (p.X, p.Y, p.Facing), null, Overlay);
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

    /// <summary>
    /// The export's picture: the map (cells of 12 pixels, the party's arrow when it is the party's map, the overlay)
    /// and beside it the title and the notes (ID, square, text), in EGA colours and the small font.
    /// </summary>
    public static IndexedFrame ExportFrame(int id, AreaMap map, AutomapMapRecord? record, bool reveal, (int X, int Y, int Facing)? party,
        AutomapOverlay overlay)
    {
        var lines = new List<(string Text, byte Colour)> { ($"MAP {id}", AutomapRender.White), ("", 0) };
        const int wrap = 29;
        foreach (var (x, y, n) in record?.Notes ?? [])
        {
            lines.Add(($"{(n.Id.Length > 0 ? n.Id : "*")} {x},{y}", AutomapRender.LightMagenta));
            for (int i = 0; i < n.Text.Length; i += wrap)
                lines.Add(("  " + n.Text.Substring(i, Math.Min(wrap, n.Text.Length - i)), AutomapRender.Grey));
        }
        int height = Math.Max(200, 8 + lines.Count * 7 + 4);
        var f = new IndexedFrame(320, height);
        AutomapRender.DrawMap(f, 4, 4, PanelCell, map, record, reveal, party, null, overlay);
        for (int i = 0; i < lines.Count; i++)
            TinyFont.Draw(f, 202, 6 + i * 7, lines[i].Text, lines[i].Colour);
        return f;
    }

    /// <summary>Writes map <paramref name="id"/> as a PNG into <see cref="ExportFolder"/>; the file's path.</summary>
    public string Export(PorGame g, int id)
    {
        var map = MapOf(g, id) ?? throw new IOException($"map {id} not found");
        var p = g.Memory.Position;
        (int, int, int)? party = CurrentMap(g) == id ? (p.X, p.Y, p.Facing) : null;
        var f = State.Read(s => ExportFrame(id, map, s.Map(id), _settings.AutomapReveal, party, Overlay));
        Directory.CreateDirectory(ExportFolder);
        var path = Path.Combine(ExportFolder, string.Create(CultureInfo.InvariantCulture,
            $"map-{id:D2}-{DateTime.Now:yyyyMMdd-HHmmss}.png"));
        File.WriteAllBytes(path, GoldBox.Data.Module.IndexedPng.Encode(f.Width, f.Height, f.Pixels, GoldBox.Data.Module.IndexedPng.EgaPalette));
        return path;
    }
}

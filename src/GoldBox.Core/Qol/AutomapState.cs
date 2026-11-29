using System.Globalization;
using System.Text.Json.Nodes;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>A player's note on one square of the automap: a short ID (up to <see cref="AutomapState.IdLength"/>
/// characters, shown on the map) and a line of text.</summary>
public sealed record AutomapNote(string Id, string Text);

/// <summary>
/// What the automap holds for one 3D map (docs/automap.md): the squares seen and the squares stood on, as 16 × 16 bit
/// sets (square (x, y) at y · 16 + x), whether the map was ever seen where the program allows its area map
/// (<see cref="AreaMapAllowed"/>), and the player's notes by square.
/// </summary>
public sealed class AutomapMapRecord
{
    public const int Squares = AreaMap.Size * AreaMap.Size;

    internal readonly bool[] SeenBits = new bool[Squares];
    internal readonly bool[] VisitedBits = new bool[Squares];
    internal readonly SortedDictionary<int, AutomapNote> NoteMap = [];

    /// <summary>The map was recorded at least once while the program's area map was allowed there ($49FB = 0).</summary>
    public bool AreaMapAllowed { get; internal set; }

    public bool Seen(int x, int y) => AreaMap.InMap(x, y) && SeenBits[y * AreaMap.Size + x];
    public bool Visited(int x, int y) => AreaMap.InMap(x, y) && VisitedBits[y * AreaMap.Size + x];
    public AutomapNote? Note(int x, int y) => AreaMap.InMap(x, y) && NoteMap.TryGetValue(y * AreaMap.Size + x, out var n) ? n : null;

    /// <summary>The notes with their squares, by row then column.</summary>
    public IEnumerable<(int X, int Y, AutomapNote Note)> Notes =>
        NoteMap.Select(p => (p.Key % AreaMap.Size, p.Key / AreaMap.Size, p.Value));

    public int SeenCount => SeenBits.Count(b => b);

    internal bool Empty => !SeenBits.Any(b => b) && NoteMap.Count == 0;
}

/// <summary>
/// The automap's state for a session (GBC feature 4; no original Gold Box program has an automap, docs/automap.md): per
/// 3D map, keyed by its GEO map id, the squares the party has seen and stood on and the player's notes. Recorded by
/// <see cref="AutomapTracker"/> on the logic thread, drawn and edited on the Client's thread: every member locks.
/// Kept in the engine save's <c>qol.automap</c> section (<see cref="ToJson"/> / <see cref="Load"/>), never in the
/// original files.
/// </summary>
public sealed class AutomapState
{
    /// <summary>A note's ID length (GBC: three characters) and text length.</summary>
    public const int IdLength = 3, TextLength = 45;

    /// <summary>The section's format version.</summary>
    public const int Version = 1;

    /// <summary>How far ahead the party sees (the 3D view draws three squares ahead, docs/re/view3d.md).</summary>
    public const int SightDepth = 3;

    private readonly object _lock = new();
    private readonly SortedDictionary<int, AutomapMapRecord> _maps = [];

    /// <summary>Changes on every record or note edit (the docked panel redraws on a change).</summary>
    public int Revision { get; private set; }

    /// <summary>Runs <paramref name="f"/> with the state locked (the screen draws through it).</summary>
    public T Read<T>(Func<AutomapState, T> f)
    {
        lock (_lock)
            return f(this);
    }

    /// <summary>The map ids recorded, ascending.</summary>
    public IReadOnlyList<int> MapIds
    {
        get
        {
            lock (_lock)
                return [.. _maps.Keys];
        }
    }

    /// <summary>The record of map <paramref name="id"/>, or null. Read it under <see cref="Read{T}"/> when the
    /// logic thread may be recording.</summary>
    public AutomapMapRecord? Map(int id)
    {
        lock (_lock)
            return _maps.GetValueOrDefault(id);
    }

    private AutomapMapRecord Get(int id)
    {
        if (!_maps.TryGetValue(id, out var r))
            _maps[id] = r = new AutomapMapRecord();
        return r;
    }

    public bool IsEmpty
    {
        get
        {
            lock (_lock)
                return _maps.Values.All(m => m.Empty);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _maps.Clear();
            Revision++;
        }
    }

    /// <summary>
    /// The party stands on (<paramref name="x"/>, <paramref name="y"/>) of <paramref name="map"/> facing
    /// <paramref name="facing"/>: that square is visited and seen, and so are the squares ahead in a line while the
    /// face in front has no wall picture (wall type 0), up to <see cref="SightDepth"/> squares, and on each of those
    /// squares the side neighbours whose shared face has no wall (what the 3D view shows of the corridor). Ours: no
    /// original records what the party saw. <paramref name="areaMapAllowed"/>: the program's area map is allowed here
    /// ($49FB = 0).
    /// </summary>
    public void Record(AreaMap map, int x, int y, int facing, bool areaMapAllowed)
    {
        if (map.Id < 0 || !AreaMap.InMap(x, y) || !Facing.IsCardinal(facing))
            return;
        lock (_lock)
        {
            var r = Get(map.Id);
            if (areaMapAllowed)
                r.AreaMapAllowed = true;
            r.VisitedBits[y * AreaMap.Size + x] = true;
            int cx = x, cy = y;
            for (int d = 0; ; d++)
            {
                r.SeenBits[cy * AreaMap.Size + cx] = true;
                foreach (int side in new[] { Facing.Left(facing), Facing.Right(facing) })
                {
                    if (map.Wall(cx, cy, side) != 0)
                        continue;
                    int sx = cx + Facing.DeltaX(side), sy = cy + Facing.DeltaY(side);
                    if (AreaMap.InMap(sx, sy))
                        r.SeenBits[sy * AreaMap.Size + sx] = true;
                }
                if (d == SightDepth || map.Wall(cx, cy, facing) != 0)
                    break;
                cx += Facing.DeltaX(facing);
                cy += Facing.DeltaY(facing);
                if (!AreaMap.InMap(cx, cy))
                    break; // the view's wrap past the edge is not followed (another map's squares, in most areas)
            }
            Revision++;
        }
    }

    /// <summary>Sets, replaces or (an empty ID and text) removes the note on a square of map <paramref name="id"/>.</summary>
    public void SetNote(int id, int x, int y, string noteId, string text)
    {
        if (!AreaMap.InMap(x, y))
            return;
        noteId = Clip(noteId, IdLength);
        text = Clip(text, TextLength);
        lock (_lock)
        {
            var r = Get(id);
            int k = y * AreaMap.Size + x;
            if (noteId.Length == 0 && text.Length == 0)
                r.NoteMap.Remove(k);
            else
                r.NoteMap[k] = new AutomapNote(noteId, text);
            Revision++;
        }
    }

    private static string Clip(string s, int n)
    {
        s = (s ?? "").Trim().ToUpperInvariant();
        return s.Length > n ? s[..n] : s;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The save section (docs/automap.md "Save section")
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The <c>qol.automap</c> section: <c>{"version": 1, "maps": {"20": {"seen": HEX, "visited": HEX,
    /// "areaMap": true, "notes": [{"x": 3, "y": 4, "id": "INN", "text": "..."}]}}}</c>; the bit sets as 64 hex digits
    /// (square 0 the first digit's high bit). Null when nothing is recorded.
    /// </summary>
    public JsonNode? ToJson()
    {
        lock (_lock)
        {
            var maps = new JsonObject();
            foreach (var (id, r) in _maps)
            {
                if (r.Empty)
                    continue;
                var notes = new JsonArray();
                foreach (var (x, y, n) in r.Notes)
                    notes.Add(new JsonObject { ["x"] = x, ["y"] = y, ["id"] = n.Id, ["text"] = n.Text });
                var m = new JsonObject
                {
                    ["seen"] = Hex(r.SeenBits),
                    ["visited"] = Hex(r.VisitedBits),
                    ["areaMap"] = r.AreaMapAllowed,
                };
                if (notes.Count > 0)
                    m["notes"] = notes;
                maps[id.ToString(CultureInfo.InvariantCulture)] = m;
            }
            return maps.Count == 0 ? null : new JsonObject { ["version"] = Version, ["maps"] = maps };
        }
    }

    /// <summary>Replaces the state with a save's section (null: an older save or none: empty). Unknown or broken
    /// entries are skipped.</summary>
    public void Load(JsonNode? node)
    {
        lock (_lock)
        {
            _maps.Clear();
            Revision++;
            if (node?["maps"] is not JsonObject maps)
                return;
            foreach (var (key, value) in maps)
            {
                if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || value is not JsonObject m)
                    continue;
                var r = Get(id);
                ReadHex(m["seen"], r.SeenBits);
                ReadHex(m["visited"], r.VisitedBits);
                r.AreaMapAllowed = m["areaMap"] is JsonValue v && v.TryGetValue(out bool b) && b;
                if (m["notes"] is JsonArray notes)
                    foreach (var n in notes)
                        if (n is JsonObject o && Int(o["x"]) is { } x && Int(o["y"]) is { } y && AreaMap.InMap(x, y))
                        {
                            string nid = Clip(Str(o["id"]), IdLength), text = Clip(Str(o["text"]), TextLength);
                            if (nid.Length > 0 || text.Length > 0)
                                r.NoteMap[y * AreaMap.Size + x] = new AutomapNote(nid, text);
                        }
            }
        }
    }

    private static int? Int(JsonNode? n) => n is JsonValue v && v.TryGetValue(out int i) ? i : null;
    private static string Str(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : "";

    private static string Hex(bool[] bits)
    {
        var c = new char[bits.Length / 4];
        for (int i = 0; i < c.Length; i++)
        {
            int v = (bits[i * 4] ? 8 : 0) | (bits[i * 4 + 1] ? 4 : 0) | (bits[i * 4 + 2] ? 2 : 0) | (bits[i * 4 + 3] ? 1 : 0);
            c[i] = "0123456789abcdef"[v];
        }
        return new string(c);
    }

    private static void ReadHex(JsonNode? n, bool[] bits)
    {
        string s = Str(n);
        for (int i = 0; i < s.Length && i * 4 < bits.Length; i++)
        {
            int v = Convert.ToInt32(char.IsAsciiHexDigit(s[i]) ? s[i].ToString() : "0", 16);
            for (int b = 0; b < 4; b++)
                bits[i * 4 + b] = (v & (8 >> b)) != 0;
        }
    }
}

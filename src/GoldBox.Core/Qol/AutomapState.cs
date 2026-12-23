using System.Globalization;
using System.Text.Json.Nodes;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>A player's note on one square of the automap: a short ID (up to <see cref="AutomapState.IdLength"/>
/// characters, shown on the map) and a line of text.</summary>
public sealed record AutomapNote(string Id, string Text);

/// <summary>
/// What the automap holds for one 3D map (docs/automap.md): the squares seen and the squares stood on, as bit sets of the
/// map's size (16 × 16, the Dark Queen's 10 to 39 a side; square (x, y) at y · <see cref="Width"/> + x), whether the map was ever seen where the program allows its area map
/// (<see cref="AreaMapAllowed"/>), and the player's notes by square.
/// </summary>
public sealed class AutomapMapRecord(int width = AreaMap.Size, int height = AreaMap.Size)
{
    /// <summary>The longest side a saved record may have.</summary>
    public const int LongestSide = 255;

    public int Width { get; } = width;
    public int Height { get; } = height;

    internal readonly bool[] SeenBits = new bool[width * height];
    internal readonly bool[] VisitedBits = new bool[width * height];
    internal readonly SortedDictionary<int, AutomapNote> NoteMap = [];

    /// <summary>The map was recorded at least once while the program's area map was allowed there ($49FB = 0).</summary>
    public bool AreaMapAllowed { get; internal set; }

    private bool In(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public bool Seen(int x, int y) => In(x, y) && SeenBits[y * Width + x];
    public bool Visited(int x, int y) => In(x, y) && VisitedBits[y * Width + x];
    public AutomapNote? Note(int x, int y) => In(x, y) && NoteMap.TryGetValue(y * Width + x, out var n) ? n : null;

    /// <summary>The notes with their squares, by row then column.</summary>
    public IEnumerable<(int X, int Y, AutomapNote Note)> Notes =>
        NoteMap.Select(p => (p.Key % Width, p.Key / Width, p.Value));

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
    public const int Version = 2;

    /// <summary>How far ahead the party sees (the 3D view draws three squares ahead, docs/re/view3d.md).</summary>
    public const int SightDepth = 3;

    private readonly object _lock = new();
    private readonly SortedDictionary<int, AutomapMapRecord> _maps = [];
    private readonly SortedDictionary<int, AutomapStitchedRecord> _areas = [];

    private (int Script, int Dx, int Dy) _pairFix;

    /// <summary>
    /// The correction added to a stitched script's pair (<see cref="GoldBox.Core.Ecl.Profiles.EclAreaLoopRules.StitchedAnchors"/>, s190): the
    /// script it was set in and the big-map squares to add. Kept by <see cref="AutomapTracker"/>, saved with the
    /// section so a Load after a slip draws on; (0, 0, 0): none.
    /// </summary>
    public (int Script, int Dx, int Dy) PairFix
    {
        get
        {
            lock (_lock)
                return _pairFix;
        }
        set
        {
            lock (_lock)
                _pairFix = value.Dx == 0 && value.Dy == 0 ? default : value;
        }
    }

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

    /// <summary>The stitched areas recorded (script ids), ascending.</summary>
    public IReadOnlyList<int> StitchedIds
    {
        get
        {
            lock (_lock)
                return [.. _areas.Keys];
        }
    }

    /// <summary>The stitched record of script area <paramref name="area"/>, or null.</summary>
    public AutomapStitchedRecord? Stitched(int area)
    {
        lock (_lock)
            return _areas.GetValueOrDefault(area);
    }

    /// <summary>A copy of stitched area <paramref name="area"/>'s squares and faces as they are now (notes left out):
    /// the start of a stay not yet on an anchor square (<see cref="ShiftSince"/>).</summary>
    public AutomapStitchedRecord CopyStitched(int area)
    {
        var copy = new AutomapStitchedRecord();
        lock (_lock)
        {
            if (_areas.TryGetValue(area, out var r))
            {
                Array.Copy(r.SeenBits, copy.SeenBits, AutomapStitchedRecord.Squares);
                Array.Copy(r.VisitedBits, copy.VisitedBits, AutomapStitchedRecord.Squares);
                Array.Copy(r.RoomBits, copy.RoomBits, AutomapStitchedRecord.Squares);
                Array.Copy(r.FaceBits, copy.FaceBits, AutomapStitchedRecord.Squares);
            }
        }
        return copy;
    }

    /// <summary>
    /// Moves what was recorded on stitched area <paramref name="area"/> since <paramref name="before"/>
    /// (<see cref="CopyStitched"/>) by (<paramref name="dx"/>, <paramref name="dy"/>) big-map squares, wrapping: the
    /// squares drawn from a pair a script had left off, once an anchor square tells by how much (a DOS save made after a
    /// slip, s191). What was there before stays.
    /// </summary>
    public void ShiftSince(int area, AutomapStitchedRecord before, int dx, int dy)
    {
        const int n = AutomapStitchedRecord.Size;
        lock (_lock)
        {
            var r = GetStitched(area);
            var seen = (bool[])before.SeenBits.Clone();
            var visited = (bool[])before.VisitedBits.Clone();
            var room = (bool[])before.RoomBits.Clone();
            var faces = (byte[])before.FaceBits.Clone();
            for (int k = 0; k < AutomapStitchedRecord.Squares; k++)
            {
                int to = (k / n + dy + n) % n * n + (k % n + dx + n) % n;
                if (r.SeenBits[k] && !before.SeenBits[k]) seen[to] = true;
                if (r.VisitedBits[k] && !before.VisitedBits[k]) visited[to] = true;
                if (r.RoomBits[k] && !before.RoomBits[k]) room[to] = true;
                if (r.FaceBits[k] != before.FaceBits[k]) faces[to] = r.FaceBits[k];
            }
            Array.Copy(seen, r.SeenBits, seen.Length);
            Array.Copy(visited, r.VisitedBits, visited.Length);
            Array.Copy(room, r.RoomBits, room.Length);
            Array.Copy(faces, r.FaceBits, faces.Length);
            Revision++;
        }
    }

    private AutomapStitchedRecord GetStitched(int area)
    {
        if (!_areas.TryGetValue(area, out var r))
            _areas[area] = r = new AutomapStitchedRecord();
        return r;
    }

    private AutomapMapRecord Get(int id)
    {
        if (!_maps.TryGetValue(id, out var r))
            _maps[id] = r = new AutomapMapRecord();
        return r;
    }

    /// <summary>The map's record; a record of another size (another module's) is not this map's.</summary>
    private AutomapMapRecord Get(AreaMap map)
    {
        if (!_maps.TryGetValue(map.Id, out var r) || (r.Width, r.Height) != (map.Width, map.Height))
            _maps[map.Id] = r = new AutomapMapRecord(map.Width, map.Height);
        return r;
    }

    public bool IsEmpty
    {
        get
        {
            lock (_lock)
                return _maps.Values.All(m => m.Empty) && _areas.Values.All(a => a.Empty);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _maps.Clear();
            _areas.Clear();
            _pairFix = default;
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
        if (map.Id < 0 || !map.Contains(x, y) || !Facing.IsCardinal(facing))
            return;
        lock (_lock)
        {
            var r = Get(map);
            if (areaMapAllowed)
                r.AreaMapAllowed = true;
            r.VisitedBits[y * r.Width + x] = true;
            foreach (var (sx, sy) in Sight(map, x, y, facing))
                r.SeenBits[sy * r.Width + sx] = true;
            Revision++;
        }
    }

    /// <summary>
    /// The squares seen from (<paramref name="x"/>, <paramref name="y"/>) facing <paramref name="facing"/>
    /// (<see cref="Record"/>): the square, the line ahead while the face in front has no wall picture, up to
    /// <see cref="SightDepth"/> squares, and on each of those the side neighbours through faces with no wall.
    /// </summary>
    private static List<(int X, int Y)> Sight(AreaMap map, int x, int y, int facing)
    {
        var seen = new List<(int, int)>();
        int cx = x, cy = y;
        for (int d = 0; ; d++)
        {
            seen.Add((cx, cy));
            foreach (int side in new[] { Facing.Left(facing), Facing.Right(facing) })
            {
                if (map.Wall(cx, cy, side) != 0)
                    continue;
                int sx = cx + Facing.DeltaX(side), sy = cy + Facing.DeltaY(side);
                if (map.Contains(sx, sy))
                    seen.Add((sx, sy));
            }
            if (d == SightDepth || map.Wall(cx, cy, facing) != 0)
                break;
            cx += Facing.DeltaX(facing);
            cy += Facing.DeltaY(facing);
            if (!map.Contains(cx, cy))
                break; // the view's wrap past the edge is not followed (another map's squares, in most areas)
        }
        return seen;
    }

    /// <summary>
    /// A record in a stitched area (docs/automap.md "Stitched areas"): what <see cref="Record"/> sees on the 16 × 16
    /// <paramref name="map"/> from the party's square is copied onto area <paramref name="area"/>'s big map through
    /// <paramref name="place"/> (turned about the party, moved onto the scripts' pair), with each square's faces; the
    /// party's room (the squares reached from its square through faces with no wall) goes in as well, marked for
    /// REVEAL MAP. A square stood on keeps the faces copied while standing on it: a square only seen, or only in a
    /// room, never overwrites them, nor does a room square overwrite a seen one's.
    /// </summary>
    /// <param name="passWall">A wall type the area's scripts move the party through (SotSB's table moves: block 80 / 82
    /// wall 5, the mines' wall 1; <c>EclAreaLoopRules.StitchedPassWalls</c>): copied as <see cref="FaceCode.Passable"/>.
    /// 0: none.</param>
    public void RecordStitched(int area, AreaMap map, int x, int y, int facing, StitchPlacement place, int passWall = 0)
    {
        if (!AreaMap.InMap(x, y) || !Facing.IsCardinal(facing))
            return;
        lock (_lock)
        {
            var r = GetStitched(area);
            var (px, py) = place.Big(x, y);
            CopyFaces(r, map, x, y, place, passWall);
            r.VisitedBits[py * AutomapStitchedRecord.Size + px] = true;
            foreach (var (sx, sy) in Sight(map, x, y, facing))
            {
                var (bx, by) = place.Big(sx, sy);
                int k = by * AutomapStitchedRecord.Size + bx;
                if (!r.VisitedBits[k])
                    CopyFaces(r, map, sx, sy, place, passWall);
                r.SeenBits[k] = true;
            }
            foreach (var (sx, sy) in Room(map, x, y))
            {
                var (bx, by) = place.Big(sx, sy);
                int k = by * AutomapStitchedRecord.Size + bx;
                if (!r.SeenBits[k] && !r.VisitedBits[k])
                    CopyFaces(r, map, sx, sy, place, passWall);
                r.RoomBits[k] = true;
            }
            Revision++;
        }
    }

    private static void CopyFaces(AutomapStitchedRecord r, AreaMap map, int x, int y, StitchPlacement place, int passWall)
    {
        var (bx, by) = place.Big(x, y);
        int faces = 0;
        foreach (int f in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
            faces |= (int)(passWall != 0 && map.Wall(x, y, f) == passWall ? FaceCode.Passable : StitchPlacement.CodeOf(map, x, y, f))
                     << (place.BigFacing(f) / 2 * 2);
        r.FaceBits[by * AutomapStitchedRecord.Size + bx] = (byte)faces;
    }

    /// <summary>The squares reached from (<paramref name="x"/>, <paramref name="y"/>) through faces with no wall picture
    /// (doors and walls bound a room; the 16 × 16 map's edge too).</summary>
    public static List<(int X, int Y)> Room(AreaMap map, int x, int y)
    {
        var seen = new bool[map.Width * map.Height];
        var room = new List<(int, int)>();
        var todo = new Stack<(int X, int Y)>();
        todo.Push((x, y));
        seen[y * map.Width + x] = true;
        while (todo.Count > 0)
        {
            var (cx, cy) = todo.Pop();
            room.Add((cx, cy));
            foreach (int f in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
            {
                int nx = cx + Facing.DeltaX(f), ny = cy + Facing.DeltaY(f);
                if (!map.Contains(nx, ny) || seen[ny * map.Width + nx] || map.Wall(cx, cy, f) != 0)
                    continue;
                seen[ny * map.Width + nx] = true;
                todo.Push((nx, ny));
            }
        }
        return room;
    }

    /// <summary>Sets, replaces or removes the note on a square of stitched area <paramref name="area"/>.</summary>
    public void SetStitchedNote(int area, int x, int y, string noteId, string text)
    {
        if (!AutomapStitchedRecord.InMap(x, y))
            return;
        noteId = Clip(noteId, IdLength);
        text = Clip(text, TextLength);
        lock (_lock)
        {
            var r = GetStitched(area);
            int k = y * AutomapStitchedRecord.Size + x;
            if (noteId.Length == 0 && text.Length == 0)
                r.NoteMap.Remove(k);
            else
                r.NoteMap[k] = new AutomapNote(noteId, text);
            Revision++;
        }
    }

    /// <summary>Sets, replaces or (an empty ID and text) removes the note on a square of map <paramref name="id"/>, a 16 × 16 one
    /// unless it was recorded.</summary>
    public void SetNote(int id, int x, int y, string noteId, string text) => SetNote(null, id, x, y, noteId, text);

    /// <summary>The same on <paramref name="map"/>.</summary>
    public void SetNote(AreaMap map, int x, int y, string noteId, string text) => SetNote(map, map.Id, x, y, noteId, text);

    private void SetNote(AreaMap? map, int id, int x, int y, string noteId, string text)
    {
        noteId = Clip(noteId, IdLength);
        text = Clip(text, TextLength);
        lock (_lock)
        {
            var r = map is null ? Get(id) : Get(map);
            if (x < 0 || y < 0 || x >= r.Width || y >= r.Height)
                return;
            int k = y * r.Width + x;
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
    /// (square 0 the first digit's high bit; <c>"w"</c> and <c>"h"</c> beside them for a map that is not 16 × 16). Version 2 adds <c>"areas"</c>, the stitched areas by script id
    /// (<see cref="StitchedJson"/>); a version 1 section (no <c>"areas"</c>) loads with none. Null when nothing is
    /// recorded.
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
                if ((r.Width, r.Height) != (AreaMap.Size, AreaMap.Size))
                    (m["w"], m["h"]) = (r.Width, r.Height);
                if (notes.Count > 0)
                    m["notes"] = notes;
                maps[id.ToString(CultureInfo.InvariantCulture)] = m;
            }
            var areas = new JsonObject();
            foreach (var (id, r) in _areas)
                if (!r.Empty)
                    areas[id.ToString(CultureInfo.InvariantCulture)] = StitchedJson(r);
            if (maps.Count == 0 && areas.Count == 0)
                return null;
            var section = new JsonObject { ["version"] = Version, ["maps"] = maps };
            if (areas.Count > 0)
                section["areas"] = areas;
            if (_pairFix != default)
                section["pairFix"] = new JsonObject { ["script"] = _pairFix.Script, ["x"] = _pairFix.Dx, ["y"] = _pairFix.Dy };
            return section;
        }
    }

    /// <summary>Replaces the state with a save's section (null: an older save or none: empty). Unknown or broken
    /// entries are skipped.</summary>
    public void Load(JsonNode? node)
    {
        lock (_lock)
        {
            _maps.Clear();
            _areas.Clear();
            _pairFix = node?["pairFix"] is JsonObject fix && Int(fix["script"]) is { } fs && Int(fix["x"]) is { } fx
                && Int(fix["y"]) is { } fy ? (fs, fx, fy) : default;
            Revision++;
            if (node?["areas"] is JsonObject areas)
                foreach (var (key, value) in areas)
                    if (int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int area) && value is JsonObject a)
                        ReadStitched(a, GetStitched(area));
            if (node?["maps"] is not JsonObject maps)
                return;
            foreach (var (key, value) in maps)
            {
                if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || value is not JsonObject m)
                    continue;
                int w = Int(m["w"]) ?? AreaMap.Size, h = Int(m["h"]) ?? AreaMap.Size;
                if (w is < 1 or > AutomapMapRecord.LongestSide || h is < 1 or > AutomapMapRecord.LongestSide)
                    continue;
                var r = _maps[id] = new AutomapMapRecord(w, h);
                ReadHex(m["seen"], r.SeenBits);
                ReadHex(m["visited"], r.VisitedBits);
                r.AreaMapAllowed = m["areaMap"] is JsonValue v && v.TryGetValue(out bool b) && b;
                if (m["notes"] is JsonArray notes)
                    foreach (var n in notes)
                        if (n is JsonObject o && Int(o["x"]) is { } x && Int(o["y"]) is { } y && x >= 0 && y >= 0 && x < w && y < h)
                        {
                            string nid = Clip(Str(o["id"]), IdLength), text = Clip(Str(o["text"]), TextLength);
                            if (nid.Length > 0 || text.Length > 0)
                                r.NoteMap[y * w + x] = new AutomapNote(nid, text);
                        }
            }
        }
    }

    /// <summary>
    /// One stitched area: <c>{"x": X0, "y": Y0, "w": W, "h": H, "squares": HEX, "notes": [...]}</c>, the box around
    /// every square holding anything, row by row, three hex digits a square: the flags (1 seen, 2 stood on, 4 in a
    /// visited room), then the faces byte (<see cref="AutomapStitchedRecord.Face"/>: 2 bits a face, north lowest).
    /// </summary>
    private static JsonObject StitchedJson(AutomapStitchedRecord r)
    {
        const int n = AutomapStitchedRecord.Size;
        int x0 = n, y0 = n, x1 = -1, y1 = -1;
        for (int k = 0; k < AutomapStitchedRecord.Squares; k++)
            if (r.SeenBits[k] || r.VisitedBits[k] || r.RoomBits[k] || r.FaceBits[k] != 0 || r.NoteMap.ContainsKey(k))
            {
                int x = k % n, y = k / n;
                (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
            }
        var o = new JsonObject();
        if (x1 >= 0)
        {
            var sb = new System.Text.StringBuilder((x1 - x0 + 1) * (y1 - y0 + 1) * 3);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int k = y * n + x;
                    int flags = (r.SeenBits[k] ? 1 : 0) | (r.VisitedBits[k] ? 2 : 0) | (r.RoomBits[k] ? 4 : 0);
                    sb.Append("0123456789abcdef"[flags]).Append(r.FaceBits[k].ToString("x2", CultureInfo.InvariantCulture));
                }
            o["x"] = x0;
            o["y"] = y0;
            o["w"] = x1 - x0 + 1;
            o["h"] = y1 - y0 + 1;
            o["squares"] = sb.ToString();
        }
        var notes = new JsonArray();
        foreach (var (x, y, note) in r.Notes)
            notes.Add(new JsonObject { ["x"] = x, ["y"] = y, ["id"] = note.Id, ["text"] = note.Text });
        if (notes.Count > 0)
            o["notes"] = notes;
        return o;
    }

    private static void ReadStitched(JsonObject o, AutomapStitchedRecord r)
    {
        const int n = AutomapStitchedRecord.Size;
        string squares = Str(o["squares"]);
        if (Int(o["x"]) is { } x0 && Int(o["y"]) is { } y0 && Int(o["w"]) is { } w && Int(o["h"]) is { } h
            && w is > 0 and <= n && h is > 0 and <= n && AutomapStitchedRecord.InMap(x0, y0))
            for (int i = 0; i < w * h && i * 3 + 2 < squares.Length; i++)
            {
                int x = x0 + i % w, y = y0 + i / w;
                if (!AutomapStitchedRecord.InMap(x, y))
                    continue;
                int k = y * n + x;
                int flags = HexDigit(squares[i * 3]);
                r.SeenBits[k] = (flags & 1) != 0;
                r.VisitedBits[k] = (flags & 2) != 0;
                r.RoomBits[k] = (flags & 4) != 0;
                r.FaceBits[k] = (byte)(HexDigit(squares[i * 3 + 1]) << 4 | HexDigit(squares[i * 3 + 2]));
            }
        if (o["notes"] is JsonArray notes)
            foreach (var note in notes)
                if (note is JsonObject no && Int(no["x"]) is { } x && Int(no["y"]) is { } y && AutomapStitchedRecord.InMap(x, y))
                {
                    string nid = Clip(Str(no["id"]), IdLength), text = Clip(Str(no["text"]), TextLength);
                    if (nid.Length > 0 || text.Length > 0)
                        r.NoteMap[y * n + x] = new AutomapNote(nid, text);
                }
    }

    private static int HexDigit(char c) => char.IsAsciiHexDigit(c) ? Convert.ToInt32(c.ToString(), 16) : 0;

    private static int? Int(JsonNode? n) => n is JsonValue v && v.TryGetValue(out int i) ? i : null;
    private static string Str(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : "";

    private static string Hex(bool[] bits)
    {
        var c = new char[(bits.Length + 3) / 4];
        int Bit(int k, int value) => k < bits.Length && bits[k] ? value : 0;
        for (int i = 0; i < c.Length; i++)
        {
            int v = Bit(i * 4, 8) | Bit(i * 4 + 1, 4) | Bit(i * 4 + 2, 2) | Bit(i * 4 + 3, 1);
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
            for (int b = 0; b < 4 && i * 4 + b < bits.Length; b++)
                bits[i * 4 + b] = (v & (8 >> b)) != 0;
        }
    }
}

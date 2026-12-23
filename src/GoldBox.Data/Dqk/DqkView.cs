using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Data.Dqk;

/// <summary>
/// The Dark Queen's 3D view (docs/re/dqk-art.md section 7): 0x6113A walks the map as every older game does (<see cref="View3D.Pieces"/>),
/// but her wall sets hold whole pieces, three sets at a time as the map's header names them, and the map names its backdrops
/// too. Draws into an <see cref="IndexedFrame"/> of screen colours; <see cref="Colours"/> are the screen's.
/// </summary>
public sealed class DqkViewScreen
{
    /// <summary>Where the map's header holds the wall sets (three) and the backdrops (three); 255 is none.</summary>
    public const int WallSets = 2, Backdrops = 5;

    private const int Slots = 3, Kinds = 5, Cell = 8, FirstWallColour = 32, WallColours = 37;
    /// <summary>The backdrop under an open sky where the map names none (0x60BCC).</summary>
    private const int OpenSky = 0x22;
    private const int View = View3D.Cells * Cell;

    private readonly Func<string, int, byte[]?> _block;
    private readonly IReadOnlyList<int> _column, _row;
    private readonly WallSet?[] _walls = new WallSet?[Slots];
    private readonly Dictionary<int, PodStill?> _backs = [];
    private PodStill? _areaMap;
    private bool _areaMapRead;
    private int _backColours = -1;

    private sealed record WallSet(int Id, IReadOnlyDictionary<int, DqkPicture> Parts, DqkColours? Colours);

    public DqkViewScreen(Func<string, int, byte[]?> block, IReadOnlyList<int> column, IReadOnlyList<int> row)
    {
        (_block, _column, _row) = (block, column, row);
        Colours = VgaPalette.WithEga();
    }

    /// <summary>The view of a module, or null when it has no piece places.</summary>
    public static DqkViewScreen? Open(GameModule module) =>
        module.Modules.File(ViewTablesDocument.RelativePath) is { } p
        && ModuleJson.Read<ViewTablesDocument>(p) is { Column.Length: ViewLayout.Pieces, Row.Length: ViewLayout.Pieces } d
            ? new DqkViewScreen(module.ArtData, d.Column, d.Row) : null;

    /// <summary>The colours on the screen.</summary>
    public VgaPalette Colours { get; }

    /// <summary>The view's colours were overwritten (a picture, a fight): the next <see cref="Draw"/> puts them back.</summary>
    public void ColoursLost() => _backColours = -1;

    /// <summary>
    /// The view from (<paramref name="px"/>, <paramref name="py"/>), its corner at (<paramref name="x"/>, <paramref name="y"/>).
    /// <paramref name="eventByte"/> is the square's: bit 7 says indoors. <paramref name="hour"/> turns the open-air backdrops (32 up) to
    /// their night picture before 6 and from 20 on.
    /// </summary>
    public void Draw(IndexedFrame f, int x, int y, AreaMap map, int px, int py, int facing, int eventByte, int hour)
    {
        LoadSets(map);
        int back = Backdrop(map, px, py, eventByte, hour);
        f.FillRect(x, y, View, View, 0); // the program's three fills, colour 0 `[?]` (nothing sets them)
        if (back != 0xFF && Back(back) is { Items.Count: > 0 } b)
        {
            if (_backColours != back)
                Colours.Load(b.Colours.First, b.Colours.Rgb6);
            VgaDraw.PictureIn(f, x, y, View, View, x + b.X, y + b.Y, b.Width, b.Height, b.Items[0]);
        }
        if (_backColours == -1)
            LoadWallColours();
        _backColours = back;
        foreach (var p in View3D.Pieces(map, px, py, facing, _column, _row))
            Piece(f, x, y, p);
    }

    /// <summary>The backdrop's BACK number, 255 for none (0x60AFC): indoors the map's by the square's two bits (the third value has none), in the
    /// open the map's third one, or the sky where the bits are 0.</summary>
    public static int Backdrop(AreaMap map, int px, int py, int eventByte, int hour)
    {
        int bits = BackdropBits(map, px, py), id;
        int Of(int k) => map.Header.Length > Backdrops + k ? map.Header[Backdrops + k] : 0xFF;
        if ((eventByte & 0x80) == 0)
            id = bits == 0 ? OpenSky : Of(2);
        else
            id = bits < 3 ? Of(bits) : 0xFF;
        return id is >= 0x20 and not 0xFF && (hour < 6 || hour >= 20) ? id + 1 : id;
    }

    /// <summary>0x610E7: bits 1 and 3 of the square's fourth plane; off the map 0.</summary>
    private static int BackdropBits(AreaMap map, int px, int py)
    {
        if (!map.Contains(px, py))
            return 0;
        int v = map.Planes[3 * map.Width * map.Height + py * map.Width + px];
        return (v & 8) >> 2 | (v & 2) >> 1;
    }

    /// <summary>The area map in the view's place (0x608ED): 11 x 11 squares around the party, kept inside the map, then its arrow.</summary>
    public void DrawAreaMap(IndexedFrame f, int x, int y, AreaMap map, int px, int py, int facing)
    {
        if (!_areaMapRead)
            (_areaMap, _areaMapRead) = (_block("TOPVIEW", 0) is { } b ? PodStill.TryDecode(b) : null, true);
        if (_areaMap is not { } tiles)
            return;
        void Tile(int col, int row, int item)
        {
            if (item < tiles.Items.Count)
                VgaDraw.PictureIn(f, x, y, View, View, x + Cell * col, y + Cell * row, tiles.Width, tiles.Height, tiles.Items[item], 0xFF);
        }
        int x0 = Math.Max(0, Math.Min(map.Width - View3D.Cells, px - 5)), y0 = Math.Max(0, Math.Min(map.Height - View3D.Cells, py - 5));
        for (int r = 0; r < View3D.Cells; r++)
            for (int c = 0; c < View3D.Cells; c++)
                Tile(c, r, (map.Wall(x0 + c, y0 + r, Facing.North) != 0 ? 1 : 0) + (map.Wall(x0 + c, y0 + r, Facing.East) != 0 ? 2 : 0)
                    + (map.Wall(x0 + c, y0 + r, Facing.South) != 0 ? 4 : 0) + (map.Wall(x0 + c, y0 + r, Facing.West) != 0 ? 8 : 0));
        Tile(px - x0, py - y0, 16 + facing / 2);
    }

    private PodStill? Back(int id)
    {
        if (!_backs.TryGetValue(id, out var s))
            _backs[id] = s = _block("BACK1", id) is { } b ? PodStill.TryDecode(b) : null;
        return s;
    }

    /// <summary>The map's three wall sets (0x61A7D); 255 leaves the slot's old set.</summary>
    private void LoadSets(AreaMap map)
    {
        for (int k = 0; k < Slots; k++)
        {
            int id = map.Header.Length > WallSets + k ? map.Header[WallSets + k] : 0xFF;
            if (id == 0xFF || _walls[k]?.Id == id)
                continue;
            _walls[k] = Set(id);
            _backColours = -1;
        }
    }

    private WallSet Set(int id)
    {
        var parts = new Dictionary<int, DqkPicture>();
        DqkColours? colours = null;
        if (_block("8X8D1", id) is { } b)
        {
            var library = new HlibFile(b);
            foreach (int n in library.Ids)
                if (library.Entry(n) is { } part)
                {
                    if (DqkPicture.KindOf(part) == DqkArtKind.Colours)
                        colours ??= DqkColours.Decode(part);
                    else if (DqkPicture.Decode(part) is { } p)
                        parts[n] = p;
                }
        }
        return new WallSet(id, parts, colours);
    }

    /// <summary>Slot k's 37 colours go 37 k further up.</summary>
    private void LoadWallColours()
    {
        for (int k = 0; k < Slots; k++)
            if (_walls[k]?.Colours is { } c)
                Colours.Load(c.First + WallColours * k, [.. c.Rgb.Select(v => (byte)(v >> 2))]);
    }

    /// <summary>The piece drawer 0x60C26: a wall type is a set (five each) and a kind; places 0 to 6 lie a cell lower than their row says.</summary>
    private void Piece(IndexedFrame f, int x, int y, ViewPiece piece)
    {
        int slot = (piece.Wall - 1) / Kinds, kind = (piece.Wall - 1) % Kinds, p = piece.Piece + 1;
        if (p == 10)
        {
            p = 0;
            if (kind > 1)
                kind = 0;
        }
        if (slot >= Slots || _walls[slot] is not { } set)
            return;
        int left = x + Cell * piece.Column, top = y + Cell * (p < 8 ? piece.Row + 1 : piece.Row);
        void Part(int n)
        {
            if (!set.Parts.TryGetValue(n, out var d))
                return;
            var px = d.Pixels;
            for (int r = 0; r < d.Height; r++)
                for (int c = 0; c < d.Width; c++)
                {
                    int i = r * d.Width + c, sx = left - d.X + c, sy = top - d.Y + r;
                    if (d.Clear?[i] == true || sx < x || sy < y || sx >= x + View || sy >= y + View)
                        continue;
                    byte v = px[i];
                    f[sx, sy] = v is >= FirstWallColour and < FirstWallColour + WallColours ? (byte)(v + WallColours * slot) : v;
                }
        }
        if (kind < 2)
            Part(kind * 10 + p + 1);
        else
        {
            Part(p + 1);
            Part(kind * 9 + p + 2);
        }
    }
}

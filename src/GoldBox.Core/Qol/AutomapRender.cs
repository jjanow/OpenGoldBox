using GoldBox.Core.Doors;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>What the automap shows over its squares (docs/automap.md "Overlay").</summary>
public enum AutomapOverlay
{
    /// <summary>The notes' IDs.</summary>
    Notes,
    /// <summary>Nothing over the squares.</summary>
    None,
    /// <summary>The square's event byte (a debug view, lane J's; shown only when <see cref="AutomapRender.EventOverlay"/> is set).</summary>
    Events,
}

/// <summary>
/// Draws the automap in EGA colours (indices 0–15 only, so the PNG export can use the EGA palette): one cell per square,
/// each square's four faces drawn inside its own cell (one-way walls show as one line), the party's arrow, the cursor,
/// the overlay. Our own drawing: no original has an automap (the program's Area map is <see cref="View3D.ComposeAreaMap"/>).
/// </summary>
public static class AutomapRender
{
    public const byte Black = 0, Blue = 1, Green = 2, Cyan = 3, DarkGrey = 8, Grey = 7, LightGreen = 10, LightCyan = 11,
        LightRed = 12, LightMagenta = 13, Yellow = 14, White = 15;

    /// <summary>
    /// The debug overlay's text for a square (lane J's ECL tools): given the map and the square, up to three characters
    /// (e.g. the event byte in hex), or null. Null here: the overlay cycle has no EVENTS step.
    /// </summary>
    public static Func<AreaMap, int, int, string?>? EventOverlay { get; set; }

    /// <summary>The squares a side the automap shows at once.</summary>
    public const int Span = AreaMap.Size;

    /// <summary>
    /// Draws map <paramref name="map"/> with its record at (<paramref name="ox"/>, <paramref name="oy"/>), cells of
    /// <paramref name="cell"/> pixels (≥ 8). <paramref name="reveal"/> draws every square as seen (the cheat).
    /// A map longer than <paramref name="span"/> squares shows the window of them that starts at <paramref name="from"/>.
    /// </summary>
    public static void DrawMap(IndexedFrame f, int ox, int oy, int cell, AreaMap map, AutomapMapRecord? record, bool reveal,
        (int X, int Y, int Facing)? party, (int X, int Y)? cursor, AutomapOverlay overlay,
        (int X, int Y) from = default, int span = Span)
    {
        f.FillRect(ox, oy, cell * span, cell * span, Black);
        int endX = Math.Min(map.Width, from.X + span), endY = Math.Min(map.Height, from.Y + span);
        (ox, oy) = (ox - from.X * cell, oy - from.Y * cell); // where square (0, 0) would be
        bool Shown(int x, int y) => x >= from.X && y >= from.Y && x < endX && y < endY;
        for (int y = from.Y; y < endY; y++)
            for (int x = from.X; x < endX; x++)
            {
                bool seen = reveal || record?.Seen(x, y) == true;
                if (!seen)
                    continue;
                int x0 = ox + x * cell, y0 = oy + y * cell;
                f.FillRect(x0 + 1, y0 + 1, cell - 2, cell - 2, record?.Visited(x, y) == true ? Blue : Black);
                // corner dots: the grid of the seen part
                f[x0, y0] = DarkGrey;
                f[x0 + cell - 1, y0] = DarkGrey;
                f[x0, y0 + cell - 1] = DarkGrey;
                f[x0 + cell - 1, y0 + cell - 1] = DarkGrey;
                foreach (int face in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
                    DrawFace(f, x0, y0, cell, face, StitchPlacement.CodeOf(map, x, y, face));
            }
        if (overlay != AutomapOverlay.None)
            for (int y = from.Y; y < endY; y++)
                for (int x = from.X; x < endX; x++)
                {
                    string? label = overlay switch
                    {
                        AutomapOverlay.Notes => record?.Note(x, y) is { } n ? (n.Id.Length > 0 ? n.Id : "*") : null,
                        AutomapOverlay.Events => EventOverlay?.Invoke(map, x, y),
                        _ => null,
                    };
                    if (label is { Length: > 0 })
                    {
                        label = label.Length > 3 ? label[..3] : label;
                        int w = TinyFont.Width(label);
                        int lx = ox + x * cell + Math.Max(1, (cell - w) / 2), ly = oy + y * cell + (cell - TinyFont.Height) / 2;
                        f.FillRect(lx - 1, ly - 1, w + 1, TinyFont.Height + 2, Black);
                        TinyFont.Draw(f, lx, ly, label, overlay == AutomapOverlay.Notes ? LightMagenta : LightCyan);
                    }
                }
        if (party is var (px, py, pf) && Shown(px, py))
            DrawArrow(f, ox + px * cell + cell / 2, oy + py * cell + cell / 2, pf, LightRed);
        if (cursor is var (cx, cy) && Shown(cx, cy))
            Outline(f, ox + cx * cell, oy + cy * cell, cell, cell, Yellow);
    }

    /// <summary>
    /// A window of a stitched area's big map (docs/automap.md "Stitched areas"): <paramref name="columns"/> ×
    /// <paramref name="rows"/> squares from big square (<paramref name="x0"/>, <paramref name="y0"/>), drawn as
    /// <see cref="DrawMap"/> draws a 16 × 16 map, from the faces the record copied. <paramref name="reveal"/> adds the
    /// squares of the rooms the party has stood in (REVEAL MAP: the big map exists only as the scripts' moves). The
    /// party and the cursor in big-map squares.
    /// </summary>
    public static void DrawStitched(IndexedFrame f, int ox, int oy, int cell, int columns, int rows, int x0, int y0,
        AutomapStitchedRecord? record, bool reveal, (int X, int Y, int Facing)? party, (int X, int Y)? cursor, AutomapOverlay overlay)
    {
        f.FillRect(ox, oy, cell * columns, cell * rows, Black);
        if (record is null)
            return;
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < columns; i++)
            {
                int x = x0 + i, y = y0 + j;
                if (!record.Seen(x, y) && !(reveal && record.InRoom(x, y)))
                    continue;
                int px = ox + i * cell, py = oy + j * cell;
                f.FillRect(px + 1, py + 1, cell - 2, cell - 2, record.Visited(x, y) ? Blue : Black);
                f[px, py] = DarkGrey;
                f[px + cell - 1, py] = DarkGrey;
                f[px, py + cell - 1] = DarkGrey;
                f[px + cell - 1, py + cell - 1] = DarkGrey;
                foreach (int face in new[] { Facing.North, Facing.East, Facing.South, Facing.West })
                    DrawFace(f, px, py, cell, face, record.Face(x, y, face));
            }
        if (overlay == AutomapOverlay.Notes)
            foreach (var (x, y, n) in record.Notes)
            {
                int i = x - x0, j = y - y0;
                if (i < 0 || j < 0 || i >= columns || j >= rows)
                    continue;
                string label = n.Id.Length > 0 ? n.Id : "*";
                int w = TinyFont.Width(label);
                int lx = ox + i * cell + Math.Max(1, (cell - w) / 2), ly = oy + j * cell + (cell - TinyFont.Height) / 2;
                f.FillRect(lx - 1, ly - 1, w + 1, TinyFont.Height + 2, Black);
                TinyFont.Draw(f, lx, ly, label, LightMagenta);
            }
        if (party is var (qx, qy, qf) && qx - x0 is >= 0 and var pi && pi < columns && qy - y0 is >= 0 and var pj && pj < rows)
            DrawArrow(f, ox + pi * cell + cell / 2, oy + pj * cell + cell / 2, qf, LightRed);
        if (cursor is var (cx, cy) && cx - x0 is >= 0 and var ci && ci < columns && cy - y0 is >= 0 and var cj && cj < rows)
            Outline(f, ox + ci * cell, oy + cj * cell, cell, cell, Yellow);
    }

    /// <summary>The first square of a <paramref name="span"/>-square window around <paramref name="centre"/> on the big
    /// map, kept inside it.</summary>
    public static int WindowStart(int centre, int span) => WindowStart(centre, span, AutomapStitchedRecord.Size);

    /// <summary>The same on a side of <paramref name="side"/> squares (0 where the whole side fits).</summary>
    public static int WindowStart(int centre, int span, int side) => Math.Clamp(centre - span / 2, 0, Math.Max(0, side - span));

    /// <summary>
    /// One face, inset one pixel into its own square: a wall that blocks (barrier 0) white, a door (2 or 3) yellow with
    /// a gap in its middle, a wall picture that can be walked through (barrier 1: an arch, a hedge…) dotted green.
    /// No wall: nothing.
    /// </summary>
    private static void DrawFace(IndexedFrame f, int x0, int y0, int cell, int face, FaceCode code)
    {
        if (code == FaceCode.None)
            return;
        int a = 1, b = cell - 2;
        for (int i = a; i <= b; i++)
        {
            byte c;
            switch (code)
            {
                case FaceCode.Wall: c = White; break;
                case FaceCode.Passable:
                    if (i % 2 == 0) continue;
                    c = LightGreen;
                    break;
                default:
                    if (i > cell / 2 - 2 && i < cell / 2 + 1) continue;
                    c = Yellow;
                    break;
            }
            var (x, y) = face switch
            {
                Facing.North => (x0 + i, y0 + 1),
                Facing.South => (x0 + i, y0 + cell - 2),
                Facing.West => (x0 + 1, y0 + i),
                _ => (x0 + cell - 2, y0 + i),
            };
            f[x, y] = c;
        }
    }

    /// <summary>The party's arrow, 7 pixels long, centred on (cx, cy), pointing along <paramref name="facing"/>.</summary>
    public static void DrawArrow(IndexedFrame f, int cx, int cy, int facing, byte colour)
    {
        // Drawn pointing north, then turned: (dx, dy) of the arrow's pixels.
        for (int dy = -3; dy <= 3; dy++)
        {
            int half = dy switch { -3 => 0, -2 => 1, -1 => 2, _ => 0 };
            for (int dx = -half; dx <= half; dx++)
                Plot(f, cx, cy, dx, dy, facing, colour);
        }
    }

    private static void Plot(IndexedFrame f, int cx, int cy, int dx, int dy, int facing, byte colour)
    {
        var (x, y) = facing switch
        {
            Facing.East => (-dy, dx),
            Facing.South => (-dx, -dy),
            Facing.West => (dy, -dx),
            _ => (dx, dy),
        };
        int px = cx + x, py = cy + y;
        if (px >= 0 && py >= 0 && px < f.Width && py < f.Height)
            f[px, py] = colour;
    }

    public static void Outline(IndexedFrame f, int x, int y, int w, int h, byte colour)
    {
        for (int i = 0; i < w; i++)
        {
            f[x + i, y] = colour;
            f[x + i, y + h - 1] = colour;
        }
        for (int i = 0; i < h; i++)
        {
            f[x, y + i] = colour;
            f[x + w - 1, y + i] = colour;
        }
    }

    /// <summary>
    /// The overland in miniature (docs/automap.md "Overland"): each of the map's squares as a
    /// <paramref name="tilePixels"/>-pixel block sampled from its drawn tile (<see cref="OverlandMap.DrawnTile"/>,
    /// <paramref name="tile"/> gives a 24 × 24 tile's pixels, null: grey), and the party's square outlined.
    /// </summary>
    public static void DrawOverland(IndexedFrame f, int ox, int oy, int tilePixels, OverlandMap map, Func<int, byte[]?> tile,
        Func<ushort, ushort> cell, (int X, int Y)? party, bool blink)
    {
        int step = Overland.TilePixels / tilePixels;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var px = tile(map.DrawnTile(x, y, cell));
                for (int sy = 0; sy < tilePixels; sy++)
                    for (int sx = 0; sx < tilePixels; sx++)
                    {
                        int i = (sy * step + step / 2) * Overland.TilePixels + sx * step + step / 2;
                        f[ox + x * tilePixels + sx, oy + y * tilePixels + sy] =
                            px is { Length: Overland.TilePixels * Overland.TilePixels } ? px[i] : DarkGrey;
                    }
            }
        if (party is var (qx, qy) && qx >= 0 && qy >= 0 && qx < map.Width && qy < map.Height)
        {
            Outline(f, ox + qx * tilePixels - 2, oy + qy * tilePixels - 2, tilePixels + 4, tilePixels + 4, blink ? White : LightRed);
            Outline(f, ox + qx * tilePixels - 1, oy + qy * tilePixels - 1, tilePixels + 2, tilePixels + 2, Black);
        }
    }
}

/// <summary>A 3 × 5 pixel font (capitals, digits, space, '-', '.', ',', ':'), ours, for the automap's note IDs and the
/// PNG export, where the game font's 8 × 8 cells do not fit.</summary>
public static class TinyFont
{
    public const int Height = 5, Advance = 4;

    private static readonly Dictionary<char, string> Glyphs = new()
    {
        ['A'] = "010101111101101", ['B'] = "110101110101110", ['C'] = "011100100100011", ['D'] = "110101101101110",
        ['E'] = "111100110100111", ['F'] = "111100110100100", ['G'] = "011100101101011", ['H'] = "101101111101101",
        ['I'] = "111010010010111", ['J'] = "001001001101010", ['K'] = "101101110101101", ['L'] = "100100100100111",
        ['M'] = "101111111101101", ['N'] = "110101101101101", ['O'] = "010101101101010", ['P'] = "110101110100100",
        ['Q'] = "010101101110011", ['R'] = "110101110101101", ['S'] = "011100010001110", ['T'] = "111010010010010",
        ['U'] = "101101101101111", ['V'] = "101101101101010", ['W'] = "101101111111101", ['X'] = "101101010101101",
        ['Y'] = "101101010010010", ['Z'] = "111001010100111",
        ['0'] = "111101101101111", ['1'] = "010110010010111", ['2'] = "110001010100111", ['3'] = "110001010001110",
        ['4'] = "101101111001001", ['5'] = "111100110001110", ['6'] = "011100111101111", ['7'] = "111001010010010",
        ['8'] = "111101111101111", ['9'] = "111101111001110",
        ['-'] = "000000111000000", ['.'] = "000000000000010", [','] = "000000000010100", [':'] = "000010000010000",
        ['*'] = "000101010101000", ['/'] = "001001010100100", ['('] = "010100100100010", [')'] = "010001001001010",
        ['?'] = "110001010000010", ['!'] = "010010010000010", ['\''] = "010010000000000", [' '] = "000000000000000",
    };

    public static int Width(string s) => s.Length == 0 ? 0 : s.Length * Advance - 1;

    public static void Draw(IndexedFrame f, int x, int y, string s, byte colour)
    {
        foreach (char ch in s.ToUpperInvariant())
        {
            if (Glyphs.TryGetValue(ch, out var g))
                for (int r = 0; r < Height; r++)
                    for (int c = 0; c < 3; c++)
                        if (g[r * 3 + c] == '1' && x + c >= 0 && y + r >= 0 && x + c < f.Width && y + r < f.Height)
                            f[x + c, y + r] = colour;
            x += Advance;
        }
    }
}

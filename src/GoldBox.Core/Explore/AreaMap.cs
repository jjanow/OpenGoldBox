using GoldBox.Core.Doors;

namespace GoldBox.Core.Explore;

/// <summary>
/// A 16×16 3D-area map as the engine holds it in memory (docs/re/geo-format.md "Layout"): four 256-byte planes, walls
/// N/E, walls S/W, event byte, barriers; square (x, y) at y·16 + x. The accessors follow the program's three map
/// readers (wall GAME.OVR 0x2ED72, barrier 0x2EC47, event 0x2EE71): a coordinate off the map wraps to the other side,
/// except while the current script is 0 or 10 (<see cref="Bounded"/>), when an off-map square reads 0. Dark Queen's maps
/// have a size of their own (10 to 39 squares a side): there the planes are Width × Height bytes and a square is y·Width + x.
/// </summary>
public sealed class AreaMap
{
    public const int Size = 16;
    public const int PlaneSize = 256;
    public const int PlanesLength = 4 * PlaneSize;

    private readonly byte[] _planes;

    public int Width { get; } = Size;
    public int Height { get; } = Size;

    /// <summary>
    /// Dark Queen (0x60D84) reads only the low bit of a face's barrier (1 = open), and its wall reader (0x60F08) wraps even
    /// where the other two read an off-map square as nothing.
    /// </summary>
    public bool OneBitBarriers { get; init; }

    /// <summary>The map block's bytes before the planes (Dark Queen: height, width, three wall sets, three backdrops; empty: none kept).</summary>
    public byte[] Header { get; init; } = [];

    private int Squares => Width * Height;

    /// <summary>The map's GEO block id (also the VM's $49C5 after LOADFILES).</summary>
    public int Id { get; }

    /// <summary>
    /// True while the current ECL script is 0 (New Phlan) or 10 (Valhingen Graveyard): squares off the map read as
    /// no wall, no barrier, event 0, instead of wrapping (GAME.OVR 0x2EC5D).
    /// </summary>
    public bool Bounded { get; set; }

    /// <summary>
    /// True while Gateway's overland tiles are up (<see cref="CotabPictures.TileMap"/>): plane 0 is then a tile number, so a face's barrier
    /// is read whatever its wall nibble is (<c>tpov_0123:082a</c>). Null: never.
    /// </summary>
    public Func<bool>? TileFaces { get; set; }

    /// <summary>The tile byte of a square on the map while <see cref="TileFaces"/> holds: plane 0 as it is.</summary>
    public int TileByte(int x, int y) => _planes[y * Width + x];

    /// <param name="planes">The four planes (1024 bytes, without the GEO block's 2-byte header). Copied.</param>
    public AreaMap(ReadOnlySpan<byte> planes, int id = -1)
    {
        if (planes.Length != PlanesLength)
            throw new ArgumentException($"map planes are {planes.Length} bytes, expected {PlanesLength}", nameof(planes));
        _planes = planes.ToArray();
        Id = id;
    }

    /// <summary>A map of its own size (Dark Queen): four planes of width × height bytes. Copied.</summary>
    public AreaMap(ReadOnlySpan<byte> planes, int width, int height, int id = -1)
    {
        if (width is < 1 or > 127 || height is < 1 or > 127 || planes.Length != 4 * width * height)
            throw new ArgumentException($"map planes are {planes.Length} bytes, not four of {width} × {height}", nameof(planes));
        _planes = planes.ToArray();
        (Width, Height, Id) = (width, height, id);
    }

    /// <summary>
    /// The program's map buffer before any GEO block was read into it: 0x400 bytes from GetMem at the start-up (GAME.OVR
    /// 0xE66B, DS:6A5C), never cleared; DOSBox-X (s43, a start-up Load of a save whose Load reads no map) read all zeros.
    /// On other machines whatever DOS left in that memory: a machine artifact, rule (b); the engine takes zeros.
    /// </summary>
    public static AreaMap Unread() => new(new byte[PlanesLength]);

    /// <summary>The live planes (the door code edits plane 3; <see cref="DoorMap"/> works on this span).</summary>
    public Span<byte> Planes => _planes;

    /// <summary>The same live planes as an array (shared with the encounter host's <c>MapPlanes</c>, never copied).</summary>
    public byte[] PlanesArray => _planes;

    /// <summary>The square is on this map.</summary>
    public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    /// <summary>The square is on a 16 × 16 map.</summary>
    public static bool InMap(int x, int y) => x is >= 0 and < Size && y is >= 0 and < Size;

    /// <summary>
    /// The accessors' coordinate rule: on the map → itself; off the map → null when <see cref="Bounded"/>, else
    /// "wrapped" the program's way: any x &gt; 15 becomes 0 and any x &lt; 0 becomes 15 (likewise y), not a modulo.
    /// So the 3D view's far row, which looks up to 3 squares sideways, reads x = −2 as 15, not 14 (a quirk kept).
    /// </summary>
    private (int X, int Y)? Resolve(int x, int y, bool wall = false)
    {
        if (Contains(x, y))
            return (x, y);
        if (Bounded && !(wall && OneBitBarriers))
            return null;
        // GetWallType b100:04a6 / GetPassage b100:037b: x > 15 → 0, x < 0 → 15 (likewise y). Not a modulo.
        if (x >= Width) x = 0;
        if (x < 0) x = Width - 1;
        if (y >= Height) y = 0;
        if (y < 0) y = Height - 1;
        return (x, y);
    }

    /// <summary>Wall type 0..15 of one face (0 = no wall). 1..15 pick a wall picture: slot (t−1)/5 + 1, wall (t−1)%5.</summary>
    public int Wall(int x, int y, int facing)
    {
        if (Resolve(x, y, wall: true) is not var (cx, cy))
            return 0;
        int i = cy * Width + cx;
        return facing switch
        {
            Facing.North => _planes[i] >> 4,
            Facing.East => _planes[i] & 15,
            Facing.South => _planes[Squares + i] >> 4,
            Facing.West => _planes[Squares + i] & 15,
            _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "cardinal facings only"),
        };
    }

    /// <summary>
    /// The barrier of one face as the engine reads it: 1 (passable) where the face has no wall, else the stored two
    /// bits (0 impassable, 1 passable, 2 locked door, 3 harder door). Only this face is read (one-way walls).
    /// </summary>
    public DoorBarrier Passage(int x, int y, int facing)
    {
        if (Resolve(x, y) is not var (cx, cy))
            return DoorBarrier.Impassable;
        if (Wall(cx, cy, facing) == 0 && TileFaces?.Invoke() != true)
            return DoorBarrier.Passable;
        int shift = facing switch
        {
            Facing.North => 0,
            Facing.East => 2,
            Facing.South => 4,
            Facing.West => 6,
            _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "cardinal facings only"),
        };
        return (DoorBarrier)((_planes[3 * Squares + cy * Width + cx] >> shift) & (OneBitBarriers ? 1 : 3));
    }

    /// <summary>Dark Queen (0x610E7): bits 3 and 1 of the square's fourth plane as a number from 0 to 3, the backdrop the square looks at; off
    /// the map 0, whatever the script. Her scripts read it at $003D as the kind of place the party stands in.</summary>
    public int BackdropBits(int x, int y)
    {
        if (!Contains(x, y))
            return 0;
        int v = _planes[3 * Squares + y * Width + x];
        return (v & 8) >> 2 | (v & 2) >> 1;
    }

    /// <summary>The event byte of a square (plane 2). Bit 7 picks the second sky colour; the rest is the script's.</summary>
    public int Event(int x, int y) => Resolve(x, y) is var (cx, cy) ? _planes[2 * Squares + cy * Width + cx] : 0;
}

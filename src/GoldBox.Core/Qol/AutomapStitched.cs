using GoldBox.Core.Doors;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Qol;

/// <summary>
/// What the automap holds for one stitched area (docs/automap.md "Stitched areas"; SotSB's big areas laid over one
/// 16 × 16 map): a <see cref="Size"/> × <see cref="Size"/> map in the scripts' own big-map coordinates ($4CFD / $4CFE),
/// keyed by the script area. Each square keeps what was copied from the 16 × 16 map at a record: seen, stood on, in a
/// visited room (drawn by REVEAL MAP), and its four faces as <see cref="FaceCode"/>s (turned to the big map), since one
/// 16 × 16 room serves several places and nothing can be read back from the map file.
/// </summary>
public sealed class AutomapStitchedRecord
{
    /// <summary>The big map's side: the scripts' pairs run 0–99 and wrap (block 80's step: 99 + 1 → 0, 0 − 1 → 99).</summary>
    public const int Size = 100;

    public const int Squares = Size * Size;

    internal readonly bool[] SeenBits = new bool[Squares];
    internal readonly bool[] VisitedBits = new bool[Squares];
    internal readonly bool[] RoomBits = new bool[Squares];

    /// <summary>Per square the four faces, 2 bits each (north in bits 0–1, then east, south, west).</summary>
    internal readonly byte[] FaceBits = new byte[Squares];

    internal readonly SortedDictionary<int, AutomapNote> NoteMap = [];

    public static bool InMap(int x, int y) => x is >= 0 and < Size && y is >= 0 and < Size;

    public bool Seen(int x, int y) => InMap(x, y) && SeenBits[y * Size + x];
    public bool Visited(int x, int y) => InMap(x, y) && VisitedBits[y * Size + x];

    /// <summary>The square lies in a room the party has stood in (REVEAL MAP draws these whole).</summary>
    public bool InRoom(int x, int y) => InMap(x, y) && RoomBits[y * Size + x];

    /// <summary>Face <paramref name="facing"/> (0, 2, 4, 6) of the square as copied: a <see cref="FaceCode"/>.</summary>
    public FaceCode Face(int x, int y, int facing) =>
        InMap(x, y) ? (FaceCode)((FaceBits[y * Size + x] >> (facing / 2 * 2)) & 3) : FaceCode.None;

    public AutomapNote? Note(int x, int y) => InMap(x, y) && NoteMap.TryGetValue(y * Size + x, out var n) ? n : null;

    public IEnumerable<(int X, int Y, AutomapNote Note)> Notes => NoteMap.Select(p => (p.Key % Size, p.Key / Size, p.Value));

    public int SeenCount => SeenBits.Count(b => b);

    internal bool Empty => !SeenBits.Any(b => b) && !RoomBits.Any(b => b) && NoteMap.Count == 0;
}

/// <summary>A face as the automap draws it: no wall, a wall that blocks, a wall picture walked through, a door.</summary>
public enum FaceCode : byte
{
    None = 0,
    Wall = 1,
    Passable = 2,
    Door = 3,
}

/// <summary>
/// How a 16 × 16 square lands on a stitched area's big map at one record: turned <see cref="Rotation"/> quarter turns
/// clockwise (SotSB $4CFF, block 32 only), then moved by (<see cref="Tx"/>, <see cref="Ty"/>), wrapping at
/// <see cref="AutomapStitchedRecord.Size"/>. Built so the party's square lands on the scripts' pair.
/// </summary>
public readonly record struct StitchPlacement(int Tx, int Ty, int Rotation)
{
    /// <summary>The placement that puts small square (<paramref name="x"/>, <paramref name="y"/>) on big square
    /// (<paramref name="bx"/>, <paramref name="by"/>), turned by <paramref name="rotation"/>.</summary>
    public static StitchPlacement Through(int x, int y, int bx, int by, int rotation)
    {
        var (rx, ry) = Turn(x, y, rotation);
        return new StitchPlacement(Wrap(bx - rx), Wrap(by - ry), rotation & 3);
    }

    /// <summary>A small square's big square.</summary>
    public (int X, int Y) Big(int x, int y)
    {
        var (rx, ry) = Turn(x, y, Rotation);
        return (Wrap(rx + Tx), Wrap(ry + Ty));
    }

    /// <summary>A small facing (0, 2, 4, 6) on the big map.</summary>
    public int BigFacing(int facing) => (facing / 2 + Rotation) % 4 * 2;

    /// <summary>(dx, dy) turned <paramref name="rotation"/> quarter turns clockwise (y down: north (0, −1) → east (1, 0)).</summary>
    public static (int X, int Y) Turn(int dx, int dy, int rotation)
    {
        for (int i = 0; i < (rotation & 3); i++)
            (dx, dy) = (-dy, dx);
        return (dx, dy);
    }

    public static int Wrap(int v) => ((v % AutomapStitchedRecord.Size) + AutomapStitchedRecord.Size) % AutomapStitchedRecord.Size;

    /// <summary>The code of a 16 × 16 map's face.</summary>
    public static FaceCode CodeOf(AreaMap map, int x, int y, int facing) =>
        map.Wall(x, y, facing) == 0 ? FaceCode.None : map.Passage(x, y, facing) switch
        {
            DoorBarrier.Impassable => FaceCode.Wall,
            DoorBarrier.Passable => FaceCode.Passable,
            _ => FaceCode.Door,
        };
}

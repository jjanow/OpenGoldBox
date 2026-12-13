namespace GoldBox.Core.Explore;

/// <summary>One still load of the combat icon loader: container name, block, loader flags, see-through colour, pose.</summary>
public readonly record struct PodIconLoad(string Name, int Block, int Flags, int SeeThrough, int Pose, bool Recolour);

/// <summary>
/// PoD's combat icons in VGA, unit <c>tpov_013e</c> (docs/re/pod-art.md section 10). Each icon slot holds two poses,
/// far pointers at DS:9DC4 + 8 · slot (pose 0) and + 4 (pose 1); a picture is one 24 × 24 item.
/// </summary>
public static class PodCombatIcons
{
    /// <summary>The 16-byte colour maps the third case recolours with (DS:3DC8 → DS:3DD8, PoD <c>root:3051</c>).</summary>
    public const int RecolourFrom = 0x3DC8, RecolourTo = 0x3DD8;

    /// <summary>
    /// PoD <c>tpov_013e:0182(name, block, slot)</c>: which stills it loads into the slot (the still loader root
    /// <c>1f82</c>, flags 1), in order:
    /// <list type="number">
    /// <item>The name's first five characters "CHEAD" or "CBODY": a last character 'T' (upper-cased) adds 0x40 to the
    /// block (a byte); the last character is dropped; pose 0 = that block, see-through 8; pose 1 = the same block when
    /// the name left is "CHEAD", else block + 0x80.</item>
    /// <item>The name "COMSPR", "ICON" or "CPIC" (whole): "CPIC" becomes "CPIC1"; pose 0 = the block, pose 1 = block +
    /// 0x80, see-through 8; after "CPIC1" the loader's colours 144..255 are kept for the fight (PoD <c>root:3acd(DS:CF1E,
    /// 0x90, 0x70)</c>, see <see cref="KeepsColours"/>).</item>
    /// <item>Any other name: name + "1", pose 0 = the block, pose 1 = block + 0x80, see-through 0, each recoloured by root
    /// <c>3051(picture, 0, 0, DS:3DD8, DS:3DC8)</c> (16-entry maps).</item>
    /// </list>
    /// The comparisons are case-sensitive Pascal string compares; the key buffer is flushed at the end.
    /// </summary>
    public static List<PodIconLoad> Loads(string name, int block)
    {
        string head = name.Length > 5 ? name[..5] : name;
        if (head is "CHEAD" or "CBODY")
        {
            if (name[^1] is 'T' or 't') // UpCase(last) = 'T'
                block = (block + 0x40) & 0xFF;
            string n = name[..^1];
            return
            [
                new(n, block, 1, 8, 0, false),
                new(n, n == "CHEAD" ? block : (block + 0x80) & 0xFF, 1, 8, 1, false),
            ];
        }
        if (name is "COMSPR" or "ICON" or "CPIC")
        {
            string n = name == "CPIC" ? "CPIC1" : name;
            return [new(n, block, 1, 8, 0, false), new(n, (block + 0x80) & 0xFF, 1, 8, 1, false)];
        }
        return [new(name + "1", block, 1, 0, 0, true), new(name + "1", (block + 0x80) & 0xFF, 1, 0, 1, true)];
    }

    /// <summary>Whether the loader keeps the colours 144..255 for the fight (DS:CF1E): the name "CPIC".</summary>
    public static bool KeepsColours(string name) => name == "CPIC";

    /// <summary>The first colour and count <see cref="KeepsColours"/> copies (PoD <c>root:3acd</c>: first 0x90, count 0x70).</summary>
    public const int KeptFirst = 0x90, KeptCount = 0x70;

    /// <summary>
    /// PoD <c>tpov_013e:04b3(row, column, facing, pose, icon)</c>: nothing when the pose's pointer is null; a facing
    /// below 4 draws the picture as it is, any other (4..255) a mirrored copy (PoD <c>root:35d4</c> alloc, PoD <c>root:263c</c>
    /// in VGA: each row's bytes reversed, header bytes 10..17 copied, the see-through byte +0x16 copied by the caller,
    /// freed after); the draw is PoD <c>root:24f0</c> masked (flags 1) at cell (3 · column, 3 · row) of the screen DS:8836,
    /// i.e. pixel (8 + 24 · column, 8 + 24 · row) (PoD <c>root:24f0</c>'s 8-pixel origin, pod-view3d.md section 4).
    /// Returns the pixels drawn (null for none) and the cell.
    /// </summary>
    public static (byte[] Pixels, int CellColumn, int CellRow)? Draw(byte[]? picture, int width, int height, int facing, int row, int column)
    {
        if (picture is null)
            return null;
        var px = (byte)facing < 4 ? picture : Mirror(picture, width, height);
        return (px, (byte)(column * 3), (byte)(row * 3));
    }

    /// <summary>Root <c>263c</c> in VGA: every row's bytes reversed.</summary>
    public static byte[] Mirror(ReadOnlySpan<byte> px, int width, int height)
    {
        var r = new byte[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                r[y * width + x] = px[y * width + width - 1 - x];
        return r;
    }

    /// <summary>Draws an icon as <see cref="Draw"/> places it, masked with the picture's see-through colour.</summary>
    public static void DrawInto(IndexedFrame f, byte[]? picture, byte seeThrough, int facing, int row, int column, int width = 24, int height = 24)
    {
        if (Draw(picture, width, height, facing, row, column) is not { } d)
            return;
        VgaDraw.Picture(f, 8 + 8 * d.CellColumn, 8 + 8 * d.CellRow, width, height, d.Pixels, seeThrough);
    }
}

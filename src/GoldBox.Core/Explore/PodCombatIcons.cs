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

    /// <summary>The 4-item picture DS:AEE0 that the flights and bursts draw (<see cref="Compose"/>).</summary>
    public const int FlightPicture = 0xAEE0;

    /// <summary>
    /// PoD <c>root:3d50(slot)</c>: the picture DS:AEE0 (<paramref name="destData"/>: 4 items of
    /// <paramref name="itemSize"/> bytes, its +0x12; <paramref name="destMask"/> its mask +0x17, or null) built from icon
    /// slot <paramref name="slot"/>'s two poses (DS:9DC4 + 8 · slot, + 4), through PoD <c>root:3ba2</c>(mirror, item,
    /// pose, slot) four times: item 0 = pose 0, item 1 = pose 0 mirrored, item 2 = pose 1 mirrored, item 3 = pose 1.
    /// Returns DS:AEE0's see-through byte +0x16 after the four (the last item's source's, pose 1's). The callers are the
    /// spells of <c>tpov_00bb</c> (<c>:121c</c> with slots 0x11 / 0x1E, <c>:3716</c> / <c>:3783</c> with 0x12,
    /// <c>:5eb8</c> with 0x1E); <c>tpov_00ec:3b46</c> then draws the items (<see cref="PodBurst"/>).
    /// </summary>
    public static byte Compose(byte[] destData, byte[]? destMask, int itemSize, PodMemberIcon.Picture?[] poses)
    {
        byte see = 0;
        see = ComposeItem(destData, destMask, itemSize, false, 0, poses[0], see);
        see = ComposeItem(destData, destMask, itemSize, true, 1, poses[0], see);
        see = ComposeItem(destData, destMask, itemSize, true, 2, poses[1], see);
        return ComposeItem(destData, destMask, itemSize, false, 3, poses[1], see);
    }

    /// <summary>
    /// PoD <c>root:3ba2(mirror, item, pose, slot)</c> in VGA (DS:8834 = 2), one item of DS:AEE0 (size s = its +0x12):
    /// <list type="bullet">
    /// <item>Not mirrored: s bytes from the pose's pixels (+0x1B) to item · s of DS:AEE0's (PoD <c>root:9cac</c>, a
    /// Move); the see-through byte +0x16 copied; when the pose has a mask (+0x17 not nil) s bytes of it to DS:AEE0's mask
    /// at item · s.</item>
    /// <item>Mirrored: a 24 × 24 one-item scratch picture (PoD <c>root:35d4</c>(var p, 1, 1, 3, 0x18), zeroed, no mask in
    /// VGA), the pose mirrored into it (PoD <c>root:263c</c>: each of the pose's rows reversed, over its own rows and
    /// width), s bytes of the scratch to item · s; the see-through byte from the pose; the scratch's mask (always nil
    /// in VGA) tested, so no mask is copied; the scratch freed (<c>root:36b3</c>).</item>
    /// </list>
    /// The program tests neither a nil pose nor a pose of another size; shipped data never gives one (s214): root:3d50 is
    /// called only for slots 0x11, 0x12 and 0x1E (<c>tpov_00bb:137d</c>/<c>:1b57</c>, <c>:3775</c>/<c>:3789</c>,
    /// <c>:1373</c>/<c>:5f73</c>), which the fight start <c>tpov_0065:1c64</c>..<c>:1c92</c> fills with COMSPR blocks
    /// i / i + 0x80 (slot 0x0D + i, i = 0..0x15); DS:AEE0 is made at <c>tpov_0065:1d43</c> as 4 items of 24 rows × 3
    /// groups (s = 576), and all 44 shipped COMSPR blocks are 24 × 3 × 1 item. Here a nil pose leaves the item and the
    /// see-through byte as they were and a short pose is padded with zeros (defined for module data). Returns the
    /// see-through byte.
    /// </summary>
    public static byte ComposeItem(byte[] destData, byte[]? destMask, int itemSize, bool mirror, int item,
        PodMemberIcon.Picture? pose, byte seeThrough)
    {
        if (pose is null)
            return seeThrough;
        int at = item * itemSize;
        if (!mirror)
        {
            CopyItem(pose.Data, destData, at, itemSize);
            if (pose.Mask is { } m && destMask is not null)
                CopyItem(m, destMask, at, itemSize);
            return pose.SeeThrough;
        }
        var scratch = new byte[24 * 24];
        int w = pose.Groups * 8;
        var flipped = Mirror(pose.Data, w, pose.Rows);
        Array.Copy(flipped, scratch, Math.Min(flipped.Length, scratch.Length));
        Array.Copy(scratch, 0, destData, at, Math.Min(itemSize, scratch.Length));
        return pose.SeeThrough;
    }

    // s bytes from the pose: a pose shorter than s would be read on past its end in the program (what follows it in
    // memory), but no shipped pose is shorter (see ComposeItem); here zeros, as the oracle lays them
    private static void CopyItem(byte[] src, byte[] dest, int at, int size)
    {
        for (int i = 0; i < size && at + i < dest.Length; i++)
            dest[at + i] = i < src.Length ? src[i] : (byte)0;
    }

    /// <summary>
    /// PoD <c>tpov_013e:0101(slot)</c>: the slot's pose 0 (DS:9DC4 + 8 · slot) freed when not nil, then pose 1 (+ 4), each
    /// through PoD <c>root:36b3</c> (the picture's mask and the picture freed, the pointer set to nil). The table holds two
    /// entries per slot (pose 0 at 2 · slot).
    /// </summary>
    public static List<int> Free<T>(T?[] table, int slot) where T : class
    {
        var freed = new List<int>();
        for (int pose = 0; pose < 2; pose++)
        {
            int i = 2 * (slot & 0xFF) + pose;
            if (i < table.Length && table[i] is not null)
            {
                table[i] = null;
                freed.Add(pose);
            }
        }
        return freed;
    }

    /// <summary>Draws an icon as <see cref="Draw"/> places it, masked with the picture's see-through colour.</summary>
    public static void DrawInto(IndexedFrame f, byte[]? picture, byte seeThrough, int facing, int row, int column, int width = 24, int height = 24)
    {
        if (Draw(picture, width, height, facing, row, column) is not { } d)
            return;
        VgaDraw.Picture(f, 8 + 8 * d.CellColumn, 8 + 8 * d.CellRow, width, height, d.Pixels, seeThrough);
    }
}

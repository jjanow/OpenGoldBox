namespace GoldBox.Core.Explore;

/// <summary>
/// PoD <c>tpov_012a:1150(id)</c>, Load3DMap (read s185, confirmed under emulation by <c>pod_map_bits_oracle.py</c>
/// "load3d"): GEO1.DAX block <c>id</c> read (root <c>6545</c>, names "GEO1" / ".dax"); a block whose size is not 0x402 (0
/// included) shows an error and stops the program (platform: the import refuses such a map); four 0x100-byte planes
/// from the block's offset 2 into DS:A9EA; the block freed; then the global area's byte +0xC5 (DS:87F8) := id, the
/// 3D map loaded (beside byte 0x12, LOADFILES' map number; PoD's save loader runs it again with byte 0x12).
/// </summary>
public static class PodMap3D
{
    public const int BlockSize = 0x402, PlaneBytes = 0x400;
    /// <summary>The global area byte that keeps the loaded 3D map's id.</summary>
    public const int LoadedMapByte = 0xC5;

    /// <summary>The planes copied and the id kept; false (nothing changed) for a block of another size.</summary>
    public static bool Load(ReadOnlySpan<byte> block, Span<byte> planes, Span<byte> globals, int id)
    {
        if (block.Length != BlockSize)
            return false;
        block.Slice(2, PlaneBytes).CopyTo(planes);
        MarkLoaded(globals, id);
        return true;
    }

    /// <summary>The last step alone (the module's maps are decoded on import): byte +0xC5 := id.</summary>
    public static void MarkLoaded(Span<byte> globals, int id)
    {
        if (globals.Length > LoadedMapByte)
            globals[LoadedMapByte] = (byte)id;
    }
}

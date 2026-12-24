namespace GoldBox.Core.Explore;

/// <summary>
/// The three wall slots as the program holds them (docs/re/view3d.md "Wall sets"): 3 × 780 bytes, five walls of 156
/// symbol numbers per slot, so wall type t (1..15) starts at (t − 1) × 156. Filled from WALLDEF records by
/// <see cref="Load"/>, which applies the program's rebasing.
/// </summary>
public sealed class WallBuffer
{
    public const int Slots = 3;
    public const int WallsPerSlot = 5;
    public const int SlotSize = WallsPerSlot * ViewLayout.WallRecordSize; // 780

    private readonly byte[] _data = new byte[Slots * SlotSize];

    /// <summary>The WALLDEF id loaded in slots 1..3 (index 0..2), or null when the slot is empty.</summary>
    public int?[] SetIds { get; } = new int?[Slots];

    public ReadOnlySpan<byte> Data => _data;

    /// <summary>
    /// Slots (index 0..2) whose tile block is one of Gateway's of <see cref="SymbolSet.WideTiles"/> tiles: their bytes are not
    /// rebased and number the common block and all of the slot's own tiles (<see cref="Symbol"/>; <c>tpov_0123:133f</c>, DS:84FA + 4 x slot).
    /// </summary>
    public bool[] Wide { get; } = new bool[Slots];

    /// <summary>The symbol byte <paramref name="v"/> of wall type <paramref name="wallType"/> stands for: itself, or in a wide slot k
    /// 0x128 + (k - 1) x 0x100 + v (<c>tpov_0123:06a3</c>); 0 is none in both.</summary>
    public int Symbol(int wallType, byte v)
    {
        int slot = (wallType - 1) / WallsPerSlot;
        return v != 0 && Wide[slot] ? SymbolSet.WideBase + slot * 0x100 + v : v;
    }

    /// <summary>Symbol numbers of wall type <paramref name="wallType"/> (1..15): 156 bytes.</summary>
    public ReadOnlySpan<byte> Wall(int wallType) =>
        wallType is >= 1 and <= Slots * WallsPerSlot
            ? _data.AsSpan((wallType - 1) * ViewLayout.WallRecordSize, ViewLayout.WallRecordSize)
            : throw new ArgumentOutOfRangeException(nameof(wallType), wallType, "wall types are 1..15");

    /// <summary>
    /// LoadWallSet (GAME.OVR, routine named by its error text "Unable to load wallset"): copies a WALLDEF record of k
    /// blocks (k × 780 bytes) into slots slot..slot+k−1, then adds base(slot) − base(1) to every byte ≥ the threshold
    /// (DS:272C, so the threshold value itself is shifted too). Every block of a multi-block record uses the delta of
    /// the first slot. Returns the slots filled, so the caller loads the matching 8X8D tile blocks.
    /// </summary>
    public int Load(int slot, int setId, ReadOnlySpan<byte> record, SymbolSet symbols, bool wide = false)
    {
        if (slot is < 1 or > Slots)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "wall slots are 1..3");
        if (record.Length == 0 || record.Length % SlotSize != 0)
            throw new FormatException($"WALLDEF record of {record.Length} bytes is not a multiple of {SlotSize}");
        int blocks = record.Length / SlotSize;
        if (slot + blocks - 1 > Slots)
            throw new FormatException($"WALLDEF record of {blocks} blocks does not fit from slot {slot}");
        int delta = symbols.SlotDelta(slot);
        for (int f = 0; f < blocks; f++)
        {
            var dst = _data.AsSpan((slot - 1 + f) * SlotSize, SlotSize);
            record.Slice(f * SlotSize, SlotSize).CopyTo(dst);
            Wide[slot - 1 + f] = wide;
            for (int i = 0; i < SlotSize && !wide; i++)
                if (dst[i] >= symbols.RebaseThreshold)
                    dst[i] = (byte)(dst[i] + delta);
            SetIds[slot - 1 + f] = setId;
        }
        return blocks;
    }

    /// <summary>
    /// Another layout of the same size for block <paramref name="block"/> (from 0) of the record that filled
    /// <paramref name="slot"/>, loaded from <paramref name="firstSlot"/>: the art was switched. Rebased as <see cref="Load"/> does.
    /// </summary>
    public void Replace(int slot, int firstSlot, int block, ReadOnlySpan<byte> record, SymbolSet symbols)
    {
        int delta = symbols.SlotDelta(firstSlot);
        var dst = _data.AsSpan((slot - 1) * SlotSize, SlotSize);
        record.Slice(block * SlotSize, SlotSize).CopyTo(dst);
        for (int i = 0; i < SlotSize && !Wide[slot - 1]; i++)
            if (dst[i] >= symbols.RebaseThreshold)
                dst[i] = (byte)(dst[i] + delta);
    }

    /// <summary>LOADPIECES with 255: the slot is emptied. The program (0x19BA) writes only the cache words and keeps the bytes;
    /// here they are zeroed. Nothing draws an emptied slot, so nothing shows it (view3d.md).</summary>
    public void Clear(int slot)
    {
        if (slot is < 1 or > Slots)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "wall slots are 1..3");
        _data.AsSpan((slot - 1) * SlotSize, SlotSize).Clear();
        SetIds[slot - 1] = null;
    }
}

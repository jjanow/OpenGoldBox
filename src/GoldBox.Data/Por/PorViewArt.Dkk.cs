using GoldBox.Core.Explore;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// Death Knights' view art (docs/re/dkk-view3d.md section 2): one 256-tile block per wall set, which serves every symbol of the walls,
/// in tile block 0; the area-map tiles (8X8D1 202) in block 4; no common tiles; files by the set's number.
/// </summary>
public sealed partial class PorViewArt
{
    private readonly (ushort Set, ushort Slot)[] _dkkSlots =
        [(0, 1), (0xFFFF, 0xFFFF), (0xFFFF, 0xFFFF), (0xFFFF, 0xFFFF)];

    /// <summary>
    /// Death Knights' four wall-slot entries DS:C078 + 4k (set, slot; 0xFFFF both = empty), for its save. The start-up
    /// <c>tpov_0065</c> leaves DS:C078 = 0, DS:C07A = 1 and the others 0xFFFF.
    /// </summary>
    public IReadOnlyList<(ushort Set, ushort Slot)> DkkWallSlots => _dkkSlots;

    /// <summary>The loader's and the new game's four entries, before any wall set is loaded (<c>tpov_005a:1ef0</c>).</summary>
    public void RestoreDkkSlots(IReadOnlyList<(short Id, short Slot)> slots)
    {
        for (int i = 0; i < _dkkSlots.Length && i < slots.Count; i++)
            _dkkSlots[i] = ((ushort)slots[i].Id, (ushort)slots[i].Slot);
    }

    /// <summary>The set whose BACK picture is loaded (DS:C088, <c>tpov_00f7:0e4e</c>): the last wall set loaded, null before the first.</summary>
    public int? DkkBackSet { get; private set; }

    private static PorViewArt LoadDkk(IGameContent dir, PorViewTables tables)
    {
        // A wall byte is never moved (0ec5 computes the shift and does not use it), hence the threshold above every byte.
        var symbols = new SymbolSet(DkkPictures.SymbolBases, 256, DkkPictures.SymbolLimits);
        symbols.SetBlock(4, Tiles(dir, "8X8D1", AreaMapBlock));
        var font = new TextFont(dir.ArtData("8X8D1", FontBlock) ?? throw new FormatException($"8X8D1.DAX has no font block 201 in {dir.Origin}"));
        var art = new PorViewArt(dir, tables, symbols, font);
        art._blockSource[4] = ("8X8D1", AreaMapBlock);
        return art;
    }

    /// <summary>
    /// The slot loader <c>tpov_00f7:0ec5</c> for the program's slot 0..3, or LOADPIECES' emptying of it (null): the record's
    /// 780-byte pieces fill the wall buffer from the slot on, the entry of that slot alone is written, then the tiles and
    /// the BACK picture of the set are loaded. <see cref="WallBuffer"/>'s slots 1..3 are the program's 0..2: a wall number
    /// (1..15) never reaches the program's slot 3.
    /// </summary>
    private void LoadWallSetDkk(int disk, int slot, int? set)
    {
        if (slot is < 0 or >= DkkPictures.WallSlots)
            return; // :0ec5 ignores a slot over 3
        if (set is not { } id)
        {
            _dkkSlots[slot] = (0xFFFF, 0xFFFF); // the pieces stay in the buffer
            return;
        }
        if (DkkPictures.WallFile(id) is not { } file || _dir.WallLayout(file, id, LayoutChoice) is not { } record)
        {
            Diagnostics.Add($"no WALLDEF block {id} for slot {slot}: slot left as it was");
            return;
        }
        int fit = Math.Min(record.Length / WallBuffer.SlotSize, WallBuffer.Slots - slot);
        if (fit > 0)
            Walls.Load(slot + 1, id, record.AsSpan(0, fit * WallBuffer.SlotSize), Symbols);
        for (int f = 0; f < fit; f++)
            _wallSource[slot + 1 + f] = (file, id, slot + 1, f);
        _dkkSlots[slot] = ((ushort)id, (ushort)slot);
        // Tile block 0 serves every wall symbol (DS:4404); 8X8D of the slots 1..3 follows the disk byte, no shipped script does it.
        if (slot != 0 && _blockSource[0] is null)
            Diagnostics.Add($"wall set {id} in slot {slot} with none in slot 0: its symbols have no tiles (the slots are 0..3 here)");
        var tiles = ($"8X8D{(slot == 0 ? file : DkkPictures.FileOfDisk(disk))}", id);
        if (_dir.Picture(tiles.Item1, id) is null)
            Diagnostics.Add($"{tiles.Item1}.DAX has no block {id} for slot {slot}");
        else
        {
            _blockSource[slot] = tiles;
            Symbols.SetBlock(slot, Tiles(_dir, tiles.Item1, id, Choice, _paletteBase));
        }
        DkkBackSet = id;
    }
}

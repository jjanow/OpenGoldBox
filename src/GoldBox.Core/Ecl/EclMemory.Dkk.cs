using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Death Knights of Krynn's VM memory (docs/re/dkk-ecl.md section 1): Champions' four areas ($4B00-$4EFF globals,
/// $7C00-$7FFF character view, $7A00-$7BFF, the script $8000-$9DFF), every cell one byte. The reader
/// <c>tpov_0041:0d85</c> and the writer <c>tpov_0041:0bc1</c> move 1 byte for a type byte below 2, else a little-endian word
/// at a and a + 1; the type is the operand's (<see cref="ReadTyped"/>, <see cref="WriteTyped"/>). Our cell arrays keep
/// their shape: one byte value per cell, a word is two cells. The program itself reads and writes single bytes only (every
/// access through the area pointers DS:8C2D / 8C31 / 8C35), so host code that reads one cell stays right; host code
/// that means a word says so with <see cref="ReadWordAt"/> / <see cref="WriteWordAt"/>.
/// </summary>
public sealed partial class EclMemory
{
    private readonly bool _dkk;

    /// <summary>Death Knights: one byte per cell (<see cref="EclHandlerSet.Dkk"/>).</summary>
    public bool ByteCells => _dkk;

    /// <summary>
    /// Death Knights: host stores of a value above 255 into one byte cell (each also raises <see cref="Diagnostic"/>):
    /// 0 unless host code still treats a cell as a word. A script's own byte stores are cut by the program and not counted.
    /// </summary>
    public int ByteCellOverflows { get; private set; }

    /// <summary>A byte at an address, as the program's byte accesses: the stored cell, no redirection. 0 outside the areas.</summary>
    public byte ReadByteAt(ushort a) => (byte)(Cell(a) ?? 0);

    /// <summary>
    /// A 16-bit value at an address without redirection: one word cell, or two bytes, low first, where cells are bytes
    /// (Death Knights, Pools of Darkness, the script area of every game). 0 outside the areas.
    /// </summary>
    public ushort ReadWordAt(ushort a) =>
        ByteAt(a) ? (ushort)(ReadByteAt(a) | (ReadByteAt((ushort)(a + 1)) << 8)) : Cell(a) ?? 0;

    /// <summary>Stores a byte straight into an area. False outside the areas.</summary>
    public bool WriteByteAt(ushort a, byte value) => StoreRaw(a, value);

    /// <summary>Stores a 16-bit value straight into an area (<see cref="ReadWordAt"/>). False outside the areas.</summary>
    public bool WriteWordAt(ushort a, ushort value) =>
        ByteAt(a) ? StoreRaw(a, (byte)value) & StoreRaw((ushort)(a + 1), (byte)(value >> 8)) : StoreRaw(a, value);

    private bool ByteAt(ushort a) => _dkk || _pod || (a >= _scriptRegion.Start && a <= _scriptRegion.End);

    /// <summary>A stored cell's byte. A value above 255 means host code wrote a word into the array: reported, cut.</summary>
    private byte DkkByte(ushort a)
    {
        ushort v = Cell(a) ?? 0;
        if (v > 0xFF)
            Overflow(a, v);
        return (byte)v;
    }

    private void Overflow(ushort a, ushort value)
    {
        ByteCellOverflows++;
        Diag($"byte cell ${a:X4}: host code holds {value} in it (a word is two cells): cut to {value & 0xFF}");
    }

    /// <summary>A host store into one cell (<see cref="StoreRaw"/>): above 255 it is cut to the byte and reported.</summary>
    private bool DkkStoreRaw(ushort a, ushort value)
    {
        if (value > 0xFF && Cell(a) is not null)
            Overflow(a, value);
        return StoreCell(a, (byte)value);
    }

    /// <summary>The reader <c>tpov_0041:0d85</c>, pushed (address, type). Any address without a case reads 0.</summary>
    private ushort DkkRead(ushort a, byte type)
    {
        bool word = type >= 2;
        switch (a)
        {
            case 0x4BEA: return Position.Facing; // DS:C075, whatever the type
            case 0x4CF8: return 1;               // moon-phase byte 0: always "average"
        }
        if (InView(a) && DkkViewRead(a) is { } seen)
            return seen; // the whole word, whatever the type
        if (Cell(a) is not null)
        {
            if (!word)
                return HpByteRead(a, (byte)DkkByte(a));
            var next = (ushort)(a + 1);
            if (Region(next) != Region(a))
            {
                Diag($"(b) word read at ${a:X4} touches one byte past its area (a heap neighbour): 0 used");
                return DkkByte(a);
            }
            return TrackCellRead(a, (ushort)(DkkByte(a) | (DkkByte(next) << 8)));
        }
        return a switch
        {
            0x033D => Position.Facing,
            0xC04B => (ushort)(sbyte)Position.X,
            0xC04C => (ushort)(sbyte)Position.Y,
            0xC04D => ReadByteAt(Profile.Cells.ViewFlag) == 0 ? Position.Facing : (ushort)(Position.Facing >> 1),
            0xC04E => Position.WallAhead, // DS:C076
            0xC04F => Position.EventByte, // DS:C077
            _ => 0,
        };
    }

    /// <summary>The writer <c>tpov_0041:0bc1</c>, pushed (address, value, type).</summary>
    private void DkkWrite(ushort a, ushort value, byte type)
    {
        bool word = type >= 2;
        if (Cell(a) is not null)
        {
            if (a is 0x4BFD or 0x4BFE)
            {
                ViewRedrawFlags |= ViewRedraw.Sky; // DS:DB77 := 1
                SkyCeilingWritten?.Invoke(a, (byte)value);
            }
            else if (a == Profile.Cells.ViewFlag && ReadByteAt(a) != value)
            {
                // The byte is compared with the whole value; DS:8C4F := DS:8C4E, then 3 for 0, else 4.
                PreviousGameMode = GameMode;
                GameMode = (byte)(value == 0 ? 3 : 4);
            }
            StoreCell(a, word ? (byte)value : HpByte(value));
            if (word)
                _wideHpBytes.Remove(a);
            else
                TrackByteStore(a, value);
            if (word)
            {
                var next = (ushort)(a + 1);
                if (Region(next) == Region(a))
                {
                    StoreCell(next, (byte)(value >> 8));
                    TrackCellStore(a, value); // a word kept from a wide HP read
                }
                else
                    Diag($"(b) word write at ${a:X4}: the high byte lands one past its area; dropped");
            }
            if (InView(a))
                DkkViewWrite(a, value);
            return;
        }
        ushort old;
        switch (a)
        {
            case 0xC04B:
                old = Position.X;
                Position.X = (byte)value;
                break;
            case 0xC04C:
                old = Position.Y;
                Position.Y = (byte)value;
                break;
            case 0xC04D:
                old = (ushort)(Position.Facing / 2);
                value = (ushort)(value % 4);
                Position.Facing = (byte)(value * 2);
                break;
            case 0xC059 or 0xC05F: // DS:C5F6 / C5F7, a byte each
                SpecialWriteValues.TryGetValue(a, out old);
                value = (byte)value;
                SpecialWriteValues[a] = value;
                ViewRedrawFlags |= ViewRedraw.Backdrop; // DS:DB74
                Written?.Invoke(new EclMemoryWrite(a, "special", old, value));
                return;
            default:
                Diag($"write ${a:X4} = {value} to an unlisted special address ignored");
                return;
        }
        ViewRedrawFlags |= ViewRedraw.Position; // DS:DB75
        Written?.Invoke(new EclMemoryWrite(a, "special", old, a == 0xC04D ? value : (byte)value));
    }
}

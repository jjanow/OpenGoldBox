namespace GoldBox.Core.Ecl;

// Scripts that copy hit points into a byte (docs/re/wide-hp.md section 6, "ECL byte-cell copies"): the programs keep
// HP in one record byte, so their scripts never see more than 255; a whole HP above 255 read by a script would wrap
// where the value is cut to a byte (a PoD byte global, the script bytes, a DAMAGE operand). The standing rule is that
// the byte saturates at 255, so a value that came from such a read is cut to 255 instead of wrapping. Values 0-255 and
// values from anything else keep the program's byte cut.
public sealed partial class EclMemory
{
    // Word cells holding a value above 255 computed from an HP read above 255 (CoK $7F79 after ADD #1,[$7D19],[$7F79]).
    private readonly HashSet<ushort> _wideHpCells = [];

    /// <summary>
    /// Set by a read of an HP field above 255 (or of a word cell holding a value computed from one) since the last
    /// <see cref="BeginInstruction"/>; the instruction's byte cuts then saturate (<see cref="HpByte"/>).
    /// </summary>
    public bool WideHpRead { get; private set; }

    /// <summary>Counts the reads that set <see cref="WideHpRead"/>, so the VM can tell which operand made it.</summary>
    public int WideHpReads { get; private set; }

    /// <summary>Called by the VM before each instruction.</summary>
    public void BeginInstruction() => WideHpRead = false;

    /// <summary>The low byte of <paramref name="value"/>, or 255 when it is above 255 and came from a wide HP read.</summary>
    public byte HpByte(ushort value) => WideHpRead && value > 0xFF ? (byte)0xFF : (byte)value;

    /// <summary>A record-window read of an HP field: the int property, flagged when above 255.</summary>
    private ushort HpRead(int hp)
    {
        if (hp > 0xFF)
            MarkWideHpRead();
        return HpCell(hp);
    }

    private void MarkWideHpRead()
    {
        WideHpRead = true;
        WideHpReads++;
    }

    /// <summary>A word-cell read: a cell stored from a wide HP value passes the flag on.</summary>
    private ushort TrackCellRead(ushort a, ushort value)
    {
        if (value > 0xFF && _wideHpCells.Contains(a))
            MarkWideHpRead();
        return value;
    }

    /// <summary>A word-cell store: remembers whether the value came from a wide HP read.</summary>
    private void TrackCellStore(ushort a, ushort value)
    {
        if (WideHpRead && value > 0xFF)
            _wideHpCells.Add(a);
        else
            _wideHpCells.Remove(a);
    }
}

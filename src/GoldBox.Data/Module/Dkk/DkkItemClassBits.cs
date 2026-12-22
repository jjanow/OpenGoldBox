using GoldBox.Data.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// DKoK v1.10's labels for the <c>ITEMS</c> usability mask (byte 13), as <see cref="Cok.CokItemClassBits"/>: the bit of
/// class 0..7 (cleric ... knight; the paladin, class 3, is playable here) at DS:728A, read by <c>tpov_00e5:050b</c> into
/// the record's byte 0x6B, and the class names at DS:08AD.
/// </summary>
public static class DkkItemClassBits
{
    public const int NamesOffset = 0x08AD, ClassCount = 8;

    /// <summary>The labels, or null when <paramref name="program"/> is not v1.10's.</summary>
    public static ItemClassBitsDocument? Read(DkkProgram program)
    {
        if (program.Offsets is not { } o)
            return null;
        var ds = program.Program.Ds;
        var classes = new List<ItemClassBitDocument>();
        int owned = 0;
        for (int k = 0; k < ClassCount; k++)
        {
            int bit = ds[o.ItemClassBits + k];
            owned |= bit;
            classes.Add(new ItemClassBitDocument
                { Class = k, Bit = bit, Name = PorDsTables.PascalString(ds, NamesOffset + 27 * k, 26) });
        }
        return new ItemClassBitsDocument
        {
            Classes = classes,
            Unowned = [.. Enumerable.Range(0, 8).Select(b => 1 << b).Where(b => (owned & b) == 0)],
            Source = new ItemClassBitsSource { Container = "START.EXE", Bits = o.ItemClassBits, Names = NamesOffset },
        };
    }
}

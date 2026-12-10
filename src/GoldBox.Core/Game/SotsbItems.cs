using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades' item records in memory (docs/re/sotsb-save.md §2, sotsb-town.md §3): 0x43 bytes, PoR's
/// and Curse's 63 with a fourth pointer at +0x3F (a bundle's pieces, chained there). The copy step every Take and Buy
/// runs (<c>tpov_0079:0338</c>, Curse's <c>tpov_0048:034c</c>) copies 0x43 bytes and clears the list link +0x2A.
/// </summary>
public static class SotsbItems
{
    /// <summary>An item record in SotSB's memory and <c>.STF</c> files.</summary>
    public const int RecordSize = 0x43;

    /// <summary>The bundle's type byte +0x2E (its pieces follow, +0x39 of them).</summary>
    public const byte BundleType = 0x49;

    /// <summary>
    /// The copy of <paramref name="item"/> a member gets (<paramref name="c"/>'s items): the list link +0x2A cleared;
    /// on a SotSB record a 63-byte record (a placed treasure from <c>ITEM*.DAX</c>, a shop's stock) is widened to 0x43
    /// with the piece pointer +0x3F nil, the engine's form of the program's node (the pointer's bytes are never read
    /// for an item that is not a bundle).
    /// </summary>
    public static byte[] CopyFor(EclCharacter c, byte[] item)
    {
        var copy = (byte[])item.Clone();
        if (c.Record.Length == EclCharacter.SotsbRecordSize && copy.Length < RecordSize)
            Array.Resize(ref copy, RecordSize);
        Array.Clear(copy, 0x2A, 4); // next = nil
        return copy;
    }
}

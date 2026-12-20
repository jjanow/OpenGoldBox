using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// CoK v1.2's labels for the <c>ITEMS</c> usability mask (byte 13), read from the player's <c>START.EXE</c> data
/// segment (docs/re/cok-records.md section 5). The usability byte 0x11A of a character is the sum of DS:38EA[class]
/// over the classes it holds (<c>tpov_00f7:0555</c>: a class counts when its level 0xF9 + k is above 0, or its old
/// level 0x101 + k is above 0 and below the highest level 0xD6; creation sums the current levels only,
/// <c>tpov_00a4:0eef</c>). Eight classes, the knight last; the multi-class names that follow in the class list have
/// no bit of their own. The ready check (<c>tpov_00a8:2042</c>) ANDs the item type's byte 13 (DS:5893 + 16·type)
/// with 0x11A ("Wrong Class"). Every bit is owned. Nothing of the game is in this code.
/// </summary>
public static class CokItemClassBits
{
    /// <summary>DS:38EA: the usability bit of class 0..7 (cleric … knight).</summary>
    public const int BitsOffset = 0x38EA;
    /// <summary>DS:0F5A: the class names, string[26] per class.</summary>
    public const int NamesOffset = 0x0F5A;
    /// <summary>Eight classes: the level bytes 0xF9–0x100.</summary>
    public const int ClassCount = 8;

    /// <summary>The labels from <paramref name="startExe"/>, or null when the file is not CoK v1.2's program.</summary>
    public static ItemClassBitsDocument? Read(byte[] startExe)
    {
        byte[] img;
        int cs, ip;
        try
        {
            (img, cs, ip) = PorProgram.LoadImage(startExe);
        }
        catch (FormatException)
        {
            return null;
        }
        if (PorProgram.FindDataSegment(img, cs, ip) is not { } ds)
            return null;
        var seg = img.AsSpan(ds);
        if (seg.Length < BitsOffset + ClassCount || seg.Length < NamesOffset + 27 * ClassCount)
            return null;
        // v1.2 check: the names table starts with the cleric and holds the knight at class 7.
        if (PorDsTables.PascalString(seg, NamesOffset, 26) != "Cleric"
            || PorDsTables.PascalString(seg, NamesOffset + 27 * 7, 26) != "Knight")
            return null;
        var classes = new List<ItemClassBitDocument>();
        int owned = 0;
        for (int k = 0; k < ClassCount; k++)
        {
            int bit = seg[BitsOffset + k];
            owned |= bit;
            classes.Add(new ItemClassBitDocument
            {
                Class = k, Bit = bit, Name = PorDsTables.PascalString(seg, NamesOffset + 27 * k, 26),
            });
        }
        return new ItemClassBitsDocument
        {
            Classes = classes,
            Unowned = [.. Enumerable.Range(0, 8).Select(b => 1 << b).Where(b => (owned & b) == 0)],
            Source = new ItemClassBitsSource { Container = "START.EXE", Bits = BitsOffset, Names = NamesOffset },
        };
    }
}

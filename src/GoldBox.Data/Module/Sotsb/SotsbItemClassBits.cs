using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// SotSB v1.30's labels for the <c>ITEMS</c> usability mask (byte 13), read from the player's <c>START.EXE</c> data
/// segment (docs/re/sotsb-party.md §1). The usability byte 0x130 of a character is the sum of DS:4C92[class] over the
/// classes it holds (<c>tpov_0164:0366</c> at <c>:0466</c>: a class counts when its level 0x111 + k is above 0, or its
/// old level 0x118 + k is above 0 and below the highest level 0xEE). Seven classes (no monk). The class names are
/// DS:0B8B + 27·class (string[26]). Nothing of the game is in this code.
/// </summary>
public static class SotsbItemClassBits
{
    /// <summary>DS:4C92: the usability bit of class 0..6 (cleric … thief).</summary>
    public const int BitsOffset = 0x4C92;
    /// <summary>DS:0B8B: the class names, string[26] per class.</summary>
    public const int NamesOffset = 0x0B8B;
    /// <summary>Seven classes: the level bytes 0x111–0x117.</summary>
    public const int ClassCount = 7;

    /// <summary>The labels from <paramref name="startExe"/>, or null when the file is not SotSB v1.30's program.</summary>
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
        // v1.30 check: the names table starts with the cleric and holds the thief at class 6.
        if (PorDsTables.PascalString(seg, NamesOffset, 26) != "Cleric"
            || PorDsTables.PascalString(seg, NamesOffset + 27 * 6, 26) != "Thief")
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

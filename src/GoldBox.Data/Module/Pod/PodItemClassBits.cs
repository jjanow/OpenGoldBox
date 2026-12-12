using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// PoD v1.10's labels for the <c>ITEMS</c> usability mask (byte 13), read from the player's <c>GAME.EXE</c> data segment
/// (docs/re/pod-records.md section 2). A character's usability byte 0x17B is the sum of DS:6DB2[class] over the classes
/// it holds (<c>tpov_0102:040c</c>: a class counts when its level 0x151 + k is above 0, or its old level 0x158 + k is
/// above 0 and below the highest level 0x138; the monster loader <c>tpov_006e:1dda</c> counts the levels only). Seven
/// classes. The class names are DS:0E57 + 27·class (string[26]). Nothing of the game is in this code.
/// </summary>
public static class PodItemClassBits
{
    /// <summary>DS:6DB2: the usability bit of class 0..6 (cleric … thief).</summary>
    public const int BitsOffset = 0x6DB2;
    /// <summary>DS:0E57: the class names, string[26] per class.</summary>
    public const int NamesOffset = 0x0E57;
    /// <summary>Seven classes: the level bytes 0x151–0x157.</summary>
    public const int ClassCount = 7;

    /// <summary>The labels from <paramref name="gameExe"/>, or null when the file is not PoD v1.10's program.</summary>
    public static ItemClassBitsDocument? Read(byte[] gameExe)
    {
        byte[] img;
        int cs, ip;
        try
        {
            (img, cs, ip) = PorProgram.LoadImage(gameExe);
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
        // v1.10 check: the names table starts with the cleric and holds the thief at class 6.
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
            Source = new ItemClassBitsSource { Container = "GAME.EXE", Bits = BitsOffset, Names = NamesOffset },
        };
    }
}

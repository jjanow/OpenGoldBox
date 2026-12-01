using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse v1.3's labels for the <c>ITEMS</c> usability mask (byte 13), read from the player's <c>START.EXE</c> data
/// segment (docs/re/survey-cotab.md §5 "ITEMS byte 13"). The usability byte 0x12B of a character is the sum of
/// DS:3EA2[class] over the classes it holds (<c>tpov_00fe:03c6</c>, <c>tpov_00a7:1089</c>); the five readers of byte 13
/// AND it with 0x12B. The class names are DS:0CB8 + 27·class (string[26]). Nothing of the game is in this code.
/// </summary>
public static class CotabItemClassBits
{
    /// <summary>DS:3EA2: the usability bit of class 0..7 (cleric … monk).</summary>
    public const int BitsOffset = 0x3EA2;
    /// <summary>DS:0CB8: the class names, string[26] per class.</summary>
    public const int NamesOffset = 0x0CB8;
    private const int RaceLimits = 0x3F88;

    /// <summary>The labels from <paramref name="startExe"/>, or null when the file is not Curse v1.3's program.</summary>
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
        // v1.3 check, as CotabProgram's: the human row of the race limits holds Str 3..18 for both genders
        int h = RaceLimits + 7 * 16;
        if (seg.Length < BitsOffset + 8 || !(seg[h] == 3 && seg[h + 1] == 3 && seg[h + 2] == 18 && seg[h + 3] == 18))
            return null;
        var classes = new List<ItemClassBitDocument>();
        int owned = 0;
        for (int k = 0; k < 8; k++)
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

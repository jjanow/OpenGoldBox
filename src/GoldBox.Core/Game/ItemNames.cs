using System.Globalization;
using System.Text;

namespace GoldBox.Core.Game;

/// <summary>
/// The item-name routine (START.EXE 0x0FE2; docs/re/item-format.md "Name composition"), without its "readied"
/// prefix (the caller draws that column). The words come from the program's word table (<c>PorProgram.ItemWord</c>).
/// The stored name in the record is a cache and is never shown.
/// </summary>
public static class ItemNames
{
    private const int Type = 0x2E, Plus = 0x32, SaveBonus = 0x33, Hidden = 0x35, Cursed = 0x36, Count = 0x39;

    /// <summary>
    /// The name the game shows for <paramref name="item"/>. <paramref name="detect"/>: a party member has effect 5
    /// (detect magic), which adds "* " before a magical item (plus or save bonus &gt; 0, or cursed). A missing word
    /// shows as "#id". The result ends in a space as the program's does, and is cut to 40 characters.
    /// <paramref name="cotab"/>: Curse's routine (<c>tpov_00ed:0466</c>, docs/re/cotab-items.md "Item names"), whose one
    /// new branch keeps the two ammunition types' plural off for word 0x87 as well as 0xB1.
    /// <paramref name="pod"/>: PoD's routine <c>tpov_00ec:0484</c> (<see cref="PodItemNames.Compose"/>; a missing word is empty).
    /// <paramref name="cok"/>: CoK's routine <c>tpov_00e6:0488</c>: PoR's with type 0x37 for 0x56, and its ammunition types
    /// 0x1E, 0x05 and 0x0C, whose word that takes the plural is the first shown unless +0x31 is 0x5D.
    /// </summary>
    public static string Compose(byte[] item, Func<int, string?> word, bool detect = false, bool cotab = false, bool sotsb = false, bool pod = false, bool cok = false)
    {
        if (pod)
            return PodItemNames.Compose(item, w => word(w) ?? "", detect);
        if (sotsb)
            return ComposeSotsb(item, word, detect);
        var s = new StringBuilder();
        if (detect && ((sbyte)item[Plus] > 0 || (sbyte)item[SaveBonus] > 0 || item[Cursed] != 0))
            s.Append("* ");
        int count = item[Count];
        if (count > 0)
            s.Append(count.ToString(CultureInfo.InvariantCulture)).Append(' ');
        int vis = 0;
        for (int k = 1; k <= 3; k++)
            if (item[Type + k] != 0 && (item[Hidden] >> (3 - k) & 1) == 0)
                vis |= 1 << (k - 1);
        bool done = false;
        byte type = item[Type];
        int whole = cok ? 0x37 : 0x56;
        for (int k = 3; k >= 1; k--)
        {
            if ((vis >> (k - 1) & 1) == 0)
                continue;
            int w = item[Type + k];
            s.Append(word(w) ?? "#" + w.ToString(CultureInfo.InvariantCulture));
            bool plural = count >= 2 && !done && (
                1 << (k - 1) == vis
                || (k == 1 && vis > 4 && type != whole)
                || (k == 2 && (vis & 1) == 0)
                || (k == 3 && type == whole)
                || (cok ? type is 0x1E or 0x05 or 0x0C && item[0x31] != 0x5D
                    : type is 0x49 or 0x1C && item[0x31] != 0xB1 && !(cotab && item[0x31] == 0x87)));
            if (plural)
            {
                s.Append("s ");
                done = true;
            }
            else
                s.Append(' ');
        }
        return s.Length > 40 ? s.ToString(0, 40) : s.ToString();
    }

    /// <summary>SotSB's item type 0x49: no count before the name; its second word is the count (<see cref="ComposeSotsb"/>).</summary>
    public const byte SotsbCountedType = 0x49;

    /// <summary>
    /// SotSB's name routine <c>tpov_0151:0438</c> (read s156; DOSBox-X s156: "30 ARROWS +1" on the treasure's Take list):
    /// "* " under detect magic for a magical item, the count and a space unless the type is 0x49, then the visible words
    /// from the third down (type 0x49's second word is the count itself), each followed by "s " for the plural or " ".
    /// The plural (count ≥ 2, once): the only visible word; the first word when more than the first two are visible or
    /// the type is 0x49; the second word when the first is hidden; the third word of types 0x1E (arrows), 0x05 and 0x0C
    /// (bolts) unless byte 0x31 is 0x5D. PoR's 0x56 and 0x49 / 0x1C cases are gone. The routine's second argument (read
    /// s173): when set the name starts with " Yes  " (byte 0x34, readied, not 0) or " No   " (CS:0423 / CS:042A), the
    /// Ready column; here the item pages draw that column themselves, so it is left out.
    /// </summary>
    public static string ComposeSotsb(byte[] item, Func<int, string?> word, bool detect = false)
    {
        var s = new StringBuilder();
        if (detect && ((sbyte)item[Plus] > 0 || (sbyte)item[SaveBonus] > 0 || item[Cursed] != 0))
            s.Append("* ");
        int count = item[Count];
        byte type = item[Type];
        if (count != 0 && type != SotsbCountedType)
            s.Append(count.ToString(CultureInfo.InvariantCulture)).Append(' ');
        int vis = 0;
        for (int k = 1; k <= 3; k++)
            if (item[Type + k] != 0 && (item[Hidden] >> (3 - k) & 1) == 0)
                vis |= 1 << (k - 1);
        bool done = false;
        for (int k = 3; k >= 1; k--)
        {
            if ((vis >> (k - 1) & 1) == 0)
                continue;
            if (type == SotsbCountedType && k == 2)
                s.Append(count.ToString(CultureInfo.InvariantCulture));
            else
            {
                int w = item[Type + k];
                s.Append(word(w) ?? "#" + w.ToString(CultureInfo.InvariantCulture));
            }
            bool plural = count >= 2 && !done && (
                1 << (k - 1) == vis
                || (k == 1 && (vis > 4 || type == SotsbCountedType))
                || (k == 2 && (vis & 1) == 0)
                || (k == 3 && type is 0x1E or 0x05 or 0x0C && item[0x31] != 0x5D));
            if (plural)
            {
                s.Append("s ");
                done = true;
            }
            else
                s.Append(' ');
        }
        return s.Length > 40 ? s.ToString(0, 40) : s.ToString();
    }
}

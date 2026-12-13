using System.Globalization;
using System.Text;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's item name routine PoD <c>tpov_00ec:0484</c>(record, item, y, x, column, draw)
/// (docs/re/pod-town.md section 13): SotSB's <c>tpov_0151:0438</c> (<see cref="ItemNames.ComposeSotsb"/>) with PoR's
/// count rule back and PoD's own plural tests. The name is built in the item's +0 (a Pascal string, each step cut to 40
/// characters). Confirmed under emulation: <c>tools/scripts/pod_names_oracle.py</c> (PodItemNamesProgramTests).
/// </summary>
public static class PodItemNames
{
    /// <summary>DS:333F: the item words, string[20] each (21 bytes), word × 21.</summary>
    public const int WordTable = 0x333F;
    private const int Type = 0x2E, Plus = 0x32, SaveBonus = 0x33, Readied = 0x34, Hidden = 0x35, Cursed = 0x36, Count = 0x39;

    /// <summary>The word table's Pascal string <paramref name="w"/> read from the data segment, as the program copies it
    /// (its length byte as stored).</summary>
    public static string Word(Func<int, byte> ds, int w)
    {
        int a = WordTable + w * 21;
        int n = ds(a);
        var b = new byte[n];
        for (int i = 0; i < n; i++)
            b[i] = ds((a + 1 + i) & 0xFFFF);
        return Encoding.Latin1.GetString(b);
    }

    /// <summary>
    /// PoD <c>tpov_00ec:0484</c>: the name of <paramref name="item"/>.
    /// <list type="bullet">
    /// <item><paramref name="column"/>: " Yes  " (readied +0x34 ≠ 0) or " No   " first (CS:046F / CS:0476).</item>
    /// <item>"* " when a party member (DS:9CF2, linked by +0x1E3; the scan stops at the first) has effect 5 (detect
    /// magic, <c>tpov_00ec:27c1</c>) and the item has plus +0x32 or save bonus +0x33 above 0 (signed) or is cursed.</item>
    /// <item>The count +0x39 and " " when above 0 (<c>tpov_00ec:142f</c>), for every type (SotSB left out type 0x49's).</item>
    /// <item>The visible words (+0x2F..+0x31 not 0, hidden bit 3 − k of +0x35 clear) from the third down, each followed
    /// by "s " (the plural, once, count ≥ 2) or " ". The plural: the only visible word; the first word when more than
    /// the first two are visible and the type is not 0x37; the second word when the first is hidden; the third word of
    /// type 0x37; any word of types 0x1E, 0x05, 0x07, 0x0C unless +0x31 is 0x5D.</item>
    /// </list>
    /// <paramref name="detect"/>: whether the party scan finds effect 5. The routine also draws the name at (x, y) in
    /// colour 10 when its draw flag is set (the caller's job here).
    /// </summary>
    public static string Compose(byte[] item, Func<int, string> word, bool detect, bool column = false)
    {
        var s = new StringBuilder();
        if (column)
            s.Append(item[Readied] != 0 ? " Yes  " : " No   ");
        if (detect && ((sbyte)item[Plus] > 0 || (sbyte)item[SaveBonus] > 0 || item[Cursed] != 0))
            s.Append("* ");
        int count = item[Count];
        if (count > 0)
            s.Append(count.ToString(CultureInfo.InvariantCulture)).Append(' ');
        int vis = 0;
        for (int k = 1; k <= 3; k++)
            if (item[Type + k] != 0 && (item[Hidden] >> (3 - k) & 1) == 0)
                vis += 1 << (k - 1);
        byte type = item[Type];
        bool done = false;
        for (int k = 3; k >= 1; k--)
        {
            if ((vis >> (k - 1) & 1) == 0)
                continue;
            s.Append(word(item[Type + k]));
            Cut(s);
            bool plural = count >= 2 && !done && (
                1 << (k - 1) == vis
                || (k == 1 && vis > 4 && type != 0x37)
                || (k == 2 && (vis & 1) == 0)
                || (k == 3 && type == 0x37)
                || (type is 0x1E or 0x05 or 0x07 or 0x0C && item[0x31] != 0x5D));
            if (plural)
            {
                s.Append("s ");
                done = true;
            }
            else
                s.Append(' ');
            Cut(s);
        }
        Cut(s);
        return s.ToString();
    }

    private static void Cut(StringBuilder s)
    {
        if (s.Length > 40)
            s.Length = 40;
    }

    /// <summary><see cref="Compose"/> with the name stored as the program leaves it: item +0 a Pascal string of up to 40
    /// characters (the record's cached name).</summary>
    public static string Store(byte[] item, Func<int, string> word, bool detect, bool column = false)
    {
        string name = Compose(item, word, detect, column);
        var b = Encoding.Latin1.GetBytes(name);
        item[0] = (byte)b.Length;
        b.CopyTo(item, 1);
        return name;
    }
}

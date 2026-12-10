using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's start-menu entry H, the human's class change <c>tpov_0164:0f49</c> (GAME.OVR
/// 0x3CD94; docs/re/sotsb-start-menu.md "H"), ported whole: Curse's <c>tpov_00fe:0eed</c> on SotSB's record and
/// tables, with the race test moved into the routine (the menu offers H to anyone in a hall).
/// <list type="number">
/// <item>Not a human (race 6) or already dual-classed (an old level 0x118 + k): the name and "doesn't qualify." on
/// the bottom line (root:5f9d, colours 15 / 4); the answer 0x11.</item>
/// <item><see cref="Choices"/> under a heading in the list menu <c>tpov_016b:13ee</c>; none: the same message. Exit
/// answers 0x11, nothing changed.</item>
/// <item><see cref="Change"/> on the class picked, the message "NAME is now a 1st level CLASS." (colours 0 / 10); the
/// answer is the class.</item>
/// </list>
/// Confirmed under emulation: <c>tools/scripts/sotsb_classchange_oracle.py</c>, <c>SotsbClassChangeTests</c>.
/// </summary>
public sealed class SotsbClassChange
{
    /// <summary>DS: the race / class list (race × 14: a count, then the classes), the class minimums (class × 6 +
    /// ability), the alignments by class (class × 10: a count, then the alignments).</summary>
    public const int ClassesByRace = 0x4DFF, ClassMinimums = 0x4F45, AlignmentsByClass = 0x4FAB;

    /// <summary>The answer when nothing changed.</summary>
    public const int None = 0x11;

    private readonly byte[] _ds;

    public SotsbClassChange(ReadOnlySpan<byte> ds) => _ds = ds.ToArray();

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;

    private static sbyte S(byte b) => unchecked((sbyte)b);

    /// <summary><c>tpov_0164:0ca3</c>: a human's first class 0..5 with a level byte 0x111 + k that is not 0 (else the
    /// thief's), when that byte is above 0; else 0x11.</summary>
    public static int CurrentClass(byte[] r) => First(r, 0x111);

    /// <summary><c>tpov_0164:0c4d</c>: the same over the old levels 0x118 + k (a dual-classed human's old class).</summary>
    public static int OldClass(byte[] r) => First(r, 0x118);

    private static int First(byte[] r, int at)
    {
        if (r[0x6B] != 6)
            return None;
        int k = 0;
        while (k < 6 && r[at + k] == 0)
            k++;
        return S(r[at + k]) > 0 ? k : None;
    }

    /// <summary><c>tpov_0164:0cf9</c>: that class's level byte (not tested for its sign); 0 for another race.</summary>
    public static byte CurrentLevel(byte[] r)
    {
        if (r[0x6B] != 6)
            return 0;
        int k = 0;
        while (k < 6 && r[0x111 + k] == 0)
            k++;
        return r[0x111 + k];
    }

    /// <summary>The routine's first test: a human (<c>tpov_0164:0d49</c>) with no old class.</summary>
    public static bool MayChange(byte[] r) => r[0x6B] == 6 && OldClass(r) == None;

    /// <summary>
    /// <c>tpov_0164:0d97</c> for class <paramref name="cls"/>: not the current class; every ability the current class
    /// needs above 8 (DS:4F45 + 6·class) is 15 or more; every ability the new class needs above 8 is 17 or more; the
    /// alignment 0x120 is one of the new class's (DS:4FAB + 10·class). The abilities are the bytes 0x10 + 2·i.
    /// </summary>
    public bool Qualifies(byte[] r, int cls)
    {
        int cur = CurrentClass(r);
        int a = 0;
        for (; a < 6; a++)
            if (D(ClassMinimums + cur * 6 + a) > 8 && r[0x10 + 2 * a] < 15)
                break;
        bool ok = cls != cur && a >= 6;
        a = 0;
        while (a < 6 && (D(ClassMinimums + cls * 6 + a) < 9 || r[0x10 + 2 * a] > 16))
            a++;
        ok = ok && a > 5;
        int count = D(AlignmentsByClass + cls * 10);
        int k = 1;
        while (k <= count && D(AlignmentsByClass + cls * 10 + k) != r[0x120])
            k++;
        return ok && k <= count;
    }

    /// <summary>The classes the list offers: the race's (DS:4DFF + 14·race) that <see cref="Qualifies"/>, in order.</summary>
    public IReadOnlyList<int> Choices(byte[] r)
    {
        int row = ClassesByRace + S(r[0x6B]) * 14;
        var list = new List<int>();
        for (int i = 1; i <= S(D(row)); i++)
        {
            int cls = S(D(row + i));
            if (Qualifies(r, cls))
                list.Add(cls);
        }
        return list;
    }

    /// <summary>
    /// The change to class <paramref name="cls"/> (the routine finds it by comparing the picked line with the class
    /// names 0..6; 7 when none matches): XP 0x12C := 0, 0x121 := 2; the old class's level into 0x118 + class; 0xEF :=
    /// 0xEE, 0xEE := 1; the old level byte := 0, the new := 1; the slots 0x132..0x14D := 0, a cleric slot 0x132 := 1, a
    /// magic-user slot 0x147 := 1 and the spells 0x0B, 0x12, 0x0C, 0x15 learnt; 0x6C := the class; the memorised spells
    /// 0x1E..0x68 := 0; <paramref name="recalc"/> (<see cref="SotsbRecalc.AfterClassChange"/>); every item of
    /// <paramref name="items"/> whose ITEMS class mask (<paramref name="classMask"/>, the table's byte 13) misses the
    /// usability 0x130 and that is not cursed (0x36 = 0) is unreadied (0x34 := 0).
    /// </summary>
    public static void Change(EclCharacter c, int cls, Action<EclCharacter> recalc, Func<byte, byte> classMask)
    {
        var r = c.Record;
        if (cls is < 0 or > 6)
            cls = 7;
        r.AsSpan(0x12C, 4).Clear();
        r[0x121] = 2;
        byte level = CurrentLevel(r);
        r[0x118 + CurrentClass(r)] = level;
        r[0xEF] = r[0xEE];
        r[0xEE] = 1;
        r[0x111 + CurrentClass(r)] = 0;
        r[0x111 + cls] = 1;
        r.AsSpan(0x132, 0x1C).Clear();
        if (cls == 0)
            r[0x132] = 1;
        else if (cls == 5)
        {
            r[0x147] = 1;
            r[0x7B] = 1;
            r[0x82] = 1;
            r[0x7C] = 1;
            r[0x85] = 1;
        }
        r[0x6C] = (byte)cls;
        r.AsSpan(0x1E, 0x4B).Clear();
        recalc(c);
        foreach (var it in c.Items)
            if ((classMask(it[0x2E]) & r[0x130]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
    }
}

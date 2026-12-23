using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's Human Change Classes PoD <c>tpov_0102:0e0c</c>(record) (docs/re/pod-start-menu.md, start
/// menu H; docs/re/pod-town.md section 14), ported whole with its helpers PoD <c>tpov_0102:0af3</c> (old class),
/// <c>:0b4a</c> (current class), <c>:0ba1</c> (current level), <c>:0bf2</c> (human) and <c>:0c3b</c> (qualifies): SotSB's
/// <c>tpov_0164:0f49</c> (<see cref="SotsbClassChange"/>) on PoD's record (race 0xAD, human 5, levels 0x151 + k, old
/// levels 0x158 + k, alignment 0x167, class 0xAE) with PoD's own steps: a conscious-humans gate on the current
/// character's status 0x1ED, the experience dword 0x172 cleared, the slots 0x17D..0x197 and 0x15F..0x165 cleared, the
/// class recalculations <c>:02f5</c>, <c>:0594</c>, <c>:06d7</c>, <c>:0738</c>, <c>:0970</c> after it.
/// Confirmed under emulation: <c>tools/scripts/pod_classchange_oracle.py</c> (PodClassChangeProgramTests).
/// </summary>
public sealed class PodClassChange(Func<int, byte> ds)
{
    // PoD tpov_0102:1362 (the unit's last routine) is empty: a bare return, nothing to port.

    /// <summary>DS: the classes by race (race × 14: a count, then the classes), the class minimums (class × 6 +
    /// ability), the alignments by class (class × 10: a count, then the alignments), the class names (class × 27).</summary>
    public const int ClassesByRace = 0x6F57, ClassMinimums = 0x708F, AlignmentsByClass = 0x70F5, ClassNames = 0x0E57;

    /// <summary>The answer when nothing changed.</summary>
    public const int None = 0x11;

    /// <summary>The race byte and the human race.</summary>
    public const int Race = 0xAD, Human = 5;

    private byte D(int at) => ds(at & 0xFFFF);

    private static sbyte S(byte b) => unchecked((sbyte)b);

    /// <summary>PoD <c>tpov_0102:0bf2</c>: the record is a human's (race 0xAD = 5).</summary>
    public static bool IsHuman(PodRecordView r) => r.IsHuman;

    /// <summary>PoD <c>tpov_0102:0af3</c>: a human's first old class k (0..5; 6 when 0x158..0x15D are all 0) whose old
    /// level 0x158 + k is not 0; 0x11 otherwise.</summary>
    public static int OldClass(PodRecordView r) => First(r, 0x158);

    /// <summary>PoD <c>tpov_0102:0b4a</c>: the same over the levels 0x151 + k.</summary>
    public static int CurrentClass(PodRecordView r) => First(r, 0x151);

    private static int First(PodRecordView r, int at)
    {
        if (!IsHuman(r))
            return None;
        int k = 0;
        while (k < 6 && r[at + k] == 0)
            k++;
        return r[at + k] != 0 ? k : None;
    }

    /// <summary>PoD <c>tpov_0102:0ba1</c>: a human's first level byte 0x151 + k that is not 0 (k up to 6); 0 for
    /// another race.</summary>
    public static byte CurrentLevel(PodRecordView r)
    {
        if (!IsHuman(r))
            return 0;
        int k = 0;
        while (k < 6 && r[0x151 + k] == 0)
            k++;
        return r[0x151 + k];
    }

    /// <summary>
    /// PoD <c>tpov_0102:0c3b</c> for class <paramref name="cls"/> (the race list's entry DS:B16D points at, the same
    /// class): not the current class; every ability the current class needs at 9 or more (DS:708F + 6 × class, the
    /// current class 0x11 reading past the table) is 15 or more; every ability the new class needs at 9 or more is 17 or
    /// more; the alignment 0x167 is one of the new class's (DS:70F5 + 10 × class). Abilities: the bytes 0x10 + 2 × i.
    /// </summary>
    public bool Qualifies(PodRecordView r, int cls)
    {
        int cur = CurrentClass(r);
        bool ok = (byte)cls != (byte)cur;
        int a = 0;
        for (; a <= 5; a++)
            if (D(ClassMinimums + S((byte)cur) * 6 + a) >= 9 && r[0x10 + 2 * a] <= 14)
                break;
        ok = ok && a > 5;
        a = 0;
        while (a <= 5 && (D(ClassMinimums + cls * 6 + a) < 9 || r[0x10 + 2 * a] > 16))
            a++;
        ok = ok && a > 5;
        int count = D(AlignmentsByClass + cls * 10);
        int k = 1;
        while (k <= count && D(AlignmentsByClass + cls * 10 + k) != r[0x167])
            k++;
        return ok && k <= count;
    }

    /// <summary>The classes the list offers under its heading: the race's (DS:6F57 + 14 × race, a signed count) that
    /// <see cref="Qualifies"/>, in order.</summary>
    public IReadOnlyList<int> Choices(PodRecordView r)
    {
        int row = ClassesByRace + S(r[Race]) * 14;
        var list = new List<int>();
        int count = S(D(row));
        for (int i = 1; i <= count; i++)
        {
            int cls = S(D(row + i));
            if (Qualifies(r, cls))
                list.Add(cls);
        }
        return list;
    }

    /// <summary>The routine's refusals before the list.</summary>
    public enum Gate { Open, NotConscious, DoesNotQualify }

    /// <summary>
    /// PoD <c>tpov_0102:0e0c</c>'s first tests, on the current character DS:9CEE: status 0x1ED not 0 → "only conscious
    /// humans may change" on the bottom line (colours 0 / 14); not a human, or an old class held → the record's name and
    /// " doesn't qualify." (colours 15 / 4). The same message when <see cref="Choices"/> is empty (after the list's
    /// heading was built). Each answers 0x11.
    /// </summary>
    public static Gate Check(byte[] current)
    {
        if (current[0x1ED] != 0)
            return Gate.NotConscious;
        if (!IsHuman(current) || OldClass(current) != None)
            return Gate.DoesNotQualify;
        return Gate.Open;
    }

    /// <summary>The class index the routine finds for the picked line: the first of the class names 0..6 (DS:0E57 +
    /// 27 × class) equal to it; 7 when none is.</summary>
    public int ClassOfName(string picked, Func<int, string> className)
    {
        int k = 0;
        while (k <= 6 && className(k) != picked)
            k++;
        return k;
    }

    /// <summary>
    /// The change to class <paramref name="cls"/> (0..7, <see cref="ClassOfName"/>), after the list closed: experience
    /// 0x172 (dword) := 0, 0x168 := 2; the current level <see cref="CurrentLevel"/> into 0x158 + <see cref="CurrentClass"/>;
    /// 0x139 := 0x138, 0x138 := 1; the current class's level byte := 0, the new class's := 1; 0x15F..0x165,
    /// 0x17D..0x197 and the memorised spells 0x1E..0xAA := 0; a cleric's slot 0x17D := 1; a magic-user's slot 0x18F := 1
    /// and the spells 0xBD, 0xC4, 0xBE, 0xC7 known; 0xAE := the class; then (after "NAME is now a 1st level CLASS.",
    /// colours 0 / 10) the memorised spells cleared again, <paramref name="recalc"/> (PoD <c>tpov_0102:02f5</c>, <c>:0594</c>,
    /// <c>:06d7</c>, <c>:0738</c>, <c>:0970</c>), and every item whose ITEMS class bits (<paramref name="classMask"/>,
    /// byte 13) miss 0x17B and that is not cursed (+0x36 = 0) is unreadied (+0x34 := 0). Returns the class.
    /// </summary>
    public static int Change(EclCharacter c, int cls, Action<EclCharacter> recalc, Func<byte, byte> classMask)
    {
        PodRecordView r = c.Record;
        r.Clear(0x172, 4);
        r[0x168] = 2;
        byte level = CurrentLevel(r);
        r[0x158 + S((byte)CurrentClass(r))] = level;
        r[0x139] = r[0x138];
        r[0x138] = 1;
        r[0x151 + S((byte)CurrentClass(r))] = 0;
        r[0x151 + cls] = 1;
        r.Clear(0x15F, 7);
        r.Clear(0x17D, 0x1B);
        r.Clear(0x1E, 0x8D);
        if (cls == 0)
            r[0x17D] = 1;
        else if (cls == 5)
        {
            r[0x18F] = 1;
            r[0xBD] = 1;
            r[0xC4] = 1;
            r[0xBE] = 1;
            r[0xC7] = 1;
        }
        r[0xAE] = (byte)cls;
        r.Clear(0x1E, 0x8D);
        recalc(c);
        foreach (var it in c.Items)
            if ((classMask(it[0x2E]) & r[0x17B]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
        return cls;
    }
}

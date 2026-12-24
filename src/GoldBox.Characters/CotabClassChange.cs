namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's start-menu entry H, the human's class change <c>tpov_00fe:0eed</c> (GAME.OVR
/// 0x3BB4D; docs/re/cotab-start-menu.md "H") with its qualification test <c>tpov_00fe:0d3e</c>. The menu offers it in
/// a training hall to a human without an old class (<c>CotabStartMenu.HumanChangeOffered</c>).
/// <list type="number">
/// <item><see cref="Choices"/>: the race's classes (DS:3FFA + 14·race: a count, then the codes) that pass
/// <see cref="Qualifies"/>, in the table's order, as a list under a heading. None: the name with
/// <c>PartyMsg.ChangeNotQualified</c> on the bottom line (root:579f), and the routine ends.</item>
/// <item>The list menu <c>tpov_0104:0e9f</c>; Exit (0) ends the routine with nothing changed.</item>
/// <item><see cref="Change"/> on the class picked.</item>
/// </list>
/// Matched with the program under emulation (<c>CotabClassChangeProgramTests</c>,
/// <c>tools/scripts/cotab_classchange_oracle.py</c>).
/// </summary>
public static class CotabClassChange
{
    private static sbyte S8(byte b) => (sbyte)b;

    /// <summary><c>tpov_00fe:1306</c>: a human's (race byte 0x74 = 7) first class 0..6 with a level byte 0x109 + class
    /// that is not 0, when that byte (the search stops at class 7) is above 0 read signed; else 0x11.</summary>
    public static int CurrentClass(byte[] r)
    {
        if (S8(r[0x74]) != 7)
            return 0x11;
        int k = 0;
        while (k < 7 && r[0x109 + k] == 0)
            k++;
        return S8(r[0x109 + k]) < 1 ? 0x11 : k;
    }

    /// <summary><c>tpov_00fe:1362</c>: that class's level byte (not tested for its sign); 0 for another race.</summary>
    public static byte CurrentLevel(byte[] r)
    {
        if (S8(r[0x74]) != 7)
            return 0;
        int k = 0;
        while (k < 7 && r[0x109 + k] == 0)
            k++;
        return r[0x109 + k];
    }

    /// <summary>
    /// <c>tpov_00fe:0d3e</c> for class <paramref name="cls"/>:
    /// <list type="bullet">
    /// <item>not the current class (<see cref="CurrentClass"/>);</item>
    /// <item>every ability the current class needs above 8 (its minimums DS:4174 + 6·class) is 15 or more;</item>
    /// <item>every ability the new class needs above 8 is 17 or more;</item>
    /// <item>the alignment 0x11B is one of the new class's (DS:41DA + 10·class: a count, then the alignments).</item>
    /// </list>
    /// The abilities are the bytes 0x10 + 2·i, read unsigned.
    /// </summary>
    public static bool Qualifies(byte[] r, CotabProgram ds, int cls)
    {
        int cur = CurrentClass(r);
        int a = 0;
        for (; a < 6; a++)
            if (ds.At(CotabProgram.ClassMinimums + cur * 6 + a) > 8 && r[0x10 + 2 * a] < 15)
                break;
        bool ok = cls != cur && a >= 6;
        a = 0;
        while (a < 6 && (ds.At(CotabProgram.ClassMinimums + cls * 6 + a) < 9 || r[0x10 + 2 * a] > 16))
            a++;
        ok = ok && a > 5;
        int count = ds.At(CotabProgram.AlignmentsByClass + cls * 10);
        int k = 1;
        while (k <= count && ds.At(CotabProgram.AlignmentsByClass + cls * 10 + k) != r[0x11B])
            k++;
        return ok && k <= count;
    }

    /// <summary>The classes the list offers: the race's (DS:3FFA + 14·race) that <see cref="Qualifies"/>.</summary>
    public static IReadOnlyList<int> Choices(byte[] r, CotabProgram ds)
    {
        int row = CotabProgram.ClassesByRace + S8(r[0x74]) * 14;
        var list = new List<int>();
        for (int i = 1; i <= ds.S8(row); i++)
        {
            int cls = ds.S8(row + i);
            if (Qualifies(r, ds, cls))
                list.Add(cls);
        }
        return list;
    }

    /// <summary>
    /// The change to class <paramref name="cls"/> (0..7; the routine finds the code by comparing the picked line with
    /// the first eight class names DS:0CB8 + 27·code):
    /// <list type="bullet">
    /// <item>XP 0x127 := 0; byte 0x11C := 2;</item>
    /// <item>the old class's level (<see cref="CurrentLevel"/>) into its old-level byte 0x111 + class
    /// (<see cref="CurrentClass"/>); 0xE6 := the highest level 0xE5, 0xE5 := 1;</item>
    /// <item>the old class's level byte 0x109 + class := 0, the new one's := 1;</item>
    /// <item>the fifteen spell slots 0x12D.. := 0; a cleric gets slot 0x12D := 1; a magic-user slot 0x137 := 1 and
    /// the four spells 0x83, 0x84, 0x8A, 0x8D learnt;</item>
    /// <item>the class byte 0x75 := the new class; the message (name, <c>PartyMsg.ChangeIsNow</c>, the class name,
    /// <c>PartyMsg.ChangeIsNowEnd</c>; root:579f, colour 10): the caller's;</item>
    /// <item>the memorised spells 0x1E..0x71 := 0;</item>
    /// <item>the class recalculation <c>tpov_00fe:03c6</c>, then the cleric's slots <c>:0686(1)</c>, the saves
    /// <c>:07fb</c> and the thief skills <c>:0aea</c> again, the last whatever the thief level
    /// (<paramref name="thiefResidue"/>: its stale bonus, 7 in the program, docs/re/original-bugs.md "Thief skills
    /// +7");</item>
    /// <item>every item of the list whose class mask (ITEMS byte 13) misses the usability 0x12B and that is not cursed
    /// (0x36 = 0) is unreadied (0x34 := 0).</item>
    /// </list>
    /// With a current class of 0x11 (no level above 0, or another race: the menu never offers H then) the old-level
    /// and level writes land on 0x122 and 0x11A, as in the program. A code above 7 (another race's class pair) is
    /// none of the eight names: the search ends at 8, which is then the class written (level byte 0x111).
    /// </summary>
    public static void Change(byte[] r, IReadOnlyList<byte[]> items, CotabProgram ds, int cls, int thiefResidue)
    {
        if (cls is < 0 or > 7)
            cls = 8;
        r.AsSpan(0x127, 4).Clear();
        r[0x11C] = 2;
        byte level = CurrentLevel(r);
        r[0x111 + CurrentClass(r)] = level;
        r[0xE6] = r[0xE5];
        r[0xE5] = 1;
        r[0x109 + CurrentClass(r)] = 0;
        r[0x109 + cls] = 1;
        r.AsSpan(0x12D, 15).Clear();
        if (cls == 0)
            r[0x12D] = 1;
        else if (cls == 5)
        {
            r[0x137] = 1;
            r[0x83] = 1;
            r[0x8A] = 1;
            r[0x84] = 1;
            r[0x8D] = 1;
        }
        r[0x75] = (byte)cls;
        r.AsSpan(0x1E, ds.IsGateway ? 0x51 : 0x54).Clear(); // tpov_010f:0f14 clears three bytes less
        CotabPorImport.RecalcClassStats(r, ds, thiefResidue, items, CotabPorImport.Equipment(items, ds));
        CotabPorImport.RecalcClericBonus(r, ds, true);
        CotabPorImport.RecalcSaves(r, ds, items);
        CotabPorImport.RecalcThiefSkills(r, ds, thiefResidue, items);
        foreach (var it in items)
            if ((ds.Item(it[0x2E], 13) & r[0x12B]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
    }
}

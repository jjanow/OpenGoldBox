namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's import of a Curse of the Azure Bonds character, <c>tpov_00f8:13c3</c> (GAME.OVR
/// 0x24CB0, nested in LoadChar <c>tpov_00f8:1ceb</c>, which calls it with DS:8DBA = 0 on the 0x1A6-byte <c>.GUY</c> it
/// read; Ghidra splits its tail off as <c>:1680</c>), ported whole (docs/re/sotsb-start-menu.md §3). The new 439-byte
/// record is cleared, then filled field by field from Curse's (<see cref="Fields"/>), with the name cleaned of spaces,
/// the race recoded, the known spells kept only for the ids SotSB has, and the Strength cut to the race's and
/// gender's limit. Curse's items (<c>.SWG</c>) and effects (<c>.FX</c>) do not come over. Confirmed under emulation:
/// <c>tools/scripts/sotsb_curse_import_oracle.py</c>, <c>SotsbCurseImportTests</c>.
/// </summary>
public static class SotsbCurseImport
{
    /// <summary>Curse's record size (the <c>.GUY</c> file).</summary>
    public const int CurseSize = 0x1A6;

    /// <summary>DS:4D9F + 16·race + gender: the highest Strength (SotSB's race codes, the gender byte 0x11F).</summary>
    public const int StrengthLimits = 0x4D9F;

    /// <summary>The plain copies (SotSB offset, Curse offset, bytes), in the routine's order. Ability bytes, the
    /// level, class and old-level bytes, the saves, thief skills, coins, XP, slots, the equipment pointers (Curse's,
    /// rebuilt by the stat recalculation) and the rest.</summary>
    public static readonly (int To, int From, int Count)[] Fields =
    [
        (0x10, 0x10, 12), (0x1C, 0x1C, 1), (0x1D, 0x1D, 1), (0x6A, 0x73, 1),
        (0x6C, 0x75, 1), (0x6E, 0x76, 2), (0x70, 0x78, 1),
        (0xE6, 0xDD, 1), (0xE7, 0xDE, 1), (0xE8, 0xDF, 5), (0xED, 0xE4, 5), (0xF3, 0xEA, 8),
        (0xFF, 0xF7, 4), (0x111, 0x109, 7), (0x118, 0x111, 7), (0x11F, 0x119, 1), (0x120, 0x11B, 1),
        (0x121, 0x11C, 8), (0x129, 0x124, 3), (0x12C, 0x127, 4), (0x130, 0x12B, 2),
        (0x132, 0x12D, 5), (0x139, 0x132, 5), (0x147, 0x137, 5),
        (0x14E, 0x13C, 7), (0x156, 0x144, 1), (0x157, 0x145, 6), (0x165, 0x151, 52), (0x199, 0x185, 2),
        (0x1A6, 0x195, 3), (0x1AA, 0x199, 1), (0x1AB, 0x19A, 10), (0x1B5, 0x1A4, 2),
    ];

    /// <summary>Curse's race codes (0x74) → SotSB's (0x6B): 1 dwarf → 3, 2 elf → 1, 3 gnome → 4, 4 half-elf → 2, 5
    /// halfling → 5, 7 human → 6, 6 half-orc and 0 → 7 (SotSB has no half-orc); other codes leave 0.</summary>
    public static byte Race(byte curse) => curse switch
    {
        1 => 3, 2 => 1, 3 => 4, 4 => 2, 5 => 5, 7 => 6, 6 or 0 => 7, _ => 0,
    };

    /// <summary>The spell ids (1..100) whose known byte comes over (Curse 0x78 + id → SotSB 0x70 + id); the others
    /// are cleared.</summary>
    public static bool KeepsSpell(int id) =>
        id is >= 1 and <= 0x23 or >= 0x25 and <= 0x37 or >= 0x39 and <= 0x3E or >= 0x40 and <= 0x59
            or >= 0x5B and <= 0x5F or 0x61 or 0x63 or 0x2C;

    /// <summary>
    /// The import: a new record from Curse's <paramref name="guy"/> (0x1A6 bytes) and the program's data segment
    /// <paramref name="ds"/> (the Strength limits). The name: leading spaces dropped one at a time (the program
    /// loops for ever on a name of spaces only, an original bug: here the name ends empty), trailing spaces cut, at
    /// most 15 characters.
    /// </summary>
    public static byte[] Import(ReadOnlySpan<byte> guy, ReadOnlySpan<byte> ds)
    {
        var s = new byte[256];
        guy[..Math.Min(guy.Length, s.Length)].CopyTo(s);
        var r = new byte[0x1B7];
        Name(s);
        int n = Math.Min((int)s[0], 15);
        r[0] = (byte)n;
        s.AsSpan(1, n).CopyTo(r.AsSpan(1));
        var src = new byte[CurseSize];
        guy[..Math.Min(guy.Length, CurseSize)].CopyTo(src);
        byte At(int i) => src[i];
        foreach (var (to, from, count) in Fields)
            for (int k = 0; k < count; k++)
                r[to + k] = At(from + k);
        r[0x6B] = Race(At(0x74));
        r[0x6A] = At(0x73);
        for (int id = 1; id <= 100; id++)
            r[0x70 + id] = KeepsSpell(id) ? At(0x78 + id) : (byte)0;
        int limit = StrengthLimits + (sbyte)r[0x6B] * 16 + (sbyte)r[0x11F];
        byte max = limit >= 0 && limit < ds.Length ? ds[limit] : (byte)0;
        if (max < r[0x10])
            r[0x10] = max;
        return r;
    }

    /// <summary>The name's clean-up in place on the Pascal string <paramref name="s"/> (256 bytes): while byte 1 is a
    /// space, s := Copy(s, 2, length − 1) (a string[15]); then the length cut back over trailing spaces (byte
    /// arithmetic, as the program) and s := Copy(s, 1, that).</summary>
    private static void Name(byte[] s)
    {
        while (s[1] == (byte)' ')
        {
            int len = s[0];
            int count = (byte)(len - 1);
            int take = len >= 2 ? Math.Min(count, len - 1) : 0;
            take = Math.Min(take, 15);
            if (take == 0)
            {
                // the program never leaves here (byte 1 stays a space); the fix: an empty name
                s[0] = 0;
                return;
            }
            Array.Copy(s, 2, s, 1, take);
            s[0] = (byte)take;
        }
        byte k = s[0];
        for (int guard = 0; guard < 256 && s[k] == (byte)' '; guard++)
            k--;
        int keep = Math.Min(Math.Min((int)k, (int)s[0]), 15);
        s[0] = (byte)keep;
    }
}

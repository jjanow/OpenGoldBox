namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's thief skills <c>tpov_00f7:0b9f</c> (Curse's <c>tpov_00fe:0aea</c>, same code on the CoK
/// layout: docs/re/cok-explore.md section 3). The eight skills rec 0xDA + k (k = 1..8, 0xDB..0xE2) from the base table DS:3908
/// (level × 8 + k), the race table DS:3970 (race rec 0x5A × 8 + k) and, for k &lt; 6, the Dexterity table DS:397B
/// (Dex rec 0x17 × 5 + k). Level = thief level rec 0xFF + old thief level rec 0x107 × the level pair flag
/// <c>tpov_00f7:0efb</c>. The first readied item (+0x34 ≠ 0) whose kind +0x3E is above 0x80 with kind AND 0x7F = 0xB or
/// 2 decides: 0xB raises the level used for skill 1 to 5 and skill 2 to 7 (bonus 0), or gives bonus 5 when the level
/// is that high already, and skill 2's bonus stays for skills 3–8 (as Curse); 2 raises a level below 4 to 4, or else
/// adds 10 to every skill. Without a 0xB item the bonus is the stack residue (the caller's frame; Curse the same).
/// `[?]` The race rows hold Curse's dwarf, elf, gnome, half-elf, halfling, half-orc, human values while CoK's races 0–6
/// are Silvanesti, Qualinesti, half-elf, two dwarves, kender, human: kept as the program reads them.
/// Oracle: tools/scripts/cok_race_oracle.py.
/// </summary>
public static class CokRaceThiefSkills
{
    public const int ThiefBase = 0x3908, ThiefRace = 0x3970, ThiefDex = 0x397B;
    public const int Skills = 0xDB, Race = 0x5A, Dex = 0x17, ThiefLevel = 0xFF, OldThiefLevel = 0x107;
    public const int Items = 0x143, ItemReadied = 0x34, ItemKind = 0x3E;

    /// <summary>Recalculates rec 0xDB..0xE2 (0xDA + k). <paramref name="ds"/>: a byte of the program's data segment;
    /// <paramref name="items"/>: the member's items in list order; <paramref name="residue"/>: the stack byte the bonus
    /// starts from.</summary>
    public static void Recalc(byte[] r, IReadOnlyList<byte[]> items, Func<int, byte> ds, int residue = 0)
    {
        bool k0b = false, k02 = false;
        foreach (var it in items)
        {
            if (k0b || k02)
                break;
            if (it[ItemKind] > 0x80 && it[ItemReadied] != 0)
            {
                int kind = it[ItemKind] & 0x7F;
                k0b = kind == 0xB;
                k02 = kind == 2;
            }
        }
        int level = (sbyte)(byte)(r[ThiefLevel] + r[OldThiefLevel] * PairFlag(r));
        if (level < 4 && k02)
        {
            level = 4;
            k02 = false;
        }
        int race = (sbyte)r[Race];
        int bonus = (byte)residue;
        for (int k = 1; k <= 8; k++)
        {
            int lv = level;
            if (k0b && k is 1 or 2)
            {
                int min = k == 1 ? 5 : 7;
                if (level < min)
                    (lv, bonus) = (min, 0);
                else
                    bonus = 5;
            }
            int b = ds(ThiefBase + lv * 8 + k);
            int radj = (sbyte)ds(ThiefRace + race * 8 + k);
            if (radj < 0 && b < Math.Abs(radj) + bonus)
                r[Skills + k - 1] = 0;
            else
            {
                int v = bonus + b + radj;
                if (k < 6)
                    v += (sbyte)ds(ThiefDex + r[Dex] * 5 + k);
                r[Skills + k - 1] = (byte)v;
            }
            if (k02)
                r[Skills + k - 1] = (byte)(r[Skills + k - 1] + 10);
        }
    }

    /// <summary><c>tpov_00f7:0efb</c>: 1 when a human (rec 0x5A = 6) has a current level (<c>:0eab</c>: the first non-zero
    /// of 0xF9..0xFF, else 0x100) above the level at the class change rec 0xD7 (signed), else 0.</summary>
    public static int PairFlag(ReadOnlySpan<byte> r)
    {
        int level = 0;
        if (r[Race] == 6)
        {
            int i = 0;
            while (i < 7 && r[0xF9 + i] == 0)
                i++;
            level = (sbyte)r[0xF9 + i];
        }
        return (sbyte)r[0xD7] < level ? 1 : 0;
    }
}

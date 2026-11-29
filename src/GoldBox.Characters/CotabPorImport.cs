using System.Buffers.Binary;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's own import of a Pool of Radiance character (party menu, Add, Pool; LoadChar
/// <c>tpov_00a1:22a0</c> in Pool mode, conversion <c>tpov_00a1:14b3</c>, then the item recalculation
/// <c>tpov_00ed:0c20</c> with no items and the class recalculation <c>tpov_00fe:03c6</c>), ported whole from
/// docs/re/cotab-por-import.md. Matched byte for byte against the files CotAB wrote in DOSBox-X
/// (tests/fixtures-private/cotab/por-import; the stale far pointers aside).
/// <para>
/// Two original bugs are fixed by default and can be turned off for the byte comparison (docs/re/original-bugs.md):
/// the Strength slip (the permanent Str set to the race's exceptional-Str limit) and the thief-skill residue (a
/// never-set local, 7 on these paths, added to every thief skill).
/// </para>
/// </summary>
public static class CotabPorImport
{
    public const int PorSize = PorCharacterCodec.RecordSize, Size = CotabCharacterCodec.RecordSize;

    /// <summary>Effect ids the import keeps from PoR's effect file (the set constant at <c>tpov_00a1:2280</c>: the
    /// racial abilities).</summary>
    public static readonly IReadOnlySet<int> KeptEffects = new HashSet<int> { 18, 26, 47, 48, 97, 107, 124 };

    /// <summary>The fix ids <see cref="Options"/> names.</summary>
    public const string StrengthFix = "cotab-import-strength", ThiefResidueFix = "cotab-thief-residue";

    public sealed record Options
    {
        /// <summary>Skip the Strength slip's store (the program: off).</summary>
        public bool FixStrength { get; init; } = true;
        /// <summary>The thief skills' never-set bonus: 0 fixed, 7 as the program.</summary>
        public int ThiefResidue { get; init; }
        /// <summary>The icon order byte 0x143 the join gives (the first free slot), or null to leave 0.</summary>
        public int? IconOrder { get; init; }

        public static Options Faithful { get; } = new() { FixStrength = false, ThiefResidue = 7 };
    }

    /// <summary>The PoR character (record + its effects) as CotAB's import makes it.</summary>
    public static NativeCharacter Convert(NativeCharacter por, CotabProgram prog, Options? options = null)
    {
        var o = options ?? new Options();
        var c = ConvertRecord(por.Record, prog, o.FixStrength);
        var effects = por.Effects.Where(e => KeptEffects.Contains(e[0])).Select(e =>
        {
            var x = e.ToArray();
            x.AsSpan(5, 4).Clear();
            return x;
        }).ToList();
        RecalcStatsNoItems(c);
        RecalcClassStats(c, prog, o.ThiefResidue);
        if (o.IconOrder is int order)
            c[0x143] = (byte)order;
        return new NativeCharacter(c, [], effects);
    }

    private static sbyte S8(byte b) => (sbyte)b;

    public static byte[] ConvertRecord(byte[] p, CotabProgram prog, bool fixStrength)
    {
        if (p.Length != PorSize)
            throw new FormatException($"a PoR record is {PorSize} bytes, this one {p.Length}");
        var c = new byte[Size];
        c[0x74] = p[0x2E];
        c[0x119] = p[0x9E];
        int n = Math.Min((int)p[0], 15);
        c[0] = (byte)n;
        Array.Copy(p, 1, c, 1, n);
        int race = S8(c[0x74]), gender = S8(c[0x119]);
        int lim = CotabProgram.RaceLimits + race * 16;
        for (int i = 0; i < 6; i++)
        {
            int v = p[0x10 + i];
            int lo = i == 0 ? prog.At(lim + gender) : prog.At(lim + 4 + 2 * i);
            int hi = i == 0 ? prog.At(lim + 2 + gender) : prog.At(lim + 5 + 2 * i);
            if (v < lo)
                v = lo;
            if (v > hi)
                v = hi;
            c[0x10 + 2 * i] = (byte)v;
            c[0x11 + 2 * i] = (byte)v;
        }
        c[0x1C] = p[0x16];
        byte excMax = prog.At(lim + 4 + gender);
        if (c[0x10] < excMax && !fixStrength)
            c[0x10] = excMax; // the program's slip (tpov_00a1:193D): original bug
        c[0x1D] = p[0x16];
        c[0x73] = p[0x2D];
        c[0x75] = p[0x2F];
        c[0x76] = p[0x30];
        c[0x77] = p[0x31];
        c[0x78] = p[0x32];
        Array.Copy(p, 0x33, c, 0x79, 56);
        c[0x9C] = 0; // spell id 36 forgotten
        c[0xDD] = p[0x6B];
        c[0xDE] = p[0x6C];
        Array.Copy(p, 0x6D, c, 0xDF, 5);
        c[0xE4] = p[0x72];
        c[0xE5] = p[0x73];
        c[0xE6] = c[0xE5];
        c[0xE7] = p[0x74];
        c[0xE8] = p[0x75];
        c[0xE9] = p[0x76];
        Array.Copy(p, 0x77, c, 0xEA, 8);
        Array.Copy(p, 0x83, c, 0xF6, 5);
        BinaryPrimitives.WriteUInt16LittleEndian(c.AsSpan(0x103), 300);
        Array.Copy(p, 0x96, c, 0x109, 8);
        c[0x11A] = p[0x9F];
        c[0x11B] = p[0xA0];
        Array.Copy(p, 0xA1, c, 0x11C, 8);
        c[0x124] = p[0xA9];
        c[0x125] = p[0xAA];
        c[0x126] = p[0xAB];
        Array.Copy(p, 0xAC, c, 0x127, 4);
        c[0x12B] = p[0xB0];
        c[0x12C] = p[0xB1];
        for (int j = 1; j <= 3; j++)
        {
            c[0x12C + j] = p[0xB1 + j];
            c[0x136 + j] = p[0xB4 + j];
        }
        Array.Copy(p, 0xB8, c, 0x13C, 3);
        Array.Copy(p, 0xBB, c, 0x13F, 4);
        c[0x144] = p[0xC0];
        Array.Copy(p, 0xC1, c, 0x145, 6);
        c[0x14C] = p[0xC7];
        Array.Copy(p, 0xCC, c, 0x151, 52);
        c[0x185] = p[0x100];
        c[0x186] = p[0x101];
        c[0x187] = p[0x102];
        c[0x188] = p[0x103];
        Array.Copy(p, 0x10C, c, 0x195, 3);
        Array.Copy(p, 0x110, c, 0x199, 11);
        c[0x1A4] = p[0x11B];
        c[0x1A5] = p[0x11C];
        return c;
    }

    // ---- the recalculations (no items) -------------------------------------------------------------------------

    /// <summary>The Strength code of 4cb5:127f from current Str 0x11 and current exceptional Str 0x1C (null: the
    /// routine's unset result `[?]`).</summary>
    public static int? StrengthCode(byte[] r)
    {
        int s = r[0x11];
        if (s < 18)
            return s;
        if (s == 18)
        {
            int e = r[0x1C];
            return e switch { 0 => 18, <= 50 => 19, <= 75 => 20, <= 90 => 21, <= 99 => 22, 100 => 23, _ => null };
        }
        return s < 26 ? s + 5 : null;
    }

    private static int DexAc(int dex) => dex switch
    {
        >= 1 and <= 3 => -4, >= 4 and <= 6 => dex - 7, >= 15 and <= 18 => dex - 14, 19 or 20 => 4, >= 21 and <= 23 => 5,
        24 or 25 => 6, _ => 0,
    };

    private static int StrToHit(int? code) => code switch
    {
        null => 0, >= 1 and <= 3 => -3, 4 or 5 => -2, 6 or 7 => -1, >= 17 and <= 19 => 1, >= 20 and <= 22 => 2,
        >= 23 and <= 25 => 3, 26 or 27 => 4, >= 28 and <= 30 => code.Value - 23, _ => 0,
    };

    private static int StrDamage(int? code) => code switch
    {
        null => 0, 1 or 2 => -2, >= 3 and <= 5 => -1, 16 => 1, >= 17 and <= 19 => code.Value - 16,
        >= 20 and <= 29 => code.Value - 17, 30 => 14, _ => 0,
    };

    private static int CarryAllowance(int? code) => code switch
    {
        null => 0, >= 1 and <= 3 => -350, 4 or 5 => -250, 6 or 7 => -150, 12 or 13 => 100, 14 or 15 => 200, 16 => 350,
        >= 17 and <= 21 => 500 + 250 * (code.Value - 17), >= 22 and <= 26 => 2000 + 1000 * (code.Value - 22), 27 => 7500,
        >= 28 and <= 30 => 9000 + 3000 * (code.Value - 28), _ => 0,
    };

    /// <summary>tpov_00fe:13d1: a human whose level in its first current class is above the level at change (0xE6).</summary>
    private static int EarlierClassActive(byte[] r)
    {
        if (S8(r[0x74]) != 7)
            return 0;
        int lvl = 0;
        for (int i = 0; i < 8; i++)
            if (S8(r[0x109 + i]) > 0)
            {
                lvl = S8(r[0x109 + i]);
                break;
            }
        return lvl > S8(r[0xE6]) ? 1 : 0;
    }

    /// <summary>tpov_00ed:0c20 with an empty item list.</summary>
    public static void RecalcStatsNoItems(byte[] r)
    {
        r.AsSpan(0x151, 0x185 - 0x151).Clear();
        r[0x14C] = 0;
        r[0x185] = 0;
        int enc = 0;
        for (int k = 0; k < 7; k++)
            enc = (enc + BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0xFB + 2 * k))) & 0xFFFF;
        for (int j = 0; j < 2; j++)
        {
            r[0x19E + j] = r[0x11E + j];
            r[0x1A0 + j] = r[0x120 + j];
            r[0x1A2 + j] = r[0x122 + j];
        }
        r[0x186] = 0;
        r[0x19A] = r[0x124];
        r[0x1A5] = r[0xE4];
        r[0x199] = r[0x73];
        int acc0 = DexAc(r[0x17]);
        var code = StrengthCode(r);
        if (r[0x125] != 0)
        {
            r[0x199] = (byte)(r[0x199] + StrToHit(code));
            r[0x1A2] = (byte)(r[0x1A2] + StrDamage(code));
        }
        int excess = Math.Max(0, enc - CarryAllowance(code));
        int cap = excess <= 0x200 ? r[0x1A5] : excess <= 0x300 ? 9 : excess <= 0x400 ? 6 : 3;
        if (cap < r[0x1A5])
            r[0x1A5] = (byte)cap;
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x187), (ushort)enc);
        int acc4 = Math.Max(0, (int)r[0x19A]);
        r[0x19A] = (byte)(acc0 + acc4);
        r[0x19B] = (byte)(acc4 - 2);
        int fighter = S8(r[0x10B]), oldFighter = S8(r[0x113]);
        int eca = EarlierClassActive(r);
        if ((fighter < 1 && (oldFighter < 1 || eca == 0)) || S8(r[0x74]) < 1)
            r[0xDD] = 1;
        else
            r[0xDD] = (byte)(fighter + oldFighter * eca);
    }

    /// <summary>tpov_00fe:03c6 (no items).</summary>
    public static void RecalcClassStats(byte[] r, CotabProgram ds, int thiefResidue)
    {
        r[0x73] = 0;
        for (int i = 0; i < 8; i++)
        {
            int lvl = S8(r[0x109 + i]);
            byte t = ds.At(CotabProgram.Thac0 + i * 13 + lvl);
            if (t > r[0x73])
                r[0x73] = t;
            if (S8(r[0xE5]) < lvl)
                r[0xE5] = (byte)lvl;
            if ((i == 2 && lvl > 6) || (i == 4 && lvl > 7) || (i == 3 && lvl > 6))
                r[0x11C] = 3;
        }
        RecalcSpellSlots(r, ds);
        RecalcSaves(r, ds);
        if (S8(r[0x10F]) > 0)
            RecalcThiefSkills(r, ds, thiefResidue);
        r[0x12B] = 0;
        for (int i = 0; i < 8; i++)
        {
            int old = S8(r[0x111 + i]);
            if (S8(r[0x109 + i]) > 0 || (old > 0 && old < S8(r[0xE5])))
                r[0x12B] = (byte)(r[0x12B] + ds.At(CotabProgram.ClassItemMask + i));
        }
        if (EarlierClassActive(r) != 0)
        {
            for (int i = 0; i < 8; i++)
            {
                int lvl = S8(r[0x111 + i]);
                if ((i is 2 or 3 && lvl > 6) || (i == 4 && lvl > 7))
                    r[0x11C] = 3;
                byte t = ds.At(CotabProgram.Thac0 + i * 13 + lvl);
                if (t > r[0x73])
                    r[0x73] = t;
            }
            if (S8(r[0x113]) > 6 || S8(r[0x115]) > 7 || S8(r[0x114]) > 6)
                r[0x11C] = 3;
            if (S8(r[0x117]) > 0)
                throw new NotSupportedException("a dual-class thief's second thief-skill pass is not ported `[?]`");
        }
    }

    private static void AddGains(byte[] r, CotabProgram ds, int dst, int cls, int from, int to, int k0, int k1)
    {
        for (int j = from; j <= to; j++)
            for (int k = k0; k <= k1; k++)
                r[dst + k] = (byte)(r[dst + k] + ds.At(CotabProgram.SlotGain + cls * 99 + j * 5 + k));
    }

    /// <summary>tpov_00fe:0686: the Wisdom bonus slots (rebuild: the cleric progression first).</summary>
    private static void RecalcClericBonus(byte[] r, CotabProgram ds, bool rebuild)
    {
        int eff = S8(r[0x109]) + S8(r[0x111]) * EarlierClassActive(r);
        if (eff <= 0)
            return;
        if (rebuild)
        {
            for (int k = 2; k <= 5; k++)
                r[0x12C + k] = 0;
            r[0x12D] = 1;
            AddGains(r, ds, 0x12C, 0, 2, eff, 1, 5);
        }
        int wis = r[0x15];
        foreach (var (thr, k) in new[] { (12, 1), (13, 1), (14, 2), (15, 2), (16, 3), (17, 4) })
            if (wis > thr && r[0x12C + k] != 0)
                r[0x12C + k]++;
    }

    /// <summary>tpov_00fe:000f.</summary>
    private static void RecalcSpellSlots(byte[] r, CotabProgram ds)
    {
        r.AsSpan(0x12D, 15).Clear();
        int eca = EarlierClassActive(r);
        bool Cleric(int m) => ds.At(CotabProgram.Spells + m * 16) == 0;
        for (int i = 0; i < 8; i++)
        {
            int old = S8(r[0x111 + i]);
            int lvl = eca != 0 && old != 0 ? old : S8(r[0x109 + i]);
            if (lvl <= 0)
                continue;
            if (i == 0)
            {
                r[0x12D]++;
                AddGains(r, ds, 0x12C, 0, 2, lvl, 1, 5);
                RecalcClericBonus(r, ds, false);
                for (int m = 1; m <= 100; m++)
                    if (Cleric(m) && r[0x12C + ds.S8(CotabProgram.Spells + m * 16 + 1)] != 0 && m != 36)
                        r[0x78 + m] = 1;
            }
            else if (i == 3 && lvl > 8)
            {
                AddGains(r, ds, 0x12C, 3, 9, lvl, 1, 5);
                for (int m = 1; m <= 100; m++)
                    if (Cleric(m) && r[0x12C + ds.S8(CotabProgram.Spells + m * 16 + 1)] != 0)
                        r[0x78 + m] = 1;
            }
            else if (i == 4 && lvl > 7)
            {
                for (int j = 8; j <= lvl; j++)
                {
                    for (int k = 1; k <= 3; k++)
                        r[0x131 + k] = (byte)(r[0x131 + k] + ds.At(CotabProgram.SlotGain + 4 * 99 + j * 5 + k));
                    for (int k = 4; k <= 5; k++)
                        r[0x136 + k - 3] = (byte)(r[0x136 + k - 3] + ds.At(CotabProgram.SlotGain + 4 * 99 + j * 5 + k));
                }
                for (int m = 1; m <= 100; m++)
                    if (ds.At(CotabProgram.Spells + m * 16) == 1)
                        r[0x78 + m] = 1;
            }
            else if (i == 5)
            {
                r[0x137]++;
                AddGains(r, ds, 0x136, 5, 2, lvl, 1, 5);
            }
        }
    }

    /// <summary>tpov_00fe:07fb (no items).</summary>
    private static void RecalcSaves(byte[] r, CotabProgram ds)
    {
        for (int i = 0; i < 5; i++)
        {
            r[0xDF + i] = 20;
            for (int j = 0; j < 8; j++)
            {
                int lvl = S8(r[0x109 + j]);
                if (lvl > 0)
                {
                    byte t = ds.At(CotabProgram.Saves + j * 60 + lvl * 5 + i);
                    if (t < r[0xDF + i])
                        r[0xDF + i] = t;
                }
            }
            int old7 = S8(r[0x118]);
            if (old7 < S8(r[0x110]))
            {
                byte t = ds.At(CotabProgram.Saves + 7 * 60 + old7 * 5 + i);
                if (t < r[0xDF + i])
                    r[0xDF + i] = t;
            }
            int con = r[0x19];
            if (i == 0 && S8(r[0x74]) is 1 or 5)
                r[0xDF] = (byte)(r[0xDF] + con switch { >= 4 and <= 6 => 1, >= 7 and <= 10 => 2, >= 11 and <= 13 => 3, >= 14 and <= 17 => 4, 18 => 5, _ => 0 });
            if (i == 0)
                r[0xDF] = (byte)(r[0xDF] + con switch { 19 or 20 => 1, 21 or 22 => 2, 23 or 24 => 3, 25 => 4, _ => 0 });
        }
    }

    /// <summary>tpov_00fe:0aea (no items); <paramref name="residue"/> is the never-set local (7 in the program).</summary>
    private static void RecalcThiefSkills(byte[] r, CotabProgram ds, int residue)
    {
        int eff = S8(r[0x10F]) + S8(r[0x117]) * EarlierClassActive(r);
        int race = S8(r[0x74]);
        for (int i = 1; i <= 8; i++)
        {
            int b = ds.At(CotabProgram.ThiefBase + eff * 8 + i);
            int radj = ds.S8(CotabProgram.ThiefRace + race * 8 + i);
            if (radj < 0 && b < Math.Abs(radj) + residue)
                r[0xE9 + i] = 0;
            else
            {
                int v = residue + b + radj;
                if (i < 6)
                    v += ds.S8(CotabProgram.ThiefDex + r[0x17] * 5 + i);
                r[0xE9 + i] = (byte)v;
            }
        }
    }
}

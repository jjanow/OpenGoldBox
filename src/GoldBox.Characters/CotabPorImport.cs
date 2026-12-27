using System.Buffers.Binary;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's own import of a Pool of Radiance character (party menu, Add, Pool; LoadChar
/// <c>tpov_00a1:22a0</c> in Pool mode, conversion <c>tpov_00a1:14b3</c>, then the item recalculation
/// <c>tpov_00ed:0c20</c> with no items and the class recalculation <c>tpov_00fe:03c6</c>), ported whole from
/// docs/re/cotab-por-import.md. Matched byte for byte against the files CotAB wrote in DOSBox-X
/// (tests/fixtures-private/cotab/por-import; the stale far pointers aside). The same two recalculations with items
/// are <see cref="RecalcLoad"/>, what every Curse load runs (fixtures swg/ and items2/).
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
        /// <summary>Skip the Strength slip's store and cap the exceptional percentage at the race's limit, as the
        /// slipped code was meant to (the program: off).</summary>
        public bool FixStrength { get; init; } = true;
        /// <summary>The thief skills' never-set bonus: 0 fixed, 7 as the program.</summary>
        public int ThiefResidue { get; init; }
        /// <summary>The icon order byte 0x143 the join gives (the first free slot), or null to leave 0.</summary>
        public int? IconOrder { get; init; }

        /// <summary>Gives a paladin or ranger made in PoR what Curse's own creation gives them (<see cref="KnightEffects"/>).</summary>
        public bool Knights { get; init; } = true;

        public static Options Faithful { get; } = new() { FixStrength = false, ThiefResidue = 7, Knights = false };
    }

    /// <summary>
    /// What Curse's creation gives a paladin (cures left 0x191 by the level, effect 8) and a ranger (effect 0x86), and its import
    /// from PoR leaves out, PoR having had no such characters: sets the record's byte and returns the effects missing from
    /// <paramref name="has"/>.
    /// </summary>
    public static IReadOnlyList<byte[]> KnightEffects(byte[] record, IEnumerable<byte[]> has)
    {
        var give = new List<byte[]>();
        void Give(byte id)
        {
            if (!has.Any(e => e[0] == id))
                give.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        }
        if (S8(record[0x10C]) > 0)
        {
            record[0x191] = Math.Max(record[0x191], (byte)((S8(record[0x10C]) - 1) / 5 + 1)); // as tpov_0064:28ef counts them
            Give(GoldBox.Core.Game.PorKnights.PaladinEffect);
        }
        if (S8(record[0x10D]) > 0)
            Give(GoldBox.Core.Game.PorKnights.CurseRangerEffect);
        return give;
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
        if (o.Knights)
            effects.AddRange(KnightEffects(c, effects));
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
        if (fixStrength && c[0x1C] > excMax)
        {
            // the fix does what the slip was meant to (creation's cap, tpov_00a7:192a): the percentage at the race's limit
            c[0x1C] = excMax;
            c[0x1D] = excMax;
        }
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

    // ---- the recalculations (LoadChar: tpov_00ed:0c20, then tpov_00fe:03c6) -----------------------------------------

    /// <summary>The Strength code of 4cb5:127f from current Str 0x11 and current exceptional Str 0x1C (null: the
    /// routine's unset result, (b) an uninitialised local; the callers take it as no bonus).</summary>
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

    internal static int CarryAllowance(int? code) => code switch
    {
        null => 0, >= 1 and <= 3 => -350, 4 or 5 => -250, 6 or 7 => -150, 12 or 13 => 100, 14 or 15 => 200, 16 => 350,
        >= 17 and <= 21 => 500 + 250 * (code.Value - 17), >= 22 and <= 26 => 2000 + 1000 * (code.Value - 22), 27 => 7500,
        >= 28 and <= 30 => 9000 + 3000 * (code.Value - 28), _ => 0,
    };

    /// <summary>tpov_00ed:11fd: the Dex missile (to-hit) adjustment of a weapon with flags bit 1.</summary>
    private static int DexMissile(int dex) => dex switch
    {
        < 3 => -4, <= 5 => dex - 6, >= 16 and <= 18 => dex - 15, 19 or 20 => 3, >= 21 and <= 23 => 4, 24 or 25 => 5, _ => 0,
    };

    /// <summary>tpov_00fe:13d1: 1 when tpov_00fe:1362 (a human's first non-zero current level among slots 0-6, else
    /// slot 7's; 0 for other races) is above the level at change 0xE6 (signed bytes).</summary>
    public static int EarlierClassActive(byte[] r)
    {
        int lvl = 0;
        if (S8(r[0x74]) == 7)
        {
            int k = 0;
            while (k < 7 && r[0x109 + k] == 0)
                k++;
            lvl = S8(r[0x109 + k]);
        }
        return lvl > S8(r[0xE6]) ? 1 : 0;
    }

    /// <summary>The special of the first readied item (in list order) with item byte 0x3E above 0x80 whose special
    /// (0x3E AND 0x7F) is one of <paramref name="want"/>; the program's loops stop at it. Null when none.</summary>
    private static int? Special(IReadOnlyList<byte[]> items, params int[] want)
    {
        foreach (var it in items)
            if (it[0x3E] > 0x80 && it[0x34] != 0 && want.Contains(it[0x3E] & 0x7F))
                return it[0x3E] & 0x7F;
        return null;
    }

    /// <summary>The 13 equipment slots tpov_00ed:0c20 builds (record +0x151, far pointers on disk), as item indices:
    /// for each readied item in list order, base slot 0–8 → that slot (a later item wins), base slot 9 → ring 1, else
    /// ring 2 when empty; type 0x49 → arrows (11), type 0x1C → bolts (12).</summary>
    public static int?[] Equipment(IReadOnlyList<byte[]> items, CotabProgram ds)
    {
        var eq = new int?[13];
        for (int n = 0; n < items.Count; n++)
        {
            var it = items[n];
            if (it[0x34] == 0)
                continue;
            int t = it[0x2E], slot = ds.Item(t, 0);
            if (slot < 9)
                eq[slot] = n;
            else if (slot == 9)
            {
                if (eq[9] is null)
                    eq[9] = n;
                else if (eq[10] is null)
                    eq[10] = n;
            }
            if (t == 0x49)
                eq[11] = n;
            if (t == 0x1C)
                eq[12] = n;
        }
        return eq;
    }

    /// <summary>tpov_00ed:0c20 with an empty item list.</summary>
    public static void RecalcStatsNoItems(byte[] r) => RecalcStats(r, [], null);

    /// <summary>
    /// tpov_00ed:0c20, the stat recalculation (with 4cb5:0023 weapon, :021e armour movement, :02a6 AC, :03c4
    /// encumbrance, :117b Dex AC, tpov_00ed:11fd Dex missile, :1317 / :13ba Str to-hit / damage, :1440 allowance):
    /// PoR's START 0x1758 on Curse's record, except that the Bag of Holding's free 5000 coins are gone (the flag that
    /// would enable them is never set). <paramref name="items"/>: the <c>.SWG</c> records in list order;
    /// <paramref name="ds"/> gives the base item table (needed when there are items). Returns the equipment slots.
    /// </summary>
    public static int?[] RecalcStats(byte[] r, IReadOnlyList<byte[]> items, CotabProgram? ds)
    {
        if (items.Count > 0 && ds?.BaseItems is null)
            throw new InvalidOperationException("the item recalculation needs Curse's ITEMS file (CotabProgram.BaseItems)");
        r.AsSpan(0x151, 0x185 - 0x151).Clear();
        r[0x14C] = 0;
        r[0x185] = 0;
        int weight = 0;
        foreach (var it in items)
        {
            r[0x14C]++;
            int w = it[0x37] | it[0x38] << 8;
            if (it[0x39] != 0)
                w = it[0x39] * w & 0xFFFF;
            weight = (weight + w) & 0xFFFF;
            if (it[0x34] != 0)
                r[0x185] = (byte)(r[0x185] + ds!.Item(it[0x2E], 1));
        }
        var eq = items.Count > 0 ? Equipment(items, ds!) : new int?[13];
        for (int k = 0; k < 7; k++)
            weight = (weight + BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(0xFB + 2 * k))) & 0xFFFF;
        for (int j = 0; j < 2; j++)
        {
            r[0x19E + j] = r[0x11E + j];
            r[0x1A0 + j] = r[0x120 + j];
            r[0x1A2 + j] = r[0x122 + j];
        }
        var f = new sbyte[5]; // Dex, shield, other items, ring, armour
        bool magic = false;
        r[0x186] = 0;
        r[0x19A] = r[0x124];
        r[0x1A5] = r[0xE4];
        r[0x199] = r[0x73];
        f[0] = (sbyte)DexAc(r[0x17]);
        var code = StrengthCode(r);
        int hit = r[0x125] != 0 ? StrToHit(code) : 0, dmg = r[0x125] != 0 ? StrDamage(code) : 0;
        if (eq[0] is not int wi)
        {
            r[0x199] = (byte)(r[0x199] + hit);
            r[0x1A2] = (byte)(r[0x1A2] + dmg);
        }
        else
        {
            var wpn = items[wi];
            int t = wpn[0x2E], flags = ds!.Item(t, 14);
            r[0x199] = r[0x73];
            if ((flags & 2) != 0)
                r[0x199] = (byte)(r[0x199] + DexMissile(r[0x17]));
            r[0x1A2] = ds.Item(t, 11);
            if ((flags & 4) != 0)
            {
                r[0x199] = (byte)(r[0x199] + hit);
                r[0x1A2] = (byte)(r[0x1A2] + dmg);
            }
            sbyte plus = S8(wpn[0x32]);
            if (flags > 0x7F && eq[12] is int b)
                plus = (sbyte)(plus + S8(items[b][0x32]));
            if ((flags & 1) != 0 && eq[11] is int a)
                plus = (sbyte)(plus + S8(items[a][0x32]));
            r[0x1A2] = (byte)(r[0x1A2] + plus);
            if (S8(r[0x74]) == 2 && (t is > 0x28 and < 0x2D || t == 0x25 || t == 0x24))
                plus++;
            r[0x199] = (byte)(r[0x199] + plus);
            r[0x19E] = ds.Item(t, 9);
            r[0x1A0] = ds.Item(t, 10);
        }
        foreach (var it in items)
        {
            if (it[0x34] == 0)
                continue;
            int t = it[0x2E], slot = ds!.Item(t, 0);
            sbyte plus = S8(it[0x32]);
            if (slot == 2) // 4cb5:021e
            {
                int w = it[0x37] | it[0x38] << 8;
                r[0x1A5] = w < 0x97 ? r[0xE4] : w <= 399 ? (byte)9 : (byte)6;
                if (plus != 0 && r[0x1A5] < 10)
                    r[0x1A5] += 3;
            }
            int ac = ds.Item(t, 6); // 4cb5:02a6
            if (ac <= 0x7F)
                continue;
            ac &= 0x7F;
            if (slot == 1)
                f[1] = (sbyte)(ac + plus);
            else if (ac == 0)
            {
                if (slot == 9)
                {
                    if (f[3] < plus)
                        f[3] = plus;
                }
                else
                    f[2] = (sbyte)(f[2] + plus);
                r[0x186] = (byte)(r[0x186] + it[0x33]);
            }
            else if (f[4] < ac + plus)
            {
                f[4] = (sbyte)(ac + plus);
                if (plus > 0 && slot == 2)
                    magic = true;
            }
        }
        if (magic)
            f[3] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(0x187), (ushort)weight);
        int excess = (short)(weight - CarryAllowance(code)); // 4cb5:03c4
        if (excess < 0)
            excess = 0;
        int cap = excess <= 0x200 ? r[0x1A5] : excess <= 0x300 ? 9 : excess <= 0x400 ? 6 : 3;
        if (cap < r[0x1A5])
            r[0x1A5] = (byte)cap;
        if (f[4] < r[0x19A])
            f[4] = (sbyte)r[0x19A];
        r[0x19A] = (byte)(f[0] + f[1] + f[2] + f[3] + f[4]);
        r[0x19B] = (byte)(f[4] + f[2] + f[3] - 2);
        int fighter = S8(r[0x10B]), oldFighter = S8(r[0x113]);
        int eca = EarlierClassActive(r);
        if ((fighter < 1 && (oldFighter < 1 || eca == 0)) || S8(r[0x74]) < 1)
            r[0xDD] = 1;
        else
            r[0xDD] = (byte)(fighter + oldFighter * eca);
        return eq;
    }

    /// <summary>tpov_00fe:03c6 with no items.</summary>
    public static void RecalcClassStats(byte[] r, CotabProgram ds, int thiefResidue) =>
        RecalcClassStats(r, ds, thiefResidue, [], new int?[13]);

    /// <summary>
    /// tpov_00fe:03c6, the class recalculation. With items (<paramref name="eq"/> from <see cref="RecalcStats"/>): a
    /// readied item in an equipment slot whose class mask (base byte 13) misses the usability 0x12B and that is not
    /// cursed is unreadied (item 0x34 := 0, after the stats counted it); special 0x81 doubles the magic-user slots;
    /// specials 6, 0xB and 2 change the saves and thief skills. A former thief (old level 0x117 &gt; 0, earlier class
    /// active) gets a second pass of the thief-skill routine: the same computation again (its stale bonus is the first
    /// pass's last value, or 7 when the first pass did not run), so the same bytes.
    /// </summary>
    public static void RecalcClassStats(byte[] r, CotabProgram ds, int thiefResidue, IReadOnlyList<byte[]> items, int?[] eq,
        bool fixSkillBonus = false)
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
        RecalcSpellSlots(r, ds, items);
        RecalcSaves(r, ds, items);
        if (S8(r[0x10F]) > 0)
            RecalcThiefSkills(r, ds, thiefResidue, items, fixSkillBonus);
        r[0x12B] = 0;
        for (int i = 0; i < 8; i++)
        {
            int old = S8(r[0x111 + i]);
            if (S8(r[0x109 + i]) > 0 || (old > 0 && old < S8(r[0xE5])))
                r[0x12B] = (byte)(r[0x12B] + ds.At(CotabProgram.ClassItemMask + i));
        }
        foreach (var n in eq)
            if (n is int k && (ds.Item(items[k][0x2E], 13) & r[0x12B]) == 0 && items[k][0x36] == 0)
                items[k][0x34] = 0;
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
                RecalcThiefSkills(r, ds, thiefResidue, items, fixSkillBonus);
        }
    }

    /// <summary>
    /// The original bugs of the load recalculation the character manager fixes (docs/re/original-bugs.md):
    /// <see cref="ThiefResidue"/> the thief skills' stale bonus (program 7, fixed 0); <see cref="SkillBonus"/> a
    /// special-0xB item's skill-2 bonus left in the local for skills 3-8 (fixed: those get the plain bonus);
    /// <see cref="StatsAfterUnready"/> the stats counting items the same load unreadies (fixed: both routines run
    /// again after an unready, so a load of the saved file changes nothing).
    /// </summary>
    public sealed record LoadFixes(int ThiefResidue, bool SkillBonus, bool StatsAfterUnready)
    {
        public static LoadFixes Faithful { get; } = new(7, false, false);
        public static LoadFixes Fixed { get; } = new(0, true, true);
    }

    /// <summary>
    /// The recalculation Curse's LoadChar runs on every load (tpov_00ed:0c20, then tpov_00fe:03c6): the record and
    /// copies of the items, as the program writes them back on the next save (stale pointers aside).
    /// </summary>
    public static NativeCharacter RecalcLoad(NativeCharacter c, CotabProgram ds, int thiefResidue) =>
        RecalcLoad(c, ds, LoadFixes.Faithful with { ThiefResidue = thiefResidue });

    /// <summary>The load recalculation with the given fixes (<see cref="LoadFixes.Faithful"/> = the program).</summary>
    public static NativeCharacter RecalcLoad(NativeCharacter c, CotabProgram ds, LoadFixes fixes)
    {
        var r = c.Record.ToArray();
        var items = c.Items.Select(i => i.ToArray()).ToList();
        RecalcLoad(r, items, ds, fixes);
        return new NativeCharacter(r, items, c.Effects);
    }

    /// <summary>
    /// <see cref="RecalcLoad(NativeCharacter, CotabProgram, LoadFixes)"/> in place on a record and its items (the
    /// game host's save loader). <paramref name="npcPass"/>: also the second <c>tpov_00fe:03c6</c> that
    /// <c>tpov_00a1:360a</c> runs on a joining record whose 0xF7 is ≥ 0x80, with the equipment the last
    /// <c>tpov_00ed:0c20</c> built (the pointers 0x151–0x184 it set).
    /// </summary>
    public static void RecalcLoad(byte[] r, IReadOnlyList<byte[]> items, CotabProgram ds, LoadFixes fixes, bool npcPass = false)
    {
        var readied = items.Select(i => i[0x34]).ToArray();
        var eq = RecalcStats(r, items, ds);
        RecalcClassStats(r, ds, fixes.ThiefResidue, items, eq, fixes.SkillBonus);
        if (fixes.StatsAfterUnready && items.Where((it, i) => it[0x34] != readied[i]).Any())
        {
            // the unreadied items no longer count: the same two routines again (they unready nothing more)
            eq = RecalcStats(r, items, ds);
            RecalcClassStats(r, ds, fixes.ThiefResidue, items, eq, fixes.SkillBonus);
        }
        if (npcPass && r[0xF7] > 0x7F)
            RecalcClassStats(r, ds, fixes.ThiefResidue, items, eq, fixes.SkillBonus);
    }

    private static void AddGains(byte[] r, CotabProgram ds, int dst, int cls, int from, int to, int k0, int k1)
    {
        for (int j = from; j <= to; j++)
            for (int k = k0; k <= k1; k++)
                r[dst + k] = (byte)(r[dst + k] + ds.At(CotabProgram.SlotGain + cls * 99 + j * 5 + k));
    }

    /// <summary>tpov_00fe:0686: the Wisdom bonus slots (rebuild: the cleric progression first).</summary>
    internal static void RecalcClericBonus(byte[] r, CotabProgram ds, bool rebuild)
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

    /// <summary>tpov_00fe:000f. Each readied item with special exactly 0x81 doubles magic-user slots 1–3.</summary>
    private static void RecalcSpellSlots(byte[] r, CotabProgram ds, IReadOnlyList<byte[]> items)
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
        foreach (var it in items)
            if (it[0x3E] == 0x81 && it[0x34] != 0)
                for (int k = 1; k <= 3; k++)
                    r[0x136 + k] = (byte)(r[0x136 + k] * 2);
    }

    /// <summary>tpov_00fe:07fb. A readied item with special 6 gives the dwarf/halfling Constitution bonus on save 0.</summary>
    internal static void RecalcSaves(byte[] r, CotabProgram ds, IReadOnlyList<byte[]> items)
    {
        bool conItem = Special(items, 6) is not null;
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
            if (ds.IsGateway && EarlierClassActive(r) != 0) // tpov_010f:0808: an active earlier class saves too
                for (int j = 0; j < 8; j++)
                    if (r[0x111 + j] != 0)
                        r[0xDF + i] = Math.Min(r[0xDF + i], ds.At(CotabProgram.Saves + j * 60 + S8(r[0x111 + j]) * 5 + i));
            int old7 = S8(r[0x118]);
            if (!ds.IsGateway && old7 < S8(r[0x110]))
            {
                byte t = ds.At(CotabProgram.Saves + 7 * 60 + old7 * 5 + i);
                if (t < r[0xDF + i])
                    r[0xDF + i] = t;
            }
            int con = r[0x19];
            if (i == 0 && (S8(r[0x74]) is 1 or 5 || conItem))
                r[0xDF] = (byte)(r[0xDF] + con switch { >= 4 and <= 6 => 1, >= 7 and <= 10 => 2, >= 11 and <= 13 => 3, >= 14 and <= 17 => 4, 18 => 5, _ => 0 });
            if (i == 0)
                r[0xDF] = (byte)(r[0xDF] + con switch { 19 or 20 => 1, 21 or 22 => 2, 23 or 24 => 3, 25 => 4, _ => 0 });
        }
    }

    /// <summary>
    /// tpov_00fe:0aea. <paramref name="residue"/>: the bonus local [bp-2], which only a readied special-0xB item sets;
    /// otherwise it holds what the caller's frame left there (7 on the class recalculation, the saving-throw
    /// routine's last loop counter). The first readied item with special 0xB or 2 decides: 0xB raises the level used
    /// for skill 1 to 5 and for skill 2 to 7 (bonus 0), or gives bonus 5 when the level is that high already, and
    /// skill 2's bonus stays for skills 3–8; 2 raises a level below 4 to 4, or else adds 10 to every skill.
    /// </summary>
    internal static void RecalcThiefSkills(byte[] r, CotabProgram ds, int residue, IReadOnlyList<byte[]> items,
        bool fixSkillBonus = false)
    {
        var sp = Special(items, 0xB, 2);
        bool s0b = sp == 0xB, s02 = sp == 2;
        int level = (sbyte)(S8(r[0x10F]) + S8(r[0x117]) * EarlierClassActive(r));
        if (level < 4 && s02)
        {
            level = 4;
            s02 = false;
        }
        int race = S8(r[0x74]);
        int bonus = residue;
        for (int i = 1; i <= 8; i++)
        {
            int lv = level;
            if (s0b && i is 1 or 2)
            {
                int min = i == 1 ? 5 : 7;
                if (level < min)
                    (lv, bonus) = (min, 0);
                else
                    bonus = 5;
            }
            else if (s0b && fixSkillBonus)
                bonus = residue; // fixed: skills 3-8 do not keep skill 2's bonus
            int b = ds.At(CotabProgram.ThiefBase + lv * 8 + i);
            int radj = ds.S8(CotabProgram.ThiefRace + race * 8 + i);
            if (radj < 0 && b < Math.Abs(radj) + bonus)
                r[0xE9 + i] = 0;
            else
            {
                int v = bonus + b + radj;
                if (i < 6)
                    v += ds.ThiefDexAdjustment(r[0x17], i);
                r[0xE9 + i] = (byte)v;
            }
            if (s02)
                r[0xE9 + i] = (byte)(r[0xE9 + i] + 10);
        }
    }
}

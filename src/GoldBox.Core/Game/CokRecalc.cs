using System.Runtime.CompilerServices;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's two record recalculations, ported whole from GAME.OVR (docs/re/cok-rules.md "The
/// recalculations"): the stat recalculation <c>tpov_00e6:0d20</c> (<see cref="Stat"/>) and the class recalculation
/// <c>tpov_00f7:0433</c> (<see cref="Class"/>, with its callees <c>:000f</c> slots, <c>:0722</c> cleric Wisdom,
/// <c>:08a6</c> saves, <c>:0b9f</c> thief skills). They are SotSB's <c>tpov_0151:2141</c> / <c>tpov_0164:0366</c>
/// (<see cref="SotsbRecalc"/>) on CoK's 409-byte record with CoK's own steps: eight classes (cleric 0, knight 7, ranger
/// 4, mage 5), the race weapon bonuses, the encumbrance cap <c>:03e6</c>, the deity / order / robe slot rows.
/// Confirmed against the program under emulation (<c>tools/scripts/cok_recalc_oracle.py</c>, CokRecalcTests). The
/// tables are read from the program's data segment (<see cref="Segment"/>: GAME.OVR's DS with the <c>ITEMS</c> table
/// at DS:5886).
/// </summary>
public sealed class CokRecalc
{
    /// <summary>DS offsets of the tables the routines read.</summary>
    public const int Thac0 = 0x3882, ClassItemBits = 0x38EA, ThiefBase = 0x3908, ThiefRace = 0x3970,
        ThiefDex = 0x397B, SlotGain = 0x3C8E, RangerGain = 0x3EE0, Saves = 0x4056, SavesSecond = 0x41FA,
        KnownSpells = 0x4230, Spells = 0x31B3, ItemTable = 0x5886, ItemTableSize = 0x800;

    /// <summary>CoK's arrow and bolt types (equipment slots 11 and 12), SotSB's.</summary>
    public const byte ArrowType = 0x1E, BoltType = 0x0C;

    /// <summary>The bonus <c>tpov_00f7:0b9f</c> adds to every thief skill when no item of kind 0x0B is readied: an
    /// uninitialised stack word in the program (rule (b) residue, docs/re/original-bugs.md "CoK thief skills read a
    /// stray bonus"); 0 by default, the oracle's value set by the tests.</summary>
    public byte ThiefResidue { get; init; }

    /// <summary>True: an item of kind 0x0B's +5 stays in the routine's local for skills 3..8 too, as the program does.
    /// False (the default): it applies to the first two skills only (Curse's fixed bug "Thief-skill bonus of a
    /// special item", docs/re/original-bugs.md). The oracle tests run with true.</summary>
    public bool FaithfulSpecialBonus { get; init; }

    /// <summary>True: the thief race adjustment reads row rec 0x5A of DS:3970 as the program does, though that table
    /// holds Curse's rows (dwarf, elf, gnome, half-elf, halfling, half-orc, human) while CoK's races 0..6 are
    /// Silvanesti, Qualinesti, half-elf, mountain dwarf, hill dwarf, kender, human (the race names DS:1140): a
    /// Silvanesti thief gets the dwarf's adjustments, a kender the half-orc's. False (the default): each CoK race reads
    /// its Curse row (<see cref="ThiefRaceRow"/>; docs/re/original-bugs.md "CoK thief race rows"). The oracle tests run
    /// with true.</summary>
    public bool FaithfulThiefRaceRows { get; init; }

    /// <summary>The row of DS:3970 (Curse's race order) for CoK race 0..6: both elves the elf (1), half-elf the
    /// half-elf (3), both dwarves the dwarf (0), kender the halfling (4), human the human (6, all 0).</summary>
    private static readonly sbyte[] CurseThiefRow = [1, 1, 3, 0, 0, 4, 6];

    /// <summary>The DS:3970 row the fixed thief skills read for <paramref name="race"/> (rec 0x5A, signed): the matching
    /// Curse row for races 0..6; any other value (7 Monster, garbage) is read as the program does `[?]` (no matching
    /// row exists).</summary>
    public static int ThiefRaceRow(sbyte race) => race is >= 0 and <= 6 ? CurseThiefRow[race] : race;

    private readonly byte[] _ds = new byte[0x10000];
    private readonly ConditionalWeakTable<EclCharacter, byte[]?[]> _equipment = new();

    /// <summary>The data segment (64 KB; <paramref name="ds"/> copied from offset 0, the rest zero).</summary>
    public CokRecalc(ReadOnlySpan<byte> ds) => ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);

    /// <summary>The segment: <paramref name="programDs"/> (the program's DS from offset 0) with
    /// <paramref name="itemTable"/> (the <c>ITEMS</c> file's 2048 bytes after its header) at DS:5886.</summary>
    public static CokRecalc Segment(ReadOnlySpan<byte> programDs, BaseItemTable itemTable)
    {
        var ds = new byte[0x10000];
        programDs[..Math.Min(programDs.Length, ds.Length)].CopyTo(ds);
        for (int t = 0; t < BaseItemTable.Count; t++)
            for (int k = 0; k < BaseItemTable.EntrySize; k++)
                ds[ItemTable + t * 16 + k] = itemTable[t, k];
        return new CokRecalc(ds);
    }

    /// <summary>DS:483C as the last <see cref="Stat"/> left it: the summed weight of the readied items.</summary>
    public ushort ReadiedWeight { get; private set; }

    /// <summary>The equipment pointers (record 0x147 + 4k, k = 0..12) the last <see cref="Stat"/> set.</summary>
    public byte[]?[] Equipment(EclCharacter c) => _equipment.TryGetValue(c, out var eq) ? eq : new byte[]?[13];

    private byte D(int off) => _ds[off & 0xFFFF];
    private byte Item(int type, int k) => _ds[ItemTable + type * 16 + k];
    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>Wires both routines into <paramref name="vm"/> (<see cref="EclVm.CokStatRecalc"/>,
    /// <see cref="EclVm.CokClassRecalc"/>); a record that is not CoK's 409 bytes is left with a diagnostic.</summary>
    public void Attach(EclVm vm)
    {
        bool Cok(EclCharacter c, string routine)
        {
            if (c.Record.Length == 0x199)
                return true;
            vm.Diagnostics.Add($"(b) not a CoK record: {routine} skipped: {c.Name} has a {c.Record.Length}-byte record, not CoK's 409");
            return false;
        }
        vm.CokStatRecalc = c =>
        {
            if (Cok(c, "tpov_00e6:0d20"))
                Stat(c);
        };
        vm.CokClassRecalc = c =>
        {
            if (Cok(c, "tpov_00f7:0433"))
                Class(c);
        };
    }

    /// <summary><see cref="Stat"/> then <see cref="Class"/> (LoadChar's pair). Not for a fight, which runs
    /// <see cref="Stat"/> alone (<see cref="FightKit.Recalculate"/>).</summary>
    public void Load(EclCharacter c)
    {
        Stat(c);
        Class(c);
    }

    /// <summary>
    /// <c>tpov_00e6:0d20</c>: the 13 equipment pointers rebuilt (as SotSB's), 0x142 the item count, 0x17B the hands,
    /// the word 0x17D the weight (items, then the coin words 0xED..0xF7: the first coin word 0xEB is not counted),
    /// DS:483C the readied weight; 0x191..0x196 from 0x10D..0x112; THAC0 0x18C from 0x59, AC 0x18D from 0x113,
    /// movement 0x198 from 0xD5; the Strength bonuses without a weapon (flag 0x114), the weapon <c>:0023</c>, per readied
    /// item the armour movement <c>:0240</c> and AC <c>:02c8</c>, the encumbrance <c>:03e6</c>, AC 0x18D the sum of the
    /// five parts, 0x18E = armour + other + ring − 2, and the attack level 0xCE.
    /// </summary>
    public void Stat(EclCharacter c)
    {
        var r = c.Record;
        var eq = new byte[]?[13];
        r[0x142] = 0;
        r[0x17B] = 0;
        ushort total = 0, readied = 0;
        foreach (var it in c.Items)
        {
            r[0x142]++;
            ushort w = (ushort)(it[0x37] | it[0x38] << 8);
            if (it[0x39] != 0)
                w = (ushort)(it[0x39] * w);
            total += w;
            if (it[0x34] == 0)
                continue;
            readied += w;
            byte slot = Item(it[0x2E], 0);
            if (slot < 9)
                eq[slot] = it;
            else if (slot == 9)
            {
                if (eq[9] is null)
                    eq[9] = it;
                else if (eq[10] is null)
                    eq[10] = it;
            }
            if (it[0x2E] == ArrowType)
                eq[11] = it;
            if (it[0x2E] == BoltType)
                eq[12] = it;
            r[0x17B] = (byte)(r[0x17B] + Item(it[0x2E], 1));
        }
        ReadiedWeight = readied;
        _equipment.AddOrUpdate(c, eq);
        for (int k = 1; k < 7; k++)
            total += (ushort)(r[0xEB + 2 * k] | r[0xEC + 2 * k] << 8);
        c.SetWord(0x17D, total);
        for (int j = 1; j <= 2; j++)
        {
            r[0x190 + j] = r[0x10C + j];
            r[0x192 + j] = r[0x10E + j];
            r[0x194 + j] = r[0x110 + j];
        }
        var f = new sbyte[5]; // Dex, shield, other items, ring, armour
        bool magic = false;
        r[0x17C] = 0;
        r[0x18D] = r[0x113];
        r[0x198] = r[0xD5];
        r[0x18C] = r[0x59];
        f[0] = SotsbRecalc.DexAc(r[0x17]);
        if (eq[0] is null)
        {
            r[0x18C] = (byte)(r[0x18C] + StrHit(c));
            r[0x195] = (byte)(r[0x195] + StrDamage(c));
        }
        Weapon(c, eq);
        foreach (var it in c.Items)
            if (it[0x34] != 0)
            {
                ArmourMove(r, it);
                Armour(r, it, f, ref magic);
            }
        if (magic)
            f[3] = 0;
        Encumbrance(c);
        if (f[4] < r[0x18D])
            f[4] = (sbyte)r[0x18D];
        r[0x18D] = (byte)(f[0] + f[1] + f[2] + f[3] + f[4]);
        r[0x18E] = (byte)(f[4] + f[2] + f[3] - 2);
        if ((S(r[0xFB]) < 1 && (S(r[0x103]) < 1 || !SecondClassActive(r)) && S(r[0x100]) < 1 && S(r[0xFD]) < 1)
            || S(r[0x5A]) > 6)
            r[0xCE] = 1;
        else
        {
            r[0xCE] = r[0xFB];
            if (r[0xCE] < r[0x100])
                r[0xCE] = r[0x100];
            if (r[0xCE] < r[0xFD])
                r[0xCE] = r[0xFD];
        }
    }

    /// <summary><c>tpov_00e6:0023</c>: the readied weapon (SotSB's <c>tpov_0151:0000</c> on CoK's offsets); the
    /// to-hit +1 for types 0x12, 0x13, 0x16..0x1A only for races 0 and 1, and +2 for race 5 with type 0x43.</summary>
    private void Weapon(EclCharacter c, byte[]?[] eq)
    {
        if (eq[0] is not { } w)
            return;
        var r = c.Record;
        int t = w[0x2E];
        byte flags = Item(t, 14);
        r[0x18C] = r[0x59];
        if ((flags & 2) != 0)
            r[0x18C] = (byte)(r[0x18C] + SotsbRecalc.DexMissile(r[0x17]));
        r[0x195] = Item(t, 11);
        if ((flags & 4) != 0)
        {
            r[0x18C] = (byte)(r[0x18C] + StrHit(c));
            r[0x195] = (byte)(r[0x195] + StrDamage(c));
        }
        byte plus = w[0x32];
        if (flags > 0x7F && eq[12] is { } bolt)
            plus = (byte)(plus + bolt[0x32]);
        if ((flags & 1) != 0 && eq[11] is { } arrow)
            plus = (byte)(plus + arrow[0x32]);
        r[0x195] = (byte)(r[0x195] + plus);
        if (r[0x5A] is 0 or 1 && t is > 0x15 and < 0x1B or 0x13 or 0x12)
            plus++;
        if (r[0x5A] == 5 && t == 0x43)
            plus += 2;
        r[0x18C] = (byte)(r[0x18C] + plus);
        r[0x191] = Item(t, 9);
        r[0x193] = Item(t, 10);
    }

    /// <summary><c>tpov_00e6:0240</c>: body armour (slot 2) sets the movement 0x198 by its weight (below 0x97 → the
    /// base 0xD5, up to 399 → 9, heavier → 6), + 3 for a magic one below 10.</summary>
    private void ArmourMove(byte[] r, byte[] it)
    {
        if (Item(it[0x2E], 0) != 2)
            return;
        int w = it[0x37] | it[0x38] << 8;
        r[0x198] = w < 0x97 ? r[0xD5] : w <= 399 ? (byte)9 : (byte)6;
        if (it[0x32] != 0 && r[0x198] < 10)
            r[0x198] += 3;
    }

    /// <summary><c>tpov_00e6:02c8</c>: SotSB's <c>tpov_0151:0278</c> (the AC parts; 0x17C + the item's +0x33).</summary>
    private void Armour(byte[] r, byte[] it, sbyte[] f, ref bool magic)
    {
        int t = it[0x2E];
        byte ac = Item(t, 6);
        if (ac <= 0x7F)
            return;
        ac &= 0x7F;
        byte slot = Item(t, 0);
        sbyte plus = S(it[0x32]);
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
            r[0x17C] = (byte)(r[0x17C] + it[0x33]);
        }
        else if (f[4] < ac + plus)
        {
            f[4] = (sbyte)(ac + plus);
            if (plus > 0 && slot == 2)
                magic = true;
        }
    }

    /// <summary><c>tpov_00e6:03e6</c>: the weight 0x17D over the Strength allowance (<c>:153b</c>,
    /// <see cref="Carrying.AllowanceForCode"/>) caps the movement: up to 0x200 → none, 0x300 → 9, 0x400 → 6, more → 3.</summary>
    private static void Encumbrance(EclCharacter c)
    {
        var r = c.Record;
        int excess = Math.Max((short)0, (short)((short)(r[0x17D] | r[0x17E] << 8) - Carrying.AllowanceForCode(Code(c)))); // 16-bit signed
        int cap = excess <= 0x200 ? r[0x198] : excess <= 0x300 ? 9 : excess <= 0x400 ? 6 : 3;
        if (cap < r[0x198])
            r[0x198] = (byte)cap;
    }

    /// <summary>The strength code (<see cref="Carrying.StrengthCode"/>; the stray stack byte for an undefined one:
    /// rule (b) residue, 0 here [?]).</summary>
    private static int Code(EclCharacter c) => Carrying.StrengthCode(c) ?? 0;

    /// <summary>The to-hit bonus of Strength (SotSB's table), 0 unless 0x114 ≠ 0.</summary>
    public static sbyte StrHit(EclCharacter c)
    {
        if (c[0x114] == 0)
            return 0;
        return Code(c) switch
        {
            >= 1 and <= 3 => -3,
            4 or 5 => -2,
            6 or 7 => -1,
            >= 0x11 and <= 0x13 => 1,
            >= 0x14 and <= 0x16 => 2,
            >= 0x17 and <= 0x19 => 3,
            0x1A or 0x1B => 4,
            var k and >= 0x1C and <= 0x1E => (sbyte)(k - 0x17),
            _ => 0,
        };
    }

    /// <summary>The damage bonus of Strength (SotSB's table), 0 unless 0x114 ≠ 0.</summary>
    public static sbyte StrDamage(EclCharacter c)
    {
        if (c[0x114] == 0)
            return 0;
        return Code(c) switch
        {
            1 or 2 => -2,
            >= 3 and <= 5 => -1,
            0x10 => 1,
            var k and >= 0x11 and <= 0x13 => (sbyte)(k - 0x10),
            var k and >= 0x14 and <= 0x1D => (sbyte)(k - 0x11),
            0x1E => 14,
            _ => 0,
        };
    }

    /// <summary><c>tpov_00f7:0efb</c>: the second class counts (0xD7 below <c>:0eab</c>: for race 6 the first
    /// non-zero level of 0xF9.. (at most 7 tested, else 0x100's), else 0).</summary>
    public static bool SecondClassActive(byte[] r)
    {
        sbyte v = 0;
        if (r[0x5A] == 6)
        {
            int i = 0;
            while (i < 7 && r[0xF9 + i] == 0)
                i++;
            v = S(r[0xF9 + i]);
        }
        return S(r[0xD7]) < v;
    }

    /// <summary>
    /// <c>tpov_00f7:0433</c>: THAC0 0x59 the best of the class rows (DS:3882 + 13k + level), the level 0xD6 (the
    /// highest, not reset first), the attacks 0x10B = 3 (cleric 2 above 6, ranger 4 above 7, knight 7 above 6), +1
    /// THAC0 for deity 6 with race 3 or 4 or deity 3; the slots <c>:000f</c>, saves <c>:08a6</c>, thief skills
    /// <c>:0b9f</c>; the class item mask 0x11A (DS:38EA) and the unready of readied items no class can use (not
    /// cursed); the second class's steps when it counts.
    /// </summary>
    public void Class(EclCharacter c)
    {
        var r = c.Record;
        r[0x59] = 0;
        for (int k = 0; k < 8; k++)
        {
            sbyte lvl = S(r[0xF9 + k]);
            byte th = D(Thac0 + 13 * k + lvl);
            if (r[0x59] < th)
                r[0x59] = th;
            if (S(r[0xD6]) < lvl)
                r[0xD6] = (byte)lvl;
            if ((k == 2 && lvl > 6) || (k == 4 && lvl > 7) || (k == 7 && lvl > 6))
                r[0x10B] = 3;
        }
        if ((r[0x5D] == 6 && r[0x5A] is 3 or 4) || r[0x5D] == 3)
            r[0x59]++;
        Slots(c);
        SavesOf(c);
        if (S(r[0xFF]) > 0)
            ThiefSkills(c);
        r[0x11A] = 0;
        for (int k = 0; k < 8; k++)
        {
            sbyte old = S(r[0x101 + k]);
            if (S(r[0xF9 + k]) > 0 || (old > 0 && old < S(r[0xD6])))
                r[0x11A] = (byte)(r[0x11A] + D(ClassItemBits + k));
        }
        foreach (var it in Equipment(c))
            if (it is not null && (Item(it[0x2E], 13) & r[0x11A]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
        if (!SecondClassActive(r))
            return;
        for (int k = 0; k < 8; k++)
        {
            sbyte lvl = S(r[0x101 + k]);
            if (((k == 2 || k == 7) && lvl > 6) || (k == 4 && lvl > 7))
                r[0x10B] = 3;
            byte th = D(Thac0 + 13 * k + lvl);
            if (r[0x59] < th)
                r[0x59] = th;
        }
        if (S(r[0x103]) > 6 || S(r[0x105]) > 7 || S(r[0x108]) > 6)
            r[0x10B] = 3;
        if (S(r[0x107]) > 0)
            ThiefSkills(c);
    }

    private void Gain(byte[] r, int at, int row, int from, sbyte to, int m0, int m1, int table = SlotGain)
    {
        for (int j = from; j <= to; j++)
            for (int m = m0; m <= m1; m++)
                r[at + m] = (byte)(r[at + m] + D(table + 99 * row + 5 * j + m));
    }

    private void Known(byte[] r)
    {
        for (int m = 1; m <= 4; m++)
        {
            if (r[0x11B + m] == 0)
                continue;
            for (int idx = 1; idx <= 10; idx++)
            {
                byte v = D(KnownSpells + 10 * m + idx);
                if (v == 0)
                    break;
                r[0x62 + v] = 1;
            }
        }
    }

    /// <summary><c>tpov_00f7:000f</c>: the spell slots 0x11C..0x12F rebuilt: cleric (DS:3C8E row by deity, then
    /// <c>:0722</c>), knight above 5 (row 4 / 5 by order, none for order 1), ranger above 7 (DS:3EE0) and mage (row 7 / 8
    /// by robe); the known clerical spells by slot level (DS:4230), the ranger's all spells of table kind 1; items of
    /// kind 0x81 readied double the mage's first three slots.</summary>
    private void Slots(EclCharacter c)
    {
        var r = c.Record;
        Array.Clear(r, 0x11C, 0x14);
        for (int k = 0; k < 8; k++)
        {
            sbyte lvl = S(r[0xF9 + k]);
            if (lvl <= 0)
                continue;
            switch (k)
            {
                case 0:
                    r[0x11C]++;
                    if (lvl > 1)
                        Gain(r, 0x11B, S(r[0x5D]) > 4 ? 1 : 0, 2, lvl, 1, 5);
                    ClericWisdom(r);
                    Known(r);
                    break;
                case 7:
                    if (lvl > 5 && r[0x5C] != 1)
                    {
                        Gain(r, 0x11B, r[0x5C] == 2 ? 4 : 5, 6, lvl, 1, 5);
                        Known(r);
                    }
                    break;
                case 4:
                    if (lvl > 7)
                    {
                        for (int j = 8; j <= lvl; j++)
                        {
                            for (int m = 1; m <= 3; m++)
                                r[0x120 + m] = (byte)(r[0x120 + m] + D(RangerGain + 5 * j + m));
                            for (int m = 4; m <= 5; m++)
                                r[0x12A + m - 3] = (byte)(r[0x12A + m - 3] + D(RangerGain + 5 * j + m));
                        }
                        for (int id = 1; id <= 100; id++)
                            if (D(Spells + 16 * id) == 1)
                                r[0x62 + id] = 1;
                    }
                    break;
                case 5:
                    r[0x12B]++;
                    if (lvl > 1)
                        Gain(r, 0x12A, r[0x5E] == 1 ? 7 : 8, 2, lvl, 1, 5);
                    break;
            }
        }
        foreach (var it in c.Items)
            if (it[0x3E] == 0x81 && it[0x34] != 0)
                for (int m = 1; m <= 3; m++)
                    r[0x12A + m] = (byte)(r[0x12A + m] * 2);
    }

    /// <summary><c>tpov_00f7:0722</c>: the cleric's slots again from the deity row, then Wisdom's bonus slots.</summary>
    public void ClericWisdom(byte[] r)
    {
        sbyte lvl = S(r[0xF9]);
        if (lvl <= 0)
            return;
        int hi = S(r[0x5D]) > 4 ? 1 : 0; // signed
        for (int m = 2; m <= 5; m++)
            r[0x11B + m] = 0;
        r[0x11C] = (byte)(hi == 1 ? 2 : 1);
        if (lvl > 1)
            Gain(r, 0x11B, hi, 2, lvl, 1, 5);
        byte wis = r[0x15];
        (int Above, int Slot)[] steps = [(12, 0x11C), (13, 0x11C), (14, 0x11D), (15, 0x11D), (16, 0x11E), (17, 0x11F)];
        foreach (var (above, slot) in steps)
            if (wis > above && r[slot] != 0) // only a level the cleric already has
                r[slot]++;
    }

    /// <summary><c>tpov_00f7:08a6</c>: the five saves 0xD0..0xD4 the best (lowest) of the class rows (DS:4056 + 60k +
    /// 5·level), the knight's old row (DS:41FA) when 0x108 is below 0x100, and the Constitution bonus on the first
    /// (races 3..5 or a readied item of kind 6).</summary>
    public void SavesOf(EclCharacter c)
    {
        var r = c.Record;
        bool con6 = false;
        foreach (var it in c.Items)
            if (it[0x34] != 0 && it[0x3E] > 0x80 && (it[0x3E] & 0x7F) == 6)
            {
                con6 = true;
                break;
            }
        for (int i = 0; i < 5; i++)
        {
            r[0xD0 + i] = 20;
            for (int k = 0; k < 8; k++)
            {
                sbyte lvl = S(r[0xF9 + k]);
                if (lvl > 0)
                    r[0xD0 + i] = Math.Min(r[0xD0 + i], D(Saves + 60 * k + 5 * lvl + i));
            }
            if (S(r[0x108]) < S(r[0x100]))
                r[0xD0 + i] = Math.Min(r[0xD0 + i], D(SavesSecond + 5 * S(r[0x108]) + i));
            if (i != 0)
                continue;
            byte con = r[0x19];
            if (r[0x5A] is 3 or 4 or 5 || con6)
                r[0xD0] = (byte)(r[0xD0] + con switch
                {
                    >= 4 and <= 6 => 1,
                    >= 7 and <= 10 => 2,
                    >= 11 and <= 13 => 3,
                    >= 14 and <= 17 => 4,
                    18 => 5,
                    _ => 0,
                });
            r[0xD0] = (byte)(r[0xD0] + con switch
            {
                19 or 20 => 1,
                21 or 22 => 2,
                23 or 24 => 3,
                25 => 4,
                _ => 0,
            });
        }
    }

    /// <summary><c>tpov_00f7:0b9f</c>: the eight thief skills 0xDB..0xE2 from the level row (DS:3908), the race row
    /// (DS:3970) and, for the first five, Dexterity (DS:397B); items of kind 0x0B (skills 1 and 2 at least level 5 /
    /// 7, else + 5) and 2 (level at least 4, else + 10).</summary>
    private void ThiefSkills(EclCharacter c) => ThiefSkills(c.Record, c.Items);

    /// <summary><c>tpov_00f7:0b9f</c> on a bare record <paramref name="r"/> and its items in list order (readied +0x34,
    /// kind +0x3E).</summary>
    public void ThiefSkills(byte[] r, IReadOnlyList<byte[]> items)
    {
        bool s0b = false, s02 = false;
        foreach (var it in items)
            if (it[0x34] != 0 && it[0x3E] > 0x80)
            {
                int sp = it[0x3E] & 0x7F;
                s0b = sp == 0x0B;
                s02 = sp == 2;
                if (s0b || s02)
                    break;
            }
        sbyte level = (sbyte)(S(r[0xFF]) + (SecondClassActive(r) ? S(r[0x107]) : 0)); // a char: wraps
        if (level < 4 && s02)
        {
            level = 4;
            s02 = false;
        }
        int bonus = ThiefResidue;
        for (int i = 1; i <= 8; i++)
        {
            int lv = level;
            if (s0b && i == 3 && !FaithfulSpecialBonus)
                bonus = ThiefResidue;
            if (s0b && i == 1)
            {
                if (level < 5) { lv = 5; bonus = 0; } else bonus = 5;
            }
            if (s0b && i == 2)
            {
                if (level < 7) { lv = 7; bonus = 0; } else bonus = 5;
            }
            int row = FaithfulThiefRaceRows ? S(r[0x5A]) : ThiefRaceRow(S(r[0x5A])); // the race signed
            sbyte radj = S(D(ThiefRace + 8 * row + i));
            byte b = D(ThiefBase + 8 * lv + i);
            if (radj < 0 && b < -radj + bonus)
                r[0xDA + i] = 0;
            else
            {
                int v = bonus + b + radj;
                if (i < 6)
                    v += S(D(ThiefDex + 5 * r[0x17] + i));
                r[0xDA + i] = (byte)v;
            }
            if (s02)
                r[0xDA + i] += 10; // also on a skill the race took to 0
        }
    }
}

using System.Runtime.CompilerServices;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's four record recalculations, ported whole from GAME.OVR (docs/re/pod-characters.md section
/// 7): the ability recalculation PoD <c>tpov_00e2:186e(record, mode)</c> (<see cref="Abilities"/>), the stat
/// recalculation PoD <c>tpov_00ec:0ebf</c> (<see cref="Stat"/>), the class recalculation PoD <c>tpov_0102:02f5</c>
/// (<see cref="Class"/>) and the heal PoD <c>tpov_00e2:212c</c> (<see cref="Heal"/>). They are SotSB's
/// <c>tpov_0145:16c0</c>, <c>tpov_0151:2141</c>, <c>tpov_0164:0366</c>, <c>tpov_0145:21bf</c> on PoD's 510-byte record
/// with PoD's own steps (six AC parts, three money words, nine magic-user spell levels, 21-level tables, no strength
/// flag, a signed party modifier with a floor of 1). The tables are read from the program's data segment, the
/// <c>ITEMS</c> table at DS:94D6 (2048 bytes, as the start-up loads it), so levels and types outside the tables read what
/// the program reads. Confirmed against the program under emulation (<c>tools/scripts/pod_recalc_oracle.py</c>,
/// PodRecalcTests).
/// Each routine works on a record and its item and effect lists, so the import's <see cref="PodImportedCharacter"/>
/// and the VM's <see cref="EclCharacter"/> share it.
/// </summary>
public sealed partial class PodRecalc
{
    /// <summary>DS offsets the routines read (docs/re/pod-program-tables.md section 4).</summary>
    public const int Thac0 = 0x6D18, ClassItemBits = 0x6DB2, NameLevels = 0x6DC9, ThiefBase = 0x6DDB, ThiefRace = 0x6E73,
        ThiefDex = 0x6E76, ClericSlots = 0x71D4, PaladinGain = 0x755B, RangerGain = 0x7688, MageGain = 0x77B5,
        Saves = 0x79FA, Spells = 0x651A, ItemTable = 0x94D6, ItemTableSize = 0x800;

    /// <summary>The effect the Constitution recount adds at 20 and above (60 minutes, 255, removal handler on).</summary>
    public const byte ConEffect = 0x3E;

    private readonly byte[] _ds = new byte[0x10000];
    private readonly ConditionalWeakTable<byte[], byte[]?[]> _equipment = new();

    /// <summary>The data segment (<paramref name="ds"/> copied from offset 0, the rest zero). The ITEMS table must be at
    /// DS:94D6 already (<see cref="WithItems"/>).</summary>
    /// <param name="tables">Where the tables lie; null = Pools'.</param>
    public PodRecalc(ReadOnlySpan<byte> ds, PodTables? tables = null)
    {
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        T = tables ?? PodTables.Pod;
    }

    /// <summary>Where this segment's level and thief tables lie.</summary>
    public PodTables T { get; }

    /// <summary>A segment from the program's DS image with the <c>ITEMS</c> file's 2048 bytes put at DS:94D6, as
    /// PoD's start-up <c>tpov_0079:0837</c> loads them.</summary>
    public static PodRecalc WithItems(ReadOnlySpan<byte> programDs, ReadOnlySpan<byte> items)
    {
        var ds = new byte[0x10000];
        programDs[..Math.Min(programDs.Length, ds.Length)].CopyTo(ds);
        items[..Math.Min(items.Length, ItemTableSize)].CopyTo(ds.AsSpan(ItemTable));
        return new PodRecalc(ds);
    }

    /// <summary>True: the Constitution recount adds effect 0x3E at each call even when one is there, as the program does
    /// (<c>tpov_00e2:1bcc</c>: <c>:13e5</c> appends); false (the default): only when missing (original bug, fixed;
    /// docs/re/original-bugs.md). The oracle tests run with true.</summary>
    public bool FaithfulConEffect { get; init; }

    /// <summary>The attack rate as the program sets it, class by class, each writing over the last: a former fighter's 3/2 over
    /// a ranger's 2/1. An original bug (original-bugs.md); the port keeps the best unless this is set, for the oracles.</summary>
    public bool FaithfulAttackRate { get; init; }

    /// <summary>[Test seam] True: the Dexterity table's two typing errors as the program has them (false, the default:
    /// mended, <see cref="LevelStatsTables.MendThiefDex"/>). The oracle tests run with true.</summary>
    public bool ThiefDexAsProgram { get; init; }

    private sbyte DexAdjustment(byte dexterity, int skill)
    {
        sbyte v = (sbyte)D(T.ThiefDex + dexterity * 5 + skill);
        return ThiefDexAsProgram ? v : LevelStatsTables.MendThiefDex(dexterity, skill, v);
    }

    /// <summary>The Constitution recount rebuilds the maximum HP from the rolled HP, as the program does (the oracle tests, and
    /// the import, which puts a loss into the rolled HP).</summary>
    private bool RebuildHp => FaithfulConEffect || _rebuildHp;

    private bool _rebuildHp;

    /// <summary>The effect undo PoD <c>tpov_00e2:00bd</c> (the handler table DS:A7E6, the host's), called when
    /// <c>:0104</c> removes an effect whose byte 4 is set: (record, the removed node), for a record passed without its
    /// creature (<see cref="UndoHandler"/> takes the others). Null: not run.</summary>
    public Action<byte[], byte[]>? Undo { get; set; }

    /// <summary>The effect undo PoD <c>tpov_00e2:00bd(id, creature, node, removed)</c> for a creature passed as an
    /// <see cref="EclCharacter"/>: (creature, the removed node; its id is byte 0). The engine sets it to PoD's handler
    /// table (<see cref="EffectHandlers.PodRecalcs"/>: the handler of the id with "removed"). Null: <see cref="Undo"/>.</summary>
    public Action<EclCharacter, byte[]>? UndoHandler { get; set; }

    private readonly ConditionalWeakTable<byte[], EclCharacter> _owners = new();

    /// <summary>A byte of the data segment (16-bit offsets wrap as the program's do).</summary>
    public byte D(int offset) => _ds[offset & 0xFFFF];

    /// <summary>A copy of the data segment (the level drain's tables and <see cref="PodModify.MaxHp"/> read it).</summary>
    public byte[] Segment() => (byte[])_ds.Clone();
    /// <summary>A copy of <paramref name="count"/> bytes of the data segment from <paramref name="offset"/> (the tables
    /// PoD's effect handlers read: the experience DS:71AE, the class bits DS:6DB9, the items DS:94D6).</summary>
    public byte[] Bytes(int offset, int count) => _ds.AsSpan(offset, Math.Min(count, _ds.Length - offset)).ToArray();

    /// <summary>PoD's training tables (<see cref="PodTraining"/>: the experience PoD <c>tpov_0102:12d1</c>) on this
    /// data segment.</summary>
    public PodTraining Training() => new(_ds, T);

    private byte Item(int type, int k) => D(ItemTable + type * 16 + k);

    /// <summary>DS:8514 as the last <see cref="Stat"/> left it: the summed weight of the readied items.</summary>
    public ushort ReadiedWeight { get; private set; }

    /// <summary>DS:A7D4 as the last <see cref="Stat"/> left it (the movement's doubled byte, <c>tpov_00ec:12e6</c>).</summary>
    public byte MovementCell { get; private set; }

    /// <summary>The 13 equipment slots (0x1AB + 4k) <see cref="Stat"/> last built for <paramref name="record"/>: the
    /// item nodes (all null before a stat pass).</summary>
    public byte[]?[] Equipment(PodRecordView record) => _equipment.TryGetValue(record.Bytes, out var eq) ? eq : new byte[]?[13];

    // ---- tpov_00e2:186e, the ability recalculation ----------------------------------------------------------------

    /// <summary>PoD <c>tpov_00e2:186e</c> on <paramref name="c"/>.</summary>
    public void Abilities(EclCharacter c, byte mode)
    {
        _owners.AddOrUpdate(c.Record, c);
        Abilities(c.Record, c.Items, c.Effects, mode);
    }

    /// <summary>PoD <c>tpov_00e2:186e</c> on <paramref name="c"/>.</summary>
    public void Abilities(PodImportedCharacter c, byte mode)
    {
        if (c.Owner is { } owner)
            Abilities(owner, mode);
        else
            Abilities(c.Record, c.Items, c.Effects, mode);
    }

    /// <summary>
    /// PoD <c>tpov_00e2:186e(record, mode)</c>, mode = the ability (0 Str, 1 Int, 2 Wis, 3 Dex, 4 Con, 5 Cha). Mode 0:
    /// the permanent Strength 0x10 / 0x1D, raised by a readied magic item (+0x3E above 0x80) of kind 3 (18/00) or 5 (18 +
    /// power +0x3D, 18/00 at power 0), by effect 0x26 (its code +3 added to Strength up to 18, the excess in tens of
    /// exceptional Strength for a fighter, paladin or ranger level 0x153..0x155), 0x71 and 0x0C (their code), the best
    /// kept (<c>:172f</c>), into 0x11 / 0x1C. Mode 4 (the hit-point recount): the maximum 0xB2 = the rolled 0x17C + the
    /// Constitution bonus <c>:177c</c> over the old levels 0x158 + i and the current levels 0x151 + i (capped at the name
    /// level DS:6DC9; a human's above 0x139), divided by the count of current levels (the program divides by zero with
    /// none, <c>:1b2a</c>: a degenerate record, nothing changes here); the current HP 0x1FC follow; Constitution 0x19 :=
    /// the permanent 0x18; effect 0x3E removed below 20 (PoD <c>tpov_00e2:0104</c>), added at 20 and above (PoD <c>tpov_00e2:13e5</c>). Mode 5:
    /// Charisma 0x1B = 0x1A + effect 0x0E's +3. Modes 1, 2: Intelligence / Wisdom = the permanent, 3 under effect 0x44.
    /// Mode 3 stores nothing. No item raises Constitution, Intelligence, Wisdom, Dexterity or Charisma in PoD.
    /// </summary>
    public void Abilities(PodRecordView r, List<byte[]> items, List<byte[]> effects, byte mode)
    {
        byte cur = r[(0x10 + (sbyte)mode * 2) & 0xFFFF];     // bp-1
        byte cand = 0, candExc = 0;                           // bp-2, bp-4
        byte curExc = r[0x1D];                                // bp-3
        void Better()                                         // PoD tpov_00e2:172f
        {
            if (cur < cand || (cand == 0x12 && curExc < candExc))
            {
                cur = cand;
                curExc = candExc;
            }
        }
        void FromCode(byte[] e)                               // PoD tpov_00e2:1697
        {
            candExc = 0;
            cand = (byte)(e[3] & 0x7F);
            if (cand < 0x66)
            {
                candExc = (byte)(cand - 1);
                cand = 0x12;
            }
            else
                cand -= 100;
        }
        foreach (var it in items)
        {
            if (it[0x3E] <= 0x80 || it[0x34] == 0 || mode != 0)
                continue;
            int kind = it[0x3E] & 0x7F;
            if (kind == 3)
            {
                cand = 0x12;
                candExc = 100;
            }
            else if (kind == 5)
            {
                cand = (byte)(it[0x3D] + 0x12);
                if (cand == 0x12)
                    candExc = 100;
            }
            Better();
        }
        switch (mode)
        {
            case 0:
                if (Find(effects, 0x26) is { } s26)
                {
                    FromCode(s26);
                    if (cur <= 0x12 && curExc < 100)
                    {
                        cand = (byte)(cand + cur);
                        if (cand > 0x12)
                        {
                            if (r[0x153] != 0 || r[0x154] != 0 || r[0x155] != 0 || (Dqk && r[0x152] != 0)) // Dark Queen: the knight too
                            {
                                candExc = (byte)((cand - 0x12) * 10 + r[0x1C]);
                                if (candExc > 100)
                                    candExc = 100;
                            }
                            cand = 0x12;
                        }
                    }
                    Better();
                }
                if (Find(effects, 0x71) is { } s71)
                {
                    FromCode(s71);
                    Better();
                }
                if (Find(effects, 0x0C) is { } s0c)
                {
                    FromCode(s0c);
                    Better();
                }
                r[0x11] = cur;
                r[0x1C] = curExc;
                break;
            case 4:
                Constitution(r, items, effects, cur);
                break;
            case 5:
                if (Find(effects, 0x0E) is { } f)
                    cur = (byte)(cur + f[3]);
                r[0x1B] = cur;
                break;
            case 1 or 2:
                if (Find(effects, 0x44) is not null)
                    cur = 3;
                r[0x11 + mode * 2] = cur;
                break;
        }
    }

    /// <summary>186e's mode 4 (PoD <c>tpov_00e2:1a53</c>–<c>:1bf8</c>); null bonus = the divide by zero.</summary>
    private void Constitution(PodRecordView r, List<byte[]> items, List<byte[]> effects, byte con)
    {
        if (ConstitutionHitPoints(r, con) is not { } acc)
            return; // PoD :1b2a divides by zero (no current class level): a run-time error; the record is left as it is
        if (_owners.TryGetValue(r.Bytes, out var who))
        {
            // the record's character: HP through its int properties (wide-hp.md section 3), the program's sums in bytes
            // (not RebuildHp: by the difference between the two Constitutions, as CotabAbilities, original bug fixed s235)
            int before = who.HpMax;
            int after = RebuildHp ? who.HpRolled + acc : Math.Max(1, before + acc - (ConstitutionHitPoints(r, r[0x19]) ?? acc));
            who.HpMax = after;
            if (after != before)
                who.Hp = Math.Max(0, who.Hp + (after - before));
        }
        else
        {
            byte old = r[0xB2];
            r[0xB2] = (byte)(RebuildHp ? r[0x17C] + acc : Math.Max(1, old + acc - (ConstitutionHitPoints(r, r[0x19]) ?? acc)));
            byte now = r[0xB2];
            if (now > old)
                r[0x1FC] = (byte)(r[0x1FC] + (now - old));
            if (now < old)
                r[0x1FC] = r[0x1FC] > old - now ? (byte)(r[0x1FC] - (old - now)) : (byte)0;
        }
        r[0x19] = con;
        if (r[0x19] < 0x14)
            RemoveEffect(r, items, effects, ConEffect);
        else if (FaithfulConEffect || Find(effects, ConEffect) is null) // the program appends one each call (original bug, fixed)
            effects.Add([ConEffect, 0x3C, 0, 0xFF, 1, 0, 0, 0, 0]);
    }

    /// <summary>
    /// 186e's Constitution hit points at <paramref name="con"/> (PoD <c>tpov_00e2:1a53</c>–<c>:1b2c</c>): the bonus
    /// <c>:177c</c> summed in a byte over each class's old level 0x158 + i and current level 0x151 + i (capped at the
    /// name level DS:6DC9 + i; for a human, race 5, only the part above 0x139), divided by the number of current levels.
    /// <c>:177c</c>: a level at or above the name level counts as the name level − 1; a ranger's one more; fighter,
    /// paladin, ranger: Con 15..19 → Con − 14 a level, 20 → 5, 21..23 → 6, 24..25 → 7; the rest: 15 → 1, 16 and
    /// above → 2. Null with no current level (the program's divide by zero).
    /// </summary>
    public byte? ConstitutionHitPoints(PodRecordView r, byte con)
    {
        byte acc = 0;
        int count = 0;
        void Add(byte n, int cls)                             // PoD tpov_00e2:177c
        {
            byte name = D(T.NameLevels + cls);
            if (name <= n)
                n = (byte)(name - 1);
            if (cls == 4 || (Dqk && cls == 1))                // Dark Queen 0x089FE: the knight as the ranger
                n++;
            if (cls is 2 or 3 or 4 || (Dqk && cls == 1))
            {
                if (con is >= 0x0F and <= 0x13)
                    acc += (byte)((con - 0x0E) * n);
                else if (con == 0x14)
                    acc += (byte)(n * 5);
                else if (con is >= 0x15 and <= 0x17)
                    acc += (byte)(n * 6);
                else if (con is >= 0x18 and <= 0x19)
                    acc += (byte)(n * 7);
            }
            else if (con >= 0x10)
                acc += (byte)(n * 2);
            else if (con == 0x0F)
                acc += n;
        }
        for (int i = 0; i < 7; i++)
        {
            if (r[0x158 + i] != 0)
                Add(r[0x158 + i], i);
            byte n = r[0x151 + i];
            if (n == 0)
                continue;
            count++;
            if (D(T.NameLevels + i) < n)
                n = D(T.NameLevels + i);
            if (r.IsHuman || Dqk)                             // Dark Queen asks no race
            {
                if (n > r[0x139])
                    Add((byte)(n - r[0x139]), i);
            }
            else
                Add(n, i);
        }
        return count == 0 ? null : (byte)(acc / count);
    }

    // ---- the effect list (PoD tpov_00ec:27c1, tpov_00e2:0104) ----------------------------------------------------

    /// <summary>PoD <c>tpov_00ec:27c1</c>: the first effect with this id.</summary>
    public static byte[]? Find(List<byte[]> effects, byte id) => effects.FirstOrDefault(e => e[0] == id);

    /// <summary>PoD <c>tpov_00e2:0104(nil, id, record)</c>: the first effect with this id unlinked (its undo
    /// <c>:00bd</c> first when byte 4 is set; <see cref="Undo"/>); removing 0x0E reruns Charisma (mode 5), 0x0C or 0x26
    /// Strength (mode 0).</summary>
    public void RemoveEffect(EclCharacter c, byte id)
    {
        _owners.AddOrUpdate(c.Record, c);
        RemoveEffect(c.Record, c.Items, c.Effects, id);
    }

    /// <summary>PoD <c>tpov_00e2:0104(nil, id, record)</c> on a record with its lists (<see cref="RemoveEffect(EclCharacter, byte)"/>).</summary>
    public void RemoveEffect(PodRecordView r, List<byte[]> items, List<byte[]> effects, byte id)
    {
        int k = effects.FindIndex(e => e[0] == id);
        if (k < 0)
            return;
        var node = effects[k];
        if (node[4] != 0)
        {
            if (UndoHandler is { } h && _owners.TryGetValue(r.Bytes, out var owner))
                h(owner, node);
            else
                Undo?.Invoke(r.Bytes, node);
        }
        effects.Remove(node);
        if (id == 0x0E)
            Abilities(r, items, effects, 5);
        if (id is 0x0C or 0x26)
            Abilities(r, items, effects, 0);
        if (Dqk && id == 0x44)                                // 0x06E6D
        {
            Abilities(r, items, effects, 1);
            Abilities(r, items, effects, 2);
        }
    }

    // ---- tpov_00ec:0ebf, the stat recalculation ------------------------------------------------------------------

    /// <summary>PoD <c>tpov_00ec:0ebf</c> on <paramref name="c"/>.</summary>
    public void Stat(EclCharacter c, sbyte partyModifier) => Stat(c.Record, c.Items, c.Effects, partyModifier);

    /// <summary>PoD <c>tpov_00ec:0ebf</c> on <paramref name="c"/>.</summary>
    public void Stat(PodImportedCharacter c, sbyte partyModifier) => Stat(c.Record, c.Items, c.Effects, partyModifier);

    /// <summary>
    /// PoD <c>tpov_00ec:0ebf(record)</c>: the 13 equipment slots rebuilt (readied items in list order: item-table slot
    /// 0..8 → that slot, a later item wins; slot 9 → the first free of the two ring slots; type 0x1E → slot 11 (arrows),
    /// 0x0C or 0x4A → slot 12 (bolts)); 0x1A6 the item count, 0x1DF the hands (table +1) of the readied items, the word
    /// 0x1E1 the weight (word +0x37, times +0x39 when not 0) plus the three money words 0x14B..0x150, DS:8514 the readied
    /// weight; the damage dice 0x1F6..0x1FB from 0x16A..0x16F; AC 0x1F2 from 0x170, movement 0x1FD from 0x137, THAC0
    /// 0x1F1 from 0xAC; without a weapon the Strength bonuses <c>:167a</c> / <c>:1712</c>; the weapon <c>:0029</c>; per
    /// readied item the armour's movement <c>:0226</c> and AC part <c>:02ae</c>; the movement <c>:12e6</c> (0x1FD = its
    /// byte / 2); AC 0x1F2 = the sum of the six parts (Dexterity <c>:14de</c>, shield, other items, ring, slot 7, armour
    /// at least the base), rear AC 0x1F3 = armour + other + ring + slot 7 − 2. <paramref name="partyModifier"/> is the
    /// global byte 0x1B of DS:87F8's area.
    /// </summary>
    public void Stat(PodRecordView r, List<byte[]> items, List<byte[]> effects, sbyte partyModifier)
    {
        var eq = new byte[]?[13];
        r[0x1A6] = 0;
        r[0x1DF] = 0;
        ushort total = 0, readied = 0;
        foreach (var it in items)
        {
            r[0x1A6]++;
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
            if (it[0x2E] == 0x1E)
                eq[11] = it;
            if (it[0x2E] is 0x0C or 0x4A)
                eq[12] = it;
            r[0x1DF] = (byte)(r[0x1DF] + Item(it[0x2E], 1));
        }
        ReadiedWeight = readied;
        _equipment.AddOrUpdate(r.Bytes, eq);
        r.Clear(0x1AB, 52); // the far pointers: the port keeps them in Equipment
        for (int k = 0; k < 3; k++)
            total += (ushort)(r[0x14B + 2 * k] | r[0x14C + 2 * k] << 8);
        r[0x1E1] = (byte)total;
        r[0x1E2] = (byte)(total >> 8);
        for (int j = 1; j <= 2; j++)
        {
            r[0x1F5 + j] = r[0x169 + j];
            r[0x1F7 + j] = r[0x16B + j];
            r[0x1F9 + j] = r[0x16D + j];
        }
        var f = new sbyte[6]; // Dexterity, shield, other items, ring, slot 7, armour
        bool magic = false;
        r[0x1E0] = 0;
        r[0x1F2] = r[0x170];
        r[0x1FD] = r[0x137];
        r[0x1F1] = r[0xAC];
        f[0] = SotsbRecalc.DexAc(r[0x17]);                    // PoD tpov_00ec:14de (SotSB's table)
        if (eq[0] is null)
        {
            r[0x1F1] = (byte)(r[0x1F1] + StrHit(r));
            r[0x1FA] = (byte)(r[0x1FA] + StrDamage(r));
        }
        Weapon(r, eq);
        foreach (var it in items)
            if (it[0x34] != 0)
            {
                ArmourMove(r, it);
                Armour(r, it, f, ref magic);
            }
        if (magic)
        {
            if (f[3] > 0)
                f[3] = 0;
            if (f[4] > 0 && !(Dqk && eq[7] is { } cloak && cloak[0x2E] == 0x3A)) // Dark Queen's protective cloaks (0x0A7C2)
                f[4] = 0;
        }
        byte move = Movement(r, items, effects, partyModifier);
        r[0x1FD] = (byte)(move >> 1);
        if (f[5] < r[0x1F2])
            f[5] = (sbyte)r[0x1F2];
        r[0x1F2] = (byte)(f[5] + f[4] + f[3] + f[2] + f[1] + f[0]);
        r[0x1F3] = (byte)(f[5] + f[2] + f[4] + f[3] - 2);
    }

    /// <summary>PoD <c>tpov_00ec:0029</c>: the readied weapon (slot 0): THAC0 0x1F1 from 0xAC (+ the Dexterity missile
    /// bonus <c>:1560</c> for table flag 2), damage 0x1FA = the table's +11 (+ the Strength bonuses for flag 4), the
    /// plus (+ the bolt's for a flag above 0x7F, + the arrow's for flag 1) on damage; on THAC0 too, + 1 for an elf (race
    /// 0) with type 0x12, 0x13 or 0x16..0x1A; the dice 0x1F6 / 0x1F8 = the table's +9 / +10.</summary>
    private void Weapon(PodRecordView r, byte[]?[] eq)
    {
        if (eq[0] is not { } w)
            return;
        int t = w[0x2E];
        byte flags = Item(t, 14);
        r[0x1F1] = r[0xAC];
        if ((flags & 2) != 0)
            r[0x1F1] = (byte)(r[0x1F1] + SotsbRecalc.DexMissile(r[0x17])); // PoD tpov_00ec:1560 (SotSB's table)
        r[0x1FA] = Item(t, 11);
        if ((flags & 4) != 0)
        {
            r[0x1F1] = (byte)(r[0x1F1] + StrHit(r));
            r[0x1FA] = (byte)(r[0x1FA] + StrDamage(r));
        }
        byte plus = w[0x32];
        if (flags > 0x7F && eq[12] is { } bolt)
            plus = (byte)(plus + bolt[0x32]);
        if ((flags & 1) != 0 && eq[11] is { } arrow)
            plus = (byte)(plus + arrow[0x32]);
        r[0x1FA] = (byte)(r[0x1FA] + plus);
        if (r.IsElf && (w[0x2E] is (> 0x15 and < 0x1B) or 0x13 or 0x12 || (Dqk && w[0x2E] is 0x15 or 0x1B))) // Dark Queen 0x09BF6: two types more
            plus++;
        if (Dqk && r[0xAD] == 5 && w[0x2E] == 0x43)           // a kender's hoopak
            plus += 2;
        r[0x1F1] = (byte)(r[0x1F1] + plus);
        r[0x1F6] = Item(t, 9);
        r[0x1F8] = Item(t, 10);
    }

    /// <summary>PoD <c>tpov_00ec:0226(item, record)</c>: body armour (table slot 2) sets the movement 0x1FD by its weight
    /// +0x37: below 0x97 the base 0x137, up to 399 → 9, more → 6; + 3 when its plus +0x32 is not 0 and the value is
    /// below 10.</summary>
    private void ArmourMove(PodRecordView r, byte[] it)
    {
        if (Item(it[0x2E], 0) != 2)
            return;
        ushort w = (ushort)(it[0x37] | it[0x38] << 8);
        r[0x1FD] = w < 0x97 ? r[0x137] : w <= 399 ? (byte)9 : (byte)6;
        if (it[0x32] != 0 && r[0x1FD] < 10)
            r[0x1FD] += 3;
    }

    /// <summary>PoD <c>tpov_00ec:02ae</c>: a readied item's AC (table +6 with bit 7 set): slot 1 → the shield part = AC +
    /// plus; AC 0 → ring slot 9: the highest plus; slot 7: the plus; else the other part + plus; and 0x1E0 + the item's
    /// +0x33; else the armour part when higher (a positive plus on body armour, slot 2, sets the flag that drops the
    /// positive ring and slot-7 parts).</summary>
    private void Armour(PodRecordView r, byte[] it, sbyte[] f, ref bool magic)
    {
        int t = it[0x2E];
        byte ac = Item(t, 6);
        if (ac <= 0x7F)
            return;
        ac &= 0x7F;
        byte slot = Item(t, 0);
        sbyte plus = (sbyte)it[0x32];
        if (slot == 1)
            f[1] = (sbyte)(ac + plus);
        else if (ac == 0)
        {
            if (slot == 9)
            {
                if (f[3] < plus)
                    f[3] = plus;
            }
            else if (slot == 7)
                f[4] = plus;
            else
                f[2] = (sbyte)(f[2] + plus);
            r[0x1E0] = (byte)(r[0x1E0] + it[0x33]);
        }
        else if (f[5] < ac + plus)
        {
            f[5] = (sbyte)(ac + plus);
            if (plus > 0 && slot == 2)
                magic = true;
        }
    }

    /// <summary>
    /// PoD <c>tpov_00ec:12e6</c>, the movement: 0x1FD = the base 0x137, then <c>:0226</c> per readied item, the
    /// encumbrance cap <c>:03e2</c> (the weight 0x1E1 less the allowance <c>:178d</c> = <see cref="Carrying"/>'s:
    /// 0..0x200 no cap, to 0x300 → 9, to 0x400 → 6, more → 3), doubled for effect 0x27, halved for 0x2A, doubled for 0x4A
    /// (byte shifts). DS:A7D4 = that; on the party side (0x1EF = 0) plus the signed <paramref name="partyModifier"/>, at
    /// least 1; then doubled into a byte, returned.
    /// </summary>
    public byte Movement(PodRecordView r, List<byte[]> items, List<byte[]> effects, sbyte partyModifier)
    {
        r[0x1FD] = r[0x137];
        foreach (var it in items)
            if (it[0x34] != 0)
                ArmourMove(r, it);
        short over = unchecked((short)((r[0x1E1] | r[0x1E2] << 8) - Carrying.AllowanceForCode(StrengthCode(r))));
        if (over < 0)
            over = 0;
        byte cap = over <= 0x200 ? r[0x1FD] : over <= 0x300 ? (byte)9 : over <= 0x400 ? (byte)6 : (byte)3;
        if (cap < r[0x1FD])
            r[0x1FD] = cap;
        if (Find(effects, 0x27) is not null)
            r[0x1FD] = (byte)(r[0x1FD] << 1);
        if (Find(effects, 0x2A) is not null)
            r[0x1FD] = (byte)(r[0x1FD] >> 1);
        if (Find(effects, 0x4A) is not null)
            r[0x1FD] = (byte)(r[0x1FD] << 1);
        byte m = r[0x1FD];
        if (r[0x1EF] == 0)
            m = m + partyModifier < 1 ? (byte)1 : (byte)(m + partyModifier);
        MovementCell = (byte)(m << 1);
        if (Dqk && UnderWater?.Invoke() == true && Find(effects, 150) is null)
            MovementCell /= 3;
        if (Dqk && Find(effects, 178) is not null)
            MovementCell = 0;
        return MovementCell;
    }

    /// <summary>PoD <c>tpov_00ec:15e2</c>, the strength code from 0x11 / 0x1C (<see cref="Carrying.StrengthCode"/>'s
    /// rule; Str above 25 or an exceptional value above 100 reads a stray stack byte: rule (b), 0 here).</summary>
    public static int StrengthCode(PodRecordView r) => r[0x11] switch
    {
        <= 17 => r[0x11],
        18 => r[0x1C] switch
        {
            0 => 18,
            <= 50 => 19,
            <= 75 => 20,
            <= 90 => 21,
            <= 99 => 22,
            100 => 23,
            _ => 0,
        },
        <= 25 => r[0x11] + 5,
        _ => 0,
    };

    /// <summary>PoD <c>tpov_00ec:167a</c>: the to-hit bonus of Strength (no strength flag in PoD).</summary>
    public static sbyte StrHit(PodRecordView r) => StrengthCode(r) switch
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

    /// <summary>PoD <c>tpov_00ec:1712</c>: the damage bonus of Strength.</summary>
    public static sbyte StrDamage(PodRecordView r) => StrengthCode(r) switch
    {
        1 or 2 => -2,
        >= 3 and <= 5 => -1,
        0x10 => 1,
        var k and >= 0x11 and <= 0x13 => (sbyte)(k - 0x10),
        var k and >= 0x14 and <= 0x1D => (sbyte)(k - 0x11),
        0x1E => 14,
        _ => 0,
    };

    // ---- tpov_0102:02f5, the class recalculation -----------------------------------------------------------------

    /// <summary>PoD <c>tpov_0102:02f5</c> on <paramref name="c"/>.</summary>
    public void Class(EclCharacter c)
    {
        _owners.AddOrUpdate(c.Record, c);
        Class(c.Record, c.Items);
    }

    /// <summary>
    /// The class recalculation for a host that holds a fresh copy of the record: the program keeps the equipment slots
    /// in the record (0x1AB + 4k, far pointers a copy loses), so a record that has not been through a stat pass here
    /// gets one first (PoD <c>tpov_00ec:0ebf</c>, as the load tail runs it before the class pass), then
    /// <c>tpov_0102:02f5</c>, which unreadies by those slots. A record already recounted goes straight to the class
    /// pass, as in the program.
    /// </summary>
    public Action<EclCharacter> ClassWithSlots(Func<sbyte>? partyModifier = null) => c =>
    {
        if (!_equipment.TryGetValue(c.Record, out _))
            Stat(c, partyModifier?.Invoke() ?? 0);
        Class(c);
    };

    /// <summary>PoD <c>tpov_0102:02f5</c> on <paramref name="c"/>.</summary>
    public void Class(PodImportedCharacter c) => Class(c.Record, c.Items);

    /// <summary>PoD <c>tpov_0102:1276(class, record)</c>: the class's effective level, the current 0x151 + k or, while
    /// the dual class's old classes are active (<see cref="PodTraining.DualClassActive"/>), the old 0x158 + k when
    /// higher.</summary>
    public static byte Level(PodRecordView r, int k)
    {
        byte old = !r.IsDqk && PodTraining.DualClassActive(r) ? r[0x158 + k] : (byte)0; // Dark Queen 0x0BE14: the present level alone
        return Math.Max(r[0x151 + k], old);
    }

    /// <summary>
    /// PoD <c>tpov_0102:02f5(record)</c>: THAC0 base 0xAC = the highest DS:6D18 + class × 0x16 + level (levels capped at
    /// 21) over the seven classes, the highest level 0x138 raised to each level, the attack rate 0x168 (fighter and
    /// paladin above 6 → 3, above 12 → 4; ranger above 7 → 3, above 14 → 4); the spell slots and known spells
    /// <c>:0000</c>, the saves <c>:0738</c>, the thief skills <c>:0970</c> when 0x157 is set; the usability mask 0x17B
    /// (DS:6DB2 + class over the current classes and the old ones below 0x138); each equipment slot's item (from the last
    /// <see cref="Stat"/>) whose table +13 shares no bit with it and whose +0x36 is 0 unreadied. With the dual class's
    /// old classes active the attack rate again from the old levels and the thief skills when an old thief level is set.
    /// </summary>
    public void Class(PodRecordView r, List<byte[]> items)
    {
        if (Dqk)
        {
            ClassDqk(r, items); // PodRecalc.Dqk.cs
            return;
        }
        byte best = 0;
        void Rate(byte rate) => r[0x168] = best = FaithfulAttackRate ? rate : Math.Max(best, rate);
        r[0xAC] = 0;
        for (int k = 0; k < 7; k++)
        {
            byte lv = Level(r, k);
            int idx = lv < 0x16 ? lv : 0x15;
            byte t = D(T.Thac0 + k * 0x16 + idx);
            if (r[0xAC] < t)
                r[0xAC] = t;
            if (r[0x138] < lv)
                r[0x138] = lv;
            if (k is 2 or 3)
            {
                if (lv > 6)
                    Rate(3);
                if (lv > 12)
                    Rate(4);
            }
            else if (k == 4)
            {
                if (lv > 7)
                    Rate(3);
                if (lv > 14)
                    Rate(4);
            }
        }
        Slots(r, items);
        SavesOf(r, items);
        if (r[0x157] != 0)
            ThiefSkills(r);
        r[0x17B] = 0;
        for (int k = 0; k < 7; k++)
            if (r[0x151 + k] != 0 || (r[0x158 + k] != 0 && r[0x158 + k] < r[0x138]))
                r[0x17B] = (byte)(r[0x17B] + D(T.ClassItemBits + k));
        foreach (var it in Equipment(r))
            if (it is not null && (Item(it[0x2E], 13) & r[0x17B]) == 0 && it[0x36] == 0)
                it[0x34] = 0;
        if (!PodTraining.DualClassActive(r))
            return;
        for (int k = 0; k < 7; k++)
        {
            byte b = r[0x158 + k];
            if (k is 2 or 3)
            {
                if (b >= 13)
                    Rate(4);
                else if (b > 6)
                    Rate(3);
            }
            else if (k == 4)
            {
                if (b >= 15)
                    Rate(4);
                else if (b > 7)
                    Rate(3);
            }
            else if (k == 6 && b != 0)
                ThiefSkills(r);
        }
    }

    /// <summary>
    /// PoD <c>tpov_0102:0000</c>: the slots 0x17D..0x197 cleared; per class with a level (capped at 29): cleric → the
    /// cleric slots <c>:0594</c>; paladin above 8 → cleric slots 1..4 + DS:755B + level × 9; ranger above 7 → druid
    /// slots 1..3 + DS:7688 + level × 9 (+1..+3) and magic-user slots 1..2 (+5..+6); magic-user → slots 1..9 + DS:77B5 +
    /// level × 9 and the Intelligence limits <c>:06d7</c>; after the cleric, paladin and ranger each spell 1..0x7E of the
    /// table DS:651A (class byte 0: cleric, 1 druid, 2 magic-user; byte 1 its level) whose level has a slot becomes known
    /// (0xB2 + id := 1). Then each readied item with +0x3E = 0x81 doubles magic-user slot 5 (0x193).
    /// </summary>
    private void Slots(PodRecordView r, List<byte[]> items)
    {
        r.Clear(0x17D, 0x1B);
        for (int k = 0; k < 7; k++)
        {
            byte lv = Level(r, k);
            if (lv > 0x1D)
                lv = 0x1D;
            if (lv == 0)
                continue;
            switch (k)
            {
                case 0:
                    ClericSlotsOf(r);
                    Learn(r, 0x17C, -1);
                    break;
                case 3 when lv > 8:
                    for (int j = 1; j <= 4; j++)
                        r[0x17C + j] = (byte)(r[0x17C + j] + D(PaladinGain + lv * 9 + j));
                    Learn(r, 0x17C, -1);
                    break;
                case 4 when lv > 7:
                    for (int j = 1; j <= 3; j++)
                        r[0x185 + j] = (byte)(r[0x185 + j] + D(RangerGain + lv * 9 + j));
                    for (int j = 5; j <= 6; j++)
                        r[0x18E + j - 4] = (byte)(r[0x18E + j - 4] + D(RangerGain + lv * 9 + j));
                    Learn(r, 0x185, 0x18E);
                    break;
                case 5:
                    for (int j = 1; j <= 9; j++)
                        r[0x18E + j] = (byte)(r[0x18E + j] + D(MageGain + lv * 9 + j));
                    if (r[0x13] < 12)                         // PoD tpov_0102:06d7
                        r[0x194] = 0;
                    if (r[0x13] < 14)
                        r[0x195] = 0;
                    if (r[0x13] < 16)
                        r[0x196] = 0;
                    if (r[0x13] < 18)
                        r[0x197] = 0;
                    break;
            }
        }
        foreach (var it in items)
            if (it[0x3E] == 0x81 && it[0x34] != 0)
                r[0x193] = (byte)(r[0x193] + r[0x193]);
    }

    /// <summary>The known-spell pass after a class's slots (PoD <c>tpov_0102:0068</c>–<c>:00b0</c> and its copies):
    /// <paramref name="cleric"/> (≥ 0) the slot base of class-0 spells (cleric), else <paramref name="druid"/> /
    /// <paramref name="mage"/> the bases of class 1 / 2 (the ranger's).</summary>
    private void Learn(PodRecordView r, int cleric, int mage)
    {
        for (int id = 1; id <= 0x7E; id++)
        {
            byte cls = D(Spells + id * 16), lv = D(Spells + id * 16 + 1);
            bool known = mage < 0
                ? cls == 0 && r[cleric + lv] != 0
                : (cls == 1 && r[cleric + lv] != 0) || (cls == 2 && r[mage + lv] != 0);
            if (known)
                r[0xB2 + id] = 1;
        }
    }

    /// <summary>PoD <c>tpov_0102:0594</c>: the cleric slots 0x17D..0x183 = DS:71D4 + level × 9 + 1..7 (level capped at
    /// 29); Wisdom 0x15 above 12, 13 → +1 each to slot 1 (when set), 14, 15 → slot 2, 16 → slot 3, 17 → slot 4; Wisdom
    /// below 17 clears slot 6, below 18 slot 7.</summary>
    private void ClericSlotsOf(PodRecordView r)
    {
        byte lv = Level(r, 0);
        if (lv == 0)
            return;
        if (lv > 0x1D)
            lv = 0x1D;
        for (int j = 1; j <= 7; j++)
            r[0x17C + j] = D(ClericSlots + lv * 9 + j);
        byte wis = r[0x15];
        if (wis > 12 && r[0x17D] != 0)
            r[0x17D]++;
        if (wis > 13 && r[0x17D] != 0)
            r[0x17D]++;
        if (wis > 14 && r[0x17E] != 0)
            r[0x17E]++;
        if (wis > 15 && r[0x17E] != 0)
            r[0x17E]++;
        if (wis > 16 && r[0x17F] != 0)
            r[0x17F]++;
        if (wis > 17 && r[0x180] != 0)
            r[0x180]++;
        if (wis < 17)
            r[0x182] = 0;
        if (wis < 18)
            r[0x183] = 0;
    }

    /// <summary>PoD <c>tpov_0102:0594</c> alone on <paramref name="c"/> (Create's cleric slots).</summary>
    public void ClericSlotsOf(EclCharacter c)
    {
        if (Dqk)
            DqkClericSlots(c.Record);
        else
            ClericSlotsOf(c.Record);
    }

    /// <summary>PoD <c>tpov_0102:0738</c> alone on <paramref name="c"/> (Create's saves).</summary>
    public void SavesOf(EclCharacter c) => SavesOf(c.Record, c.Items);

    /// <summary>PoD <c>tpov_0102:0970</c> alone on <paramref name="c"/> (Create's thief skills).</summary>
    public void ThiefSkills(EclCharacter c) => ThiefSkills(c.Record);

    /// <summary>PoD <c>tpov_0102:0738</c>: each save 0x132..0x136 = 20, lowered to DS:79FA + class × 0x69 + level × 5 +
    /// save over the classes with a level (capped at 21); for the first save, after each class: a readied magic item of
    /// kind 6 adds the Constitution bonus (4..6 → 1, 7..10 → 2, 11..13 → 3, 14..17 → 4, 18 → 5), and Constitution 19..25
    /// adds 1, 1, 2, 2, 3, 3, 4 (both per class, as the program).</summary>
    public void SavesOf(PodRecordView r, List<byte[]> items)
    {
        bool dwarfish = false;
        foreach (var it in items)
        {
            if (it[0x3E] > 0x80 && it[0x34] != 0)
                dwarfish = (it[0x3E] & 0x7F) == 6;
            if (dwarfish)
                break;
        }
        for (int s = 0; s < 5; s++)
        {
            r[0x132 + s] = 0x14;
            for (int k = 0; k < 7; k++)
            {
                byte lv = Level(r, k);
                if (lv == 0)
                    continue;
                if (lv > 0x15)
                    lv = 0x15;
                byte v = D(T.Saves + k * T.SaveStride + lv * 5 + s);
                if (v < r[0x132 + s])
                    r[0x132 + s] = v;
                if (s != 0)
                    continue;
                byte con = r[0x19];
                if (dwarfish || (Dqk && r[0xAD] is 3 or 4 or 5))  // Dark Queen: dwarves and kender without an item
                    r[0x132] += (byte)(con switch
                    {
                        >= 4 and <= 6 => 1,
                        >= 7 and <= 10 => 2,
                        >= 11 and <= 13 => 3,
                        >= 14 and <= 17 => 4,
                        18 => 5,
                        _ => 0,
                    });
                r[0x132] += (byte)(con switch
                {
                    19 or 20 => 1,
                    21 or 22 => 2,
                    23 or 24 => 3,
                    25 => 4,
                    _ => 0,
                });
            }
        }
    }

    /// <summary>PoD <c>tpov_0102:0970</c>: the eight thief skills 0x13B..0x142 at the thief level (capped at 18): DS:6DDB
    /// + level × 8 + skill plus the race's DS:6E73 + race × 8 + skill (signed; a negative one larger than the base gives
    /// 0), plus for skills 1..5 the Dexterity's DS:6E76 + Dex × 5 + skill.</summary>
    public void ThiefSkills(PodRecordView r)
    {
        byte lv = Level(r, 6);
        if (lv > 0x12)
            lv = 0x12;
        int race = (sbyte)r[0xAD] * 8;
        for (int j = 1; j <= 8; j++)
        {
            sbyte adj = (sbyte)D(T.ThiefRace + race + j);
            byte b = D(T.ThiefBase + lv * 8 + j);
            if (adj < 0 && b < -adj)
                r[0x13A + j] = 0;
            else
            {
                r[0x13A + j] = (byte)(b + adj);
                if (j < 6)
                    r[0x13A + j] = (byte)(r[0x13A + j] + DexAdjustment(r[0x17], j));
            }
        }
    }

    // ---- tpov_00e2:212c, the heal --------------------------------------------------------------------------------

    /// <summary>
    /// PoD <c>tpov_00e2:212c(record, amount, flag)</c>, SotSB's heal on PoD's offsets: only for status 0x1ED of 0, 1, 4
    /// or 5 (the set constant CS:210C = 0x33); with <paramref name="flag"/> only below the maximum 0xB2; HP 0x1FC +
    /// amount (a byte), at most the maximum. Then, out of play (0x1EE = 0): dying (5) becomes unconscious (4), and an
    /// unconscious one outside a fight (DS:880C ≠ 5, <paramref name="inFight"/> false) gets status 0 and in play 1. True
    /// when healed.
    /// </summary>
    public static bool Heal(PodRecordView r, byte amount, bool flag, bool inFight)
    {
        if (r[0x1ED] is not (0 or 1 or 4 or 5))
            return false;
        if (flag && r[0x1FC] >= r[0xB2])
            return false;
        r[0x1FC] = (byte)(r[0x1FC] + amount);
        if (r[0x1FC] > r[0xB2])
            r[0x1FC] = r[0xB2];
        AfterHeal(r, inFight);
        return true;
    }

    /// <summary>
    /// <see cref="Heal(byte[], byte, bool, bool)"/> on a character: HP through the int properties, so HP above 255 heal
    /// whole and a sum past 255 does not wrap (original bug "Heal past 255", fixed; wide-hp.md section 3).
    /// </summary>
    public static bool Heal(EclCharacter c, int amount, bool flag, bool inFight)
    {
        PodRecordView r = c.Record;
        if (r[0x1ED] is not (0 or 1 or 4 or 5))
            return false;
        if (flag && c.Hp >= c.HpMax)
            return false;
        if (!flag && EffectHandlers.DqkRefusesHeal(c))
            return false;
        c.Hp += amount;
        if (c.Hp > c.HpMax)
            c.Hp = c.HpMax;
        AfterHeal(r, inFight);
        return true;
    }

    private static void AfterHeal(PodRecordView r, bool inFight)
    {
        if (r[0x1EE] == 0)
        {
            if (r[0x1ED] == 5)
                r[0x1ED] = 4;
            if (r[0x1ED] == 4 && !inFight)
            {
                r[0x1ED] = 0;
                r[0x1EE] = 1;
            }
        }
    }

    // ---- the callers ---------------------------------------------------------------------------------------------

    /// <summary>The three recalculations as the import's delegates (<see cref="PodSotsbImport"/>): mode 4 / 0 of
    /// <see cref="Abilities"/>, <see cref="Stat"/> with <paramref name="partyModifier"/>, <see cref="Class"/>. The
    /// program's tail (PoD <c>tpov_006e:1a51</c>–<c>:1a6a</c>) unreadies what the classes may not use only after the
    /// stat pass counted it (original bug, fixed as Curse's and SotSB's: with <paramref name="faithful"/> false an
    /// unready reruns the stat and class passes, so loading the saved character changes nothing).</summary>
    public PodSotsbRecalcs ImportRecalcs(sbyte partyModifier = 0, bool faithful = false) => new()
    {
        Abilities = (c, mode) =>
        {
            _rebuildHp = true; // the import compares the rebuilt maximum with the old one and puts a loss into the rolled HP
            try
            {
                Abilities(c, mode);
            }
            finally
            {
                _rebuildHp = false;
            }
        },
        Stats = c => Stat(c, partyModifier),
        ClassStats = c =>
        {
            var readied = c.Items.Select(i => i[0x34]).ToArray();
            Class(c);
            if (!faithful && c.Items.Where((it, i) => it[0x34] != readied[i]).Any())
            {
                Stat(c, partyModifier);
                Class(c);
            }
        },
    };
}

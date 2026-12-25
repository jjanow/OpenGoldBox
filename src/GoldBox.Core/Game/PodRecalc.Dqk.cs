using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn's recalculations where they differ from Pools' (docs/re/dqk-party.md sections 2, 5 and 6; the rows "Levels" and "Common" of
// docs/re/dqk-routine-ledger.md). The offsets here are her own record's (DqkRecord, 414 bytes), the addresses those of DQK.EXE v1.1.
// Confirmed under emulation: tools/scripts/dqk_party_oracle.py, DqkPartyRulesTests.
public sealed partial class PodRecalc
{
    /// <summary>Her tables: the slot table of each experience row (0xFF none), the slot counts, the spell lists.</summary>
    private const int DqkSlotMap = 0x0847, DqkSlots = 0x0B96, DqkSlotStride = 0x105, DqkSpellLists = 0x16CE;

    /// <summary>The Dark Queen's tables are in the segment: her own rules run where they differ.</summary>
    public bool Dqk => ReferenceEquals(T, PodTables.Dqk);

    /// <summary>The party is under water (game byte 0x3C): a third of the movement without effect 150 (0x0A63F). Null: never.</summary>
    public Func<bool>? UnderWater { get; set; }

    /// <summary>Dark Queen's class recalculation takes an item off through the ready routine (0x624E1 calls 0x5E515), which ends its effect: the host's
    /// item handler, called when the item's effect byte has bit 7. Null: the item only comes off.</summary>
    public Action<EclCharacter, byte[]>? ItemOff { get; set; }

    /// <summary>Slots of the table for experience row <paramref name="row"/> at <paramref name="level"/> added to
    /// <paramref name="count"/> bytes of <paramref name="d"/> from <paramref name="at"/> (table columns from <paramref name="first"/>, 0 = level 1).</summary>
    private void DqkAddSlots(byte[] d, int row, int level, int at, int first, int count)
    {
        byte table = D(DqkSlotMap + row);
        if (table == 0xFF)
            return;
        for (int j = 0; j < count; j++)
            d[at + j] = (byte)(d[at + j] + D(DqkSlots + table * DqkSlotStride + (level - 1) * 9 + first + j));
    }

    /// <summary>The spells of learn list 0 (the clerical spells; ten a level, 0 ends) become known for each of the seven levels with a slot.</summary>
    private void DqkLearnClerical(byte[] d)
    {
        for (int lv = 0; lv < 7; lv++)
            if (d[DqkRecord.ClericSlots + lv] != 0)
                for (int n = 0; n < 10 && D(DqkSpellLists + 10 * lv + n) is var id and not 0; n++)
                    DqkRecord.SetKnown(d, id, true);
    }

    /// <summary>
    /// 0x61ED7: the 36 slot bytes from 0x167 cleared; per class with a level (at most 29 counts): the cleric's <see cref="DqkClericSlots"/>; the
    /// knight from level 6, not the Crown's (order 1), the Sword's table or the Rose's; the paladin from 9, cleric levels 1 to 4; the ranger from 8, columns
    /// 1 to 4 druid and 5 to 8 mage; the mage by robe, one more of level 1, cut by Intelligence (0x61E92). The clerical spells of a level with slots are learned at once,
    /// the ranger's mage spells only where the druid level has a slot too. The first readied item of kind 0x81 doubles the mage's
    /// level 5.
    /// </summary>
    private void SlotsDqk(PodRecordView r, List<byte[]> items)
    {
        var d = r.Bytes;
        d.AsSpan(DqkRecord.ClericSlots, 36).Clear();
        for (int k = 0; k < 6; k++)
        {
            int lv = Math.Min(d[DqkRecord.Levels + k], (byte)0x1D);
            if (lv == 0)
                continue;
            switch (k)
            {
                case 0:
                    DqkClericSlots(d);
                    DqkLearnClerical(d);
                    break;
                case 1 when lv > 5 && d[DqkRecord.KnightOrder] != 1:
                    DqkAddSlots(d, d[DqkRecord.KnightOrder] == 2 ? 4 : 5, lv, DqkRecord.ClericSlots, 0, 7);
                    DqkLearnClerical(d);
                    break;
                case 3 when lv > 8:
                    DqkAddSlots(d, 10, lv, DqkRecord.ClericSlots, 0, 4);
                    for (int id = 1; id < 0x7F; id++)
                        if (SpellClass(id) == 0 && d[DqkRecord.ClericSlots + SpellLevel(id) - 1] != 0)
                            DqkRecord.SetKnown(d, id, true);
                    break;
                case 4:
                    if (lv > 7)
                    {
                        DqkAddSlots(d, 6, lv, DqkRecord.DruidSlots, 0, 4);
                        DqkAddSlots(d, 6, lv, DqkRecord.MageSlots, 4, 4);
                    }
                    for (int id = 1; id < 0x7F; id++)
                    {
                        int cls = SpellClass(id), at = SpellLevel(id) - 1;
                        if (cls is 1 or 2 && d[DqkRecord.DruidSlots + at] != 0 && (cls == 1 || d[DqkRecord.MageSlots + at] != 0))
                            DqkRecord.SetKnown(d, id, true);
                    }
                    break;
                case 5:
                    d[DqkRecord.MageSlots]++;
                    DqkAddSlots(d, d[DqkRecord.Robe] == 1 ? 7 : 8, lv, DqkRecord.MageSlots, 0, 9);
                    byte intelligence = d[DqkRecord.Abilities + 3];
                    for (int j = 0; j < 4; j++)
                        if (intelligence < 12 + 2 * j)
                            d[DqkRecord.MageSlots + 5 + j] = 0;
                    break;
            }
        }
        if (items.Any(it => it[0x3E] == 0x81 && it[0x34] != 0))
            d[DqkRecord.MageSlots + 4] *= 2;
    }

    private byte SpellClass(int id) => D(Spells + id * 16);

    private byte SpellLevel(int id) => D(Spells + id * 16 + 1);

    /// <summary>0x61CFF: the cleric's slots from the table of his deity (4 and below, or above), and Wisdom's: over 12 and 13 one more of level 1, over 14
    /// and 15 of level 2, over 16 of level 3, over 17 of level 4, where he has one; below 17 none of level 6, below 18 none of level 7.</summary>
    private void DqkClericSlots(byte[] d)
    {
        int lv = Math.Min(d[DqkRecord.Levels], (byte)0x1D);
        if (lv == 0)
            return;
        var slots = d.AsSpan(DqkRecord.ClericSlots, 7);
        slots.Clear();
        DqkAddSlots(d, DqkRecord.HighDeity(d) ? 1 : 0, lv, DqkRecord.ClericSlots, 0, 7);
        byte wisdom = d[DqkRecord.Abilities + 5];
        foreach (var (above, slot) in ((int, int)[])[(12, 0), (13, 0), (14, 1), (15, 1), (16, 2), (17, 3)])
            if (wisdom > above && slots[slot] != 0)
                slots[slot]++;
        if (wisdom < 17)
            slots[5] = 0;
        if (wisdom < 18)
            slots[6] = 0;
    }

    /// <summary>
    /// 0x624E1: to-hit 0x87 the best class' (levels count to 21), one more for deity 3, or 6 for a dwarf; the highest level 0x91; the attacks 0xB3 (knight, fighter, paladin 3
    /// from level 7, 4 from 13; the ranger 3 from 8, 4 from 15); slots, saves, the thief's skills; the item classes 0xBF, and a readied item none of them may use comes
    /// off unless it is cursed (<see cref="ItemOff"/>). A human's former levels count for the attacks and the thief's skills once he passed them.
    /// </summary>
    private void ClassDqk(PodRecordView r, List<byte[]> items)
    {
        var d = r.Bytes;
        d[DqkRecord.ToHit] = 0;
        byte best = 0;
        for (int k = 0; k < 7; k++)
        {
            byte lv = d[DqkRecord.Levels + k];
            d[DqkRecord.ToHit] = Math.Max(d[DqkRecord.ToHit], D(T.Thac0 + k * 0x16 + Math.Min(lv, (byte)0x15)));
            d[DqkRecord.HighestLevel] = Math.Max(d[DqkRecord.HighestLevel], lv);
            DqkAttacks(d, k, lv, ref best);
        }
        int deity = d[DqkRecord.Deity] | d[DqkRecord.Deity + 1] << 8, race = d[DqkRecord.Race];
        if (deity == 3 || (deity == 6 && race is 3 or 4))
            d[DqkRecord.ToHit]++;
        SlotsDqk(r, items);
        SavesOf(r, items);
        if (d[DqkRecord.Levels + 6] != 0)
            ThiefSkills(r);
        d[DqkRecord.ItemClasses] = 0;
        for (int k = 0; k < 7; k++)
            if (d[DqkRecord.Levels + k] != 0 || (d[DqkRecord.OldLevels + k] is var old and not 0 && old < d[DqkRecord.HighestLevel]))
                d[DqkRecord.ItemClasses] += D(T.ClassItemBits + k);
        foreach (var it in Equipment(r))
            if (it is not null && (Item(it[0x2E], 13) & d[DqkRecord.ItemClasses]) == 0 && it[0x36] == 0 && it[0x34] != 0)
            {
                it[0x34] = 0;
                if (it[0x3E] > 0x7F && _owners.TryGetValue(d, out var owner))
                    ItemOff?.Invoke(owner, it);
            }
        if (!PodTraining.DualClassActive(r))
            return;
        for (int k = 2; k < 7; k++)
            if (d[DqkRecord.OldLevels + k] is var old and not 0)
            {
                DqkAttacks(d, k, old, ref best);
                if (k == 6)
                    ThiefSkills(r);
            }
    }

    /// <summary>The rate one class gives; the best so far stands (<see cref="FaithfulAttackRate"/>: the last one written).</summary>
    private void DqkAttacks(byte[] d, int cls, byte level, ref byte best)
    {
        int three = cls is >= 1 and <= 3 ? 7 : cls == 4 ? 8 : 0xFF, four = cls == 4 ? 15 : 13;
        if (level < three)
            return;
        byte rate = level >= four ? (byte)4 : (byte)3;
        d[DqkRecord.Attacks] = best = FaithfulAttackRate ? rate : Math.Max(best, rate);
    }

    /// <summary>What a mage or ranger may choose from at training (0x5AE19 case 4): his robe's list (without the White robe the Red's), of the levels he has a mage slot in, not known yet.</summary>
    public IReadOnlyList<int> DqkLearnable(ReadOnlySpan<byte> record)
    {
        var list = new List<int>();
        int at = DqkSpellLists + 0x5A * (record[DqkRecord.Robe] == 1 ? 1 : 2);
        for (int level = 0; level < 9; level++)
            if (record[DqkRecord.MageSlots + level] != 0)
                for (int n = 0; n < 10 && D(at + 10 * level + n) is var id and not 0; n++)
                    if (!DqkRecord.Knows(record, id))
                        list.Add(id);
        return list;
    }

    /// <summary>The end of Create's page (0x3C6CA): the thief's skills, to-hit and item classes of the first level, and the saves.</summary>
    internal void DqkFirstValues(EclCharacter c)
    {
        var d = c.Record;
        if (d[DqkRecord.Levels + 6] != 0)
            ThiefSkills(c);
        (d[DqkRecord.ToHit], d[DqkRecord.ItemClasses]) = (0, 0);
        for (int k = 0; k < 7; k++)
            if (d[DqkRecord.Levels + k] is var lv and not 0)
            {
                d[DqkRecord.ToHit] = Math.Max(d[DqkRecord.ToHit], D(T.Thac0 + k * 0x16 + lv));
                d[DqkRecord.ItemClasses] += D(T.ClassItemBits + k);
            }
        SavesOf(d, c.Items);
    }

    /// <summary>Create's first slots and spells (0x3BF50): the cleric's of level 1 with all the clerical spells of level 1, the mage's one with six spells.</summary>
    internal void DqkFirstSlots(EclCharacter c)
    {
        var d = c.Record;
        if (d[DqkRecord.Levels] != 0)
        {
            DqkClericSlots(d);
            for (int n = 0; n < 10 && D(DqkSpellLists + n) is var id and not 0; n++)
                DqkRecord.SetKnown(d, id, true);
        }
        if (d[DqkRecord.Levels + 5] == 0)
            return;
        d[DqkRecord.MageSlots] = 1;
        foreach (int id in (int[])[11, 12, 15, 16, 18, 19])
            DqkRecord.SetKnown(d, id, true);
    }

    /// <summary>All slots built again from levels, order, robe, deity and abilities (0x61ED7), as at the end of Modify.</summary>
    public void DqkSlotsOf(EclCharacter c) => SlotsDqk(c.Record, c.Items);

    /// <summary>A mage's level 5 slots without the doubling item (0x5E2A7, kind 1): his robe's row at his level (1 to 29).</summary>
    internal static byte DqkMageFifth(PodRecordView r, Func<int, byte> ds) =>
        ds(DqkSlots + ds(DqkSlotMap + (r.Bytes[DqkRecord.Robe] == 1 ? 7 : 8)) * DqkSlotStride + (Math.Clamp((int)Level(r, 5), 1, 29) - 1) * 9 + 4);
}

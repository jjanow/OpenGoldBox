using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's spell-slot recalculation, PoD <c>tpov_0102:0000</c>(record) (Curse <c>tpov_00fe:000f</c>; run
/// by Modify's Keep and the class recalculation; docs/re/pod-start-menu.md section 6), with the class level PoD
/// <c>tpov_0102:1276</c>, the cleric's slots PoD <c>tpov_0102:0594</c> and the magic-user's high-level cut PoD
/// <c>tpov_0102:06d7</c>. Read from the program and confirmed by <c>tools/scripts/pod_level_stats_oracle.py</c>
/// (<c>PodLevelStatsTests</c>). All sums are byte adds (they wrap).
/// </summary>
public sealed class PodLevelStats(byte[] ds)
{
    /// <summary>The spell table (DS:651A + 16·k, k 1..0x7E): byte 0 the class list (0 cleric, 1 druid, 2
    /// magic-user), byte 1 the level.</summary>
    public const int SpellTable = 0x651A, SpellCount = 0x7E;

    public const int Slots = 0x17D, Known = 0xB2;

    /// <summary>
    /// PoD <c>tpov_0102:1276</c>(class, record): the level in class <paramref name="cls"/> (0x151 + k), or the former
    /// level (0x158 + k) when higher and the human's class change is behind it (PoD <c>tpov_0102 @0c12</c>:
    /// <see cref="PodTraining.DualClassActive"/>).
    /// </summary>
    public static byte ClassLevel(PodRecordView r, int cls)
    {
        byte now = r[0x151 + cls];
        byte old = PodTraining.DualClassActive(r) ? r[0x158 + cls] : (byte)0;
        return now <= old ? old : now;
    }

    /// <summary>
    /// PoD <c>tpov_0102:0594</c>: with a cleric level (capped at 0x1D), slots 0x17D..0x183 := DS:71D4[9·level + i];
    /// Wisdom (0x15) above 12 and 13 adds 1 each to a first-level slot that is not 0, above 14 and 15 to the second,
    /// above 16 to the third, above 17 to the fourth; Wisdom below 17 clears 0x182, below 18 clears 0x183.
    /// </summary>
    public void ClericSlots(PodRecordView r)
    {
        int lv = ClassLevel(r, 0);
        if (lv == 0)
            return;
        if (lv > 0x1D)
            lv = 0x1D;
        for (int i = 1; i <= 7; i++)
            r[0x17C + i] = ds[lv * 9 + i + 0x71D4];
        byte wis = r[0x15];
        void Bump(int at) { if (r[at] != 0) r[at]++; }
        if (wis > 0xC) Bump(0x17D);
        if (wis > 0xD) Bump(0x17D);
        if (wis > 0xE) Bump(0x17E);
        if (wis > 0xF) Bump(0x17E);
        if (wis > 0x10) Bump(0x17F);
        if (wis > 0x11) Bump(0x180);
        if (wis < 0x11) r[0x182] = 0;
        if (wis < 0x12) r[0x183] = 0;
    }

    /// <summary>PoD <c>tpov_0102:06d7</c>: Intelligence (0x13) below 12, 14, 16, 18 clears the magic-user's slots
    /// 0x194, 0x195, 0x196, 0x197.</summary>
    public static void MageCut(PodRecordView r)
    {
        byte i = r[0x13];
        if (i < 0xC) r[0x194] = 0;
        if (i < 0xE) r[0x195] = 0;
        if (i < 0x10) r[0x196] = 0;
        if (i < 0x12) r[0x197] = 0;
    }

    private void LearnAll(PodRecordView r, Func<int, int, bool> has)
    {
        for (int k = 1; k <= SpellCount; k++)
        {
            int cls = ds[SpellTable + 16 * k], level = ds[SpellTable + 16 * k + 1];
            if (has(cls, level))
                r[Known + k] = 1;
        }
    }

    /// <summary>
    /// PoD <c>tpov_0102:0000</c>: the 0x1B slot bytes from 0x17D cleared; per class k 0..6 with a level (capped at
    /// 0x1D): cleric (0) <see cref="ClericSlots"/> and every cleric spell (table class 0) whose level has a slot
    /// (0x17C + level) known (0xB2 + spell := 1); paladin (3) above level 8 adds DS:755B[9·level + i] to 0x17D..0x180
    /// and learns the cleric spells the same way; ranger (4) above 7 adds DS:7688[9·level + i] (i 1..3) to 0x186..0x188
    /// and (i 5..6) to 0x18F..0x190, and learns the druid spells (class 1, slot 0x185 + level) and the magic-user's
    /// (class 2, slot 0x18E + level); magic-user (5) adds DS:77B5[9·level + i] (i 1..9) to 0x18F..0x197, then
    /// <see cref="MageCut"/>. Last, every item readied (0x34 ≠ 0) of type 0x81 (0x3E) doubles slot 0x193.
    /// </summary>
    public void Recalc(EclCharacter c)
    {
        PodRecordView r = c.Record;
        r.Clear(Slots, 0x1B);
        for (int k = 0; k <= 6; k++)
        {
            int lv = ClassLevel(r, k);
            if (lv > 0x1D)
                lv = 0x1D;
            if (lv == 0)
                continue;
            switch (k)
            {
                case 0:
                    ClericSlots(r);
                    LearnAll(r, (cls, level) => cls == 0 && r[(byte)level + 0x17C] != 0);
                    break;
                case 3 when lv > 8:
                    for (int i = 1; i <= 4; i++)
                        r[0x17C + i] += ds[lv * 9 + i + 0x755B];
                    LearnAll(r, (cls, level) => cls == 0 && r[(byte)level + 0x17C] != 0);
                    break;
                case 4 when lv > 7:
                    for (int i = 1; i <= 3; i++)
                        r[0x185 + i] += ds[lv * 9 + i + 0x7688];
                    for (int i = 5; i <= 6; i++)
                        r[0x18E + (i - 4)] += ds[lv * 9 + i + 0x7688];
                    LearnAll(r, (cls, level) => (cls == 1 && r[(byte)level + 0x185] != 0)
                        || (cls == 2 && r[(byte)level + 0x18E] != 0));
                    break;
                case 5:
                    for (int i = 1; i <= 9; i++)
                        r[0x18E + i] += ds[lv * 9 + i + 0x77B5];
                    MageCut(r);
                    break;
            }
        }
        foreach (var item in c.Items)
            if (item[0x3E] == 0x81 && item[0x34] != 0)
                r[0x193] += r[0x193];
    }
}

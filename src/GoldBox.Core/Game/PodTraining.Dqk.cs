using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// The Dark Queen of Krynn's experience and training (docs/re/dqk-party.md sections 2 and 4), on Pools' class.
public sealed partial class PodTraining
{
    /// <summary>DS:0852, 19 levels (0 to 18) of eleven rows; DS:028C, each row's step above level 17.</summary>
    private const int DqkExperience = 0x0852, DqkExperienceStride = 0x4C, DqkIncrements = 0x028C;

    private bool Dqk => ReferenceEquals(T, PodTables.Dqk);

    /// <summary>0x0BB19: the experience row of class <paramref name="cls"/>: cleric 0, or 1 with a deity above 4; fighter 2; knight 3 to 5 by order; ranger 6; mage 7 with the
    /// White robe, else 8; thief 9; paladin 10. A knight without an order (1 to 3) leaves the program's result unset: the Crown's row here.</summary>
    public static int DqkRow(ReadOnlySpan<byte> record, int cls) => cls switch
    {
        0 => DqkRecord.HighDeity(record) ? 1 : 0,
        1 => record[DqkRecord.KnightOrder] is 2 or 3 ? 2 + record[DqkRecord.KnightOrder] : 3,
        2 => 2,
        3 => 10,
        4 => 6,
        5 => record[DqkRecord.Robe] == 1 ? 7 : 8,
        _ => 9,
    };

    /// <summary>
    /// The experience at which <paramref name="record"/>'s class <paramref name="cls"/> reaches <paramref name="level"/>. Pools' depends on the class alone; Dark Queen's
    /// (0x62B8C) on deity, order and robe too: the table to level 17, then the row's increment a level, never above 40.
    /// </summary>
    public int ExperienceFor(PodRecordView record, int cls, byte level)
    {
        if (!Dqk)
            return ExperienceFor(cls, level);
        if (level > TopLevel)
            return 0x7FFFFFFF;
        int row = DqkRow(record.Bytes, cls), at = DqkExperience + row * DqkExperienceStride;
        return level < 18 ? Long(at + 4 * level) : unchecked(Long(at + 4 * 17) + (level - 17) * Long(DqkIncrements + 4 * row));
    }

    /// <summary>The highest level of a knight of the Sword (or order 4) at training, where the Rose has 40 (0x3F5B0).</summary>
    private const int SwordLimit = 18;

    /// <summary>True: the ready flag as 0x0BBC5 works it out, which frees only the Rose from the race table; false: by the limits training goes by, so that a
    /// half-elf Sword knight of 10 to 17 shows as ready too (original-bugs.md).</summary>
    public bool FaithfulReadyFlag { get; init; }

    /// <summary>The classes taught where the party is (Dark Queen's game byte 0x30, the bits of <see cref="Bit"/>). Null: all of them.</summary>
    public Func<byte>? Hall { get; init; }

    /// <summary>What stops a class at training in this program's game: <see cref="AtLimit"/>, or Dark Queen's: the knights of the Sword and the Rose by order, everyone
    /// else the race table DS:17DC (0x3F5F6), whose human row holds with <see cref="RaceLimitCheat"/> on.</summary>
    public bool Limited(PodRecordView r, int cls, byte level)
    {
        if (!Dqk)
            return AtLimit(r, cls, level);
        if (cls == 1 && r.Bytes[DqkRecord.KnightOrder] is var order and >= 2 and <= 4)
            return level >= (order == 3 ? TopLevel : SwordLimit);
        return level >= DqkRaceLimit(r, cls);
    }

    private byte DqkRaceLimit(PodRecordView r, int cls) => D(T.RaceLimits + (RaceLimitCheat.Ignored ? 6 : r.Bytes[DqkRecord.Race]) * 7 + cls);

    /// <summary>0x0BBC5: a class below level 40 and its limit has the experience for the next level.</summary>
    private bool DqkCanTrain(PodRecordView r)
    {
        int xp = RecordXp(r);
        for (int k = 0; k < 7; k++)
        {
            byte level = r.Bytes[DqkRecord.Levels + k];
            if (level is 0 or >= TopLevel)
                continue;
            int next = ExperienceFor(r, k, (byte)(level + 1));
            bool limited = !FaithfulReadyFlag ? Limited(r, k, level)
                : !(k == 1 && r.Bytes[DqkRecord.KnightOrder] == 3) && level >= DqkRaceLimit(r, k);
            if (next > 0 && next <= xp && !limited)
                return true;
        }
        return false;
    }

    /// <summary>
    /// The first half of 0x3F512: every class below its limit with the experience for its next level is marked, taught here or not; the cut is one below the highest
    /// "level after next" he has the experience for. None of his classes taught here, or no marked one: refused. The program's second pass, which looks up
    /// the dearest marked class with the level of the last one, takes experience from multi-class characters at every training; it runs only with
    /// <see cref="CutBeforeQuestion"/> (original-bugs.md, DQK-B3).
    /// </summary>
    private Checked DqkCheck(EclCharacter c, bool creating, int? counted)
    {
        PodRecordView r = c.Record;
        var d = r.Bytes;
        if ((d[DqkRecord.Status] | d[DqkRecord.Status + 1]) != 0)
            return new(Refusal.NotConscious, 0, false);
        byte held = 0, marked = 0, last = 0, hall = Hall?.Invoke() ?? 0xFF;
        int cap = 0, xp = counted ?? RecordXp(r);
        for (int k = 0; k < 7; k++)
        {
            byte level = d[DqkRecord.Levels + k];
            if (level == 0)
                continue;
            held += Bit(k);
            last = level;
            if (Limited(r, k, level) || ExperienceFor(r, k, (byte)(level + 1)) is var next && (next > xp || next <= 0))
                continue;
            marked += Bit(k);
            int after = ExperienceFor(r, k, (byte)(level + 2));
            if (after > 0 && after <= xp && cap < after)
                cap = after - 1;
        }
        if (!creating && CutBeforeQuestion)
        {
            int best = 0, dearest = 0;
            for (int k = 0; k < 7; k++)
                if ((Bit(k) & marked) != 0 && ExperienceFor(r, k, (byte)(last + 1)) is var v && best < v)
                    (best, dearest) = (v, k);
            if (best > 0 && ExperienceFor(r, dearest, (byte)(last + 2)) is var after && after > 0 && after <= xp && cap < after)
                cap = after - 1;
            if (cap > 0 && cap < xp)
                SetXp(r, cap);
        }
        if ((held & hall) == 0 && !creating)
            return new(Refusal.NotTaught, 0, true);
        if ((marked & hall) == 0)
        {
            d[DqkRecord.CanTrain] = 0;
            return new(creating ? Refusal.None : Refusal.NotEnoughXp, 0, true);
        }
        return new(Refusal.None, marked, false, creating || CutBeforeQuestion || cap >= xp ? 0 : cap);
    }

    /// <summary>
    /// 0x3F512 whole, as <see cref="Train"/>: the page names only the classes taught here, but all marked ones rise. The mage whose level rose, and the ranger above 8 whose
    /// level rose, choose a spell; in Create the mage gets <see cref="DqkCreationSpells"/>. The program's free training (DS:BD92) is left out: nothing in it sets the switch.
    /// </summary>
    private (Checked Checked, bool Trained) DqkTrain(EclCharacter c, bool creating, Func<int, int> random,
        Action<EclCharacter> classRecalc, IPodTrainingCalls? calls, TrainingVisit visit)
    {
        PodRecordView r = c.Record;
        var d = r.Bytes;
        int counted = visit.Counted(c);
        var check = DqkCheck(c, creating, counted);
        if (check.Refusal != Refusal.None)
            calls?.Refused(check.Refusal);
        if (check.Refusal != Refusal.None || check.Out)
            return (check, false);
        if (!creating)
        {
            if (calls is null || !calls.Ask(c, Lines(c, (byte)(check.Mask & (Hall?.Invoke() ?? 0xFF)))))
                return (check, false);
            calls.Congratulated();
        }
        visit.Cut(c, check.Cap);
        byte mage = d[DqkRecord.Levels + 5], ranger = d[DqkRecord.Levels + 4], count = 0;
        d[DqkRecord.ItemClasses] = 0;
        for (int k = 0; k < 7; k++)
            if (d[DqkRecord.Levels + k] != 0)
            {
                count++;
                if ((Bit(k) & check.Mask) != 0)
                    d[DqkRecord.Levels + k]++;
            }
        classRecalc(c);
        if (creating)
            foreach (int id in DqkCreationSpells(d[DqkRecord.Robe], d[DqkRecord.Levels + 5]))
                DqkRecord.SetKnown(d, id, true);
        else if (d[DqkRecord.Levels + 5] > mage || (d[DqkRecord.Levels + 4] > 8 && d[DqkRecord.Levels + 4] > ranger))
        {
            int spell;
            bool more;
            do
                (spell, more) = calls!.Learn(c);
            while (spell == 0 && more);
            if (spell != 0)
                DqkRecord.SetKnown(d, spell, true);
        }
        HitPoints(c, count, check.Mask, random);
        d[DqkRecord.CanTrain] = CanTrain(r) ? (byte)1 : (byte)0;
        if (!creating)
            visit.Done(c, check.Cap, counted);
        return (check, true);
    }

    /// <summary>The spells a mage of <paramref name="robe"/> (1 White) gets without a choice when Create raises him to <paramref name="level"/> (0x3F6FC).</summary>
    public static int[] DqkCreationSpells(byte robe, byte level) => (robe == 1, level) switch
    {
        (true, 3) => [29, 33, 34],
        (true, 5) => [46, 47, 51],
        (true, 7) => [81, 82, 85, 87],
        (false, 3) => [30, 31, 32, 34],
        (false, 5) => [45, 47, 48, 50],
        (false, 7) => [83, 84, 85, 87],
        _ => [],
    };

    // ---- the next knight's order -----------------------------------------------------------------------------------
    /// <summary>DS:7D98 and DS:7DA4: the least Strength, Intelligence, Wisdom, Dexterity, Constitution and Charisma of a knight of the Sword and of the Rose.</summary>
    private static readonly byte[] SwordAbilities = [12, 9, 13, 9, 10, 3], RoseAbilities = [15, 10, 13, 12, 15, 3];

    /// <summary>0x487F2's answer: may this knight take the next order? None: no knight, or one of the Rose already.</summary>
    public CokTraining.Knighthood Knight(PodRecordView r)
    {
        var d = r.Bytes;
        byte level = d[DqkRecord.Levels + 1];
        if (level == 0 || d[DqkRecord.KnightOrder] is not (1 or 2))
            return CokTraining.Knighthood.None;
        bool crown = d[DqkRecord.KnightOrder] == 1;
        int row = crown ? 4 : 5, least = crown ? 3 : 4; // the Sword's level 3 (DS:098E), the Rose's level 4 (DS:09DE)
        if (level < least || RecordXp(r) < Long(DqkExperience + row * DqkExperienceStride + 4 * least))
            return CokTraining.Knighthood.TooLow;
        var minimum = crown ? SwordAbilities : RoseAbilities;
        for (int a = 0; a < 6; a++)
            if (d[DqkRecord.Abilities + 2 * a] < minimum[a])
                return CokTraining.Knighthood.Abilities;
        return CokTraining.Knighthood.Qualifies;
    }

    /// <summary>
    /// 0x48710: the next order. Levels fall until the experience pays for them in the new order; each takes a share of the rolled hit points
    /// (rolled / (level + 1) and the Constitution bonus below level 10, 2 from 10 up). Then the class pass and the ready flag.
    /// </summary>
    public void Advance(EclCharacter c, Action<EclCharacter> classRecalc)
    {
        PodRecordView r = c.Record;
        var d = c.Record;
        d[DqkRecord.KnightOrder]++;
        while (d[DqkRecord.Levels + 1] is > 0 and var level && RecordXp(r) < ExperienceFor(r, 1, level))
        {
            d[DqkRecord.Levels + 1]--;
            int share = level < 10 ? c.HpRolled / (level + 1) : 2, con = level < 10 ? PodModify.ConAdjust(r, 1) : 0;
            // the program's bytes wrap below 0: a knight with few rolled hit points left would get about 250, or a maximum of 0 (original-bugs.md)
            c.HpRolled = ByteHp ? (byte)(c.HpRolled - share) : Math.Max(0, c.HpRolled - share);
            c.HpMax = ByteHp ? (byte)(c.HpMax - share - con) : Math.Max(1, c.HpMax - share - con);
            c.Hp = Math.Min(c.Hp, c.HpMax);
        }
        classRecalc(c);
        d[DqkRecord.CanTrain] = CanTrain(r) ? (byte)1 : (byte)0;
    }
}

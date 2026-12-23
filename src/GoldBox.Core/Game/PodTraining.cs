using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of PoD's training routine <c>tpov_0075:4638</c> at the start menu's Train (DS:AE87 = 0): the
/// Client draws and asks, the oracle test logs them as <c>pod_train_oracle.py</c> traps them.</summary>
public interface IPodTrainingCalls
{
    /// <summary>PoD <c>tpov_00aa @3594</c>: the one-line menu before training (its first word goes on); false ends Train
    /// with nothing done.</summary>
    bool Gate();

    /// <summary>PoD <c>root @54b0(text, 14, 0)</c>: a refusal on the bottom line.</summary>
    void Refused(PodTraining.Refusal why);

    /// <summary>The page (PoD <c>root @1637(22, 38, 1, 1)</c> clears the window, <c>tpov_00ec @1c22</c> the name at row
    /// 4, then the header and one line per class raised, <c>root @4b44</c>) and the question <c>tpov_0108 @2254</c>:
    /// true on Yes.</summary>
    bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines);

    /// <summary>PoD <c>tpov_00ec @1aac</c>: the congratulation after Yes.</summary>
    void Congratulated();

    /// <summary>PoD's learn list <c>tpov_00aa @30f3(more, picked, 4, 4)</c>: the spell picked (0: none) and whether
    /// the list had spells (asked again while it has and none was picked).</summary>
    (int Spell, bool More) Learn(EclCharacter c);

    /// <summary>PoD <c>tpov_00ec @27c1</c>: the member carries an effect of this id.</summary>
    bool HasEffect(EclCharacter c, byte id);

    /// <summary>PoD <c>tpov_00e2 @13e5(0, 0xFF, 0, id, creature)</c>: the effect added (permanent).</summary>
    void AddEffect(EclCharacter c, byte id);
}

/// <summary>
/// Pools of Darkness v1.10's training routine <c>tpov_0075:4638</c> (GAME.OVR 0x18718), ported whole
/// (docs/re/pod-start-menu.md section 5), with the routines it runs: the experience table <c>tpov_0102:12d1</c>, the
/// hit-point roll <c>tpov_00aa @36ba</c> (raise path) and its Constitution bonus <c>tpov_00aa:363b</c>, the dual-class
/// test <c>tpov_0102:0c12</c> / <c>:0ba1</c> and the can-train flag <c>tpov_00ec:38fa</c>. SotSB's routine
/// (<c>tpov_00ef:4a8e</c>, <see cref="SotsbTraining"/>) on PoD's 510-byte record, without the hall's class mask, free
/// training and the drain bytes; level 40 is the top of every class; the experience of levels 12..40 is a base plus
/// a step per level. Train runs it at the start menu (DS:AE87 = 0), Create with DS:AE87 = 1 (no gate, page or
/// question). Confirmed under emulation: <c>tools/scripts/pod_train_oracle.py</c>, <c>PodTrainingTests</c>.
/// </summary>
public sealed partial class PodTraining
{
    /// <summary>PoD DS offsets: the class bits (7 bytes), the name levels (7), the hit dice count (7) and sides (7), the
    /// Constitution hit-point bonus (by Con), the experience table of levels 0..11 (class × 0x12D + level × 4, longs;
    /// level 11's cell is the base of the levels after it), the step per level past 11 (class × 4, longs), the race
    /// level limits of the can-train flag (race × 7 + class).</summary>
    public const int ClassBits = 0x6DB9, NameLevels = 0x6DC9, HpDiceCount = 0x6DD0, HpDiceSides = 0x6DD7, ConHp = 0x719C,
        Experience = 0x71AE, ExperienceStride = 0x12D, ExperienceStep = 0x6EDB, RaceLimits = 0x7CDE;

    /// <summary>PoD DS:0E57 + 27·class: the class names (string[26]) the page's lines end with.</summary>
    public const int ClassNames = 0x0E57;

    /// <summary>The highest level of every class (a level-40 class is not raised).</summary>
    public const byte TopLevel = 40;

    /// <summary>The refusals (CS strings of <c>tpov_0075</c>).</summary>
    public enum Refusal { None, NotConscious, NotEnoughXp, NotTaught }

    private readonly byte[] _ds;

    /// <summary>The program's data segment (offset 0 on; the tables above).</summary>
    /// <param name="tables">Where they lie; null = Pools'.</param>
    public PodTraining(ReadOnlySpan<byte> ds, PodTables? tables = null)
    {
        _ds = ds.ToArray();
        T = tables ?? PodTables.Pod;
    }

    /// <summary>Where this segment's level tables lie.</summary>
    public PodTables T { get; }

    /// <summary>
    /// The program cuts the experience to the cap (one below the next level's threshold after the raise) before the
    /// question, so the excess is lost on No. As SotSB (decided, user, s156): the cut is made only when the character
    /// trains (on Yes; original-bugs.md). True: the program's order (the oracle).
    /// </summary>
    public bool CutBeforeQuestion { get; init; }

    /// <summary>True: PoD <c>tpov_00aa @36ba</c>'s unsigned division of a negative Constitution bonus (the oracle);
    /// false (the engine): a signed division (original-bugs.md).</summary>
    public bool FaithfulConDivision { get; init; }

    /// <summary>The program's byte HP sums (a maximum past 255 wraps), for the oracle tests; off, the HP are int
    /// (wide-hp.md section 3).</summary>
    public bool ByteHp { get; init; }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;

    private int Long(int at) => D(at) | D(at + 1) << 8 | D(at + 2) << 16 | D(at + 3) << 24;

    private static sbyte S(byte b) => unchecked((sbyte)b);

    /// <summary>
    /// PoD <c>tpov_0102:12d1(record, level, class)</c>: the experience at which class <paramref name="cls"/> reaches
    /// <paramref name="level"/> (a byte): 0x7FFFFFFF from 41 on; levels 0..11 from the table DS:71AE; levels 12..40 the
    /// level-11 cell plus (level − 11) × DS:6EDB[class] (a long product, wrapping).
    /// </summary>
    public int ExperienceFor(int cls, byte level)
    {
        if (level >= 0x29)
            return 0x7FFFFFFF;
        if (Dqk)
            throw new InvalidOperationException("Dark Queen's experience depends on the record: ExperienceFor(record, class, level)");
        int row = S((byte)cls) * ExperienceStride;
        if (level < 12)
            return Long((ushort)(row + level * 4 + Experience));
        int bas = Long((ushort)(row + Experience + 11 * 4)), step = Long((ushort)(S((byte)cls) * 4 + ExperienceStep));
        return unchecked(bas + (level - 11) * step);
    }

    private static int RecordXp(PodRecordView r) => r[0x172] | r[0x173] << 8 | r[0x174] << 16 | r[0x175] << 24;

    private static void SetXp(PodRecordView r, int v)
    {
        r[0x172] = (byte)v;
        r[0x173] = (byte)(v >> 8);
        r[0x174] = (byte)(v >> 16);
        r[0x175] = (byte)(v >> 24);
    }

    /// <summary>The class bit of class <paramref name="cls"/> (0 cleric … 6 thief).</summary>
    public byte Bit(int cls) => D(T.ClassBits + cls);

    /// <summary>
    /// PoD's demi-human limits inside <c>tpov_0075:4638</c> (by PoD's race byte 0xAD: 0 elf, 1 half-elf, 2 dwarf, 3
    /// gnome, 4 halfling; SotSB's codes less one), the class, its level and Str 0x11 / Int 0x13; and level 40 for every
    /// race. Exact level tests, as the program.
    /// </summary>
    public static bool AtRaceLimit(PodRecordView r, int cls, byte level)
    {
        if (level == TopLevel)
            return true;
        if (r.IsDqk)
            throw new InvalidOperationException("Dark Queen's limits are in her tables: Limited(record, class, level)");
        byte str = r[0x11], intl = r[0x13];
        switch (r[0xAD])
        {
            case 2:
                return cls == 2 && (level == 9 || (level == 8 && str == 17) || (level == 7 && str < 17));
            case 0:
                return (cls == 2 && (level == 7 || (level == 6 && str == 17) || (level == 5 && str < 17)))
                    || (cls == 5 && (level == 11 || (level == 9 && intl < 17) || (level == 10 && intl == 17)));
            case 3:
                return (cls == 2 && (level == 6 || (level == 5 && str < 18))) || (cls == 0 && level > 6);
            case 1:
                if (cls == 0 && level == 5)
                    return true;
                return ((cls == 2 || cls == 4) && (level == 8 || (level == 7 && str == 17) || (level == 6 && str < 17)))
                    || (cls == 5 && (level == 8 || (level == 7 && intl == 17) || (level == 6 && intl < 17)));
            case 4:
                return cls == 2 && (level == 6 || (level == 5 && str == 17) || (level == 4 && str < 17));
            default:
                return false;
        }
    }

    /// <summary>What stops a class at training: level 40, and the race's limit (<see cref="AtRaceLimit"/>) unless the limits are
    /// ignored (<see cref="RaceLimitCheat"/>).</summary>
    public static bool AtLimit(PodRecordView r, int cls, byte level) => level == TopLevel || RaceLimitCheat.Stops(AtRaceLimit(r, cls, level));

    /// <summary>The checks' answer: the refusal, the classes raised (DS class bits), whether DS:AE84 was set (Create's
    /// loop ends on it), the experience cut pending until Yes (0: none).</summary>
    public readonly record struct Checked(Refusal Refusal, byte Mask, bool Out, int Cap = 0);

    /// <summary>
    /// The first half of PoD <c>tpov_0075:4638</c>: the status test (0x1ED); per held class not at its limit whose next
    /// level's experience is reached, the class joins the raise and the cap is noted (one below the highest of the
    /// class's level after next and every held class's next level, when the experience reaches it); at the start menu
    /// (<paramref name="creating"/> false) the class with the highest next threshold (read at the <b>last held
    /// class's</b> level, as the program) joins again with its cap; the cut to the cap; no raise: DS:AE84 and, at the
    /// start menu, the not-enough-experience refusal. <paramref name="counted"/>: the experience to go by
    /// (<see cref="TrainingVisit.Counted"/>; null: the record's).
    /// </summary>
    public Checked Check(EclCharacter c, bool creating, int? counted = null)
    {
        if (Dqk)
            return DqkCheck(c, creating, counted);
        PodRecordView r = c.Record;
        if (r[0x1ED] != 0)
            return new(Refusal.NotConscious, 0, false);
        byte raise = 0, last = 0;
        int cap = 0;
        int xp = counted ?? RecordXp(r);
        for (int k = 0; k < 7; k++)
        {
            byte level = r[0x151 + k];
            if (level == 0)
                continue;
            last = level;
            if (AtLimit(r, k, level))
                continue;
            if (ExperienceFor(r, k, unchecked((byte)(level + 1))) > xp)
                continue;
            raise += Bit(k);
            int after = ExperienceFor(r, k, unchecked((byte)(level + 2)));
            for (int j = 0; j < 7; j++)
                if (r[0x151 + j] != 0)
                {
                    int v = ExperienceFor(r, j, unchecked((byte)(r[0x151 + j] + 1)));
                    if (after < v)
                        after = v;
                }
            if (after <= xp && cap < after)
                cap = after - 1;
        }
        if (!creating)
        {
            int best = 0, bestClass = 0;
            for (int k = 0; k < 7; k++)
                if ((Bit(k) & raise) != 0)
                {
                    int v = ExperienceFor(r, k, unchecked((byte)(last + 1)));
                    if (best < v)
                    {
                        best = v;
                        bestClass = k;
                    }
                }
            if (best > 0)
            {
                raise |= Bit(bestClass);
                int after = ExperienceFor(r, bestClass, unchecked((byte)(last + 2)));
                if (after > 0 && after <= xp && cap < after)
                    cap = after - 1;
            }
        }
        int pending = 0;
        if (cap > 0 && !creating)
        {
            if (CutBeforeQuestion)
                SetXp(r, cap);
            else
                pending = cap;
        }
        if (raise == 0)
            return new(creating ? Refusal.None : Refusal.NotEnoughXp, 0, true);
        return new(Refusal.None, raise, false, pending);
    }

    /// <summary>The page's lines: each held class in <paramref name="mask"/> with its new level (level + 1).</summary>
    public IReadOnlyList<(int Class, int Level)> Lines(EclCharacter c, byte mask)
    {
        var lines = new List<(int, int)>();
        for (int k = 0; k < 7; k++)
            if (c.PoolsRecord[0x151 + k] != 0 && (Bit(k) & mask) != 0)
                lines.Add((k, (byte)(c.PoolsRecord[0x151 + k] + 1)));
        return lines;
    }

    /// <summary>
    /// PoD <c>tpov_0075:4638</c> whole: at the start menu the gate; <see cref="Check"/>; at the start menu the page and
    /// question; then the level-up: each held class in the mask +1, 0x17B cleared, the class recalculation
    /// <paramref name="classRecalc"/> (<c>tpov_0102 @02f5</c>); at the start menu the learn list when the magic-user
    /// level rose or the ranger is above 8, and the ranger / paladin effects (0x69 / 8) added again when a dual-classed
    /// human's new class passed the old (<see cref="DualClassActive"/>); then the hit points <see cref="HitPoints"/>
    /// when 0x139 &lt; 0x138, and 0x1EC := <see cref="CanTrain"/>. Returns the checks' answer and whether the level-up ran.
    /// <paramref name="visit"/>: the visit, whose option keeps the experience above the cap (null: it is cut on Yes).
    /// </summary>
    public (Checked Checked, bool Trained) Train(EclCharacter c, bool creating, Func<int, int> random,
        Action<EclCharacter> classRecalc, IPodTrainingCalls? calls, TrainingVisit? visit = null)
    {
        PodRecordView r = c.Record;
        if (!creating && (calls is null || !calls.Gate()))
            return (new(Refusal.None, 0, false), false);
        visit ??= new();
        if (Dqk)
            return DqkTrain(c, creating, random, classRecalc, calls, visit);
        int counted = visit.Counted(c);
        var check = Check(c, creating, counted);
        if (check.Refusal != Refusal.None)
        {
            calls?.Refused(check.Refusal); // the status refusal is said in Create too
            return (check, false);
        }
        if (check.Out)
            return (check, false);
        byte mask = check.Mask;
        if (!creating)
        {
            if (calls is null || !calls.Ask(c, Lines(c, mask)))
                return (check, false);
            calls.Congratulated();
        }
        visit.Cut(c, check.Cap); // only now that the character trains (CutBeforeQuestion false), unless it is kept
        byte count = 0;
        byte mage = r[0x156];
        r[0x17B] = 0;
        for (int k = 0; k < 7; k++)
        {
            if (r[0x151 + k] == 0)
                continue;
            count++;
            if ((Bit(k) & mask) != 0)
                r[0x151 + k]++;
        }
        classRecalc(c);
        if (!creating && calls is not null)
        {
            if (mage < r[0x156] || r[0x155] > 8)
            {
                int spell;
                while (true)
                {
                    (spell, bool more) = calls.Learn(c);
                    if (spell != 0 || !more)
                        break;
                }
                if ((byte)spell != 0)
                    r[0xB2 + (byte)spell] = 1;
            }
            if (DualClassActive(r))
            {
                if (r[0x15C] != 0 && !calls.HasEffect(c, 0x69))
                    calls.AddEffect(c, 0x69);
                if (r[0x15B] != 0 && !calls.HasEffect(c, 8))
                    calls.AddEffect(c, 8);
            }
        }
        if (r[0x139] < r[0x138])
            HitPoints(c, count, mask, random);
        r[0x1EC] = CanTrain(r) ? (byte)1 : (byte)0;
        if (!creating)
            visit.Done(c, check.Cap, counted);
        return (check, true);
    }

    /// <summary>PoD <c>tpov_0102:0ba1</c>: a human's (race 5) first held class level (of 0..5, else the thief's);
    /// 0 for the other races.</summary>
    public static byte FirstHumanLevel(PodRecordView r)
    {
        if (!r.IsHuman)
            return 0;
        int k = 0;
        while (k < 6 && r[0x151 + k] == 0)
            k++;
        return r[0x151 + k];
    }

    /// <summary>PoD <c>tpov_0102:0c12</c>: the human's first held class is above 0x139, the level at the class change
    /// (the dual class's old classes active again).</summary>
    public static bool DualClassActive(PodRecordView r) => r[0x139] < FirstHumanLevel(r);

    /// <summary>
    /// PoD <c>tpov_00aa @36ba(1, count, mask, creature)</c>, the raise: per held class in <paramref name="mask"/> below
    /// its name level, the better of two rolls of (level &lt; 2 ? DS:6DD0 : 1) dice of DS:6DD7 sides, added up, and the
    /// Constitution bonus <see cref="ConBonus"/> times the dice; at or above the name level the amount is <b>set</b> to
    /// 3 (fighter, paladin), 2 (cleric, ranger, thief) or 1 (magic-user), as the program. Both divided by
    /// <paramref name="count"/> (the classes held; at least 1 hit point); the rolled HP 0x17C and the maximum 0xB2 grow
    /// by them, the current HP 0x1FC keeps its distance below 0xB2 (0 when that is negative). No class held: 0x1FC,
    /// 0x17C and 0xB2 := 0. The lowering path (first argument 0, a level drain) is <see cref="HitPointsLower"/>.
    /// </summary>
    public void HitPoints(EclCharacter c, byte count, byte mask, Func<int, int> random) =>
        HitPoints(c, count, mask, random, null);

    /// <summary>
    /// PoD <c>tpov_00aa:36ba(0, count, mask, creature)</c>, the lowering (a level drain; s176 lane M2): the same
    /// rolls and division as the raise; then the rolled HP 0x17C loses the dice part (0 when not above it), the
    /// maximum 0xB2 loses dice + Constitution part, but at least down to <paramref name="most"/> (PoD
    /// <c>tpov_00aa @3975</c>, <see cref="PodModify.MaxHp"/>, the most the levels left allow: the loss becomes 0xB2 −
    /// most when 0xB2 − loss is above it), not below 0; the current HP 0x1FC keeps its distance below 0xB2 (0 when
    /// negative). Confirmed by <c>tools/scripts/pod_hp_drain_oracle.py</c> (<c>PodHpDrainTests</c>, 600 cases).
    /// </summary>
    public void HitPointsLower(EclCharacter c, byte count, byte mask, Func<int, int> random, Func<PodRecordView, byte> most) =>
        HitPoints(c, count, mask, random, most);

    private void HitPoints(EclCharacter c, byte count, byte mask, Func<int, int> random, Func<PodRecordView, byte>? most)
    {
        PodRecordView r = c.Record;
        byte hp = 0, con = 0;
        for (int k = 0; k < 7; k++)
        {
            byte level = r[0x151 + k];
            if (level == 0 || (Bit(k) & mask) == 0)
                continue;
            if (level < D(T.NameLevels + k))
            {
                byte dice = level < 2 ? D(T.HpDiceCount + k) : (byte)1;
                byte a = Dice(D(T.HpDiceSides + k), dice, random), b = Dice(D(T.HpDiceSides + k), dice, random);
                hp += Math.Max(a, b);
                con += (byte)(dice * ConBonus(k, r));
            }
            else if (Dqk)
                hp = k switch { 2 or 3 => 3, 0 or 5 => 1, _ => 2 }; // Dark Queen 0x604A8: the cleric 1, the knight 2
            else if (k is 2 or 3)
                hp = 3;
            else if (k is 4 or 0 or 6)
                hp = 2;
            else if (k == 5)
                hp = 1;
        }
        if (count == 0)
        {
            c.Hp = 0;
            c.HpRolled = 0;
            c.HpMax = 0;
            return;
        }
        hp = (byte)(hp / count);
        if (hp == 0)
            hp = 1;
        // the program divides the summed Constitution bonus as an unsigned byte: a multi-class with a negative bonus
        // (Con 3..6) gains about 127 hit points (0xFE / 2); fixed: a signed division (original-bugs.md, PoD
        // tpov_00aa @36ba)
        if (ByteHp)
        {
            byte bAdd = FaithfulConDivision ? (byte)(con / count) : (byte)(sbyte)((sbyte)con / count);
            byte bGap = (byte)(r[0xB2] - r[0x1FC]);
            if (most is not null)
            {
                r[0x17C] = hp < r[0x17C] ? (byte)(r[0x17C] - hp) : (byte)0;
                byte bLoss = (byte)(hp + bAdd);
                byte bFloor = most(r);
                if (bFloor < r[0xB2] - bLoss)
                    bLoss = (byte)(r[0xB2] - bFloor);
                r[0xB2] = r[0xB2] < bLoss ? (byte)0 : (byte)(r[0xB2] - bLoss);
            }
            else
            {
                r[0x17C] += hp;
                r[0xB2] = (byte)(r[0xB2] + hp + bAdd);
            }
            r[0x1FC] = r[0xB2] < bGap ? (byte)0 : (byte)(r[0xB2] - bGap);
            return;
        }
        // The program's sums are bytes; the engine's HP are int (wide-hp.md section 3), so the signed bonus is added as a
        // number, where the program adds its byte and wraps (the same result up to 255).
        int conAdd = FaithfulConDivision ? (byte)(con / count) : (sbyte)con / count;
        int gap = c.HpMax - c.Hp;
        if (gap < 0)
            gap &= 0xFF; // HP above the maximum: the program's byte difference wraps (kept)
        if (most is not null)
        {
            c.HpRolled = hp < c.HpRolled ? c.HpRolled - hp : 0;
            int loss = (byte)(hp + conAdd);
            byte floor = most(r);
            if (floor < c.HpMax - loss)
                loss = c.HpMax - floor;
            c.HpMax = c.HpMax < loss ? 0 : c.HpMax - loss;
        }
        else
        {
            c.HpRolled += hp;
            c.HpMax = Math.Max(0, c.HpMax + hp + conAdd);
        }
        c.Hp = c.HpMax < gap ? 0 : c.HpMax - gap;
    }

    /// <summary>PoD <c>tpov_00e2:1374(sides, count)</c>: count × (Random(sides) + 1), a byte.</summary>
    public static byte Dice(byte sides, byte count, Func<int, int> random)
    {
        byte sum = 0;
        for (int i = 0; i < count; i++)
            sum += (byte)(random(sides) + 1);
        return sum;
    }

    /// <summary>PoD <c>tpov_00aa:363b(class, creature)</c>: DS:719C[Con]; a fighter, paladin or ranger adds 1 at Con 17,
    /// 2 at 18, 3 at 19–20, 4 at 21–23, 5 at 24–25.</summary>
    public sbyte ConBonus(int cls, PodRecordView r)
    {
        byte con = r[0x19];
        sbyte v = S(D(T.ConHp + con));
        if (cls is 2 or 3 or 4 || (cls == 1 && r.IsDqk))
            v += con switch
            {
                0x11 => 1,
                0x12 => 2,
                0x13 or 0x14 => 3,
                >= 0x15 and <= 0x17 => 4,
                0x18 or 0x19 => 5,
                _ => 0,
            };
        return v;
    }

    /// <summary>
    /// PoD <c>tpov_00ec:38fa(creature)</c>, the "can train" flag (record 0x1EC): the first held class below level 40,
    /// in order, that is not at its race's limit (the table DS:7CDE[race × 7 + class], then the program's exact
    /// demi-human tests) and whose next level's experience is above 0 and reached decides; a class that fails does not
    /// stop the search.
    /// </summary>
    public bool CanTrain(PodRecordView r)
    {
        if (Dqk)
            return DqkCanTrain(r);
        byte race = RaceLimitCheat.Ignored ? (byte)5 : r[0xAD]; // ours, IGNORE RACE LIMITS: the human's row
        int xp = RecordXp(r);
        for (int k = 0; k < 7; k++)
        {
            byte level = r[0x151 + k];
            if (level == 0 || level >= TopLevel)
                continue;
            int next = ExperienceFor(r, k, (byte)(level + 1));
            bool limited = D((ushort)(T.RaceLimits + S(race) * 7 + k)) <= level;
            if (!limited)
            {
                byte str = r[0x11], intl = r[0x13];
                limited = race switch
                {
                    2 => k == 2 && ((level == 8 && str == 17) || (level == 7 && str < 17)),
                    0 => (k == 2 && ((level == 6 && str == 17) || (level == 5 && str < 17)))
                        || (k == 5 && ((level == 9 && intl < 17) || (level == 10 && intl == 17))),
                    3 => (k == 2 && level == 5 && str < 18) || (k == 0 && level > 6),
                    1 => ((k == 2 || k == 4) && ((level == 7 && str == 17) || (level == 6 && str < 17)))
                        || (k == 5 && ((level == 7 && intl == 17) || (level == 6 && intl < 17))),
                    4 => k == 2 && ((level == 5 && str == 17) || (level == 4 && str < 17)),
                    _ => false,
                };
            }
            if (!(xp < next || next < 1 || limited))
                return true;
        }
        return false;
    }
}

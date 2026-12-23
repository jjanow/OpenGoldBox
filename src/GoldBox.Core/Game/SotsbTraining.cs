using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of SotSB's training routine <c>tpov_00ef:4a8e</c> in the hall (DS:67F7 = 0): the Client draws
/// and asks, the oracle test logs them as <c>sotsb_train_oracle.py</c> traps them.</summary>
public interface ISotsbTrainingCalls
{
    /// <summary><c>root:5f9d(0, 14, text)</c>: a refusal on the bottom line.</summary>
    void Refused(SotsbTraining.Refusal why);

    /// <summary>The page (<c>root:1ee9</c> clears the window, <c>tpov_0151:185c</c> the name at row 4, then
    /// "will become:" and one line per class raised) and the question <c>tpov_016b:1885</c>: true on Y.</summary>
    bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines);

    /// <summary><c>tpov_0151:16e3</c>: "Congratulations..." after Y.</summary>
    void Congratulated();

    /// <summary>The learn list <c>tpov_0100:3b5a(more, picked, 4, 4)</c> (the list <c>tpov_0113:0b3e</c> kind 4, then the
    /// pick): the spell picked (0: none) and whether the list had spells (the program asks again while it has and none
    /// was picked).</summary>
    (int Spell, bool More) Learn(EclCharacter c);

    /// <summary><c>tpov_0151:28c8</c>: the member carries an effect of this id.</summary>
    bool HasEffect(EclCharacter c, byte id);

    /// <summary><c>tpov_0145:1235(0, 0xFF, 0, id, creature)</c>: the effect added (permanent).</summary>
    void AddEffect(EclCharacter c, byte id);
}

/// <summary>
/// Secret of the Silver Blades v1.30's training routine <c>tpov_00ef:4a8e</c> (GAME.OVR 0x2202A), ported whole
/// (docs/re/sotsb-town.md section 8). Not Curse's <c>tpov_00a7:4d07</c>: no fee, no gold test, and the experience is cut to
/// one point below the level after next before the question. The start menu's Train runs it in the hall (DS:67F7 = 0);
/// Create runs it with DS:67F7 = 1 (no page, no question, the fixed spells of a new magic-user). Its hit-point roll
/// <c>tpov_00ef:4840</c> and Constitution bonus <c>:44fd</c> with it. Confirmed under emulation:
/// <c>tools/scripts/sotsb_train_oracle.py</c>, <c>SotsbTrainingTests</c>.
/// </summary>
public sealed class SotsbTraining
{
    /// <summary>DS offsets: the class bits (7 bytes), the name levels (7), the hit dice count (7) and sides (7), the
    /// Constitution hit-point bonus (by Con), the experience table (class × 0xBB + level × 4, dwords).</summary>
    public const int ClassBits = 0x4C99, NameLevels = 0x4CA9, HpDiceCount = 0x09B0, HpDiceSides = 0x09B7, ConHp = 0x5052,
        Experience = 0x5064, ExperienceStride = 0xBB;

    /// <summary>DS:0B8B + 27·class: the class names (string[26]) the page's lines end with.</summary>
    public const int ClassNames = 0x0B8B;

    /// <summary>The hall's refusals (CS strings of <c>tpov_00ef</c>: <c>Hall.NotConscious</c>, <c>Hall.WrongClass</c>,
    /// <c>Hall.NotEnoughXp</c>).</summary>
    public enum Refusal { None, NotConscious, WrongClass, NotEnoughXp }

    private readonly byte[] _ds;

    /// <summary>The program's data segment (offset 0 on; the tables above).</summary>
    public SotsbTraining(ReadOnlySpan<byte> ds) => _ds = ds.ToArray();

    /// <summary>
    /// The program cuts the experience to the cap (one below the level after next) in the hall <b>before</b> the
    /// question, so the excess is lost on No, at the wrong hall and on "Not Enough Experience" too. Decided (user, s156):
    /// the cut is made only when the character trains (on Yes; original-bugs.md). True: the program's order (the oracle).
    /// </summary>
    public bool CutBeforeQuestion { get; init; }

    /// <summary>The program's byte HP sums (a maximum past 255 wraps), for the oracle tests; off, the HP are int
    /// (wide-hp.md section 3).</summary>
    public bool ByteHp { get; init; }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;

    private int Xp(int cls, int index) =>
        D(Experience + cls * ExperienceStride + index * 4) | D(Experience + cls * ExperienceStride + index * 4 + 1) << 8
        | D(Experience + cls * ExperienceStride + index * 4 + 2) << 16 | D(Experience + cls * ExperienceStride + index * 4 + 3) << 24;

    /// <summary>The experience table's cell of class <paramref name="cls"/> at <paramref name="level"/> (DS:5064 +
    /// 0xBB·class + 4·level, a long): the threshold of that level; −1 after the class's last level (other data further on).</summary>
    public int ExperienceFor(int cls, int level) => Xp(cls, level);

    private static sbyte S(byte b) => unchecked((sbyte)b);

    private static int RecordXp(byte[] r) => r[0x12C] | r[0x12D] << 8 | r[0x12E] << 16 | r[0x12F] << 24;

    private static void SetXp(byte[] r, int v)
    {
        r[0x12C] = (byte)v;
        r[0x12D] = (byte)(v >> 8);
        r[0x12E] = (byte)(v >> 16);
        r[0x12F] = (byte)(v >> 24);
    }

    /// <summary>The class bit of class <paramref name="cls"/> (0 cleric … 6 thief).</summary>
    public byte Bit(int cls) => D(ClassBits + cls);

    /// <summary>
    /// The demi-human limits inside <c>tpov_00ef:4a8e</c> (by SotSB's race byte 0x6B: 1 elf, 2 half-elf, 3 dwarf, 4
    /// gnome, 5 halfling; the class index, its level and Str 0x11 / Int 0x13). As the program: exact level tests, so a
    /// character past its limit (a Curse import) is not stopped.
    /// </summary>
    public static bool AtRaceLimit(byte[] r, int cls, byte level)
    {
        byte str = r[0x11], intl = r[0x13];
        sbyte s = S(level);
        switch (r[0x6B])
        {
            case 3:
                return (cls == 2 && (level == 9 || (level == 8 && str == 17) || (level == 7 && str < 17))) || (cls == 0 && s > 7);
            case 1:
                return (cls == 2 && (level == 7 || (level == 6 && str == 17) || (level == 5 && str < 17)))
                    || (cls == 5 && (level == 11 || (level == 9 && intl < 17) || (level == 10 && intl == 17)))
                    || (cls == 0 && s > 6);
            case 4:
                return (cls == 2 && (level == 6 || (level == 5 && str < 18))) || (cls == 0 && s > 6);
            case 2:
                if (cls == 0 && level == 5)
                    return true;
                return ((cls == 2 || cls == 4) && (level == 8 || (level == 7 && str == 17) || (level == 6 && str < 17)))
                    || (cls == 5 && (level == 8 || (level == 7 && intl == 17) || (level == 6 && intl < 17)));
            case 5:
                return cls == 2 && (level == 6 || (level == 5 && str == 17) || (level == 4 && str < 17));
            default:
                return false;
        }
    }

    /// <summary>The checks' answer: the refusal, the classes raised (DS class bits), whether DS:8DBB was set (Create's
    /// loop ends on it).</summary>
    public readonly record struct Checked(Refusal Refusal, byte Mask, bool Out, int Cap = 0);

    /// <summary>
    /// The first half of <c>tpov_00ef:4a8e</c>: the status test (0x1A6, unless free); per held class not at its race
    /// limit whose next level's experience is reached (or any, when <paramref name="free"/>: DS:8DBC, which raises the
    /// experience to it), the class joins the raise and the experience cap (one below the level after next) is noted;
    /// in the hall (<paramref name="creating"/> false) the class with the highest next threshold (read at the
    /// <b>last held class's</b> level, as the program) is noted again; the cap is handed on in the hall, for
    /// <see cref="Train"/> to cut to on Yes;
    /// then the hall's mask tests. <paramref name="counted"/>: the experience to go by (<see cref="TrainingVisit.Counted"/>;
    /// null, or when free: the record's). Only the free raise changes the record here.
    /// </summary>
    public Checked Check(EclCharacter c, byte hall, bool free, bool creating, int? counted = null)
    {
        var r = c.Record;
        int xp = counted is { } n && !free ? n : RecordXp(r);
        if (r[0x1A6] != 0 && !free)
            return new(Refusal.NotConscious, 0, false);
        byte held = 0, raise = 0;
        byte last = 0; // local_1b: the last held class's level (not set when none is held: unused then)
        int cap = 0;
        for (int k = 0; k < 7; k++)
        {
            if (S(r[0x111 + k]) <= 0)
                continue;
            held += Bit(k);
            last = r[0x111 + k];
            if (RaceLimitCheat.Stops(AtRaceLimit(r, k, last)))
                continue;
            int next = Xp(k, S(unchecked((byte)(last + 1))));
            if (next <= xp || free)
            {
                if (next > 0)
                {
                    if (free && xp < next)
                        SetXp(r, xp = next);
                    raise += Bit(k);
                    Cap(ref cap, Xp(k, S(unchecked((byte)(last + 2)))), xp);
                }
            }
        }
        if (!creating)
        {
            int best = 0, bestClass = 0;
            for (int k = 0; k < 7; k++)
                if ((Bit(k) & raise) != 0)
                {
                    int v = Xp(k, S(unchecked((byte)(last + 1))));
                    if (best < v)
                    {
                        best = v;
                        bestClass = k;
                    }
                }
            if (best > 0)
            {
                raise |= Bit(bestClass);
                Cap(ref cap, Xp(bestClass, S(unchecked((byte)(last + 2)))), xp);
            }
        }
        if (cap > 0 && !creating && CutBeforeQuestion)
            SetXp(r, cap);
        int pending = cap > 0 && !creating && !CutBeforeQuestion ? cap : 0; // cut on Yes (Train)
        if (!free)
        {
            if ((held & hall) == 0 && !creating)
                return new(Refusal.WrongClass, 0, false);
            if ((raise & hall) == 0)
                return new(creating ? Refusal.None : Refusal.NotEnoughXp, 0, true);
        }
        return new(Refusal.None, free ? raise : (byte)(raise & hall), false, pending);
    }

    private static void Cap(ref int cap, int after, int xp)
    {
        if (after > 0 && after <= xp && cap < after)
            cap = after - 1;
    }

    /// <summary>The page's lines: each held class in <paramref name="mask"/> with its new level (level + 1).</summary>
    public IReadOnlyList<(int Class, int Level)> Lines(EclCharacter c, byte mask)
    {
        var lines = new List<(int, int)>();
        for (int k = 0; k < 7; k++)
            if (S(c.Record[0x111 + k]) > 0 && (Bit(k) & mask) != 0)
                lines.Add((k, S(c.Record[0x111 + k]) + 1));
        return lines;
    }

    /// <summary>
    /// <c>tpov_00ef:4a8e</c> whole: <see cref="Check"/>, then in the hall the page and question (<paramref name="calls"/>),
    /// then the level-up: each class in the mask +1 (a pending drain 0xF0 / 0xF1 paid off by one step per class), 0x130
    /// cleared, the class recalculation <paramref name="classRecalc"/> (<c>tpov_0164:0366</c>); in the hall the learn
    /// list when the magic-user level rose or the ranger is above 8, and the paladin / ranger effects (8 / 0x69) added
    /// again when a dual-classed human's new class passed the old (<c>tpov_0164:0d6b</c>); in Create the fixed spells
    /// of a magic-user of level 6..9; then the hit points <see cref="HitPoints"/> when 0xEF &lt; 0xEE. Returns the
    /// checks' answer (<see cref="Checked.Out"/>: DS:8DBB) and whether the level-up ran. <paramref name="visit"/>: the hall
    /// visit, whose option keeps the experience above the cap (null: it is cut on Yes).
    /// </summary>
    public (Checked Checked, bool Trained) Train(EclCharacter c, byte hall, bool free, bool creating,
        Func<int, int> random, Action<EclCharacter> classRecalc, ISotsbTrainingCalls? calls,
        TrainingVisit? visit = null)
    {
        var r = c.Record;
        visit ??= new();
        int counted = free ? RecordXp(r) : visit.Counted(c);
        var check = Check(c, hall, free, creating, counted);
        if (check.Refusal != Refusal.None)
        {
            calls?.Refused(check.Refusal); // the status refusal is said in Create too (the others only in the hall)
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
        byte mage = r[0x116];
        r[0x130] = 0;
        for (int k = 0; k < 7; k++)
        {
            if (S(r[0x111 + k]) <= 0)
                continue;
            count++;
            if ((Bit(k) & mask) == 0)
                continue;
            r[0x111 + k]++;
            if (r[0xF0] != 0)
            {
                c.DrainedHp -= c.DrainedHp / r[0xF0]; // 0xF1
                r[0xF0]--;
            }
        }
        classRecalc(c);
        if (!creating && calls is not null)
        {
            if (S(mage) < S(r[0x116]) || S(r[0x115]) > 8)
            {
                while (true)
                {
                    var (spell, more) = calls.Learn(c);
                    if (spell != 0)
                    {
                        r[(byte)spell + 0x70] = 1;
                        break;
                    }
                    if (!more)
                        break;
                }
            }
            if (DualClassActive(r))
            {
                if (S(r[0x11C]) > 0 && !calls.HasEffect(c, 0x69))
                    calls.AddEffect(c, 0x69);
                if (S(r[0x11B]) > 0 && !calls.HasEffect(c, 8))
                    calls.AddEffect(c, 8);
            }
        }
        if (creating)
            foreach (int s in FixedSpells(r[0x116]))
                r[s] = 1;
        if (S(r[0xEF]) < S(r[0xEE]))
            HitPoints(c, count, mask, random);
        if (!creating)
            visit.Done(c, check.Cap, free ? RecordXp(r) : counted);
        return (check, true);
    }

    /// <summary>DS:5851 + 11·L + j (j = 1..11, ends at 0): the spells a magic-user may learn at spell level L;
    /// DS:449E + 16·id: a spell's level (the spell table DS:449D's byte 1).</summary>
    public const int LearnTable = 0x5851, SpellLevels = 0x449E;

    /// <summary>
    /// <c>tpov_0113:0b3e</c> kind 4, the hall's learn list (not Curse's): for spell levels L = 1..7 with a magic-user
    /// slot (record 0x146 + L), the spells of DS:5851's row L not known (0x70 + id = 0); each put in by
    /// <c>tpov_0113:05d3</c>: before the first spell of a higher level, a spell already listed counted once more (not
    /// shown twice). The list's headings are the spell levels.
    /// </summary>
    public IReadOnlyList<int> Learnable(byte[] r)
    {
        var list = new List<int>();
        for (int l = 1; l <= 7; l++)
        {
            if (r[0x146 + l] == 0)
                continue;
            for (int j = 1; j < 12; j++)
            {
                byte id = D(LearnTable + l * 11 + j);
                if (id == 0)
                    break;
                if (r[0x70 + id] != 0 || list.Contains(id))
                    continue;
                sbyte level = S(D(SpellLevels + id * 16));
                int at = list.FindIndex(s => S(D(SpellLevels + s * 16)) > level);
                list.Insert(at < 0 ? list.Count : at, id);
            }
        }
        return list;
    }

    /// <summary>A spell's level by the program's table (the list's headings).</summary>
    public int SpellLevel(int id) => S(D(SpellLevels + (id & 0x7F) * 16));

    /// <summary>Create's spells for a new magic-user of level 6..9 (record bytes 0x70 + spell id).</summary>
    public static int[] FixedSpells(byte mageLevel) => mageLevel switch
    {
        6 => [0x7C, 0x7F, 0x8E, 0x73, 0x92, 0x9F, 0xA3, 0xA6],
        7 => [0x7E, 0x80, 0x8D, 0x93, 0x9D, 0xA0, 0xC1],
        8 => [0x7A, 0x79, 0x90, 0xA7, 0xC5],
        9 => [0xA2, 0xA4, 0xC2, 0xC8, 0xCE],
        _ => [],
    };

    /// <summary><c>tpov_0164:0d6b</c>: a human (race 6) whose first held class (of 0..5, else the thief) is above 0xEF,
    /// the old class's level (the dual class's old classes active again).</summary>
    public static bool DualClassActive(byte[] r)
    {
        byte first = 0;
        if (r[0x6B] == 6)
        {
            int k = 0;
            while (k < 6 && r[0x111 + k] == 0)
                k++;
            first = r[0x111 + k];
        }
        return S(r[0xEF]) < S(first);
    }

    /// <summary>
    /// <c>tpov_00ef:4840(count, mask, creature)</c>: per held class in <paramref name="mask"/> below its name level, the
    /// better of two rolls of (level &lt; 2 ? DS:09B0 : 1) dice of DS:09B7 sides, added up, and the Constitution bonus
    /// <see cref="ConBonus"/> times the dice; at or above the name level the amount is <b>set</b> to 3 (fighter,
    /// paladin), 2 (cleric, ranger, thief) or 1 (magic-user), as the program (the druid adds none). Both are divided by
    /// <paramref name="count"/> (the classes held; at least 1 hit point); 0x131 and 0x70 grow by it, 0x1B5 keeps its
    /// distance below 0x70.
    /// </summary>
    public void HitPoints(EclCharacter c, byte count, byte mask, Func<int, int> random)
    {
        var r = c.Record;
        byte hp = 0, con = 0;
        for (int k = 0; k < 7; k++)
        {
            byte level = r[0x111 + k];
            if (S(level) <= 0 || (Bit(k) & mask) == 0)
                continue;
            if (level < D(NameLevels + k))
            {
                byte dice = S(level) < 2 ? D(HpDiceCount + k) : (byte)1;
                byte a = Dice(D(HpDiceSides + k), dice, random), b = Dice(D(HpDiceSides + k), dice, random);
                hp += Math.Max(a, b);
                con += (byte)(dice * ConBonus(k, r));
            }
            else if (k is 2 or 3)
                hp = 3;
            else if (k is 4 or 0 or 6)
                hp = 2;
            else if (k == 5)
                hp = 1;
        }
        // count = 0 (no class held: free training on an empty record) is the program's division by zero (a run-time
        // error that ends it); the roll is skipped here
        if (count == 0)
            return;
        hp = (byte)(hp / count);
        if (hp == 0)
            hp = 1;
        if (ByteHp)
        {
            r[0x131] += hp;
            byte old70 = r[0x70], old1B5 = r[0x1B5];
            r[0x70] = (byte)(r[0x70] + hp + con / count);
            r[0x1B5] = (byte)(r[0x70] - (byte)(old70 - old1B5));
            return;
        }
        // the program's sums are bytes; the engine's HP are int (wide-hp.md section 3), the same up to 255
        int gap = c.HpMax - c.Hp; // signed: HP above the maximum stay above it, as the program's byte sums give
        c.HpRolled += hp;
        c.HpMax += hp + con / count;
        c.Hp = Math.Max(0, c.HpMax - gap);
    }

    /// <summary><c>tpov_0145:11c6(sides, count)</c>: count × (Random(sides) + 1), a byte.</summary>
    private static byte Dice(byte sides, byte count, Func<int, int> random)
    {
        byte sum = 0;
        for (int i = 0; i < count; i++)
            sum += (byte)(random(sides) + 1);
        return sum;
    }

    /// <summary><c>tpov_00ef:44fd(class, creature)</c>: DS:5052[Con]; a fighter, paladin or ranger adds 1 at Con 17, 2 at
    /// 18, 3 at 19–20, 4 at 21–23, 5 at 24–25.</summary>
    public sbyte ConBonus(int cls, byte[] r)
    {
        byte con = r[0x19];
        sbyte v = S(D(ConHp + con));
        if (cls is 2 or 4 or 3)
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
}

using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Train (<c>tpov_00a4:4d9e</c>) and knighthood (K, <c>tpov_00a4:5812</c> with
/// <c>:567f</c>) on the start menu, docs/re/cok-party.md. CoK's own variant of Curse's <c>CotabTraining</c>: no fee,
/// the hall byte (the area's +0x550, <see cref="CokStartMenu.HallCell"/>), the status byte 0x188, the Constitution
/// bonus only for the classes trained and times their dice count, the XP rows of <c>tpov_00e6:371e</c>. Reads the
/// program's data segment (dice DS:0B6E/0B76, knight minimums DS:0B7E/0B84, class bits DS:38F2, dice cap DS:3903,
/// Con table DS:3C53, XP rows DS:3C65); the class recalculation after a level is <see cref="CokRecalc.Class"/>.
/// Oracle: <c>tools/scripts/cok_party_oracle.py</c>, CokTrainingProgramTests.
/// The record is addressed by field (<see cref="KrynnRecord"/>) and the tables by <see cref="Tables"/>: Death Knights
/// (<c>tpov_0061:43b6</c>) runs the same steps. The offsets in the comments are CoK's.
/// </summary>
public sealed partial class CokTraining
{
    /// <summary>CoK's table addresses (<see cref="KrynnTables.Cok"/>).</summary>
    public const int ClassBits = 0x38F2, DiceCap = 0x3903, DiceCount = 0x0B6E, DiceSides = 0x0B76,
        CrownMinimums = 0x0B7E, SwordMinimums = 0x0B84, ConTable = 0x3C53, XpRows = 0x3C65, XpRowStride = 99;

    private readonly byte[] _ds = new byte[0x10000];
    private readonly CokRecalc _recalc;

    /// <summary>The program's table addresses and strides (the recalculation's).</summary>
    public KrynnTables Tables => _recalc.Tables;

    /// <param name="ds">The program's data segment (shorter = the rest reads 0), the one <see cref="Tables"/> names.</param>
    /// <param name="recalc">The class recalculation (<c>tpov_00f7:0433</c>) run after the levels.</param>
    public CokTraining(ReadOnlySpan<byte> ds, CokRecalc recalc)
    {
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        _recalc = recalc;
    }

    /// <summary>
    /// The program's byte arithmetic in the HP gain (<c>:4b3a</c>) and the knight's loss (<c>:567f</c>): fields wrap at
    /// 256, and the Constitution sum is divided by the class count unsigned, so a multi-class character with a
    /// negative bonus gains about 127 HP (original bug, docs/re/original-bugs.md). Off: the int HP properties, a signed
    /// division, nothing below 0. Oracle tests set it.
    /// </summary>
    public bool Faithful { get; init; }

    /// <summary>The program's order: the experience is cut before the hall test and the question, so a refusal or No
    /// loses it (the oracle tests). Off: only when the character trains (docs/re/original-bugs.md;
    /// <see cref="TrainingVisit.Cut"/> with <see cref="Plan.Cap"/>).</summary>
    public bool CutBeforeQuestion { get; init; }

    private byte D(int off) => _ds[off & 0xFFFF];
    private static sbyte S(byte b) => (sbyte)b;
    private int Dword(int off) => D(off) | D(off + 1) << 8 | D(off + 2) << 16 | D(off + 3) << 24;

    /// <summary>The class bit of class <paramref name="cls"/> (DS:38F2: knight and ranger share 16).</summary>
    public byte Bit(int cls) => D(Tables.ClassBits + cls);

    /// <summary>The level at which class <paramref name="cls"/> rolls no more hit dice.</summary>
    internal byte Cap(int cls) => D(Tables.DiceCap + cls);
    /// <summary>The first level's hit dice.</summary>
    internal byte FirstDice(int cls) => D(Tables.DiceCount + cls);
    /// <summary>The hit die.</summary>
    internal byte Sides(int cls) => D(Tables.DiceSides + cls);

    /// <summary>
    /// <c>tpov_00e6:371e</c>: the XP row of class <paramref name="cls"/>: cleric 0 (deity 0x5D above 4: 1), fighter 2,
    /// knight 3/4/5 by its order 0x5C (Crown, Sword, Rose), ranger 6, mage 7 (White Robe, 0x5E = 1) or 8, thief 9.
    /// Null where the program returns an unset local (druid, paladin, a knight with no order): no record of the game
    /// has one (creation starts a knight at order 1, tpov_00a4:06dd). Death Knights' paladin has row 10 (<c>tpov_00cf:382c</c>).
    /// </summary>
    public static int? ExperienceRow(KrynnRecord r, int cls) => cls switch
    {
        0 => S(r[F.Deity]) > 4 ? 1 : 0,
        2 => 2,
        3 when r.Layout == CreatureLayout.Dkk => 10,
        4 => 6,
        5 => r[F.Robe] == 1 ? 7 : 8,
        6 => 9,
        7 => r[F.KnightOrder] switch { 1 => 3, 2 => 4, 3 => 5, _ => null },
        _ => null,
    };

    /// <summary>XP row <paramref name="row"/>'s entry <paramref name="index"/> (the XP level index − 1 needs; −1 past the
    /// last level; read as the program does, past the row's end too).</summary>
    public int Need(int row, int index) => Dword(Tables.XpRows + Tables.RowStride * row + 4 * index);

    /// <summary>A kender (race 5) fighter or ranger at their limit: level 7; 6 with Strength 17; 5 below 17 (the base
    /// byte 0x10, as the program reads it).</summary>
    public static bool AtRaceLimit(KrynnRecord r, int cls, int level) =>
        r[F.Race] == 5 && cls is 2 or 4
        && (level == 7 || (level == 6 && r[F.AbilitiesPermanent] == 17) || (level == 5 && r[F.AbilitiesPermanent] < 17));

    /// <summary>The program's level limit: the table by race and class where it has one (DKoK DS:82D4, <c>tpov_0061:43b6</c>),
    /// else <see cref="AtRaceLimit"/>. With the limits ignored (<see cref="RaceLimitCheat"/>) the human's row counts for all.</summary>
    public bool AtLimit(KrynnRecord r, int cls, int level) => RaceLimitCheat.Ignored
        ? Tables.RaceLimits is { } human && level >= D(human + 8 * 6 + cls)
        : AtProgramLimit(r, cls, level);

    /// <summary>The program's level limit, whatever the option says (the character manager's check).</summary>
    public bool AtProgramLimit(KrynnRecord r, int cls, int level) =>
        Tables.RaceLimits is { } limits ? level >= D(limits + 8 * S(r[F.Race]) + cls) : AtRaceLimit(r, cls, level);

    /// <summary>Death Knights' highest level (<c>tpov_00cf:38c7</c>); Champions' experience rows end before it.</summary>
    public const int TopLevel = 18;

    /// <summary>The experience class <paramref name="cls"/> at <paramref name="level"/> needs for its next level, or null when
    /// it has none: no row, the last level, or the race's limit.</summary>
    public int? NextNeed(KrynnRecord r, int cls, int level) =>
        level is > 0 and < TopLevel && ExperienceRow(r, cls) is { } row && !AtLimit(r, cls, level)
            && Need(row, level + 1) is > 0 and var need ? need : null;

    /// <summary>The level at which class <paramref name="cls"/> rolls no more dice (the table <see cref="KrynnTables.DiceCap"/>).</summary>
    public byte DiceCapOf(int cls) => D(Tables.DiceCap + cls);

    /// <summary>Death Knights' <c>tpov_00cf:38c7</c>: whether a class below level 18 has the experience for its next level, that
    /// level exists and the race allows it.</summary>
    public bool CanTrain(KrynnRecord r)
    {
        for (int k = 0; k < 8; k++)
        {
            int level = S(r[F.Levels + k]);
            if (level is > 0 and < 18 && ExperienceRow(r, k) is { } row && Need(row, level + 1) is > 0 and var need
                && need <= r.Xp && !AtLimit(r, k, level))
                return true;
        }
        return false;
    }

    /// <summary>Why Train stops before its page.</summary>
    public enum Refusal { None, Status, WrongHall, NotEnoughXp }

    /// <summary>Train's first half: the classes that may go up and the hall's verdict.</summary>
    /// <param name="Refusal">The message the program shows instead of the page (none while creating).</param>
    /// <param name="Trained">The class bits that go up (empty on a refusal).</param>
    /// <param name="NothingToTrain">DS:713F: set when no trainable class is taught here.</param>
    /// <param name="Cap">The total the experience is cut to when the character trains (0: no cut).</param>
    public sealed record Plan(Refusal Refusal, byte Trained, bool NothingToTrain, int Cap = 0)
    {
        /// <summary>The page and the level-up follow (under the debug flag even with nothing to train: the program
        /// then still recalculates and may add HP).</summary>
        public bool Trains => Refusal == Refusal.None && !NothingToTrain;
    }

    /// <summary>
    /// <c>:4d9e</c> up to its page: the status test, the classes with the XP for their next level, the XP cut to one
    /// below the level after next (<see cref="Plan.Cap"/>; the program writes it to the record before the hall test,
    /// <see cref="CutBeforeQuestion"/>; not while <paramref name="creating"/>, DS:4B58), and the hall test on <paramref name="hall"/>. Classes with no
    /// row (<see cref="ExperienceRow"/>) are left out. <paramref name="debug"/> (DS:7140, the start menu's J): no status or
    /// hall test, XP raised to what a level needs. <paramref name="counted"/>: the experience to go by
    /// (<see cref="TrainingVisit.Counted"/>; null, or with debug: the record's).
    /// </summary>
    public Plan Begin(EclCharacter c, byte hall, bool creating, bool debug = false, int? counted = null)
    {
        KrynnRecord r = c.Record;
        int xp = counted is { } n && !debug ? n : r.Xp;
        if (r[F.Status] != 0 && !debug)
            return new Plan(Refusal.Status, 0, false);
        byte held = 0, ready = 0;
        long cap = 0;
        int lastRow = 0, lastLevel = 0;
        bool any = false;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[F.Levels + i]) <= 0)
                continue;
            held += Bit(i);
            int level = r[F.Levels + i];
            if (ExperienceRow(r, i) is not { } row)
                continue;
            (lastRow, lastLevel, any) = (row, level, true);
            if (AtLimit(r, i, level))
                continue;
            int need = Need(row, S((byte)(level + 1)));
            if (!(xp >= need || debug) || need <= 0)
                continue;
            if (debug && xp < need)
                r.Xp = xp = need;
            ready += Bit(i);
            Cap(ref cap, Need(row, S((byte)(level + 2))), xp);
        }
        if (!creating && any)
        {
            // The program compares every candidate by the last held class's row and level, so the first wins and its
            // bit is already set: only the cut can change (kept as read).
            int best = 0;
            for (int i = 0; i < 8; i++)
                if ((Bit(i) & ready) != 0 && Need(lastRow, S((byte)(lastLevel + 1))) > best)
                    best = Need(lastRow, S((byte)(lastLevel + 1)));
            if (best > 0)
                Cap(ref cap, Need(lastRow, S((byte)(lastLevel + 2))), xp);
        }
        if (creating)
            cap = 0;
        if (cap > 0 && CutBeforeQuestion)
        {
            r.Xp = (int)cap;
            cap = 0;
        }
        if (!debug)
        {
            if ((held & hall) == 0 && !creating)
                return new Plan(Refusal.WrongHall, 0, false);
            if ((ready & hall) == 0)
                return new Plan(creating ? Refusal.None : Refusal.NotEnoughXp, 0, true);
        }
        return new Plan(Refusal.None, debug ? ready : (byte)(ready & hall), false, (int)cap);
    }

    private static void Cap(ref long cap, int next, int xp)
    {
        if (next > 0 && next <= xp && cap < next)
            cap = next - 1L;
    }

    /// <summary>The page's lines: each class going up and its new level (class, level).</summary>
    public IEnumerable<(int Class, int Level)> Lines(KrynnRecord r, byte trained)
    {
        for (int i = 0; i < 8; i++)
            if (S(r[F.Levels + i]) > 0 && (Bit(i) & trained) != 0)
                yield return (i, S((byte)(r[F.Levels + i] + 1)));
    }

    /// <summary>
    /// <c>:4d9e</c> after the yes: the levels of <paramref name="trained"/> (a drained level 0xD8 given back with its
    /// share of 0xD9), the class recalculation, the mage's fixed spells while <paramref name="creating"/>, the HP gain
    /// (<c>:4b3a</c>, when the level-at-change 0xD7 is below the highest 0xD6) with dice from
    /// <paramref name="roll"/>(sides, count). Returns whether the program now offers a spell to learn (mage level up,
    /// or a ranger above 8; never while creating): the caller sets it with <see cref="Learn"/>.
    /// </summary>
    public bool LevelUp(EclCharacter c, byte trained, bool creating, Func<int, int, int> roll)
    {
        if (IsDkk)
            return DkkLevelUp(c, trained, creating, roll);
        KrynnRecord r = c.Record;
        int classes = 0;
        sbyte mage = S(r[F.Levels + 5]);
        r[F.ItemUsability] = 0;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[F.Levels + i]) <= 0)
                continue;
            classes++;
            if ((Bit(i) & trained) == 0)
                continue;
            r[F.Levels + i]++;
            if (r.OrZero(F.DrainLevels) != 0)
            {
                c.DrainedHp -= c.DrainedHp / r[F.DrainLevels];
                r[F.DrainLevels]--;
            }
        }
        _recalc.Class(c);
        bool learns = !creating && (mage < S(r[F.Levels + 5]) || S(r[F.Levels + 4]) > 8);
        if (creating)
        {
            switch (r[F.Levels + 5])
            {
                case 2: r[F.SpellsKnown + 0x0F] = 1; break;
                case 3: r[F.SpellsKnown + 0x22] = 1; r[F.SpellsKnown + 0x0A] = 1; break;
                case 4: r[F.SpellsKnown + 0x1F] = 1; break;
                case 5: r[F.SpellsKnown + 0x2F] = 1; break;
            }
        }
        if (S(r.OrZero(F.LevelAtChange)) < S(r[F.LevelHighest]))
            Hp(c, classes, trained, roll);
        return learns;
    }

    /// <summary>The learn rows DS:4208: 4 robes × 4 levels × 10 spell ids (row + 40·robe row + 10·level + k, k 1..10).</summary>
    public const int LearnRows = 0x4208;

    /// <summary>
    /// <c>tpov_00ba:0b21</c>(4), the list Train's pick shows (<c>tpov_00a8:34ec</c> kind 4): for each magic-user level
    /// 1..4 with a slot byte (0x12A + level), the ids of DS:4208's row (robe row 2 for a White Robe 0x5E = 1, else 3;
    /// up to the first 0) that the record does not know (0x62 + id). Ported as read, not run under emulation.
    /// </summary>
    public IReadOnlyList<int> Learnable(KrynnRecord r)
    {
        var list = new List<int>();
        int robe = r[F.Robe] == 1 ? 2 : 3;
        for (int level = 1; level <= Tables.LearnLevels; level++)
        {
            if (r[F.MageSlots + level - 1] == 0)
                continue;
            for (int k = 1; k < 11; k++)
            {
                int id = D(Tables.LearnRows + Tables.LearnStride * robe + 10 * level + k);
                if (id == 0)
                    break;
                if (r.Contains(F.SpellsKnown.PastEnd + id) && r[F.SpellsKnown.PastEnd + id] == 0 && !list.Contains(id))
                    list.Add(id);
            }
        }
        return list;
    }

    /// <summary>A spell's level (the spell table DS:31B3 + 16·id, field 1), the list's headings.</summary>
    public int SpellLevel(int id) => S(D(Tables.Spells + 1 + 16 * id));

    /// <summary>The spell the pick gave (<c>tpov_00a8:34ec</c>; 0 = none) marked known (0x62 + id).</summary>
    public static void Learn(EclCharacter c, int spell)
    {
        KrynnRecord r = c.Record;
        if (spell is > 0 and < 0x100 - 0x62 && r.Contains(F.SpellsKnown.PastEnd + spell))
            r[F.SpellsKnown.PastEnd + spell] = 1;
    }

    /// <summary>
    /// <c>:4789</c>: the Constitution HP bonus of class <paramref name="cls"/>: DS:3C53[current Con 0x19] (signed), plus
    /// for a fighter, ranger or knight 1 at 17, 2 at 18, 3 at 19–20, 4 at 21–23, 5 at 24–25.
    /// </summary>
    public int ConBonus(KrynnRecord r, int cls)
    {
        int b = S(D(Tables.ConTable + r[F.Abilities + 4]));
        if (cls is 2 or 7 or 4 || (cls == 3 && IsDkk)) // DKoK (tpov_0092:310e) counts the paladin
            b += r[F.Abilities + 4] switch { 17 => 1, 18 => 2, 19 or 20 => 3, >= 21 and <= 23 => 4, 24 or 25 => 5, _ => 0 };
        return S((byte)b);
    }

    /// <summary>Create's HP roll: <c>:4b3a(classes, 0xFF, record)</c> (every class held, the creation case).</summary>
    public void CreateHp(EclCharacter c, int classes, Func<int, int, int> roll) => Hp(c, classes, 0xFF, roll);

    /// <summary><c>:4b3a(classes, trained, record)</c>.</summary>
    private void Hp(EclCharacter c, int classes, byte trained, Func<int, int, int> roll)
    {
        KrynnRecord r = c.Record;
        if (classes == 0 && IsDkk) // tpov_0092:3193
        {
            (c.Hp, c.HpRolled, c.HpMax) = (0, 0, 0);
            return;
        }
        var (sum, con) = HpDice(r, trained, roll);
        if (Faithful)
        {
            byte gain = (byte)((byte)sum / classes);
            if (gain == 0)
                gain = 1;
            byte oldMax = r[F.HpMax], oldHp = r[F.Hp];
            r[F.HpRolled] += gain;
            r[F.HpMax] = (byte)(r[F.HpMax] + gain + (byte)con / classes);
            byte taken = (byte)(oldMax - oldHp);
            r[F.Hp] = IsDkk && r[F.HpMax] < taken ? (byte)0 : (byte)(r[F.HpMax] - taken);
            return;
        }
        int g = Math.Max(1, sum / classes), lost = c.HpMax - c.Hp;
        c.HpRolled += g;
        c.HpMax = Math.Max(0, c.HpMax + g + con / classes);
        c.Hp = Math.Max(0, c.HpMax - lost);
    }

    /// <summary>The first half of <c>:4b3a</c> (DKoK <c>tpov_0092:3193</c>): the better of two rolls per class of
    /// <paramref name="trained"/> below its dice cap, and the Constitution bonus times the dice.</summary>
    private (int Sum, int Con) HpDice(KrynnRecord r, byte trained, Func<int, int, int> roll)
    {
        int sum = 0, con = 0;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[F.Levels + i]) <= 0 || (Bit(i) & trained) == 0)
                continue;
            if (r[F.Levels + i] < D(Tables.DiceCap + i))
            {
                int count = S(r[F.Levels + i]) < 2 ? (i == 0 && S(r[F.Deity]) > 4 ? 1 : D(Tables.DiceCount + i)) : 1;
                int a = roll(D(Tables.DiceSides + i), count), b = roll(D(Tables.DiceSides + i), count);
                sum += Faithful ? (byte)Math.Max(a, b) : Math.Max(a, b);
                con += count * ConBonus(r, i);
            }
            else
            {
                // assigned, not added: a class past its dice replaces the sum so far (kept as read)
                sum = i switch { 2 or 7 => 3, 3 when IsDkk => 3, 4 or 0 or 6 => 2, 5 => 1, _ => sum };
            }
        }
        return (sum, con);
    }

    /// <summary>The class names table (DS:0F5A, 27-byte Pascal strings, cleric first; the same table
    /// <c>CokItemClassBits</c> reads); null when the slot is empty.</summary>
    public string? ClassName(int cls)
    {
        if (cls is < 0 or > 7)
            return null;
        int at = Tables.ClassNames + 27 * cls, n = Math.Min((int)D(at), 26);
        var chars = new char[n];
        for (int k = 0; k < n; k++)
            chars[k] = (char)D(at + 1 + k);
        return n == 0 ? null : new string(chars);
    }

    /// <summary>What K shows for the current knight.</summary>
    public enum Knighthood
    {
        /// <summary>Not a knight, or a Rose knight: K returns at once.</summary>
        None,
        /// <summary>No order to rise from (order 0 or above 3 with knight level 0 or below): the line alone.</summary>
        Silent,
        /// <summary>The knight level or XP is short (Crown: above 2 and 12,000; Sword: above 3 and 27,000).</summary>
        TooLow,
        /// <summary>An ability is under the next order's minimum (DS:0B7E / DS:0B84).</summary>
        Abilities,
        /// <summary>Qualifies: the line offers C.</summary>
        Qualifies,
    }

    /// <summary><c>:5812</c> after the member pick.</summary>
    public Knighthood Knight(KrynnRecord r)
    {
        sbyte level = S(r[F.Levels + 7]);
        if (level == 0 || (level > 0 && r[F.KnightOrder] == 3))
            return Knighthood.None;
        (int min, int xp, int mins) = r[F.KnightOrder] switch
        {
            1 => (2, Need(4, 3), Tables.CrownMinimums),
            2 => (3, Need(5, 4), Tables.SwordMinimums),
            _ => (-1, 0, 0),
        };
        if (min < 0)
            return Knighthood.Silent;
        if (level <= min || r.Xp < xp)
            return Knighthood.TooLow;
        for (int k = 0; k < 6; k++)
            if (r[F.AbilitiesPermanent + k] < D(mins + k))
                return Knighthood.Abilities;
        return Knighthood.Qualifies;
    }

    /// <summary>
    /// <c>:567f</c>: the knight joins the next order; short of the new row's XP for the current knight level, the
    /// level drops by one and takes its share of the rolled HP and the Constitution adjustment (<c>tpov_00a4:257c</c>,
    /// class 7) with it; then the class recalculation.
    /// </summary>
    public void Advance(EclCharacter c)
    {
        if (IsDkk)
        {
            DkkAdvance(c);
            return;
        }
        KrynnRecord r = c.Record;
        sbyte level = S(r[F.Levels + 7]);
        int row = r[F.KnightOrder] == 1 ? 4 : 5;
        if (r.Xp < Need(row, level))
        {
            r[F.Levels + 7]--;
            int adj = CokModify.ConAdjust(r, 7);
            if (Faithful)
            {
                byte q = (byte)(r[F.HpRolled] / (level + 1));
                r[F.HpRolled] -= q;
                r[F.HpMax] = (byte)(r[F.HpMax] - (byte)(q + adj));
                if (r[F.HpMax] <= r[F.Hp])
                    r[F.Hp] = r[F.HpMax];
            }
            else
            {
                int q = c.HpRolled / (level + 1);
                c.HpRolled -= q;
                c.HpMax = Math.Max(0, c.HpMax - q - adj);
                if (c.HpMax <= c.Hp)
                    c.Hp = c.HpMax;
            }
        }
        r[F.KnightOrder]++;
        _recalc.Class(c);
    }
}

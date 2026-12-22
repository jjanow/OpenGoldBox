using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Train (<c>tpov_00a4:4d9e</c>) and knighthood (K, <c>tpov_00a4:5812</c> with
/// <c>:567f</c>) on the start menu, docs/re/cok-party.md. CoK's own variant of Curse's <c>CotabTraining</c>: no fee,
/// the hall byte (the area's +0x550, <see cref="CokStartMenu.HallCell"/>), the status byte 0x188, the Constitution
/// bonus only for the classes trained and times their dice count, the XP rows of <c>tpov_00e6:371e</c>. Reads the
/// program's data segment (dice DS:0B6E/0B76, knight minimums DS:0B7E/0B84, class bits DS:38F2, dice cap DS:3903,
/// Con table DS:3C53, XP rows DS:3C65); the class recalculation after a level is <see cref="CokRecalc.Class"/>.
/// Oracle: <c>tools/scripts/cok_party_oracle.py</c>, CokTrainingProgramTests.
/// </summary>
public sealed class CokTraining
{
    public const int ClassBits = 0x38F2, DiceCap = 0x3903, DiceCount = 0x0B6E, DiceSides = 0x0B76,
        CrownMinimums = 0x0B7E, SwordMinimums = 0x0B84, ConTable = 0x3C53, XpRows = 0x3C65, XpRowStride = 99;

    private readonly byte[] _ds = new byte[0x10000];
    private readonly CokRecalc _recalc;

    /// <param name="ds">CoK v1.2's data segment (shorter = the rest reads 0).</param>
    /// <param name="recalc">The class recalculation (<c>tpov_00f7:0433</c>) run after the levels.</param>
    public CokTraining(ReadOnlySpan<byte> ds, CokRecalc recalc)
    {
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        _recalc = recalc;
    }

    /// <summary>DS:7140, the program's debug flag: no status or hall test, XP raised to what a level needs.</summary>
    public bool Debug { get; init; }

    /// <summary>
    /// The program's byte arithmetic in the HP gain (<c>:4b3a</c>) and the knight's loss (<c>:567f</c>): fields wrap at
    /// 256, and the Constitution sum is divided by the class count unsigned, so a multi-class character with a
    /// negative bonus gains about 127 HP (original bug, docs/re/original-bugs.md). Off: the int HP properties, a signed
    /// division, nothing below 0. Oracle tests set it.
    /// </summary>
    public bool Faithful { get; init; }

    private byte D(int off) => _ds[off & 0xFFFF];
    private static sbyte S(byte b) => (sbyte)b;
    private int Dword(int off) => D(off) | D(off + 1) << 8 | D(off + 2) << 16 | D(off + 3) << 24;

    /// <summary>The class bit of class <paramref name="cls"/> (DS:38F2: knight and ranger share 16).</summary>
    public byte Bit(int cls) => D(ClassBits + cls);

    /// <summary>
    /// <c>tpov_00e6:371e</c>: the XP row of class <paramref name="cls"/>: cleric 0 (deity 0x5D above 4: 1), fighter 2,
    /// knight 3/4/5 by its order 0x5C (Crown, Sword, Rose), ranger 6, mage 7 (White Robe, 0x5E = 1) or 8, thief 9.
    /// Null where the program returns an unset local (druid, paladin, a knight with no order): no record of the game
    /// has one (creation starts a knight at order 1, tpov_00a4:06dd).
    /// </summary>
    public static int? ExperienceRow(byte[] r, int cls) => cls switch
    {
        0 => S(r[0x5D]) > 4 ? 1 : 0,
        2 => 2,
        4 => 6,
        5 => r[0x5E] == 1 ? 7 : 8,
        6 => 9,
        7 => r[0x5C] switch { 1 => 3, 2 => 4, 3 => 5, _ => null },
        _ => null,
    };

    /// <summary>XP row <paramref name="row"/>'s entry <paramref name="index"/> (the XP level index − 1 needs; −1 past the
    /// last level; read as the program does, past the row's end too).</summary>
    public int Need(int row, int index) => Dword(XpRows + XpRowStride * row + 4 * index);

    private static int Xp(byte[] r) => r[0x116] | r[0x117] << 8 | r[0x118] << 16 | r[0x119] << 24;

    private static void SetXp(byte[] r, int v)
    {
        r[0x116] = (byte)v;
        r[0x117] = (byte)(v >> 8);
        r[0x118] = (byte)(v >> 16);
        r[0x119] = (byte)(v >> 24);
    }

    /// <summary>A kender (race 5) fighter or ranger at their limit: level 7; 6 with Strength 17; 5 below 17 (the base
    /// byte 0x10, as the program reads it).</summary>
    public static bool AtRaceLimit(byte[] r, int cls, int level) =>
        r[0x5A] == 5 && cls is 2 or 4
        && (level == 7 || (level == 6 && r[0x10] == 17) || (level == 5 && r[0x10] < 17));

    /// <summary>Why Train stops before its page.</summary>
    public enum Refusal { None, Status, WrongHall, NotEnoughXp }

    /// <summary>Train's first half: the classes that may go up and the hall's verdict.</summary>
    /// <param name="Refusal">The message the program shows instead of the page (none while creating).</param>
    /// <param name="Trained">The class bits that go up (empty on a refusal).</param>
    /// <param name="NothingToTrain">DS:713F: set when no trainable class is taught here.</param>
    public sealed record Plan(Refusal Refusal, byte Trained, bool NothingToTrain)
    {
        /// <summary>The page and the level-up follow (under <see cref="Debug"/> even with nothing to train: the program
        /// then still recalculates and may add HP).</summary>
        public bool Trains => Refusal == Refusal.None && !NothingToTrain;
    }

    /// <summary>
    /// <c>:4d9e</c> up to its page: the status test, the classes with the XP for their next level, the XP cut to one
    /// below the level after next (written to the record before the hall test, as the program does; not while
    /// <paramref name="creating"/>, DS:4B58), and the hall test on <paramref name="hall"/>. Classes with no
    /// row (<see cref="ExperienceRow"/>) are left out.
    /// </summary>
    public Plan Begin(EclCharacter c, byte hall, bool creating)
    {
        var r = c.Record;
        if (r[0x188] != 0 && !Debug)
            return new Plan(Refusal.Status, 0, false);
        byte held = 0, ready = 0;
        long cap = 0;
        int lastRow = 0, lastLevel = 0;
        bool any = false;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[0xF9 + i]) <= 0)
                continue;
            held += Bit(i);
            int level = r[0xF9 + i];
            if (ExperienceRow(r, i) is not { } row)
                continue;
            (lastRow, lastLevel, any) = (row, level, true);
            if (AtRaceLimit(r, i, level))
                continue;
            int need = Need(row, S((byte)(level + 1)));
            if (!(Xp(r) >= need || Debug) || need <= 0)
                continue;
            if (Debug && Xp(r) < need)
                SetXp(r, need);
            ready += Bit(i);
            Cap(ref cap, Need(row, S((byte)(level + 2))), Xp(r));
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
                Cap(ref cap, Need(lastRow, S((byte)(lastLevel + 2))), Xp(r));
        }
        if (cap > 0 && !creating)
            SetXp(r, (int)cap);
        if (!Debug)
        {
            if ((held & hall) == 0 && !creating)
                return new Plan(Refusal.WrongHall, 0, false);
            if ((ready & hall) == 0)
                return new Plan(creating ? Refusal.None : Refusal.NotEnoughXp, 0, true);
        }
        return new Plan(Refusal.None, Debug ? ready : (byte)(ready & hall), false);
    }

    private static void Cap(ref long cap, int next, int xp)
    {
        if (next > 0 && next <= xp && cap < next)
            cap = next - 1L;
    }

    /// <summary>The page's lines: each class going up and its new level (class, level).</summary>
    public IEnumerable<(int Class, int Level)> Lines(byte[] r, byte trained)
    {
        for (int i = 0; i < 8; i++)
            if (S(r[0xF9 + i]) > 0 && (Bit(i) & trained) != 0)
                yield return (i, S((byte)(r[0xF9 + i] + 1)));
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
        var r = c.Record;
        int classes = 0;
        sbyte mage = S(r[0xFE]);
        r[0x11A] = 0;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[0xF9 + i]) <= 0)
                continue;
            classes++;
            if ((Bit(i) & trained) == 0)
                continue;
            r[0xF9 + i]++;
            if (r[0xD8] != 0)
            {
                r[0xD9] -= (byte)(r[0xD9] / r[0xD8]);
                r[0xD8]--;
            }
        }
        _recalc.Class(c);
        bool learns = !creating && (mage < S(r[0xFE]) || S(r[0xFD]) > 8);
        if (creating)
        {
            switch (r[0xFE])
            {
                case 2: r[0x71] = 1; break;
                case 3: r[0x84] = 1; r[0x6C] = 1; break;
                case 4: r[0x81] = 1; break;
                case 5: r[0x91] = 1; break;
            }
        }
        if (S(r[0xD7]) < S(r[0xD6]))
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
    public IReadOnlyList<int> Learnable(byte[] r)
    {
        var list = new List<int>();
        int robe = r[0x5E] == 1 ? 2 : 3;
        for (int level = 1; level <= 4; level++)
        {
            if (r[0x12A + level] == 0)
                continue;
            for (int k = 1; k < 11; k++)
            {
                int id = D(LearnRows + 40 * robe + 10 * level + k);
                if (id == 0)
                    break;
                if (0x62 + id < r.Length && r[0x62 + id] == 0 && !list.Contains(id))
                    list.Add(id);
            }
        }
        return list;
    }

    /// <summary>A spell's level (the spell table DS:31B3 + 16·id, field 1), the list's headings.</summary>
    public int SpellLevel(int id) => S(D(0x31B4 + 16 * id));

    /// <summary>The spell the pick gave (<c>tpov_00a8:34ec</c>; 0 = none) marked known (0x62 + id).</summary>
    public static void Learn(EclCharacter c, int spell)
    {
        if (spell is > 0 and < 0x100 - 0x62)
            c.Record[0x62 + spell] = 1;
    }

    /// <summary>
    /// <c>:4789</c>: the Constitution HP bonus of class <paramref name="cls"/>: DS:3C53[current Con 0x19] (signed), plus
    /// for a fighter, ranger or knight 1 at 17, 2 at 18, 3 at 19–20, 4 at 21–23, 5 at 24–25.
    /// </summary>
    public int ConBonus(byte[] r, int cls)
    {
        int b = S(D(ConTable + r[0x19]));
        if (cls is 2 or 7 or 4)
            b += r[0x19] switch { 17 => 1, 18 => 2, 19 or 20 => 3, >= 21 and <= 23 => 4, 24 or 25 => 5, _ => 0 };
        return S((byte)b);
    }

    /// <summary>Create's HP roll: <c>:4b3a(classes, 0xFF, record)</c> (every class held, the creation case).</summary>
    public void CreateHp(EclCharacter c, int classes, Func<int, int, int> roll) => Hp(c, classes, 0xFF, roll);

    /// <summary><c>:4b3a(classes, trained, record)</c>.</summary>
    private void Hp(EclCharacter c, int classes, byte trained, Func<int, int, int> roll)
    {
        var r = c.Record;
        int sum = 0, con = 0;
        for (int i = 0; i < 8; i++)
        {
            if (S(r[0xF9 + i]) <= 0 || (Bit(i) & trained) == 0)
                continue;
            if (r[0xF9 + i] < D(DiceCap + i))
            {
                int count = S(r[0xF9 + i]) < 2 ? (i == 0 && S(r[0x5D]) > 4 ? 1 : D(DiceCount + i)) : 1;
                int a = roll(D(DiceSides + i), count), b = roll(D(DiceSides + i), count);
                sum += Faithful ? (byte)Math.Max(a, b) : Math.Max(a, b);
                con += count * ConBonus(r, i);
            }
            else
            {
                // assigned, not added: a class past its dice replaces the sum so far (kept as read)
                sum = i switch { 2 or 7 => 3, 4 or 0 or 6 => 2, 5 => 1, _ => sum };
            }
        }
        if (Faithful)
        {
            byte gain = (byte)((byte)sum / classes);
            if (gain == 0)
                gain = 1;
            byte oldMax = r[0x62], oldHp = r[0x197];
            r[0x11B] += gain;
            r[0x62] = (byte)(r[0x62] + gain + (byte)con / classes);
            r[0x197] = (byte)(r[0x62] - (oldMax - oldHp));
            return;
        }
        int g = Math.Max(1, sum / classes), lost = c.HpMax - c.Hp;
        c.HpRolled += g;
        c.HpMax = Math.Max(0, c.HpMax + g + con / classes);
        c.Hp = Math.Max(0, c.HpMax - lost);
    }

    /// <summary>The class names table (DS:0F5A, 27-byte Pascal strings, cleric first; the same table
    /// <c>CokItemClassBits</c> reads); null when the slot is empty.</summary>
    public string? ClassName(int cls)
    {
        if (cls is < 0 or > 7)
            return null;
        int at = 0x0F5A + 27 * cls, n = Math.Min((int)D(at), 26);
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
    public Knighthood Knight(byte[] r)
    {
        sbyte level = S(r[0x100]);
        if (level == 0 || (level > 0 && r[0x5C] == 3))
            return Knighthood.None;
        (int min, int xp, int mins) = r[0x5C] switch
        {
            1 => (2, Dword(0x3DFD), CrownMinimums),
            2 => (3, Dword(0x3E64), SwordMinimums),
            _ => (-1, 0, 0),
        };
        if (min < 0)
            return Knighthood.Silent;
        if (level <= min || Xp(r) < xp)
            return Knighthood.TooLow;
        for (int k = 0; k < 6; k++)
            if (r[0x10 + 2 * k] < D(mins + k))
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
        var r = c.Record;
        sbyte level = S(r[0x100]);
        int row = r[0x5C] == 1 ? 4 : 5;
        if (Xp(r) < Need(row, level))
        {
            r[0x100]--;
            int adj = CokModify.ConAdjust(r, 7);
            if (Faithful)
            {
                byte q = (byte)(r[0x11B] / (level + 1));
                r[0x11B] -= q;
                r[0x62] = (byte)(r[0x62] - (byte)(q + adj));
                if (r[0x62] <= r[0x197])
                    r[0x197] = r[0x62];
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
        r[0x5C]++;
        _recalc.Class(c);
    }
}

using GoldBox.Core.Game;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's training: the start menu's Train <c>tpov_00a7:4d07</c> (GAME.OVR 0x24CEE) with its
/// hit-point routines <c>:49e0</c> and <c>:45c1</c> (docs/re/cotab-start-menu.md "Train"). Create runs the same
/// routine with DS:4FE1 = 1 to raise a new character to the level its XP buys (<see cref="TrainOnce"/> with
/// <c>creating</c>); the hall runs it with DS:4FE1 = 0.
/// </summary>
public static class CotabTraining
{
    /// <summary>DS offsets (v1.3): the class training bits, the level above which HP stop being rolled, the HP dice
    /// count and sides, the Constitution HP bonus.</summary>
    public const int ClassBits = 0x3EAA, NameLevel = 0x3EBB, HpDiceCount = 0x081A, HpDiceSides = 0x0822,
        ConHp = 0x4281;

    /// <summary>
    /// The program's original bugs the engine fixes on these routines, or keeps for byte checks.
    /// <see cref="ClassThiefResidue"/>: the thief skills' stale bonus in the class recalculation tpov_00fe:03c6 (program
    /// 7, fixed 0; docs/re/original-bugs.md "Thief skills +7"). <see cref="CreateThiefResidue"/>: the same stale local
    /// when Create calls the thief-skill routine at the class pick (overwritten by the training's recalculation).
    /// </summary>
    public sealed record Fixes(int ClassThiefResidue, int CreateThiefResidue)
    {
        public static Fixes Faithful { get; } = new(7, 7);
        public static Fixes Fixed { get; } = new(0, 0);
    }

    private static sbyte S8(byte b) => (sbyte)b;

    private static int Dice(Func<ushort, ushort> random, int sides, int count)
    {
        int s = 0;
        for (int k = 0; k < count; k++)
            s += random((ushort)sides) + 1;
        return s & 0xFF;
    }

    /// <summary>
    /// tpov_00a7:49e0(record, mask): for each class held whose bit DS:3EAA is in <paramref name="mask"/>: below its
    /// name level DS:3EBB, the better of two rolls of DS:081A dice (one die above level 1) of DS:0822 sides, added up;
    /// at or above it the total is set (not added) to 3 for fighter and paladin, 2 for cleric, ranger and thief, 1 for
    /// magic-user. A byte.
    /// </summary>
    public static int HitDice(byte[] r, CotabProgram ds, int mask, Func<ushort, ushort> random)
    {
        int sum = 0;
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0 || (ds.At(ClassBits + i) & mask) == 0)
                continue;
            if (r[0x109 + i] < ds.At(NameLevel + i))
            {
                int count = S8(r[0x109 + i]) > 1 ? 1 : ds.At(HpDiceCount + i);
                int a = Dice(random, ds.At(HpDiceSides + i), count);
                int b = Dice(random, ds.At(HpDiceSides + i), count);
                sum += Math.Max(a, b);
            }
            else
                sum = i switch { 2 or 3 => 3, 4 or 0 or 6 => 2, 5 => 1, _ => sum };
        }
        return sum & 0xFF;
    }

    /// <summary>
    /// tpov_00a7:45c1: per class held below its name level, DS:4281[Con]; a fighter, paladin or ranger (class byte
    /// 0x75 = 2, 3, 4) adds 1 for Con 17, 2 for 18, 3 for 19–20, 4 for 21–23, 5 for 24–25; a first-level ranger
    /// doubles the running total at the ranger's turn. Signed byte.
    /// </summary>
    public static int ConBonus(byte[] r, CotabProgram ds)
    {
        sbyte b = 0;
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0 || r[0x109 + i] >= ds.At(NameLevel + i))
                continue;
            b = (sbyte)(b + ds.S8(ConHp + r[0x19]));
            if (S8(r[0x75]) is 2 or 3 or 4)
                b = (sbyte)(b + r[0x19] switch { 17 => 1, 18 => 2, 19 or 20 => 3, >= 21 and <= 23 => 4, 24 or 25 => 5, _ => 0 });
            if (i == 4 && r[0x10D] == 1)
                b = (sbyte)(b * 2);
        }
        return b;
    }

    /// <summary>The XP DS:4293 + 99·class + 4·level (a long) needed for <paramref name="level"/>.</summary>
    public static long XpFor(CotabProgram ds, int cls, int level)
    {
        int o = CotabProgram.Experience + cls * 99 + (sbyte)level * 4;
        return (int)(ds.At(o) | ds.At(o + 1) << 8 | ds.At(o + 2) << 16 | ds.At(o + 3) << 24);
    }

    public static long Xp(byte[] r) => (int)(r[0x127] | r[0x128] << 8 | r[0x129] << 16 | r[0x12A] << 24);

    /// <summary>
    /// The demi-human level limits of tpov_00a7:4d07 (by race, base class, level and current Str 0x11 / Int 0x13):
    /// true when the class may not rise.
    /// </summary>
    public static bool AtRaceLimit(byte[] r, int cls, int lvl)
    {
        int str = r[0x11], intl = r[0x13];
        switch (r[0x74])
        {
            case 1:
                return cls == 2 && (lvl == 9 || (lvl == 8 && str == 17) || (lvl == 7 && str < 17));
            case 2:
                return (cls == 2 && (lvl == 7 || (lvl == 6 && str == 17) || (lvl == 5 && str < 17)))
                       || (cls == 5 && (lvl == 11 || (lvl == 9 && intl < 17) || (lvl == 10 && intl == 17)));
            case 3:
                return cls == 2 && (lvl == 6 || (lvl == 5 && str < 18));
            case 4:
                if (cls == 0 && lvl == 5)
                    return true;
                return (cls is 2 or 4 && (lvl == 8 || (lvl == 7 && str == 17) || (lvl == 6 && str < 17)))
                       || (cls == 5 && (lvl == 8 || (lvl == 7 && intl == 17) || (lvl == 6 && intl < 17)));
            case 5:
                return cls == 2 && (lvl == 6 || (lvl == 5 && str == 17) || (lvl == 4 && str < 17));
            default:
                return false;
        }
    }

    /// <summary>Whether class <paramref name="cls"/> may not rise from <paramref name="lvl"/>: Gateway's level limit of the class
    /// (<see cref="CotabProgram.TrainingLimits"/>, for humans too) or the race's (<see cref="AtRaceLimit"/>, off under the race cheat).</summary>
    public static bool AtLimit(byte[] r, CotabProgram ds, int cls, int lvl) =>
        (ds.TrainingLimits is { } most && lvl >= most[cls]) || RaceLimitCheat.Stops(AtRaceLimit(r, cls, lvl));

    /// <summary>
    /// The class bits (DS:3EAA sum) of the classes that may train: held, not at their race limit, the XP reaching the
    /// next level's, and the next level's XP above 0.
    /// </summary>
    public static int Trainable(byte[] r, CotabProgram ds)
    {
        int bits = 0;
        long xp = Xp(r);
        for (int i = 0; i <= 7; i++)
        {
            int lvl = S8(r[0x109 + i]);
            if (lvl <= 0 || AtLimit(r, ds, i, r[0x109 + i]))
                continue;
            long next = XpFor(ds, i, lvl + 1);
            if (next <= xp && next > 0)
                bits += ds.At(ClassBits + i);
        }
        return bits & 0xFF;
    }

    /// <summary>
    /// The level-up of tpov_00a7:4d07 once the classes in <paramref name="mask"/> are chosen: each held class in the
    /// mask rises a level (a drained character gets a level of the drain back: 0xE8 −= 0xE8 / 0xE7, 0xE7 − 1); the class
    /// recalculation tpov_00fe:03c6; when <paramref name="creating"/> a magic-user gets the fixed spells of its new
    /// level (2: 15; 3: 34, 10; 4: 31; 5: 47); then, while the highest level 0xE5 is above the level at a class change
    /// 0xE6, the hit points: <see cref="HitDice"/> of the mask over the classes held (at least 1) onto the rolled HP
    /// 0x12C, and that with <see cref="ConBonus"/> over the classes (at least 1) onto max and current HP. Returns the
    /// magic-user level before (the caller's spell pick compares it). With <paramref name="who"/> (the record's
    /// character) the hit points go through its int properties, so HP above 255 rise whole (wide-hp.md section 3);
    /// without it the program's bytes.
    /// </summary>
    public static int LevelUp(byte[] r, CotabProgram ds, Func<ushort, ushort> random, int mask, bool creating, Fixes fixes,
        GoldBox.Core.Ecl.EclCharacter? who = null)
    {
        int held = 0;
        int mageBefore = r[0x10E];
        r[0x12B] = 0;
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0)
                continue;
            held++;
            if ((ds.At(ClassBits + i) & mask) == 0)
                continue;
            r[0x109 + i]++;
            if (r[0xE7] != 0)
            {
                if (who is not null)
                    who.DrainedHp -= who.DrainedHp / r[0xE7]; // whole above 255 (wide-hp.md section 7)
                else
                    r[0xE8] = (byte)(r[0xE8] - r[0xE8] / r[0xE7]);
                r[0xE7]--;
            }
        }
        CotabPorImport.RecalcClassStats(r, ds, fixes.ClassThiefResidue);
        if (creating)
        {
            switch (r[0x10E])
            {
                case 2: r[0x87] = 1; break;
                case 3: r[0x9A] = 1; r[0x82] = 1; break;
                case 4: r[0x97] = 1; break;
                case 5: r[0xA7] = 1; break;
            }
        }
        if (S8(r[0xE6]) < S8(r[0xE5]))
        {
            int hp = HitDice(r, ds, mask, random);
            int t = hp / held;
            if (t == 0)
                t = 1;
            int t2 = (hp + ConBonus(r, ds)) / held;
            if (t2 < 1)
                t2 = 1;
            if (who is not null)
            {
                int gap = who.HpMax - who.Hp;
                if (gap < 0)
                    gap &= 0xFF; // HP above the maximum: the program's byte difference wraps (kept)
                who.HpRolled += t;
                who.HpMax += t2;
                who.Hp = Math.Max(0, who.HpMax - gap);
            }
            else
            {
                r[0x12C] = (byte)(r[0x12C] + t);
                byte cur = r[0x1A4], max = r[0x78];
                r[0x78] = (byte)(r[0x78] + t2);
                r[0x1A4] = (byte)(r[0x78] - (byte)(max - cur));
            }
        }
        return mageBefore;
    }

    /// <summary>
    /// tpov_00a7:4d07 as Create calls it (DS:4FE1 = 1, the hall mask 0xFF, not in debug): the trainable classes; none
    /// → false (DS:75A0 := 1, Create's loop ends); else <see cref="LevelUp"/> on them and true.
    /// </summary>
    public static bool TrainOnce(byte[] r, CotabProgram ds, Func<ushort, ushort> random, int hallMask, bool creating,
        Fixes fixes)
    {
        int mask = Trainable(r, ds) & hallMask;
        if (mask == 0)
            return false;
        LevelUp(r, ds, random, mask, creating, fixes);
        return true;
    }

    // ---- the hall (DS:4FE1 = 0) -----------------------------------------------------------------------------------------

    /// <summary>Why the hall refuses (each a message on the bottom line, root:579f; keys in <c>CotabTextCatalog</c>).</summary>
    public enum Refusal
    {
        None,
        /// <summary>Status 0x195 not okay (the message at CS:4C47).</summary>
        Status,
        /// <summary>Under 1000 gold (CS:4C66).</summary>
        Money,
        /// <summary>No class the hall trains (CS:4C7E).</summary>
        WrongHall,
        /// <summary>No class with the experience (CS:4C9D).</summary>
        NotEnoughXp,
    }

    /// <summary>DS:0CA4: the five coin values in copper (dwords); DS:0CB0: the gold piece's.</summary>
    public const int CoinValues = 0x0CA4, GoldValue = 0x0CB0, Coins = 0xFB;

    /// <summary>The training fee in gold.</summary>
    public const int Fee = 1000;

    private static int Dword(CotabProgram ds, int o) => ds.At(o) | ds.At(o + 1) << 8 | ds.At(o + 2) << 16 | ds.At(o + 3) << 24;

    private static ushort CoinWord(byte[] r, int k) => (ushort)(r[Coins + 2 * k] | r[Coins + 2 * k + 1] << 8);

    private static void SetCoinWord(byte[] r, int k, ushort v)
    {
        r[Coins + 2 * k] = (byte)v;
        r[Coins + 2 * k + 1] = (byte)(v >> 8);
    }

    /// <summary>tpov_00af:33ae: the coins 0..4 in gold, (Σ coins × value + 100) div DS:0CB0 (signed longs).</summary>
    public static int Gold(byte[] r, CotabProgram ds)
    {
        int sum = 0;
        for (int k = 0; k <= 4; k++)
            sum = unchecked(sum + CoinWord(r, k) * Dword(ds, CoinValues + 4 * k));
        return unchecked(sum + 100) / Dword(ds, GoldValue);
    }

    /// <summary>
    /// tpov_00a7:4ae0 (record, gold), Pool of Radiance's payment 0x1DC6C on Curse's coins (training.md "Payment"): the
    /// price in copper C = gold × 200; from coin 0 up while C &gt; 0, n = C div value + 1 (a word, at most the coins
    /// held), C − n·value, coins − n; then while C &lt; 0, change from coin 4 down.
    /// </summary>
    public static void Pay(byte[] r, CotabProgram ds, int gold)
    {
        int cost = unchecked(gold * 200);
        int k = 0;
        while (cost > 0)
        {
            int v = Dword(ds, CoinValues + 4 * k);
            ushort n = unchecked((ushort)(cost / v + 1));
            ushort held = CoinWord(r, k);
            if (held < n)
                n = held;
            cost = unchecked(cost - n * v);
            SetCoinWord(r, k, (ushort)(held - n));
            k++;
        }
        if (cost >= 0)
            return;
        cost = unchecked(-cost);
        k = 4;
        while (cost > 0)
        {
            int v = Dword(ds, CoinValues + 4 * k);
            ushort n = unchecked((ushort)(cost / v));
            cost = unchecked(cost - n * v);
            SetCoinWord(r, k, unchecked((ushort)(CoinWord(r, k) + n)));
            k--;
        }
    }

    /// <summary>
    /// tpov_00a7:4d07's checks in the hall (DS:4FE1 = 0, not in debug), in the program's order: the status; the gold;
    /// the trainable classes (bits summed into a byte) and the XP cap: a class whose XP reaches two levels up caps the
    /// XP one below that level's. Then the routine's second pass keeps <b>one</b> class: among the trainable ones, the
    /// one whose XP for the next level is highest, where "the next level" is read at the level of the <b>last</b>
    /// class held (a value left from the first loop), and its own two-levels-up cap. The program writes a cap above
    /// 0 into the XP now, before the hall's own test (<paramref name="cutBeforeQuestion"/>, the oracle's); the engine
    /// returns it, to be written when the character trains (docs/re/original-bugs.md;
    /// <see cref="GoldBox.Core.Game.TrainingVisit.Cut"/>). Returns the refusal, the trained mask (the class bits AND the hall's
    /// byte <paramref name="hallByte"/>) and the cap (0: none). <paramref name="counted"/>: the experience to go by
    /// (<see cref="GoldBox.Core.Game.TrainingVisit.Counted"/>; null, or with free training: the record's). <paramref name="free"/>: DS:8B89, no gold check (and no fee).
    /// <paramref name="freeTraining"/>: the Amiga's free training (A4 −0x2484, set by the start menu's J; h0:168e8, read
    /// s164, docs/re/cotab-amiga-art.md §7.2): no status refusal (h0:168fa), no gold check (h0:1692a), a class whose XP
    /// is short of the next level is trainable and its XP raised to that level's (h0:16b6c, h0:16b94–16bfa, before the
    /// two-levels-up cap), and no hall test: the mask is the trained class whatever the hall (h0:16d26 / 16d86). DOS's
    /// debug flag DS:75A1 (J with the developer word) is the same in tpov_00a7:4d07 (read s165: the status test, the
    /// 1,000 test, the XP raise before the cap, no hall messages and the mask without the hall byte; the fee skipped in
    /// <see cref="Train"/>'s free); <c>cotab/train-debug-oracle.json</c> holds the program's answers.
    /// </summary>
    public static (Refusal Refusal, int Mask, int Cap) Check(byte[] r, CotabProgram ds, int hallByte, bool free = false,
        bool freeTraining = false, int? counted = null, bool cutBeforeQuestion = false)
    {
        if (r[0x195] != 0 && !freeTraining)
            return (Refusal.Status, 0, 0);
        if (Gold(r, ds) < Fee && !free && !freeTraining)
            return (Refusal.Money, 0, 0);
        int can = 0, all = 0, last = 0;
        long cap = 0, xp = counted is { } n && !freeTraining ? n : Xp(r);
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0)
                continue;
            all = (all + ds.At(ClassBits + i)) & 0xFF;
            last = r[0x109 + i];
            if (AtLimit(r, ds, i, last))
                continue;
            long next = XpFor(ds, i, last + 1);
            if ((next > xp && !freeTraining) || next <= 0)
                continue;
            if (next > xp)
            {
                xp = next; // h0:16bfa: the record's XP := the next level's
                WriteXp(r, xp);
            }
            can = (can + ds.At(ClassBits + i)) & 0xFF;
            long two = XpFor(ds, i, last + 2);
            if (two > 0 && two <= xp && cap < two)
                cap = two - 1;
        }
        long best = 0;
        int pick = -1;
        for (int i = 0; i <= 7; i++)
        {
            if ((ds.At(ClassBits + i) & can) == 0)
                continue;
            long next = XpFor(ds, i, last + 1);
            if (best < next)
            {
                best = next;
                pick = i;
            }
        }
        if (best > 0)
        {
            can = ds.At(ClassBits + pick);
            long two = XpFor(ds, pick, last + 2);
            if (two > 0 && two <= xp && cap < two)
                cap = two - 1;
        }
        if (cap > 0 && cutBeforeQuestion)
        {
            WriteXp(r, cap);
            cap = 0;
        }
        if (freeTraining)
            return (Refusal.None, can, (int)cap);
        if ((all & hallByte) == 0)
            return (Refusal.WrongHall, 0, 0);
        if ((can & hallByte) == 0)
            return (Refusal.NotEnoughXp, 0, 0);
        return (Refusal.None, can & hallByte, (int)cap);
    }

    private static void WriteXp(byte[] r, long xp)
    {
        uint c = (uint)xp;
        r[0x127] = (byte)c;
        r[0x128] = (byte)(c >> 8);
        r[0x129] = (byte)(c >> 16);
        r[0x12A] = (byte)(c >> 24);
    }

    /// <summary>The classes the page lists (held, their bits meeting the mask), with the level each becomes.</summary>
    public static IReadOnlyList<(int Class, int Level)> Lines(byte[] r, CotabProgram ds, int mask)
    {
        var list = new List<(int, int)>();
        for (int i = 0; i <= 7; i++)
            if (S8(r[0x109 + i]) > 0 && (ds.At(ClassBits + i) & mask) != 0)
                list.Add((i, S8(r[0x109 + i]) + 1));
        return list;
    }

    /// <summary>
    /// tpov_00c2:001e outside combat: whether the character can cast spell <paramref name="spell"/> by its class byte
    /// DS:37DC + 16·spell: cleric (0) Wisdom 9 and a cleric level (or an active earlier one) or paladin 9 (or an active
    /// earlier one); druid (1) Wisdom 9 and ranger 7 (or an active earlier one); magic-user (2) Intelligence 9 (the
    /// armoured human's test needs DS:4FD3 = 5, combat); 3 never.
    /// </summary>
    public static bool CanCast(byte[] r, CotabProgram ds, int spell)
    {
        int cls = ds.At(CotabProgram.Spells + (spell & 0x7F) * 16);
        int eca = CotabPorImport.EarlierClassActive(r);
        return cls switch
        {
            0 => r[0x15] >= 9 && (S8(r[0x109]) >= 1 || (eca != 0 && S8(r[0x111]) >= 1) || S8(r[0x10C]) >= 9
                                  || (S8(r[0x114]) >= 9 && eca != 0)),
            1 => r[0x15] >= 9 && (S8(r[0x10D]) >= 7 || (eca != 0 && S8(r[0x115]) >= 7)),
            2 => r[0x13] >= 9,
            _ => false,
        };
    }

    /// <summary>tpov_00c2:0a74 mode 4, the hall's learn list: spells 1..100 with a slot at their class and level
    /// (record 0x12C + 5·class + level), castable, not known.</summary>
    public static IReadOnlyList<int> Learnable(byte[] r, CotabProgram ds)
    {
        var list = new List<int>();
        for (int m = 1; m <= 100; m++)
        {
            int at = 0x12C + ds.S8(CotabProgram.Spells + m * 16) * 5 + ds.S8(CotabProgram.Spells + m * 16 + 1);
            if (r[at] != 0 && CanCast(r, ds, m) && r[0x78 + m] == 0)
                list.Add(m);
        }
        return list;
    }

    /// <summary>
    /// The hall's Yes (tpov_00a7:4d07 after the question): the fee <see cref="Pay"/> unless <paramref name="free"/>
    /// (DS:8B89), <see cref="LevelUp"/> on the mask, and when the magic-user level rose or the ranger is above 8 the learn
    /// list: <paramref name="pick"/> chooses from it (the program asks again until a spell is picked); none is learnt
    /// when the list is empty. Returns the spell learnt, or 0.
    /// </summary>
    public static int Train(byte[] r, CotabProgram ds, Func<ushort, ushort> random, int mask, Fixes fixes,
        Func<IReadOnlyList<int>, int> pick, bool free = false, GoldBox.Core.Ecl.EclCharacter? who = null)
    {
        if (!free)
            Pay(r, ds, Fee);
        int mageBefore = r[0x10E];
        // the pick comes between the class recalculation and the hit points; it draws nothing, so taking it after
        // LevelUp gives the same bytes
        LevelUp(r, ds, random, mask, creating: false, fixes, who);
        if (S8((byte)mageBefore) < S8(r[0x10E]) || S8(r[0x10D]) > 8)
        {
            var list = Learnable(r, ds);
            if (list.Count > 0)
            {
                int s = pick(list);
                r[0x78 + s] = 1;
                return s;
            }
        }
        return 0;
    }
}

using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's character creation: the start menu's Create <c>tpov_00a4:06dd</c> (GAME.OVR 0x208E6;
/// docs/re/cok-party.md "Create"), one step per list so a front end can show each pick. Every step writes the 409-byte
/// record as the program does and every roll draws from the game's generator in the program's order, so the record
/// equals the one the program builds from the same RandSeed and picks (<c>CokCharacterCreationProgramTests</c>, against
/// the routine under emulation by <c>tools/scripts/cok_chargen_oracle.py</c>). The tables are the program's data
/// segment; nothing of the game is in our code. The deity list (a cleric's) is CoK's own step between class and
/// alignment. The record is addressed by field (<see cref="KrynnRecord"/>) and the tables by <see cref="Tables"/>, so the
/// steps Death Knights' Create (<c>tpov_0061:05c7</c>) shares run on its record; the offsets in the comments are CoK's.
/// </summary>
public sealed partial class CokCharacterCreation
{
    /// <summary>CoK's record size.</summary>
    public const int RecordSize = 0x199;

    /// <summary>DS offsets of the tables Create reads (CoK v1.2, <see cref="KrynnTables.Cok"/>): the icon colours (1..6), the race / class list (race × 15:
    /// count, codes), the alignments by class (bits 0..5), the starting age (race × 32 + class × 4: word base, dice
    /// count, sides; multi-class rows at +0, +8 and +20), the age steps (race × 10: four words), the ability limits
    /// (race × 16: Strength low / high / exceptional by gender, then low / high of the other five), the class minimums
    /// (class × 6), THAC0 by class and level (class × 13), the class item bits, the cleric's first spells (1..10, ending
    /// at 0), and the list names (race × 16, gender × 7, class × 27, deity × 12, alignment × 17: Pascal strings; the
    /// one deity of the dwarves at DS:12A1).</summary>
    public const int IconColours = 0x390A, ClassesByRace = 0x3A50, AlignmentsByClass = 0x3C45, StartingAge = 0x3AB9,
        AgeSteps = 0x3B99, AbilityLimits = 0x39E0, ClassMinimums = 0x3BDF, Thac0 = 0x3882, ItemBits = 0x38EA,
        ClericSpells = 0x423A, RaceNames = 0x1140, GenderNames = 0x12D5, ClassNames = 0x0F5A, DeityNames = 0x1259,
        DwarfDeityName = 0x12A1, AlignmentNames = 0x11C0;

    /// <summary>The alignment codes of the list's six bits (CS:0A9A of the routine): LG, LN, NG, N, CG, CN.</summary>
    public static readonly IReadOnlyList<int> AlignmentBits = [0, 1, 3, 4, 6, 7];

    /// <summary>The race list: 7 races, the position (0-based) is the code.</summary>
    public const int RaceCount = 7;

    private readonly byte[] _ds = new byte[0x10000];
    private readonly Func<int, int> _random;
    private readonly CokRecalc _recalc;
    private readonly CokTraining _training;
    private byte _alignmentMask = 0xFF;

    /// <summary>The program's table addresses and strides (the recalculation's).</summary>
    public KrynnTables Tables => _recalc.Tables;

    /// <summary>The character being made (the record, its effect list and, after <see cref="Keep"/>, its items).</summary>
    public EclCharacter Character { get; }

    public byte[] Record => Character.Record;

    /// <summary>
    /// The record before the first list (<c>:06dd</c>–<c>:0763</c>): zeroed; icon colours 0x139..0x13E from
    /// DS:390A[1..6] (colour c gives (c + 8)·16 + c); base AC 0x113 := 50, THAC0 0x59 := 40; status 0x188 := 0; in play
    /// 0x189 := 1; 0xCF := 1; 0x115 := Random(256), the first draw; icon order 0x137 := 10.
    /// </summary>
    /// <param name="ds">The program's data segment (shorter = the rest reads 0).</param>
    /// <param name="random">The game's generator: Random(n) = 0..n − 1.</param>
    /// <param name="recalc">The class routines (<c>tpov_00f7</c>) and the page's stat recalculation <c>tpov_00e6:0d20</c>.</param>
    /// <param name="training">Train <c>:4d9e</c> and the HP routine <c>:4b3a</c> (on the same data segment).</param>
    public CokCharacterCreation(ReadOnlySpan<byte> ds, Func<int, int> random, CokRecalc recalc, CokTraining training)
    {
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        _random = random;
        _recalc = recalc;
        _training = training;
        Character = NewRecord(recalc.Tables);
        KrynnRecord r = Record;
        for (int k = 1; k <= 6; k++)
        {
            int c = D(Tables.IconColours + k);
            r[F.IconColours + k - 1] = (byte)(c + (c + 8) * 16);
        }
        r[F.AcBase] = 50;
        r[F.Thac0Base] = 40;
        r[F.Status] = 0;
        r[F.InPlay] = 1;
        r[F.Size] = 1;
        r[F.RandomByte] = (byte)random(0x100);
        r[F.IconOrder] = 10;
    }

    private static EclCharacter NewRecord(KrynnTables tables) => new(null, tables.Layout.RecordSize, tables.Layout);

    private byte D(int at) => _ds[at & 0xFFFF];
    private int Word(int at) => D(at) | D(at + 1) << 8;
    private static sbyte S(byte b) => (sbyte)b;

    /// <summary><c>tpov_00db:1216</c>(sides, count): the byte sum of count × (Random(sides) + 1).</summary>
    public byte Dice(int sides, int count)
    {
        byte sum = 0;
        for (int k = 0; k < count; k++)
            sum += (byte)(_random(sides) + 1);
        return sum;
    }

    /// <summary>A name from one of the program's string tables (<see cref="RaceNames"/> …), or null outside it.</summary>
    public static string? Name(ReadOnlySpan<byte> ds, int table, int size, int index)
    {
        int at = table + size * index;
        if (at < 0 || at + size > ds.Length || ds[at] >= size)
            return null;
        return System.Text.Encoding.Latin1.GetString(ds.Slice(at + 1, ds[at]));
    }

    private static void AddEffect(EclCharacter c, byte id) => c.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);

    /// <summary>Race pick: 0x5A; icon size 0x138 (1 for kender and the dwarves, else 2) and the race's permanent effects
    /// <c>tpov_00db:1285(0, 0xFF, 0, id)</c> in the program's order (kender 0x5C, 0x5E; dwarves 0x5E, 0x1A, 0x2F; the
    /// elves 0x5F; half-elf 0x12; human none).</summary>
    public void PickRace(int race)
    {
        KrynnRecord r = Record;
        r[F.Race] = (byte)race;
        switch (race)
        {
            case 5:
                r[F.IconSize] = 1;
                AddEffect(Character, 0x5C);
                AddEffect(Character, 0x5E);
                break;
            case 3 or 4:
                r[F.IconSize] = 1;
                AddEffect(Character, 0x5E);
                AddEffect(Character, 0x1A);
                AddEffect(Character, 0x2F);
                break;
            case 0 or 1:
                r[F.IconSize] = 2;
                AddEffect(Character, 0x5F);
                break;
            case 2:
                r[F.IconSize] = 2;
                AddEffect(Character, 0x12);
                break;
            default:
                r[F.IconSize] = 2;
                break;
        }
    }

    /// <summary>Gender pick: 0x109 (0 male, 1 female).</summary>
    public void PickGender(int gender) => Set(F.Gender, (byte)gender);

    private byte Get(CreatureRef field) => new KrynnRecord(Record)[field];

    private void Set(CreatureRef field, byte value)
    {
        KrynnRecord r = Record;
        r[field] = value;
    }

    /// <summary>The class codes the race may take (DS:3A50 + 15·race: count, codes).</summary>
    public IReadOnlyList<int> ClassChoices() =>
        RaceLimitCheat.Classes(Get(F.Race), human: 6, Enumerable.Range(0, 7), race => ClassesFor(_ds, race, Tables));

    public static IReadOnlyList<int> ClassesFor(ReadOnlySpan<byte> ds, int race, KrynnTables? tables = null)
    {
        int at = (tables ?? KrynnTables.Cok).ClassesByRace + 15 * race;
        if (at + 15 > ds.Length)
            return [];
        var list = new List<int>();
        for (int k = 1; k <= ds[at] && k < 15; k++)
            list.Add(ds[at + k]);
        return list;
    }

    /// <summary>
    /// Class pick (<c>:0b4b</c>–<c>:0e8b</c>): 0x5B; the levels and the experience dword 0x116 by class (the levels only
    /// mark the classes held: the roll sets them to 1 and Train raises them); the ranger's effect 0x69; a knight's
    /// order 0x5C := 1 (Crown); the thief skills <c>tpov_00f7:0b9f</c> for a thief; THAC0 0x59 the best of DS:3882
    /// (class × 13 + level), the item bits 0x11A the sum of DS:38EA; the saves <c>tpov_00f7:08a6</c>.
    /// </summary>
    public void PickClass(int code)
    {
        KrynnRecord r = Record;
        r[F.Class] = (byte)code;
        int xp = 0;
        void L(int cls, byte lvl) => r[F.Levels + cls] = lvl;
        if (!IsDkk)
            switch (code)
            {
                case 0: L(0, 1); break;
                case 6: L(6, 2); xp = 1251; break;
                case 2: L(2, 2); xp = 2001; break;
                case 5: L(5, 2); xp = 5000; break;
                case 4: L(4, 2); xp = 2251; AddEffect(Character, 0x69); break;
                case 7: L(7, 1); xp = 2500; r[F.KnightOrder] = 1; break;
                case 8: L(0, 1); L(2, 1); xp = 2001; break;
                case 9: L(0, 1); L(2, 1); L(5, 1); xp = 5000; break;
                case 10: L(0, 1); L(4, 1); AddEffect(Character, 0x69); xp = 2251; break;
                case 11: L(0, 1); L(5, 1); xp = 5000; break;
                case 12: L(0, 1); L(6, 1); break;
                case 13: L(2, 1); L(5, 1); xp = 5000; break;
                case 14: L(2, 1); L(6, 1); xp = 2001; break;
                case 15: L(2, 1); L(5, 1); L(6, 1); xp = 5000; break;
                case 16: L(5, 1); L(6, 1); xp = 5000; break;
            }
        r.Xp = xp;
        if (IsDkk)
            DkkClass(code);
        if (S(r[F.Levels + 6]) > 0)
            _recalc.ThiefSkills(r, Character.Items);
        r[F.ItemUsability] = 0;
        r[F.Thac0Base] = 0;
        for (int k = 0; k < 8; k++)
        {
            if (S(r[F.Levels + k]) <= 0)
                continue;
            byte t = D(Tables.Thac0 + Tables.Thac0Stride * k + S(r[F.Levels + k]));
            if (r[F.Thac0Base] < t)
                r[F.Thac0Base] = t;
            r[F.ItemUsability] += D(Tables.ClassItemBits + k);
        }
        _recalc.SavesOf(Character);
        if (S(r[F.Levels]) < 1)
        {
            r[F.Deity] = 0;
            _alignmentMask = 0xFF;
        }
    }

    /// <summary>The deity list is asked: the class has a cleric level.</summary>
    public bool AsksDeity => S(Get(F.Levels)) > 0;

    /// <summary>The deity list: the dwarves' one deity (6) for races 3 and 4, else deities 1..7.</summary>
    public IReadOnlyList<int> DeityChoices() => Get(F.Race) is 3 or 4 ? [6] : [1, 2, 3, 4, 5, 6, 7];

    /// <summary>The name of deity <paramref name="deity"/> in the list (the dwarves' entry for 6 of races 3 and 4).</summary>
    public string? DeityName(int deity) => Get(F.Race) is 3 or 4 && deity == 6
        ? Name(_ds, Tables.DwarfDeityName, 12, 0) : Name(_ds, Tables.DeityNames, 12, deity);

    /// <summary>
    /// Deity pick (<c>:0ec8</c>–<c>:1225</c>): 0x5D; the alignment mask (deities 1..4 the good and neutral 0x15, 5..7
    /// 0x2E) and the deity's gifts: 1 0xC7, 2 0xC8, 3 0xC9 and THAC0 + 1, 4 0xCA..0xCC, 5 0xCD, 6 THAC0 + 1 for the
    /// dwarves, 7 0xCC.
    /// </summary>
    public void PickDeity(int deity)
    {
        KrynnRecord r = Record;
        r[F.Deity] = (byte)deity;
        switch (deity)
        {
            case 1: _alignmentMask = 0x15; r[F.SpellsKnown + 0x65] = 1; break;
            case 2: _alignmentMask = 0x15; r[F.SpellsKnown + 0x66] = 1; break;
            case 3: _alignmentMask = 0x15; r[F.SpellsKnown + 0x67] = 1; r[F.Thac0Base]++; break;
            case 4: _alignmentMask = 0x15; r[F.SpellsKnown + 0x68] = 1; r[F.SpellsKnown + 0x69] = 1; r[F.SpellsKnown + 0x6A] = 1; break;
            case 5: _alignmentMask = 0x2E; r[F.SpellsKnown + 0x6B] = 1; break;
            case 6:
                _alignmentMask = 0x2E;
                if (r[F.Race] is 3 or 4)
                    r[F.Thac0Base]++;
                break;
            case 7: _alignmentMask = 0x2E; r[F.SpellsKnown + 0x6A] = 1; break;
        }
    }

    /// <summary>The alignment codes the class (and the deity's mask) allow: bits 0..5 of DS:3C45[class].</summary>
    public IReadOnlyList<int> AlignmentChoices()
    {
        var list = new List<int>();
        int bits = D(Tables.AlignmentsByClass + S(Get(F.Class))) & _alignmentMask;
        for (int b = 0; b < 6; b++)
            if ((bits >> b & 1) != 0)
                list.Add(AlignmentBits[b]);
        return list;
    }

    /// <summary>
    /// Alignment pick (<c>:12a6</c>–<c>:1614</c>): 0x10A; a lawful or chaotic good / neutral cleric with no experience
    /// yet gets 2000 / 1500, a mage's robe 0x5E (1 White for good, 2 Red for neutral); then the starting age word 0x60
    /// (single classes: base + dice; the multi-class rows their base + count × sides).
    /// </summary>
    public void PickAlignment(int a)
    {
        KrynnRecord r = Record;
        r[F.Alignment] = (byte)a;
        bool noXp = r.Xp == 0 && !IsDkk;
        if (a is 0 or 3 or 6)
        {
            if (noXp && S(r[F.Levels]) > 0)
                r.Xp = 2000;
            if (S(r[F.Levels + 5]) > 0)
                r[F.Robe] = 1;
        }
        else if (a is 1 or 4 or 7)
        {
            if (noXp && S(r[F.Levels]) > 0)
                r.Xp = 1500;
            if (S(r[F.Levels + 5]) > 0)
                r[F.Robe] = 2;
        }
        int race = S(r[F.Race]), cls = S(r[F.Class]);
        int age;
        if (cls < 8)
        {
            int e = race * 32 + cls * 4;
            byte roll = Dice(D(Tables.StartingAge + 3 + e), D(Tables.StartingAge + 2 + e));
            age = roll + Word(Tables.StartingAge + e);
        }
        else
        {
            int row = cls switch { 8 or 9 or 10 or 11 => 0, 12 or 13 or 15 or 16 => 20, 14 => 8, _ => -1 };
            age = row < 0 ? r.Word(F.Age) : Word(Tables.StartingAge + race * 32 + row)
                + D(Tables.StartingAge + 3 + race * 32 + row) * D(Tables.StartingAge + 2 + race * 32 + row);
        }
        r.SetWord(F.Age, (ushort)age);
    }

    /// <summary>
    /// One roll (label <c>:1614</c>, again on each "reroll"): the held levels back to 1; each ability the best of six
    /// 3d6 + 1 (the race bonus reads a stale counter in the program and never applies, kept as read); the age steps
    /// (DS:3B99), the race and gender limits and the class minimums (a cleric multi-class at least Wisdom 13); an 18
    /// Strength of a fighter, ranger or knight gets its exceptional 1d100 (capped by DS:39E4); the starting values;
    /// the class gifts and coins (+20 %, the word 0xF3); the cleric's Wisdom slots and first spells; the mage's and
    /// thief's; the HP routine <c>:4b3a</c>(n, 0xFF); Train <c>:4d9e</c> (creating, the hall 0xFF) until nothing is
    /// left to train; the stat recalculation of the page (<c>tpov_00a8:07bb</c> → <c>tpov_00e6:0d20</c>).
    /// </summary>
    public void Roll()
    {
        var c = Character;
        KrynnRecord r = Record;
        for (int k = 0; k < 8; k++)
            if (S(r[F.Levels + k]) > 0)
                r[F.Levels + k] = 1;
        r[F.StrengthExceptional] = 0;
        int race = S(r[F.Race]), gender = S(r[F.Gender]), cls = S(r[F.Class]);
        int age = r.Word(F.Age);
        bool Older(int step) => Word(Tables.AgeSteps + race * 10 + 2 * step) < age;
        int lim = Tables.AbilityLimits + race * 16;
        for (int i = 0; i < 6; i++)
        {
            var at = F.Abilities + i;
            r[at] = 0;
            for (int n = 0; n < 6; n++)
            {
                byte v = (byte)(Dice(6, 3) + 1);
                if (r[at] < v)
                    r[at] = v;
            }
            byte lo, hi;
            switch (i)
            {
                case 0:
                    if (r[at] != 0 && Older(0)) r[at]++;
                    if (r[at] != 0 && Older(1)) r[at]--;
                    if (r[at] != 0 && Older(2)) r[at] -= 2;
                    if (r[at] != 0 && Older(3)) r[at]--;
                    (lo, hi) = (D(lim + gender), D(lim + 2 + gender));
                    break;
                case 1:
                    if (Older(1)) r[at]++;
                    if (Older(3)) r[at]++;
                    (lo, hi) = (D(lim + 6), D(lim + 7));
                    break;
                case 2:
                    if (!Older(0)) r[at]--;
                    if (Older(1)) r[at]++;
                    if (Older(2)) r[at]++;
                    if (Older(3)) r[at]++;
                    (lo, hi) = (D(lim + 8), D(lim + 9));
                    break;
                case 3:
                    if (Older(2)) r[at] -= 2;
                    if (Older(3)) r[at]--;
                    (lo, hi) = (D(lim + 10), D(lim + 11));
                    break;
                case 4:
                    if (Older(1)) r[at]--;
                    if (Older(2)) r[at]--;
                    if (Older(3)) r[at]--;
                    (lo, hi) = (D(lim + 12), D(lim + 13));
                    break;
                default:
                    (lo, hi) = (D(lim + 14), D(lim + 15));
                    break;
            }
            if (r[at] < lo)
                r[at] = lo;
            if (hi < r[at])
                r[at] = hi;
            byte min = D(Tables.ClassMinimums + cls * 6 + i);
            if (r[at] < min)
                r[at] = min;
            if (i == 2 && r[at] < 13 && cls is >= 8 and <= 12)
                r[at] = 13;
            if (i == 0 && r[at] == 18 && (S(r[F.Levels + 2]) > 0 || S(r[F.Levels + 4]) > 0 || S(r[F.Levels + 7]) > 0 || (IsDkk && S(r[F.Levels + 3]) > 0)))
            {
                r[F.StrengthExceptional] = (byte)(_random(100) + 1);
                byte cap = D(lim + 4 + gender);
                if (cap < r[F.StrengthExceptional])
                    r[F.StrengthExceptional] = cap;
            }
            r[F.AbilitiesPermanent + i] = r[at];
            if (i == 0)
                r[F.StrengthExceptionalPermanent] = r[F.StrengthExceptional];
        }
        r[F.Hp] = r[F.HpMax];
        r[F.BaseAttacks] = 2;
        r[F.BaseDice] = 1;
        r[F.BaseSides] = 2;
        r[F.StrBonusAllowed] = 1;
        r[F.MovementBase] = 12;
        byte gold = 0;
        int held = 0;
        r.ClearSlots();
        for (int k = 0; k < 8 && !IsDkk; k++)
        {
            if (S(r[F.Levels + k]) <= 0)
                continue;
            if (k == 0)
                r[F.ClericSlots] = (byte)(S(r[F.Deity]) < 5 ? 1 : 2);
            else if (k == 5)
                r[F.MageSlots] = 1;
            switch (k)
            {
                case 7:
                    gold = Dice(4, 1);
                    break;
                case 2 or 4:
                    gold += Dice(4, 5);
                    break;
                case 0:
                    gold += Dice(6, 3);
                    _recalc.ClericWisdom(r);
                    for (int j = 1; j < 11 && Tables.ClericSpells is { } first; j++)
                    {
                        int id = D(first + j);
                        if (id == 0)
                            break;
                        r[F.SpellsKnown.PastEnd + id] = 1;
                    }
                    break;
                case 5:
                    gold += Dice(4, 2);
                    r[F.SpellsKnown + 0x0B] = 1;
                    r[F.SpellsKnown + 0x12] = 1;
                    r[F.SpellsKnown + 0x0C] = 1;
                    r[F.SpellsKnown + 0x0F] = 1;
                    r[F.SpellsKnown + 0x15] = 1;
                    break;
                case 6:
                    gold += Dice(6, 2);
                    break;
            }
            held++;
        }
        gold += (byte)(gold * 20 / 100);
        r.SetWord(F.Steel, gold);
        if (IsDkk)
            held = DkkGifts();
        r[F.HpMax] = 0;
        r[F.HpRolled] = 0;
        r[F.Hp] = 0;
        _training.CreateHp(c, held, RollDice);
        while (true)
        {
            var plan = _training.Begin(c, 0xFF, creating: true);
            if (plan.NothingToTrain || !plan.Trains)
                break;
            _training.LevelUp(c, plan.Trained, creating: true, RollDice);
        }
        _recalc.Stat(c);
    }

    private int RollDice(int sides, int count) => Dice(sides, count);

    /// <summary>The name (at most 15, upper case as typed by the program's prompt root:5949).</summary>
    public void SetName(string name) => Character.Name = name;

    /// <summary>
    /// After the name and the icon editor: the icon colours <c>:3c61</c> (0x135 by race, gender and size; 0x136 by the
    /// first class held: cleric 0x17, ranger 1, knight or fighter 0x18, mage 0x1D, else 5) and the abilities' current
    /// values made permanent again.
    /// </summary>
    public void Keep()
    {
        KrynnRecord r = Record;
        r[F.IconHead] = r[F.Race] == 5 ? (byte)3
            : r[F.Gender] == 1 ? (byte)(r[F.IconSize] == 2 ? 9 : 7)
            : r[F.IconSize] == 2 ? (byte)5 : (byte)0;
        r[F.IconBody] = S(r[F.Levels]) >= 1 ? (byte)0x17
            : S(r[F.Levels + 4]) >= 1 ? (byte)1
            : S(r[F.Levels + 7]) >= 1 || S(r[F.Levels + 2]) >= 1 || (IsDkk && S(r[F.Levels + 3]) >= 1) ? (byte)0x18
            : S(r[F.Levels + 5]) >= 1 ? (byte)0x1D : (byte)5;
        for (int i = 0; i < 6; i++)
            r[F.AbilitiesPermanent + i] = r[F.Abilities + i];
        r[F.StrengthExceptionalPermanent] = r[F.StrengthExceptional];
    }

    /// <summary>
    /// The save's yes (before the roster writer <c>tpov_009e:0bed</c>): a knight gets its gear <c>:5534</c>, three
    /// items each inserted after the list's head (types 0x24, 0x12, 0x25; the list then reads 0x24, 0x25, 0x12) and
    /// the item count 0x142 := 3.
    /// </summary>
    public void Save()
    {
        if (IsDkk)
        {
            DkkKit();
            return;
        }
        if (S(Get(F.Levels + 7)) <= 0)
            return;
        var c = Character;
        for (int k = 1; k <= 3; k++)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            (byte type, byte third, int value) = k switch { 1 => ((byte)0x24, (byte)0x2F, 450), 2 => ((byte)0x12, (byte)0, 50), _ => ((byte)0x25, (byte)0, 60) };
            it[0x2E] = type;
            it[0x31] = type;
            it[0x30] = third;
            it[0x37] = (byte)value;
            it[0x38] = (byte)(value >> 8);
            if (c.Items.Count == 0)
                c.Items.Add(it);
            else
                c.Items.Insert(1, it);
        }
        Set(F.ItemCount, 3);
    }
}

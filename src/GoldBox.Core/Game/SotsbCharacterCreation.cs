using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's character creation: the start menu's Create <c>tpov_00ef:07c6</c> (GAME.OVR
/// 0x1DD62; docs/re/sotsb-start-menu.md "Create"), one step per list so a front end can show each pick. Curse's
/// routine in shape (<c>tpov_00a7:0752</c>) on SotSB's 439-byte record, with SotSB's own race effects, starting
/// experience (200000 split between the classes), spells, coins and hit points. Every step writes the record as the
/// program does and every roll draws from the game's generator in the program's order, so the record equals the one
/// the program builds from the same RandSeed and picks (<c>SotsbCharacterCreationTests</c>, against the routine under
/// emulation by <c>tools/scripts/sotsb_create_oracle.py</c>). The tables are the program's data segment (a game
/// folder's START.EXE, or a module's rebuilt one: <c>SotsbStartMenuRules</c>); nothing of the game is in our code.
/// </summary>
public sealed class SotsbCharacterCreation
{
    public const int RecordSize = EclCharacter.SotsbRecordSize;

    /// <summary>DS offsets of the tables Create reads (v1.30): the icon colours (1..6), the race / class list (race ×
    /// 14: count, codes), the alignments by class (class × 10: count, codes), the starting age (race × 0x1C + class ×
    /// 4: word base, dice count, sides), the age steps (race × 10: four words), the ability limits (race × 16: Strength
    /// low / high / exceptional by gender, then low / high of the other five), the class minimums (class × 6), the
    /// cleric's first spells (1..10, ending at 0), and the list names (race × 9, gender × 7, class × 27, alignment ×
    /// 17: Pascal strings).</summary>
    public const int IconColours = 0x4CAF, ClassesByRace = 0x4DFF, AlignmentsByClass = 0x4FAB, StartingAge = 0x4E45,
        AgeSteps = 0x4EFF, AbilityLimits = 0x4D9D, ClassMinimums = 0x4F45, ClericSpells = 0x580C,
        RaceNames = 0x0D71, GenderNames = 0x0E52, ClassNames = 0x0B8B, AlignmentNames = 0x0DB9;

    /// <summary>The race list: codes 1 (elf) .. 6 (human), in order; the position is the code.</summary>
    public static readonly IReadOnlyList<int> RaceCodes = [1, 2, 3, 4, 5, 6];

    /// <summary>The class codes whose cleric gets Wisdom 13 at least (the set at CS:077B of tpov_00ef): 8..12.</summary>
    public static bool IsClericMulti(int code) => code is >= 8 and <= 12;

    private readonly byte[] _ds;
    private readonly Func<int, int> _random;
    private readonly SotsbRecalc _recalc;
    private readonly SotsbTraining _training;
    private readonly ushort _partyMove;

    /// <summary>The character being made (the record and its effect list).</summary>
    public EclCharacter Character { get; }

    public byte[] Record => Character.Record;

    /// <summary>
    /// The record before the first list (tpov_00ef:07c6–0877): zeroed; icon colours 0x157..0x15C from DS:4CAF[1..6]
    /// (colour c gives (c + 8)·16 + c); base AC 0x129 := 50, THAC0 0x6A := 40; status 0x1A6 := 0; in play 0x1A7 := 1;
    /// 0xE7 := 1; 0x12B := Random(256), the first draw; icon order 0x155 := 10.
    /// </summary>
    /// <param name="ds">The program's data segment (the tables above).</param>
    /// <param name="random">The game's generator: Random(n) = 0..n − 1.</param>
    /// <param name="recalc">The class routines (<c>tpov_0164</c>) and the page's stat recalculation <c>tpov_0151:2141</c>.</param>
    /// <param name="partyMove">The stat recalculation's party movement modifier ($7F72).</param>
    public SotsbCharacterCreation(ReadOnlySpan<byte> ds, Func<int, int> random, SotsbRecalc recalc, ushort partyMove = 0)
    {
        _ds = ds.ToArray();
        _random = random;
        _recalc = recalc;
        _training = new SotsbTraining(ds);
        _partyMove = partyMove;
        Character = new EclCharacter(null, RecordSize);
        var r = Record;
        for (int k = 1; k <= 6; k++)
        {
            int c = D(IconColours + k);
            r[0x156 + k] = (byte)(c + (c + 8) * 16);
        }
        r[0x129] = 0x32;
        r[0x6A] = 0x28;
        r[0x1A6] = 0;
        r[0x1A7] = 1;
        r[0xE7] = 1;
        r[0x12B] = (byte)random(0x100);
        r[0x155] = 10;
    }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;
    private int Word(int at) => D(at) | D(at + 1) << 8;
    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>A name from one of the program's string tables (<see cref="RaceNames"/> …), or null outside it.</summary>
    public static string? Name(ReadOnlySpan<byte> ds, int table, int size, int index)
    {
        int at = table + size * index;
        if (at < 0 || at + size > ds.Length || ds[at] >= size)
            return null;
        return System.Text.Encoding.Latin1.GetString(ds.Slice(at + 1, ds[at]));
    }

    // ---- race, gender --------------------------------------------------------------------------------------------

    /// <summary>Race pick (0x08E4–0x09C0): the race byte 0x6B; icon size 0x156 := 1 for halfling, dwarf and gnome,
    /// else 2; the race's permanent effects <c>tpov_0145:1235(0, 0xFF, 0, id)</c>, in the program's order (halfling
    /// 0x61; dwarf 0x2F, 0x1A, 0x61; gnome 0x30, 7, 0x61; elf 0x5F; half-elf 0x12).</summary>
    public void PickRace(int race)
    {
        Record[0x6B] = (byte)race;
        byte[] ids = race switch
        {
            5 => [0x61],
            3 => [0x2F, 0x1A, 0x61],
            4 => [0x30, 0x07, 0x61],
            1 => [0x5F],
            2 => [0x12],
            _ => [],
        };
        Record[0x156] = race is 3 or 4 or 5 ? (byte)1 : (byte)2;
        foreach (var id in ids)
            AddEffect(id);
    }

    /// <summary><c>tpov_0145:1235(0, 0xFF, 0, id, record)</c>: appended to the effect list (id, minutes 0, value 0xFF).</summary>
    private void AddEffect(byte id) => Character.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);

    /// <summary>Gender pick: 0x11F := 0 male, 1 female.</summary>
    public void PickGender(int gender) => Record[0x11F] = (byte)gender;

    // ---- class ---------------------------------------------------------------------------------------------------

    /// <summary>The class codes the race may take, in list order (DS:4DFF + 14·race: count, then the codes).</summary>
    public IReadOnlyList<int> ClassChoices() =>
        RaceLimitCheat.Classes(Record[0x6B], human: 6, RaceCodes, race => ClassesFor(_ds, race));

    public static IReadOnlyList<int> ClassesFor(ReadOnlySpan<byte> ds, int race)
    {
        int at = ClassesByRace + 14 * race;
        if (at < 0 || at + 14 > ds.Length)
            return [];
        int n = Math.Min((int)ds[at], 13);
        var list = new int[n];
        for (int k = 0; k < n; k++)
            list[k] = ds[at + 1 + k];
        return list;
    }

    /// <summary>
    /// Class pick (0x0CB4–0x0F99): the experience 0x12C := 200000 (100000 for two classes, 66667 for three); the class
    /// byte 0x6C; 0xEE := 1; level 1 in each base class (a paladin also 0x6D := 1 and effect 8; a ranger, also the
    /// cleric/ranger, effect 0x69; a monk, 7, none); the thief skills <c>tpov_0164:0ac6</c> when there is a thief
    /// level; THAC0 0x6A := the best DS:4C0C[class·19 + level] and the usability 0x130 := Σ DS:4C92[class]; then the
    /// saving throws <c>tpov_0164:07f9</c>.
    /// </summary>
    public void PickClass(int code)
    {
        var r = Record;
        SetXp(200000);
        r[0x6C] = (byte)code;
        r[0xEE] = 1;
        switch (code)
        {
            case >= 0 and <= 2 or >= 5 and <= 6:
                r[0x111 + code] = 1;
                break;
            case 3:
                r[0x6D] = 1;
                r[0x114] = 1;
                AddEffect(8);
                break;
            case 4:
                r[0x115] = 1;
                AddEffect(0x69);
                break;
            case 8:
                Levels(0, 2);
                SetXp(100000);
                break;
            case 9:
                Levels(0, 2, 5);
                SetXp(66667);
                break;
            case 10:
                Levels(0, 4);
                AddEffect(0x69);
                SetXp(100000);
                break;
            case 11:
                Levels(0, 5);
                SetXp(100000);
                break;
            case 12:
                Levels(0, 6);
                SetXp(100000);
                break;
            case 13:
                Levels(2, 5);
                SetXp(100000);
                break;
            case 14:
                Levels(2, 6);
                SetXp(100000);
                break;
            case 15:
                Levels(2, 5, 6);
                SetXp(66667);
                break;
            case 16:
                Levels(5, 6);
                SetXp(66667);
                break;
        }
        if (S(r[0x117]) > 0)
            _recalc.ThiefSkills(r);
        r[0x130] = 0;
        r[0x6A] = 0;
        for (int k = 0; k <= 6; k++)
        {
            int lvl = S(r[0x111 + k]);
            if (lvl <= 0)
                continue;
            byte t = D(SotsbRecalc.Thac0 + k * 0x13 + lvl);
            if (r[0x6A] < t)
                r[0x6A] = t;
            r[0x130] = (byte)(r[0x130] + D(SotsbRecalc.ClassItemBits + k));
        }
        _recalc.SavesOf(Character);
    }

    private void Levels(params int[] classes)
    {
        foreach (var c in classes)
            Record[0x111 + c] = 1;
    }

    private int Xp => Record[0x12C] | Record[0x12D] << 8 | Record[0x12E] << 16 | Record[0x12F] << 24;

    private void SetXp(int xp)
    {
        Record[0x12C] = (byte)xp;
        Record[0x12D] = (byte)(xp >> 8);
        Record[0x12E] = (byte)(xp >> 16);
        Record[0x12F] = (byte)(xp >> 24);
    }

    // ---- alignment, age --------------------------------------------------------------------------------------------

    /// <summary>The alignments the class may take, in list order (DS:4FAB + 10·class: count, then the codes).</summary>
    public IReadOnlyList<int> AlignmentChoices() => AlignmentsFor(_ds, Record[0x6C]);

    public static IReadOnlyList<int> AlignmentsFor(ReadOnlySpan<byte> ds, int code)
    {
        int at = AlignmentsByClass + 10 * code;
        if (at < 0 || at + 10 > ds.Length)
            return [];
        int n = Math.Min((int)ds[at], 9);
        var list = new int[n];
        for (int k = 0; k < n; k++)
            list[k] = ds[at + 1 + k];
        return list;
    }

    /// <summary>
    /// Alignment pick (0x120), then (0x12D3–0x1351) a cleric with no experience gets 2000 for alignments 0, 3, 6 and
    /// 1500 for 1, 4, 7 (never reached: <see cref="PickClass"/> always sets some); then the age word 0x6E
    /// (DS:4E45 + 0x1C·race + 4·class: word base, dice count, sides): a single class (code below 7) rolls the dice
    /// and adds the base; a multi-class takes base + count × sides of its cleric (8–11), magic-user (13, 15, 16) or
    /// fighter (14) entry. Code 12 (cleric/thief) is in none of the three lists and keeps age 0; no race offers it
    /// (DS:4DFF), so it is never reached.
    /// </summary>
    public void PickAlignment(int alignment)
    {
        var r = Record;
        r[0x120] = (byte)alignment;
        if (Xp == 0 && S(r[0x111]) > 0)
        {
            if (alignment is 0 or 3 or 6)
                SetXp(2000);
            else if (alignment is 1 or 4 or 7)
                SetXp(1500);
        }
        int race = S(r[0x6B]), code = S(r[0x6C]);
        int Entry(int k) => StartingAge + race * 0x1C + RaceLimitCheat.AgeClass(k, c => Word(StartingAge + race * 0x1C + c * 4)) * 4;
        int? age = null;
        if (code < 7)
        {
            int e = Entry(code);
            int dice = Dice(D(e + 3), D(e + 2));
            age = (dice & 0xFF) + Word(e);
        }
        else
        {
            int? cls = code switch { 8 or 9 or 10 or 11 => 0, 13 or 15 or 16 => 5, 14 => 2, _ => null };
            if (cls is { } k)
            {
                int e = Entry(k);
                age = Word(e) + D(e + 3) * D(e + 2);
            }
        }
        if (age is { } a)
        {
            r[0x6E] = (byte)a;
            r[0x6F] = (byte)(a >> 8);
        }
        // tpov_0100:0041: the page, whose tpov_0100:078e runs the stat recalculation tpov_0151:2141
        _recalc.Stat(Character, _partyMove);
    }

    /// <summary><c>tpov_0145:11c6(sides, count)</c>: count dice of Random(sides) + 1, summed as a byte.</summary>
    private byte Dice(int sides, int count)
    {
        byte s = 0;
        for (int k = 0; k < count; k++)
            s += (byte)(_random(sides) + 1);
        return s;
    }

    // ---- the roll -------------------------------------------------------------------------------------------------

    /// <summary>
    /// One roll (from the label at 0x1420, again after each "Y" to "Reroll stats?"):
    /// <list type="bullet">
    /// <item>every class level back to 1; exceptional Strength 0x1C := 0;</item>
    /// <item>each current ability 0x11 + 2i is the best of six (3d6 + 1). The race adjustments test the race list's
    /// loop counter, 6 when the list ends, so none is ever applied (as in Pool of Radiance and Curse, kept);</item>
    /// <item>the age steps DS:4EFF + 10·race (four words), the race limits DS:4D9D + 16·race (+ gender for Strength),
    /// the class minimums DS:4F45 + 6·class, Wisdom 13 for the cleric multi-classes, exceptional Strength for a
    /// fighter, paladin or ranger with 18; the permanent ability 0x10 + 2i := the current one (0x1D := 0x1C);</item>
    /// <item>0x1B5 := 0x70; 0x121 := 2, 0x123 := 1, 0x125 := 2, 0x12A := 1, movement 0xED := 12; the spell slots
    /// 0x132..0x14D cleared; a cleric's slot 1 := 2, the slots <c>tpov_0164:062c</c> and the spells DS:580C[1..10]; a
    /// magic-user's slot 0x147 := 1 and spells 0x7B, 0x82, 0x83, 0x85; a thief's 2d6 gold (the word 0x109; the only
    /// coins);</item>
    /// <item>0x70, 0x131, 0x1B5 := 0, the hit points <c>tpov_00ef:4840(classes, 0xFF)</c>;</item>
    /// <item>then Train in creation mode (<see cref="SotsbTraining.Train"/>, DS:67F7 = 1, the hall byte 0xFF) until
    /// DS:8DBB is set, and the page's stat recalculation <c>tpov_0151:2141</c> (<c>tpov_0100:078e</c>).</item>
    /// </list>
    /// </summary>
    public void Roll()
    {
        var r = Record;
        for (int k = 0; k <= 6; k++)
            if (S(r[0x111 + k]) > 0)
                r[0x111 + k] = 1;
        r[0x1C] = 0;
        int race = S(r[0x6B]), gender = S(r[0x11F]), code = S(r[0x6C]);
        int age = r[0x6E] | r[0x6F] << 8;
        bool Older(int k) => Word(AgeSteps + race * 10 + 2 * k) < age;
        int lim = AbilityLimits + race * 16, min = ClassMinimums + code * 6;
        for (int s = 0; s <= 5; s++)
        {
            int at = 0x11 + 2 * s;
            r[at] = 0;
            for (int k = 0; k < 6; k++)
            {
                byte v = (byte)(Dice(6, 3) + 1);
                if (r[at] < v)
                    r[at] = v;
            }
            switch (s)
            {
                case 0:
                    if (r[at] != 0 && Older(0)) r[at]++;
                    if (r[at] != 0 && Older(1)) r[at]--;
                    if (r[at] != 0 && Older(2)) r[at] -= 2;
                    if (r[at] != 0 && Older(3)) r[at]--;
                    Clamp(at, D(lim + gender), D(lim + 2 + gender), D(min));
                    if (r[at] == 18 && (S(r[0x113]) > 0 || S(r[0x115]) > 0 || S(r[0x114]) > 0))
                    {
                        r[0x1C] = (byte)(_random(100) + 1);
                        if (D(lim + 4 + gender) < r[0x1C])
                            r[0x1C] = D(lim + 4 + gender);
                    }
                    break;
                case 1:
                    if (Older(1)) r[at]++;
                    if (Older(3)) r[at]++;
                    Clamp(at, D(lim + 6), D(lim + 7), D(min + 1));
                    break;
                case 2:
                    if (!Older(0)) r[at]--;
                    if (Older(1)) r[at]++;
                    if (Older(2)) r[at]++;
                    if (Older(3)) r[at]++;
                    Clamp(at, D(lim + 8), D(lim + 9), D(min + 2));
                    if (r[at] < 13 && IsClericMulti(code))
                        r[at] = 13;
                    break;
                case 3:
                    if (Older(2)) r[at] -= 2;
                    if (Older(3)) r[at]--;
                    Clamp(at, D(lim + 10), D(lim + 11), D(min + 3));
                    break;
                case 4:
                    if (Older(1)) r[at]--;
                    if (Older(2)) r[at]--;
                    if (Older(3)) r[at]--;
                    Clamp(at, D(lim + 12), D(lim + 13), D(min + 4));
                    break;
                case 5:
                    Clamp(at, D(lim + 14), D(lim + 15), D(min + 5));
                    break;
            }
            r[0x10 + 2 * s] = r[at];
            if (s == 0)
                r[0x1D] = r[0x1C];
        }
        r[0x1B5] = r[0x70];
        r[0x121] = 2;
        r[0x123] = 1;
        r[0x125] = 2;
        r[0x12A] = 1;
        r[0xED] = 12;
        byte classes = 0, gold = 0;
        r.AsSpan(0x132, 0x1C).Clear();
        for (int k = 0; k <= 6; k++)
        {
            if (S(r[0x111 + k]) <= 0)
                continue;
            if (k == 0)
                r[0x132] = 2;
            else if (k == 5)
                r[0x147] = 1;
            if (k == 0)
            {
                _recalc.ClericSlots(r);
                for (int j = 1; j < 11; j++)
                {
                    byte id = D(ClericSpells + j);
                    if (id == 0)
                        break;
                    r[(byte)(id + 0x70)] = 1;
                }
            }
            else if (k == 5)
            {
                r[0x7B] = 1;
                r[0x82] = 1;
                r[0x83] = 1;
                r[0x85] = 1;
            }
            else if (k == 6)
                gold += Dice(6, 2);
            classes++;
        }
        r[0x109] = gold;
        r[0x10A] = 0;
        r[0x70] = 0;
        r[0x131] = 0;
        r[0x1B5] = 0;
        _training.HitPoints(Character, classes, 0xFF, _random);
        // DS:67F7 = 1, the hall byte 0xFF: Train until it sets DS:8DBB (it always does once no class rises)
        for (int n = 0; n < 1000; n++)
            if (_training.Train(Character, 0xFF, false, true, _random, _recalc.Class, null).Checked.Out)
                break;
        _recalc.Stat(Character, _partyMove);
    }

    private void Clamp(int at, byte lo, byte hi, byte classMin)
    {
        var r = Record;
        if (r[at] < lo)
            r[at] = lo;
        if (hi < r[at])
            r[at] = hi;
        if (r[at] < classMin)
            r[at] = classMin;
    }

    /// <summary>
    /// After "N" to "Reroll stats?": the name (15 characters as typed into the record's string at 0, asked again while
    /// empty); the icon defaults <see cref="IconDefaults"/> (<c>tpov_00ef:39e7</c>); the icon editor
    /// <c>tpov_00ef:3dfc</c> runs next (the front end's); then <see cref="Keep"/>.
    /// </summary>
    public void Name(string name)
    {
        var r = Record;
        var n = name.Length > 15 ? name[..15] : name;
        r[0] = (byte)n.Length;
        for (int k = 0; k < 15; k++)
            r[1 + k] = k < n.Length ? (byte)n[k] : (byte)0;
        IconDefaults(r);
    }

    /// <summary><c>tpov_00ef:39e7</c>: the icon's head 0x153 (female: 9 large, 7 small; male: 5 large, 0 small; by the
    /// size 0x156 = 2) and body 0x154 (cleric 0x17, else ranger 1, else paladin or fighter 0x18, else magic-user 0x1D,
    /// else 5).</summary>
    public static void IconDefaults(byte[] r)
    {
        if (r[0x11F] == 1)
            r[0x153] = r[0x156] == 2 ? (byte)9 : (byte)7;
        else
            r[0x153] = r[0x156] == 2 ? (byte)5 : (byte)0;
        r[0x154] = S(r[0x111]) > 0 ? (byte)0x17
            : S(r[0x115]) > 0 ? (byte)1
            : S(r[0x114]) > 0 || S(r[0x113]) > 0 ? (byte)0x18
            : S(r[0x116]) > 0 ? (byte)0x1D
            : (byte)5;
    }

    /// <summary>After the icon editor: each permanent ability 0x10 + 2i := the current one, 0x1D := 0x1C. The record
    /// is written to the roster when "Save NAME?" is answered other than N.</summary>
    public void Keep()
    {
        var r = Record;
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
    }
}

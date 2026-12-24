using GoldBox.Core.Game;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's character creation: the start menu's Create <c>tpov_00a7:0752</c> (GAME.OVR
/// 0x20739; docs/re/cotab-start-menu.md "Create"), one step per menu so a front end can show each pick. Every step
/// writes the 0x1A6-byte record as the program does, and every roll draws from the game's generator in the program's
/// order, so the record equals the one the program builds from the same RandSeed and picks
/// (<c>CotabCharacterCreationProgramTests</c>, run against the routine under emulation by
/// <c>tools/scripts/cotab_chargen_oracle.py</c>). The tables are read from the player's program
/// (<see cref="CotabProgram"/>); nothing of the game is in our code.
/// </summary>
public sealed class CotabCharacterCreation
{
    public const int RecordSize = 0x1A6;

    /// <summary>DS offsets of the tables only Create reads (v1.3).</summary>
    public const int RaceNames = 0x0E9E, GenderNames = 0x0F87, ClassNames = 0x0CB8, AlignmentNames = 0x0EEE,
        IconColours = 0x3EC2, StartingAge = 0x404E, AgeSteps = 0x4124, GoldDice = 0x45B3;

    /// <summary>The race list's entries in list order: codes 1..5, then 7 (half-orc, 6, is left out; the sixth line
    /// is human).</summary>
    public static readonly IReadOnlyList<int> RaceCodes = [1, 2, 3, 4, 5, 7];

    /// <summary>The class codes whose cleric gets Wisdom 13 at least (the set at CS:0707 of tpov_00a7): 8..12.</summary>
    public static bool IsClericMulti(int code) => code is >= 8 and <= 12;

    private readonly CotabProgram _ds;
    private readonly Func<ushort, ushort> _random;
    private readonly CotabTraining.Fixes _fixes;

    public byte[] Record { get; } = new byte[RecordSize];

    /// <summary>The effects the race and class add (5-byte records: id, minutes, value, on-remove), in order.</summary>
    public List<byte[]> Effects { get; } = [];

    /// <summary>
    /// The record before the first list (tpov_00a7:0752–0811): zeroed; icon colours 0x145..0x14A from DS:3EC2[1..6]
    /// (colour c gives (c + 8)·16 + c); base AC 0x124 := 50, THAC0 0x73 := 40; status 0; in play; footprint 0xDE := 1;
    /// 0x126 := Random(256), the first draw; icon order 0x143 := 10.
    /// </summary>
    public CotabCharacterCreation(CotabProgram ds, Func<ushort, ushort> random, CotabTraining.Fixes? fixes = null)
    {
        _ds = ds;
        _random = random;
        _fixes = fixes ?? CotabTraining.Fixes.Faithful;
        var r = Record;
        for (int k = 1; k <= 6; k++)
        {
            int c = ds.At(IconColours + k);
            r[0x144 + k] = (byte)(c + (c + 8) * 16);
        }
        r[0x124] = 0x32;
        r[0x73] = 0x28;
        r[0x195] = 0;
        r[0x196] = 1;
        r[0xDE] = 1;
        r[0x126] = (byte)random(256);
        r[0x143] = 10;
    }

    private static sbyte S8(byte b) => (sbyte)b;

    // ---- race, gender ------------------------------------------------------------------------------------------------

    /// <summary>Race pick (0x084D–0x0918): the race byte 0x74; icon size 0x144 := 1 for halfling, dwarf and gnome,
    /// else 2; the race's permanent effects (time 0, value 0xFF), in the program's order.</summary>
    public void PickRace(int race)
    {
        Record[0x74] = (byte)race;
        byte[] ids = race switch
        {
            5 => [0x61],
            1 => [0x61, 0x1A, 0x2F],
            3 => [0x61, 0x12, 0x2F, 0x30],
            2 => [0x6B],
            4 => [0x7C],
            _ => [],
        };
        Record[0x144] = race is 1 or 3 or 5 ? (byte)1 : (byte)2;
        foreach (var id in ids)
            AddEffect(id);
    }

    /// <summary>tpov_00e3:13f0(record, id, minutes 0, value 0xFF, on-remove 0): appended to the effect list.</summary>
    private void AddEffect(byte id) => Effects.Add([id, 0, 0, 0xFF, 0]);

    /// <summary>Gender pick: 0x119 := 0 male, 1 female.</summary>
    public void PickGender(int gender) => Record[0x119] = (byte)gender;

    // ---- class --------------------------------------------------------------------------------------------------------

    /// <summary>The class codes the race may take, in menu order (DS:3FFA + 14·race: count, then the codes).</summary>
    public IReadOnlyList<int> ClassChoices() =>
        RaceLimitCheat.Classes(Record[0x74], human: 7, RaceCodes, race => ClassesFor(_ds, race));

    public static IReadOnlyList<int> ClassesFor(CotabProgram ds, int race)
    {
        int n = ds.At(CotabProgram.ClassesByRace + 14 * race);
        return Enumerable.Range(1, n).Select(k => (int)ds.At(CotabProgram.ClassesByRace + 14 * race + k)).ToArray();
    }

    /// <summary>
    /// Class pick (0x0A9C–0x0D9A): the class byte 0x75; XP 25000 (12500 for two classes, 8333 for three);
    /// highest level 0xE5 := 1; level 1 in each base class (a paladin also 0x191 := 1 and effect 8; a ranger, also the
    /// cleric/ranger, effect 0x86); the thief skills tpov_00fe:0aea when there is a thief level (Dexterity still 0);
    /// THAC0 0x73 := the best DS:3E3A[class·13 + level] and the usability 0x12B := Σ DS:3EA2[class]; then the
    /// saving throws tpov_00fe:07fb.
    /// </summary>
    public void PickClass(int code)
    {
        var r = Record;
        SetXp(StartingXp(1));
        r[0x75] = (byte)code;
        r[0xE5] = 1;
        switch (code)
        {
            case >= 0 and <= 2 or >= 5 and <= 7:
                r[0x109 + code] = 1;
                break;
            case 3:
                r[0x191] = 1;
                r[0x10C] = 1;
                AddEffect(8);
                break;
            case 4:
                r[0x10D] = 1;
                AddEffect(0x86);
                break;
            case 8:
                Levels(0, 2);
                SetXp(StartingXp(2));
                break;
            case 9:
                Levels(0, 2, 5);
                SetXp(StartingXp(3));
                break;
            case 10:
                Levels(0, 4);
                AddEffect(0x86);
                SetXp(StartingXp(2));
                break;
            case 11:
                Levels(0, 5);
                SetXp(StartingXp(2));
                break;
            case 12:
                Levels(0, 6);
                SetXp(StartingXp(2));
                break;
            case 13:
                Levels(2, 5);
                SetXp(StartingXp(2));
                break;
            case 14:
                Levels(2, 6);
                SetXp(StartingXp(2));
                break;
            case 15:
                Levels(2, 5, 6);
                SetXp(StartingXp(3));
                break;
            case 16:
                Levels(5, 6);
                SetXp(StartingXp(_ds.IsGateway ? 2 : 3)); // Curse gives this pair a third
                break;
        }
        if (S8(r[0x10F]) > 0)
            CotabPorImport.RecalcThiefSkills(r, _ds, _fixes.CreateThiefResidue, []);
        r[0x12B] = 0;
        r[0x73] = 0;
        for (int i = 0; i <= 7; i++)
        {
            int lvl = S8(r[0x109 + i]);
            if (lvl <= 0)
                continue;
            byte t = _ds.At(CotabProgram.Thac0 + i * 13 + lvl);
            if (r[0x73] < t)
                r[0x73] = t;
            r[0x12B] = (byte)(r[0x12B] + _ds.At(CotabProgram.ClassItemMask + i));
        }
        CotabPorImport.RecalcSaves(r, _ds, []);
    }

    /// <summary>The experience a new character gets in each of <paramref name="classes"/> classes: Curse 25000 in all, Gateway 3000.</summary>
    private int StartingXp(int classes) => (_ds.IsGateway ? 3000 : 25000) / classes;

    private void Levels(params int[] classes)
    {
        foreach (var c in classes)
            Record[0x109 + c] = 1;
    }

    private void SetXp(int xp)
    {
        Record[0x127] = (byte)xp;
        Record[0x128] = (byte)(xp >> 8);
        Record[0x129] = 0;
        Record[0x12A] = 0;
    }

    // ---- alignment, age ----------------------------------------------------------------------------------------------

    /// <summary>The alignments the class may take, in menu order (DS:41DA + 10·class: count, then the codes).</summary>
    public IReadOnlyList<int> AlignmentChoices()
    {
        int code = Record[0x75];
        int n = _ds.At(CotabProgram.AlignmentsByClass + 10 * code);
        return Enumerable.Range(1, n).Select(k => (int)_ds.At(CotabProgram.AlignmentsByClass + 10 * code + k)).ToArray();
    }

    /// <summary>
    /// Alignment pick (0x11B), then the age word 0x76 (DS:404E + 0x1C·race + 4·class: word base, dice count, sides): a
    /// single class rolls the dice and adds the base; a multi-class takes base + count × sides of its cleric (8–12),
    /// magic-user (13, 15, 16) or fighter (14) entry.
    /// </summary>
    public void PickAlignment(int alignment)
    {
        var r = Record;
        r[0x11B] = (byte)alignment;
        int race = S8(r[0x74]), code = S8(r[0x75]);
        int Entry(int k) => StartingAge + race * 0x1C + RaceLimitCheat.AgeClass(k, c => Word(StartingAge + race * 0x1C + c * 4)) * 4;
        int age;
        if (code < 8)
        {
            int e = Entry(code);
            int dice = Dice(_ds.At(e + 3), _ds.At(e + 2));
            age = (Word(e) + dice) & 0xFFFF;
        }
        else
        {
            int cls = code switch { 13 or 15 or 16 => 5, 14 => 2, _ => 0 };
            int e = Entry(cls);
            age = (Word(e) + _ds.At(e + 3) * _ds.At(e + 2)) & 0xFFFF;
        }
        r[0x76] = (byte)age;
        r[0x77] = (byte)(age >> 8);
    }

    private int Word(int off) => _ds.At(off) | _ds.At(off + 1) << 8;

    /// <summary>tpov_00e3:1381(sides, count): count dice of Random(sides) + 1, summed as a byte.</summary>
    private int Dice(int sides, int count)
    {
        int s = 0;
        for (int k = 0; k < count; k++)
            s += _random((ushort)sides) + 1;
        return s & 0xFF;
    }

    // ---- the roll ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// One roll (from the label at 0x15A0, again after each "Y" to roll again):
    /// <list type="bullet">
    /// <item>every class level back to 1; exceptional Strength 0x1C := 0;</item>
    /// <item>each current ability 0x11 + 2i is the best of six (3d6 + 1). The race adjustments test the race list's
    /// loop counter, 7 when the list ends, so none is ever applied (as in Pool of Radiance, kept);</item>
    /// <item>the age steps DS:4124 + 10·race (four words), the race limits DS:3F88 + 16·race (+ gender for Strength),
    /// the class minimums DS:4174 + 6·class, Wisdom 13 for the cleric multi-classes, exceptional Strength for a fighter,
    /// paladin or ranger with 18;</item>
    /// <item>current HP := max HP (the previous roll's); natural attacks 2 × 1d2, Strength bonus allowed, movement 12;
    /// the spell slots cleared, a cleric's slot 1 and first-level spells (with the Wisdom bonus tpov_00fe:0686), a
    /// magic-user's slot 1 and spells 11, 18, 12, 21; the gold dice DS:45B3 rolled per class (the sum is not
    /// stored); platinum 300;</item>
    /// <item>hit points tpov_00a7:49e0 and the Constitution bonus :45c1 divided by the classes;</item>
    /// <item>then the training to the XP's level: <see cref="CotabTraining.TrainOnce"/> until no class rises, and the
    /// stat page's recalculation tpov_00ed:0c20.</item>
    /// </list>
    /// </summary>
    public void Roll()
    {
        var r = Record;
        for (int i = 0; i <= 7; i++)
            if (S8(r[0x109 + i]) > 0)
                r[0x109 + i] = 1;
        r[0x1C] = 0;
        int race = S8(r[0x74]), gender = S8(r[0x119]), code = S8(r[0x75]);
        int age = r[0x76] | r[0x77] << 8;
        bool Older(int k) => Word(AgeSteps + race * 10 + 2 * k) < age;
        int lim = CotabProgram.RaceLimits + race * 16, min = CotabProgram.ClassMinimums + code * 6;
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
                    Clamp(at, _ds.At(lim + gender), _ds.At(lim + 2 + gender), _ds.At(min));
                    if (r[at] == 18 && (S8(r[0x10B]) > 0 || S8(r[0x10D]) > 0 || S8(r[0x10C]) > 0))
                    {
                        r[0x1C] = (byte)(_random(100) + 1);
                        if (_ds.At(lim + 4 + gender) < r[0x1C])
                            r[0x1C] = _ds.At(lim + 4 + gender);
                    }
                    break;
                case 1:
                    if (Older(1)) r[at]++;
                    if (Older(3)) r[at]++;
                    Clamp(at, _ds.At(lim + 6), _ds.At(lim + 7), _ds.At(min + 1));
                    break;
                case 2:
                    if (!Older(0)) r[at]--;
                    if (Older(1)) r[at]++;
                    if (Older(2)) r[at]++;
                    if (Older(3)) r[at]++;
                    Clamp(at, _ds.At(lim + 8), _ds.At(lim + 9), _ds.At(min + 2));
                    if (r[at] < 13 && IsClericMulti(code))
                        r[at] = 13;
                    break;
                case 3:
                    if (Older(2)) r[at] -= 2;
                    if (Older(3)) r[at]--;
                    Clamp(at, _ds.At(lim + 10), _ds.At(lim + 11), _ds.At(min + 3));
                    break;
                case 4:
                    if (Older(1)) r[at]--;
                    if (Older(2)) r[at]--;
                    if (Older(3)) r[at]--;
                    Clamp(at, _ds.At(lim + 12), _ds.At(lim + 13), _ds.At(min + 4));
                    break;
                case 5:
                    Clamp(at, _ds.At(lim + 14), _ds.At(lim + 15), _ds.At(min + 5));
                    break;
            }
        }
        r[0x1A4] = r[0x78];
        r[0x11C] = 2;
        r[0x11E] = 1;
        r[0x120] = 2;
        r[0x125] = 1;
        r[0xE4] = 12;
        int classes = 0;
        r.AsSpan(0x12D, 15).Clear();
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0)
                continue;
            if (i == 0)
                r[0x12D] = 1;
            else if (i == 5)
                r[0x137] = 1;
            Dice(_ds.At(GoldDice + 1 + 2 * i), _ds.At(GoldDice + 2 * i));
            if (i == 0)
            {
                CotabPorImport.RecalcClericBonus(r, _ds, false);
                for (int m = 1; m <= 100; m++)
                    if (_ds.At(CotabProgram.Spells + m * 16) == 0 && _ds.At(CotabProgram.Spells + m * 16 + 1) == 1)
                        r[0x78 + m] = 1;
            }
            else if (i == 5)
            {
                r[0x83] = 1;
                r[0x8A] = 1;
                r[0x84] = 1;
                r[0x8D] = 1;
            }
            classes++;
        }
        int platinum = _ds.IsGateway ? 35 : 300;
        r[0x103] = (byte)platinum;
        r[0x104] = (byte)(platinum >> 8);
        int rolled = CotabTraining.HitDice(r, _ds, 0xFF, _random);
        r[0x12C] = (byte)rolled;
        r[0x78] = r[0x12C];
        int con = CotabTraining.ConBonus(r, _ds);
        if (con < 0 && Math.Abs(con) + classes >= r[0x78])
            r[0x78] = 1;
        else
            r[0x78] = (byte)((r[0x78] + con) / classes);
        r[0x1A4] = r[0x78];
        r[0x12C] = (byte)(r[0x12C] / classes);
        while (CotabTraining.TrainOnce(r, _ds, _random, 0xFF, creating: true, _fixes))
        {
        }
        CotabPorImport.RecalcStatsNoItems(r);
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
    /// Keep (after "N" to rolling again and the name): the name (15 characters, upper case as typed into the record's
    /// string at 0), then each permanent ability 0x10 + 2i := the current one, exceptional Strength 0x1D := 0x1C.
    /// The icon editor runs between the name and this copy; the record is written to the roster when the save question
    /// is answered Y.
    /// </summary>
    public void Keep(string name)
    {
        var r = Record;
        var n = name.Length > 15 ? name[..15] : name;
        r[0] = (byte)n.Length;
        for (int k = 0; k < 15; k++)
            r[1 + k] = k < n.Length ? (byte)n[k] : (byte)0;
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
    }

    /// <summary>The finished character as the roster files hold it (no items).</summary>
    public NativeCharacter ToCharacter() => new(Record.ToArray(), [], Effects.Select(e => e.ToArray()).ToList());
}

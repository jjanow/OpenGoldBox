using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The routines PoD's Create (<c>tpov_0075:06df</c>) calls that live in other units: the seams to the class
/// rules (<c>tpov_0102</c>), the character page (<c>tpov_00aa</c>), the item recalculation and the effect list. The
/// oracle test traps and logs them (<c>pod_create_oracle.py</c>).</summary>
public interface IPodCreationRules
{
    /// <summary>PoD <c>tpov_00e2 @13e5(0, 0xFF, 0, id, record)</c>: a permanent effect added.</summary>
    void AddEffect(EclCharacter c, byte id);

    /// <summary>PoD <c>tpov_0102 @0970(record)</c>: the thief skills.</summary>
    void ThiefSkills(EclCharacter c);

    /// <summary>PoD <c>tpov_0102 @0738(record)</c>: the saving throws.</summary>
    void Saves(EclCharacter c);

    /// <summary>PoD <c>tpov_0102 @0594(record)</c>: the cleric's spell slots.</summary>
    void ClericSlots(EclCharacter c);

    /// <summary>PoD <c>tpov_0102 @02f5(record)</c>: the class recalculation (inside Train).</summary>
    void ClassRecalc(EclCharacter c);

    /// <summary>PoD <c>tpov_00aa @0041</c>: the character page of DS:9CEE (drawn; its one recalculation is the stat recalculation <c>tpov_00ec:0ebf</c> at <c>:0791</c>'s head, the rest of its callees draw: s215 W3).</summary>
    void Page(EclCharacter c);

    /// <summary>PoD <c>tpov_00aa @0ae5(0, ability)</c>: after ability <paramref name="ability"/> (0 Str .. 5 Cha) is
    /// rolled, on DS:9CEE: the ability's line drawn unlit, nothing written (read s176, pod-start-menu.md section 7).</summary>
    void AbilityRolled(EclCharacter c, int ability);

    /// <summary>PoD <c>tpov_00ec @0ebf(record)</c>: after the starting items are given (the stat recalculation, PodRecalc.Stat: PodStartMenuHost).</summary>
    void ItemsGiven(EclCharacter c);
}

/// <summary>
/// Pools of Darkness v1.10's character creation: the start menu's Create <c>tpov_0075:06df</c> (GAME.OVR 0x147BF;
/// docs/re/pod-start-menu.md section 2), one step per list so a front end can show each pick, with the routines it
/// runs of its own unit: the icon defaults <c>tpov_0075:38c5</c>, the magic-user's spells <c>tpov_0075:21ee</c> and
/// the starting items <c>tpov_0075:5478</c>; Train in creation mode (<see cref="PodTraining"/>,
/// <c>tpov_0075:4638</c>, DS:AE87 = 1) until nothing rises. SotSB's routine (<see cref="SotsbCharacterCreation"/>) on
/// PoD's 510-byte record: 1,500,001 experience split between the classes, ten years more for a single class, the
/// cleric's level-1 spells by the spell table, 200 platinum, the magic-user's spells and the starting items only when
/// the character is saved. Every roll draws from the game's generator in the program's order (confirmed under
/// emulation: <c>tools/scripts/pod_create_oracle.py</c>, <c>PodCharacterCreationTests</c>).
/// </summary>
public sealed class PodCharacterCreation
{
    public const int RecordSize = 0x1FE;

    /// <summary>PoD DS offsets: the icon colours (1..6), the race names (9 bytes each), the gender names (7), the class
    /// list by race (race × 14: count, codes), the class names (27), the alignment list by class (class × 10), the
    /// alignment names (17), the starting age (race × 0x1C + class × 4: word base, dice count, sides), the age steps
    /// (race × 10: four words), the ability limits (race × 16: Strength low / high / exceptional by gender, then low /
    /// high of the other five), the class minimums (class × 6), the THAC0 by class and level (class × 0x16 + level),
    /// the usability bits (7), the spell table (16 bytes a spell: class, level), the starting items (kind × 6 + slot).</summary>
    public const int IconColours = 0x6DDD, RaceNames = 0x103D, GenderNames = 0x1115, ClassesByRace = 0x6F57,
        ClassNames = 0x0E57, AlignmentsByClass = 0x70F5, AlignmentNames = 0x107C, StartingAge = 0x6FAB, AgeSteps = 0x7053,
        AbilityLimits = 0x6EF7, ClassMinimums = 0x708F, Thac0 = 0x6D18, ClassItemBits = 0x6DB2, Spells = 0x651A,
        StartingItems = 0x09B7;

    /// <summary>The experience a new character gets: one class, two, three.</summary>
    public const int Experience1 = 1500001, Experience2 = 750000, Experience3 = 500000;

    /// <summary>The class codes whose cleric gets Wisdom 13 at least (the set at CS:0672 of tpov_0075): 8..12.</summary>
    public static bool IsClericMulti(int code) => code is >= 8 and <= 12;

    private readonly byte[] _ds;
    private readonly Func<int, int> _random;
    private readonly IPodCreationRules _rules;
    private readonly PodTraining _training;

    /// <summary>The character being made.</summary>
    public EclCharacter Character { get; }

    public byte[] Record => Character.Record;

    /// <summary>
    /// The record before the first list (PoD tpov_0075:06df–0790): zeroed; icon colours 0x19E..0x1A3 from
    /// DS:6DDD[1..6] (colour c gives (c + 8)·16 + c); base AC 0x170 := 50, THAC0 0xAC := 40; status 0x1ED := 0; in play
    /// 0x1EE := 1; size 0x131 := 1; icon slot 0x19C := 10. (SotSB's first draw, 0x12B := Random(256), is gone.)
    /// </summary>
    public PodCharacterCreation(ReadOnlySpan<byte> ds, Func<int, int> random, IPodCreationRules rules,
        PodTraining? training = null)
    {
        _ds = ds.ToArray();
        _random = random;
        _rules = rules;
        _training = training ?? new PodTraining(ds);
        Character = new EclCharacter(null, RecordSize);
        var r = Record;
        for (int k = 1; k <= 6; k++)
        {
            int c = D(IconColours + k);
            r[0x19D + k] = (byte)(c + (c + 8) * 16);
        }
        r[0x170] = 0x32;
        r[0xAC] = 0x28;
        r[0x1ED] = 0;
        r[0x1EE] = 1;
        r[0x131] = 1;
        r[0x19C] = 10;
    }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;
    private int Word(int at) => D(at) | D(at + 1) << 8;
    private static sbyte S(byte b) => (sbyte)b;

    /// <summary>A name from one of the program's string tables (<see cref="RaceNames"/> …), or null outside it.</summary>
    public static string? Name(ReadOnlySpan<byte> ds, int table, int size, int index) =>
        SotsbCharacterCreation.Name(ds, table, size, index);

    // ---- race, gender --------------------------------------------------------------------------------------------

    /// <summary>The race list: six names (DS:103D, 9 bytes each); the race code is the position (0 elf, 1 half-elf, 2
    /// dwarf, 3 gnome, 4 halfling, 5 human).</summary>
    public const int RaceCount = 6;

    /// <summary>PoD race pick (tpov_0075:08b2–09e0): the race byte 0xAD; icon size 0x19D := 1 for halfling, dwarf and
    /// gnome, else 2; the race's permanent effects in the program's order (halfling 0x61; dwarf 0x2F, 0x1A, 0x61; gnome
    /// 0x30, 7, 0x61; elf 0x5F; half-elf 0x12).</summary>
    public void PickRace(int race)
    {
        Record[0xAD] = (byte)race;
        Record[0x19D] = 2;
        byte[] ids = race switch
        {
            4 => [0x61],
            2 => [0x2F, 0x1A, 0x61],
            3 => [0x30, 0x07, 0x61],
            0 => [0x5F],
            1 => [0x12],
            _ => [],
        };
        foreach (var id in ids)
            _rules.AddEffect(Character, id);
        if (race is 2 or 3 or 4)
            Record[0x19D] = 1;
    }

    /// <summary>Gender pick: 0x166 := 0 male, 1 female (the list DS:1115, 7 bytes each).</summary>
    public void PickGender(int gender) => Record[0x166] = (byte)gender;

    // ---- class ---------------------------------------------------------------------------------------------------

    /// <summary>The class codes the race may take, in list order (DS:6F57 + 14·race: count, then the codes).</summary>
    public IReadOnlyList<int> ClassChoices() =>
        RaceLimitCheat.Classes(S(Record[0xAD]), human: 5, Enumerable.Range(0, 6), race => ListAt(_ds, ClassesByRace + 14 * race, 13));

    private static int[] ListAt(ReadOnlySpan<byte> ds, int at, int max)
    {
        if (at < 0 || at + max + 1 > ds.Length)
            return [];
        int n = Math.Min((int)ds[at], max);
        var list = new int[n];
        for (int k = 0; k < n; k++)
            list[k] = ds[at + 1 + k];
        return list;
    }

    /// <summary>
    /// PoD class pick (tpov_0075:0c88–0fc7): the experience 0x172 := 1,500,001 (750,000 for two classes, 500,000 for
    /// three); the class byte 0xAE; the highest level 0x138 := 1; level 1 in each base class (a paladin also the
    /// cure-disease count 0xAF := 1 and effect 8; a ranger, also the cleric/ranger, effect 0x69); the thief skills
    /// <c>tpov_0102 @0970</c> when there is a thief level; THAC0 0xAC := the best DS:6D18[class·0x16 + level] and the
    /// usability 0x17B := Σ DS:6DB2[class]; then the saving throws <c>tpov_0102 @0738</c>.
    /// </summary>
    public void PickClass(int code)
    {
        var r = Record;
        SetXp(Experience1);
        r[0xAE] = (byte)code;
        r[0x138] = 1;
        switch (code)
        {
            case >= 0 and <= 2 or >= 5 and <= 6:
                r[0x151 + code] = 1;
                break;
            case 3:
                r[0xAF] = 1;
                r[0x154] = 1;
                _rules.AddEffect(Character, 8);
                break;
            case 4:
                r[0x155] = 1;
                _rules.AddEffect(Character, 0x69);
                break;
            case 8:
                Levels(Experience2, 0, 2);
                break;
            case 9:
                Levels(Experience3, 0, 2, 5);
                break;
            case 10:
                r[0x151] = 1;
                r[0x155] = 1;
                _rules.AddEffect(Character, 0x69);
                SetXp(Experience2);
                break;
            case 11:
                Levels(Experience2, 0, 5);
                break;
            case 12:
                Levels(Experience2, 0, 6);
                break;
            case 13:
                Levels(Experience2, 2, 5);
                break;
            case 14:
                Levels(Experience2, 2, 6);
                break;
            case 15:
                Levels(Experience3, 2, 5, 6);
                break;
            case 16:
                Levels(Experience2, 5, 6);
                break;
        }
        if (r[0x157] != 0)
            _rules.ThiefSkills(Character);
        r[0x17B] = 0;
        r[0xAC] = 0;
        for (int k = 0; k <= 6; k++)
        {
            byte lvl = r[0x151 + k];
            if (lvl == 0)
                continue;
            byte t = D((ushort)(k * 0x16 + lvl + Thac0));
            if (r[0xAC] < t)
                r[0xAC] = t;
            r[0x17B] += D(ClassItemBits + k);
        }
        _rules.Saves(Character);
    }

    private void Levels(int xp, params int[] classes)
    {
        foreach (var c in classes)
            Record[0x151 + c] = 1;
        SetXp(xp);
    }

    private void SetXp(int xp)
    {
        Record[0x172] = (byte)xp;
        Record[0x173] = (byte)(xp >> 8);
        Record[0x174] = (byte)(xp >> 16);
        Record[0x175] = (byte)(xp >> 24);
    }

    // ---- alignment, age --------------------------------------------------------------------------------------------

    /// <summary>The alignments the class may take, in list order (DS:70F5 + 10·class: count, then the codes).</summary>
    public IReadOnlyList<int> AlignmentChoices() => ListAt(_ds, AlignmentsByClass + 10 * S(Record[0xAE]), 9);

    /// <summary>
    /// PoD alignment pick (0x167), then the age word 0xB0 (tpov_0075:1157–12de; DS:6FAB + 0x1C·race + 4·class: word
    /// base, dice count, sides): a single class (code ≤ 6) rolls the dice and adds the base and 10; a multi-class takes
    /// base + count × sides of its cleric (8–11), magic-user (13, 15, 16) or fighter (14) entry (no 10); code 12 keeps
    /// age 0 (no race offers it). Then the record becomes the current character and the page <c>tpov_00aa @0041</c>.
    /// </summary>
    public void PickAlignment(int alignment)
    {
        var r = Record;
        r[0x167] = (byte)alignment;
        int race = S(r[0xAD]), code = S(r[0xAE]);
        int At(int k) => (ushort)(race * 0x1C + k * 4 + StartingAge);
        int Entry(int k) => At(RaceLimitCheat.AgeClass(k, c => Word(At(c))));
        int? age = null;
        if (code <= 6)
        {
            int e = Entry(code);
            age = PodTraining.Dice(D(e + 3), D(e + 2), _random) + Word(e) + 10;
        }
        else
        {
            int? cls = code switch { 8 or 9 or 10 or 11 => 0, 13 or 15 or 16 => 5, 14 => 2, _ => null };
            if (cls is { } k)
            {
                int e = Entry(k);
                age = Word(e) + D(e + 2) * D(e + 3);
            }
        }
        if (age is { } a)
        {
            r[0xB0] = (byte)a;
            r[0xB1] = (byte)(a >> 8);
        }
        _rules.Page(Character);
    }

    // ---- the roll -------------------------------------------------------------------------------------------------

    /// <summary>
    /// PoD's roll (from tpov_0075:12fd, again after each Yes to the reroll question):
    /// <list type="bullet">
    /// <item>every class level back to 1; exceptional Strength 0x1C := 0;</item>
    /// <item>each current ability 0x11 + 2i is the best of six (3d6 + 1). The race adjustments test the race list's
    /// loop counter, 5 when the list ends, so none is ever applied (as in SotSB, Curse and PoR, kept);</item>
    /// <item>the age steps DS:7053 + 10·race (four words), the race limits DS:6EF7 + 16·race (+ gender for Strength),
    /// the class minimums DS:708F + 6·class, Wisdom 13 for the cleric multi-classes, exceptional Strength for a
    /// fighter, paladin or ranger with 18; the permanent ability 0x10 + 2i := the current one (0x1D := 0x1C); then
    /// <c>tpov_00aa @0ae5(0, i)</c>;</item>
    /// <item>0x1FC := 0xB2; base attacks 0x168 := 2, dice 0x16A := 1, sides 0x16C := 2, movement 0x137 := 12; the
    /// spell slots 0x17D..0x197 cleared; a cleric's slot 1 := 2, the slots <c>tpov_0102 @0594</c> and every cleric
    /// spell of level 1 in the spell table DS:651A (known: 0xB2 + id);</item>
    /// <item>platinum 0x14B := 200; 0xB2, 0x17C, 0x1FC := 0; the hit points <c>tpov_00aa @36ba(1, classes, 0xFF)</c>;</item>
    /// <item>then Train in creation mode (DS:AE87 = 1) until DS:AE84 is set; the program saves the global byte
    /// [DS:87F8] + 0x2F, sets it to 0xFF meanwhile and puts it back after (<c>tpov_0075:1f10</c>-<c>:1f40</c>); Train
    /// (<c>tpov_0075:4638</c>) does not read it and the only other readers are the start menu's gate (<c>:0177</c>) and
    /// Begin's clear (<c>:059b</c>), so the byte has no effect inside Create (s215 W3; the host holds it the same way).</item>
    /// </list>
    /// </summary>
    public void Roll()
    {
        var r = Record;
        for (int k = 0; k <= 6; k++)
            if (r[0x151 + k] != 0)
                r[0x151 + k] = 1;
        r[0x1C] = 0;
        int race = S(r[0xAD]), gender = r[0x166], code = S(r[0xAE]);
        int age = r[0xB0] | r[0xB1] << 8;
        bool Older(int k) => Word((ushort)(race * 10 + 2 * k + AgeSteps)) < age;
        int lim = (ushort)((race << 4) + AbilityLimits), min = (ushort)(code * 6 + ClassMinimums);
        for (int s = 0; s <= 5; s++)
        {
            int at = 0x11 + 2 * s;
            r[at] = 0;
            for (int k = 0; k < 6; k++)
            {
                byte v = (byte)(PodTraining.Dice(6, 3, _random) + 1);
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
                    if (r[at] == 18 && (r[0x153] != 0 || r[0x155] != 0 || r[0x154] != 0))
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
                    if (r[at] < 13 && IsClericMulti(r[0xAE]))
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
            _rules.AbilityRolled(Character, s);
        }
        r[0x1FC] = r[0xB2];
        r[0x168] = 2;
        r[0x16A] = 1;
        r[0x16C] = 2;
        r[0x137] = 12;
        byte classes = 0;
        r.AsSpan(0x17D, 0x1B).Clear();
        for (int k = 0; k <= 6; k++)
        {
            if (r[0x151 + k] == 0)
                continue;
            if (k == 0)
            {
                r[0x17D] = 2;
                _rules.ClericSlots(Character);
                for (int id = 1; id <= 0x7E; id++)
                    if (D(Spells + 16 * id) == 0 && D(Spells + 16 * id + 1) == 1)
                        r[0xB2 + id] = 1;
            }
            classes++;
        }
        r[0x14B] = 200;
        r[0x14C] = 0;
        r[0xB2] = 0;
        r[0x17C] = 0;
        r[0x1FC] = 0;
        _training.HitPoints(Character, classes, 0xFF, _random);
        for (int n = 0; n < 1000; n++)
            if (_training.Train(Character, true, _random, _rules.ClassRecalc, null).Checked.Out)
                break;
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

    /// <summary>The roll's level line (tpov_0075:1f45–2055, drawn at column 7, row 7, colour 15): each class with a
    /// level, or an old level below the human's first class level (<see cref="PodTraining.FirstHumanLevel"/>) and above
    /// 0, as level + old level, joined by "/", and a space.</summary>
    public string LevelLine()
    {
        var r = Record;
        var parts = new List<string>();
        for (int k = 0; k <= 6; k++)
        {
            byte old = r[0x158 + k];
            if (r[0x151 + k] != 0 || (old < PodTraining.FirstHumanLevel(r) && old != 0))
                parts.Add(((byte)(r[0x151 + k] + old)).ToString());
        }
        return string.Join("/", parts) + " ";
    }

    /// <summary>The name check after No to the reroll question (asked again while it fails): not empty, not starting with
    /// 1..9 (the set at CS:06B6 of tpov_0075).</summary>
    public static bool NameAccepted(string name) => name.Length > 0 && name[0] is not (>= '1' and <= '9');

    /// <summary>The name (15 characters as typed into the record's string at 0) and the icon defaults
    /// <see cref="IconDefaults"/> (<c>tpov_0075:38c5</c>); the icon editor <c>tpov_0075 @3d36</c> runs next (the front
    /// end's); then <see cref="Keep"/>.</summary>
    public void SetName(string name)
    {
        var r = Record;
        var n = name.Length > 15 ? name[..15] : name;
        r[0] = (byte)n.Length;
        for (int k = 0; k < 15; k++)
            r[1 + k] = k < n.Length ? (byte)n[k] : (byte)0;
        IconDefaults(r);
    }

    /// <summary>PoD <c>tpov_0075:38c5</c>: the icon's head 0x19A (halfling 3; female: 9 large, 7 small; male: 5 large, 0
    /// small; by the size 0x19D = 2) and body 0x19B (cleric 0x17, else ranger 1, else paladin or fighter 0x18, else
    /// magic-user 0x1D, else 5).</summary>
    public static void IconDefaults(PodRecordView r)
    {
        if (r[0xAD] == 4)
            r[0x19A] = 3;
        else if (r[0x166] == 1)
            r[0x19A] = r[0x19D] == 2 ? (byte)9 : (byte)7;
        else
            r[0x19A] = r[0x19D] == 2 ? (byte)5 : (byte)0;
        r[0x19B] = r[0x151] != 0 ? (byte)0x17
            : r[0x155] != 0 ? (byte)1
            : r[0x154] != 0 || r[0x153] != 0 ? (byte)0x18
            : r[0x156] != 0 ? (byte)0x1D
            : (byte)5;
    }

    /// <summary>After the icon editor: each permanent ability 0x10 + 2i := the current one, 0x1D := 0x1C; 0x1A4 and
    /// 0x1A5 := 2. The record is written when the save question is answered other than No, after <see cref="Finish"/>.</summary>
    public void Keep()
    {
        var r = Record;
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
        r[0x1A4] = 2;
        r[0x1A5] = 2;
    }

    /// <summary>On the save question's Yes: the magic-user's spells <see cref="MageSpells"/> (<c>tpov_0075:21ee</c>) and the starting
    /// items <see cref="GiveItems"/> (<c>tpov_0075:5478</c>); the program then writes the character
    /// (<c>tpov_006e @0ad8</c>).</summary>
    public void Finish(IReadOnlyList<byte[]> templates)
    {
        MageSpells(Record, _ds);
        GiveItems(templates);
    }

    /// <summary>
    /// PoD <c>tpov_0075:21ee(record)</c>: a magic-user (level 0x156) knows every magic-user spell (spell table DS:651A
    /// class 2) below level 4; with a level-4 slot (0x192) also the spells 0x51..0x55, 0x57, 0x58; with level 5 (0x193)
    /// 0x5B, 0x5C, 0x76, 0x77; with level 6 (0x194) 0x6F..0x72; with level 7 (0x195) 0x73, 0x75; with 0x197 every
    /// magic-user spell (known: 0xB2 + id).
    /// </summary>
    public static void MageSpells(PodRecordView r, byte[] ds)
    {
        if (r[0x156] == 0)
            return;
        byte At(int i) => i < ds.Length ? ds[i] : (byte)0;
        for (int id = 1; id <= 0x7E; id++)
            if (At(Spells + 16 * id) == 2 && At(Spells + 16 * id + 1) < 4)
                r[0xB2 + id] = 1;
        if (r[0x192] != 0)
            foreach (int at in (int[])[0x104, 0x106, 0x10A, 0x103, 0x105, 0x107, 0x109])
                r[at] = 1;
        if (r[0x193] != 0)
            foreach (int at in (int[])[0x10D, 0x10E, 0x128, 0x129])
                r[at] = 1;
        if (r[0x194] != 0)
            foreach (int at in (int[])[0x123, 0x124, 0x122, 0x121])
                r[at] = 1;
        if (r[0x195] != 0)
        {
            r[0x125] = 1;
            r[0x127] = 1;
        }
        if (r[0x197] != 0)
            for (int id = 1; id <= 0x7E; id++)
                if (At(Spells + 16 * id) == 2)
                    r[0xB2 + id] = 1;
    }

    /// <summary>The starting-item kind of PoD <c>tpov_0075:5478</c>: 1 a fighter, ranger or paladin, else 2 a thief,
    /// else 3 a cleric, else 4.</summary>
    public static int ItemKind(PodRecordView r) =>
        r[0x153] != 0 || r[0x155] != 0 || r[0x154] != 0 ? 1 : r[0x157] != 0 ? 2 : r[0x151] != 0 ? 3 : 4;

    /// <summary>
    /// PoD <c>tpov_0075:5478(record)</c>: the item count 0x1A6 := 0; for the six slots d of the kind's row DS:09B7 + 6 ×
    /// kind + d, an id other than 0 whose template (ITEM0, 17 bytes, <paramref name="templates"/>[id − 1]) does not
    /// start with 0xFF gives a 63-byte item (the template at 0x2E, the rest 0) put at the head of the list
    /// (<see cref="EclCharacter.Items"/>[0]), count + 1; byte 0x35 &amp;= 0xF8; byte 0x39 := 50 in slot 5 of kind 1
    /// and slot 4 of kind 4; byte 0x34 := 1 except in slot 4; then <c>tpov_00ec @0ebf</c> and 0x1A6 := 3 whatever the
    /// count (as the program).
    /// </summary>
    public void GiveItems(IReadOnlyList<byte[]> templates)
    {
        var r = Record;
        int kind = ItemKind(r);
        r[0x1A6] = 0;
        for (int d = 1; d <= 6; d++)
        {
            byte id = D(StartingItems + kind * 6 + d);
            if (id == 0 || id > templates.Count || templates[id - 1][0] == 0xFF)
                continue;
            r[0x1A6]++;
            var item = new byte[0x3F];
            templates[id - 1].AsSpan(0, 0x11).CopyTo(item.AsSpan(0x2E));
            item[0x35] &= 0xF8;
            if ((d == 5 && kind == 1) || (d == 4 && kind == 4))
                item[0x39] = 0x32;
            if (d != 4)
                item[0x34] = 1;
            Character.Items.Insert(0, item);
        }
        _rules.ItemsGiven(Character);
        r[0x1A6] = 3;
    }
}

using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn's character creation (0x3D455; docs/re/dqk-party.md section 1) on her own 414-byte record, one step per list so that a front end can show each
/// pick: race, gender, class, alignment, then the deity (a cleric only, by the alignment). The class pass, the statistics and the hit points are
/// <see cref="PodRecalc"/>'s and <see cref="PodTraining"/>'s. The spells and the kit come only when the character is saved. Confirmed under emulation:
/// <c>tools/scripts/dqk_party_oracle.py</c>, <c>DqkPartyRulesTests</c>.
/// </summary>
public sealed class DqkCharacterCreation
{
    /// <summary>DS offsets: the class list by race (count, then words), the alignment list by class (count, then words; seventeen rows more for the dwarves), the starting age (race x 0x1C +
    /// class x 4: base word, dice, sides), the age steps (race x 10), the ability limits (race x 16), the class minimums (class x 6), the kit (race x 0xAA + class x 10, words).</summary>
    public const int ClassesByRace = 0x0328, AlignmentsByClass = 0x0563, StartingAge = 0x03F3, AgeSteps = 0x04B7, AbilityLimits = 0x02B8, ClassMinimums = 0x04FD, Kit = 0x180D;

    /// <summary>The experience a new character gets: one class, two, three (0x3B27F).</summary>
    public const int Experience1 = 1_000_001, Experience2 = 500_000, Experience3 = 333_333;

    /// <summary>The races a player may take: 0 Silvanesti, 1 Qualinesti, 2 half-elf, 3 mountain dwarf, 4 hill dwarf, 5 kender, 6 human.</summary>
    public const int RaceCount = 7;

    private const int Human = 6;

    private readonly byte[] _ds;
    private readonly Func<int, int> _random;
    private readonly PodRecalc _recalc;
    private readonly PodTraining _training;
    private bool _aged;

    /// <summary>The character being made.</summary>
    public EclCharacter Character { get; } = new(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk);

    private byte[] R => Character.Record;

    /// <param name="ds">Her data segment (<c>DqkRules.SegmentOf</c>).</param>
    /// <param name="training">Null: this game's.</param>
    public DqkCharacterCreation(byte[] ds, Func<int, int> random, PodRecalc recalc, PodTraining? training = null)
    {
        (_ds, _random, _recalc) = (ds, random, recalc);
        _training = training ?? new PodTraining(ds, PodTables.Dqk);
        R[0xBB] = 0x32;
        R[DqkRecord.ToHit] = 0x28;
        R[0x18B] = 1;
        R[0x8A] = 1;
        R[0xC5] = 0x0D;
    }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;
    private int Word(int at) => D(at) | D(at + 1) << 8;

    private int[] List(int at, int max) => [.. Enumerable.Range(0, Math.Min((int)D(at), max)).Select(i => Word(at + 1 + 2 * i))];

    /// <summary>The base classes of a class code.</summary>
    public static int[] BaseClasses(int code) => code switch
    {
        8 => [0, 2],
        9 => [0, 2, 5],
        10 => [0, 4],
        11 => [0, 5],
        12 => [0, 6],
        13 => [2, 5],
        14 => [2, 6],
        15 => [2, 5, 6],
        16 => [5, 6],
        _ => [code],
    };

    public void PickRace(int race) => R[DqkRecord.Race] = (byte)race;

    public void PickGender(int gender) => R[DqkRecord.Gender] = (byte)gender;

    /// <summary>The class codes the race may take, in the program's order; with <see cref="RaceLimitCheat"/> on, the other races' too.</summary>
    public IReadOnlyList<int> ClassChoices() => RaceLimitCheat.Classes(R[DqkRecord.Race], Human, Enumerable.Range(0, RaceCount), RaceClasses);

    private int[] RaceClasses(int race) => List(ClassesByRace + 29 * race, 14);

    /// <summary>
    /// The class, and what the page's end gives (0x3C6CA): the race's effects and size, experience, level 1 in each base class, a paladin's cure and effect 8, a ranger's
    /// effect 0x69, a knight's first order (Crown), the thief's skills, to-hit, item classes and saves.
    /// </summary>
    public void PickClass(int code)
    {
        R[DqkRecord.Class] = (byte)code;
        int race = R[DqkRecord.Race];
        R[0xC6] = race is >= 3 and <= 5 ? (byte)1 : (byte)2;
        byte[] effects = race switch { 0 or 1 => [0x5F], 2 => [0x12], 3 or 4 => [0x5E, 0x1A, 0x2F], 5 => [0x5C, 0x5E], _ => [] };
        foreach (byte id in effects)
            EffectHandlers.AddEffect(Character, id, 0, 0xFF, false);
        var classes = BaseClasses(code);
        int xp = classes.Length switch { 1 => Experience1, 2 => Experience2, _ => Experience3 };
        for (int i = 0; i < 4; i++)
            R[0x44 + i] = (byte)(xp >> 8 * i);
        R[DqkRecord.HighestLevel] = 1;
        foreach (int c in classes)
            R[DqkRecord.Levels + c] = 1;
        if (code == 1)
            R[DqkRecord.KnightOrder] = 1;
        if (code == 3)
        {
            R[0x88] = 1;
            EffectHandlers.AddEffect(Character, 8, 0, 0xFF, false);
        }
        if (classes.Contains(4))
            EffectHandlers.AddEffect(Character, 0x69, 0, 0xFF, false);
        _recalc.DqkFirstValues(Character);
    }

    /// <summary>The alignments the class may have (DS:0563; the dwarves have rows of their own), in the program's order.</summary>
    public IReadOnlyList<int> AlignmentChoices()
    {
        int code = R[DqkRecord.Class], own = R[DqkRecord.Race] is 3 or 4 ? code + 17 : code;
        return List(AlignmentsByClass + 21 * own, 9) is { Length: > 0 } list ? list : List(AlignmentsByClass + 21 * code, 9);
    }

    public void PickAlignment(int alignment)
    {
        R[DqkRecord.Alignment] = (byte)alignment;
        if (R[DqkRecord.Levels] != 0 && R[DqkRecord.Race] is 3 or 4)
            PickDeity(6);
    }

    /// <summary>The deities a cleric chooses from after the alignment (0x3DB70): good 1 Paladine, 2 Majere, 3 Kiri-Jolith, 4 Mishakal; neutral 5 Sirrion, 6 Reorx, 7 Shinare. Empty: not asked (no cleric; a dwarf serves Reorx).</summary>
    public IReadOnlyList<int> DeityChoices() => R[DqkRecord.Levels] == 0 || R[DqkRecord.Race] is 3 or 4 ? []
        : R[DqkRecord.Alignment] % 3 == 0 ? [1, 2, 3, 4] : [5, 6, 7];

    /// <summary>The deity and his gifts (0x3DDFF): his special spells known, to-hit one better with Kiri-Jolith, or Reorx for a dwarf.</summary>
    public void PickDeity(int deity)
    {
        R[DqkRecord.Deity] = (byte)deity;
        int[] spells = deity switch { 1 => [57], 2 => [59], 3 => [60], 4 => [61, 62, 63], 5 => [64], 7 => [63], _ => [] };
        foreach (int id in spells)
            DqkRecord.SetKnown(R, id, true);
        if (deity == 3 || (deity == 6 && R[DqkRecord.Race] is 3 or 4))
            R[DqkRecord.ToHit]++;
    }

    /// <summary>0x3C3E5's beginning: a mage's robe by the alignment (good White, neutral Red), and the age: a single class' base and dice and ten years; several classes the base and the dice's
    /// most: the mage's column with a mage and no cleric, the fighter/thief the fighter's, the others the cleric's.</summary>
    private void Age()
    {
        if (R[DqkRecord.Levels + 5] != 0)
            R[DqkRecord.Robe] = R[DqkRecord.Alignment] % 3 == 0 ? (byte)1 : (byte)2;
        int code = R[DqkRecord.Class], race = R[DqkRecord.Race];
        int At(int cls) => StartingAge + race * 0x1C + cls * 4;
        int at = At(RaceLimitCheat.AgeClass(code < 7 ? code : code is 13 or 15 or 16 ? 5 : code == 14 ? 2 : 0, c => Word(At(c))));
        int age = Word(at) + (code < 7 ? PodTraining.Dice(D(at + 3), D(at + 2), _random) + 10 : D(at + 2) * D(at + 3));
        (R[0x52], R[0x53]) = ((byte)age, (byte)(age >> 8));
        _aged = true;
    }

    /// <summary>
    /// The dice (0x3BF50), again for each reroll; the first time the age too. Each ability is the best of six throws of 3d6 + 1 with the race's bonus, then
    /// 0x3B407 (<see cref="Bound"/>). Then the first slots and spells, 200 steel, the hit points of level 1, and training in Create's way until nobody rises.
    /// </summary>
    public void Roll()
    {
        if (!_aged)
            Age();
        for (int c = 0; c < 7; c++)
            if (R[DqkRecord.Levels + c] != 0)
                R[DqkRecord.Levels + c] = 1;
        R[DqkRecord.StrengthPercent] = 0;
        int race = R[DqkRecord.Race];
        for (int s = 0; s < 6; s++)
        {
            int bonus = (race, s) switch { (0 or 1, 3) or (3 or 4, 4) => 1, (0 or 1, 4) or (3 or 4, 5) or (5, 0) => -1, (2 or 5, 3) => 2, _ => 0 };
            byte best = 0;
            for (int n = 0; n < 6; n++)
                best = Math.Max(best, (byte)(PodTraining.Dice(6, 3, _random) + 1 + bonus));
            R[DqkRecord.Abilities + 2 * s + 1] = best;
            Bound(s);
            R[DqkRecord.Abilities + 2 * s] = R[DqkRecord.Abilities + 2 * s + 1];
            if (s == 0)
                R[DqkRecord.StrengthPercentPermanent] = R[DqkRecord.StrengthPercent];
        }
        (R[DqkRecord.Attacks], R[0xB5], R[0xB7], R[0x90]) = (2, 1, 2, 12);
        R.AsSpan(DqkRecord.ClericSlots, 36).Clear();
        _recalc.DqkFirstSlots(Character);
        (R[0x4C], R[0x4D]) = (200, 0);
        (Character.HpMax, Character.HpRolled, Character.Hp) = (0, 0, 0);
        byte classes = (byte)Enumerable.Range(0, 7).Count(c => R[DqkRecord.Levels + c] != 0);
        _training.HitPoints(Character, classes, 0xFF, _random);
        for (int n = 0; n < 1000; n++)
            if (_training.Train(Character, true, _random, _recalc.Class, null).Checked.Out)
                break;
    }

    /// <summary>
    /// 0x3B407: ability <paramref name="s"/> by the age steps DS:04B7, the race's least and most DS:02B8 and the class' least DS:04FD; a knight, fighter, paladin or ranger with Strength 18
    /// rolls the hundredth, cut to the race's most. The program's rule "Wisdom 13 for a cleric with other classes" never applies (0x3B9F0 asks for class 8 or less and 12 or more), as in the program here.
    /// </summary>
    private void Bound(int s)
    {
        int race = R[DqkRecord.Race], gender = R[DqkRecord.Gender], age = R[0x52] | R[0x53] << 8, at = DqkRecord.Abilities + 2 * s + 1;
        bool Over(int step) => Word(AgeSteps + 10 * race + 2 * step - 2) < age; // steps from 1
        int v = R[at];
        v += s switch
        {
            0 => (Over(2) ? 1 : 0) - (Over(3) ? 1 : 0) - (Over(4) ? 2 : 0) - (Over(5) ? 1 : 0),
            1 => (Over(3) ? 1 : 0) + (Over(5) ? 1 : 0),
            2 => (Over(2) ? 0 : -1) + (Over(3) ? 1 : 0) + (Over(4) ? 1 : 0) + (Over(5) ? 1 : 0),
            3 => -(Over(4) ? 2 : 0) - (Over(5) ? 1 : 0),
            4 => -(Over(3) ? 1 : 0) - (Over(4) ? 1 : 0) - (Over(5) ? 1 : 0),
            _ => 0,
        };
        int limits = AbilityLimits + 16 * race, low = s == 0 ? limits + gender : limits + 4 + 2 * s, high = s == 0 ? limits + 2 + gender : low + 1;
        v = Math.Max(Math.Min(Math.Max(v, D(low)), D(high)), D(ClassMinimums + 6 * R[DqkRecord.Class] + s));
        R[at] = (byte)v;
        if (s == 0 && v == 18 && R.AsSpan(DqkRecord.Levels + 1, 4).ContainsAnyExcept((byte)0))
            R[DqkRecord.StrengthPercent] = (byte)Math.Min(_random(100) + 1, D(limits + 4 + gender));
    }

    /// <summary>The name check (0x3BDFF): not empty, not starting with a digit.</summary>
    public static bool NameAccepted(string name) => name.Length > 0 && name[0] is not (>= '0' and <= '9');

    /// <summary>The name, and the icon's first guess (0x3A4C1).</summary>
    public void SetName(string name)
    {
        PodRecordView r = R;
        var n = name.Length > 15 ? name[..15] : name;
        r[0] = (byte)n.Length;
        for (int k = 0; k < 15; k++)
            r[1 + k] = k < n.Length ? (byte)n[k] : (byte)0;
        R[0xC4] = DqkDkkImport.FightIcon(R[DqkRecord.Gender], R[DqkRecord.Race], R[DqkRecord.Class], R[DqkRecord.Alignment]);
    }

    /// <summary>After the icon: the permanent abilities are the current ones; the icon's two bytes 0xC7 and 0xC8.</summary>
    public void Keep()
    {
        for (int s = 0; s < 6; s++)
            R[DqkRecord.Abilities + 2 * s] = R[DqkRecord.Abilities + 2 * s + 1];
        R[DqkRecord.StrengthPercentPermanent] = R[DqkRecord.StrengthPercent];
        R[0xC7] = 2;
        R[0xC8] = 2;
    }

    /// <summary>On the last Yes: the mage's spells and the kit. <paramref name="templates"/>: ITEM.DAT's rows as Pools' 17-byte templates.</summary>
    public void Finish(IReadOnlyList<byte[]> templates)
    {
        MageSpells(R, _ds);
        GiveItems(templates);
    }

    /// <summary>0x3D593: a mage knows every mage spell of level 1, then his robe's for each higher level he has a slot of; with a slot of level 9 every mage spell.</summary>
    public static void MageSpells(byte[] record, byte[] ds)
    {
        bool White = record[DqkRecord.Robe] == 1;
        int[][] spells = White
            ? [[29, 33, 34], [46, 47, 49, 52, 54], [81, 82, 85, 87, 88], [91, 92], [112], [115, 117], [121]]
            : [[30, 31, 32, 34, 35], [45, 47, 48, 50, 51, 55], [83, 84, 85, 87], [92, 118, 119], [111, 113, 114], [117], [123]];
        for (int id = 1; id < 0x7F; id++)
            if (ds[PodRecalc.Spells + 16 * id] == 2
                && ((record[DqkRecord.Levels + 5] != 0 && ds[PodRecalc.Spells + 16 * id + 1] == 1) || record[DqkRecord.MageSlots + 8] != 0))
                DqkRecord.SetKnown(record, id, true);
        for (int level = 0; level < spells.Length; level++)
            if (record[DqkRecord.MageSlots + 1 + level] != 0)
                foreach (int id in spells[level])
                    DqkRecord.SetKnown(record, id, true);
    }

    /// <summary>0x3D9A4: the five items of race and class, each put at the head of the list and identified, forty of the missiles 80, 86 and 91; readied except the spare weapons (82, 83, 84, 86,
    /// 93) and a second one for the weapon hand. A race and class the program never offers (<see cref="RaceLimitCheat"/>) and has no kit for gets the human's.</summary>
    public void GiveItems(IReadOnlyList<byte[]> templates)
    {
        int code = R[DqkRecord.Class];
        int Row(int race) => Kit + 0xAA * race + 10 * code;
        bool Empty(int row) => Enumerable.Range(0, 5).All(i => D(row + 2 * i) == 0);
        int at = Row(R[DqkRecord.Race]);
        if (RaceLimitCheat.Ignored && Empty(at))
            at = Enumerable.Range(0, RaceCount).Reverse().Select(Row).FirstOrDefault(r => !Empty(r), at);
        bool weapon = false;
        for (int i = 0; i < 5; i++)
        {
            byte id = D(at + 2 * i);
            if (id == 0 || id > templates.Count || templates[id - 1][0] == 0xFF)
                continue;
            var item = new byte[EclCharacter.ItemRecordSize];
            templates[id - 1].AsSpan(0, 17).CopyTo(item.AsSpan(PodRecord.ItemType));
            item[0x35] &= 0xF8;
            if (id is 80 or 86 or 91)
                item[0x39] = 40;
            item[0x34] = 0;
            if (id is not (82 or 83 or 84 or 86 or 93))
            {
                bool hand = D(PodRecalc.ItemTable + 16 * item[PodRecord.ItemType]) == 0;
                if (!hand || !weapon)
                    item[0x34] = 1;
                weapon |= hand;
            }
            Character.Items.Insert(0, item);
        }
        _recalc.Stat(Character, 0);
    }
}

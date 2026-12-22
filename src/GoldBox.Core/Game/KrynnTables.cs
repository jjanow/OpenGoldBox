using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Where a Krynn program keeps the tables its record routines read (DS offsets) and how they are laid out (strides, level
/// and spell counts). The routines (<see cref="CokRecalc"/>, <see cref="CokTraining"/>, <see cref="CokCharacterCreation"/>,
/// <see cref="CokCharacterModify"/>) take one; <see cref="Cok"/> is the default. An offset is the constant of the
/// program's own instruction, so index 0 may lie before the table's first used entry. Null: the program has no such read.
/// <para>
/// <see cref="Dkk"/>: each offset read off the paired routine of DKoK v1.10 (named beside it). The rows that are
/// byte-equal in the two programs: class item bits, class bits, dice counts, sides and caps, knight minimums, starting
/// ages, age steps, thief race rows, the cleric's known spells and the Constitution bonus from 3 up.
/// </para>
/// </summary>
public sealed record KrynnTables
{
    public required string Name { get; init; }
    /// <summary>The program's creature record (a new character's).</summary>
    public required CreatureLayout Layout { get; init; }

    // ---- the class recalculation (CoK tpov_00f7, DKoK tpov_00e5) and the stat recalculation (tpov_00e6 / tpov_00cf) ----
    /// <summary>THAC0: + stride x class + level.</summary>
    public required int Thac0 { get; init; }
    public required int Thac0Stride { get; init; }
    /// <summary>The item usability bit of each class.</summary>
    public required int ClassItemBits { get; init; }
    /// <summary>Thief skills: + 8 x level + skill 1..8.</summary>
    public required int ThiefBase { get; init; }
    /// <summary>+ 8 x race + skill.</summary>
    public required int ThiefRace { get; init; }
    /// <summary>+ 5 x Dexterity + skill 1..5.</summary>
    public required int ThiefDex { get; init; }
    /// <summary>Slot gains: + <see cref="RowStride"/> x experience row + <see cref="SlotLevels"/> x level + spell level (from 1).</summary>
    public required int SlotGain { get; init; }
    /// <summary>The ranger's gains: + <see cref="SlotLevels"/> x level + column (druid columns first, then mage).</summary>
    public required int RangerGain { get; init; }
    /// <summary>The ranger's druid columns; the mage's follow up to <see cref="SlotLevels"/>.</summary>
    public required int RangerDruidLevels { get; init; }
    /// <summary>The paladin's cleric gains (levels from 9 on), CoK has none.</summary>
    public int? PaladinGain { get; init; }
    /// <summary>Saves: + stride x class + 5 x level + save 0..4.</summary>
    public required int Saves { get; init; }
    public required int SavesStride { get; init; }
    /// <summary>The knight's row before a class change: + 5 x old level + save.</summary>
    public int? SavesSecond { get; init; }
    /// <summary>The cleric's known spells: + 10 x spell level + 1..10.</summary>
    public required int KnownSpells { get; init; }
    /// <summary>The spell levels <see cref="KnownSpells"/> is walked for.</summary>
    public required int KnownLevels { get; init; }
    /// <summary>The spell table: + 16 x id (class, level, ...).</summary>
    public required int Spells { get; init; }
    /// <summary>The last spell id the ranger's walk of <see cref="Spells"/> takes.</summary>
    public required int LastRangerSpell { get; init; }
    /// <summary>The item type table (the ITEMS file's rows).</summary>
    public required int ItemTable { get; init; }
    /// <summary>Spell levels in a slot list.</summary>
    public required int SlotLevels { get; init; }
    /// <summary>The spell levels the cleric's and the knight's gains are added for.</summary>
    public required int ClericLevels { get; init; }

    // ---- training and knighthood (CoK tpov_00a4, DKoK tpov_0061 / tpov_0092) -----------------------------------------
    /// <summary>The bit of each class in the hall byte.</summary>
    public required int ClassBits { get; init; }
    /// <summary>The level each class's hit dice stop at.</summary>
    public required int DiceCap { get; init; }
    public required int DiceCount { get; init; }
    public required int DiceSides { get; init; }
    /// <summary>The least abilities for the order of the Sword (asked of a Crown knight).</summary>
    public required int CrownMinimums { get; init; }
    /// <summary>The least abilities for the order of the Rose (asked of a Sword knight).</summary>
    public required int SwordMinimums { get; init; }
    /// <summary>The Constitution bonus: + Constitution.</summary>
    public required int ConTable { get; init; }
    /// <summary>Experience: + <see cref="RowStride"/> x row + 4 x level.</summary>
    public required int XpRows { get; init; }
    /// <summary>The bytes of one class row: the experience dwords, then the slot gains.</summary>
    public required int RowStride { get; init; }
    /// <summary>The mage's learn lists: + <see cref="LearnStride"/> x robe row + 10 x spell level + 1..10.</summary>
    public required int LearnRows { get; init; }
    public required int LearnStride { get; init; }
    /// <summary>The spell levels the learn list walks.</summary>
    public required int LearnLevels { get; init; }
    /// <summary>The level limits: + 8 x race + class; CoK has the kender's in code (<see cref="CokTraining.AtRaceLimit"/>).</summary>
    public int? RaceLimits { get; init; }

    // ---- creation (CoK tpov_00a4:06dd, DKoK tpov_0061:05c7) and Modify ------------------------------------------------
    /// <summary>+ 1..6.</summary>
    public required int IconColours { get; init; }
    /// <summary>+ 15 x race: count, class codes.</summary>
    public required int ClassesByRace { get; init; }
    public required int AlignmentsByClass { get; init; }
    /// <summary>+ 32 x race + 4 x class: word base, dice count, sides.</summary>
    public required int StartingAge { get; init; }
    /// <summary>+ 10 x race: words.</summary>
    public required int AgeSteps { get; init; }
    /// <summary>+ 16 x race.</summary>
    public required int AbilityLimits { get; init; }
    /// <summary>+ 6 x class.</summary>
    public required int ClassMinimums { get; init; }
    /// <summary>The new cleric's first spells, + 1..10; DKoK's Create reads none (its class recalculation gives them).</summary>
    public int? ClericSpells { get; init; }
    /// <summary>Pascal strings: races x 16, genders x 7, classes x 27, deities x 12, alignments x 17.</summary>
    public required int RaceNames { get; init; }
    public required int GenderNames { get; init; }
    public required int ClassNames { get; init; }
    public required int DeityNames { get; init; }
    /// <summary>The dwarves' one deity.</summary>
    public required int DwarfDeityName { get; init; }
    public required int AlignmentNames { get; init; }
    /// <summary>The scan codes of the keypad digits 1..9 (Modify's name field).</summary>
    public required int KeypadKeys { get; init; }

    /// <summary>Champions of Krynn v1.2.</summary>
    public static KrynnTables Cok { get; } = new()
    {
        Name = "CoK v1.2", Layout = CreatureLayout.Cok,
        Thac0 = CokRecalc.Thac0, Thac0Stride = 13,
        ClassItemBits = CokRecalc.ClassItemBits,
        ThiefBase = CokRecalc.ThiefBase, ThiefRace = CokRecalc.ThiefRace, ThiefDex = CokRecalc.ThiefDex,
        SlotGain = CokRecalc.SlotGain, RangerGain = CokRecalc.RangerGain, RangerDruidLevels = 3,
        Saves = CokRecalc.Saves, SavesStride = 60, SavesSecond = CokRecalc.SavesSecond,
        KnownSpells = CokRecalc.KnownSpells, KnownLevels = 4,
        Spells = CokRecalc.Spells, LastRangerSpell = 100,
        ItemTable = CokRecalc.ItemTable,
        SlotLevels = 5, ClericLevels = 5,
        ClassBits = CokTraining.ClassBits, DiceCap = CokTraining.DiceCap,
        DiceCount = CokTraining.DiceCount, DiceSides = CokTraining.DiceSides,
        CrownMinimums = CokTraining.CrownMinimums, SwordMinimums = CokTraining.SwordMinimums,
        ConTable = CokTraining.ConTable,
        XpRows = CokTraining.XpRows, RowStride = CokTraining.XpRowStride,
        LearnRows = CokTraining.LearnRows, LearnStride = 40, LearnLevels = 4,
        IconColours = CokCharacterCreation.IconColours, ClassesByRace = CokCharacterCreation.ClassesByRace,
        AlignmentsByClass = CokCharacterCreation.AlignmentsByClass, StartingAge = CokCharacterCreation.StartingAge,
        AgeSteps = CokCharacterCreation.AgeSteps, AbilityLimits = CokCharacterCreation.AbilityLimits,
        ClassMinimums = CokCharacterCreation.ClassMinimums, ClericSpells = CokCharacterCreation.ClericSpells,
        RaceNames = CokCharacterCreation.RaceNames, GenderNames = CokCharacterCreation.GenderNames,
        ClassNames = CokCharacterCreation.ClassNames, DeityNames = CokCharacterCreation.DeityNames,
        DwarfDeityName = CokCharacterCreation.DwarfDeityName, AlignmentNames = CokCharacterCreation.AlignmentNames,
        KeypadKeys = 0x2010,
    };

    /// <summary>Death Knights of Krynn v1.10.</summary>
    public static KrynnTables Dkk { get; } = new()
    {
        Name = "DKoK v1.10", Layout = CreatureLayout.Dkk,
        Thac0 = 0x71F2, Thac0Stride = 19,          // tpov_00e5:050b
        ClassItemBits = 0x728A,                    // :050b
        ThiefBase = 0x72AB, ThiefRace = 0x7343, ThiefDex = 0x734E, // :0b3d
        SlotGain = 0x7673,                         // :0000, :071e
        RangerGain = 0x7B3B, RangerDruidLevels = 4, // :0000
        PaladinGain = 0x7E6B,                      // :0000 (columns 1..4 of row 10; the ranger's is row 6)
        Saves = 0x7F0F, SavesStride = 0x5A,        // :08ff; no second row is read
        KnownSpells = 0x81D9, KnownLevels = 7,     // :0000 (the paladin's walk stops at 4)
        Spells = 0x6A80, LastRangerSpell = 0x72,   // :0000
        ItemTable = 0x9AA6,                        // tpov_00cf:0e46
        SlotLevels = 8, ClericLevels = 7,
        ClassBits = 0x7293,                        // tpov_0061:43b6
        DiceCap = 0x72A4,                          // tpov_0061:25d4, tpov_0092:3193
        DiceCount = 0x0656, DiceSides = 0x065E,    // tpov_0092:3193
        CrownMinimums = 0x05A4, SwordMinimums = 0x05AA, // tpov_0061:4ea4
        ConTable = 0x7626,                         // tpov_0092:310e
        XpRows = 0x7638, RowStride = 0xCC,         // tpov_0061:43b6
        LearnRows = 0x8189, LearnStride = 0x50, LearnLevels = 8, // tpov_00a3, mode 4
        RaceLimits = 0x82D4,                       // tpov_0061:43b6
        IconColours = 0x72AD, ClassesByRace = 0x7423, AlignmentsByClass = 0x7618, StartingAge = 0x748C, // tpov_0061:05c7
        AgeSteps = 0x756C, AbilityLimits = 0x73B3, ClassMinimums = 0x75B2,
        RaceNames = 0x0A93, GenderNames = 0x0C28, ClassNames = 0x08AD, DeityNames = 0x0BAC,
        AlignmentNames = 0x0B13,
        DwarfDeityName = 0x0BAC + 12 * 6,          // row 6 of the deities, as CoK's DS:12A1 is
        KeypadKeys = 0x57C2,                       // tpov_00e9 and tpov_0061:25d4 (DS:5791 + the digit's code)
    };
}

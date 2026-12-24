using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Por;

/// <summary>The manifest names a rules profile the engine does not have.</summary>
public sealed class UnknownRulesProfileException(string name)
    : Exception($"unknown rules profile '{name}' (known: {string.Join(", ", PorRulesProfiles.All.Select(p => p.Name))})")
{
    public string Name { get; } = name;
}

/// <summary>A decoded rules file is missing, names another profile, or does not encode (docs/module-format.md section 12).</summary>
public sealed class RulesTablesException(string message) : FormatException(message);

/// <summary>
/// A rules profile (docs/module-format.md section 5.2): its name and the decoded tables (<c>rules/*.json</c>) it needs. The
/// rule code itself is Core's; the profile only fixes which tables a module must bring.
/// </summary>
/// <param name="SpellCount">Spell ids in the spell table (PoR 67, Curse 100).</param>
public sealed record PorRulesProfile(string Name, IReadOnlyList<string> RequiredFiles, int SpellCount = Core.Game.SpellTable.Count)
{
    /// <summary>Bytes per class in the experience table (PoR 0x38, Curse 0x63).</summary>
    public int ExperienceStride { get; init; } = 0x38;
    /// <summary>The last level decoded from the experience table (PoR 9, Curse 12).</summary>
    public int ExperienceLastLevel { get; init; } = ExperienceDocument.LastLevel;
    /// <summary>THAC0 bytes per class, levels 0.. (PoR 11, Curse 13).</summary>
    public int Thac0Levels { get; init; } = Thac0Table.Levels;
    /// <summary>Bytes per class in the saving-throw table (PoR 0x2D, Curse 0x3C) and the last level decoded (9, 12).</summary>
    public int SaveStride { get; init; } = 0x2D;
    public int SaveLastLevel { get; init; } = SaveTable.LastLevel;
    /// <summary>The last thief level decoded (PoR 9, Curse 12); the race table follows the level table.</summary>
    public int ThiefLastLevel { get; init; } = ThiefLevelTable.LastLevel;
    /// <summary>Where the program reads the combat map's tables (<c>rules/combatMap.json</c> must name these offsets).</summary>
    public CombatMapOffsets CombatMap { get; init; } = CombatMapOffsets.Por13;
    /// <summary>Classes in the experience, THAC0 and saving-throw tables (PoR and Curse 8, SotSB 7: its routines loop
    /// over classes 0..6 and the next table follows class 6's row).</summary>
    public int Classes { get; init; } = 8;
    /// <summary>Rows of the experience table (default <see cref="Classes"/>; CoK 10: its rows are not classes but the
    /// "experience rows" <c>tpov_00e6:371e</c> picks by class, deity, knight order and robe, docs/re/cok-program-tables.md
    /// section 3). The slot-gain tables are the tails of these rows, so their <c>class</c> is the row too.</summary>
    public int ExperienceRows { get => experienceRows ?? Classes; init => experienceRows = value; }
    private readonly int? experienceRows;
    /// <summary>Bytes per race in the race / class list (count, then class ids): PoR to PoD 14, CoK 15.</summary>
    public int CreationRowSize { get; init; } = CreationDocument.RowSize;
    /// <summary>The last race of the thief race table (PoR and Curse 7, SotSB 6: its Dexterity table follows race 6's row).</summary>
    public int ThiefLastRace { get; init; } = ThiefRaceTable.LastRace;
    /// <summary>The last race of the race / class list (<c>rules/creation.json</c>; Curse 7, SotSB 6: its row 7 is
    /// other data). In the game's own race codes.</summary>
    public int CreationLastRace { get; init; } = CreationDocument.LastRace;
    /// <summary>The slot-gain tables' last level and spell levels per level (Curse 12 and 5, SotSB 18 and 7: in both the
    /// tables are the experience rows' bytes that are not levels 2.. longints).</summary>
    public int SlotGainLastLevel { get; init; } = SlotGainTable.LastLevel;
    public int SlotGainSpellLevels { get; init; } = SlotGainTable.SpellLevels;
    /// <summary>The slot tables' first level (Curse and SotSB 2; PoD 1: its tables are whole slot counts per level, not
    /// gains, and level 1's row follows the experience row's level 11).</summary>
    public int SlotGainFirstLevel { get; init; } = SlotGainTable.FirstLevel;
    /// <summary>The first race of the thief race table and of the race / class list (PoR, Curse, SotSB 1; PoD 0: its race
    /// codes start with the elf at 0).</summary>
    public int ThiefFirstRace { get; init; } = ThiefRaceTable.FirstRace;
    public int CreationFirstRace { get; init; } = CreationDocument.FirstRace;
    /// <summary>The turn-undead table's shape (<c>rules/turnUndead.json</c>): base + stride × row + column, rows
    /// 1..<see cref="TurnUndeadLastRow"/>, columns <see cref="TurnUndeadFirstColumn"/>.. (<see cref="TurnUndeadColumns"/>
    /// of them). PoR and Curse: stride 10, rows 1..10, columns 1..10; PoD: stride 11, rows 1..13, columns 0..10.</summary>
    public int TurnUndeadStride { get; init; } = 10;
    public int TurnUndeadLastRow { get; init; } = 10;
    public int TurnUndeadFirstColumn { get; init; } = 1;
    public int TurnUndeadColumns { get; init; } = 10;
    /// <summary>DQK's spell entries are 22 bytes: class, target, save, save type, use and side are words, and the bytes
    /// keep the 16-byte entries' order. False: 16 bytes.</summary>
    public bool WideSpells { get; init; }
    /// <summary>The race / class list's ids are words (DQK), the count stays a byte.</summary>
    public bool CreationWordIds { get; init; }
    /// <summary>The AI step table: base + stride x row + first attempt + n; rows from <see cref="AiFirstRow"/>, six of them.
    /// PoR to DKoK 5, 1 and row 1; DQK 6, 0 (attempt 0 is a real cell) and row 1 (nothing reads her row 0).</summary>
    public int AiStride { get; init; } = 5;
    public int AiFirstAttempt { get; init; } = 1;
    public int AiFirstRow { get; init; } = 1;
    public int AiAttempts => AiStride == 6 ? 6 : 5;
    /// <summary>Classes in the hit dice cap table (DQK 7).</summary>
    public int ClassLevelCount { get; init; } = ClassLevelTable.Classes;
    /// <summary>Rows of the experience increments (default <see cref="Classes"/>).</summary>
    public int IncrementRows { get => incrementRows ?? Classes; init => incrementRows = value; }
    private readonly int? incrementRows;
    /// <summary>Where Curse's program (or Gateway's) has the class table and the item handler's magic-user slot rows
    /// (<c>rules/levelStats.json</c> must name these offsets for <see cref="Cotab.CotabFight"/>).</summary>
    public int ClassLevelsDs { get; init; } = Core.Game.CotabAbilities.ClassLevelsDs;
    public int MageSlotRowsDs { get; init; } = Core.Game.CotabItemHandler.MageSlotRowsDs;
}

public static class PorRulesProfiles
{
    /// <summary>Pool of Radiance DOS v1.3: every decoded table the importer writes.</summary>
    public static PorRulesProfile Por13 { get; } = new("por-1.3",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        TurnUndeadDocument.RelativePath, AiStepsDocument.RelativePath, RandomItemsDocument.RelativePath,
        TempleDocument.RelativePath, CombatMapDocument.RelativePath,
    ]);

    /// <summary>
    /// Curse of the Azure Bonds DOS v1.3: the tables located so far (docs/re/cotab-program-tables.md), with PoR's shapes
    /// where Curse's reader indexes the table as PoR's does; 100 spell ids.
    /// </summary>
    public static PorRulesProfile Cotab13 { get; } = new("cotab-1.3",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        TurnUndeadDocument.RelativePath, AiStepsDocument.RelativePath, RandomItemsDocument.RelativePath,
        CombatMapDocument.RelativePath, CreationDocument.RelativePath,
    ], SpellCount: 100)
    {
        ExperienceStride = 0x63, ExperienceLastLevel = 12, Thac0Levels = 13, SaveStride = 0x3C, SaveLastLevel = 12,
        ThiefLastLevel = 12, CombatMap = CombatMapOffsets.Cotab13,
    };

    /// <summary>Gateway to the Savage Frontier DOS v1.2: Curse's shapes at Gateway's places (docs/re/gtsf-tables.md), with an
    /// experience increment for each of classes 0..6 above level 12.</summary>
    public static PorRulesProfile Gtsf12 { get; } = Cotab13 with
    {
        Name = "gtsf-1.2", CombatMap = CombatMapOffsets.Gtsf12, IncrementRows = GoldBox.Data.Gtsf.GtsfProgram.IncrementRows,
        ClassLevelsDs = GoldBox.Data.Gtsf.GtsfProgram.ClassLevels, MageSlotRowsDs = GoldBox.Data.Gtsf.GtsfProgram.MageSlotRows,
    };

    /// <summary>
    /// Secret of the Silver Blades DOS v1.3: the tables located so far (docs/re/sotsb-program-tables.md): 117 spell ids,
    /// classes 0..6, levels to 18 (experience rows of 0xBB bytes, THAC0 19 bytes per class, saves 0x5A, slot gains 7
    /// spell levels for levels 2..18), thief races 1..6, the race / class list races 1..6 (SotSB's race codes). No
    /// turn-undead table (the game has no turning: section 5).
    /// </summary>
    public static PorRulesProfile Sotsb13 { get; } = new("sotsb-1.3",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        AiStepsDocument.RelativePath, RandomItemsDocument.RelativePath, CreationDocument.RelativePath,
        CombatMapDocument.RelativePath,
    ], SpellCount: 117)
    {
        ExperienceStride = 0xBB, ExperienceLastLevel = 18, Thac0Levels = 19, SaveStride = 0x5A, SaveLastLevel = 18,
        ThiefLastLevel = 18, Classes = 7, ThiefLastRace = 6, CreationLastRace = 6, SlotGainLastLevel = 18,
        SlotGainSpellLevels = 7, CombatMap = CombatMapOffsets.Sotsb13,
    };

    /// <summary>
    /// Pools of Darkness DOS v1.10 (docs/re/pod-program-tables.md): GAME.EXE's data segment, 126 spell ids, classes 0..6,
    /// experience rows of 0x12D bytes tabled to level 11 (levels 12..40: <see cref="ExperienceDocument.Increments"/>),
    /// THAC0 22 bytes per class (levels 0..21), saves 0x69 per class (levels 1..21), thief levels 1..18, thief races and
    /// the race / class list races 0..5 (PoD's codes: 0 elf … 5 human), slot tables of 9 spell levels for levels 1..29
    /// (whole counts). AI steps at DS:08E8; the combat map tables (<see cref="CombatMapOffsets.Pod110"/>). The turn-undead
    /// table (DS:09FB, <c>PodProgram.TurnUndeadBase</c>) and the random items (<c>PodTreasureMaker</c>) are read elsewhere.
    /// </summary>
    public static PorRulesProfile Pod110 { get; } = new("pod-1.10",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        CreationDocument.RelativePath, AiStepsDocument.RelativePath, CombatMapDocument.RelativePath,
    ], SpellCount: 126)
    {
        CombatMap = CombatMapOffsets.Pod110,
        ExperienceStride = 0x12D, ExperienceLastLevel = 11, Thac0Levels = 22, SaveStride = 0x69, SaveLastLevel = 21,
        ThiefLastLevel = 18, Classes = 7, ThiefFirstRace = 0, ThiefLastRace = 5, CreationFirstRace = 0,
        CreationLastRace = 5, SlotGainFirstLevel = 1, SlotGainLastLevel = 29, SlotGainSpellLevels = 9,
        TurnUndeadStride = 11, TurnUndeadLastRow = 13, TurnUndeadFirstColumn = 0, TurnUndeadColumns = 11,
    };

    /// <summary>
    /// Champions of Krynn DOS v1.2 (docs/re/cok-program-tables.md): Curse's shapes (experience rows of 0x63 bytes to level
    /// 12, THAC0 13 bytes per class, saves 0x3C to level 12, thief levels 1..12) with CoK's own: 107 spell ids, ten
    /// experience rows (by class, deity, knight order and robe; the slot gains are their tails, levels 2..12 × 5),
    /// classes 0..7 in the THAC0 and saves tables, thief races and the race / class list races 0..6 (CoK's codes:
    /// 0 Silvanesti elf … 6 human), the list's rows 15 bytes. The combat map at <see cref="GoldBox.Data.Cok.CokFightTables.CombatMap12"/>
    /// and the turn-undead table DS:0444 (13 bytes a row, rows 1..12, columns 0..12; <see cref="GoldBox.Data.Cok.CokFightTables"/>, s219).
    /// </summary>
    public static PorRulesProfile Cok12 { get; } = new("cok-1.2",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        AiStepsDocument.RelativePath, RandomItemsDocument.RelativePath, CreationDocument.RelativePath,
        TurnUndeadDocument.RelativePath, CombatMapDocument.RelativePath,
    ], SpellCount: 107)
    {
        ExperienceStride = 0x63, ExperienceLastLevel = 12, ExperienceRows = 10, Thac0Levels = 13, SaveStride = 0x3C,
        SaveLastLevel = 12, ThiefLastLevel = 12, Classes = 8, ThiefFirstRace = 0, ThiefLastRace = 6, CreationFirstRace = 0,
        CreationLastRace = 6, CreationRowSize = 15, CombatMap = GoldBox.Data.Cok.CokFightTables.CombatMap12,
        TurnUndeadStride = GoldBox.Data.Cok.CokFightTables.TurnUndeadStride, TurnUndeadLastRow = GoldBox.Data.Cok.CokFightTables.TurnUndeadLastRow,
        TurnUndeadFirstColumn = 0, TurnUndeadColumns = GoldBox.Data.Cok.CokFightTables.TurnUndeadColumns,
    };

    /// <summary>
    /// Death Knights of Krynn DOS v1.10 (docs/re/dkk-program-tables.md section 3): CoK's shapes taken to level 18 and 8 spell
    /// levels, with an eleventh experience row (the paladin); 114 spell ids; the turning table in PoD's shape. No random items:
    /// the program has no maker.
    /// </summary>
    public static PorRulesProfile Dkk110 { get; } = new("dkk-1.10",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        AiStepsDocument.RelativePath, CreationDocument.RelativePath, TurnUndeadDocument.RelativePath,
        CombatMapDocument.RelativePath,
    ], SpellCount: 114)
    {
        ExperienceStride = 0xCC, ExperienceLastLevel = 18, ExperienceRows = 11, Thac0Levels = 19, SaveStride = 0x5A,
        SaveLastLevel = 18, ThiefLastLevel = 18, Classes = 8, ThiefFirstRace = 0, ThiefLastRace = 6, CreationFirstRace = 0,
        CreationLastRace = 6, CreationRowSize = 15, SlotGainLastLevel = 18, SlotGainSpellLevels = 8,
        CombatMap = GoldBox.Data.Dkk.DkkFightTables.CombatMap110,
        TurnUndeadStride = GoldBox.Data.Dkk.DkkFightTables.TurnUndeadStride, TurnUndeadLastRow = GoldBox.Data.Dkk.DkkFightTables.TurnUndeadLastRow,
        TurnUndeadFirstColumn = 0, TurnUndeadColumns = GoldBox.Data.Dkk.DkkFightTables.TurnUndeadColumns,
    };

    /// <summary>
    /// The Dark Queen of Krynn DOS v1.1 (docs/re/dqk-program-tables.md): 140 spell ids of 22 bytes (127 names), seven classes (the knight
    /// is 1, no druid), DKoK's eleven experience rows to level 18 with increments past it, whole slot counts for levels
    /// 1..29 x 9 spell levels, THAC0 and saves to level 21.
    /// </summary>
    public static PorRulesProfile Dqk11 { get; } = new("dqk-1.1",
    [
        SpellsDocument.RelativePath, ExperienceDocument.RelativePath, LevelStatsDocument.RelativePath,
        AiStepsDocument.RelativePath, CreationDocument.RelativePath, TurnUndeadDocument.RelativePath,
        CombatMapDocument.RelativePath,
    ], SpellCount: GoldBox.Data.Dqk.DqkProgram.SpellTableCount)
    {
        WideSpells = true, ExperienceStride = 0x4C, ExperienceLastLevel = 18, ExperienceRows = 11, IncrementRows = 11,
        Thac0Levels = 22, SaveStride = 0x6E, SaveLastLevel = 21, ThiefLastLevel = 18, Classes = 7, ClassLevelCount = 7,
        ThiefFirstRace = 0, ThiefLastRace = 6, CreationFirstRace = 0, CreationLastRace = 6, CreationRowSize = 29,
        CreationWordIds = true, SlotGainFirstLevel = 1, SlotGainLastLevel = 29, SlotGainSpellLevels = 9,
        CombatMap = GoldBox.Data.Dqk.DqkProgram.CombatMap11, TurnUndeadStride = 11, TurnUndeadLastRow = 13,
        TurnUndeadFirstColumn = 0, TurnUndeadColumns = 11, AiStride = 6, AiFirstAttempt = 0, AiFirstRow = 1,
    };

    public static IReadOnlyList<PorRulesProfile> All { get; } = [Por13, Cotab13, Gtsf12, Sotsb13, Pod110, Cok12, Dkk110, Dqk11];

    /// <summary>The profile <paramref name="name"/> names; null = <c>por-1.3</c> (as a module with no <c>vm</c>; whether module format 1.0 requires the name is backlog step 11).</summary>
    /// <exception cref="UnknownRulesProfileException">No such profile.</exception>
    public static PorRulesProfile ForRules(string? name) =>
        name is null ? Por13 : All.FirstOrDefault(p => p.Name == name) ?? throw new UnknownRulesProfileException(name);
}

/// <summary>The decoded rules files of a module (each null when absent).</summary>
public sealed record PorRulesSet
{
    public SpellsDocument? Spells { get; init; }
    public ExperienceDocument? Experience { get; init; }
    public LevelStatsDocument? LevelStats { get; init; }
    public TurnUndeadDocument? TurnUndead { get; init; }
    public AiStepsDocument? AiSteps { get; init; }
    public RandomItemsDocument? RandomItems { get; init; }
    public TempleDocument? Temple { get; init; }
    public CombatMapDocument? CombatMap { get; init; }
    /// <summary>Curse's <c>rules/creation.json</c> (no file of PoR's: its creation tables stay in <c>program.json</c>).</summary>
    public CreationDocument? Creation { get; init; }

    /// <summary>The files present, by module path.</summary>
    public IEnumerable<(string Path, IRulesDocument Doc)> Present()
    {
        foreach (var (p, d) in new (string, IRulesDocument?)[]
                 {
                     (SpellsDocument.RelativePath, Spells), (ExperienceDocument.RelativePath, Experience),
                     (LevelStatsDocument.RelativePath, LevelStats), (TurnUndeadDocument.RelativePath, TurnUndead),
                     (AiStepsDocument.RelativePath, AiSteps), (RandomItemsDocument.RelativePath, RandomItems),
                     (TempleDocument.RelativePath, Temple), (CombatMapDocument.RelativePath, CombatMap),
                     (CreationDocument.RelativePath, Creation),
                 })
            if (d is not null)
                yield return (p, d);
    }

    public bool IsEmpty => !Present().Any();
}

/// <summary>
/// The decoded rules tables (docs/module-format.md section 12): decode them from the program's data segment (the importer),
/// encode them back to their bytes (lossless: a file's fields give the bytes it was decoded from), and lay them over
/// <c>rules/program.json</c>'s data segment so the engine's readers (<see cref="PorDsTables"/>, Core's table classes)
/// read the decoded values, including where the program reads past a table's end. Each file owns the cells it names;
/// no two files own the same byte (checked when they are applied).
/// </summary>
public static class PorRulesTables
{
    /// <summary>Module path → document type of every decoded rules file PoR's importer writes (Curse's own
    /// <c>rules/creation.json</c> is not among them: <see cref="PorRulesSet.Creation"/>).</summary>
    public static readonly IReadOnlyList<(string Path, Type Type)> Files =
    [
        (SpellsDocument.RelativePath, typeof(SpellsDocument)),
        (ExperienceDocument.RelativePath, typeof(ExperienceDocument)),
        (LevelStatsDocument.RelativePath, typeof(LevelStatsDocument)),
        (TurnUndeadDocument.RelativePath, typeof(TurnUndeadDocument)),
        (AiStepsDocument.RelativePath, typeof(AiStepsDocument)),
        (RandomItemsDocument.RelativePath, typeof(RandomItemsDocument)),
        (TempleDocument.RelativePath, typeof(TempleDocument)),
        (CombatMapDocument.RelativePath, typeof(CombatMapDocument)),
    ];

    private static readonly SourceRef StartExe = new() { Container = "START.EXE" };

    // ---- decode ------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Every table of <paramref name="profile"/> decoded from the data segment, or null when one of them cannot be (an
    /// offset not found, the combat tables not v1.3, a cell past the data segment): a module gets all of them or none.
    /// </summary>
    public static PorRulesSet? Decode(byte[] ds, PorProgramOffsets o, string profile = "por-1.3")
    {
        if (o.Spells is not { } sp || o.Experience is not { } xp || o.LevelStats is not { } ls || o.TurnUndead is not { } tu
            || o.AiSteps is not { } ai || o.RandomItems is not { } ri || o.TempleNames is not { } tn)
            return null;
        try
        {
            PorCombatTables.Load(ds);
            var set = new PorRulesSet
            {
                Spells = DecodeSpells(ds, sp, profile),
                Experience = DecodeExperience(ds, xp, profile),
                LevelStats = DecodeLevelStats(ds, ls, profile),
                TurnUndead = DecodeTurnUndead(ds, tu, profile),
                AiSteps = DecodeAiSteps(ds, ai, profile),
                RandomItems = DecodeRandomItems(ds, ri, profile),
                Temple = DecodeTemple(ds, tn, profile),
                CombatMap = DecodeCombatMap(ds, profile),
            };
            return set;
        }
        catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static int U8(byte[] ds, int off) => ds[off];
    private static int S8(byte[] ds, int off) => (sbyte)ds[off];
    private static int[] U8s(byte[] ds, int off, int n) => [.. Enumerable.Range(0, n).Select(i => (int)ds[off + i])];
    private static int[] S8s(byte[] ds, int off, int n) => [.. Enumerable.Range(0, n).Select(i => (int)(sbyte)ds[off + i])];
    private static int U16(byte[] ds, int off) => BinaryPrimitives.ReadUInt16LittleEndian(ds.AsSpan(off));

    public static SpellsDocument DecodeSpells(byte[] ds, int b, string profile) => new()
    {
        Profile = profile,
        DsOffset = b,
        Spells = [.. Enumerable.Range(1, PorRulesProfiles.ForRules(profile).SpellCount).Select(id =>
        {
            var e = SpellCells(ds, b, id, PorRulesProfiles.ForRules(profile).WideSpells);
            return new SpellEntry
            {
                Id = id, CastClass = e[0], Level = e[1], RangeFixed = e[2], RangePerLevel = e[3], DurationFixed = e[4],
                DurationPerLevel = e[5], Area = e[6], Target = e[7], Save = e[8], SaveType = e[9], Effect = e[10],
                WhenCast = e[11], CastTime = e[12], AiPriority = e[13], Offensive = e[14], AiRadius = e[15],
            };
        })],
        Source = StartExe,
    };

    /// <summary>The 16 values of a spell entry in the 16-byte entries' order; <paramref name="wide"/>: DQK's 22 bytes.</summary>
    private static int[] SpellCells(byte[] ds, int b, int id, bool wide)
    {
        if (!wide)
            return U8s(ds, b + 16 * id, 16);
        int at = b + 22 * id;
        return
        [
            U16(ds, at), ds[at + 2], ds[at + 3], ds[at + 4], ds[at + 5], ds[at + 6], ds[at + 7], U16(ds, at + 8), U16(ds, at + 10),
            U16(ds, at + 12), ds[at + 14], U16(ds, at + 15), ds[at + 17], ds[at + 18], U16(ds, at + 19), ds[at + 21],
        ];
    }

    public static ExperienceDocument DecodeExperience(byte[] ds, int b, string profile) => DecodeExperience(ds, b, PorRulesProfiles.ForRules(profile));

    private static ExperienceDocument DecodeExperience(byte[] ds, int b, PorRulesProfile shape) => new()
    {
        Profile = shape.Name,
        DsOffset = b,
        Classes = [.. Enumerable.Range(0, shape.ExperienceRows).Select(c => new ExperienceClass
        {
            Class = c,
            Levels = [.. Span(ExperienceDocument.FirstLevel, shape.ExperienceLastLevel)
                .Select(l => BinaryPrimitives.ReadInt32LittleEndian(ds.AsSpan(b + shape.ExperienceStride * c + 4 * l)))],
        })],
        Source = StartExe,
    };

    private static ThiefSkills Skills(int[] s) => new()
    {
        PickPockets = s[0], OpenLocks = s[1], FindTraps = s[2], MoveSilently = s[3], HideInShadows = s[4],
        HearNoise = s[5], ClimbWalls = s[6], ReadLanguages = s[7],
    };

    private static int[] Skills(ThiefSkills s) =>
        [s.PickPockets, s.OpenLocks, s.FindTraps, s.MoveSilently, s.HideInShadows, s.HearNoise, s.ClimbWalls, s.ReadLanguages];

    private static IEnumerable<int> Span(int first, int last) => Enumerable.Range(first, last - first + 1);

    private static SpellSlotTable Slots(byte[] ds, int b) => new()
    {
        DsOffset = b,
        Levels = [.. Span(SpellSlotTable.FirstLevel, SpellSlotTable.LastLevel)
            .Select(l => new SpellSlotLevel { Level = l, Slots = U8s(ds, b + 3 * l + 1, 3) })],
    };

    public static LevelStatsDocument DecodeLevelStats(byte[] ds, LevelStatsOffsets o, string profile) =>
        DecodeLevelStats(ds, o.Thac0, o.ClericSlots, o.MageSlots, o.Saves, o.ThiefBase, o.ThiefRace, o.ThiefDex, profile);

    /// <summary>
    /// The level-stats tables at the given DS offsets, in <paramref name="profile"/>'s dimensions. A game whose spell-slot
    /// tables are not PoR's (Curse) passes null for them and the document has none.
    /// </summary>
    public static LevelStatsDocument DecodeLevelStats(byte[] ds, int thac0, int? clericSlots, int? mageSlots, int saves,
        int thiefBase, int thiefRace, int thiefDex, string profile, int? classLevels = null,
        IReadOnlyList<(int Class, int DsOffset)>? slotGains = null,
        (int Offset, int Length)? mageSlotRows = null)
    {
        var shape = PorRulesProfiles.ForRules(profile);
        var o = (Thac0: thac0, Saves: saves, ThiefBase: thiefBase, ThiefRace: thiefRace, ThiefDex: thiefDex);
        return new LevelStatsDocument
        {
        Profile = profile,
        Thac0 = new Thac0Table
        {
            DsOffset = o.Thac0,
            Classes = [.. Enumerable.Range(0, shape.Classes).Select(c => new Thac0Class
                { Class = c, Levels = U8s(ds, o.Thac0 + shape.Thac0Levels * c, shape.Thac0Levels) })],
        },
        ClericSlots = clericSlots is { } cs ? Slots(ds, cs) : null,
        MageSlots = mageSlots is { } ms ? Slots(ds, ms) : null,
        Saves = new SaveTable
        {
            DsOffset = o.Saves,
            Classes = [.. Enumerable.Range(0, shape.Classes).Select(c => new SaveClass
            {
                Class = c,
                Levels = [.. Span(SaveTable.FirstLevel, shape.SaveLastLevel).Select(l =>
                {
                    var s = U8s(ds, o.Saves + shape.SaveStride * c + 5 * l, 5);
                    return new SaveLevel
                        { Level = l, Paralyzation = s[0], Petrification = s[1], RodStaffWand = s[2], Breath = s[3], Spell = s[4] };
                })],
            })],
        },
        ThiefBase = new ThiefLevelTable
        {
            DsOffset = o.ThiefBase,
            Levels = [.. Span(ThiefLevelTable.FirstLevel, shape.ThiefLastLevel)
                .Select(l => new ThiefLevel { Level = l, Skills = Skills(U8s(ds, o.ThiefBase + 8 * l + 1, 8)) })],
        },
        ThiefRace = new ThiefRaceTable
        {
            DsOffset = o.ThiefRace,
            Races = [.. Span(shape.ThiefFirstRace, shape.ThiefLastRace)
                .Select(r => new ThiefRace { Race = r, Skills = Skills(S8s(ds, o.ThiefRace + 8 * r + 1, 8)) })],
        },
        ThiefDex = new ThiefDexTable
        {
            DsOffset = o.ThiefDex,
            Dexterity = [.. Span(ThiefDexTable.FirstDexterity, ThiefDexTable.LastDexterity).Select(d =>
            {
                var s = S8s(ds, o.ThiefDex + 5 * d + 1, 5);
                return new ThiefDex
                    { Dexterity = d, PickPockets = s[0], OpenLocks = s[1], FindTraps = s[2], MoveSilently = s[3], HideInShadows = s[4] };
            })],
        },
        ClassLevels = classLevels is { } cl
            ? new ClassLevelTable { DsOffset = cl, Levels = U8s(ds, cl, shape.ClassLevelCount) } : null,
        SlotGains = slotGains?.Select(t => new SlotGainTable
        {
            Class = t.Class,
            DsOffset = t.DsOffset,
            Levels = [.. Span(shape.SlotGainFirstLevel, shape.SlotGainLastLevel).Select(l => new SlotGainLevel
                { Level = l, Gains = U8s(ds, t.DsOffset + shape.SlotGainSpellLevels * l + 1, shape.SlotGainSpellLevels) })],
        }).ToList(),
        MageSlotRows = mageSlotRows is { } mr
            ? new SlotRowsTable { DsOffset = mr.Offset, Bytes = U8s(ds, mr.Offset, mr.Length) } : null,
        Source = StartExe,
        };
    }

    /// <summary>The race / class list at <paramref name="b"/> (race × the profile's row size, 14 or CoK's 15: count,
    /// ids), races first..last of the profile (Curse 1..7, SotSB 1..6, CoK 0..6), in the game's race codes.</summary>
    /// <exception cref="FormatException">A row's count does not fit its row.</exception>
    public static CreationDocument DecodeCreation(byte[] ds, int b, string profile)
    {
        var shape = PorRulesProfiles.ForRules(profile);
        int size = shape.CreationRowSize;
        return new()
        {
        Profile = profile,
        ClassesByRace = new ClassesByRaceTable
        {
            DsOffset = b,
            Races = [.. Span(shape.CreationFirstRace, shape.CreationLastRace).Select(r =>
            {
                int at = b + size * r, n = ds[at];
                if (shape.CreationWordIds)
                {
                    if (2 * n >= size)
                        throw new FormatException($"race {r}: {n} classes");
                    var cells = Enumerable.Range(0, (size - 1) / 2).Select(i => U16(ds, at + 1 + 2 * i)).ToArray();
                    return new RaceClasses { Race = r, Classes = cells[..n], Padding = cells[n..].Any(v => v != 0) ? cells[n..] : null };
                }
                if (n >= size)
                    throw new FormatException($"race {r}: {n} classes");
                var pad = U8s(ds, at + 1 + n, size - 1 - n);
                return new RaceClasses { Race = r, Classes = U8s(ds, at + 1, n), Padding = pad.Any(v => v != 0) ? pad : null };
            })],
        },
        Source = StartExe,
        };
    }

    public static TurnUndeadDocument DecodeTurnUndead(byte[] ds, int b, string profile)
    {
        var shape = PorRulesProfiles.ForRules(profile);
        return new()
        {
            Profile = profile,
            DsOffset = b,
            Rows = [.. Span(1, shape.TurnUndeadLastRow).Select(r => new TurnUndeadRow
            {
                Row = r,
                Columns = S8s(ds, b + shape.TurnUndeadStride * r + shape.TurnUndeadFirstColumn, shape.TurnUndeadColumns),
            })],
            Source = StartExe,
        };
    }

    public static AiStepsDocument DecodeAiSteps(byte[] ds, int b, string profile)
    {
        var shape = PorRulesProfiles.ForRules(profile);
        return new()
        {
            Profile = profile,
            DsOffset = b,
            Rows = [.. Enumerable.Range(shape.AiFirstRow, 6).Select(r => new AiStepRow
                { Row = r, Attempts = U8s(ds, b + shape.AiStride * r + shape.AiFirstAttempt, shape.AiAttempts) })],
            Source = StartExe,
        };
    }

    public static RandomItemsDocument DecodeRandomItems(byte[] ds, int b, string profile) => new()
    {
        Profile = profile,
        DsOffset = b,
        Items = [.. Enumerable.Range(0, RandomItemsDocument.Entries).Select(k =>
        {
            int n = 1 + 8 * k;
            int W(int f) => U16(ds, b + 2 * (n + f));
            return new RandomItemEntry
            {
                Magic = n, Word3 = W(0), Word2 = W(1), Word1 = W(2), Weight = W(3), Value = W(4), Props = [W(5), W(6), W(7)],
            };
        })],
        Source = StartExe,
    };

    public static TempleDocument DecodeTemple(byte[] ds, int b, string profile) => new()
    {
        Profile = profile,
        DsOffset = b,
        Heals = [.. Span(1, TempleDocument.Count).Select(k =>
        {
            int at = b + TempleDocument.SlotSize * k;
            int len = ds[at];
            if (len > TempleDocument.SlotSize - 1)
                throw new FormatException($"temple name {k}: length {len}");
            var pad = ds.AsSpan(at + 1 + len, TempleDocument.SlotSize - 1 - len);
            return new TempleEntry
            {
                Index = k,
                Name = System.Text.Encoding.Latin1.GetString(ds, at + 1, len),
                Padding = pad.ContainsAnyExcept((byte)0) ? pad.ToArray() : null,
            };
        })],
        Source = StartExe,
    };

    private static ByteGrid Grid(byte[] ds, int off, int rows, int cols, bool signed) => new()
    {
        DsOffset = off,
        Signed = signed,
        Rows = [.. Enumerable.Range(0, rows).Select(r => signed ? S8s(ds, off + cols * r, cols) : U8s(ds, off + cols * r, cols))],
    };

    /// <summary>The combat map's tables at the offsets of <paramref name="profile"/> (<see cref="PorRulesProfile.CombatMap"/>).</summary>
    public static CombatMapDocument DecodeCombatMap(byte[] ds, string profile)
    {
        var at = PorRulesProfiles.ForRules(profile).CombatMap;
        return new()
        {
            Profile = profile,
            Terrain = new TerrainTable
            {
                DsOffset = at.Terrain,
                Entries = [.. Enumerable.Range(0, at.TerrainCount).Select(t =>
                {
                    var e = U8s(ds, at.Terrain + 4 * t, 4);
                    return new TerrainEntry { Terrain = t, MoveCost = e[0], SightHeight = e[1], BlockingHeight = e[2], Tile = e[3] };
                })],
            },
            IconCells = new IconCellTable
            {
                DsOffset = at.IconDelta,
                Sizes = [.. Span(IconCellTable.FirstSize, IconCellTable.LastSize).Select(s => new IconSize
                {
                    Size = s,
                    Cells = [.. Enumerable.Range(0, at.IconCells).Select(c => new CellDelta
                    {
                        Dx = S8(ds, at.IconDelta + 2 * at.IconCells * s + 2 * c),
                        Dy = S8(ds, at.IconDelta + 2 * at.IconCells * s + 2 * c + 1),
                    })],
                })],
            },
            Placement = new PlacementTables
            {
                RingDirection = Grid(ds, at.RingDir, 4, 4, false),
                RingStart = Grid(ds, at.RingStart, 4, 4, false),
                QuadDirection = Grid(ds, at.QuadDir, 1, 4, false),
                StartQuadX = Grid(ds, at.StartQuadX, 2, 4, true),
                StartQuadY = Grid(ds, at.StartQuadY, 2, 4, true),
                RowBand = Grid(ds, at.RowBand, 5, 12, true),
            },
            FeatureSteps = at.FeatureSteps is { } fs ? Grid(ds, fs, 2, 4, true) : null,
            WildernessClasses = at.WildClass is { } wc ? Grid(ds, wc, 1, Core.Game.CombatTables.WildClassCount, false) : null,
            Source = StartExe,
        };
    }

    // ---- encode ------------------------------------------------------------------------------------------------------

    /// <summary>The bytes a decoded file stands for, by DS offset (the cells it owns).</summary>
    public static SortedDictionary<int, byte> Encode(IRulesDocument doc)
    {
        var w = new Cells(doc switch
        {
            SpellsDocument => SpellsDocument.RelativePath,
            ExperienceDocument => ExperienceDocument.RelativePath,
            LevelStatsDocument => LevelStatsDocument.RelativePath,
            TurnUndeadDocument => TurnUndeadDocument.RelativePath,
            AiStepsDocument => AiStepsDocument.RelativePath,
            RandomItemsDocument => RandomItemsDocument.RelativePath,
            TempleDocument => TempleDocument.RelativePath,
            CombatMapDocument => CombatMapDocument.RelativePath,
            CreationDocument => CreationDocument.RelativePath,
            _ => throw new ArgumentException($"not a rules document: {doc.GetType().Name}", nameof(doc)),
        });
        switch (doc)
        {
            case SpellsDocument s:
                int spellCount = PorRulesProfiles.ForRules(s.Profile).SpellCount;
                w.Count("spells", s.Spells.Count, spellCount);
                foreach (var e in s.Spells)
                {
                    w.Range("spell id", e.Id, 1, spellCount);
                    if (PorRulesProfiles.ForRules(s.Profile).WideSpells)
                    {
                        int at = s.DsOffset + 22 * e.Id;
                        w.U16(at, e.CastClass);
                        w.U8s(at + 2, [e.Level, e.RangeFixed, e.RangePerLevel, e.DurationFixed, e.DurationPerLevel, e.Area], $"spell {e.Id}");
                        w.U16(at + 8, e.Target);
                        w.U16(at + 10, e.Save);
                        w.U16(at + 12, e.SaveType);
                        w.U8s(at + 14, [e.Effect], $"spell {e.Id}");
                        w.U16(at + 15, e.WhenCast);
                        w.U8s(at + 17, [e.CastTime, e.AiPriority], $"spell {e.Id}");
                        w.U16(at + 19, e.Offensive);
                        w.U8s(at + 21, [e.AiRadius], $"spell {e.Id}");
                        continue;
                    }
                    w.U8s(s.DsOffset + 16 * e.Id, [e.CastClass, e.Level, e.RangeFixed, e.RangePerLevel, e.DurationFixed,
                        e.DurationPerLevel, e.Area, e.Target, e.Save, e.SaveType, e.Effect, e.WhenCast, e.CastTime,
                        e.AiPriority, e.Offensive, e.AiRadius], $"spell {e.Id}");
                }
                break;
            case ExperienceDocument x:
                var xs = PorRulesProfiles.ForRules(x.Profile);
                w.Count("classes", x.Classes.Count, xs.ExperienceRows);
                foreach (var c in x.Classes)
                {
                    w.Range("class", c.Class, 0, xs.ExperienceRows - 1);
                    w.Count($"class {c.Class} levels", c.Levels.Length, xs.ExperienceLastLevel - ExperienceDocument.FirstLevel + 1);
                    for (int i = 0; i < c.Levels.Length; i++)
                        w.I32(x.DsOffset + xs.ExperienceStride * c.Class + 4 * (ExperienceDocument.FirstLevel + i), c.Levels[i]);
                }
                if (x.Increments is { } inc)
                {
                    w.Count("increments", inc.PerLevel.Length, xs.IncrementRows);
                    for (int c = 0; c < inc.PerLevel.Length; c++)
                        w.I32(inc.DsOffset + 4 * c, inc.PerLevel[c]);
                }
                break;
            case LevelStatsDocument l:
                EncodeLevelStats(w, l);
                break;
            case TurnUndeadDocument t:
                var tu = PorRulesProfiles.ForRules(t.Profile);
                w.Count("rows", t.Rows.Count, tu.TurnUndeadLastRow);
                foreach (var r in t.Rows)
                {
                    w.Range("row", r.Row, 1, tu.TurnUndeadLastRow);
                    w.Count($"row {r.Row} columns", r.Columns.Length, tu.TurnUndeadColumns);
                    w.S8s(t.DsOffset + tu.TurnUndeadStride * r.Row + tu.TurnUndeadFirstColumn, r.Columns, $"row {r.Row}");
                }
                break;
            case AiStepsDocument a:
                var ai = PorRulesProfiles.ForRules(a.Profile);
                w.Count("rows", a.Rows.Count, 6);
                foreach (var r in a.Rows)
                {
                    w.Range("row", r.Row, ai.AiFirstRow, ai.AiFirstRow + 5);
                    w.Count($"row {r.Row} attempts", r.Attempts.Length, ai.AiAttempts);
                    w.U8s(a.DsOffset + ai.AiStride * r.Row + ai.AiFirstAttempt, r.Attempts, $"row {r.Row}");
                }
                break;
            case RandomItemsDocument ri:
                w.Count("items", ri.Items.Count, RandomItemsDocument.Entries);
                foreach (var e in ri.Items)
                {
                    if (e.Magic < 1 || (e.Magic - 1) % 8 != 0 || (e.Magic - 1) / 8 >= RandomItemsDocument.Entries)
                        throw w.Error($"magic {e.Magic} is not 1 + 8k with k < {RandomItemsDocument.Entries}");
                    w.Count($"item {e.Magic} props", e.Props.Length, 3);
                    int[] words = [e.Word3, e.Word2, e.Word1, e.Weight, e.Value, .. e.Props];
                    for (int f = 0; f < words.Length; f++)
                        w.U16(ri.DsOffset + 2 * (e.Magic + f), words[f]);
                }
                if (ri is { ScrollSpellsDsOffset: { } so, ScrollSpells: { } ss })
                    w.U8s(so, ss, "scroll spells");
                break;
            case CreationDocument cr:
                int lastRace = PorRulesProfiles.ForRules(cr.Profile).CreationLastRace;
                int firstRace = PorRulesProfiles.ForRules(cr.Profile).CreationFirstRace;
                int rowSize = PorRulesProfiles.ForRules(cr.Profile).CreationRowSize;
                w.Count("races", cr.ClassesByRace.Races.Count, lastRace - firstRace + 1);
                foreach (var r in cr.ClassesByRace.Races)
                {
                    w.Range("race", r.Race, firstRace, lastRace);
                    if (PorRulesProfiles.ForRules(cr.Profile).CreationWordIds)
                    {
                        int row = cr.ClassesByRace.DsOffset + rowSize * r.Race, cells = (rowSize - 1) / 2;
                        int[] ids = [.. r.Classes, .. r.Padding ?? new int[Math.Max(0, cells - r.Classes.Length)]];
                        w.Count($"race {r.Race} classes and padding", ids.Length, cells);
                        w.Put(row, (byte)r.Classes.Length);
                        for (int i = 0; i < ids.Length; i++)
                            w.U16(row + 1 + 2 * i, ids[i]);
                        continue;
                    }
                    int room = rowSize - 1 - r.Classes.Length;
                    if (room < 0 || r.Padding is { } rp && rp.Length != room)
                        throw w.Error($"race {r.Race}: {r.Classes.Length} classes and {r.Padding?.Length ?? 0} padding bytes do not fill {rowSize - 1}");
                    int at = cr.ClassesByRace.DsOffset + rowSize * r.Race;
                    w.Put(at, (byte)r.Classes.Length);
                    w.U8s(at + 1, r.Classes, $"race {r.Race} classes");
                    w.U8s(at + 1 + r.Classes.Length, r.Padding ?? new int[room], $"race {r.Race} padding");
                }
                break;
            case TempleDocument t:
                w.Count("heals", t.Heals.Count, TempleDocument.Count);
                foreach (var h in t.Heals)
                {
                    w.Range("heal index", h.Index, 1, TempleDocument.Count);
                    var name = System.Text.Encoding.Latin1.GetBytes(h.Name);
                    int room = TempleDocument.SlotSize - 1;
                    if (name.Length > room)
                        throw w.Error($"heal {h.Index}: name longer than {room}");
                    var pad = h.Padding ?? new byte[room - name.Length];
                    if (name.Length + pad.Length != room)
                        throw w.Error($"heal {h.Index}: name + padding is {name.Length + pad.Length} bytes, not {room}");
                    int at = t.DsOffset + TempleDocument.SlotSize * h.Index;
                    w.Put(at, (byte)name.Length);
                    for (int i = 0; i < name.Length; i++)
                        w.Put(at + 1 + i, name[i]);
                    for (int i = 0; i < pad.Length; i++)
                        w.Put(at + 1 + name.Length + i, pad[i]);
                }
                break;
            case CombatMapDocument m:
                EncodeCombatMap(w, m);
                break;
        }
        return w.Bytes;
    }

    private static void EncodeLevelStats(Cells w, LevelStatsDocument l)
    {
        var shape = PorRulesProfiles.ForRules(l.Profile);
        w.Count("thac0 classes", l.Thac0.Classes.Count, shape.Classes);
        foreach (var c in l.Thac0.Classes)
        {
            w.Range("thac0 class", c.Class, 0, shape.Classes - 1);
            w.Count($"thac0 class {c.Class} levels", c.Levels.Length, shape.Thac0Levels);
            w.U8s(l.Thac0.DsOffset + shape.Thac0Levels * c.Class, c.Levels, $"thac0 class {c.Class}");
        }
        foreach (var (name, slots) in new[] { ("clericSlots", l.ClericSlots), ("mageSlots", l.MageSlots) })
        {
            if (slots is not { } t)
                continue;
            w.Count(name, t.Levels.Count, SpellSlotTable.LastLevel - SpellSlotTable.FirstLevel + 1);
            foreach (var s in t.Levels)
            {
                w.Range($"{name} level", s.Level, SpellSlotTable.FirstLevel, SpellSlotTable.LastLevel);
                w.Count($"{name} level {s.Level}", s.Slots.Length, 3);
                w.U8s(t.DsOffset + 3 * s.Level + 1, s.Slots, $"{name} level {s.Level}");
            }
        }
        w.Count("save classes", l.Saves.Classes.Count, shape.Classes);
        foreach (var c in l.Saves.Classes)
        {
            w.Range("save class", c.Class, 0, shape.Classes - 1);
            w.Count($"save class {c.Class} levels", c.Levels.Count, shape.SaveLastLevel - SaveTable.FirstLevel + 1);
            foreach (var s in c.Levels)
            {
                w.Range("save level", s.Level, SaveTable.FirstLevel, shape.SaveLastLevel);
                w.U8s(l.Saves.DsOffset + shape.SaveStride * c.Class + 5 * s.Level,
                    [s.Paralyzation, s.Petrification, s.RodStaffWand, s.Breath, s.Spell], $"saves class {c.Class} level {s.Level}");
            }
        }
        w.Count("thief levels", l.ThiefBase.Levels.Count, shape.ThiefLastLevel - ThiefLevelTable.FirstLevel + 1);
        foreach (var t in l.ThiefBase.Levels)
        {
            w.Range("thief level", t.Level, ThiefLevelTable.FirstLevel, shape.ThiefLastLevel);
            w.U8s(l.ThiefBase.DsOffset + 8 * t.Level + 1, Skills(t.Skills), $"thief level {t.Level}");
        }
        w.Count("thief races", l.ThiefRace.Races.Count, shape.ThiefLastRace - shape.ThiefFirstRace + 1);
        foreach (var r in l.ThiefRace.Races)
        {
            w.Range("thief race", r.Race, shape.ThiefFirstRace, shape.ThiefLastRace);
            w.S8s(l.ThiefRace.DsOffset + 8 * r.Race + 1, Skills(r.Skills), $"thief race {r.Race}");
        }
        w.Count("thief dexterity", l.ThiefDex.Dexterity.Count, ThiefDexTable.LastDexterity - ThiefDexTable.FirstDexterity + 1);
        foreach (var d in l.ThiefDex.Dexterity)
        {
            w.Range("dexterity", d.Dexterity, ThiefDexTable.FirstDexterity, ThiefDexTable.LastDexterity);
            w.S8s(l.ThiefDex.DsOffset + 5 * d.Dexterity + 1,
                [d.PickPockets, d.OpenLocks, d.FindTraps, d.MoveSilently, d.HideInShadows], $"dexterity {d.Dexterity}");
        }
        if (l.ClassLevels is { } cl)
        {
            w.Count("classLevels", cl.Levels.Length, shape.ClassLevelCount);
            w.U8s(cl.DsOffset, cl.Levels, "classLevels");
        }
        if (l.TrainingLimits is { } tl)
        {
            w.Count("trainingLimits", tl.Levels.Length, GoldBox.Data.Gtsf.GtsfProgram.IncrementRows);
            w.U8s(tl.DsOffset, tl.Levels, "trainingLimits");
        }
        var gainShape = PorRulesProfiles.ForRules(l.Profile);
        foreach (var t in l.SlotGains ?? [])
        {
            w.Range("slotGains class", t.Class, 0, Math.Max(7, gainShape.ExperienceRows - 1));
            w.Count($"slotGains class {t.Class} levels", t.Levels.Count, gainShape.SlotGainLastLevel - gainShape.SlotGainFirstLevel + 1);
            foreach (var g in t.Levels)
            {
                w.Range($"slotGains class {t.Class} level", g.Level, gainShape.SlotGainFirstLevel, gainShape.SlotGainLastLevel);
                w.Count($"slotGains class {t.Class} level {g.Level}", g.Gains.Length, gainShape.SlotGainSpellLevels);
                w.U8s(t.DsOffset + gainShape.SlotGainSpellLevels * g.Level + 1, g.Gains, $"slotGains class {t.Class} level {g.Level}");
            }
        }
        // The raw rows run on into the tables after them (the saves DS:45BE among them): a byte another table of this
        // file also holds must agree with it.
        if (l.MageSlotRows is { } mr)
            w.Overlay(mr.DsOffset, mr.Bytes, "mageSlotRows");
    }

    private static void EncodeCombatMap(Cells w, CombatMapDocument m)
    {
        void Fixed(string name, int have, int want)
        {
            if (have != want)
                throw w.Error($"{name} at DS:{have:X4}: the engine reads it at DS:{want:X4} ({m.Profile})");
        }
        var at = PorRulesProfiles.ForRules(m.Profile).CombatMap;
        Fixed("terrain", m.Terrain.DsOffset, at.Terrain);
        Fixed("iconCells", m.IconCells.DsOffset, at.IconDelta);
        var p = m.Placement;
        Fixed("ringDirection", p.RingDirection.DsOffset, at.RingDir);
        Fixed("ringStart", p.RingStart.DsOffset, at.RingStart);
        Fixed("quadDirection", p.QuadDirection.DsOffset, at.QuadDir);
        Fixed("startQuadX", p.StartQuadX.DsOffset, at.StartQuadX);
        Fixed("startQuadY", p.StartQuadY.DsOffset, at.StartQuadY);
        Fixed("rowBand", p.RowBand.DsOffset, at.RowBand);

        w.Count("terrain entries", m.Terrain.Entries.Count, at.TerrainCount);
        foreach (var t in m.Terrain.Entries)
        {
            w.Range("terrain", t.Terrain, 0, at.TerrainCount - 1);
            w.U8s(m.Terrain.DsOffset + 4 * t.Terrain, [t.MoveCost, t.SightHeight, t.BlockingHeight, t.Tile], $"terrain {t.Terrain}");
        }
        w.Count("icon sizes", m.IconCells.Sizes.Count, IconCellTable.LastSize - IconCellTable.FirstSize + 1);
        foreach (var s in m.IconCells.Sizes)
        {
            w.Range("icon size", s.Size, IconCellTable.FirstSize, IconCellTable.LastSize);
            w.Count($"icon size {s.Size} cells", s.Cells.Count, at.IconCells);
            w.S8s(m.IconCells.DsOffset + 2 * at.IconCells * s.Size, [.. s.Cells.SelectMany(c => new[] { c.Dx, c.Dy })], $"icon size {s.Size}");
        }
        void Grid(string name, ByteGrid g, int rows, int cols, bool signed)
        {
            if (g.Signed != signed)
                throw w.Error($"{name}: signed must be {signed}");
            w.Count($"{name} rows", g.Rows.Count, rows);
            for (int r = 0; r < rows; r++)
            {
                w.Count($"{name} row {r}", g.Rows[r].Length, cols);
                if (signed)
                    w.S8s(g.DsOffset + cols * r, g.Rows[r], $"{name} row {r}");
                else
                    w.U8s(g.DsOffset + cols * r, g.Rows[r], $"{name} row {r}");
            }
        }
        Grid("ringDirection", p.RingDirection, 4, 4, false);
        Grid("ringStart", p.RingStart, 4, 4, false);
        Grid("quadDirection", p.QuadDirection, 1, 4, false);
        Grid("startQuadX", p.StartQuadX, 2, 4, true);
        Grid("startQuadY", p.StartQuadY, 2, 4, true);
        Grid("rowBand", p.RowBand, 5, 12, true);
        // Curse's arena tables: present exactly when the profile reads them.
        void Optional(string name, ByteGrid? g, int? want, int rows, int cols, bool signed)
        {
            if ((g is null) != (want is null))
                throw w.Error(g is null ? $"{name} missing ({m.Profile})" : $"{name}: not read under {m.Profile}");
            if (g is null)
                return;
            Fixed(name, g.DsOffset, want!.Value);
            Grid(name, g, rows, cols, signed);
        }
        Optional("featureSteps", m.FeatureSteps, at.FeatureSteps, 2, 4, true);
        Optional("wildernessClasses", m.WildernessClasses, at.WildClass, 1, Core.Game.CombatTables.WildClassCount, false);
    }

    /// <summary>Collects a file's cells; a cell written twice or a value out of range is refused.</summary>
    private sealed class Cells(string file)
    {
        public SortedDictionary<int, byte> Bytes { get; } = [];

        public RulesTablesException Error(string what) => new($"{file}: {what}");

        public void Count(string what, int have, int want)
        {
            if (have != want)
                throw Error($"{what}: {have}, expected {want}");
        }

        public void Range(string what, int v, int lo, int hi)
        {
            if (v < lo || v > hi)
                throw Error($"{what} {v} outside {lo}..{hi}");
        }

        public void Put(int off, byte b)
        {
            if (off < 0 || !Bytes.TryAdd(off, b))
                throw Error($"DS:{off:X4} written twice (a row or entry repeated?)");
        }

        public void U8s(int off, int[] v, string what)
        {
            for (int i = 0; i < v.Length; i++)
            {
                Range($"{what} value {i}", v[i], 0, 255);
                Put(off + i, (byte)v[i]);
            }
        }

        /// <summary>Raw bytes that may run over cells already written: those must hold the same value.</summary>
        public void Overlay(int off, int[] v, string what)
        {
            for (int i = 0; i < v.Length; i++)
            {
                Range($"{what} value {i}", v[i], 0, 255);
                if (Bytes.TryGetValue(off + i, out byte have))
                {
                    if (have != v[i])
                        throw Error($"{what} value {i} ({v[i]}) disagrees with DS:{off + i:X4} of another table ({have})");
                }
                else
                    Put(off + i, (byte)v[i]);
            }
        }

        public void S8s(int off, int[] v, string what)
        {
            for (int i = 0; i < v.Length; i++)
            {
                Range($"{what} value {i}", v[i], -128, 127);
                Put(off + i, (byte)(sbyte)v[i]);
            }
        }

        public void U16(int off, int v)
        {
            Range($"word at DS:{off:X4}", v, 0, 0xFFFF);
            Put(off, (byte)v);
            Put(off + 1, (byte)(v >> 8));
        }

        public void I32(int off, int v)
        {
            for (int i = 0; i < 4; i++)
                Put(off + i, (byte)(v >> (8 * i)));
        }
    }

    // ---- apply -------------------------------------------------------------------------------------------------------

    /// <summary>
    /// <paramref name="ds"/> with every decoded file's cells written over it (a copy), and <paramref name="o"/> with the
    /// files' table offsets. Fails when two files own the same byte or a cell lies past the data segment.
    /// </summary>
    public static (byte[] Ds, PorProgramOffsets Offsets) Apply(byte[] ds, PorProgramOffsets o, PorRulesSet set)
    {
        var outDs = ds.ToArray();
        var owner = new Dictionary<int, string>();
        foreach (var (path, doc) in set.Present())
            foreach (var (off, b) in Encode(doc))
            {
                if (off >= outDs.Length)
                    throw new RulesTablesException($"{path}: DS:{off:X4} is past the data segment ({outDs.Length} bytes)");
                if (!owner.TryAdd(off, path))
                    throw new RulesTablesException($"{path}: DS:{off:X4} is also owned by {owner[off]}");
                outDs[off] = b;
            }
        int? spells = set.Spells?.DsOffset ?? o.Spells;
        var levels = o.LevelStats;
        if (set.LevelStats is { } l)
        {
            if ((levels?.SpellTable ?? spells) is not { } st)
                throw new RulesTablesException($"{LevelStatsDocument.RelativePath}: no spell table offset (needs {SpellsDocument.RelativePath})");
            levels = new LevelStatsOffsets
            {
                Thac0 = l.Thac0.DsOffset,
                ClericSlots = l.ClericSlots?.DsOffset ?? throw new RulesTablesException("levelStats.json: no clericSlots"),
                SpellTable = set.Spells?.DsOffset ?? st,
                MageSlots = l.MageSlots?.DsOffset ?? throw new RulesTablesException("levelStats.json: no mageSlots"), Saves = l.Saves.DsOffset, ThiefBase = l.ThiefBase.DsOffset,
                ThiefRace = l.ThiefRace.DsOffset, ThiefDex = l.ThiefDex.DsOffset,
            };
        }
        else if (levels is not null && set.Spells is { } sd)
            levels = levels with { SpellTable = sd.DsOffset };
        return (outDs, o with
        {
            Spells = spells,
            Experience = set.Experience?.DsOffset ?? o.Experience,
            LevelStats = levels,
            TurnUndead = set.TurnUndead?.DsOffset ?? o.TurnUndead,
            AiSteps = set.AiSteps?.DsOffset ?? o.AiSteps,
            RandomItems = set.RandomItems?.DsOffset ?? o.RandomItems,
            TempleNames = set.Temple?.DsOffset ?? o.TempleNames,
        });
    }

    // ---- module ------------------------------------------------------------------------------------------------------

    /// <summary>The decoded rules files the module (or a dependency) holds.</summary>
    public static PorRulesSet Read(ModuleResolver modules)
    {
        // Strict: a misspelt member would otherwise leave its cell 0.
        T? R<T>(string path) where T : class => modules.File(path) is { } p
            ? System.Text.Json.JsonSerializer.Deserialize<T>(File.ReadAllText(p), ModuleSchemas.Strict)
              ?? throw new RulesTablesException($"{p}: empty JSON")
            : null;
        return new PorRulesSet
        {
            Spells = R<SpellsDocument>(SpellsDocument.RelativePath),
            Experience = R<ExperienceDocument>(ExperienceDocument.RelativePath),
            LevelStats = R<LevelStatsDocument>(LevelStatsDocument.RelativePath),
            TurnUndead = R<TurnUndeadDocument>(TurnUndeadDocument.RelativePath),
            AiSteps = R<AiStepsDocument>(AiStepsDocument.RelativePath),
            RandomItems = R<RandomItemsDocument>(RandomItemsDocument.RelativePath),
            Temple = R<TempleDocument>(TempleDocument.RelativePath),
            CombatMap = R<CombatMapDocument>(CombatMapDocument.RelativePath),
            Creation = R<CreationDocument>(CreationDocument.RelativePath),
        };
    }

    /// <summary>
    /// The data segment and offsets the engine reads: <c>rules/program.json</c>'s (<paramref name="ds"/>,
    /// <paramref name="o"/>) with the decoded files laid over them. The manifest's rules profile checks the files: with
    /// none present the raw tables are used as they are; with any present, every table the profile needs must be there
    /// and name that profile.
    /// </summary>
    /// <exception cref="UnknownRulesProfileException">The manifest names an unknown rules profile.</exception>
    /// <exception cref="RulesTablesException">A needed file is missing, names another profile, or does not encode.</exception>
    public static (byte[] Ds, PorProgramOffsets Offsets) Load(ModuleResolver modules, byte[] ds, PorProgramOffsets o)
    {
        var profile = PorRulesProfiles.ForRules(modules.Main.Manifest.Rules);
        var set = Read(modules);
        if (set.IsEmpty)
            return (ds, o);
        var present = set.Present().ToDictionary(p => p.Path, p => p.Doc);
        var missing = profile.RequiredFiles.Where(f => !present.ContainsKey(f)).ToList();
        if (missing.Count > 0)
            throw new RulesTablesException($"rules profile {profile.Name}: missing {string.Join(", ", missing)}");
        foreach (var (path, doc) in present)
            if (doc.Profile != profile.Name)
                throw new RulesTablesException($"{path}: profile '{doc.Profile}', the module's rules profile is '{profile.Name}'");
        return Apply(ds, o, set);
    }

    /// <summary>Writes the decoded files of <paramref name="program"/> under <paramref name="outDir"/>; false (nothing
    /// written) when one of the tables cannot be decoded.</summary>
    public static bool Write(string outDir, PorProgramData program, string profile = "por-1.3")
    {
        if (Decode(program.Ds, program.Offsets, profile) is not { } set)
            return false;
        foreach (var (path, doc) in set.Present())
            ModuleJson.Write(Path.Combine(outDir, path.Replace('/', Path.DirectorySeparatorChar)), (object)doc);
        return true;
    }
}

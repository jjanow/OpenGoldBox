namespace GoldBox.Data.Module;

// The decoded rules tables (docs/module-format.md section 12): one file per table group, each a named-field view of a byte
// range of the program's data segment. Every file names its rules profile and, per table, the DS offset the program
// indexes it from (the "base"; cells sit at base + the program's index arithmetic). A file owns only the cells whose
// meaning is settled; the rest of the data segment stays in rules/program.json, which the engine reads first and then
// overwrites with each decoded file's bytes (PorRulesTables). Writing a file's fields back gives the original bytes.
// Numbers are plain ints: unsigned bytes 0..255, signed bytes −128..127, words 0..65535, dwords signed (as the program
// compares them); an out-of-range value is refused when the engine encodes the file.

/// <summary>Fields every decoded rules file has.</summary>
public interface IRulesDocument
{
    /// <summary>The rules profile the table belongs to (<c>por-1.3</c>).</summary>
    string Profile { get; }
    SourceRef? Source { get; }
}

/// <summary><c>rules/spells.json</c>: the spell table (DS:31FA in v1.3, 16 bytes per id, ids 1..67).</summary>
public sealed record SpellsDocument : IRulesDocument
{
    public const string RelativePath = "rules/spells.json";
    public required string Profile { get; init; }
    /// <summary>DS offset of entry 0 (entry id at base + 16·id; entry 0 is not part of the table).</summary>
    public required int DsOffset { get; init; }
    public required List<SpellEntry> Spells { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>One spell table entry (docs/re/spells-effects.md "Spells"; names as Core's <c>SpellInfo</c>). Ids 1..56 are
/// spells, 57..67 item powers.</summary>
public sealed record SpellEntry
{
    public required int Id { get; init; }
    /// <summary>0 cleric, 1 magic-user, 2 item (casting level 12).</summary>
    public int CastClass { get; init; }
    public int Level { get; init; }
    /// <summary>Range: fixed + per level × casting level (255 = attack roll).</summary>
    public int RangeFixed { get; init; }
    public int RangePerLevel { get; init; }
    /// <summary>Duration: fixed + per level × casting level (some spells have their own rule, spells-effects.md).</summary>
    public int DurationFixed { get; init; }
    public int DurationPerLevel { get; init; }
    /// <summary>Area: low nibble the mode, the other bits the radius.</summary>
    public int Area { get; init; }
    /// <summary>Target mode (outside a fight).</summary>
    public int Target { get; init; }
    /// <summary>0 none; also the non-weapon reduction and the "save negates" flag.</summary>
    public int Save { get; init; }
    public int SaveType { get; init; }
    public int Effect { get; init; }
    /// <summary>0 = not castable in a fight.</summary>
    public int WhenCast { get; init; }
    /// <summary>Casting time (delay = ÷ 3).</summary>
    public int CastTime { get; init; }
    public int AiPriority { get; init; }
    /// <summary>The AI's "needs targets" byte.</summary>
    public int Offensive { get; init; }
    public int AiRadius { get; init; }
}

/// <summary>
/// <c>rules/experience.json</c>: experience needed for each level (DS:409B in v1.3, class × 0x38 + level × 4, signed
/// dwords). Only levels 2..9 are decoded: the program reads the table for levels above 1 only, so the cells of levels 0
/// and 1 are never read as experience, and a class's cells for levels 10..13 hold other tables (the cleric and magic-user
/// spell slots in <c>levelStats.json</c>) and stay in <c>program.json</c>. −1 is the stored value past PoR's level
/// limits (cleric and magic-user above 6, fighter above 8) and for the classes PoR gives no player (druid, paladin,
/// ranger, monk): the v1.3 table read s173.
/// </summary>
public sealed record ExperienceDocument : IRulesDocument
{
    public const string RelativePath = "rules/experience.json";
    public const int FirstLevel = 2, LastLevel = 9;
    public required string Profile { get; init; }
    /// <summary>DS offset of class 0 level 0.</summary>
    public required int DsOffset { get; init; }
    /// <summary>Classes 0..7 (0 cleric, 1 druid, 2 fighter, 3 paladin, 4 ranger, 5 magic-user, 6 thief, 7 monk).</summary>
    public required List<ExperienceClass> Classes { get; init; }
    /// <summary>PoD: the experience per level past the table's last level (levels 12..40 = level 11's + (level − 11) ×
    /// the class's increment; <c>tpov_0102:12d1</c>); null for the games that table every level.</summary>
    public ExperienceIncrements? Increments { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>Signed dwords per class from <see cref="DsOffset"/> (class × 4).</summary>
public sealed record ExperienceIncrements
{
    public required int DsOffset { get; init; }
    public required int[] PerLevel { get; init; }
}

public sealed record ExperienceClass
{
    public required int Class { get; init; }
    /// <summary>Experience for levels 2..9, in order.</summary>
    public required int[] Levels { get; init; }
}

/// <summary>
/// <c>rules/levelStats.json</c>: the tables of the level-stats routine GAME.OVR 0x2AA87 (docs/re/spells-effects.md
/// "Level stats"). Each table keeps the base the routine indexes from; the decoded rows are the ones PoR's classes,
/// levels and races reach. Rows outside them read other tables' bytes, as the program does (a machine read past the
/// table, rule (b); no PoR class, level or race reaches them).
/// </summary>
public sealed record LevelStatsDocument : IRulesDocument
{
    public const string RelativePath = "rules/levelStats.json";
    public required string Profile { get; init; }
    /// <summary>Base THAC0 (DS:3C7C, class × 11 + level): classes 0..7, levels 0..10 (the rules profile's count:
    /// Curse DS:3E3A, class × 13, levels 0..12).</summary>
    public required Thac0Table Thac0 { get; init; }
    /// <summary>Cleric spell slots (DS:40BC, level × 3 + spell level 1..3): levels 2..6. Null for a game whose slot
    /// tables are not PoR's (Curse: four tables of increments, decoded s117 in docs/re/cotab-program-tables.md).</summary>
    public SpellSlotTable? ClericSlots { get; init; }
    /// <summary>Magic-user spell slots (DS:41D4, as the cleric's): levels 2..6; null as <see cref="ClericSlots"/>.</summary>
    public SpellSlotTable? MageSlots { get; init; }
    /// <summary>Saving throws (DS:426E, class × 0x2D + level × 5 + save): classes 0..7, levels 1..9 (Curse DS:45BE,
    /// class × 0x3C, levels 1..12).</summary>
    public required SaveTable Saves { get; init; }
    /// <summary>Thief skills by thief level (DS:3CF3, level × 8 + skill 1..8): levels 1..9 (Curse DS:3EC0, 1..12).</summary>
    public required ThiefLevelTable ThiefBase { get; init; }
    /// <summary>Thief skill adjustment by race (DS:3D3B, race × 8 + skill, signed): races 1..7 (race 0's cells are thief
    /// level 9).</summary>
    public required ThiefRaceTable ThiefRace { get; init; }
    /// <summary>Thief skill adjustment by Dexterity (DS:3D4E, Dexterity × 5 + skill 1..5, signed): Dexterity 9..18.</summary>
    public required ThiefDexTable ThiefDex { get; init; }
    /// <summary>Curse's class table DS:3EBB (8 bytes by class: cleric, druid, fighter, paladin, ranger, magic-user,
    /// thief, monk): the level from which a class gains no more Constitution hit points (the ability recalculation
    /// <c>tpov_00e3:18d9</c>, training, the temple's Raise Dead). Null for PoR (its routine has no such table).</summary>
    public ClassLevelTable? ClassLevels { get; init; }
    /// <summary>Gateway's training limits DS:1498 (classes 0..6): at this level a class trains no further
    /// (<c>tpov_010f:1580</c>, before the race limits). Null for the other games.</summary>
    public ClassLevelTable? TrainingLimits { get; init; }
    /// <summary>Curse's spell-slot tables (the level-stats routine <c>tpov_00fe:000f</c>): per casting class the slots
    /// gained at each level (DS offset + level × 5 + spell level 1..5; the routine adds the rows of every level up to
    /// the class level to the record's slot counts). Null for PoR (its tables are totals: <see cref="ClericSlots"/>).
    /// docs/re/cotab-program-tables.md section 4.</summary>
    public List<SlotGainTable>? SlotGains { get; init; }
    /// <summary>Curse's magic-user slot rows DS:44AB as its item handler <c>tpov_00af:1b04</c> reads them (kind 1
    /// unreadied: row = level × 5, columns 1..5, increments; 641 bytes, every row a signed level reaches, so the bytes
    /// after level 12's row too). Null for PoR and for a module imported before s117.</summary>
    public SlotRowsTable? MageSlotRows { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>
/// One class's slot gains (Curse, SotSB): <see cref="DsOffset"/> is the immediate the routine indexes with level ×
/// spell levels + spell level; levels <see cref="FirstLevel"/>..the profile's last in order (Curse: 5 spell levels,
/// levels 2..<see cref="LastLevel"/>; SotSB: 7, levels 2..18, <c>PorRulesProfile.SlotGainLastLevel</c>). The cells lie
/// in the tail of the class's experience row and the first eight bytes of the next row (its levels 0 and 1 longints).
/// </summary>
public sealed record SlotGainTable
{
    public const int FirstLevel = 2, LastLevel = 12, SpellLevels = 5;
    /// <summary>The class (0 cleric, 3 paladin, 4 ranger, 5 magic-user).</summary>
    public required int Class { get; init; }
    public required int DsOffset { get; init; }
    public required List<SlotGainLevel> Levels { get; init; }
}

public sealed record SlotGainLevel
{
    public required int Level { get; init; }
    /// <summary>Slots gained at this level for spell levels 1..5 (SotSB 1..7).</summary>
    public required int[] Gains { get; init; }
}

/// <summary>Raw bytes of a slot-row table from <see cref="DsOffset"/> on.</summary>
public sealed record SlotRowsTable
{
    public required int DsOffset { get; init; }
    public required int[] Bytes { get; init; }
}

/// <summary>A byte per class at <see cref="DsOffset"/> (classes 0..7).</summary>
public sealed record ClassLevelTable
{
    public const int Classes = 8;
    public required int DsOffset { get; init; }
    public required int[] Levels { get; init; }
}

public sealed record Thac0Table
{
    public const int Levels = 11;
    public required int DsOffset { get; init; }
    public required List<Thac0Class> Classes { get; init; }
}

public sealed record Thac0Class
{
    public required int Class { get; init; }
    /// <summary>Base THAC0 byte for levels 0..10 (the routine takes the highest, unsigned, over all classes).</summary>
    public required int[] Levels { get; init; }
}

public sealed record SpellSlotTable
{
    public const int FirstLevel = 2, LastLevel = 6;
    public required int DsOffset { get; init; }
    public required List<SpellSlotLevel> Levels { get; init; }
}

public sealed record SpellSlotLevel
{
    public required int Level { get; init; }
    /// <summary>Slots for spell levels 1, 2, 3.</summary>
    public required int[] Slots { get; init; }
}

public sealed record SaveTable
{
    public const int FirstLevel = 1, LastLevel = 9;
    public required int DsOffset { get; init; }
    public required List<SaveClass> Classes { get; init; }
}

public sealed record SaveClass
{
    public required int Class { get; init; }
    public required List<SaveLevel> Levels { get; init; }
}

/// <summary>Saving-throw targets in record order (character bytes 0x6D..0x71).</summary>
public sealed record SaveLevel
{
    public required int Level { get; init; }
    public int Paralyzation { get; init; }
    public int Petrification { get; init; }
    public int RodStaffWand { get; init; }
    public int Breath { get; init; }
    public int Spell { get; init; }
}

/// <summary>The eight thief skills in record order (character bytes 0x77..0x7E).</summary>
public sealed record ThiefSkills
{
    public int PickPockets { get; init; }
    public int OpenLocks { get; init; }
    public int FindTraps { get; init; }
    public int MoveSilently { get; init; }
    public int HideInShadows { get; init; }
    public int HearNoise { get; init; }
    public int ClimbWalls { get; init; }
    public int ReadLanguages { get; init; }
}

public sealed record ThiefLevelTable
{
    public const int FirstLevel = 1, LastLevel = 9;
    public required int DsOffset { get; init; }
    public required List<ThiefLevel> Levels { get; init; }
}

public sealed record ThiefLevel
{
    public required int Level { get; init; }
    public required ThiefSkills Skills { get; init; }
}

public sealed record ThiefRaceTable
{
    public const int FirstRace = 1, LastRace = 7;
    public required int DsOffset { get; init; }
    /// <summary>Races 1 dwarf, 2 elf, 3 gnome, 4 half-elf, 5 halfling, 6 half-orc, 7 human.</summary>
    public required List<ThiefRace> Races { get; init; }
}

public sealed record ThiefRace
{
    public required int Race { get; init; }
    public required ThiefSkills Skills { get; init; }
}

public sealed record ThiefDexTable
{
    public const int FirstDexterity = 9, LastDexterity = 18;
    public required int DsOffset { get; init; }
    public required List<ThiefDex> Dexterity { get; init; }
}

/// <summary>Dexterity adjustment of the first five skills.</summary>
public sealed record ThiefDex
{
    public required int Dexterity { get; init; }
    public int PickPockets { get; init; }
    public int OpenLocks { get; init; }
    public int FindTraps { get; init; }
    public int MoveSilently { get; init; }
    public int HideInShadows { get; init; }
}

/// <summary>
/// <c>rules/turnUndead.json</c> (DS:0447 in v1.3, docs/re/combat-menu.md "Turn undead"): signed bytes at base + 10 × row +
/// column, rows 1..10 (creature byte 0x76), columns 1..10 (from the cleric's level). v &gt; 0 turns on a roll of at least
/// v, v ≤ 0 destroys on a roll of at least |v|. The shape is the profile's (<see cref="Por.PorRulesProfile.TurnUndeadStride"/>
/// …): PoD's DS:09FB is 11 × row + level, rows 1..13, levels 0..10 (docs/re/pod-program-tables.md).
/// </summary>
public sealed record TurnUndeadDocument : IRulesDocument
{
    public const string RelativePath = "rules/turnUndead.json";
    public required string Profile { get; init; }
    public required int DsOffset { get; init; }
    public required List<TurnUndeadRow> Rows { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record TurnUndeadRow
{
    public required int Row { get; init; }
    /// <summary>Columns 1..10.</summary>
    public required int[] Columns { get; init; }
}

/// <summary>
/// <c>rules/aiSteps.json</c>: the AI's step pattern table (DS:02AE in v1.3, docs/re/combat-ai.md), base + 5 × row +
/// attempt, rows 1..6, attempts 1..5. Each value is a direction offset 1..8 (8 = straight on). The cell after row 6
/// (attempt 6, read by 0xB56D when unused) is other data and stays in <c>program.json</c>.
/// </summary>
public sealed record AiStepsDocument : IRulesDocument
{
    public const string RelativePath = "rules/aiSteps.json";
    public required string Profile { get; init; }
    public required int DsOffset { get; init; }
    public required List<AiStepRow> Rows { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record AiStepRow
{
    public required int Row { get; init; }
    /// <summary>Attempts 1..5.</summary>
    public required int[] Attempts { get; init; }
}

/// <summary>
/// <c>rules/randomItems.json</c>: the random item array (docs/re/item-format.md "Random item array"): the program indexes
/// words at base + 2·(n + field) with n = 1 + 8k, so entry k's eight words start at base + 2 + 16k (DS:0972 in v1.3).
/// Words are kept whole; the maker copies only the low byte of the name words and the props.
/// </summary>
public sealed record RandomItemsDocument : IRulesDocument
{
    public const string RelativePath = "rules/randomItems.json";
    public const int Entries = 19;
    public required string Profile { get; init; }
    /// <summary>The base the code indexes from (word 0 is not part of an entry).</summary>
    public required int DsOffset { get; init; }
    public required List<RandomItemEntry> Items { get; init; }
    /// <summary>CoK: where the scroll spell lists of the item maker <c>tpov_00b3:1039</c> start (DS:423A), or null.</summary>
    public int? ScrollSpellsDsOffset { get; init; }
    /// <summary>CoK: those lists' bytes (spell ids; 0x73), or null.</summary>
    public int[]? ScrollSpells { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record RandomItemEntry
{
    /// <summary>n = 1 + 8k, the number the maker uses.</summary>
    public required int Magic { get; init; }
    /// <summary>→ item byte 0x2F (name word, slot 1).</summary>
    public int Word3 { get; init; }
    /// <summary>→ 0x30.</summary>
    public int Word2 { get; init; }
    /// <summary>→ 0x31.</summary>
    public int Word1 { get; init; }
    public int Weight { get; init; }
    public int Value { get; init; }
    /// <summary>→ props 0x3C..0x3E.</summary>
    public required int[] Props { get; init; }
}

/// <summary>
/// <c>rules/creation.json</c> (Curse, SotSB): the race / class list the character creation and the training hall index
/// with the record's race (base + race × 14: a count, then that many class-combination ids; docs/re/cotab-program-tables.md
/// section 4, sotsb-program-tables.md section 3). Races <see cref="FirstRace"/>..<see cref="LastRace"/> (Curse) or the profile's
/// <c>CreationLastRace</c> (SotSB 6), in the game's own race codes (SotSB 1 = Elf, Curse 1 = Dwarf); race 0's row is
/// other data.
/// </summary>
public sealed record CreationDocument : IRulesDocument
{
    public const string RelativePath = "rules/creation.json";
    public const int FirstRace = 1, LastRace = 7, RowSize = 14;
    public required string Profile { get; init; }
    public required ClassesByRaceTable ClassesByRace { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record ClassesByRaceTable
{
    public required int DsOffset { get; init; }
    public required List<RaceClasses> Races { get; init; }
}

public sealed record RaceClasses
{
    public required int Race { get; init; }
    /// <summary>The class-combination ids the race may take (the row's count byte is their number).</summary>
    public required int[] Classes { get; init; }
    /// <summary>The row's bytes after the ids, when any of them is not zero (kept so the row rebuilds).</summary>
    public int[]? Padding { get; init; }
}

/// <summary>
/// <c>rules/temple.json</c>: the temple's heal list names (string[40] at base + 41·k, k = 1..10; DS:00F1 in v1.3,
/// docs/re/shop-format.md "Temple"). The prices are immediates in GAME.OVR's code, not data (Core <c>TempleRules</c>).
/// </summary>
public sealed record TempleDocument : IRulesDocument
{
    public const string RelativePath = "rules/temple.json";
    public const int Count = 10, SlotSize = 41;
    public required string Profile { get; init; }
    public required int DsOffset { get; init; }
    public required List<TempleEntry> Heals { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record TempleEntry
{
    public required int Index { get; init; }
    public required string Name { get; init; }
    /// <summary>The slot's bytes after the name, when any of them is not zero (kept so the slot rebuilds).</summary>
    public byte[]? Padding { get; init; }
}

/// <summary>
/// <c>rules/combatMap.json</c>: the combat map's tables (docs/re/combat-map.md "Tables"; Core <c>CombatTables</c>), at
/// the v1.3 DS offsets the code uses. PoR: terrain entries 64 and 65 (read by the program) are icon size 0's cells, which
/// no caller reads; both stay in <c>program.json</c>. Curse (<c>cotab-1.3</c>): terrain 0..65, since its wilderness
/// arena plots the fords 64 and 65 (docs/re/cotab-program-tables.md section 3), and the two tables only Curse's arena builders
/// read, <see cref="FeatureSteps"/> and <see cref="WildernessClasses"/>. The wilderness terrain (DS:3648) is the overland
/// tile table, owned by <c>rules/overland.json</c> (<see cref="OverlandDocument"/>), so it is not repeated here.
/// </summary>
public sealed record CombatMapDocument : IRulesDocument
{
    public const string RelativePath = "rules/combatMap.json";
    public required string Profile { get; init; }
    public required TerrainTable Terrain { get; init; }
    public required IconCellTable IconCells { get; init; }
    public required PlacementTables Placement { get; init; }
    /// <summary>Curse DS:034C: the dungeon arena's feature steps, rows dx and dy × 4 steps (N, E, S, W), signed
    /// (<c>tpov_005d:00d3</c> reads base 034B / 034F with index 1..4). Null for PoR (no such table).</summary>
    public ByteGrid? FeatureSteps { get; init; }
    /// <summary>Curse DS:0354: the wilderness arena's feature class of each area kind (VM $4CA1, kinds 0..31), one row
    /// (<c>tpov_005d:0991</c>). Null for PoR (its classes come from the wilderness map).</summary>
    public ByteGrid? WildernessClasses { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record TerrainTable
{
    /// <summary>PoR's count; a profile may read more (<c>CombatMapOffsets.TerrainCount</c>: Curse 66).</summary>
    public const int Count = 64;
    public required int DsOffset { get; init; }
    public required List<TerrainEntry> Entries { get; init; }
}

public sealed record TerrainEntry
{
    public required int Terrain { get; init; }
    /// <summary>255 = impassable.</summary>
    public int MoveCost { get; init; }
    /// <summary>Sight height of a viewer standing on it.</summary>
    public int SightHeight { get; init; }
    /// <summary>A line of sight stops on a cell whose blocking height is above the viewer's.</summary>
    public int BlockingHeight { get; init; }
    /// <summary>The 24×24 tile drawn.</summary>
    public int Tile { get; init; }
}

/// <summary>DS:2844: icon footprints, size × 8 + cell × 2 → (dx, dy) signed; a negative dx ends the footprint. Sizes 1..7.
/// <see cref="Cells"/> per size for PoR, Curse and SotSB; PoD has 6 (size × 12, <c>CombatMapOffsets.IconCells</c>).</summary>
public sealed record IconCellTable
{
    public const int FirstSize = 1, LastSize = 7, Cells = 4;
    public required int DsOffset { get; init; }
    public required List<IconSize> Sizes { get; init; }
}

public sealed record IconSize
{
    public required int Size { get; init; }
    public required List<CellDelta> Cells { get; init; }
}

public sealed record CellDelta
{
    public int Dx { get; init; }
    public int Dy { get; init; }
}

/// <summary>The fight placement tables (docs/re/combat-map.md; Core <c>FightPlacement</c>).</summary>
public sealed record PlacementTables
{
    /// <summary>DS:02D2: 4 team directions × 4 rings → the 3D direction of each placement ring.</summary>
    public required ByteGrid RingDirection { get; init; }
    /// <summary>DS:02E2: 4 team directions × 4 rings → the start corner (× 2) of each ring.</summary>
    public required ByteGrid RingStart { get; init; }
    /// <summary>DS:02F2: 3D facing ÷ 2 → arena direction (4 bytes).</summary>
    public required ByteGrid QuadDirection { get; init; }
    /// <summary>DS:02F6: start x, [ring &gt; 0] × 4 corners, signed.</summary>
    public required ByteGrid StartQuadX { get; init; }
    /// <summary>DS:02FE: start y, as x.</summary>
    public required ByteGrid StartQuadY { get; init; }
    /// <summary>DS:0306: 5 grids × 6 rows × (lo, hi) signed: the open columns of each row (rows of 12).</summary>
    public required ByteGrid RowBand { get; init; }
}

/// <summary>A small byte table kept as rows (each row the bytes of one first index), signed or not as noted.</summary>
public sealed record ByteGrid
{
    public required int DsOffset { get; init; }
    public bool Signed { get; init; }
    public required List<int[]> Rows { get; init; }
}


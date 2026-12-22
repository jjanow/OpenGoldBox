namespace GoldBox.Characters;

/// <summary>
/// The canonical character (docs/character-format.md): a superset of the Gold Box games' character records, stored as
/// one JSON file per character in the roster library. Every game reads and writes its own record through a codec
/// (<see cref="ICharacterCodec"/>); the last native record is kept in <see cref="Native"/> so an export back to the
/// same game writes the original bytes again, with the canonical fields laid over them.
/// <para>
/// Ids are rules terms, not game text: races, classes, alignments, statuses and money kinds are the lower-case names in
/// <see cref="CharacterTerms"/>. Spell and item ids are the source game's own numbers, tagged with the table they index
/// (<see cref="SpellBook.Table"/>, <see cref="CharacterItem.Table"/>), since the games number them differently.
/// </para>
/// </summary>
public sealed record CharacterDocument
{
    public const string CurrentFormat = "goldbox-character/1";

    public string Format { get; init; } = CurrentFormat;
    /// <summary>Stable id of this character in the roster (a GUID string), kept across exports and imports.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }
    /// <summary><c>male</c> / <c>female</c>.</summary>
    public string? Gender { get; init; }
    /// <summary><see cref="CharacterTerms.Races"/>.</summary>
    public string? Race { get; init; }
    /// <summary><see cref="CharacterTerms.Alignments"/>.</summary>
    public string? Alignment { get; init; }
    public int Age { get; init; }
    public required Abilities Abilities { get; init; }
    /// <summary>The character's classes in the game's slot order, each with its level; a dual-classed character's
    /// former class keeps its level in <see cref="ClassLevel.FormerLevel"/>.</summary>
    public List<ClassLevel> Classes { get; init; } = [];
    public long Experience { get; init; }
    public required HitPoints HitPoints { get; init; }
    /// <summary>Levels and max HP lost to energy drain (PoR 0x74 / 0x75); null when none.</summary>
    public Drain? Drain { get; init; }
    /// <summary>Coins and treasure by <see cref="CharacterTerms.Money"/> kind; kinds the game lacks are absent.</summary>
    public SortedDictionary<string, int> Money { get; init; } = [];
    public SpellBook? Spells { get; init; }
    /// <summary>Base saving-throw targets in the game's order (AD&amp;D's five; Buck Rogers has eight).</summary>
    public List<int> Saves { get; init; } = [];
    /// <summary>Thief skill percentages in the game's order (PoR's eight); empty when the game has none.</summary>
    public List<int> ThiefSkills { get; init; } = [];
    public int Thac0Base { get; init; }
    public int ArmorClassBase { get; init; }
    public int MovementBase { get; init; }
    /// <summary><see cref="CharacterTerms.Statuses"/>.</summary>
    public string Status { get; init; } = "okay";
    /// <summary>An NPC party member (PoR 0x84 bit 7) with its morale bits; null for a player character.</summary>
    public NpcInfo? Npc { get; init; }
    public List<CharacterItem> Items { get; init; } = [];
    public List<CharacterEffect> Effects { get; init; } = [];
    public Appearance? Appearance { get; init; }
    /// <summary>Dragonlance games: knightly order, deity, mage robe; null when the character has none of them.</summary>
    public KrynnInfo? Krynn { get; init; }
    /// <summary>Buck Rogers games: career and skills (codes as the game stores them; layouts decoded in phase 5).</summary>
    public BuckRogersInfo? BuckRogers { get; init; }
    /// <summary>The highest experience ever held (Pools of Darkness on, which restore drained levels from it).</summary>
    public long? HighestExperience { get; init; }
    /// <summary>Magic resistance percentage (Silver Blades on).</summary>
    public int? MagicResistance { get; init; }
    /// <summary>True once the character was changed by the editor outside the rules (shown as "edited").</summary>
    public bool Edited { get; init; }
    /// <summary>Where the character has been: imports, exports, transfers, modules finished.</summary>
    public List<HistoryEntry> History { get; init; } = [];
    /// <summary>The last native record this character was read from or written to; null for one built here.</summary>
    public NativeRecord? Native { get; init; }
}

public sealed record Abilities
{
    public int Str { get; init; }
    /// <summary>Exceptional strength 1..100 with Str 18 (100 = 18/00); 0 otherwise.</summary>
    public int StrExc { get; init; }
    public int Int { get; init; }
    public int Wis { get; init; }
    public int Dex { get; init; }
    public int Con { get; init; }
    public int Cha { get; init; }
    /// <summary>Buck Rogers' Technology; null in the AD&amp;D games.</summary>
    public int? Tch { get; init; }
    /// <summary>The values before temporary changes, in the games that keep both (Curse on); null when the game keeps
    /// one set (PoR).</summary>
    public Abilities? Original { get; init; }
}

public sealed record ClassLevel
{
    /// <summary><see cref="CharacterTerms.Classes"/>.</summary>
    public required string Class { get; init; }
    public int Level { get; init; }
    /// <summary>The level kept from before a class change (Curse's former levels); null when none.</summary>
    public int? FormerLevel { get; init; }
    /// <summary>The highest level ever reached in the class (Pools of Darkness on); null when the game keeps none.</summary>
    public int? HighestLevel { get; init; }
}

public sealed record HitPoints
{
    public int Max { get; init; }
    public int Current { get; init; }
    /// <summary>Max HP without the Constitution bonus (PoR 0xB1).</summary>
    public int Rolled { get; init; }
    /// <summary>The most hit points before a level drain (PoD 0x17A, Death Knights 0x6A) when it is above 255; null: the
    /// record byte kept with the character is the value.</summary>
    public int? BeforeDrain { get; init; }
}

public sealed record Drain
{
    public int Levels { get; init; }
    public int HitPoints { get; init; }
}

public sealed record NpcInfo
{
    /// <summary>The low seven bits of PoR's NPC byte: morale, read back by the AI's morale check 0xBC97 as 2 × the
    /// bits (character-format.md, 0x84).</summary>
    public int Morale { get; init; }
    /// <summary>Share of the treasure the NPC takes (PoR 0x85 bits 0–2).</summary>
    public int TreasureShare { get; init; }
}

public sealed record SpellBook
{
    /// <summary>The spell table the ids index: <c>por</c>, <c>cotab</c> …</summary>
    public required string Table { get; init; }
    public List<int> Known { get; init; } = [];
    /// <summary>Memorised slots in order; a pending one (chosen, not yet learned at a rest) is in
    /// <see cref="Pending"/>.</summary>
    public List<int> Memorized { get; init; } = [];
    public List<int> Pending { get; init; } = [];
    /// <summary>Spells per day: cleric levels 1–3 then magic-user levels 1–3 (PoR 0xB2).</summary>
    public List<int> Slots { get; init; } = [];
}

public sealed record CharacterItem
{
    /// <summary>The item table <see cref="Type"/> indexes: <c>por</c>, <c>cotab</c> …</summary>
    public required string Table { get; init; }
    /// <summary>Base item type (PoR's <c>ITEMS</c> index).</summary>
    public int Type { get; init; }
    /// <summary>Name word ids, slot 1..3 (PoR item bytes 0x2F, 0x30, 0x31).</summary>
    public List<int> NameWords { get; init; } = [];
    public int Plus { get; init; }
    public int SaveBonus { get; init; }
    public bool Readied { get; init; }
    /// <summary>Name-word hide mask (0 = identified).</summary>
    public int HiddenMask { get; init; }
    public bool Cursed { get; init; }
    public int Weight { get; init; }
    public int Count { get; init; }
    public int Value { get; init; }
    /// <summary>Type-dependent bytes (charges, spell or handler; PoR item bytes 0x3C..0x3E).</summary>
    public List<int> Props { get; init; } = [];
    /// <summary>The native item record this was read from (format of <see cref="CharacterDocument.Native"/>).</summary>
    public byte[]? Raw { get; init; }
}

public sealed record CharacterEffect
{
    /// <summary>The effect numbering <see cref="Id"/> follows: <c>por</c>, <c>cotab</c> …</summary>
    public required string Table { get; init; }
    public int Id { get; init; }
    /// <summary>Game minutes left; 0 = permanent.</summary>
    public int Minutes { get; init; }
    public int Param { get; init; }
    public bool RemoveCallsHandler { get; init; }
    public byte[]? Raw { get; init; }
}

public sealed record Appearance
{
    public int? PortraitHead { get; init; }
    public int? PortraitBody { get; init; }
    public int IconHead { get; init; }
    public int IconBody { get; init; }
    public int IconSize { get; init; }
    public List<int> IconColors { get; init; } = [];
}

public sealed record KrynnInfo
{
    /// <summary><see cref="CharacterTerms.KnightOrders"/>; null when none.</summary>
    public string? Order { get; init; }
    /// <summary><see cref="CharacterTerms.Deities"/>; null when none.</summary>
    public string? Deity { get; init; }
    /// <summary><see cref="CharacterTerms.Robes"/>; null when none.</summary>
    public string? Robe { get; init; }
}

public sealed record BuckRogersInfo
{
    public int Career { get; init; }
    /// <summary>Skill name → value, as the game's skill list names them.</summary>
    public SortedDictionary<string, int> Skills { get; init; } = [];
}

public sealed record HistoryEntry
{
    /// <summary>UTC time, ISO 8601.</summary>
    public required string At { get; init; }
    /// <summary><c>import</c>, <c>export</c>, <c>transfer</c>, <c>edit</c>, <c>finished</c>, <c>created</c>.</summary>
    public required string Event { get; init; }
    /// <summary>Format, game or module the event involved (<c>por-dos</c>, a module id).</summary>
    public string? Target { get; init; }
    public string? Note { get; init; }
}

/// <summary>A game's own creature record for this character (its item and effect records are kept on each
/// <see cref="CharacterItem.Raw"/> / <see cref="CharacterEffect.Raw"/>).</summary>
public sealed record NativeRecord
{
    /// <summary>The codec's format id (<see cref="ICharacterCodec.Format"/>).</summary>
    public required string Format { get; init; }
    public required byte[] Record { get; init; }
}

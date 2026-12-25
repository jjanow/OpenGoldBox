namespace GoldBox.Core.Ecl;

/// <summary>
/// A field of the creature record (party member, NPC, monster) by meaning, not by offset (docs/multi-game.md "The
/// plan" 3). Names follow docs/re/character-format.md. Where each game keeps the field is a <see cref="CreatureLayout"/>.
/// <c>field + i</c> names element i of an array field (<see cref="CreatureRef"/>).
/// </summary>
public sealed class CreatureField
{
    private static readonly List<CreatureField> AllFields = [];

    /// <summary>The field's name (character-format.md's JSON key).</summary>
    public string Key { get; }
    internal int Id { get; }

    private CreatureField(string key)
    {
        Key = key;
        Id = AllFields.Count;
        AllFields.Add(this);
    }

    public static IReadOnlyList<CreatureField> All => AllFields;

    public override string ToString() => Key;

    public static CreatureRef operator +(CreatureField f, int index) => new(f, index);

    public static CreatureRef operator -(CreatureField f, int index) => new(f, -index);

    /// <summary>
    /// This field addressed as the program's code does where its index is not bounded by the field (a spell id into the
    /// spell book, a class-and-level into the slot bytes): the offset is first byte + index × step, which may land on
    /// the fields after it (in each game's own record, as that game's code does). Still refused outside the record.
    /// </summary>
    public CreatureRef PastEnd => new(this, 0, true);

    // ---- every game (character-format.md, PoR offsets in the comments) -----------------------------------------
    public static readonly CreatureField Name = new("name");                       // 0x00, 16: Pascal string
    /// <summary>The six abilities STR INT WIS DEX CON CHA (0x10; Curse: the current byte of each pair).</summary>
    public static readonly CreatureField Abilities = new("abilities");
    public static readonly CreatureField StrengthExceptional = new("abilities.str_exc"); // 0x16 (Curse: current)
    /// <summary>Memorised spell slots, bit 7 = pending (0x17, 21 slots; Curse 84).</summary>
    public static readonly CreatureField SpellsMemorised = new("spells.memorized");
    public static readonly CreatureField SpellPrepHours = new("spells.camp_hours_code"); // 0x2C
    public static readonly CreatureField Thac0Base = new("thac0_base");             // 0x2D, 60−x
    public static readonly CreatureField Race = new("race");                       // 0x2E
    public static readonly CreatureField Class = new("class");                     // 0x2F
    public static readonly CreatureField Age = new("age");                         // 0x30, u16
    public static readonly CreatureField HpMax = new("hp.max");                    // 0x32
    /// <summary>The spell book, indexed by spell id: byte <c>SpellsKnown + id</c> (PoR 0x32 + id, ids 1..56; Curse 0x78 + id, 1..100). Index 0 is not a book byte.</summary>
    public static readonly CreatureField SpellsKnown = new("spells.known");
    public static readonly CreatureField SweepLevel = new("derived.sweep_level");  // 0x6B
    public static readonly CreatureField Size = new("size");                       // 0x6C
    public static readonly CreatureField Saves = new("saves");                     // 0x6D, 5
    public static readonly CreatureField MovementBase = new("movement_base");      // 0x72
    public static readonly CreatureField LevelHighest = new("level_highest");      // 0x73
    public static readonly CreatureField DrainLevels = new("drain.levels");        // 0x74
    public static readonly CreatureField DrainHp = new("drain.hp");                // 0x75
    /// <summary>The maximum HP before a level drain (PoD 0x17A, Death Knights 0x6A), read by Restoration.</summary>
    public static readonly CreatureField HpHighest = new("hp.highest");
    public static readonly CreatureField UndeadTurnIndex = new("monster.undead_turn_index"); // 0x76
    public static readonly CreatureField ThiefSkills = new("thief_skills");        // 0x77, 8
    public static readonly CreatureField EffectListPointer = new("effects_pointer"); // 0x7F, 4 (stale)
    public static readonly CreatureField Unused83 = new("reserved.0x83");          // 0x83
    public static readonly CreatureField Npc = new("npc");                         // 0x84
    public static readonly CreatureField TreasureShare = new("npc.treasure_share"); // 0x85
    public static readonly CreatureField Reserved86 = new("reserved");             // 0x86, 2
    /// <summary>Seven u16 coin counts, as bytes (0x88, 14): copper, silver, electrum, gold, platinum, gems, jewellery.</summary>
    public static readonly CreatureField Money = new("money");
    /// <summary>s8 level per base class (0x96, 8): cleric, druid, fighter, paladin, ranger, magic-user, thief, monk.</summary>
    public static readonly CreatureField Levels = new("levels");
    public static readonly CreatureField Gender = new("gender");                   // 0x9E
    public static readonly CreatureField CreatureType = new("monster.creature_type"); // 0x9F
    public static readonly CreatureField Alignment = new("alignment");             // 0xA0
    public static readonly CreatureField BaseAttacks = new("attacks.attacks_x2");  // 0xA1, 2
    public static readonly CreatureField BaseDice = new("attacks.dice");           // 0xA3, 2
    public static readonly CreatureField BaseSides = new("attacks.sides");         // 0xA5, 2
    public static readonly CreatureField BaseBonus = new("attacks.bonus");         // 0xA7, 2
    public static readonly CreatureField AcBase = new("ac_base");                  // 0xA9, 60−x
    public static readonly CreatureField StrBonusAllowed = new("attacks.str_bonus_allowed"); // 0xAA
    public static readonly CreatureField RandomByte = new("byte_0xAB");            // 0xAB
    public static readonly CreatureField Experience = new("xp");                   // 0xAC, u32
    public static readonly CreatureField ItemUsability = new("item_usability_mask"); // 0xB0
    public static readonly CreatureField HpRolled = new("hp.rolled");              // 0xB1
    /// <summary>Cleric spells per day by spell level (PoR 0xB2, levels 1..3; Curse 0x12D, 1..5).</summary>
    public static readonly CreatureField ClericSlots = new("spells.slots.cleric");
    /// <summary>Magic-user spells per day by spell level (PoR 0xB5, levels 1..3; Curse 0x137, 1..5).</summary>
    public static readonly CreatureField MageSlots = new("spells.slots.magic_user");
    public static readonly CreatureField XpBase = new("monster.xp_base");          // 0xB8, u16
    public static readonly CreatureField XpPerRolledHp = new("monster.xp_per_rolled_hp"); // 0xBA
    public static readonly CreatureField PortraitHead = new("portrait.head");      // 0xBB
    public static readonly CreatureField PortraitBody = new("portrait.body");      // 0xBC
    public static readonly CreatureField IconHead = new("icon.head");              // 0xBD
    public static readonly CreatureField IconBody = new("icon.body");              // 0xBE
    public static readonly CreatureField IconOrder = new("icon.order");            // 0xBF
    public static readonly CreatureField IconSize = new("icon.size");              // 0xC0
    public static readonly CreatureField IconColours = new("icon.colors");         // 0xC1, 6
    public static readonly CreatureField ItemCount = new("item_count");            // 0xC7
    public static readonly CreatureField ItemListPointer = new("items_pointer");   // 0xC8, 4 (stale)
    public static readonly CreatureField ReadiedPointers = new("readied_pointers"); // 0xCC, 52 (stale)
    public static readonly CreatureField HandsUsed = new("derived.hands_used");    // 0x100
    public static readonly CreatureField SaveBonus = new("derived.save_bonus");    // 0x101
    public static readonly CreatureField Encumbrance = new("derived.encumbrance"); // 0x102, u16
    public static readonly CreatureField NextPointer = new("next_pointer");        // 0x104, 4 (stale)
    public static readonly CreatureField CombatPointer = new("combat_pointer");    // 0x108, 4 (stale)
    public static readonly CreatureField Status = new("combat.status");            // 0x10C
    public static readonly CreatureField InPlay = new("combat.in_play");           // 0x10D
    public static readonly CreatureField Hostile = new("combat.hostile");          // 0x10E
    public static readonly CreatureField AutoCombat = new("combat.autocombat");    // 0x10F
    public static readonly CreatureField Thac0 = new("derived.thac0");             // 0x110, 60−x
    public static readonly CreatureField Ac = new("derived.ac");                   // 0x111, 60−x
    public static readonly CreatureField AcRear = new("derived.ac_rear");          // 0x112, 60−x
    public static readonly CreatureField Attacks = new("derived.attacks.attacks_x2"); // 0x113, 2
    public static readonly CreatureField Dice = new("derived.attacks.dice");       // 0x115, 2
    public static readonly CreatureField Sides = new("derived.attacks.sides");     // 0x117, 2
    public static readonly CreatureField DamageBonus = new("derived.attacks.bonus"); // 0x119, 2
    public static readonly CreatureField Hp = new("hp.current");                   // 0x11B
    public static readonly CreatureField Movement = new("derived.movement");       // 0x11C

    // ---- Curse only (cotab-character-format.md) ------------------------------------------------------------------
    /// <summary>The permanent byte of each ability pair (Curse 0x10 + 2i); PoR keeps one byte per ability.</summary>
    public static readonly CreatureField AbilitiesPermanent = new("abilities.base");
    public static readonly CreatureField StrengthExceptionalPermanent = new("abilities.str_exc.base"); // Curse 0x1D
    public static readonly CreatureField LevelAtChange = new("level_at_change");   // Curse 0xE6
    public static readonly CreatureField LevelsOld = new("levels_old");            // Curse 0x111, 8
    public static readonly CreatureField DruidSlots = new("spells.slots.druid");   // Curse 0x132, 5
    public static readonly CreatureField CreatureTypeFlags = new("creature_type_flags"); // Curse 0x14B: bits 0..3, one per effect handler (cotab-character-format.md), all ported
    public static readonly CreatureField CureDiseaseUses = new("cure_disease_uses"); // Curse 0x191: the paladin's cures left (creation 1, Cure decrements)
    public static readonly CreatureField ScriptFlags = new("script_flags");        // Curse 0x192, 3: bit 0 read by the ECL unit (view 0xE4), set by the Hillsfar import

    // ---- the Krynn games (cok-records.md section 1, survey-dkk.md section 5) --------------------------------------
    /// <summary>The knight's order: 0 none, 1 Crown, 2 Sword, 3 Rose (CoK 0x5C).</summary>
    public static readonly CreatureField KnightOrder = new("krynn.knight_order");
    /// <summary>The cleric's deity, 0 none (CoK 0x5D).</summary>
    public static readonly CreatureField Deity = new("krynn.deity");
    /// <summary>The mage's robe: 1 White, 2 Red (CoK 0x5E).</summary>
    public static readonly CreatureField Robe = new("krynn.robe");
    /// <summary>The coin words before steel, silver first (CoK 0xEB, four u16); Death Knights has none.</summary>
    public static readonly CreatureField SmallCoins = new("krynn.small_coins");
    public static readonly CreatureField Steel = new("krynn.steel");               // CoK 0xF3, u16
    public static readonly CreatureField Gems = new("krynn.gems");                 // CoK 0xF5, u16
    public static readonly CreatureField Jewelry = new("krynn.jewelry");           // CoK 0xF7, u16
    /// <summary>The third of the four slot lists (CoK 0x126: cleared with the others, a cleric's special spells have no slot bytes).</summary>
    public static readonly CreatureField SpecialSlots = new("spells.slots.special");
    /// <summary>The byte after <see cref="CreatureTypeFlags"/>: bit 0 tested by the dragon bane effects (CoK 0x140).</summary>
    public static readonly CreatureField TypeByte = new("krynn.type_byte");
    public static readonly CreatureField MagicResistance = new("krynn.magic_resistance"); // CoK 0x187, signed
    /// <summary>The highest level reached in each class (Pools 0x15F, Dark Queen 0x9E), what a restoration gives back.</summary>
    public static readonly CreatureField LevelsHighest = new("levels_highest");
    /// <summary>The highest experience reached (Pools 0x176, Dark Queen 0x48), u32.</summary>
    public static readonly CreatureField ExperienceHighest = new("xp_highest");
}

/// <summary>Element <see cref="Index"/> of a creature field (0 for a scalar field). <c>CreatureField</c> converts to it.</summary>
/// <param name="PastEnd">The index may run past the field's end (<see cref="CreatureField.PastEnd"/>): the program's own
/// arithmetic from the field's first byte, as <c>0x32 + spell id</c> for any id, which reads the bytes after the field.</param>
public readonly record struct CreatureRef(CreatureField Field, int Index, bool PastEnd = false)
{
    public static implicit operator CreatureRef(CreatureField f) => new(f, 0);

    public static CreatureRef operator +(CreatureRef r, int i) => r with { Index = r.Index + i };

    public static CreatureRef operator -(CreatureRef r, int i) => r with { Index = r.Index - i };

    public override string ToString() => (Index == 0 ? Field.Key : $"{Field.Key}+{Index}") + (PastEnd ? " (past end)" : "");
}

/// <summary>A creature field's place in one game's record: first byte, element count and the step between elements (bytes).</summary>
public readonly record struct CreatureSlot(int Offset, int Count, int Stride = 1)
{
    public int End => Offset + (Count - 1) * Stride + 1;
}

/// <summary>A creature field the game's record does not have, or an index past the field's end.</summary>
public sealed class CreatureFieldException(string message) : InvalidOperationException(message);

/// <summary>
/// Where one game keeps each <see cref="CreatureField"/> (docs/multi-game.md "The plan" 3). Core reads and writes the
/// creature record through it, so a routine whose program code only moved fields between PoR and Curse (the routine
/// ledger's CHANGED-layout grade) is one port for both. A field the game lacks is absent (reading it throws
/// <see cref="CreatureFieldException"/>); no offset is guessed.
/// </summary>
public sealed class CreatureLayout
{
    private readonly CreatureSlot?[] _slots;

    public string Name { get; }
    public int RecordSize { get; }

    private CreatureLayout(string name, int recordSize, IReadOnlyDictionary<CreatureField, CreatureSlot> slots)
    {
        Name = name;
        RecordSize = recordSize;
        _slots = new CreatureSlot?[CreatureField.All.Count];
        foreach (var (f, s) in slots)
        {
            if (s.Offset < 0 || s.End > recordSize)
                throw new ArgumentException($"{name}: {f} at 0x{s.Offset:X} runs past the {recordSize}-byte record");
            _slots[f.Id] = s;
        }
    }

    /// <summary>The field's slot, or null when the game's record has no such field.</summary>
    public CreatureSlot? Slot(CreatureField f) => _slots[f.Id];

    public bool Has(CreatureField f) => _slots[f.Id] is not null;

    /// <summary>The byte offset of <paramref name="r"/> in this game's record.</summary>
    /// <exception cref="CreatureFieldException">The game has no such field, or the index is past its end.</exception>
    public int Offset(CreatureRef r)
    {
        var s = _slots[r.Field.Id] ?? throw new CreatureFieldException($"the {Name} creature record has no field {r.Field}");
        if (r.PastEnd)
        {
            int at = s.Offset + r.Index * s.Stride;
            if ((uint)at >= (uint)RecordSize)
                throw new CreatureFieldException($"{r} is outside the {RecordSize}-byte {Name} creature record");
            return at;
        }
        if ((uint)r.Index >= (uint)s.Count)
            throw new CreatureFieldException($"{r} is past the end of {r.Field} ({s.Count}) in the {Name} creature record");
        return s.Offset + r.Index * s.Stride;
    }

    /// <summary>The element count of <paramref name="f"/> in this game (0 when absent).</summary>
    public int Count(CreatureField f) => _slots[f.Id]?.Count ?? 0;

    /// <summary>The layout of a record of <paramref name="recordSize"/> bytes, or null for a size no layout has.</summary>
    public static CreatureLayout? ForSize(int recordSize) => recordSize switch
    {
        0x11D => Por,
        0x1A6 => Cotab,
        0x199 => Cok,
        0x1B7 => Sotsb,
        0x1FE => Pod,
        0x1B4 => Dkk,
        0x19E => Dqk,
        _ => null,
    };

    private static CreatureSlot S(int offset, int count = 1, int stride = 1) => new(offset, count, stride);

    /// <summary>Pool of Radiance v1.3, 285 bytes (docs/re/character-format.md).</summary>
    public static CreatureLayout Por { get; } = new("PoR", 0x11D, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x00, 16),
        [CreatureField.Abilities] = S(0x10, 6),
        [CreatureField.StrengthExceptional] = S(0x16),
        [CreatureField.SpellsMemorised] = S(0x17, 21),
        [CreatureField.SpellPrepHours] = S(0x2C),
        [CreatureField.Thac0Base] = S(0x2D),
        [CreatureField.Race] = S(0x2E),
        [CreatureField.Class] = S(0x2F),
        [CreatureField.Age] = S(0x30, 2),
        [CreatureField.HpMax] = S(0x32),
        [CreatureField.SpellsKnown] = S(0x32, 57),
        [CreatureField.SweepLevel] = S(0x6B),
        [CreatureField.Size] = S(0x6C),
        [CreatureField.Saves] = S(0x6D, 5),
        [CreatureField.MovementBase] = S(0x72),
        [CreatureField.LevelHighest] = S(0x73),
        [CreatureField.DrainLevels] = S(0x74),
        [CreatureField.DrainHp] = S(0x75),
        [CreatureField.UndeadTurnIndex] = S(0x76),
        [CreatureField.ThiefSkills] = S(0x77, 8),
        [CreatureField.EffectListPointer] = S(0x7F, 4),
        [CreatureField.Unused83] = S(0x83),
        [CreatureField.Npc] = S(0x84),
        [CreatureField.TreasureShare] = S(0x85),
        [CreatureField.Reserved86] = S(0x86, 2),
        [CreatureField.Money] = S(0x88, 14),
        [CreatureField.Levels] = S(0x96, 8),
        [CreatureField.Gender] = S(0x9E),
        [CreatureField.CreatureType] = S(0x9F),
        [CreatureField.Alignment] = S(0xA0),
        [CreatureField.BaseAttacks] = S(0xA1, 2),
        [CreatureField.BaseDice] = S(0xA3, 2),
        [CreatureField.BaseSides] = S(0xA5, 2),
        [CreatureField.BaseBonus] = S(0xA7, 2),
        [CreatureField.AcBase] = S(0xA9),
        [CreatureField.StrBonusAllowed] = S(0xAA),
        [CreatureField.RandomByte] = S(0xAB),
        [CreatureField.Experience] = S(0xAC, 4),
        [CreatureField.ItemUsability] = S(0xB0),
        [CreatureField.HpRolled] = S(0xB1),
        [CreatureField.ClericSlots] = S(0xB2, 3),
        [CreatureField.MageSlots] = S(0xB5, 3),
        [CreatureField.XpBase] = S(0xB8, 2),
        [CreatureField.XpPerRolledHp] = S(0xBA),
        [CreatureField.PortraitHead] = S(0xBB),
        [CreatureField.PortraitBody] = S(0xBC),
        [CreatureField.IconHead] = S(0xBD),
        [CreatureField.IconBody] = S(0xBE),
        [CreatureField.IconOrder] = S(0xBF),
        [CreatureField.IconSize] = S(0xC0),
        [CreatureField.IconColours] = S(0xC1, 6),
        [CreatureField.ItemCount] = S(0xC7),
        [CreatureField.ItemListPointer] = S(0xC8, 4),
        [CreatureField.ReadiedPointers] = S(0xCC, 52),
        [CreatureField.HandsUsed] = S(0x100),
        [CreatureField.SaveBonus] = S(0x101),
        [CreatureField.Encumbrance] = S(0x102, 2),
        [CreatureField.NextPointer] = S(0x104, 4),
        [CreatureField.CombatPointer] = S(0x108, 4),
        [CreatureField.Status] = S(0x10C),
        [CreatureField.InPlay] = S(0x10D),
        [CreatureField.Hostile] = S(0x10E),
        [CreatureField.AutoCombat] = S(0x10F),
        [CreatureField.Thac0] = S(0x110),
        [CreatureField.Ac] = S(0x111),
        [CreatureField.AcRear] = S(0x112),
        [CreatureField.Attacks] = S(0x113, 2),
        [CreatureField.Dice] = S(0x115, 2),
        [CreatureField.Sides] = S(0x117, 2),
        [CreatureField.DamageBonus] = S(0x119, 2),
        [CreatureField.Hp] = S(0x11B),
        [CreatureField.Movement] = S(0x11C),
    });

    /// <summary>
    /// Curse of the Azure Bonds v1.3, 422 bytes (docs/re/cotab-character-format.md, pinned by the program's PoR import
    /// copy, cotab-por-import.md). PoR's one byte per ability is the <b>current</b> byte of Curse's pair (the
    /// recalculations read it); the permanent byte is <see cref="CreatureField.AbilitiesPermanent"/>. Which of the two a
    /// PoR routine's <i>write</i> must go to in Curse is decided per routine by its ledger entry, not here.
    /// </summary>
    public static CreatureLayout Cotab { get; } = new("Curse", 0x1A6, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x000, 16),
        [CreatureField.AbilitiesPermanent] = S(0x010, 6, 2),
        [CreatureField.Abilities] = S(0x011, 6, 2),
        [CreatureField.StrengthExceptional] = S(0x01C),
        [CreatureField.StrengthExceptionalPermanent] = S(0x01D),
        [CreatureField.SpellsMemorised] = S(0x01E, 84), // one flat list (0 empty, id, bit 7 pending); class / level from the spell table
        [CreatureField.SpellPrepHours] = S(0x072), // written by the camp's memorise tpov_009d:0032, counted down by the rest
        [CreatureField.Thac0Base] = S(0x073),
        [CreatureField.Race] = S(0x074),
        [CreatureField.Class] = S(0x075),
        [CreatureField.Age] = S(0x076, 2),
        [CreatureField.HpMax] = S(0x078),
        [CreatureField.SpellsKnown] = S(0x078, 101),
        [CreatureField.SweepLevel] = S(0x0DD),
        [CreatureField.Size] = S(0x0DE),
        [CreatureField.Saves] = S(0x0DF, 5),
        [CreatureField.MovementBase] = S(0x0E4),
        [CreatureField.LevelHighest] = S(0x0E5),
        [CreatureField.LevelAtChange] = S(0x0E6),
        [CreatureField.DrainLevels] = S(0x0E7),
        [CreatureField.DrainHp] = S(0x0E8),
        [CreatureField.UndeadTurnIndex] = S(0x0E9),
        [CreatureField.ThiefSkills] = S(0x0EA, 8),
        [CreatureField.EffectListPointer] = S(0x0F2, 4),
        [CreatureField.Unused83] = S(0x0F6),
        [CreatureField.Npc] = S(0x0F7),
        [CreatureField.TreasureShare] = S(0x0F8),
        [CreatureField.Reserved86] = S(0x0F9, 2),
        [CreatureField.Money] = S(0x0FB, 14),
        [CreatureField.Levels] = S(0x109, 8),
        [CreatureField.LevelsOld] = S(0x111, 8),
        [CreatureField.Gender] = S(0x119),
        [CreatureField.CreatureType] = S(0x11A),
        [CreatureField.Alignment] = S(0x11B),
        [CreatureField.BaseAttacks] = S(0x11C, 2),
        [CreatureField.BaseDice] = S(0x11E, 2),
        [CreatureField.BaseSides] = S(0x120, 2),
        [CreatureField.BaseBonus] = S(0x122, 2),
        [CreatureField.AcBase] = S(0x124),
        [CreatureField.StrBonusAllowed] = S(0x125),
        [CreatureField.RandomByte] = S(0x126),
        [CreatureField.Experience] = S(0x127, 4),
        [CreatureField.ItemUsability] = S(0x12B),
        [CreatureField.HpRolled] = S(0x12C),
        [CreatureField.ClericSlots] = S(0x12D, 5),
        [CreatureField.DruidSlots] = S(0x132, 5),
        [CreatureField.MageSlots] = S(0x137, 5),
        [CreatureField.XpBase] = S(0x13C, 2),
        [CreatureField.XpPerRolledHp] = S(0x13E),
        [CreatureField.PortraitHead] = S(0x13F),
        [CreatureField.PortraitBody] = S(0x140),
        [CreatureField.IconHead] = S(0x141),
        [CreatureField.IconBody] = S(0x142),
        [CreatureField.IconOrder] = S(0x143),
        [CreatureField.IconSize] = S(0x144),
        [CreatureField.IconColours] = S(0x145, 6),
        [CreatureField.CreatureTypeFlags] = S(0x14B),
        [CreatureField.ItemCount] = S(0x14C),
        [CreatureField.ItemListPointer] = S(0x14D, 4),
        [CreatureField.ReadiedPointers] = S(0x151, 52),
        [CreatureField.HandsUsed] = S(0x185),
        [CreatureField.SaveBonus] = S(0x186),
        [CreatureField.Encumbrance] = S(0x187, 2),
        [CreatureField.NextPointer] = S(0x189, 4),
        [CreatureField.CombatPointer] = S(0x18D, 4),
        [CreatureField.CureDiseaseUses] = S(0x191),
        [CreatureField.ScriptFlags] = S(0x192, 3),
        [CreatureField.Status] = S(0x195),
        [CreatureField.InPlay] = S(0x196),
        [CreatureField.Hostile] = S(0x197),
        [CreatureField.AutoCombat] = S(0x198),
        [CreatureField.Thac0] = S(0x199),
        [CreatureField.Ac] = S(0x19A),
        [CreatureField.AcRear] = S(0x19B),
        [CreatureField.Attacks] = S(0x19C, 2),
        [CreatureField.Dice] = S(0x19E, 2),
        [CreatureField.Sides] = S(0x1A0, 2),
        [CreatureField.DamageBonus] = S(0x1A2, 2),
        [CreatureField.Hp] = S(0x1A4),
        [CreatureField.Movement] = S(0x1A5),
    });

    /// <summary>
    /// Secret of the Silver Blades v1.30, 439 bytes (docs/re/sotsb-party.md section 1). Each field is pinned by the program:
    /// most by SotSB's import of a Curse character <c>tpov_00f8:13c3</c> (Curse offset → SotSB offset, field by field),
    /// the rest by the $7C00 view reader / writer (OVR 0x9830 / 0x9D20), the party handlers in <c>tpov_0050</c>, the
    /// saving throw <c>tpov_0145:1137</c>, the to-hit <c>:0fcd</c>, the hit <c>tpov_0151:2953</c>, ADD EP, the NPC loader
    /// <c>tpov_00f8:22e6</c> / <c>:2676</c>, the round start <c>tpov_00c9:0000</c>, the damage <c>:014c</c> and the attacks
    /// <c>:11dd</c>. Fields no read routine places (Curse's undead-turn row, creature type, type flags, item
    /// count, cure-disease count and script flags; bytes 0x6D, 0xF2, 0x15D–0x160, 0x1A5) are absent (no SotSB routine reads them)
    /// and throw <see cref="CreatureFieldException"/>. Seven class levels (no monk) and seven old levels after them. The
    /// race byte is SotSB's own numbering (the import renumbers Curse's).
    /// </summary>
    public static CreatureLayout Sotsb { get; } = new("SotSB", 0x1B7, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x000, 16),          // view $7C00 text (OVR 0xA628); import 0x00
        [CreatureField.AbilitiesPermanent] = S(0x010, 6, 2), // import: Curse 0x10–0x1B → 0x10–0x1B (12 bytes)
        [CreatureField.Abilities] = S(0x011, 6, 2),   // current bytes: INT 0x13 (view 0x15), CON 0x19 (0x18), CHA 0x1B (0x19, 0x2CF; CHKPARTY)
        [CreatureField.StrengthExceptional] = S(0x01C), // the strength code tpov_0151:11fe (Str 18); import 0x1C
        [CreatureField.StrengthExceptionalPermanent] = S(0x01D), // import: Curse 0x1D → 0x1D
        [CreatureField.SpellsMemorised] = S(0x01E, 75), // writer 0x1B–0x65 → 0x1E–0x68; SPELL tpov_0050:32ba i = 0..0x4A
        [CreatureField.SpellPrepHours] = S(0x069),    // Curse's 0x72: set by the camp's memorise tpov_00e1:0023, cleared by :05c9, the rest's prep ticks tpov_010c:0b8e / :0c3f (sotsb-town.md section 2)
        [CreatureField.Thac0Base] = S(0x06A),         // import: Curse 0x73 → 0x6A
        [CreatureField.Race] = S(0x06B),              // view 0x72; CHKPARTY 0x72; tpov_0164:0cf9 (6 = human); import renumbers Curse's 0x74
        [CreatureField.Class] = S(0x06C),             // view 0x73; PSURPRISE (4 / 10); import: Curse 0x75
        [CreatureField.CureDiseaseUses] = S(0x06D),   // the paladin's cures left (Curse 0x191): creation 1 (tpov_00ef:0df0), LoadChar 1, effect 0x6E's routine (level − 1) / 5 + 1, the cure tpov_0100:3eea − 1
        [CreatureField.Age] = S(0x06E, 2),            // the clock's year carry tpov_010c:0240; import: Curse 0x76
        [CreatureField.HpMax] = S(0x070),             // view 0x76; import: Curse 0x78
        [CreatureField.SpellsKnown] = S(0x070, 0x76), // spell i at 0x70 + i, i = 1..0x75 (the known-spell pass tpov_0164:0000; 0xD5–0xE5 = spells 0x65–0x75); import: Curse 0x78 + i, i = 1..100
        [CreatureField.SweepLevel] = S(0x0E6),        // round start tpov_00c9:0000 → combat record +5; import: Curse 0xDD
        [CreatureField.Size] = S(0x0E7),              // the attacks tpov_00c9:11dd (> 0x80 or (x & 7) > 1); import: Curse 0xDE
        [CreatureField.Saves] = S(0x0E8, 5),          // tpov_0145:1137 reads 0xE8 + type; view 0x9B → 0xE9; import: Curse 0xDF
        [CreatureField.MovementBase] = S(0x0ED),      // the movement tpov_0151:25ea / :01ee; import: Curse 0xE4
        [CreatureField.LevelHighest] = S(0x0EE),      // view 0xA0; import: Curse 0xE5
        [CreatureField.LevelAtChange] = S(0x0EF),     // tpov_0164:0d6b; import: Curse 0xE6
        [CreatureField.DrainLevels] = S(0x0F0),       // import: Curse 0xE7
        [CreatureField.DrainHp] = S(0x0F1),           // import: Curse 0xE8
        [CreatureField.ThiefSkills] = S(0x0F3, 8),    // view 0xA5–0xAC; CHKPARTY; import: Curse 0xEA
        [CreatureField.EffectListPointer] = S(0x0FB, 4), // tpov_0151:28c8; zeroed by the loader
        [CreatureField.Npc] = S(0x0FF),               // ADDNPC morale; view 0xB8; import: Curse 0xF7
        [CreatureField.TreasureShare] = S(0x100),     // import: Curse 0xF8
        [CreatureField.Reserved86] = S(0x101, 2),     // import: Curse 0xF9–0xFA
        [CreatureField.Money] = S(0x103, 14),         // view 0xBB–0xC5; ROB tpov_007d:1d49 (the import does not copy money)
        [CreatureField.Levels] = S(0x111, 7),         // ADD EP 0x111–0x117; tpov_0164:0cf9; import: Curse 0x109, 7
        [CreatureField.LevelsOld] = S(0x118, 7),      // view 0xC9–0xD0 pairs; CHKPARTY; PARTYSTR; import: Curse 0x111, 7
        [CreatureField.Gender] = S(0x11F),            // view 0xD6; import: Curse 0x119
        [CreatureField.Alignment] = S(0x120),         // view 0xD8; import: Curse 0x11B
        [CreatureField.BaseAttacks] = S(0x121, 2),    // attacks left tpov_00c9:0df9 (0x121); round start (0x122); import: Curse 0x11C
        [CreatureField.BaseDice] = S(0x123, 2),       // import: Curse 0x11E
        [CreatureField.BaseSides] = S(0x125, 2),      // import: Curse 0x120
        [CreatureField.BaseBonus] = S(0x127, 2),      // import: Curse 0x122
        [CreatureField.AcBase] = S(0x129),            // import: Curse 0x124
        [CreatureField.StrBonusAllowed] = S(0x12A),   // import: Curse 0x125
        [CreatureField.RandomByte] = S(0x12B),        // ADDNPC: the monster id (tpov_00f8:25c3); import: Curse 0x126
        [CreatureField.Experience] = S(0x12C, 4),     // ADD EP; import: Curse 0x127
        [CreatureField.ItemUsability] = S(0x130),     // import: Curse 0x12B
        [CreatureField.HpRolled] = S(0x131),          // import: Curse 0x12C
        [CreatureField.ClericSlots] = S(0x132, 5),    // import: Curse 0x12D, 5 (0x137–0x138: levels 6 / 7, cleared by tpov_0164:062c below Wis 17 / 18)
        [CreatureField.DruidSlots] = S(0x139, 5),     // import: Curse 0x132, 5 (0x13E–0x146: no routine names or writes them; sotsb-party.md section 1)
        [CreatureField.MageSlots] = S(0x147, 5),      // import: Curse 0x137, 5 (0x14C–0x14D: levels 6 / 7, cleared by tpov_0164:07be below Int 12 / 14)
        [CreatureField.XpBase] = S(0x14E, 2),         // view 0xF7; import: Curse 0x13C
        [CreatureField.XpPerRolledHp] = S(0x150),     // view 0xF9; import: Curse 0x13E
        [CreatureField.PortraitHead] = S(0x151),      // import: Curse 0x13F
        [CreatureField.PortraitBody] = S(0x152),      // import: Curse 0x140
        [CreatureField.IconHead] = S(0x153),          // import: Curse 0x141
        [CreatureField.IconBody] = S(0x154),          // import: Curse 0x142
        [CreatureField.IconOrder] = S(0x155),         // tpov_00f8:2676 icon slot
        [CreatureField.IconSize] = S(0x156),          // import: Curse 0x144
        [CreatureField.IconColours] = S(0x157, 6),    // import: Curse 0x145, 6
        [CreatureField.ItemCount] = S(0x160),         // tpov_0151:2141 counts the list (0, + 1 per item); 16 is full (tpov_0100:150a, tpov_013c:1dc8)
        [CreatureField.ItemListPointer] = S(0x161, 4), // ROB tpov_007d:1e78; FINDITEM
        [CreatureField.ReadiedPointers] = S(0x165, 52), // weapon 0x165 (tpov_0151:3466), ammunition 0x191 / 0x195 (:34fd); import: Curse 0x151
        [CreatureField.HandsUsed] = S(0x199),         // import: Curse 0x185
        [CreatureField.SaveBonus] = S(0x19A),         // tpov_0145:1137; import: Curse 0x186
        [CreatureField.Encumbrance] = S(0x19B, 2),    // the movement cap tpov_0151:0396 (word)
        [CreatureField.NextPointer] = S(0x19D, 4),    // every list walk
        [CreatureField.CombatPointer] = S(0x1A1, 4),  // tpov_0151:2953 (combat mode)
        [CreatureField.Status] = S(0x1A6),            // tpov_0151:2953; view 0x100; import: Curse 0x195
        [CreatureField.InPlay] = S(0x1A7),            // tpov_0151:2953; DAMAGE's end test; view 0x100; import: Curse 0x196
        [CreatureField.Hostile] = S(0x1A8),           // view 0x10C; LOADMON's difficulty test; import: Curse 0x197
        [CreatureField.AutoCombat] = S(0x1A9),        // view 0x10C
        [CreatureField.Thac0] = S(0x1AA),             // PARTYSTR; import: Curse 0x199
        [CreatureField.Ac] = S(0x1AB),                // PARTYSTR; tpov_0145:0fcd; import: Curse 0x19A
        [CreatureField.AcRear] = S(0x1AC),            // the attacks tpov_00c9:11dd (0x1AB + flanked; backstab 0x1AC − 4); import: Curse 0x19B
        [CreatureField.Attacks] = S(0x1AD, 2),        // attacks left tpov_00c9:0df9; round start 0x1AE; import: Curse 0x19C
        [CreatureField.Dice] = S(0x1AF, 2),           // the damage tpov_00c9:014c (0x1AE + phase); import: Curse 0x19E
        [CreatureField.Sides] = S(0x1B1, 2),          // :014c (0x1B0 + phase); import: Curse 0x1A0
        [CreatureField.DamageBonus] = S(0x1B3, 2),    // :014c (0x1B2 + phase); import: Curse 0x1A2
        [CreatureField.Hp] = S(0x1B5),                // PARTYSTR; tpov_0151:2953; view 0x119; import: Curse 0x1A4
        [CreatureField.Movement] = S(0x1B6),          // CHKPARTY 0x9F; view 0x11B; import: Curse 0x1A5
    });

    /// <summary>
    /// Champions of Krynn v1.2, 409 bytes (docs/re/cok-records.md section 1). Placed by the character sheet
    /// <c>tpov_00a8:00a3</c> (status, gender, alignment, race, class, the Krynn bytes, the levels, XP, the readied
    /// pointers), the money panel <c>:0667</c>, the combat panel <c>:07bb</c>, the abilities <c>:0b50</c> and the $7C00
    /// view (docs/re/cok-view.md); fields only SotSB's order places are marked "by SotSB". Eight class levels (knight
    /// last) and eight old levels. The spell-prep byte, the cures, the known spells, the undead index, the random byte,
    /// the druid slots and the creature-type flags are placed by their CoK routines (s218, cok-records.md section 5).
    /// Absent: money (seven words at 0xEB, but CoK's coin kinds, silver first, not the kinds
    /// <see cref="CreatureField.Money"/> indexes).
    /// </summary>
    public static CreatureLayout Cok { get; } = new("CoK", 0x199, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x000, 16),          // the sheet; CHRDATA names
        [CreatureField.AbilitiesPermanent] = S(0x010, 6, 2), // the abilities tpov_00a8:0b50
        [CreatureField.Abilities] = S(0x011, 6, 2),   // :0b50
        [CreatureField.StrengthExceptional] = S(0x01C), // :0b50
        [CreatureField.StrengthExceptionalPermanent] = S(0x01D), // :0b50
        [CreatureField.SpellsMemorised] = S(0x01E, 58), // view writer k 0x20–0x59 → 0x1E–0x57
        [CreatureField.SpellPrepHours] = S(0x058),    // SotSB's 0x69: set by tpov_009a:0032 (0 / 4 / 6), cleared by :0635, counted down by tpov_00af:0d52
        [CreatureField.Thac0Base] = S(0x059),         // by SotSB (0x6A − 17)
        [CreatureField.Race] = S(0x05A),              // the sheet (× 0x10 + DS:1140); view 0x72
        [CreatureField.Class] = S(0x05B),             // the sheet (× 0x1B + DS:0F5A); view 0x73
        [CreatureField.KnightOrder] = S(0x05C),       // the sheet; tpov_00e6:371e
        [CreatureField.Deity] = S(0x05D),             // the sheet; tpov_00e6:371e
        [CreatureField.Robe] = S(0x05E),              // tpov_00e6:371e
        [CreatureField.CureDiseaseUses] = S(0x05F),   // SotSB's 0x6D: effect 0x6E's routine tpov_0065:3643, (knight level − 1) / 5 + 1
        [CreatureField.Age] = S(0x060, 2),            // by SotSB (0x6E − 14); CHRDATA ages 22–350
        [CreatureField.HpMax] = S(0x062),             // view 0x76
        [CreatureField.SpellsKnown] = S(0x062, 0x6C), // spell i at 0x62 + i, i = 1..0x6B (the slot gain sets them, tpov_00f7:0141)
        [CreatureField.SweepLevel] = S(0x0CE),        // by SotSB (0xE6 − 24)
        [CreatureField.Size] = S(0x0CF),              // by SotSB
        [CreatureField.Saves] = S(0x0D0, 5),          // by SotSB
        [CreatureField.MovementBase] = S(0x0D5),      // by SotSB
        [CreatureField.LevelHighest] = S(0x0D6),      // by SotSB
        [CreatureField.LevelAtChange] = S(0x0D7),     // by SotSB
        [CreatureField.DrainLevels] = S(0x0D8),       // by SotSB
        [CreatureField.DrainHp] = S(0x0D9),           // by SotSB
        [CreatureField.UndeadTurnIndex] = S(0x0DA),   // Curse's 0xE9: LOADMON counts it (tpov_003e:0559), turning compares it (tpov_0088:1518)
        [CreatureField.ThiefSkills] = S(0x0DB, 8),    // view 0xA5–0xAC
        [CreatureField.EffectListPointer] = S(0x0E3, 4), // by SotSB
        [CreatureField.Npc] = S(0x0E7),               // view 0xB8
        [CreatureField.TreasureShare] = S(0x0E8),     // by SotSB
        [CreatureField.Reserved86] = S(0x0E9, 2),     // by SotSB
        [CreatureField.SmallCoins] = S(0x0EB, 8),     // the money panel tpov_00a8:0667
        [CreatureField.Steel] = S(0x0F3, 2),
        [CreatureField.Gems] = S(0x0F5, 2),
        [CreatureField.Jewelry] = S(0x0F7, 2),
        [CreatureField.Levels] = S(0x0F9, 8),         // the sheet's level loop 0xF9 + i; view 0xCC / 0xCD / 0xD0
        [CreatureField.LevelsOld] = S(0x101, 8),      // the sheet's loop 0x101 + i; view 0xC9 pairs (0xFE, 0x106)
        [CreatureField.Gender] = S(0x109),            // the sheet; view 0xD6
        [CreatureField.Alignment] = S(0x10A),         // the sheet; view 0xD8
        [CreatureField.BaseAttacks] = S(0x10B, 2),    // by SotSB (0x121 − 22)
        [CreatureField.BaseDice] = S(0x10D, 2),       // by SotSB
        [CreatureField.BaseSides] = S(0x10F, 2),      // by SotSB
        [CreatureField.BaseBonus] = S(0x111, 2),      // by SotSB
        [CreatureField.AcBase] = S(0x113),            // by SotSB
        [CreatureField.StrBonusAllowed] = S(0x114),   // by SotSB
        [CreatureField.Experience] = S(0x116, 4),     // the sheet (U32); ADD EP +0x116
        [CreatureField.RandomByte] = S(0x115),        // SotSB's 0x12B: Random(256) at creation (tpov_00a4:078a), the monster id on load (tpov_009e:1933)
        [CreatureField.ItemUsability] = S(0x11A),     // tpov_00f7:0555: the sum of DS:38EA[class] (CokItemClassBits)
        [CreatureField.HpRolled] = S(0x11B),          // by SotSB
        [CreatureField.ClericSlots] = S(0x11C, 5),    // by SotSB; CHRDATA clerics hold 4 at 0x11C
        [CreatureField.DruidSlots] = S(0x121, 5),     // the ranger's gain 0x120 + i (tpov_00f7:02a9)
        [CreatureField.SpecialSlots] = S(0x126, 5),   // the row of class 2: cleared with the others (tpov_00f7:000f), never used; special spells are counted by deity (cok-camp.md section 3)
        [CreatureField.MageSlots] = S(0x12B, 5),      // CHRDATA mages hold 2 at 0x12B; the slot gain 0x12A + i, i = 1..5 (tpov_00f7:03a4); rangers 1–2 (:02ea)
        [CreatureField.XpBase] = S(0x130, 2),         // view 0xF7
        [CreatureField.XpPerRolledHp] = S(0x132),     // view 0xF9
        [CreatureField.PortraitHead] = S(0x133),      // by SotSB (0x151 − 30)
        [CreatureField.PortraitBody] = S(0x134),      // by SotSB
        [CreatureField.IconHead] = S(0x135),          // by SotSB
        [CreatureField.IconBody] = S(0x136),          // by SotSB
        [CreatureField.IconOrder] = S(0x137),         // by SotSB
        [CreatureField.IconSize] = S(0x138),          // by SotSB
        [CreatureField.IconColours] = S(0x139, 6),    // by SotSB; CHRDATA 91 a2 b3 c4 e6 f7
        [CreatureField.CreatureTypeFlags] = S(0x13F), // Curse's 0x14B place; combat tests bits 0x80, 0x04, 0x02 (tpov_0065:0a0c, :15ad, :3825)
        [CreatureField.TypeByte] = S(0x140),          // bit 0: tpov_0065:37a2
        [CreatureField.ItemCount] = S(0x142),         // by SotSB
        [CreatureField.ItemListPointer] = S(0x143, 4), // by SotSB
        [CreatureField.ReadiedPointers] = S(0x147, 52), // the sheet reads 0x147 and 0x14F
        [CreatureField.HandsUsed] = S(0x17B),         // by SotSB
        [CreatureField.SaveBonus] = S(0x17C),         // by SotSB
        [CreatureField.Encumbrance] = S(0x17D, 2),    // the combat panel tpov_00a8:07bb
        [CreatureField.NextPointer] = S(0x17F, 4),    // by SotSB
        [CreatureField.CombatPointer] = S(0x183, 4),  // by SotSB
        [CreatureField.MagicResistance] = S(0x187),   // EffectHandlers.CokI
        [CreatureField.Status] = S(0x188),            // the sheet (× 13 + DS:1330); view 0x100
        [CreatureField.InPlay] = S(0x189),            // view 0x100
        [CreatureField.Hostile] = S(0x18A),           // view 0x10C
        [CreatureField.AutoCombat] = S(0x18B),        // view 0x10C
        [CreatureField.Thac0] = S(0x18C),             // the combat panel
        [CreatureField.Ac] = S(0x18D),                // the combat panel
        [CreatureField.AcRear] = S(0x18E),            // by SotSB
        [CreatureField.Attacks] = S(0x18F, 2),        // by SotSB
        [CreatureField.Dice] = S(0x191, 2),           // the combat panel
        [CreatureField.Sides] = S(0x193, 2),          // the combat panel
        [CreatureField.DamageBonus] = S(0x195, 2),    // the combat panel
        [CreatureField.Hp] = S(0x197),                // view 0x119
        [CreatureField.Movement] = S(0x198),          // the combat panel; view 0x11B
    });

    /// <summary>Death Knights: where the caster part (.WIZ, 220 bytes) starts in our joined 436-byte record; the program
    /// keeps it apart, behind the far pointer rec 0xC2 (docs/re/survey-dkk.md section 5).</summary>
    public const int DkkCasterPart = 0xD8;

    /// <summary>
    /// Death Knights of Krynn v1.10, 436 bytes: the 216-byte character record followed by the 220-byte caster part (zeroes for a
    /// member without one: classes 2, 6, 0x0E). Placed by the program's import of a Champions character
    /// <c>tpov_005a:10d7</c> (docs/re/survey-dkk.md section 5): each field below is <see cref="Cok"/>'s field moved by the copy that
    /// holds it. Fields between the copies are absent until a routine places them. The program's own offsets: below
    /// 0xD8 as they are, caster offsets + 0xD8.
    /// </summary>
    public static CreatureLayout Dkk { get; } = new("DKK", 0x1B4, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x000, 16),          // import: CoK 0x00-0x1D
        [CreatureField.AbilitiesPermanent] = S(0x010, 6, 2),
        [CreatureField.Abilities] = S(0x011, 6, 2),
        [CreatureField.StrengthExceptional] = S(0x01C),
        [CreatureField.StrengthExceptionalPermanent] = S(0x01D),
        [CreatureField.SpellPrepHours] = S(0x01E),    // import: CoK 0x58-0x62 -> 0x1E
        [CreatureField.Thac0Base] = S(0x01F),
        [CreatureField.Race] = S(0x020),
        [CreatureField.Class] = S(0x021),
        [CreatureField.KnightOrder] = S(0x022),       // tpov_00cf:382c
        [CreatureField.Deity] = S(0x023),             // tpov_00cf:382c
        [CreatureField.Robe] = S(0x024),              // tpov_00cf:382c
        [CreatureField.CureDiseaseUses] = S(0x025),
        [CreatureField.Age] = S(0x026, 2),
        [CreatureField.HpMax] = S(0x028),
        [CreatureField.Size] = S(0x029),              // import: CoK 0xCF-0xD6 -> 0x29
        [CreatureField.Saves] = S(0x02A, 5),
        [CreatureField.MovementBase] = S(0x02F),
        [CreatureField.LevelHighest] = S(0x030),
        [CreatureField.UndeadTurnIndex] = S(0x031),   // import: CoK 0xDA-0xE5 -> 0x31
        [CreatureField.ThiefSkills] = S(0x032, 8),
        [CreatureField.EffectListPointer] = S(0x03A, 4),
        [CreatureField.Npc] = S(0x03E),
        [CreatureField.Steel] = S(0x03F, 2),          // import: CoK 0xF3-0x119 -> 0x3F; the weight tpov_00cf:0e46
        [CreatureField.Gems] = S(0x041, 2),
        [CreatureField.Jewelry] = S(0x043, 2),
        [CreatureField.Levels] = S(0x045, 8),
        [CreatureField.LevelsOld] = S(0x04D, 8),
        [CreatureField.Gender] = S(0x055),
        [CreatureField.Alignment] = S(0x056),
        [CreatureField.BaseAttacks] = S(0x057, 2),
        [CreatureField.BaseDice] = S(0x059, 2),
        [CreatureField.BaseSides] = S(0x05B, 2),
        [CreatureField.BaseBonus] = S(0x05D, 2),
        [CreatureField.AcBase] = S(0x05F),
        [CreatureField.StrBonusAllowed] = S(0x060),
        [CreatureField.RandomByte] = S(0x061),
        [CreatureField.Experience] = S(0x062, 4),
        [CreatureField.ItemUsability] = S(0x06B),     // import: CoK 0x11A-0x11B -> 0x6B
        [CreatureField.HpHighest] = S(0x06A),
        [CreatureField.HpRolled] = S(0x06C),
        [CreatureField.XpBase] = S(0x06D, 2),         // import: CoK 0x130-0x132 -> 0x6D
        [CreatureField.XpPerRolledHp] = S(0x06F),
        [CreatureField.IconHead] = S(0x070),          // import: CoK 0x135-0x140 -> 0x70
        [CreatureField.IconBody] = S(0x071),
        [CreatureField.IconOrder] = S(0x072),
        [CreatureField.IconSize] = S(0x073),
        [CreatureField.IconColours] = S(0x074, 6),
        [CreatureField.CreatureTypeFlags] = S(0x07A),
        [CreatureField.TypeByte] = S(0x07B),
        [CreatureField.ItemCount] = S(0x07C),         // import: CoK 0x142-0x187 -> 0x7C
        [CreatureField.ItemListPointer] = S(0x07D, 4),
        [CreatureField.ReadiedPointers] = S(0x081, 52),
        [CreatureField.HandsUsed] = S(0x0B5),
        [CreatureField.SaveBonus] = S(0x0B6),
        [CreatureField.Encumbrance] = S(0x0B7, 2),
        [CreatureField.NextPointer] = S(0x0B9, 4),
        [CreatureField.CombatPointer] = S(0x0BD, 4),
        [CreatureField.MagicResistance] = S(0x0C1),   // import: CoK 0x187, the last byte of that copy
        [CreatureField.Status] = S(0x0C7),            // import: CoK 0x188-0x198 -> 0xC7
        [CreatureField.InPlay] = S(0x0C8),
        [CreatureField.Hostile] = S(0x0C9),
        [CreatureField.AutoCombat] = S(0x0CA),
        [CreatureField.Thac0] = S(0x0CB),
        [CreatureField.Ac] = S(0x0CC),
        [CreatureField.AcRear] = S(0x0CD),
        [CreatureField.Attacks] = S(0x0CE, 2),
        [CreatureField.Dice] = S(0x0D0, 2),
        [CreatureField.Sides] = S(0x0D2, 2),
        [CreatureField.DamageBonus] = S(0x0D4, 2),
        [CreatureField.Hp] = S(0x0D6),
        [CreatureField.Movement] = S(0x0D7),
        [CreatureField.SpellsMemorised] = S(DkkCasterPart, 74),        // caster 0x00
        [CreatureField.SpellsKnown] = S(DkkCasterPart + 0x49, 0x73),   // spell i at caster 0x49 + i, i = 1..0x72
        [CreatureField.ClericSlots] = S(DkkCasterPart + 0xBC, 8),      // four lists of 8 levels
        [CreatureField.DruidSlots] = S(DkkCasterPart + 0xC4, 8),
        [CreatureField.SpecialSlots] = S(DkkCasterPart + 0xCC, 8),     // cleared by tpov_00e5:0000, filled by no class; read only by index with the other lists (sheet, drain)
        [CreatureField.MageSlots] = S(DkkCasterPart + 0xD4, 8),
    });

    /// <summary>
    /// Pools of Darkness v1.10, 510 bytes (docs/re/pod-records.md section 1). Pinned by the program's import of a Silver
    /// Blades character, <c>tpov_006e:10ba</c> (GAME.OVR 0x11903): thirteen block copies SotSB offset → PoD offset
    /// (<c>:1289</c>–<c>:13e8</c>), so each field below is <see cref="Sotsb"/>'s field moved; the rest by the cast
    /// (<c>tpov_00ec:186d</c>: memorised spells) and the monster loader (<c>tpov_006e:1cf0</c>: the item list). Fields
    /// the import does not copy and no read routine places are absent: money (three words, platinum / gems / jewelry,
    /// not the seven coin kinds <see cref="CreatureField.Money"/> indexes), the drain bytes, the strength-bonus byte,
    /// the sweep level (SotSB 0xE6 lands on 0x128, the known-spell byte of spell 0x76), the portraits, the monster XP fields, the
    /// undead type byte 0x13A (<see cref="PodRecord.Undead"/>).
    /// </summary>
    public static CreatureLayout Pod { get; } = new("PoD", 0x1FE, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.Name] = S(0x000, 16),          // import: SotSB 0x00–0x1D → 0x00 (30 bytes)
        [CreatureField.AbilitiesPermanent] = S(0x010, 6, 2),
        [CreatureField.Abilities] = S(0x011, 6, 2),
        [CreatureField.StrengthExceptional] = S(0x01C),
        [CreatureField.StrengthExceptionalPermanent] = S(0x01D),
        [CreatureField.SpellsMemorised] = S(0x01E, 141), // the cast tpov_00ec:186d: 0x1E + i, i = 0..0x8C (not copied by the import)
        [CreatureField.SpellPrepHours] = S(0x0AB),    // import: SotSB 0x69–0xE6 → 0xAB (0x7E bytes)
        [CreatureField.Thac0Base] = S(0x0AC),         // import: SotSB 0x6A
        [CreatureField.Race] = S(0x0AD),              // import: SotSB 0x6B, then − 1 (PoD's numbering: 5 = human, :1476)
        [CreatureField.Class] = S(0x0AE),             // import: SotSB 0x6C
        [CreatureField.CureDiseaseUses] = S(0x0AF),   // import: SotSB 0x6D
        [CreatureField.Age] = S(0x0B0, 2),            // import: SotSB 0x6E
        [CreatureField.HpMax] = S(0x0B2),             // import: SotSB 0x70; the import's HP recount reads 0xB2 (:14c4)
        [CreatureField.SpellsKnown] = S(0x0B2, 0x7F), // spell i at 0xB2 + i, i = 1..0x7E (import: SotSB 0x70 + i, i = 1..0x75; the magic-user's book tpov_0075:21ee writes ids up to 0x7E, 0x128 / 0x129 for 0x76 / 0x77, as GBC has it)
        [CreatureField.Size] = S(0x131),              // import: SotSB 0xE7–0xEF → 0x131 (9 bytes)
        [CreatureField.Saves] = S(0x132, 5),          // import: SotSB 0xE8
        [CreatureField.MovementBase] = S(0x137),      // import: SotSB 0xED
        [CreatureField.LevelHighest] = S(0x138),      // import: SotSB 0xEE
        [CreatureField.LevelAtChange] = S(0x139),     // import: SotSB 0xEF; a human's is set to the highest old level (:146d)
        [CreatureField.ThiefSkills] = S(0x13B, 8),    // import: SotSB 0xF2–0x102 → 0x13A (17 bytes)
        [CreatureField.EffectListPointer] = S(0x143, 4), // import: zeroed (:1411)
        [CreatureField.Npc] = S(0x147),               // import: SotSB 0xFF
        [CreatureField.TreasureShare] = S(0x148),     // import: SotSB 0x100
        [CreatureField.Reserved86] = S(0x149, 2),     // import: SotSB 0x101
        [CreatureField.Levels] = S(0x151, 7),         // import: SotSB 0x10B–0x11E → 0x14B (20 bytes: money words, levels, old levels)
        [CreatureField.LevelsOld] = S(0x158, 7),      // import: SotSB 0x118; the human test reads 0x158 + i, i = 0..6
        [CreatureField.LevelsHighest] = S(0x15F, 7),  // PodRestoration
        [CreatureField.Gender] = S(0x166),            // import: SotSB 0x11F–0x129 → 0x166 (11 bytes)
        [CreatureField.Alignment] = S(0x167),
        [CreatureField.BaseAttacks] = S(0x168, 2),
        [CreatureField.BaseDice] = S(0x16A, 2),
        [CreatureField.BaseSides] = S(0x16C, 2),
        [CreatureField.BaseBonus] = S(0x16E, 2),
        [CreatureField.AcBase] = S(0x170),
        [CreatureField.RandomByte] = S(0x171),        // import: SotSB 0x12B–0x12F → 0x171 (5 bytes)
        [CreatureField.Experience] = S(0x172, 4),
        [CreatureField.ExperienceHighest] = S(0x176, 4), // PodRestoration
        [CreatureField.HpHighest] = S(0x17A),         // the level drain tpov_007c:24f9
        [CreatureField.ItemUsability] = S(0x17B),     // import: SotSB 0x130–0x138 → 0x17B (9 bytes)
        [CreatureField.HpRolled] = S(0x17C),          // the import adds the HP recount's loss here (:1503)
        [CreatureField.ClericSlots] = S(0x17D, 7),    // SotSB 0x132, 5 + levels 6 / 7 (0x137–0x138)
        [CreatureField.DruidSlots] = S(0x186, 5),     // import: SotSB 0x139–0x13F → 0x186 (7 bytes)
        [CreatureField.MageSlots] = S(0x18F, 7),      // import: SotSB 0x147–0x14E → 0x18F (8 bytes; 0x196 = SotSB 0x14E, the level-8 slot byte: MageCut tpov_0102:06d7 clears it, nothing reads it (s215 byte scan); name only)
        [CreatureField.IconHead] = S(0x19A),          // import: SotSB 0x153–0x15E → 0x19A (12 bytes)
        [CreatureField.IconBody] = S(0x19B),
        [CreatureField.IconOrder] = S(0x19C),
        [CreatureField.IconSize] = S(0x19D),
        [CreatureField.IconColours] = S(0x19E, 6),
        [CreatureField.ItemCount] = S(0x1A6),         // import: SotSB 0x160–0x1A5 → 0x1A6 (70 bytes)
        [CreatureField.ItemListPointer] = S(0x1A7, 4), // monster loader tpov_006e:1cfc; import: zeroed
        [CreatureField.ReadiedPointers] = S(0x1AB, 52),
        [CreatureField.HandsUsed] = S(0x1DF),
        [CreatureField.SaveBonus] = S(0x1E0),
        [CreatureField.Encumbrance] = S(0x1E1, 2),
        [CreatureField.NextPointer] = S(0x1E3, 4),    // import: zeroed
        [CreatureField.CombatPointer] = S(0x1E7, 4),  // import: zeroed
        [CreatureField.Status] = S(0x1ED),            // import: SotSB 0x1A6–0x1B6 → 0x1ED (17 bytes)
        [CreatureField.InPlay] = S(0x1EE),
        [CreatureField.Hostile] = S(0x1EF),
        [CreatureField.AutoCombat] = S(0x1F0),
        [CreatureField.Thac0] = S(0x1F1),
        [CreatureField.Ac] = S(0x1F2),
        [CreatureField.AcRear] = S(0x1F3),
        [CreatureField.Attacks] = S(0x1F4, 2),
        [CreatureField.Dice] = S(0x1F6, 2),
        [CreatureField.Sides] = S(0x1F8, 2),
        [CreatureField.DamageBonus] = S(0x1FA, 2),
        [CreatureField.Hp] = S(0x1FC),
        [CreatureField.Movement] = S(0x1FD),
    });

    /// <summary>
    /// The Dark Queen of Krynn v1.1, 414 bytes (docs/re/dqk-ecl.md section 2). Pinned by the VM's window routines
    /// (DQK.EXE file 0x406CD, 0x41E1E), LOADMON's builder 0x42CBC, DAMAGE, ADDEXP and ADDNPC; the fields no VM routine touches
    /// are placed by the community's record map (gbc.zorbus.net, survey-dqk.md section 6), which agrees everywhere the program
    /// was read. Race, class, gender, alignment, status and hostile are words with values below 256: the field is the low
    /// byte. The name is a C string. The known spells are 128 bits at 0x157 (<see cref="DqkRecord.KnownSpells"/>), not a byte
    /// per spell, so <see cref="CreatureField.SpellsKnown"/> is absent.
    /// </summary>
    public static CreatureLayout Dqk { get; } = new("DQK", 0x19E, new Dictionary<CreatureField, CreatureSlot>
    {
        [CreatureField.NextPointer] = S(0x000, 4),
        [CreatureField.EffectListPointer] = S(0x004, 4),
        [CreatureField.ItemListPointer] = S(0x008, 4),
        [CreatureField.ReadiedPointers] = S(0x00C, 52),
        [CreatureField.CombatPointer] = S(0x040, 4),
        [CreatureField.Experience] = S(0x044, 4),     // ADDEXP 0x434A0
        [CreatureField.ExperienceHighest] = S(0x048, 4), // this and the fields marked "import": Death Knights' byte moved by 0x33EC5 (DqkDkkImport.Moves)
        [CreatureField.Steel] = S(0x04C, 2),          // window 0x14B-0x150, ROB 0x4150F
        [CreatureField.Gems] = S(0x04E, 2),
        [CreatureField.Jewelry] = S(0x050, 2),
        [CreatureField.Age] = S(0x052, 2),            // window 0xB0
        [CreatureField.XpBase] = S(0x054, 2),
        [CreatureField.Encumbrance] = S(0x056, 2),
        [CreatureField.Race] = S(0x058),              // window 0xAD
        [CreatureField.Class] = S(0x05A),             // window 0xAE
        [CreatureField.UndeadTurnIndex] = S(0x05C),   // LOADMON's builder 0x42D8F
        [CreatureField.Gender] = S(0x060),            // window 0x166
        [CreatureField.Alignment] = S(0x062),         // window 0x167
        [CreatureField.Status] = S(0x064),            // window 0x1ED
        [CreatureField.Hostile] = S(0x066),           // window 0x1EF
        [CreatureField.Name] = S(0x068, 16),          // the text store 0x41D0E: 15 characters and a 0
        [CreatureField.AbilitiesPermanent] = S(0x078, 6, 2), // window 0x10-0x1B; the sheet 0x5D644 draws the odd byte
        [CreatureField.Abilities] = S(0x079, 6, 2),
        [CreatureField.StrengthExceptional] = S(0x084),      // the sheet 0x5D5AB: drawn beside the current strength 0x79
        [CreatureField.StrengthExceptionalPermanent] = S(0x085),
        [CreatureField.SpellPrepHours] = S(0x086),    // import: Death Knights 0x1E
        [CreatureField.Thac0Base] = S(0x087),
        [CreatureField.CureDiseaseUses] = S(0x088),
        [CreatureField.HpMax] = S(0x089),             // window 0xB2
        [CreatureField.Size] = S(0x08A),
        [CreatureField.Saves] = S(0x08B, 5),          // the save 0x8576
        [CreatureField.MovementBase] = S(0x090),      // window 0x137
        [CreatureField.LevelHighest] = S(0x091),
        [CreatureField.LevelAtChange] = S(0x092),
        [CreatureField.ThiefSkills] = S(0x093, 8),    // window 0x13B-0x142
        [CreatureField.Npc] = S(0x09B),               // ADDNPC 0x43388
        [CreatureField.LevelsHighest] = S(0x09E, 7),  // import: 0x4D; the restoration compares it with 0xA5 (ov09, ov10)
        [CreatureField.Levels] = S(0x0A5, 7),         // window 0x151-0x157: cleric, knight, fighter, paladin, ranger, mage, thief
        [CreatureField.LevelsOld] = S(0x0AC, 7),      // window 0x158-0x15E
        [CreatureField.BaseAttacks] = S(0x0B3, 2),
        [CreatureField.BaseDice] = S(0x0B5, 2),
        [CreatureField.BaseSides] = S(0x0B7, 2),
        [CreatureField.BaseBonus] = S(0x0B9, 2),
        [CreatureField.AcBase] = S(0x0BB),            // window 0x170
        [CreatureField.StrBonusAllowed] = S(0x0BC),   // import: 0x60
        [CreatureField.RandomByte] = S(0x0BD),        // import: 0x61; the monster id of an NPC that joined (0x359E6)
        [CreatureField.HpHighest] = S(0x0BE),
        [CreatureField.ItemUsability] = S(0x0BF),
        [CreatureField.HpRolled] = S(0x0C0),
        [CreatureField.IconHead] = S(0x0C3),          // import: 0x70
        [CreatureField.IconBody] = S(0x0C4),
        [CreatureField.IconOrder] = S(0x0C5),         // LOADMON's builder 0x42DD9
        [CreatureField.IconSize] = S(0x0C6),          // import: 0x73; creation writes 1 or 2 (ov05)
        [CreatureField.CreatureTypeFlags] = S(0x0C7), // import: 0x7A
        [CreatureField.TypeByte] = S(0x0C8),          // import: 0x7B
        [CreatureField.ItemCount] = S(0x0C9),
        [CreatureField.HandsUsed] = S(0x0CA),
        [CreatureField.SaveBonus] = S(0x0CB),
        [CreatureField.MagicResistance] = S(0x0CC),   // window 0x1EB
        [CreatureField.SpellsMemorised] = S(0x0CE, 137), // window 0x1E-0xAA, SPELL 0x432A0: 0xCE + i, i = 0..0x88
        [CreatureField.ClericSlots] = S(0x167, 7),
        [CreatureField.DruidSlots] = S(0x170, 3),
        [CreatureField.MageSlots] = S(0x179, 9),
        [CreatureField.SpecialSlots] = S(0x182, 9),   // import: 0xCC; cleared with the others (0x61ED7)
        [CreatureField.InPlay] = S(0x18B),            // window write 0x1ED
        [CreatureField.AutoCombat] = S(0x18C),
        [CreatureField.Thac0] = S(0x18D),
        [CreatureField.Ac] = S(0x18E),
        [CreatureField.AcRear] = S(0x18F),
        [CreatureField.Attacks] = S(0x190, 2),
        [CreatureField.Dice] = S(0x192, 2),
        [CreatureField.Sides] = S(0x194, 2),
        [CreatureField.DamageBonus] = S(0x196, 2),
        [CreatureField.Hp] = S(0x198),                // window 0x1FC
        [CreatureField.Movement] = S(0x199),
        [CreatureField.KnightOrder] = S(0x19A),       // window 0xC8
        [CreatureField.Deity] = S(0x19B),             // window 0xC9 (a word)
        [CreatureField.Robe] = S(0x19D),              // window 0xCA
    });
}

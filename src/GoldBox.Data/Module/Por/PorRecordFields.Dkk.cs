using GoldBox.Core.Ecl;

namespace GoldBox.Data.Module.Por;

public static partial class PorRecordFields
{
    /// <summary>
    /// Death Knights of Krynn's joined 436-byte creature record (docs/re/dkk-records.md; <see cref="DkkRecord"/>): the 216-byte
    /// <c>.GAM</c> / <c>MON1CHA</c> record, then the 220-byte <c>.WIZ</c> / <c>MON1WIZ</c> caster part, with Champions' keys
    /// (<see cref="CokCreature"/>) wherever the field is the same. Champions' silver to platinum, portrait, level at change and
    /// drain bytes are gone. Raw only: the far pointers (0x3A effects, 0x7D items, 0x81-0xB4 readied items, 0xB9 next, 0xBD
    /// combat, 0xC2 caster part).
    /// </summary>
    public static RecordFieldCodec DkkCreature { get; } = new(DkkRecord.Size,
    [
        new("name", 0x00, FieldType.PString, 16),
        U8("abilities.base.str", 0x10), U8("abilities.str", 0x11), U8("abilities.base.int", 0x12), U8("abilities.int", 0x13), U8("abilities.base.wis", 0x14), U8("abilities.wis", 0x15),
        U8("abilities.base.dex", 0x16), U8("abilities.dex", 0x17), U8("abilities.base.con", 0x18), U8("abilities.con", 0x19), U8("abilities.base.cha", 0x1A), U8("abilities.cha", 0x1B),
        U8("abilities.str_exc", 0x1C), U8("abilities.base.str_exc", 0x1D),
        U8("spells.camp_hours_code", 0x1E),
        new("thac0_base", 0x1F, FieldType.Sixty),
        U8("race", 0x20), U8("class", 0x21),
        U8("knight_order", 0x22), U8("deity", 0x23), U8("robe", 0x24), U8("cure_disease_uses", 0x25),
        new("age", 0x26, FieldType.U16),
        U8("hp.max", 0x28),
        U8("size", 0x29),
        U8("saves.paralyzation_poison_death", 0x2A), U8("saves.petrification_polymorph", 0x2B),
        U8("saves.rod_staff_wand", 0x2C), U8("saves.breath_weapon", 0x2D), U8("saves.spell", 0x2E),
        U8("movement_base", 0x2F), U8("level_highest", 0x30),
        S8("monster.undead_turn_index", 0x31),
        U8("thief_skills.pick_pockets", 0x32), U8("thief_skills.open_locks", 0x33),
        U8("thief_skills.find_remove_traps", 0x34), U8("thief_skills.move_silently", 0x35),
        U8("thief_skills.hide_in_shadows", 0x36), U8("thief_skills.hear_noise", 0x37),
        U8("thief_skills.climb_walls", 0x38), U8("thief_skills.read_languages", 0x39),
        U8("npc.raw", 0x3E),
        new("money.steel", 0x3F, FieldType.U16), new("money.gems", 0x41, FieldType.U16), new("money.jewelry", 0x43, FieldType.U16),
        S8("levels.cleric", 0x45), S8("levels.druid", 0x46), S8("levels.fighter", 0x47), S8("levels.paladin", 0x48),
        S8("levels.ranger", 0x49), S8("levels.magic-user", 0x4A), S8("levels.thief", 0x4B), S8("levels.knight", 0x4C),
        S8("levels_old.cleric", 0x4D), S8("levels_old.druid", 0x4E), S8("levels_old.fighter", 0x4F), S8("levels_old.paladin", 0x50),
        S8("levels_old.ranger", 0x51), S8("levels_old.magic-user", 0x52), S8("levels_old.thief", 0x53), S8("levels_old.knight", 0x54),
        U8("gender", 0x55), U8("alignment", 0x56),
        U8("attacks.primary.attacks_x2", 0x57), U8("attacks.secondary.attacks_x2", 0x58),
        U8("attacks.primary.dice", 0x59), U8("attacks.secondary.dice", 0x5A),
        U8("attacks.primary.sides", 0x5B), U8("attacks.secondary.sides", 0x5C),
        S8("attacks.primary.bonus", 0x5D), S8("attacks.secondary.bonus", 0x5E),
        new("ac_base", 0x5F, FieldType.Sixty),
        U8("attacks.str_bonus_allowed", 0x60),
        U8("byte_0xAB", 0x61),
        new("xp", 0x62, FieldType.U32), new("xp_highest", 0x66, FieldType.U32), U8("hp.highest", 0x6A),
        U8("item_usability_mask", 0x6B),
        U8("hp.rolled", 0x6C),
        new("monster.xp_base", 0x6D, FieldType.U16), U8("monster.xp_per_rolled_hp", 0x6F),
        U8("icon.head", 0x70), U8("icon.body", 0x71), U8("icon.order", 0x72), U8("icon.size", 0x73),
        new("icon.colors", 0x74, FieldType.Bytes, 6),
        U8("creature_type_flags", 0x7A), U8("creature_type_flags2", 0x7B),
        U8("item_count", 0x7C),
        U8("derived.hands_used", 0xB5), S8("derived.save_bonus", 0xB6), new("derived.encumbrance", 0xB7, FieldType.U16),
        U8("magic_resistance", 0xC1),
        U8("able_to_train", 0xC6),
        U8("combat.status", 0xC7), U8("combat.in_play", 0xC8), S8("combat.hostile", 0xC9), U8("combat.autocombat", 0xCA),
        new("derived.thac0", 0xCB, FieldType.Sixty), new("derived.ac", 0xCC, FieldType.Sixty), new("derived.ac_rear", 0xCD, FieldType.Sixty),
        U8("derived.attacks.primary.attacks_x2", 0xCE), U8("derived.attacks.secondary.attacks_x2", 0xCF),
        U8("derived.attacks.primary.dice", 0xD0), U8("derived.attacks.secondary.dice", 0xD1),
        U8("derived.attacks.primary.sides", 0xD2), U8("derived.attacks.secondary.sides", 0xD3),
        S8("derived.attacks.primary.bonus", 0xD4), S8("derived.attacks.secondary.bonus", 0xD5),
        U8("hp.current", 0xD6), U8("derived.movement", 0xD7),
        // the caster part: caster offset + 0xD8
        new("spells.memorized", 0xD8, FieldType.Bytes, 74),       // caster 0x00
        new("spells.known", 0x122, FieldType.Bytes, 0x72),        // caster 0x49 + id, ids 1..0x72
        new("spells.slots.cleric", 0x194, FieldType.Bytes, 8),    // caster 0xBC
        new("spells.slots.druid", 0x19C, FieldType.Bytes, 8),     // caster 0xC4
        new("spells.slots.list3", 0x1A4, FieldType.Bytes, 8),     // caster 0xCC: cleared and shown, no class fills it
        new("spells.slots.magic-user", 0x1AC, FieldType.Bytes, 8), // caster 0xD4
    ]);
}

using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights' joined character record (docs/re/dkk-records.md): the join and split of its two parts, and the module's
/// field names against the engine's layout.</summary>
public sealed class DkkRecordTests
{
    private static byte[] Filled(int size, byte seed) => [.. Enumerable.Range(0, size).Select(i => (byte)(i * 7 + seed))];

    [Fact]
    public void Join_and_split_give_the_parts_back()
    {
        byte[] character = Filled(DkkRecord.CharacterSize, 3), caster = Filled(DkkRecord.CasterSize, 11);
        var r = DkkRecord.Join(character, caster);
        Assert.Equal(CreatureLayout.Dkk.RecordSize, r.Length);
        var (c, w) = DkkRecord.Split(r);
        Assert.Equal(character, c);
        Assert.Equal(caster, w);
    }

    [Fact]
    public void Without_a_caster_part_the_pointer_and_the_bytes_are_clear()
    {
        var r = DkkRecord.Join(Filled(DkkRecord.CharacterSize, 3), []);
        Assert.False(DkkRecord.HasCaster(r));
        Assert.All(r[DkkRecord.CharacterSize..], b => Assert.Equal(0, b));
        Assert.Null(DkkRecord.Split(r).Caster);
    }

    [Fact]
    public void A_nil_pointer_is_set_when_a_part_was_read()
    {
        var r = DkkRecord.Join(new byte[DkkRecord.CharacterSize], new byte[DkkRecord.CasterSize]);
        Assert.True(DkkRecord.HasCaster(r)); // an all-zero part is still a part
        Assert.NotNull(DkkRecord.Split(r).Caster);
        DkkRecord.SetCaster(r, false);
        Assert.Null(DkkRecord.Split(r).Caster);
        DkkRecord.SetCaster(r, true);
        Assert.NotNull(DkkRecord.Split(r).Caster);
    }

    [Fact]
    public void Wrong_sizes_are_refused()
    {
        Assert.Throws<FormatException>(() => DkkRecord.Join(new byte[215], []));
        Assert.Throws<FormatException>(() => DkkRecord.Join(new byte[216], new byte[219]));
        Assert.Throws<FormatException>(() => DkkRecord.Split(new byte[216]));
    }

    /// <summary>One record written through the engine's layout and read through the module's names, field by field.</summary>
    [Fact]
    public void The_modules_names_sit_on_the_layouts_fields()
    {
        (CreatureField Field, string Name)[] pairs =
        [
            (CreatureField.SpellPrepHours, "spells.camp_hours_code"),
            (CreatureField.Race, "race"),
            (CreatureField.Class, "class"),
            (CreatureField.CureDiseaseUses, "cure_disease_uses"),
            (CreatureField.Age, "age"),
            (CreatureField.HpMax, "hp.max"),
            (CreatureField.Size, "size"),
            (CreatureField.MovementBase, "movement_base"),
            (CreatureField.LevelHighest, "level_highest"),
            (CreatureField.UndeadTurnIndex, "monster.undead_turn_index"),
            (CreatureField.Npc, "npc.raw"),
            (CreatureField.Gender, "gender"),
            (CreatureField.Alignment, "alignment"),
            (CreatureField.StrBonusAllowed, "attacks.str_bonus_allowed"),
            (CreatureField.RandomByte, "byte_0xAB"),
            (CreatureField.Experience, "xp"),
            (CreatureField.ItemUsability, "item_usability_mask"),
            (CreatureField.HpRolled, "hp.rolled"),
            (CreatureField.XpBase, "monster.xp_base"),
            (CreatureField.XpPerRolledHp, "monster.xp_per_rolled_hp"),
            (CreatureField.IconHead, "icon.head"),
            (CreatureField.IconSize, "icon.size"),
            (CreatureField.CreatureTypeFlags, "creature_type_flags"),
            (CreatureField.ItemCount, "item_count"),
            (CreatureField.HandsUsed, "derived.hands_used"),
            (CreatureField.SaveBonus, "derived.save_bonus"),
            (CreatureField.Encumbrance, "derived.encumbrance"),
            (CreatureField.Status, "combat.status"),
            (CreatureField.InPlay, "combat.in_play"),
            (CreatureField.Hostile, "combat.hostile"),
            (CreatureField.AutoCombat, "combat.autocombat"),
            (CreatureField.Hp, "hp.current"),
            (CreatureField.Movement, "derived.movement"),
        ];
        foreach (var (field, name) in pairs)
            Check(field, name);
    }

    private static void Check(CreatureField field, string name)
    {
        var r = new byte[DkkRecord.Size];
        r[CreatureLayout.Dkk.Slot(field)!.Value.Offset] = 5;
        System.Text.Json.Nodes.JsonNode node = PorRecordFields.DkkCreature.Decode(r);
        foreach (var part in name.Split('.'))
            node = node[part]!;
        Assert.Equal(name + "=5", $"{name}={node.ToJsonString()}");
    }

    [Fact]
    public void Decoded_fields_encode_back_over_any_bytes()
    {
        var r = DkkRecord.Join(Filled(DkkRecord.CharacterSize, 1), Filled(DkkRecord.CasterSize, 2));
        r[0] = 5; // a string[15] length
        Assert.Equal(r, PorRecordFields.DkkCreature.Encode(PorRecordFields.DkkCreature.Decode(r), r));
    }

    /// <summary>No old classes in Death Knights' record: Curse's dual-class test must not read its other fields.</summary>
    [Fact]
    public void A_record_has_no_second_class()
    {
        var c = new EclCharacter(Enumerable.Repeat((byte)7, CreatureLayout.Dkk.RecordSize).ToArray(), CreatureLayout.Dkk.RecordSize, CreatureLayout.Dkk);
        c[0xE6 % CreatureLayout.Dkk.RecordSize] = 0;
        Assert.Equal(0, EclMemory.CotabSecondClassActive(c));
    }
}

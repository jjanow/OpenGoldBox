using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Por;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Tests;

/// <summary>
/// The creature layouts (docs/multi-game.md "The plan" 3): PoR's against the module's field table, Curse's against the
/// character manager's Curse codec and against every shipped Curse record, and PoR routines reading Curse records.
/// </summary>
public class CreatureLayoutTests
{
    /// <summary>The module's PoR creature keys → the layout's field and element.</summary>
    private static readonly (string Key, CreatureRef Field)[] PorKeys =
    [
        ("name", F.Name), ("abilities.str", F.Abilities + 0), ("abilities.int", F.Abilities + 1),
        ("abilities.wis", F.Abilities + 2), ("abilities.dex", F.Abilities + 3), ("abilities.con", F.Abilities + 4),
        ("abilities.cha", F.Abilities + 5), ("abilities.str_exc", F.StrengthExceptional),
        ("spells.memorized", F.SpellsMemorised), ("spells.camp_hours_code", F.SpellPrepHours), ("thac0_base", F.Thac0Base),
        ("race", F.Race), ("class", F.Class), ("age", F.Age), ("hp.max", F.HpMax), ("spells.known", F.SpellsKnown + 1),
        ("derived.sweep_level", F.SweepLevel), ("size", F.Size), ("saves.paralyzation_poison_death", F.Saves + 0),
        ("saves.spell", F.Saves + 4), ("movement_base", F.MovementBase), ("level_highest", F.LevelHighest),
        ("drain.levels", F.DrainLevels), ("drain.hp", F.DrainHp), ("monster.undead_turn_index", F.UndeadTurnIndex),
        ("thief_skills.pick_pockets", F.ThiefSkills + 0), ("thief_skills.read_languages", F.ThiefSkills + 7),
        ("reserved.0x83", F.Unused83), ("npc.raw", F.Npc), ("npc.share_raw", F.TreasureShare),
        ("money.copper", F.Money + 0), ("money.gold", F.Money + 6), ("money.jewelry", F.Money + 12),
        ("levels.cleric", F.Levels + 0), ("levels.magic-user", F.Levels + 5), ("levels.monk", F.Levels + 7),
        ("gender", F.Gender), ("monster.creature_type", F.CreatureType), ("alignment", F.Alignment),
        ("attacks.primary.attacks_x2", F.BaseAttacks + 0), ("attacks.secondary.attacks_x2", F.BaseAttacks + 1),
        ("attacks.primary.dice", F.BaseDice), ("attacks.primary.sides", F.BaseSides), ("attacks.secondary.bonus", F.BaseBonus + 1),
        ("ac_base", F.AcBase), ("attacks.str_bonus_allowed", F.StrBonusAllowed), ("byte_0xAB", F.RandomByte),
        ("xp", F.Experience), ("item_usability_mask", F.ItemUsability), ("hp.rolled", F.HpRolled),
        ("monster.xp_base", F.XpBase), ("monster.xp_per_rolled_hp", F.XpPerRolledHp), ("portrait.head", F.PortraitHead),
        ("portrait.body", F.PortraitBody), ("icon.head", F.IconHead), ("icon.body", F.IconBody), ("icon.order", F.IconOrder),
        ("icon.size", F.IconSize), ("icon.colors", F.IconColours), ("item_count", F.ItemCount),
        ("derived.hands_used", F.HandsUsed), ("derived.save_bonus", F.SaveBonus), ("derived.encumbrance", F.Encumbrance),
        ("combat.status", F.Status), ("combat.in_play", F.InPlay), ("combat.hostile", F.Hostile),
        ("combat.autocombat", F.AutoCombat), ("derived.thac0", F.Thac0), ("derived.ac", F.Ac), ("derived.ac_rear", F.AcRear),
        ("derived.attacks.primary.attacks_x2", F.Attacks), ("derived.attacks.secondary.dice", F.Dice + 1),
        ("derived.attacks.primary.sides", F.Sides), ("derived.attacks.secondary.bonus", F.DamageBonus + 1),
        ("hp.current", F.Hp), ("derived.movement", F.Movement),
    ];

    [Fact]
    public void Pors_layout_matches_the_module_field_table()
    {
        foreach (var codec in new[] { (PorRecordFields.Creature, CreatureLayout.Por), (PorRecordFields.CotabCreature, CreatureLayout.Cotab) })
        {
            var at = codec.Item1.Fields.ToDictionary(f => f.Name, f => f.Offset);
            foreach (var (key, field) in PorKeys)
                Assert.True(at[key] == codec.Item2.Offset(field), $"{codec.Item2.Name} {key}: table 0x{at[key]:X}, layout 0x{codec.Item2.Offset(field):X}");
        }
        Assert.Equal(0x11D, CreatureLayout.Por.RecordSize);
        Assert.Same(CreatureLayout.Por, new EclCharacter().Layout);
        Assert.Same(CreatureLayout.Cotab, new EclCharacter(null, 0x1A6).Layout);
        Assert.Same(CreatureLayout.Sotsb, new EclCharacter(null, EclCharacter.SotsbRecordSize).Layout);
    }

    [Fact]
    public void Pors_layout_covers_every_byte_once_but_the_shared_hp_max_byte()
    {
        var seen = new int[0x11D];
        foreach (var f in F.All)
            if (CreatureLayout.Por.Slot(f) is { } s)
                for (int i = 0; i < s.Count; i++)
                    seen[s.Offset + i * s.Stride]++;
        // The spell book is indexed by id from 0x32 (hp.max): byte 0x32 is counted twice, every other byte once.
        for (int i = 0; i < seen.Length; i++)
            Assert.True(seen[i] == (i == 0x32 ? 2 : 1), $"PoR byte 0x{i:X}: {seen[i]} fields");
    }

    [Fact]
    public void Curse_lacks_no_por_field_and_refuses_unknown_ones()
    {
        foreach (var f in F.All)
            if (CreatureLayout.Por.Has(f))
                Assert.True(CreatureLayout.Cotab.Has(f), $"{f} missing in Curse");
        Assert.False(CreatureLayout.Por.Has(F.LevelsOld));
        Assert.Throws<CreatureFieldException>(() => CreatureLayout.Por.Offset(F.LevelsOld));
        Assert.Throws<CreatureFieldException>(() => CreatureLayout.Por.Offset(F.SpellsMemorised + 21));
        Assert.Equal(0x1E + 83, CreatureLayout.Cotab.Offset(F.SpellsMemorised + 83));
        Assert.Throws<CreatureFieldException>(() => new EclCharacter(null, EclCharacter.SotsbRecordSize)[F.CreatureType]);
        Assert.Equal(0x1B5, CreatureLayout.Sotsb.Offset(F.Hp));
        Assert.Equal(0x010, CreatureLayout.Sotsb.Offset(F.AbilitiesPermanent)); // the Curse import tpov_00f8:13c3
    }

    /// <summary>Every field written through the Curse layout reads back through the Characters project's Curse codec.</summary>
    [Fact]
    public void Curses_layout_matches_the_character_managers_codec()
    {
        var c = new EclCharacter(CotabCharacterCodec.Template(), 0x1A6) { Name = "LAYOUT" };
        for (int i = 0; i < 6; i++)
        {
            c[F.Abilities + i] = (byte)(10 + i);
            c[F.AbilitiesPermanent + i] = (byte)(3 + i);
        }
        c[F.StrengthExceptional] = 51;
        c[F.StrengthExceptionalPermanent] = 52;
        c[F.Race] = 7; // human
        c[F.Class] = 2; // fighter
        c[F.Levels + 2] = 9;
        c[F.LevelsOld + 2] = 0;
        c.SetWord(F.Age, 33);
        c[F.HpMax] = 77;
        c[F.Hp] = 66;
        c[F.HpRolled] = 55;
        c.SetDWord(F.Experience, 123456);
        for (int k = 0; k < 7; k++)
            c.SetWord(F.Money + 2 * k, (ushort)(100 + k));
        c[F.Thac0Base] = 60 - 15;
        c[F.AcBase] = 60 - 4;
        c[F.MovementBase] = 12;
        for (int i = 0; i < 5; i++)
            c[F.Saves + i] = (byte)(13 + i);
        for (int i = 0; i < 8; i++)
            c[F.ThiefSkills + i] = (byte)(20 + i);
        c[F.SpellsKnown + 60] = 1;
        c[F.SpellsMemorised + 2] = 0x85;
        c[F.ClericSlots + 4] = 2;
        c[F.MageSlots + 0] = 3;
        c[F.PortraitHead] = 4;
        c[F.PortraitBody] = 5;
        c[F.IconHead] = 6;
        c[F.IconBody] = 7;
        c[F.IconSize] = 2;
        c[F.IconColours + 5] = 0x77;
        c[F.Status] = 4;
        c[F.DrainLevels] = 1;
        c[F.DrainHp] = 2;
        c[F.Npc] = 0x85;
        c[F.TreasureShare] = 3;
        c[F.Gender] = 1;
        c[F.Alignment] = 8;

        var d = new CotabCharacterCodec().Decode(new NativeCharacter(c.Record, [], []));
        Assert.Equal("LAYOUT", d.Name);
        Assert.Equal([10, 11, 12, 13, 14, 15, 51], new[] { d.Abilities.Str, d.Abilities.Int, d.Abilities.Wis, d.Abilities.Dex, d.Abilities.Con, d.Abilities.Cha, d.Abilities.StrExc });
        var o = d.Abilities.Original!;
        Assert.Equal([3, 4, 5, 6, 7, 8, 52], new[] { o.Str, o.Int, o.Wis, o.Dex, o.Con, o.Cha, o.StrExc });
        Assert.Equal(9, Assert.Single(d.Classes).Level);
        Assert.Equal(33, d.Age);
        Assert.Equal((77, 66, 55), (d.HitPoints.Max, d.HitPoints.Current, d.HitPoints.Rolled));
        Assert.Equal(123456, d.Experience);
        Assert.Equal(Enumerable.Range(0, 7).Select(k => 100 + k).ToArray(), CharacterTerms.Money.Take(7).Select(m => d.Money[m]).ToArray());
        Assert.Equal((15, 4, 12), (d.Thac0Base, d.ArmorClassBase, d.MovementBase));
        Assert.Equal([13, 14, 15, 16, 17], d.Saves);
        Assert.Equal(Enumerable.Range(20, 8).ToArray(), d.ThiefSkills.ToArray());
        Assert.Contains(60, d.Spells!.Known);
        Assert.Contains(5, d.Spells.Pending);
        Assert.Equal(2, d.Spells.Slots[4]);
        Assert.Equal(3, d.Spells.Slots[10]);
        var a = d.Appearance!;
        Assert.Equal((4, 5, 6, 7, 2, 0x77), (a.PortraitHead!.Value, a.PortraitBody!.Value, a.IconHead, a.IconBody, a.IconSize, a.IconColors[5]));
        Assert.Equal((1, 2), (d.Drain!.Levels, d.Drain.HitPoints));
        Assert.Equal((5, 3), (d.Npc!.Morale, d.Npc.TreasureShare));
    }

    private static IEnumerable<(string What, byte[] Record)> CurseRecords()
    {
        var dir = CotabData.Dir!;
        var files = Directory.EnumerateFiles(dir).ToDictionary(f => Path.GetFileName(f).ToUpperInvariant());
        for (int d = 1; d <= 6; d++)
            if (files.TryGetValue($"MON{d}CHA.DAX", out var path))
            {
                var dax = DaxFile.Open(path);
                foreach (var e in dax.Entries)
                    yield return ($"MON{d}CHA {e.Id}", dax.Decode(e));
            }
        foreach (var (name, path) in files.Where(kv => kv.Key.StartsWith("CHRDATA", StringComparison.Ordinal) && kv.Key.EndsWith(".SAV", StringComparison.Ordinal)))
            yield return (name, File.ReadAllBytes(path));
    }

    [CotabFact]
    public void Every_curse_record_round_trips_through_the_module_field_table_and_reads_by_layout()
    {
        int n = 0;
        foreach (var (what, raw) in CurseRecords())
        {
            Assert.True(raw.Length == 0x1A6, $"{what}: {raw.Length} bytes");
            var doc = PorRecordFields.CotabCreature.Decode(raw);
            Assert.Equal(raw, PorRecordFields.CotabCreature.Encode(doc, raw));
            var c = new EclCharacter(raw, 0x1A6);
            Assert.Equal(c[F.Hp], (byte)doc["hp"]!["current"]!.GetValue<int>());
            Assert.Equal(c[F.Abilities + 3], (byte)doc["abilities"]!["dex"]!.GetValue<int>());
            n++;
        }
        Assert.Equal(81 + 6, n); // cotab-character-format.md "Verification": 81 monsters, 6 shipped members
    }

    // ---- PoR routines on a Curse record ----------------------------------------------------------------------------

    private static EclCharacter Cotab(Action<EclCharacter> set)
    {
        var c = new EclCharacter(null, 0x1A6) { Name = "C" };
        set(c);
        return c;
    }

    [Fact]
    public void Por_money_routines_read_and_write_curses_moved_coin_words()
    {
        var c = Cotab(x => x.SetWord(F.Money + 6, 250)); // gold
        Assert.Equal(250, c.Record[0x101] | c.Record[0x102] << 8); // Curse's gold word (cotab-character-format.md 0xFB + 6)
        Assert.Equal(250, GoldBox.Core.Game.Money.CharacterGold(c));
        GoldBox.Core.Game.Money.SetCharacterGold(c, 1003); // platinum 200, gold 3
        Assert.Equal(200, c.Record[0x103] | c.Record[0x104] << 8);
        Assert.Equal(3, c.Record[0x101]);
        Assert.Equal(0, c.Record[0x8E] | c.Record[0x90]); // PoR's gold and platinum offsets: Curse's spell book, untouched
    }

    [Fact]
    public void Por_xp_bonus_and_door_reads_use_curses_offsets()
    {
        // CombatRules.ExperienceFor: a fighter with Str above 15 gets a tenth more.
        var c = Cotab(x =>
        {
            x[F.Class] = 2;
            x[F.Abilities + 0] = 17; // Curse 0x11, the current Str
            x[F.AbilitiesPermanent + 0] = 9;
        });
        Assert.Equal(17, c.Record[0x11]);
        Assert.Equal(110, GoldBox.Core.Game.CombatRules.ExperienceFor(c, 100));
        // The door rules' member from a 422-byte record.
        c[F.ThiefSkills + 1] = 45;
        c[F.Status] = 4;
        c[F.Levels + 6] = 5;
        c[F.SpellsMemorised + 0] = 0x12;
        var m = GoldBox.Core.Doors.DoorMember.FromRecord(c.Record);
        Assert.Equal(((byte)17, (byte)45, (byte)4, (sbyte)5, (byte)0x12), (m.Strength, m.OpenLocks, m.Status, m.ThiefLevel, m.Memorised[0]));
    }

    [Fact]
    public void Por_slot_routine_finds_curses_magic_user_list()
    {
        var c = Cotab(x =>
        {
            x[F.ClericSlots + 1] = 3; // Curse 0x12E
            x[F.MageSlots + 1] = 2;   // Curse 0x138, not PoR's cleric-plus-three arithmetic (0x130)
        });
        Assert.Equal(3, GoldBox.Core.Game.CampSpells.SlotsFor(c, 0, 2));
        Assert.Equal(2, GoldBox.Core.Game.CampSpells.SlotsFor(c, 2, 2)); // Curse's class 2 = magic-user (tpov_009d:0307)
        var p = new EclCharacter();
        p[F.MageSlots + 1] = 2;
        Assert.Equal(2, p.Record[0xB6]);
        Assert.Equal(2, GoldBox.Core.Game.CampSpells.SlotsFor(p, 1, 2)); // PoR 0xB1 + 3 + 2
    }

    [Fact]
    public void Por_status_hit_point_and_attack_writes_go_to_curses_offsets()
    {
        var c = Cotab(x =>
        {
            x[GoldBox.Core.Game.FightRules.Hp] = 9;
            x[GoldBox.Core.Game.FightRules.Status] = 6;
            x[GoldBox.Core.Game.FightRules.AttacksLeft + 2] = 1; // phase 2: Curse 0x19D
        });
        Assert.Equal(9, c.Record[0x1A4]);
        Assert.Equal(6, c.Record[0x195]);
        Assert.Equal(1, c.Record[0x19D]);
        Assert.Equal(0, c.Record[0x11B]); // PoR's HP offset is Curse's alignment byte, untouched
    }
}
